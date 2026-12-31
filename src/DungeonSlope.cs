using System.Numerics;

namespace StardewPBR;

internal sealed partial class Terrain
{
    void FitDungeonWalls(byte[] paint,Frame frame)
    {
        var native=frame.World.EntryRoom;
        var reference=native?.Paint??paint;
        int width=native?.Width??w,height=native?.Height??h;
        var bed=CavePerimeter.Build(reference,width,height,frame.World.CaveCourses,
            native==null?frame.Area.X:0,native==null?frame.Area.Y:0);
        if(native!=null)
        {
            var crop=new float[(w+1)*(h+1)];
            int x=Math.Max(0,-frame.Area.X),right=Math.Min(w,width-frame.Area.X);
            if(right>=x)
                for(int y=Math.Max(0,-frame.Area.Y);y<=Math.Min(h,height-frame.Area.Y);y++)
                    Array.Copy(bed,(y+frame.Area.Y)*(width+1)+x+frame.Area.X,crop,y*(w+1)+x,right-x+1);
            bed=crop;
        }
        chamber=paint;
        StoneSurface(frame,bed,paint);
        if(frame.World.CaveCourses is not { } courses)return;
        foreach(var source in courses.Lamps)
        {
            var lamp=source with {X=source.X-frame.Area.X,Y=source.Y-frame.Area.Y};
            if((uint)lamp.X>=w || (uint)lamp.Y>=h ||
                !gradedCourses.TryGetValue(lamp.Y*w+lamp.X,out var rock))continue;
            // 97/113 are mirrored and the flame is half a pixel off the
            // tile centre. 81/82 share a single wick on their common seam.
            int? id=courses.Mesh(source.X,source.Y)?.Index;
            float u=lamp.X+(id==113?-.5f:.5f);
            float v=lamp.Y+(id is 97 or 113?1:-.5f);
            float z=rock.Center;
            if(gradedCourses.TryGetValue((int)v*w+(int)u,out var atWick))z=atWick.Center;
            // The bulb stands clear of a diagonal wall as well as a flat
            // one. Both rims are centred on this exact world-space axis.
            CaveBulbs[lamp]=ArtCamera.Surface(u,v,z+5);
        }
    }

