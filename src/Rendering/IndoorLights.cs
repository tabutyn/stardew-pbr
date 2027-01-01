using System.Numerics;

namespace StardewPBR;

internal enum CeilingShape { Square, Strip, Twin, Ring }
internal enum CeilingTint { Warm, Neutral, Cool, Custom }

internal sealed record CeilingLamp
{
    public CeilingShape Shape {get;init;}
    public CeilingTint Tint {get;init;}
    public byte Red {get;init;}=255;
    public byte Green {get;init;}=214;
    public byte Blue {get;init;}=164;
    readonly int size=24,power=100,grid=1;
    internal const int MaxSize=96,MaxPower=1000;
    public int Size {get=>size;init=>size=Math.Clamp(value,4,MaxSize);}
    public int Power {get=>power;init=>power=Math.Clamp(value,0,MaxPower);}
    public int Grid {get=>grid;init=>grid=Math.Clamp(value,1,3);}
    internal Vector3 Color=>Tint switch {
        CeilingTint.Neutral=>new(.16f),
        CeilingTint.Cool=>new(.108f,.133f,.16f),
        CeilingTint.Custom=>new Vector3(Red,Green,Blue)*(.16f/255),
        _=>new(.16f,.134f,.103f)};
}

// One contained rectangle per room, in world pixels. Do not distribute
// fixtures over the bounding box of a floor with missing corners.
internal readonly record struct CeilingRoom(Vector2 Center,Vector2 Span)
{
    internal int ManualSize {get;init;}=0;
    // Reserve one tile along the perimeter of a multi-panel room for
    // wall trim and overhangs. Narrow rooms retain at least n/(n+1)
    // of their usable span. Neither camera nor crop affects placement.
    Vector2 Pitch(int n)=>n==1?Span:Vector2.Max(Span/(n+1),(Span-new Vector2(32))/n);
    internal int FittedSize(CeilingLamp lamp)
    {
        if(ManualSize>0)return ManualSize;
        var pitch=Pitch(lamp.Grid);
        return Math.Clamp((int)MathF.Min(pitch.X,pitch.Y)-4,4,lamp.Size);
    }
    internal IEnumerable<MountedPanel> Place(CeilingLamp lamp)
    {
        if(lamp.Power==0)yield break;
        if(ManualSize>0)
        {
            yield return new(Center,ManualSize,1);
            yield break;
        }
        int n=lamp.Grid;
        var pitch=Pitch(n);
        int size=FittedSize(lamp);
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            var c=Center+pitch*new Vector2(x-(n-1)*.5f,y-(n-1)*.5f);
            // Register the panel edges to surface pixels, including odd widths.
            float half=.5f*size;
            yield return new(new(MathF.Round(c.X-half)+half,MathF.Round(c.Y-half)+half),size,1f/(n*n));
        }
    }
}

internal readonly record struct MountedPanel(Vector2 Center,int Size,float Share)
{
    internal static bool Contains(CeilingShape shape,Vector2 q)=>shape switch {
        CeilingShape.Strip=>q.Y<=.22f,
        CeilingShape.Twin=>Math.Abs(q.Y-.30f)<=.18f,
        CeilingShape.Ring=>Math.Abs(q.Length()-.59f)<=.18f,
        _=>true};

    // Integrate the actual occupied texels, including partially sampled thin
    // strips. Narrow panels must not disappear between two pixel centers.
    static readonly Dictionary<(CeilingShape,int),float[]> Masks=new();
    internal float[] Mask(CeilingShape shape)
    {
        int size=Size;
        lock(Masks)
        {
            if(Masks.TryGetValue((shape,size),out var existing))return existing;
            var map=new float[size*size];
            for(int y=0;y<size*4;y++)
            for(int x=0;x<size*4;x++)
            {
                var q=Vector2.Abs(new Vector2(x+.5f,y+.5f)/(2*size)-Vector2.One);
                if(Contains(shape,q))map[x/4+y/4*size]+=1/16f;
            }
            return Masks[(shape,size)]=map;
        }
    }
    internal float Density(CeilingLamp lamp,float gain)
    {
        // Match the analytic fixture's on-axis irradiance at a reference
        // floor. A diffuse patch of area A gives E = L*A/d² there. The
        // transport stores reflected light in units of E/pi. Use a fixed
        // reference so moving or resizing the panel never creates energy.
        return gain*Share*ReferenceFlux/Mask(lamp.Shape).Sum();
    }
    internal static readonly float ReferenceFlux=Flux();
    static float Flux()
    {
        float d=CeilingPanel.Height*Reconstruction.Game.ZScale;
        float fall=1-d*d/(144*144);
        float flux=MathF.PI*d*d*1.45f*fall*fall/(1+d*d/2050);
        return flux;
    }
}

