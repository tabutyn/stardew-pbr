using System.Numerics;

namespace StardewPBR;

// A course owns the outline and support, but a pixel step in that outline
// must not become a fluting running from the floor to the ceiling. Fit
// the stone *between* contacts, in the same ray coordinates used for picks.
internal static class CaveBoulders
{
    const float Top=MineLobbyArt.WallTop,Limit=.98f;

    internal static float[] Lobes(float[] bed,CliffReliefField stone,int width,int height)
    {
        int stride=width+1;
        var mass=new float[bed.Length];
        var crowns=new float[bed.Length];
        for(int j=0;j<bed.Length;j++)
            if(bed[j]>0 && bed[j]<Top)crowns[j]=stone.Crown(j%stride,j/stride);
        // Find stone centres in the native paint. Compare two scales so
        // a bright palette or a torch-lit room doesn't inflate the wall.
        for(int y=0;y<=height;y++)
        for(int x=0;x<=width;x++)
        {
            int j=y*stride+x;
            if(bed[j]<=0 || bed[j]>=Top)continue;
            float peak=crowns[j];
            if(peak<.07f)continue;
            bool center=true;
            for(int v=-2;v<=2 && center;v++)
            for(int u=-3;u<=3;u++)
            {
                if((uint)(x+u)>width || (uint)(y+v)>height)continue;
                float other=crowns[j+v*stride+u];
                if(other>peak || other==peak && v*stride+u<0){center=false;break;}
            }
            if(!center)continue;
            // The light edge sits slightly above the belly. Use a rounded
            // shoulder with zero derivative at its rim. Overlapping masses
            // share the higher surface instead of adding up into a spike.
            float rx=4.4f+Math.Min(2,peak*1.5f),ry=rx*.9f;
            for(int v=Math.Max(-6,-y);v<=Math.Min(7,height-y);v++)
            for(int u=Math.Max(-7,-x);u<=Math.Min(7,width-x);u++)
            {
                int i=j+v*stride+u;
                float t=1-u*u/(rx*rx)-(v-1)*(v-1)/(ry*ry);
                if(t<=0 || Math.Abs(bed[i]-bed[j])>12)continue;
                mass[i]=Math.Max(mass[i],t*t*Math.Min(2.6f,peak*2.1f));
            }
        }
        for(int j=0;j<mass.Length;j++)
        {
            if(bed[j]<=0 || bed[j]>=Top){mass[j]=0;continue;}
            mass[j]+=.32f*stone.RoundedDepth(j%stride,j/stride)+.12f*stone.Depth(j%stride,j/stride);
        }
        return mass;
    }

    internal static float Fade(float height)=>Math.Min(1,Math.Min(height,Top-height)/5);

