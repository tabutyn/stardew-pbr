using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// A reflected texel points back to the unmirrored source. That lets the
// image respond to the same lantern as the real rock without a GPU readback.
internal sealed class Reflections
{
    internal readonly CursorRipples Cursor=new();
    // All views, including shadow receivers, see the same switch. Retain
    // the school so enabling it within a game tick restores the same fish.
    volatile Swimmer[] school=Array.Empty<Swimmer>();
    internal Swimmer[] Fish
    {
        get=>RenderSettings.Current.On(RenderFeature.Fish)?school:Array.Empty<Swimmer>();
        set=>school=value;
    }
    internal int FishTime=-1,FishAssets;
    internal float SwimTime;
    internal int Clearance(int i)=>waterDistance[i];
    readonly Scene map;
    readonly Terrain land;
    readonly int[] source;
    readonly int w,h;
    readonly int[] planes;
    readonly int columns,lowest;
    readonly bool[] wet;
    readonly byte[] waterDistance;
    readonly Dictionary<int,Rim> rim=new();
    readonly record struct Rim(int Water, byte Distance, float Coverage);

    public Reflections(Scene scene)
    {
        map=scene;land=scene.Terrain!;
        w=scene.W;h=scene.H;
        source=new int[w*h];
        var heights=new HashSet<int>();
        columns=(w+15)/16;
        wet=new bool[columns*((h+15)/16)];
        waterDistance=new byte[w*h];
        foreach(int i in land.WaterPixels)
        {
            if(!Receiver(i))continue;
            waterDistance[i]=16;
            heights.Add((int)scene.Height[i]);
            wet[i/w/16*columns+i%w/16]=true;
        }
        planes=heights.ToArray();
        lowest=planes.Length>0?planes.Min():0;
        BuildDistance();
        BuildRim(scene.ShoreLayers);
        for(int i=0;i<source.Length;i++)
        {
            if(Receiver(i) || scene.Ground[i] && !land.Tile(i%w,i/w).Deck)continue;
            int x=i%w,y=i/w;
            float z=scene.Height[i];
            // A sloped bank pixel can project several rows wide in the
            // reflection. Mirror both edges so the rows between them
            // receive the same solid rock and keep their occlusion.
            bool bank=BankSurface(i);
            var cell=bank?land.Shore(i):default;
            foreach(int level in planes)
            {
                if(bank)
                {
                    if(cell.Top<level || cell.Bottom<level)continue;
                    float a=y+2*(cell.Top-level),b=y+1+2*(cell.Bottom-level);
                    int first=Math.Max(0,(int)Ceiling(Min(a,b)-.5f));
                    int end=Math.Min(h,(int)Ceiling(Max(a,b)-.5f));
                    for(int row=first;row<end;row++)Store(row);
                }
                else if(WaterSurface.TryMirror(new Vector3(x+.5f,y+.5f+z,z),level,out float row))
                    Store((int)Floor(row));

                void Store(int row)
                {
                    if((uint)row>=h)return;
                    int j=x+w*row;
                    // Visit the source rows from back to front, so a
                    // nearby bank still covers objects farther behind it.
                    if(j!=i && Receiver(j) && scene.Height[j]==level)source[j]=i+1;
                }
            }
        }
    }
    internal bool Receiver(int i)=>map.Frame.Sprites[map.Frame.Owner[i]].Kind==Kind.Water &&
        WaterSurface.Receives(land.Visible(i),false,false);
    bool BankSurface(int i)=>land.Bank(i) && !map.Ground[i] && map.Frame.Sprites[map.Frame.Owner[i]].Kind is
        Kind.Water or Kind.Ground or Kind.Paving or Kind.Ridge;

    internal int Source(int i)=>source[i]-1;
    internal ReadOnlySpan<int> Levels=>planes;
    internal float Freedom(int vertex)
    {
        int near=Math.Min(waterDistance[vertex],waterDistance[vertex-1]);
        int far=Math.Min(waterDistance[vertex-w],waterDistance[vertex-w-1]);
        // Only vertices actually shared with land are pinned. The first
        // fully wet line rises with the crest, even in a narrow cove.
        return Math.Min(near,far) switch {0=>0,1=>.32f,2=>.64f,3=>.88f,_=>1};
    }
    internal Vector3 Tint(int i)=>Vector3.Lerp(new(1.02f,1.11f,1.03f),new(.56f,.77f,.9f),waterDistance[i]/16f);
    internal bool ReceivesLight(int i)=>waterDistance[i]!=0 || rim.ContainsKey(i);