// The same fixture sockets serve both cameras, triangle shadow maps and
// cascade senders. Keep integrated power fixed as the footprint changes.
internal static class CeilingPanel
{
    internal const int Clearance=24,Drop=6;
    internal const float Height=RoomTransport.Height+Clearance-Drop;
    internal static float Gain(Sky sky)=>1+1.5f*sky.PaneDarkness;
    internal static IEnumerable<Emitter> Samples(Vector2 center)=>Samples(center,RenderSettings.Current.Ceiling);
    internal static IEnumerable<Emitter> Samples(Vector2 center,CeilingLamp lamp)=>
        Samples(new MountedPanel(center,lamp.Size,1),lamp,Height);
    internal static IEnumerable<Emitter> Samples(MountedPanel panel,CeilingLamp lamp,float elevation)
    {
        if(lamp.Power==0)yield break;
        // One registration per emitter. Direct surface lighting integrates
        // its finite footprint, using the same shape as the visible panel.
        yield return new(new(panel.Center,elevation),lamp.Color*(lamp.Power*panel.Share/100f),144){Ceiling=true};
    }

    // Work on the full native map, never the camera crop. Named floor
    // regions are authoritative. For maps without them, shrink the floor
    // by one tile first so a narrow doorway does not join two rooms.
    internal static IEnumerable<CeilingRoom> Rooms(IEnumerable<(int X,int Y)> tiles,bool named)
    {
        var floor=tiles.ToHashSet();
        bool Clear((int X,int Y) p)
        {
            for(int y=p.Y-1;y<=p.Y+1;y++)
            for(int x=p.X-1;x<=p.X+1;x++)
                if(!floor.Contains((x,y)))return false;
            return true;
        }
        // The traversal consumes its pending set. Preserve the full
        // footprint for checking the panel samples against the walls.
        var inside=named?floor.ToHashSet():floor.Where(Clear).ToHashSet();
        if(inside.Count==0)inside=new(floor);
        var queue=new Queue<(int X,int Y)>();
        var region=new List<(int X,int Y)>();
        foreach(var start in inside.OrderBy(p=>p.Y).ThenBy(p=>p.X).ToArray())
        {
            if(!inside.Remove(start))continue;
            region.Clear();
            queue.Enqueue(start);
            while(queue.TryDequeue(out var p))
            {
                region.Add(p);
                Visit(p.X+1,p.Y);Visit(p.X-1,p.Y);
                Visit(p.X,p.Y+1);Visit(p.X,p.Y-1);
            }
            if(region.Count<(named?6:4))continue;
            yield return Fit(region);
        }
        void Visit(int x,int y){if(inside.Remove((x,y)))queue.Enqueue((x,y));}
    }

    // Largest clear rectangle in a connected component. Consecutive
    // occupied rows are a histogram, scanned once per row.
    static CeilingRoom Fit(List<(int X,int Y)> region)
    {
        int left=region.Min(p=>p.X),top=region.Min(p=>p.Y);
        int width=region.Max(p=>p.X)-left+1,bottom=region.Max(p=>p.Y);
        var cells=region.ToHashSet();
        var heights=new int[width+1];
        var stack=new Stack<int>();
        int best=0;
        CeilingRoom room=default;
        for(int y=top;y<=bottom;y++)
        {
            stack.Clear();
            for(int x=0;x<=width;x++)
            {
                heights[x]=x<width && cells.Contains((left+x,y))?heights[x]+1:0;
                while(stack.TryPeek(out int at) && heights[at]>heights[x])
                {
                    int h=heights[stack.Pop()];
                    int start=stack.TryPeek(out int prev)?prev+1:0,w=x-start;
                    if(w*h<=best)continue;
                    best=w*h;
                    room=new(new((left+start)*16+w*8,(y+1)*16-h*8),new(w*16,h*16));
                }
                stack.Push(x);
            }
        }
        return room;
    }
}

