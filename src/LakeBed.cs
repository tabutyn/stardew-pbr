using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal enum WaterView { Normal, Transparent, Hidden }

// Immutable source texels. Use the stationary substrate, never a moving
// foam frame, a reflected sprite or the already composited game window.
internal sealed record LakeSediment(uint[] Soil,uint[] Stone,uint[] Water,bool Sand);

internal sealed class LakeBed
{
    internal readonly record struct Patch(Vector3 A,Vector3 B,Vector3 C,Vector3 D,int Level);
    internal readonly List<Patch> Patches=new();
    readonly MapWindow area;
    readonly LakeSediment? art;
    readonly float[] bottom;
    internal float Height(int i)=>bottom[i];

    // Stored height units, at half-tile intervals. Zero slope on entry
    // into the flat centre. The values are distances BELOW the local sea.
    static readonly int[] inland={0,3,8,13,16}, ocean={0,4,11,17,20};
    internal static float Drop(float distance,bool sea)
    {
        var knots=sea?ocean:inland;
        float s=Math.Clamp(distance/8,0,4);
        int k=Math.Min(3,(int)s);
        float t=s-k,a=knots[k],b=knots[k+1];
        float l=k==0?b-a:(b-knots[k-1])*.5f,r=k==3?0:(knots[k+2]-a)*.5f;
        return a+(b-a)*t*t*(3-2*t)+t*(1-t)*(l*(1-t)-r*t);
    }

    // Distance to the nearest boundary vertex, including diagonal corners.
    // The lower envelope of the squared-distance parabolas is separable.
    static void Distances(float[] d,int stride,int rows)
    {
        int n=Math.Max(rows,stride);
        var f=new float[n];
        var v=new int[n];
        var cut=new float[n];
        void Line(int start,int step,int count)
        {
            int last=0;
            f[0]=d[start];v[0]=0;cut[0]=float.NegativeInfinity;
            for(int j=1;j<count;j++)
            {
                f[j]=d[start+j*step];
                float s;
                while(true)
                {
                    int p=v[last];
                    s=(f[j]-f[p])/(2*(j-p))+(j+p)*.5f;
                    if(s>cut[last])break;
                    last--;
                }
                v[++last]=j;cut[last]=s;
            }
            int k=0;
            for(int j=0;j<count;j++)
            {
                while(k<last && cut[k+1]<j)k++;
                int delta=j-v[k];
                d[start+j*step]=f[v[k]]+delta*delta;
            }
        }
        for(int y=0;y<rows;y++)Line(y*stride,1,stride);
        for(int x=0;x<stride;x++)Line(x,stride,rows);
    }

    static uint Hash(int x,int y)
    {
        uint k=(uint)x*0x9e3779b9u+(uint)y*0x85ebca6bu;
        k=(k^(k>>16))*0x7feb352du;
        return k^(k>>15);
    }

    // A sparse patch of gravel lives in world coordinates. A cobble's
    // raised centre and its painted silhouette use the same footprint.
    static float Stone(int x,int y)
    {
        uint seed=Hash(x>>4,y>>4);
        if((seed&7)<3)return 0;
        float u=(x&15)-(5+(seed>>4)%6),v=(y&15)-(5+(seed>>10)%6);
        float d=1-u*u*(.045f+.018f*(seed>>18&7))-v*v*(.08f+.04f*(seed>>21&7));
        if((seed&8)==0)return Max(0,d);
        return Math.Clamp(Max(d,1-(u-3)*(u-3)*.29f-(v+3)*(v+3)*.42f),0,1);
    }