    internal readonly Dictionary<LampFace,Vector3> CaveBulbs=new();
    internal IEnumerable<(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 N,bool Glass)> CaveLampPanels()
    {
        // A vertical cylinder of glass between two shallow metal rims.
        // An extrusion along the projection ray puts a wedge in the
        // light path and casts a different shadow on each side.
        const int segments=10;
        foreach(var p in CaveBulbs.Values)
        for(int i=0;i<segments;i++)
        {
            Vector3 Radial(int k)
            {
                float angle=(k%segments)*MathF.Tau/segments;
                return new(MathF.Cos(angle),MathF.Sin(angle),0);
            }
            var a=Radial(i);
            var b=Radial(i+1);
            var n=Vector3.Normalize(a+b);
            var dz=Vector3.UnitZ*2.85f;
            var l=p+a*1.8f;
            var r=p+b*1.8f;
            yield return (l-dz,r-dz,r+dz,l+dz,n,true);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var axis=Vector3.UnitZ*sign;
                var near=p+sign*dz;
                var far=near+axis*.95f;
                // The bottom is a thin retaining ring, not an opaque
                // plate between the flame and the ground.
                if(sign<0)
                {
                    var foot=near+axis*.38f;
                    var aa=near+2*a;var bb=near+2*b;
                    var cc=foot+2*b;var dd=foot+2*a;
                    var aa0=near+1.72f*a;var bb0=near+1.72f*b;
                    var cc0=foot+1.72f*b;var dd0=foot+1.72f*a;
                    yield return (aa,bb,cc,dd,n,false);
                    yield return (aa0,dd0,cc0,bb0,-n,false);
                    yield return (aa,aa0,bb0,bb,-axis,false);
                    yield return (dd,cc,cc0,dd0,axis,false);
                    yield return (foot,dd0,cc0,foot,axis,true);
                    continue;
                }
                var c=near+a*2.25f;
                var d=near+b*2.25f;
                var e=far+b*1.65f;
                var f=far+a*1.65f;
                yield return (c,d,e,f,Vector3.Normalize(n+axis*.63f),false);
                yield return (near,d,c,near,-axis,false);
                yield return (far,f,e,far,axis,false);
            }
        }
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
        void Smooth(Vector3[] field,int passes)
        {
            // Even passes finish back in the caller's array.
            for(int k=0;k<passes;k++)
            {
                Array.Clear(next);
                foreach(var (a,b) in edges){next[a]+=field[b];next[b]+=field[a];}
                for(int i=0;i<field.Length;i++)
                    next[i]=neighbors[i]==2?field[i]*.5f+next[i]*.25f:field[i];
                (field,next)=(next,field);
            }
        }
        Smooth(positions,32);
        Vector3 Top(Vector3 v,int i)=>Vector3.Lerp(v with {Z=MineLobbyArt.WallTop},positions[i],
            Math.Clamp((MineLobbyArt.WallTop-v.Z)/6,0,1)) with {Z=MineLobbyArt.WallTop};
        // Shade the return along the connected run. Individual teeth
        // in the silhouette should not flip an entire wall's normals.
        var normals=new Vector3[index.Count];
        for(int j=0;j<edges.Length;j++)
        {
            var (a,b)=edges[j];
            normals[a]+=CaveReturns[j].Normal;
            normals[b]+=CaveReturns[j].Normal;
        }
        Smooth(normals,16);
        for(int j=0;j<edges.Length;j++)
        {
            var e=CaveReturns[j];
            var (a,b)=edges[j];
            var n=normals[a]+normals[b];
            if(n.LengthSquared()<1e-6f)n=e.Normal;
            yield return (e.A,e.B,Top(e.B,b),Top(e.A,a),Vector3.Normalize(n));
        }
    }

    // Displace shared vertices along the original camera rays. A broad lobe
    // follows each painted boulder and the finer band lifts its smaller facets.
    // Neither floor material nor a lantern's white core shapes the rock.
    float[]? caveMass;
    void StoneSurface(Frame frame,float[] bed,byte[] paint)
    {
        var courses=frame.World.CaveCourses;
        int left=frame.Area.X,top=frame.Area.Y;
        var ink=frame.Underlay;
        var relief=new CliffReliefField(w,h,(x,y)=>{
            int i=y*w+x;
            if(paint[i]!=MineLobbyArt.Rock || courses?.Mesh(x+left,y+top)!=null)return (0u,false);
            // The Back layer can be plain floor underneath a Buildings
            // wall. Use the detached wall stamp before composited light,
            // foreground props or the backing layer can hide its stones.
            byte tone=frame.Profiles?.CaveEntryInk?.Sample(x+frame.Area.X,y+frame.Area.Y)
                ??frame.Profiles?.Sample(x,y)??0;
            if(tone is >0 and <185)return (0xff000000u|tone*0x10101u,false);
            uint c=ink?[i]??0;
            if(c==0)c=0xff000000u | (uint)frame.Rgb[3*i] | (uint)frame.Rgb[3*i+1]<<8 | (uint)frame.Rgb[3*i+2]<<16;
            return ((c&255)>215 && (c>>8&255)>150?0u:c,false);
        },new());
        int stride=w+1;
        var seams=frame.World.CaveCourses?.Seams(paint,w,h,frame.Area.X,frame.Area.Y);
        var z=CaveBoulders.Shape(bed,paint,relief,w,h,seams,out caveMass);
        // Only unrecognized fixture layouts need the old fallback clearance.
        foreach(var art in frame.Sprites)
        {
            if(art.Design is not (Design.MapDungeonElevator or Design.MapDungeonLadder))continue;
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
        // Enforce projection order only along an actual stone edge. A
        // floor seen through the outline must not pull down the next cap.
        bool Joined(int j)
        {
            int x=j%stride,i=j-j/stride;
            return x>0 && paint[i-1]==MineLobbyArt.Rock || x<w && paint[i]==MineLobbyArt.Rock;
        }
        for(int j=0;j<z.Length-stride;j++)
            if(Joined(j))z[j+stride]=Math.Min(z[j+stride],z[j]+.98f);
        for(int j=z.Length-stride-1;j>=0;j--)
            if(Joined(j))z[j]=Math.Min(z[j],z[j+stride]+.98f);
        var outside=CavePerimeter.OpenSpace(paint,w,h);
        float Vertex(int j,int interior)=>seams?[j]==true?z[j+interior]:z[j];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            BankCell grade=default;
            if(paint[i]==MineLobbyArt.Rock)
            {
                int j=y*stride+x;
                if(courses?.Mesh(x+left,y+top,(frame.World.CaveSprite?[i]??0)-1) is { } tile)
                {
                    grade=tile.Cell(x+left,y+top);
                    tile.Detail(x+left,y+top,caveMass,j,stride);
                }
                else grade=new BankCell(Vertex(j,1),Vertex(j+1,-1),Vertex(j+stride+1,-1),Vertex(j+stride,1));
                gradedCourses[i]=grade;
                face[i]=16;
                elevation[i]=(short)MathF.Floor(grade.Center);
            }
            // South-facing lips can be completely hidden by perspective.
            // A direct floor-to-matte boundary still needs the entire wall.
            else if(paint[i]!=MineLobbyArt.Floor)continue;
            bool Outside(int u,int v)=>outside[v*w+u];
            if(y>0 && Outside(x,y-1))Rim(x,y,x+1,y,Vector3.UnitY);
            if(y+1<h && Outside(x,y+1))Rim(x+1,y+1,x,y+1,-Vector3.UnitY);
            if(x>0 && Outside(x-1,y))Rim(x,y+1,x,y,Vector3.UnitX);
            if(x+1<w && Outside(x+1,y))Rim(x+1,y,x+1,y+1,-Vector3.UnitX);

            void Rim(int ax,int ay,int bx,int by,Vector3 inward)
            {
                float At(int u,int v)=>v==y?(u==x?grade.A:grade.B):(u==x?grade.D:grade.C);
                float a=At(ax,ay),b=At(bx,by);
                if(Math.Min(a,b)>=MineLobbyArt.WallTop)return;
                CaveReturns.Add(new(new(ax,ay+a,a),new(bx,by+b,b),inward));
            }
        }
    }
}