// An authored footprint can belong to a glowing object, a fire animation
// or simply a pool of light on the floor. The game owns their presence.
// Keep this separate from placed furniture, windows and held lights.
internal enum InteriorLightKind { Map, Fireplace, SoloFire, Cauldron, CaveGlow, Ladder, Elevator }
internal readonly record struct InteriorLight(InteriorLightKind Role,Vector2 Pixel)
{
    internal static InteriorLightKind? Identify(string room,string? location,string id,bool map,bool attached)
    {
        if(attached || string.IsNullOrEmpty(room) || string.IsNullOrEmpty(id) ||
           !string.IsNullOrEmpty(location) && location!=room)return null;
        if(!id.StartsWith(room,StringComparison.Ordinal) || id.Length<=room.Length)return null;
        var part=id.AsSpan(room.Length);
        if(map && part.StartsWith("_MapLight_",StringComparison.Ordinal))return InteriorLightKind.Map;
        if(part.StartsWith("_Fireplace_",StringComparison.Ordinal))return InteriorLightKind.Fireplace;
        if(room=="WizardHouse")
        {
            if(id=="WizardHouse_1")return InteriorLightKind.SoloFire;
            if(id is "WizardHouse_2" or "WizardHouse_3" or "WizardHouse_4")return InteriorLightKind.Cauldron;
        }
        return null;
    }

    // The mine paints a glow at the real lamp and additional overlapping
    // pools of darkness relief. The latter are not physical emitters.
    internal static InteriorLightKind? CavePin(string room,string? location,string id,bool window,bool attached)
    {
        if(attached || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(room) ||
           !string.IsNullOrEmpty(location) && location!=room)return null;
        if(window && id.StartsWith(room,StringComparison.Ordinal) &&
           id.AsSpan(room.Length).StartsWith("_MapLight_",StringComparison.Ordinal) &&
           id.EndsWith("_Glow",StringComparison.Ordinal))return InteriorLightKind.CaveGlow;
        // The elevator indicator is a separate native light at the upper
        // left of its tile. Match the floor, never the surrounding _5 stamps.
        const string prefix="UndergroundMine";
        if(room.StartsWith(prefix,StringComparison.Ordinal) && location==room &&
           id.StartsWith("Mine_",StringComparison.Ordinal) && id.EndsWith("_Elevator",StringComparison.Ordinal) &&
           id.Length>14 && id.AsSpan(5,id.Length-14).SequenceEqual(room.AsSpan(prefix.Length)))
            return InteriorLightKind.Elevator;
        // Each ladder has a four-point gradient. Its last point is the landing.
        if(room.StartsWith("UndergroundMine",StringComparison.Ordinal) && location==room &&
           id.StartsWith("Mines_",StringComparison.Ordinal) && id.EndsWith("_4",StringComparison.Ordinal))
            return InteriorLightKind.Ladder;
        return null;
    }

    // Meter only the baked floor close to a socket. Ice scatters far
    // more light than basalt. Ignore actors, unpainted void and walls.
    internal static float CaveExposure(float luma)=>1-.78f*Math.Clamp((luma-.34f)/.35f,0,1);

    static float FloorExposure(Scene scene,int x,int y)
    {
        int samples=0,sum=0;
        var rgb=scene.Frame.Rgb;
        for(int v=Math.Max(0,y);v<Math.Min(scene.H,y+80);v+=4)
        for(int u=Math.Max(0,x-36);u<Math.Min(scene.W,x+36);u+=4)
        {
            int i=v*scene.W+u;
            if(!scene.Ground[i] || scene.SurfaceNormal[i].Z<.75f)continue;
            int tone=rgb[i*3]+2*rgb[i*3+1]+rgb[i*3+2];
            if(tone<=20)continue;
            sum+=tone;samples++;
        }
        return samples>=6?CaveExposure(sum/(1020f*samples)):1;
    }

    internal static Emitter Mounted(Scene scene,CaveLantern lamp)=>
        new(lamp.Center,new Vector3(7.8f,5.61f,3.32f)*FloorExposure(scene,lamp.Face.X,lamp.Face.Y),
            CaveLantern.Reach,Exclude:lamp.Owner,FittedBulb:true);

    internal Emitter? CaveLamp(Scene scene,LampFace? face)
    {
        if(Role==InteriorLightKind.Map && face==null)
        {
            // A few pools have no visible lamp, e.g. the open shaft.
            // Use a faint cool fill there, leaving the sconces dominant.
            if(Fit(scene) is not { } pool)return null;
            return pool with { Color=new(.24f,.34f,.50f),Reach=88,Profile=MineSource.Shaft };
        }
        if(Role is not (InteriorLightKind.CaveGlow or InteriorLightKind.Ladder or InteriorLightKind.Elevator or InteriorLightKind.Map))
            return Fit(scene,face);
        if(face is { } socket && scene.Terrain?.CaveBulbs.TryGetValue(socket,out var lamp)==true)
            return Mounted(scene,lamp);
        if(!float.IsFinite(Pixel.X) || !float.IsFinite(Pixel.Y) ||
           Pixel.X<0 || Pixel.Y<0 || Pixel.X>=scene.W || Pixel.Y>=scene.H)return null;
        int i=(int)Pixel.Y*scene.W+(int)Pixel.X;
        float gain=FloorExposure(scene,(int)Pixel.X,(int)Pixel.Y);
        if(Role==InteriorLightKind.Elevator)
            return new(new(Pixel.X+8,Pixel.Y+56,40),new Vector3(2.65f,1.71f,.77f)*gain,112,ReplacedLive:true) {Profile=MineSource.Indicator};
        if(Role==InteriorLightKind.Ladder)
            return new(new(Pixel.X,Pixel.Y+21,29),new Vector3(1.8f,2.45f,3.75f)*gain,136,ReplacedLive:true) {Profile=MineSource.Shaft};
        var source=face?.Sample(scene);
        if(Role==InteriorLightKind.Map && source==null)return null;
        // Stand clear of the wall along the camera ray. Preserve the
        // luminous pixel while keeping the light outside its own mesh.
        var p=source?.Point??ArtCamera.Surface(Pixel.X,Pixel.Y,Math.Max(14,scene.Terrain?.Height(i)??0)+4);
        // Leave room for the boulders beside the lamp without lifting
        // the filament so far that foreground rock shadows disappear.
        float lift=source.HasValue?4:3;
        p+=new Vector3(0,lift,lift);
        var power=source.HasValue?new Vector3(7.8f,5.61f,3.32f):new Vector3(4.75f,3.23f,1.84f);
        return new(p,power*gain,source.HasValue?208:192,ReplacedLive:true,FittedBulb:source.HasValue) {Profile=MineSource.Bulb};
    }

    internal Emitter? Fit(Scene scene,LampFace? face=null)
    {
        int x=(int)Pixel.X,y=(int)Pixel.Y;
        if(!scene.Frame.Indoors || !float.IsFinite(Pixel.X) || !float.IsFinite(Pixel.Y) ||
           Pixel.X<0 || Pixel.Y<0 || x>=scene.W || y>=scene.H)return null;
        var frame=scene.Frame;
        int key=y*scene.W+x;
        var anchor=frame.Sprites[frame.Owner[key]];
        if(anchor.FurnitureFoot.HasValue || anchor.Kind==Kind.Torch)return null;
        float support=scene.FootSupport(x,y);
        if(Role is InteriorLightKind.Fireplace or InteriorLightKind.SoloFire)
        {
            // Built-in hearths place a pair of warm sprites four units
            // apart one tile above the foot. Keep them in the open throat.
            float z=Math.Max(13+support,scene.Height[key]+3);
            var strength=Role==InteriorLightKind.SoloFire?new Vector3(.62f,.53f,.36f):new Vector3(.306f,.29f,.214f);
            return new(ArtCamera.Surface(Pixel.X,Pixel.Y,z),strength,68,ReplacedLive:true);
        }
        if(Role==InteriorLightKind.Cauldron)
            return new(ArtCamera.Surface(Pixel.X,Pixel.Y,5+support),new(.49f,.45f,.32f),48,ReplacedLive:true);

        if(face?.Sample(scene) is { } lamp)return lamp;
        // Unmarked pools of light are overhead, even if a table or
        // display stands under the pool. Never make the display emit.
        return new(new(Pixel.X,Pixel.Y+support,support+42),new(.09f,.082f,.07f),65,ReplacedLive:true);
    }

    // Stardew's subtractive darkness mask uses black for a white lamp.
    internal static Emitter? Modulate(Emitter? bulb,Vector3 mask,float alpha,float radius,bool cave=false)
    {
        if(bulb is not { } e || !(alpha>0 && radius>0) || !float.IsFinite(radius))return null;
        var power=(Vector3.One-mask)*alpha;
        if(power.LengthSquared()<.00001f)return null;
        return e with {Color=e.Color*power,Reach=Math.Clamp(e.Reach*MathF.Sqrt(radius),24,cave?208:114)};
    }
}

