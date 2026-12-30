using System.Numerics;

namespace StardewPBR;

internal sealed partial class Terrain
{
    // Caves place walls on several adjacent atlas rows and columns. A
    // shared distance field fits the whole exposed face to its actual
    // floor, including corners and chambers surrounded by dark cutouts.
    void FitDungeonWalls(byte[] paint,Frame frame)
    {
        var native=frame.World.EntryRoom;
        var reference=native?.Paint??paint;
        int width=native?.Width??w,height=native?.Height??h;
        int originX=native==null?0:frame.Area.X,originY=native==null?0:frame.Area.Y;
        var steps=new byte[reference.Length];
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int i=y*width+x;
            steps[i]=reference[i]==MineLobbyArt.Floor?(byte)0:(byte)51;
            if(x>0)steps[i]=(byte)Math.Min(steps[i],steps[i-1]+1);
            if(y>0)steps[i]=(byte)Math.Min(steps[i],steps[i-width]+1);
        }
        for(int y=height-1;y>=0;y--)
        for(int x=width-1;x>=0;x--)
        {
            int i=y*width+x;
            if(x+1<width)steps[i]=(byte)Math.Min(steps[i],steps[i+1]+1);
            if(y+1<height)steps[i]=(byte)Math.Min(steps[i],steps[i+width]+1);
        }