    internal LakeBed(Frame frame,Terrain land)
    {
        area=frame.Area;art=frame.World.BottomArt;
        int w=frame.Width,h=frame.Height;
        bottom=new float[w*h];Array.Fill(bottom,float.NaN);
        const short dry=short.MinValue;
        var levels=new short[w*h];
        int left=w,right=0,top=h,end=0;
        for(int y=0,i=0;y<h;y++)
        for(int x=0;x<w;x++,i++)
        {
            var t=land.Tile(x,y);
            levels[i]=dry;
            if(!t.Water || t.Molten || t.CalderaLava || t.SewerChannel ||
                !land.Visible(i) && !land.Plank(i) && !t.Deck)continue;
            levels[i]=(short)land.WaterLevel(x,y);
            left=Math.Min(left,x);right=Math.Max(right,x+1);
            top=Math.Min(top,y);end=Math.Max(end,y+1);
        }
        if(left>=right)return;
        const int step=4;
        left&=~3;top&=~3;
        // The capture border is not a shore. Only real dry neighbours
        // from outside the window seed the extra two tiles of distance.
        int pad=frame.World.DryMargin==null?0:32;
        int x0=left==0?-pad:left,y0=top==0?-pad:top;
        int x1=right==w?w+pad:right,y1=end==h?h+pad:end;
        int stride=x1-x0+1;
        var distance=new float[stride*(y1-y0+1)];
        int Index(int x,int y)=>(y-y0)*stride+x-x0;
        short Level(int x,int y)
        {
            if((uint)x<w && (uint)y<h)return levels[y*w+x];
            if(frame.World.DryMargin?.Contains((x>>4,y>>4))==true)return dry;
            return levels[Math.Clamp(y,0,h-1)*w+Math.Clamp(x,0,w-1)];
        }
        for(int y=y0;y<=y1;y++)
        for(int x=x0;x<=x1;x++)
        {
            short l=Level(x,y);
            if(l!=dry && Level(x-1,y)==l && Level(x,y-1)==l && Level(x-1,y-1)==l)
                distance[Index(x,y)]=32*32;
        }
        Distances(distance,stride,y1-y0+1);
        // Tidal roots and fixed pier supports already descend five
        // pixels. Join their submerged feet to the same graded floor.
        var feet=new HashSet<(int X,int Y)>();
        foreach(var side in land.TidalSides)
        {
            if(side.A.Z-side.D.Z!=TidalArt.BedDrop || side.Normal.Z!=0)continue;
            feet.Add(((int)side.A.X,(int)(side.A.Y-side.A.Z)));
            feet.Add(((int)side.B.X,(int)(side.B.Y-side.B.Z)));
        }
        bool sea=art?.Sand==true || frame.World.BeachTide;
        float Depth(int x,int y,int level)
        {
            if(feet.Count!=0 && feet.Contains((x,y)))return TidalArt.BedDrop;
            float d=Sqrt(distance[Index(x,y)]);
            bool salty=sea || level==TidalArt.BeachWater;
            float drop=Drop(d,salty);
            if(d>2 && d<32)
                drop-=Min(1,Min((d-2)*.25f,(32-d)*.25f))*Stone(x+area.X,y+area.Y)*(salty?.38f:.9f);
            return drop;
        }
        bool Full(int x,int y,short l)
        {
            if(x<left || y<top || x+step>right || y+step>end)return false;
            for(int v=y;v<y+step;v++)
            for(int u=x;u<x+step;u++)
                if(levels[v*w+u]!=l)return false;
            // Never interpolate through a narrow dry notch.
            if(l!=dry)
            for(int k=0;k<step;k++)
                if(Level(x+k,y-1)!=l || Level(x+k,y+step)!=l ||
                    Level(x-1,y+k)!=l || Level(x+step,y+k)!=l)return false;
            return true;
        }
        void Emit(int x,int y,int size,int level,float a,float b,float c,float d)
        {
            int row=y+level;
            Vector3 A=new(x,row,level-a),B=new(x+size,row,level-b),
                C=new(x+size,row+size,level-c),D=new(x,row+size,level-d);
            if(size==1 && a+b+c+d==0)
            {
                // A one-pixel inlet can touch dry bank on all four
                // corners. Its boundary is pinned, but its centre is wet.
                var sink=new Vector3(x+.5f,row+.5f,level-Drop(.5f,sea || level==TidalArt.BeachWater));
                Patches.Add(new(A,B,sink,D,level));
                Patches.Add(new(C,D,sink,B,level));
                bottom[y*w+x]=sink.Z;
                return;
            }
            bool turn=size==1 && a+c==0 && b+d>0;
            Patches.Add(turn?new(B,C,D,A,level):new(A,B,C,D,level));
            // Sample the two actual A-C triangles for the height map.
            for(int v=0;v<size;v++)
            for(int u=0;u<size;u++)
            {
                float s=(u+.5f)/size,t=(v+.5f)/size;
                bottom[(y+v)*w+x+u]=level-(turn? (b+d)*.5f :
                    s>=t?a+(b-a)*s+(c-b)*t:a+(c-d)*s+(d-a)*t);
            }
        }
        for(int y=top;y<end;y+=step)
        for(int x=left;x<right;x+=step)
        {
            short l=levels[y*w+x];
            if(Full(x,y,l))
            {
                if(l!=dry)Emit(x,y,step,l,Depth(x,y,l),Depth(x+step,y,l),Depth(x+step,y+step,l),Depth(x,y+step,l));
                continue;
            }
            // Cut only the shoreline blocks into exact wet pixels. Where
            // a fine edge meets a coarse neighbour it lies on that segment.
            float Edge(int u,int v,short z)
            {
                if((u==x || u==x+step) && v!=y && v!=y+step && Full(u==x?x-step:u,y,z))
                    return (Depth(u,y,z)*(y+step-v)+Depth(u,y+step,z)*(v-y))/step;
                if((v==y || v==y+step) && u!=x && u!=x+step && Full(x,v==y?y-step:v,z))
                    return (Depth(x,v,z)*(x+step-u)+Depth(x+step,v,z)*(u-x))/step;
                return Depth(u,v,z);
            }
            for(int v=y;v<Math.Min(y+step,end);v++)
            for(int u=x;u<Math.Min(x+step,right);u++)
            {
                short z=levels[v*w+u];if(z==dry)continue;
                Emit(u,v,1,z,Edge(u,v,z),Edge(u+1,v,z),Edge(u+1,v+1,z),Edge(u,v+1,z));
            }
        }
    }

