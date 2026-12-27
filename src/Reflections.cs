using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// A reflected texel points back to the unmirrored source. That lets the
// image respond to the same lantern as the real rock without a GPU readback.
internal sealed class Reflections
{
    readonly Scene map;
    readonly Terrain land;
    readonly int[] source;
    readonly int w,h;
    readonly int[] planes;
    readonly int columns,lowest;
    readonly bool[] wet;

    public Reflections(Scene scene)
    {
        map=scene;land=scene.Terrain!;
        w=scene.W;h=scene.H;
        source=new int[w*h];
        var heights=new HashSet<int>();
        columns=(w+15)/16;
        wet=new bool[columns*((h+15)/16)];
        foreach(int i in land.WaterPixels)
        {
            if(!land.Visible(i))continue;
            heights.Add((int)scene.Height[i]);
            wet[i/w/16*columns+i%w/16]=true;
        }
        planes=heights.ToArray();
        lowest=planes.Length>0?planes.Min():0;
        for(int i=0;i<source.Length;i++)
        {
            if(Receiver(i) || scene.Ground[i] && !land.Tile(i%w,i/w).Deck)continue;
            int x=i%w,y=i/w;
            float z=scene.Height[i];
            foreach(int level in planes)
            {
                if(!WaterSurface.TryMirror(new Vector3(x+.5f,y+.5f+z,z),level,out float row))continue;
                int py=(int)Floor(row);
                if((uint)py>=h)continue;
                int j=x+w*py;
                if(!Receiver(j) || scene.Height[j]!=level)continue;
                // The reflected camera sees the greater projected source
                // row first. This loop visits those rows in ascending depth.
                // Never reflect the receiving surface into itself.
                if(i!=j)source[j]=i+1;
            }
        }
    }
    internal bool Receiver(int i)=>map.Frame.Sprites[map.Frame.Owner[i]].Kind==Kind.Water &&
        WaterSurface.Receives(land.Visible(i),false,false);
    internal int Source(int i)=>source[i]-1;

    // For a visible source, mirrorY = screenY + 2*(Z - waterZ).
    // The lowest plane and model top conservatively bound every reflection
    // of this object. Keep an extra row on both edges for raster rounding.
    internal bool CanReflect(Cutout actor,float ground)
    {
        float top;
        if(actor.Gate is { } fence)top=fence.MaxPoint.Z;
        else if(actor.Prop is { } shape)top=actor.AnchorY-actor.Y+shape.Top;
        else return true;
        int l=Math.Max(0,actor.Left)>>4, r=Math.Min(w-1,actor.Left+actor.Width-1)>>4;
        int first=Math.Max(0,actor.Y-actor.Top-1)>>4;
        int last=Math.Min(h-1,actor.Y+1+(int)Ceiling(2*(ground+top-lowest)))>>4;
        for(int y=first;y<=last;y++)
        for(int x=l;x<=r;x++)
            if(wet[y*columns+x])return true;
        return false;
    }

    internal readonly record struct ActorSample(int SourceRow,uint Color);

    // Mirrored depth along (0,1,1) is Y + (2*waterZ - Z), or the
    // original projected row plus a constant for this water plane.
    // Use that same depth for bank faces, other scenery and live sprites.
    void StoreActor(Dictionary<int,ActorSample> moving,int target,int row,uint color)
    {
        if(color==0)return;
        int background=Source(target);
        if(background>=0 && background/w>row)return;
        if(moving.TryGetValue(target,out var old) && old.SourceRow>row)return;
        moving[target]=new(row,color);
    }

    public void UpdateActors(Cutout[] actors,Dictionary<int,ActorSample> moving)
    {
        moving.Clear();
        foreach(var actor in actors)
        {
            int anchor=actor.AnchorY;
            float ground=map.ActorSupport(actor);
            if(!CanReflect(actor,ground))continue;
            foreach(var (left,right,v) in actor.Rows())
            {
                int y=actor.Y-1-v;
                if(actor.Prop!=null || actor.Volume!=null || actor.Gate!=null)
                {
                    for(int x=Math.Max(0,left);x<Math.Min(w,right);x++)
                    {
                        float dz=actor.LocalHeight(x,y)+ground;
                        foreach(int level in planes)
                        {
                            if(!WaterSurface.TryMirror(new Vector3(x+.5f,y+.5f+dz,dz),level,out float mirror))continue;
                            int sample=(int)Floor(mirror);
                            if((uint)sample>=h)continue;
                            int i=x+w*sample;
                            if(Receiver(i) && map.Height[i]==level)StoreActor(moving,i,y,actor.Pixel(x,y));
                        }
                    }
                    continue;
                }
                float z=anchor-y-.5f+ground;
                foreach(int level in planes)
                {
                    if(!WaterSurface.TryMirror(new Vector3(actor.X,anchor+ground,z),level,out float row))continue;
                    int py=(int)Floor(row);
                    if((uint)py>=h)continue;
                    for(int x=Math.Max(0,left);x<Math.Min(w,right);x++)
                    {
                        int j=x+w*py;
                        if(!Receiver(j)||map.Height[j]!=level)continue;
                        StoreActor(moving,j,y,actor.Pixel(x,y));
                    }
                }
            }
        }
    }