        // Shared corner heights meet the same physical floor at every
        // contact. The slope keeps Y increasing even on near-vertical walls.
        float Corner(int x,int y)
        {
            x=Math.Clamp(x+originX,0,width);
            y=Math.Clamp(y+originY,0,height);
            int left=Math.Max(0,x-1),right=Math.Min(width-1,x);
            int top=Math.Max(0,y-1)*width,bottom=Math.Min(height-1,y)*width;
            int near=Math.Min(Math.Min(steps[top+left],steps[top+right]),
                Math.Min(steps[bottom+left],steps[bottom+right]));
            return MineLobbyArt.Rise(near,.88f);
        }
        StoneSurface(frame,Corner);
    }

    // Painted height is foreshortened on side and foreground walls. The
    // visible shell ends at the last stone pixel. Continue that exact edge
    // vertically to the common ceiling, leaving every floor contact intact.
    internal readonly record struct CaveReturn(Vector3 A,Vector3 B,Vector3 Normal);
    internal readonly List<CaveReturn> CaveReturns=new();

    // Smooth the hidden end of each connected contour. Neighbours are
    // linked by shared endpoints, so narrow passages cannot get bridged
    // across the floor. The lower mesh seam stays pixel-registered.
    internal IEnumerable<(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 N)> CaveWalls()
    {
        if(CaveReturns.Count==0)yield break;
        var index=new Dictionary<Vector3,int>();
        foreach(var e in CaveReturns)
        {
            index.TryAdd(e.A,index.Count);
            index.TryAdd(e.B,index.Count);
        }
        var neighbors=new int[index.Count];
        var positions=new Vector3[index.Count];
        var next=new Vector3[index.Count];
        var edges=new (int A,int B)[CaveReturns.Count];
        foreach(var (v,i) in index)positions[i]=v with {Z=MineLobbyArt.WallTop};
        for(int j=0;j<edges.Length;j++)
        {
            var e=CaveReturns[j];
            int a=index[e.A],b=index[e.B];
            edges[j]=(a,b);
            neighbors[a]++;neighbors[b]++;
        }
        for(int k=0;k<8;k++)
        {
            Array.Clear(next);
            foreach(var (a,b) in edges){next[a]+=positions[b];next[b]+=positions[a];}
            for(int i=0;i<positions.Length;i++)
                next[i]=neighbors[i]==2?positions[i]*.5f+next[i]*.25f:positions[i];
            (positions,next)=(next,positions);
        }
        Vector3 Top(Vector3 v,int i)=>Vector3.Lerp(v with {Z=MineLobbyArt.WallTop},positions[i],
            Math.Clamp((MineLobbyArt.WallTop-v.Z)/6,0,1)) with {Z=MineLobbyArt.WallTop};
        for(int j=0;j<edges.Length;j++)
        {
            var e=CaveReturns[j];
            var (a,b)=edges[j];
            var c=Top(e.B,b);
            var d=Top(e.A,a);
            var n=new Vector3(d.Y-c.Y,c.X-d.X,0);
            if(n.LengthSquared()<1e-6f || Vector3.Dot(n,e.Normal)<0)n=e.Normal;
            yield return (e.A,e.B,c,d,Vector3.Normalize(n));
        }
    }

    // Displace shared vertices along the original camera rays. A broad lobe
    // follows each painted boulder and the finer band lifts its smaller facets.
    // Neither floor material nor a lantern's white core shapes the rock.
    void StoneSurface(Frame frame,Func<int,int,float> heightAt)
    {
        var paint=minePaint!;
        var ink=frame.Underlay;
        var relief=new CliffReliefField(w,h,(x,y)=>{
            int i=y*w+x;
            if(paint[i]!=MineLobbyArt.Rock)return (0u,false);
            uint c=ink?[i]??0;
            if(c==0)c=0xff000000u | (uint)frame.Rgb[3*i] | (uint)frame.Rgb[3*i+1]<<8 | (uint)frame.Rgb[3*i+2]<<16;
            return ((c&255)>215 && (c>>8&255)>150?0u:c,false);
        },new());
        // Average foundation noise across adjacent stones before adding
        // relief. Only the substrate is filtered. Keep actual cutouts open.
        int stride=w+1;
        var bed=new float[stride*(h+1)];
        for(int y=0;y<=h;y++)
        for(int x=0;x<=w;x++)bed[y*stride+x]=heightAt(x,y);
        var z=new float[bed.Length];
        for(int y=0;y<=h;y++)
        for(int x=0;x<=w;x++)
        {
            int j=y*stride+x;
            float baseZ=bed[j];
            if(baseZ<=0)continue;
            float sum=0,weights=0;
            for(int u=Math.Max(x-5,0);u<=Math.Min(w,x+5);u++)
            {
                float sample=bed[y*stride+u];
                if(sample<=0)continue;
                float weight=6-Math.Abs(x-u);
                sum+=sample*weight;
                weights+=weight;
            }
            float foundation=baseZ+(sum/weights-baseZ)*Math.Min(1,baseZ/5);
            float rock=.80f*relief.RoundedDepth(x,y)+.35f*relief.Depth(x,y);
            int samples=0,tone=0;
            for(int v=Math.Max(0,y-1);v<=Math.Min(y,h-1);v++)
            for(int u=Math.Max(0,x-1);u<=Math.Min(x,w-1);u++)
            {
                int i=v*w+u;
                if(paint[i]!=MineLobbyArt.Rock)continue;
                tone+=frame.Rgb[3*i]+2*frame.Rgb[3*i+1]+frame.Rgb[3*i+2];
                samples++;
            }
            // Keep the fine lit facets inside the broader rounded form.
            float luma=tone/(1020f*Math.Max(1,samples));
            float lift=luma>.87f?0:Math.Min(1,luma*1.8f);
            z[j]=foundation+Math.Clamp(rock+lift,-1.7f,3.2f)*Math.Clamp(Math.Min(baseZ,MineLobbyArt.WallTop-baseZ)/4,0,1);
        }
        // A wall fixture needs a recess behind its full physical depth.
        // Lowering along a projection ray also moves the wall north.
        foreach(var art in frame.Sprites)
        {
            if(!DungeonArt.Model(art.Design))continue;
            int toe=art.Y+art.Height;
            int rear=toe-Designs.Depth(art.Design,art.Width,art.Height,art.Depth);
            for(int v=Math.Max(art.Y,0);v<=Math.Min(h,toe);v++)
            for(int u=Math.Max(0,art.X);u<=Math.Min(w,art.X+art.Width);u++)
            {
                int j=v*stride+u;
                z[j]=Math.Min(z[j],Math.Max(0,rear-v));
            }
        }
        // Bound both directions after composing the two relief scales.
        for(int j=stride;j<z.Length;j++)z[j]=Math.Min(z[j],z[j-stride]+.98f);
        for(int j=z.Length-stride-1;j>=0;j--)z[j]=Math.Min(z[j],z[j+stride]+.98f);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(paint[i]==MineLobbyArt.Rock)
            {
                int j=y*stride+x;
                var grade=new BankCell(z[j],z[j+1],z[j+stride+1],z[j+stride]);
                gradedCourses[i]=grade;
                face[i]=16;
                elevation[i]=(short)MathF.Floor(grade.Center);
            }
            // South-facing lips can be completely hidden by perspective.
            // A direct floor-to-matte boundary still needs the entire wall.
            else if(!DungeonWallField || paint[i]!=MineLobbyArt.Floor)continue;
            bool Outside(int u,int v)=>DungeonWallField?paint[v*w+u]==MineLobbyArt.Void:OrbitBackdropAt(u,v);
            if(y>0 && Outside(x,y-1))Rim(x,y,x+1,y,Vector3.UnitY);
            if(y+1<h && Outside(x,y+1))Rim(x+1,y+1,x,y+1,-Vector3.UnitY);
            if(x>0 && Outside(x-1,y))Rim(x,y+1,x,y,Vector3.UnitX);
            if(x+1<w && Outside(x+1,y))Rim(x+1,y,x+1,y+1,-Vector3.UnitX);

            void Rim(int ax,int ay,int bx,int by,Vector3 inward)
            {
                float a=z[ay*stride+ax],b=z[by*stride+bx];
                if(Math.Min(a,b)>=MineLobbyArt.WallTop)return;
                CaveReturns.Add(new(new(ax,ay+a,a),new(bx,by+b,b),inward));
            }
        }
    }
}