    internal Vector3 Color(Vector3 point,int level)
    {
        int x=(int)Floor(point.X)+area.X,y=(int)Floor(point.Y)-level+area.Y;
        bool sandy=art?.Sand==true || level==TidalArt.BeachWater;
        float gravel=Stone(x,y),depth=Max(0,level-point.Z);
        uint seed=Hash(x>>4,y>>4);
        int u=(x+(int)(seed&15))&15,v=(y+(int)(seed>>5&15))&15;
        int i=v*16+u;
        Vector3 Sample(uint ink,Vector3 fallback)=>(ink>>24)<90?fallback:new(ink&255,(ink>>8)&255,(ink>>16)&255);
        Vector3 soil=sandy?new(218,186,132):new(170,128,80);
        Vector3 rock=new(118,97,82);
        float grain=((int)(Hash(x,y)&15)-7)*.009f;
        if(art!=null)
        {
            soil=Sample(art.Soil[i],soil);
            rock=Sample(art.Stone[16*(3+v%8)+u],rock);
            var water=art.Water[i];
            grain+=((int)(water&255)+(int)(water>>8&255)+(int)(water>>16&255)-360)*.00022f;
        }
        var albedo=Vector3.Lerp(soil,rock,gravel*(sandy?.5f:.95f));
        float t=Math.Clamp(depth/(sandy?20:16),0,1);
        return Vector3.Clamp(albedo*(.88f+grain-.24f*t)+new Vector3(0,9,14)*t,Vector3.Zero,new(255));
    }
}