// Offsets are in source pixels in the named tile. Some bulbs straddle
// two atlas cells. Both halves name the same aperture in the world.
internal enum LampSurface { Bulb, Forge, Panel, Tank, Sign, Orb }
internal readonly record struct LampFace(int X,int Y,int Radius,LampSurface Surface=LampSurface.Bulb)
{
    internal static LampFace? Locate(string sheet,int columns,int tile,int left,int top)
    {
        string asset=Terrain.MapAsset(sheet);
        if(columns==32 && asset.Equals("townInterior",StringComparison.OrdinalIgnoreCase))
            return tile switch
            {
                1344 or 826=>new(left+8,top+6,4),             // wall lamps
                1297 or 1298=>new(left+(tile==1297?16:0),top+10,3), // oil lamp over a table
                664 or 665=>new(left+(tile==664?10:6),top+11,4),    // jukebox arches
                1410 or 1411=>new(left+8,top+(tile==1410?12:14),3,LampSurface.Panel),
                1382=>new(left+8,top+8,6,LampSurface.Sign),
                // The glowing bed and flame are a single animated aperture.
                >=1864 and <=1869=>new(left+((tile&1)==0?16:0),top+9,7,LampSurface.Forge),
                1318=>new(left,top+14,6,LampSurface.Tank),
                960=>new(left+8,top+11,5,LampSurface.Orb),
                _=>null
            };
        if(columns==32 && tile==1218 && asset.Equals("townInterior_2",StringComparison.OrdinalIgnoreCase))
            return new(left+8,top+13,5);
        if(columns==DungeonArt.Columns && DungeonArt.TerrainSheet("Maps/"+asset))
        {
            if(CaveLantern.Socket(tile) is { } mount)return mount.At(left,top);
            if(tile==48 && DungeonArt.Sheet("Maps/"+asset))return new(left+8,top+8,4);
        }
        if(columns==8 && tile is 3 or 72 or 74 && asset.Equals("SewerTiles",StringComparison.OrdinalIgnoreCase))
            return new(left+8,top+9,5);
        return null;
    }

    // The tile identifies a source. Measure the luminous area within it,
    // without turning bright paint on unrelated props into point lights.
    internal Emitter? Sample(Scene scene)
    {
        var frame=scene.Frame;
        Vector3 sum=default;
        float weight=0,cx=0,cy=0,spatial=0;
        for(int y=Math.Max(0,Y-Radius);y<Math.Min(scene.H,Y+Radius+1);y++)
        for(int x=Math.Max(0,X-Radius);x<Math.Min(scene.W,X+Radius+1);x++)
        {
            int a=y*scene.W+x;
            var art=frame.Sprites[frame.Owner[a]];
            if(art.FurnitureFoot.HasValue || art.Kind is Kind.Torch or Kind.Furniture)continue;
            int k=a*3;
            var rgb=new Vector3(frame.Rgb[k],frame.Rgb[k+1],frame.Rgb[k+2])/255;
            float w=Surface switch
            {
                LampSurface.Forge=>MathF.Max(0,rgb.X-.74f)*(1+2*rgb.Y),
                LampSurface.Panel=>Math.Max(rgb.X,Math.Max(rgb.Y,rgb.Z))-.32f,
                LampSurface.Tank=>Math.Min(rgb.Y,rgb.Z)-.54f,
                LampSurface.Sign or LampSurface.Orb=>Math.Max(rgb.X,rgb.Z)-.68f,
                _=>Math.Min(rgb.X,rgb.Y)-.71f
            };
            if(w<=0)continue;
            // The floor below the forge is already painted orange.
            // Include its tint but seat the source in the red opening.
            float mass=Surface==LampSurface.Forge?
                Math.Max(0,rgb.X-.74f)*Math.Max(0,rgb.X-rgb.Y-.28f):w;
            cx+=x*mass;cy+=y*mass;spatial+=mass;
            sum+=rgb*w;weight+=w;
        }
        // A single white specular pixel on a dark display is insufficient.
        if(weight<(Surface==LampSurface.Panel?.8f:.24f) || spatial<.24f)return null;
        int u=(int)MathF.Round(cx/spatial),v=(int)MathF.Round(cy/spatial);
        var hit=scene.Pick(u,v);
        var housing=frame.Sprites[frame.Owner[v*scene.W+u]];
        if(housing.FurnitureFoot.HasValue || housing.Kind is Kind.Torch or Kind.Furniture)return null;
        // Project out from the visible surface along the viewing ray,
        // preserving registration and clearing the lip of its housing.
        float clearance=Surface==LampSurface.Forge?8:4;
        Vector3 p=hit.Point+new Vector3(0,clearance,clearance);
        var tint=sum/weight;
        float gain=Surface switch
        {
            LampSurface.Forge=>.68f,LampSurface.Panel=>.47f,
            LampSurface.Sign or LampSurface.Tank=>.36f,_=>.54f
        };
        var color=Surface==LampSurface.Forge?tint:tint*tint;
        return new(p,color*gain,Surface==LampSurface.Forge?72:55,ReplacedLive:true);
    }
}