    // The shore distance used for ripples starts at the visible water,
    // including individual painted rock and pier cuts.
    void BuildDistance()
    {
        for(int pass=0;pass<2;pass++)
        {
            int step=pass==0?1:-1;
            for(int k=0;k<waterDistance.Length;k++)
            {
                int i=step>0?k:waterDistance.Length-1-k;
                if(waterDistance[i]==0)continue;
                int distance=waterDistance[i];
                if((uint)(i%w-step)<w)
                    distance=Math.Min(distance,1+Adjacent(i-step));
                if((uint)(i-step*w)<waterDistance.Length)
                    distance=Math.Min(distance,1+Adjacent(i-step*w));
                waterDistance[i]=(byte)distance;
                int Adjacent(int j)=>map.Height[j]==map.Height[i]?waterDistance[j]:0;
            }
        }
    }

    // Fractional water in the original art can cover the toe of a
    // physical wall. Link that paint to the adjacent reflective plane,
    // preserving the exact silhouette and the rock underneath.
    void BuildRim(ShorePaint? paint)
    {
        if(paint==null)return;
        var pending=new Queue<int>();
        foreach(var (i,layers) in paint.MixedWater)
        {
            if(waterDistance[i]!=0)continue;
            int water=WaterNeighbor(i);
            if(water<0)continue;
            rim.Add(i,new(water,1,Alpha(layers.Water,1)));
            pending.Enqueue(i);
        }
        while(pending.TryDequeue(out int i))
        {
            var from=rim[i];
            if(from.Distance>=4)continue;
            for(int side=0;side<4;side++)
            {
                int j=Neighbor(i,side);
                if(j<0 || waterDistance[j]!=0 || rim.ContainsKey(j))continue;
                var layer=paint.At(j);
                if(layer.Rock==0 || layer.Water==0)continue;
                byte d=(byte)(from.Distance+1);
                rim.Add(j,new(from.Water,d,Alpha(layer.Water,d)));
                pending.Enqueue(j);
            }
        }

        static float Alpha(uint premultiplied,int distance)=>(premultiplied>>24)/255f/(1+.25f*distance);
        int WaterNeighbor(int i)
        {
            for(int side=0;side<4;side++)
            {
                int j=Neighbor(i,side);
                if(j>=0 && waterDistance[j]!=0)return j;
            }
            return -1;
        }
        int Neighbor(int i,int side)=>side switch
        {
            0 when i+w<waterDistance.Length=>i+w,
            1 when i>=w=>i-w,
            2 when i%w>0=>i-1,
            3 when i%w+1<w=>i+1,
            _=>-1
        };
    }

    // For a visible source, mirrorY = screenY + 2*(Z - waterZ).
    // The lowest plane and model top conservatively bound every reflection
    // of this object. Keep an extra row on both edges for raster rounding.
    internal bool CanReflect(Cutout actor,float ground)
    {
        float top;
        if(actor.Gate is { } fence)top=fence.MaxPoint.Z;
        else if(actor.Prop is { } shape)top=actor.AnchorY-actor.Y+shape.Top;
        else if(actor.Volume is { } body)top=actor.AnchorY-actor.Y+actor.Top+body.Reach;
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
                if(actor.Volume is { } body && actor.Prop==null && actor.Gate==null)
                {
                    for(int x=Math.Max(0,left);x<Math.Min(w,right);x++)
                    {
                        uint ink=actor.Pixel(x,y);
                        foreach(int level in planes)
                        {
                            var (a,b)=body.MirrorSpan(x,y,anchor+ground,level);
                            // Clip at the water plane and sample pixel centers.
                            // No joins across transparent texels or separate actors.
                            int start=Math.Max(Math.Max(0,y),(int)Ceiling(a-.5f));
                            int end=Math.Min(h,(int)Ceiling(b-.5f));
                            for(int row=start;row<end;row++)
                            {
                                int i=x+w*row;
                                if(Receiver(i) && map.Height[i]==level)StoreActor(moving,i,y,ink);
                            }
                        }
                    }
                    continue;
                }
                if(actor.Prop!=null || actor.Gate!=null)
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
        Vector3[] shine,Vector3[] glints,ref Vector3 factor,ref Vector3 emission,bool snapshot=false,FishLayer? fish=null)
    {
        Prepare(i,seconds,sky,ambient,direct,torches,shine,glints,snapshot)
            .Apply(null,exposure,ref factor,ref emission,fish,i);
    }