    // Evaluate both the displacement and the normal in absolute map space.
    internal static (float Swell,int Drift,Vector3 Normal) Waves(int x,int y,float seconds)
    {
        float a=.17f*x+.25f*y+seconds*1.35f, b=.54f*y-.07f*x-seconds*1.8f;
        float swell=Sin(a)+.51f*Sin(b);
        float nx=.17f*Cos(a)-.036f*Cos(b),ny=.25f*Cos(a)+.275f*Cos(b);
        return (swell,(int)Round(.7f*Cos(.13f*x-.38f*y+seconds)),
            Vector3.Normalize(new Vector3(nx,ny,1)));
    }

    public void Shade(int i,float seconds,Sky? sky,float exposure,Vector3 ambient,Vector3[] direct,Vector3[] torches,
        Vector3[] shine,Vector3[] glints,ref Vector3 factor,ref Vector3 emission,bool snapshot=false)
    {
        Prepare(i,seconds,sky,ambient,direct,torches,shine,glints,snapshot)
            .Apply(null,exposure,ref factor,ref emission);
    }

    // Keep the displacement, static reflection and incident light together
    // in the worker's window. The render thread resolves the mirrored texel
    // against this draw's sprites, even between ripple updates.
    internal readonly record struct Sample(int Mirror,Vector3 Tint,Vector3 Still,Vector3 Sun,
        Vector3 Incident,float Mix,float ActorMix,float Crest)
    {
        public void Apply(Dictionary<int,ActorSample>? moving,float exposure,ref Vector3 factor,ref Vector3 emission)
        {
            float mix=Mix;
            Vector3 color;
            if(moving!=null && moving.TryGetValue(Mirror,out var actor))
            {
                uint a=actor.Color;
                color=new Vector3(a&255,(a>>8)&255,(a>>16)&255)*Incident;
                mix=ActorMix;
            }
            else color=Still+Sun*exposure;
            factor*=Tint;
            factor*=1-mix;
            emission+=color*new Vector3(.76f,.90f,1)*mix+new Vector3(2,4,6)*Crest;
        }
    }

    internal Sample Prepare(int i,float seconds,Sky? sky,Vector3 ambient,Vector3[] direct,Vector3[] torches,
        Vector3[] shine,Vector3[] glints,bool snapshot=false)
    {
        int x=i%w,y=i/w;
        var (swell,dx,n)=Waves(x+map.Frame.Area.X,y+map.Frame.Area.Y,seconds);
        float depth=Math.Min(1,land.ShoreDistance(i)/16f);
        int dy=(int)Round(swell*(.45f+1.25f*depth));
        int j=Math.Clamp(y+dy,0,h-1)*w+Math.Clamp(x+dx,0,w-1);
        if(!Receiver(j)||map.Height[i]!=map.Height[j])j=i;
        int s=Source(j);
        var waterTint=Vector3.Lerp(new(1.02f,1.11f,1.03f),new(.56f,.77f,.9f),depth);
        Vector3 color,sun=Vector3.Zero;
        float mix,actorMix=.60f;
        if(s>=0)
        {
            uint ink=map.ShoreLayers?.At(s).Rock??0;
            if(ink==0)ink=OrbitArt.Rgb(map.Frame,s);
            var albedo=new Vector3((byte)ink,(byte)(ink>>8),(byte)(ink>>16));
            var local=direct[s]+torches[s];
            color=albedo*ambient+(snapshot?local:albedo*local)+shine[s]+glints[s];
            if(sky is Sky light)
                sun=albedo*light.Beam*Max(0,Vector3.Dot(map.Normal[s],light.Direction));
            mix=.66f/(1+Math.Abs(y-s/w)*.009f);
        }
        else
        {
            color=sky?.Horizon??new Vector3(102,169,226)*ambient;
            mix=.21f;
        }
        if(sky.HasValue)
        {
            var eye=Vector3.Normalize(new Vector3(0,1,1));
            float fresnel=.02f+.98f*Pow(1-Max(0,Vector3.Dot(eye,n)),5);
            mix=Min(.82f,mix+fresnel);
            actorMix=Min(.82f,actorMix+fresnel);
        }
        return new(j,waterTint,color,sun,ambient+direct[i]+torches[i],mix,actorMix,Max(0,swell));
    }
}
