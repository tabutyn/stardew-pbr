using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Eight width stations suffice for a turned object, even when mods replace
// the sprite. Each edge is measured in source pixels. No texture, alpha
// bitmap or per-pixel extrusion is retained by the scene.
internal readonly record struct Sections(ulong Left,ulong Right)
{
    public const int Count=8;
    public float L(int i)=>(Left>>(8*i))&255;
    public float R(int i)=>(Right>>(8*i))&255;
    public static bool Useful(Design shape)=>shape is Design.Figure or Design.Plant or Design.Brazier
        or Design.Scarecrow or Design.Rod or Design.Lamp or Design.Post or Design.Tapper
        or Design.Sprinkler or Design.Jar or Design.Vase or Design.Obelisk;

    // Accumulate across all draw calls for a particular owner, before
    // foreground occlusion. Allow extra rows for raised or animated parts.
    internal sealed class Measure
    {
        readonly Dictionary<int,(int Left,int Right)> rows=new();
        public void Observe(int x,int y)
        {
            rows[y]=rows.TryGetValue(y,out var row)?
                (Math.Min(x,row.Left),Math.Max(x+1,row.Right)):(x,x+1);
        }
        public Sections Finish(int x,int y,int w,int h)
        {
            if(w is <2 or >32 || h is <8 or >48)return default;
            ulong left=0,right=0;
            for(int i=0;i<Count;i++)
            {
                int from=y+h-(i+1)*h/Count,to=y+h-i*h/Count;
                int l=x+w,r=x;
                for(int j=from;j<to;j++)
                {
                    if(!rows.TryGetValue(j,out var row))continue;
                    l=Math.Min(l,row.Left);r=Math.Max(r,row.Right);
                }
                if(l>=r || l<x || r>x+w)return default;
                left|=(ulong)(l-x)<<(8*i);right|=(ulong)(r-x)<<(8*i);
            }
            return new(left,right);
        }
    }
}

internal sealed partial class Builder
{
    // Loft horizontal ellipses. Wide shoulders and feet are deeper than
    // narrow stems. A displaced center produces leaning or asymmetric props.
    void Loft(Sections s,int w,int h,int depth)
    {
        const int sides=12;
        Vector3 At(int i,int j)
        {
            int band=Math.Clamp(i,0,Sections.Count-1);
            float l=s.L(band)*100/w, r=s.R(band)*100/w;
            float theta=2*PI*j/sides;
            float radius=(r-l)/2;
            float dz=i<0 || i>=Sections.Count?50:10+.8f*radius;
            float t=(i+.5f)/Sections.Count;
            float z=i<0?0:i>=Sections.Count?100:
                (.6f*Math.Clamp((t*h-depth*.5f)/(h-depth),0,1)+.4f*t)*100;
            return P((l+r)/2+radius*Cos(theta),50+dz*Sin(theta),z);
        }
        for(int j=0;j<sides;j++)
        {
            float angle=2*PI*(j+.5f)/sides;
            var outer=new Vector3(Cos(angle),-Sin(angle),0);
            for(int i=-1;i<Sections.Count;i++)
                Quad(At(i,j),At(i,j+1),At(i+1,j+1),At(i+1,j),outer);
            void Cap(int k,Vector3 normal)
            {
                var center=(At(k,0)+At(k,sides/2))/2;
                Tri(center,At(k,j),At(k,j+1),normal);
            }
            Cap(-1,-Vector3.UnitZ);Cap(Sections.Count,Vector3.UnitZ);
        }
    }
}