    // Keep the displacement, static reflection and incident light together
    // in the worker's window. The render thread resolves the mirrored texel
    // against this draw's sprites, even between ripple updates.
    internal readonly record struct Sample(int Mirror,Vector3 Tint,Vector3 Still,Vector3 Sun,
        Vector3 Incident,float Mix,float ActorMix,float Crest,float Coverage,Vector3 WaterShare)
    {
        public void Apply(Dictionary<int,ActorSample>? moving,float exposure,ref Vector3 factor,ref Vector3 emission,FishLayer? fish=null,int receiver=-1)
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
            // Use the premultiplied water's share of each original
            // channel. The stone beneath the wash keeps its own lighting.
            factor*=Vector3.One+WaterShare*(Tint*(1-mix)-Vector3.One);
            // Only the reflected ray samples a displaced neighbour. Using
            // it for the body would skip and duplicate rows as waves move.
            if(fish!=null && Mirror>=0 && fish.Read(receiver,out var below))
            {
                factor*=below.Transmission;
                emission+=below.Color*(1-mix);
            }
            emission+=(color*new Vector3(.76f,.90f,1)*mix+new Vector3(2,4,6)*Crest)*Coverage;
        }
    }

    internal Sample Prepare(int i,float seconds,Sky? sky,Vector3 ambient,Vector3[] direct,Vector3[] torches,
        Vector3[] shine,Vector3[] glints,bool snapshot=false,CursorRipples.Field rings=default)
    {
        Rim edge=default;
        bool paintedEdge=waterDistance[i]==0 && rim.TryGetValue(i,out edge);
        int plane=paintedEdge?edge.Water:i;
        float coverage=paintedEdge?edge.Coverage:1;
        int x=plane%w,y=plane/w;
        var (swell,drift,n)=Waves(x+map.Frame.Area.X,y+map.Frame.Area.Y,seconds);
        float depth=waterDistance[plane]/16f;
        // Hold the footprint at the painted edge. Swell grows only
        // after a full texel of water separates it from dry paint.
        float amplitude=Math.Clamp((waterDistance[plane]-2)/4f,0,1);
        float level=map.Height[plane];
        var (rise,tilt)=paintedEdge || !rings.Active ? default : rings.Surface(map,new(x,y+level,level));
        float ring=rise/CursorRipples.Amplitude;
        // Allow the wave to glint on the wet fraction of the shore. Keep
        // its rock and the reflection ray fixed at the water boundary.
        float wash=level==TidalArt.BeachWater && waterDistance[plane]<=3?
            rings.Tide*(4-waterDistance[plane])*.45f:0;
        if(rings.Active && waterDistance[plane]<=3)
        {
            float contact=rings.Wave(map,new(x+.5f,y+.5f+level,level));
            wash+=Max(0,contact)*(4-waterDistance[plane])/3f;
        }
        if(tilt!=Vector2.Zero)n=Vector3.Normalize(n+new Vector3(tilt*.64f,0));
        int dy=(int)Round(swell*(.45f+1.25f*depth)*amplitude+rise+tilt.Y*1.6f);
        int dx=(int)Round(drift*amplitude+tilt.X*1.7f);
        int j=plane;
        int horizontal=Math.Sign(dx);
        for(int k=0;k<Math.Abs(dx);k++)
        {
            int next=j+horizontal;
            if(next/w!=y || (uint)next>=waterDistance.Length || waterDistance[next]==0 ||
                map.Height[next]!=level)break;
            j=next;
        }
        int step=Math.Sign(dy)*w;
        for(int k=0;k<Math.Abs(dy);k++)
        {
            int next=j+step;
            if((uint)next>=waterDistance.Length || waterDistance[next]==0 || map.Height[next]!=map.Height[plane])break;
            j=next;
        }
        // The thin wash can cover the cliff, but it has no direct view
        // into the river. Reusing a neighboring ray here repeats the
        // bank's edge and can also paint objects up onto the cliff.
        int s=paintedEdge?-1:Source(j);
        var waterTint=Tint(plane)*(1+.32f*ring);
        Vector3 color,sun=Vector3.Zero;
        float mix,actorMix=.60f;
        if(s>=0)
        {
            // The reflected cliff carries its dry rock material, without
            // the foam or water painted over it in the original camera.
            uint ink=map.ShoreLayers?.At(s).Rock??0;
            if(ink==0)ink=OrbitArt.Rgb(map.Frame,s);
            var albedo=new Vector3((byte)ink,(byte)(ink>>8),(byte)(ink>>16));
            var local=direct[s]+torches[s];
            color=albedo*ambient+(snapshot?local:albedo*local)+shine[s]+glints[s];
            if(sky is Sky light)
                sun=albedo*light.Beam*Max(0,Vector3.Dot(map.Normal[s],light.Direction));
            mix=.66f/(1+Math.Abs(i/w-s/w)*.009f);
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
        Vector3 share=Vector3.One;
        if(paintedEdge && map.ShoreLayers is { } shore)
        {
            var layer=shore.At(i);
            uint composed=layer.Composed;
            float Channel(int shift)=>(byte)(layer.Water>>shift)/(float)Math.Max(1,(int)(byte)(composed>>shift));
            share=new(Channel(0),Channel(8),Channel(16));
        }
        return new(paintedEdge?-1:j,waterTint,color,sun,ambient+direct[plane]+torches[plane],
            mix,actorMix,Max(0,swell)*amplitude+Max(0,ring)*6+wash*4,coverage,share);
    }
}
