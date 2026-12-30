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
            z[j]=foundation+Math.Clamp(rock+lift,-1.7f,3.2f)*Math.Clamp(Math.Min(baseZ,44-baseZ)/4,0,1);
        }
        // Bound both directions after composing the two relief scales.
        for(int j=stride;j<z.Length;j++)z[j]=Math.Min(z[j],z[j-stride]+.98f);
        for(int j=z.Length-stride-1;j>=0;j--)z[j]=Math.Min(z[j],z[j+stride]+.98f);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(paint[i]!=MineLobbyArt.Rock)continue;
            int j=y*stride+x;
            var grade=new BankCell(z[j],z[j+1],z[j+stride+1],z[j+stride]);
            gradedCourses[i]=grade;
            face[i]=16;
            elevation[i]=(short)MathF.Floor(grade.Center);
        }
    }
}