    // Fallback only for exposed rock outside the recognized tile grammar.
    internal static float[] Shape(float[] bed,byte[] paint,CliffReliefField stone,int width,int height,bool[]? seams,out float[] mass)
    {
        int stride=width+1;
        var z=new float[bed.Length];
        mass=Lobes(bed,stone,width,height);
        // Smooth the substrate over connected runs, including shallow
        // diagonal sockets. Never sample across a real tier or floor gap.
        for(int y=0;y<=height;y++)
        for(int x=0;x<=width;x++)
        {
            int j=y*stride+x;
            float b=bed[j];
            if(b<=0 || b>=Top){z[j]=b;continue;}
            float sum=0,weights=0;
            // Only smooth across columns of a north/south rise. A
            // lateral return already spans its entire height in X.
            bool lateral=y>0 && y<height && bed[j-stride]==bed[j+stride];
            for(int sign=-1;!lateral && sign<=1;sign+=2)
            for(int d=1;d<=12 && (uint)(x+sign*d)<=width;d++)
            {
                int k=j+sign*d;
                if(bed[k]<=0 || seams?[Math.Max(k,k-sign)]==true || Math.Abs(bed[k]-bed[k-sign])>17)break;
                float weight=13-d;
                sum+=(bed[k]-b)*weight;
                weights+=weight;
            }
            float fade=Fade(b);
            float relief=mass[j];
            mass[j]=fade*relief;
            z[j]=Math.Clamp(b+fade*(sum/(weights+13)+Math.Min(1.4f,relief)),0,Top);
        }
        // Closest order-preserving projection. Merge conflicting samples
        // around their *mean* instead of dragging the lowest pixel through
        // the rock above it. The true floor and cap stay pinned. The final
        // fixture pass still enforces hard clearance in both directions.
        var starts=new int[height+1];
        var mean=new float[height+1];
        for(int x=0;x<=width;x++)
        for(int y=0;y<=height;)
        {
            int j=y*stride+x;
            if(bed[j]<=0 || bed[j]>=Top){y++;continue;}
            int start=y,blocks=0;
            do
            {
                int n=blocks++;
                starts[n]=y;
                mean[n]=z[j]+(y-start)*Limit;
                while(n>0 && mean[n-1]>mean[n])
                {
                    float fraction=(y+1-starts[n])/(float)(y+1-starts[n-1]);
                    mean[n-1]+=(mean[n]-mean[n-1])*fraction;
                    blocks--;n--;
                }
                y++;
                j+=stride;
            }while(y<=height && bed[j]>0 && bed[j]<Top && Joined(j-stride));
            float lo=start>0 && Joined(start*stride+x-stride)?bed[start*stride+x-stride]-Limit:0;
            float hi=y<=height && Joined(j-stride)?bed[j]+Limit*(y-start):float.MaxValue;
            for(int n=0;n<blocks;n++)
            {
                int end=n+1<blocks?starts[n+1]:y;
                float level=Math.Min(hi,Math.Max(lo,mean[n]));
                for(int v=starts[n];v<end;v++)
                    z[v*stride+x]=Math.Clamp(level-(v-start)*Limit,0,Top);
            }
        }
        // A deep notch can still bind several adjacent rows at the
        // projection limit. Ease its shoulders sideways in that case.
        // Lowering the shoulders is feasible even when raising the
        // bottom of the notch would fold the wall through the floor.
        // Keep the broad rounded detail and skip tier boundaries.
        var line=new float[stride];
        for(int y=1;y<height;y++)
        {
            int row=y*stride;
            int first=0;
            while(first<=width)
            {
                if(bed[row+first]<=0 || bed[row+first]>=Top){first++;continue;}
                int end=first+1;
                while(end<=width && bed[row+end]>0 && bed[row+end]<Top &&
                    seams?[row+end]!=true && Math.Abs(bed[row+end]-bed[row+end-1])<17)end++;
                for(int pass=0;pass<6 && end-first>=3;pass++)
                {
                    Array.Copy(z,row+first,line,first,end-first);
                    for(int x=first+1;x<end-1;x++)
                    {
                        int j=row+x;
                        if(bed[j-stride]==bed[j+stride])continue;
                        float cap=.25f*(line[x-1]+2*line[x]+line[x+1]);
                        z[j]=Math.Min(z[j],cap);
                    }
                }
                first=end;
            }
        }
        return z;

        bool Joined(int j)
        {
            int x=j%stride,i=j-j/stride;
            return x>0 && paint[i-1]==MineLobbyArt.Rock || x<width && paint[i]==MineLobbyArt.Rock;
        }
    }

    // At grazing angles even a small bulge can fold back along the
    // projection ray. Keep its original tangent-space normal on the
    // constrained mesh so light still wraps around the stone.
    internal static Vector3 Detail(float[] mass,int stride,int j,Vector3 plane)
    {
        float dx=(mass[j+1]+mass[j+stride+1]-mass[j]-mass[j+stride])*.5f;
        float dy=(mass[j+stride]+mass[j+stride+1]-mass[j]-mass[j+1])*.5f;
        var delta=new Vector3(-dx,0,dy);
        return Vector3.Normalize(plane+.88f*(delta-plane*Vector3.Dot(plane,delta)));
    }
}
