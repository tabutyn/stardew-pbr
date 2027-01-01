using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// A reflected texel points back to the unmirrored source. That lets the
// image respond to the same lantern as the real rock without a GPU readback.
internal sealed class Reflections
{
    internal readonly CursorRipples Cursor=new();
    internal readonly LakeBed Bed;
    readonly uint[] bottom;
    internal readonly LilyPad[] Pads;
    readonly HashSet<int>? leaves;
    internal bool PadAt(int index)=>leaves?.Contains(index)==true;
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
        Bed=new(scene.Frame,land);
        bottom=Survey.NativeBottom(scene,Bed);
        w=scene.W;h=scene.H;
        Pads=Array.Empty<LilyPad>();
        if(scene.Frame.World.PadArt.Count>0)
        {
            leaves=new();
            var pads=new List<LilyPad>();
            foreach(var (x,y,art) in scene.Frame.World.PadArt)
            {
                int level=land.WaterLevel(x,y);
                var cut=new uint[256];
                for(int j=0;j<256;j++)
                {
                    int i=(y+j/16)*w+x+j%16;
                    if(art[j]>>24!=255 || !land.Visible(i) || scene.Height[i]!=level)continue;
                    leaves.Add(i);
                    cut[j]=art[j];
                }
                var pad=new LilyPad(x,y,level,cut,scene.Frame.World.IceFloes.Contains((x,y)));
                if(pad.Faces.Length>0)pads.Add(pad);
            }
            Pads=pads.ToArray();
        }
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
                    // A submerged toe never owns the mirror. A face
                    // crossing the plane contributes only its dry part.
                    if(Max(cell.Top,cell.Bottom)<=level)continue;
                    float a=y+2*(cell.Top-level),b=y+1+2*(cell.Bottom-level);
                    if(cell.Top<level)a=y+(level-cell.Top)/(cell.Bottom-cell.Top);
                    if(cell.Bottom<level)b=y+(level-cell.Top)/(cell.Bottom-cell.Top);
                    int first=Math.Max(0,(int)Ceiling(Min(a,b)-.5f));
                    int end=Math.Min(h,(int)Ceiling(Max(a,b)-.5f));
                    for(int row=first;row<end;row++)Store(row);
                }
                else if(WaterSurface.TryMirror(new Vector3(x+.5f,y+.5f+z,z),level,out float row))
                {
                    int current=(int)Floor(row);
                    Store(current);
                    // Rasterize adjacent samples of the same surface as
                    // a span. Never join two leaf islands across sky.
                    if(y>0 && scene.Frame.Owner[i-w]==scene.Frame.Owner[i] &&
                        !scene.Ground[i-w] && scene.Height[i-w]>level &&
                        WaterSurface.TryMirror(new Vector3(x+.5f,y-.5f+scene.Height[i-w],scene.Height[i-w]),level,out float other))
                    {
                        int previous=(int)Floor(other);
                        for(int r=Math.Max(y,Math.Min(previous,current)+1);r<Math.Min(h,Math.Max(previous,current));r++)
                            Store(r);
                    }
                }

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
    // The native camera sees the plank on this ray. A rotated camera
    // can hit the river below it. Test the height of that actual hit,
    // keeping native screen-space reflections on visible water alone.
    internal bool SurfaceAt(int i,float z)=>land.Plank(i)
        ?MathF.Abs(land.WaterLevel(i%w,i/w)-z)<.01f
        :MathF.Abs(map.Height[i]-z)<.01f && Receiver(i);

    internal bool Receiver(int i)=>map.Frame.Sprites[map.Frame.Owner[i]].Kind==Kind.Water &&
        WaterSurface.Receives(land.Visible(i),false,false) && !PadAt(i);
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
    internal Vector3 Tint(int i)
    {
        float t=waterDistance[i]/16f;
        return Vector3.Lerp(new(1.02f,1.11f,1.03f),new(.56f,.77f,.9f),t*t*(3-2*t));
    }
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
            if(waterDistance[i]!=0 || PadAt(i))continue;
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
                if(j<0 || waterDistance[j]!=0 || PadAt(j) || rim.ContainsKey(j))continue;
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

    internal readonly record struct ActorSample(int SourceRow,uint Color,bool Farmer=false);

    // Mirrored depth along (0,1,1) is Y + (2*waterZ - Z), or the
    // original projected row plus a constant for this water plane.
    // Use that same depth for bank faces, other scenery and live sprites.
    void StoreActor(Dictionary<int,ActorSample> moving,int target,int row,uint color,bool farmer)
    {
        if(color==0)return;
        int background=Source(target);
        if(background>=0 && background/w>row)return;
        if(moving.TryGetValue(target,out var old) && old.SourceRow>row)return;
        moving[target]=new(row,color,farmer);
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
                                if(Receiver(i) && map.Height[i]==level)StoreActor(moving,i,y,ink,actor.IsFarmer);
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
                            int first=(int)Floor(mirror),last=first;
                            // A tree crown can cover several reflected
                            // rows per source pixel. Connect adjacent ink
                            // only, leaving gaps between branches open.
                            if(actor.Prop is {Kind:Kind.Tree or Kind.FruitTree or Kind.Canopy} && actor.Covers(x,y-1))
                            {
                                float previous=actor.LocalHeight(x,y-1)+ground;
                                if(WaterSurface.TryMirror(new Vector3(x+.5f,y-.5f+previous,previous),level,out float other))
                                {
                                    int far=(int)Floor(other);
                                    first=Math.Min(first,far+1);
                                    last=Math.Max(last,far-1);
                                }
                            }
                            for(int row=Math.Max(0,first);row<=Math.Min(h-1,last);row++)
                            {
                                int i=x+w*row;
                                if(Receiver(i) && map.Height[i]==level)StoreActor(moving,i,y,actor.Pixel(x,y),actor.IsFarmer);
                            }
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
                        StoreActor(moving,j,y,actor.Pixel(x,y),actor.IsFarmer);
                    }
                }
            }
        }
    }

    // Fine capillary highlights in absolute map coordinates. Never pan
    // the reflection with the broad swell or restart phase at a tile edge.
    internal static (float Glint,Vector3 Normal) Waves(int x,int y,float seconds)
    {
        // Modulate the phase to avoid a visible interference lattice.
        float a=.21f*x+1.07f*y+seconds*2.1f+1.7f*Sin(.33f*x+.16f*y-seconds);
        float b=1.39f*y-.27f*x-seconds*1.7f+1.4f*Sin(.18f*x-.41f*y+seconds);
        float u=Cos(a),v=Cos(b);
        return (Max(0,u+v-1)*.5f,Vector3.Normalize(new Vector3(.009f*u-.007f*v,.016f*u+.014f*v,1)));
    }

    // Only cursor wakes perturb the reflected image. Limit the mirror
    // offset to about two source pixels, with zero offset in still water.
    internal static Vector2 ReflectionShift(Vector2 bend)=>bend*6;
    // A transmitted ray bends into the water opposite the mirror ray.
    // Limit the apparent travel to 2.52 art pixels, even at a wake crossing.
    internal static Vector2 SubmergedShift(Vector2 bend)=>-7*bend;
    internal Vector2 WakeBend(int i,CursorRipples.Field rings)
    {
        if(!rings.Active || Clearance(i)<=2)return default;
        float level=map.Height[i];
        var (_,tilt)=rings.Surface(map,new(i%w,i/w+level,level));
        return Refraction(tilt)*Math.Clamp((Clearance(i)-2)/4f,0,1);
    }
    internal static Vector2 Refraction(Vector2 tilt)=>tilt*(.36f/(1+Abs(tilt.X)+Abs(tilt.Y)));
    internal static float WakeGain(float rise)=>1+.054f*rise/CursorRipples.Amplitude;
    internal static Vector3 Glint(float crest)=>new Vector3(1.85f,2.04f,2.13f)*crest;

    // Keep refraction, the static reflection and incident light together
    // in the worker's window. The render thread resolves the mirrored texel
    // against this draw's sprites, even between ripple updates.
    internal readonly record struct Sample(int Mirror,Vector3 Tint,Vector3 Still,Vector3 Sun,
        Vector3 Incident,float Mix,float ActorMix,float Crest,float Coverage,Vector3 WaterShare,Vector2 Bend=default,int Width=0,Vector3 Normal=default,uint Substrate=0)
    {
        internal MirrorRay Resolve(Dictionary<int,ActorSample>? moving,int clearance)
        {
            if(moving!=null && moving.TryGetValue(Mirror,out var actor))
            {
                uint a=actor.Color;
                var color=new Vector3(a&255,(a>>8)&255,(a>>16)&255)*Incident;
                return MirrorRay.From(color,default,ActorMix,clearance,actor.Farmer);
            }
            return MirrorRay.From(Still,Sun,Mix,clearance);
        }

        // Return the diffuse bed ink separately. It shares the receiver's
        // illumination, including sun visibility, without dividing by a
        // near-zero red channel in the game's blue water artwork.
        internal Vector3 Apply(in MirrorRay image,float exposure,ref Vector3 factor,ref Vector3 emission,FishLayer? fish=null,int receiver=-1)
        {
            float mix=image.Mix;
            var color=image.Color+image.Sun*exposure;
            // Use the premultiplied water's share of each original
            // channel. The stone beneath the wash keeps its own lighting.
            float open=1,lit=1;
            if(fish!=null && Mirror>=0 && Coverage>=1 && receiver>=0 && fish.Count!=0)
            {
                var below=fish.Through(receiver,Width,SubmergedShift(Bend));
                lit=below.Transmission.X;
                open=Substrate==0?lit:below.Open;
                emission+=below.Color*(1-mix);
            }
            float weight=(Substrate>>24)/255f;
            factor*=Vector3.One+WaterShare*(Tint*((1-mix)*(1-weight)*open)-Vector3.One);
            emission+=(color*new Vector3(.76f,.90f,1)+Glint(Crest))*Coverage;
            return Substrate==0?default:Survey.Transmitted(Substrate)*(lit*weight*(1-mix));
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
        var (glint,n)=Waves(x+map.Frame.Area.X,y+map.Frame.Area.Y,seconds);
        // Leave a dry-paint guard around banks and piers. Fade in
        // refraction only where the whole footprint can see the water.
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
        // Keep geometric hits fixed. Sample the reflection and the
        // transmitted school at different offsets along the same tilt.
        var bend=Refraction(tilt)*amplitude;
        n=Vector3.Normalize(n+new Vector3(bend*.75f,0));
        int s=Source(plane);
        var waterTint=Tint(plane)*WakeGain(rise);
        uint grain=!paintedEdge && bottom.Length!=0?bottom[plane]:0;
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
            mix=.66f/(1+Math.Abs(plane/w-s/w)*.009f);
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
        return new(plane,waterTint,color,sun,ambient+direct[plane]+torches[plane],
            mix,actorMix,glint*amplitude+Max(0,ring)*3+wash*4,coverage,share,bend,w,
            paintedEdge?default:n,grain);
    }
}
