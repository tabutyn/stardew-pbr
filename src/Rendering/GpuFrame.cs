using System.Numerics;

namespace StardewPBR;

// Position.w is shared by the camera buffer, the lighting pass and the
// probe sender pass. Other textures (lights, plots, panels) have their own ABI.
internal static class ReceiverTag
{
    internal const float Empty=0,Surface=1,Window=1.25f,Water=1.5f,Cliff=2,ClearRoof=2.5f,Actor=3,Patch=4;
    internal static bool Moving(float tag)=>tag>=Actor;
    internal static bool Roof(float tag)=>tag>Cliff && tag<=ClearRoof;
    internal static bool SendsLight(float tag)=>tag is not (Empty or Window or Water);
    internal static float Through(float transmission)=>Cliff+(ClearRoof-Cliff)*Math.Clamp(transmission,0,1);

    // Generated once with decimal points even on comma-decimal hosts.
    internal static readonly string Shader=FormattableString.Invariant($@"
const float rxEmpty={Empty:0.0##}, rxSurface={Surface:0.0##}, rxWindow={Window:0.0##},
    rxWater={Water:0.0##}, rxCliff={Cliff:0.0##}, rxClearRoof={ClearRoof:0.0##},
    rxActor={Actor:0.0##}, rxPatch={Patch:0.0##};
bool movingReceiver(float tag) {{ return tag>=rxActor; }}
bool sendingReceiver(float tag) {{ return tag!=rxEmpty && tag!=rxWindow && tag!=rxWater; }}
float roofTransmission(float tag) {{
    return tag>rxCliff && tag<=rxClearRoof ? (tag-rxCliff)/(rxClearRoof-rxCliff) : 0.;
}}
");
}

// The art camera and free camera have different visibility queries, but
// submit the same receivers, lights and world instances. No device objects
// cross to a scene worker. Positions retain the map's stored Z convention.
internal readonly record struct Receiver(Vector4 Position,Vector4 Normal,Vector4 Face,
    Vector4 Tint,Vector4 Glow,Vector4 SkyReflection)
{
    // SkyReflection.w is the height above local terrain for static
    // geometry. Dynamic poses use their support in Glow.w instead.
    internal const int Texels=6;
    // Static receivers use positive Glow.w for underwater ink and negative
    // for dry mine and window-room albedo (to reserve highlight headroom). Moving receivers
    // use it for the elevation of their support instead. All 24-bit
    // integers round-trip exactly and cost no additional texture reads.
    internal static float BedInk(Vector3 rgb)=>
        MathF.Round(rgb.X)+256*MathF.Round(rgb.Y)+65536*MathF.Round(rgb.Z);
    // A water receiver has no sign owner. Use the negative (non-owner)
    // range to keep reflection ink separate from fish, foam and bed light.
    internal static float MirrorInk(Vector3 rgb)=>-1-BedInk(Vector3.Clamp(rgb,Vector3.Zero,new Vector3(255)));
    // Both cameras resolve visibility before handing a surface to this
    // encoder. Only the gameplay patch needs a second underlying sample.
    static Receiver Encode(Vector3 p,float kind,Vector3 shading,Vector3 face,Material finish,
        in Options settings,Vector3 tint,float signOrMirror,Vector3 glow,float payload,Vector3 sky,float air)
    {
        var material=finish.Adjust(settings);
        return new(new(p,kind),new(shading,material.Metal),new(face,material.Rough),
            new(tint,signOrMirror),new(glow,payload),new(sky,air));
    }

    internal static Receiver Static(Scene scene,int owner,Vector3 point,Vector3 shading,Vector3 face,
        Material finish,in Options settings,Vector3 tint,Vector3 glow,float signOrMirror,
        bool cliff=false,bool wet=false,float ink=0,Vector3 sky=default,GpuFrame? frame=null)
    {
        if(frame?.Yard is { } yard)
        {
            var world=scene.Frame.World;
            float center=0;
            bool glass=false;
            if(frame.Eye.Y>0 && world.Fixtures.TryGetValue(owner,out var fixture) && fixture.Layout.Kind==FixtureKind.Window)
            {
                var art=scene.Frame.Sprites[owner];
                center=art.X+art.Width*.5f;
                glass=fixture.Pane((int)MathF.Floor(point.X)-art.X,(int)MathF.Floor(point.Y-point.Z)-art.Y);
            }
            else if(frame.Eye.Y<0 && world.RoomTrim.ContainsKey(owner))
                glass=world.FrontGlass.At(point,out center);
            if(glass && yard.View(point,frame.Eye,frame.Sky,center) is { } landscape)
                return Encode(point,ReceiverTag.Window,shading,face,finish,settings,tint,-1,landscape,0,default,0);
        }
        return Encode(point,cliff?ReceiverTag.Cliff:wet?ReceiverTag.Water:ReceiverTag.Surface,shading,face,finish,settings,tint,signOrMirror,glow,ink,sky,scene.AirHeight(owner,point.Z));
    }

    internal static Receiver Moving(Vector3 point,Vector3 shading,Vector3 face,Material finish,
        in Options settings,Vector3 tint,Vector3 glow,float support,bool patch=false,
        int poseKey=0,int texel=0)=>
        // Actors use neither a sign owner nor a static air height. Keep
        // these fields negative/nonreflective on the original camera.
        Encode(point,patch?ReceiverTag.Patch:ReceiverTag.Actor,shading,face,finish,settings,tint,-1-texel,glow,support,default,poseKey);

    // The range (2, 2.5] identifies a translucent static building in the
    // game camera. Keep the physical roof point for its share of the light.
    internal Receiver ThroughRoof(float transmission,float floor)=>transmission<=0?this:this with {
        Position=Position with {W=ReceiverTag.Through(transmission)},
        SkyReflection=new(0,0,0,Position.Z-floor)
    };

    internal static Receiver Background(Vector3 rgb)=>new(default,default,default,default,new(rgb,0),default);
}
internal readonly record struct Emitter(Vector3 Point,Vector3 Color,float Reach,int Exclude=int.MinValue,int Sign=-1,bool ReplacedLive=false,
    bool NightOnly=false,bool FittedBulb=false)
{
    internal MineSource Profile {get;init;}=MineSource.Automatic;
    internal byte Part {get;init;}=0;
    internal bool Hearth {get;init;}=false;
    internal bool Ceiling {get;init;}=false;
    internal float Gain(Sky sky)=>Ceiling?CeilingPanel.Gain(sky):NightOnly?sky.Night:1;
    internal bool Reaches(View v,Reconstruction scale,int margin=0)
    {
        var xy=ArtCamera.Project(Point);
        float r=MathF.Abs(Reach),dy=r*scale.ProjectedRadius;
        return xy.X+r>=v.X-margin && xy.Y+dy>=v.Y-margin &&
               xy.X-r<=v.X+v.Width+margin && xy.Y-dy<=v.Y+v.Height+margin;
    }

    internal static Emitter Fire(Scene scene,Vector2 t,bool campfire)
    {
        float z=scene.Terrain?.Support((int)t.X,(int)t.Y+1)??0;
        return new(new(t.X+.5f,t.Y+.5f+z,Lighting.TorchAltitude+z),
            new Vector3(1,.57f,.24f)*(campfire?Lighting.CampfireGain:1),Lighting.TorchReach,ReplacedLive:true) {Profile=campfire?MineSource.Fire:MineSource.Torch};
    }
    internal static Vector3 Smooth(Vector3 from,Vector3 to,double elapsed)=>
        // Sub-texel draw jitter changes the summation order of sign tiles.
        // Ignore floating point noise so an idle panel can finish baking.
        Vector3.DistanceSquared(from,to)<1e-10f?from:
        Vector3.DistanceSquared(from,to)<.00001f?to:Vector3.Lerp(from,to,1-MathF.Exp(-9*(float)Math.Max(0,elapsed)));
    // Integrate the drawn, alpha-tested flame frames. Clamp variation
    // in lit area to keep a single small ember from pulsing the room.
    internal static Vector3 FlameTint(Vector3 sum,Vector3 fallback)
    {
        float peak=Math.Max(sum.X,Math.Max(sum.Y,sum.Z));
        if(peak<=.01f)return fallback;
        float strength=Math.Clamp(.74f+peak*.005f,.78f,1.16f);
        return Vector3.Lerp(fallback,sum/peak*strength,.7f);
    }
    internal static Vector3 Sample(uint pixel)
    {
        if((pixel>>24)<192)return default;
        var rgb=new Vector3(pixel&255,(pixel>>8)&255,(pixel>>16)&255)/255;
        return rgb*MathF.Max(0,(MathF.Max(rgb.X,MathF.Max(rgb.Y,rgb.Z))-.2f)*1.25f);
    }
}
internal sealed class GpuFrame
{
    internal int Width,Height,Rows;
    internal Receiver[] Data=Array.Empty<Receiver>();
    internal const int Band=16;
    internal (int Left,int Right)[] Changes=Array.Empty<(int,int)>();
    internal bool Full=true,SurfaceChanged=true;
    internal int ScrollX,ScrollY,HeadX,HeadY;
    byte[] occupied=Array.Empty<byte>();
    internal int Address(int pixel)
    {
        if((HeadX|HeadY)==0 || pixel>=Width*Height)return pixel;
        int y=Math.DivRem(pixel,Width,out int x);
        return (x+HeadX)%Width+(y+HeadY)%Height*Width;
    }
    internal bool StaticAt(int pixel)=>occupied[pixel]==0;
    internal void Expose(int pixel,in Receiver value)
    {
        Data[Address(pixel)]=value;
        occupied[pixel]=0;
    }
    // Move just the view cache, in map-pixel units. World sheets and probe
    // addresses never change with this offset. Exposed strips are rebuilt.
    internal void Scroll(int x,int y)
    {
        ScrollX=x;ScrollY=y;
        SurfaceChanged=true;
        int d=x+y*Width;
        // The patch below the main view has independent addresses. Shift
        // only the one-byte occupancy mask, never the receiver records.
        HeadX=(HeadX+x+Width)%Width;
        HeadY=(HeadY+y+Height)%Height;
        Array.Copy(occupied,Math.Max(0,d),occupied,Math.Max(0,-d),Height*Width-Math.Abs(d));
    }
    internal long Revision;
    internal bool Mismatch(int pixel,int owner)=>ReceiverTag.Moving(Data[Address(pixel)].Position.W)!=(owner<0);
    internal void Edit(bool full)
    {
        Revision++;
        ScrollX=ScrollY=0;
        Full=SurfaceChanged=full;
        if(occupied.Length<Width*Rows)occupied=new byte[Width*Rows];
        if(full){HeadX=HeadY=0;return;}
        int count=(Rows+Band-1)/Band;
        if(Changes.Length<count)Changes=new (int,int)[count];
        Array.Fill(Changes,(Width,0),0,count);
    }
    internal void Store(int i,in Receiver value)
    {
        int index=Address(i);
        // A returning edge may match a record that survived in its ring
        // slot, even though the linear occupancy mask just scrolled.
        if(occupied.Length!=0)occupied[i]=(byte)(ReceiverTag.Moving(value.Position.W)?1:0);
        if(!Full)
        {
            ref readonly var old=ref Data[index];
            if(old==value)return;
            // Lamp motion, animated water tint and reflected art do not
            // change the ambient visibility of an otherwise static surface.
            if(old.Position!=value.Position || old.Face!=value.Face)SurfaceChanged=true;
            ref var band=ref Changes[i/Width/Band];
            int x=i%Width;
            band.Left=Math.Min(x,band.Left);
            band.Right=Math.Max(x+1,band.Right);
        }
        Data[index]=value;
    }
    Cutout[]? lastPose;
    internal ReadOnlySpan<Cutout> WindowActors=>lastPose;
    internal bool PoseChanged {get;private set;}
    internal ModelInstance[] Landscape=Array.Empty<ModelInstance>(),Moving=Array.Empty<ModelInstance>();
    internal readonly List<Emitter> Fixtures=new();
    internal Scene? World;
    internal Vector3 Focus
    {
        get
        {
            var p=Data[(Height/2)*Width+Width/2].Position;
            return p.W==ReceiverTag.Empty?Source:new(p.X,p.Y,p.Z);
        }
    }
    internal View? Window,ProbeView,WideProbeView;
    internal bool LiveSources;
    internal int CapturedCount,ReplaceableCount;
    internal Emitter[]? Presented;
    // A light just outside the direct footprint can still illuminate a
    // surface in the outermost interval.
    readonly List<Emitter> fringe=new();
    int appended;
    internal void CaptureCeiling()
    {
        if(World==null || Sky.Underground)return;
        foreach(var panel in World.Frame.World.Panels(Settings.Ceiling))
        foreach(var lamp in CeilingPanel.Samples(panel,Settings.Ceiling,World.PanelHeight))
        {
            CapturedCount++;
            CaptureFixture(lamp with {Color=lamp.Color*lamp.Gain(Sky)});
        }
    }
    internal void CaptureFixture(Emitter e)
    {
        if(Window is not View v || e.Reaches(v,Scale))Fixtures.Add(e);
        else if(e.Reaches(v,Scale,Sky.Underground || World?.Frame.Indoors==true?RoomTransport.Margin:RadianceCascades.Margin))fringe.Add(e);
    }
    // Resolve late, even for orbit frames prepared before a placement or removal.
    internal void ResolveLights()
    {
        if(appended>0)Fixtures.RemoveRange(Fixtures.Count-appended,appended);
        if(LiveSources && World?.LiveEmitters is { } lights && lights!=Presented)
        {
            CapturedCount+=lights.Length-ReplaceableCount;
            ReplaceableCount=lights.Length;
            Fixtures.RemoveAll(e=>e.ReplacedLive);
            fringe.RemoveAll(e=>e.ReplacedLive);
            foreach(var e in lights)CaptureFixture(e);
            Presented=lights;
        }
        appended=fringe.Count;
        if(appended>0)Fixtures.AddRange(fringe);
    }
    internal Vector3 Source,Ambient,Eye;
    internal Sky Sky;
    internal WindowLight Windows=WindowLight.Empty;
    // Glow.w on a moving receiver is the supporting elevation for its probe
    // lookup. Sample at its world footprint even when the sprite overlaps
    // a wall behind it. One terrain query per pose, independent of coverage.
    internal float[] Supports=Array.Empty<float>();
    internal Reconstruction Scale;
    internal bool Preview,InspectOcclusion,Shadows=true;
    internal float CursorGain=1;
    internal float OrbStretch=1;
    internal bool Isolated=>Settings.IsolateCeiling && World?.Frame.Indoors==true && !Sky.Underground;
    internal bool CursorLight=>CursorGain>0 && !Isolated;
    internal PixelPatch? Patch;
    internal RenderSettings Settings=new();
    internal Vector4[]? Menu;
    internal float MenuVisibility;
    MenuRelief? lastMenu;
    int lastVersion=-1;
    internal void Interface(MenuRelief menu,Vector2 pointer,float radius,float visibility)
    {
        Source=new(pointer,radius);
        Settings=RenderSettings.Current;
        MenuVisibility=visibility;
        Width=menu.Width;Height=Rows=menu.Height;
        if(menu==lastMenu && menu.Version==lastVersion)return;
        lastMenu=menu;lastVersion=menu.Version;
        if(Menu==null || Menu.Length!=2*menu.Cells.Length)Menu=new Vector4[2*menu.Cells.Length];
        for(int i=0;i<menu.Cells.Length;i++)
        {
            ref readonly var sample=ref menu.Cells[i];
            Menu[i*2]=new(sample.Ink?Vector3.Zero:sample.Normal,sample.Material.Metal);
            Menu[i*2+1]=new(sample.Material.Rough,sample.Coin?1:0,menu.Step,sample.Portrait?1+sample.Depth:0);
        }
        Revision++;
    }
    internal OutsideGround.SunPatch? Yard;
    // The mine shell is capped at the actual rock course. The raised
    // architectural roof belongs only to furnished interiors.
    internal int LightingRoof=>Sky.Underground?(int)MineLobbyArt.WallTop:World?.CeilingHeight??RoomTransport.Height;
    internal bool WindowRoom=>World is { } scene && (scene.Windows.Count>0 || scene.Frame.World.FrontGlass.Count>0);
    internal void Begin(Scene scene,Cutout[] actors,int width,int height,Vector3 source,Sky sky,
        Vector3 ambient,Vector3 eye,bool preview,PixelPatch? patch=null,bool shadows=true,float cursorGain=1)
    {
        Settings=RenderSettings.Current;
        if(Settings.IsolateCeiling && scene.Frame.Indoors && !sky.Underground)
        {
            sky=sky with {Beam=default,WindowSky=default,WindowGround=default,WindowBeam=default,
                FrontBeam=default,DiffuseSky=default,OutdoorExposure=0,Shutters=true};
            ambient=default;
            cursorGain=0;
        }
        Yard=sky.Shutters?null:scene.Frame.World.OutsideGround?.Illuminate(sky,scene.Frame.Reconstruction,shadows);
        bool front=sky.Direction.Y>0;
        var daylight=front?sky.FrontBeam:sky.WindowBeam;
        Windows=daylight==default || MathF.Abs(sky.Direction.Y)<WindowLight.ParallelEpsilon ? WindowLight.Empty :
            front?scene.Frame.World.FrontGlass:scene.Windows;
        if(Windows.Count>0)sky=sky with {Beam=daylight};
        CursorGain=cursorGain;
        // Walking toggles the subpixel patch as the foot crosses integer
        // texels. Retain capacity for the same window to avoid reallocating
        // all the camera images on every other step.
        int capacity=!preview && !Preview && scene==World && width==Width && height==Height?Rows:0;
        Width=width;Height=height;Source=source;Sky=sky;Ambient=ambient;Eye=eye;
        OrbStretch=scene.Frame.Reconstruction.ScreenStretch;
        Scale=scene.Frame.Reconstruction;Preview=preview;Shadows=shadows;InspectOcclusion=false;
        Patch=patch is {Width:>0}?patch:null;
        Rows=Math.Max(capacity,height+(Patch?.Height??0)/4);
        if(Data.Length<Rows*width)Data=new Receiver[Rows*width];
        if(preview)Edit(true);
        var landscape=scene.World.Landscape.Value;
        if(Supports.Length<actors.Length)Supports=new float[actors.Length];
        for(int i=0;i<actors.Length;i++)Supports[i]=scene.ActorSupport(actors[i]);
        PoseChanged=World!=scene || Landscape!=landscape || !PoseSnapshot.Same(lastPose,actors);
        if(PoseChanged)
        {
            Moving=scene.World.Instances(actors);
            PoseSnapshot.Store(ref lastPose,actors);
            Landscape=landscape;
        }
        Fixtures.Clear();fringe.Clear();appended=0;World=scene;Window=ProbeView=WideProbeView=null;LiveSources=false;Presented=null;CapturedCount=ReplaceableCount=0;
        if(Isolated)CaptureCeiling();
    }
}

internal sealed partial class Lighting
{
    readonly GpuFrame deferred=new();
    (int X,int Y,int W,int H,bool Fishing,Vector3 Haze,int Rows,bool Normals,bool Underground,bool Torches,bool Isolated,float Metal,float Roughness,bool Rgb) previousGrid;
    int previousFade,previousPatch;
    int[] lastOwners=Array.Empty<int>();
    Cutout[]? lastActors;
    internal int CachedActors {get;private set;}
    LightWindow? snapshot;
    internal GpuFrame Snapshot(int x,int y,Sky sky,float time,Options options,DisplayMode mode=DisplayMode.Lit)
    {
        snapshot??=new LightWindow(w,h);
        snapshot.View=new(0,0,w,h,x,y,mode,options.CursorGain);snapshot.Seconds=time;snapshot.Sky=sky;
        snapshot.Rings=default(CursorRipples.Field).WithImpact(map,time);
        PrepareLive(snapshot);
        return Receivers(snapshot,Array.Empty<Cutout>(),null,null,options);
    }
    internal GpuFrame Receivers(LightWindow window,Cutout[] poses,Action? lens,FruitLight? fruit,Options? snapshotOptions=null)
    {
        bool rgb=snapshotOptions.HasValue;
        var options=snapshotOptions??RenderSettings.Current.Lighting;
        var region=window.View;
        window.Actors=poses;
        window.Fruit=fruit;
        var patch=window.Patch;
        patch.Begin(region,poses);
        coverage.Build(region,poses);
        PrepareMirrors(window,poses,options.Shadows,options.Normals);
        lens?.Invoke();
        var sky=window.Sky.GetValueOrDefault();
        // Calibrated scenes already receive sky radiance through the volume
        // and atmospheric scattering at the eye. Do not turn the horizon
        // color into an emissive coating on the live camera's surfaces.
        var haze=calibration.Calibrated?Vector3.Zero:window.Sky==null?new Vector3(4,8,26)*(1-Options.Default.Daylight):
            sky.Horizon*.022f+new Vector3(10,13,17)*sky.Night;
        var previousYard=deferred.Yard;
        var previousSun=deferred.Sky;
        deferred.Begin(map,poses,region.Width,region.Height,window.Source,sky,window.Ambient,calibration.Eye,rgb,patch,options.Shadows,window.View.CursorGain);
        deferred.ProbeView=region;
        deferred.InspectOcclusion=region.Mode==DisplayMode.Occlusion;
        if(!deferred.Isolated && fruit is { } f)deferred.Fixtures.Add(new(f.Position,f.Color,-FruitLight.Radius));
        if(deferred.Isolated)options=options with {Torches=false};
        else if(options.Torches)window.Sources?.Emitters(deferred,window.PortalPower,region);
        var water=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(window.Water);
        var grid=(region.X,region.Y,region.Width,region.Height,window.Fishing,haze,deferred.Rows,options.Normals,sky.Underground,
            options.Torches,deferred.Isolated,options.Metal,options.Roughness,rgb);
        int dx=region.X-previousGrid.X,dy=region.Y-previousGrid.Y;
        var aligned=previousGrid;
        aligned.X=region.X;aligned.Y=region.Y;
        bool fresh=rgb || grid!=aligned || previousYard!=deferred.Yard ||
            Math.Abs(dx)*2>=region.Width || Math.Abs(dy)*2>=region.Height ||
            deferred.Yard!=null && (previousSun.WindowGround!=sky.WindowGround || previousSun.WindowSky!=sky.WindowSky);
        deferred.Edit(fresh);
        bool scroll=!fresh && (dx!=0 || dy!=0);
        if(scroll)deferred.Scroll(dx,dy);
        var fall=map.Frame.World.Fall;
        int phase=fall?.Phase(window.WaveSeconds)??0;
        bool opacityChanged=previousFade!=coverage.FadeVersion;
        previousFade=coverage.FadeVersion;
        if(!opacityChanged && !fresh && !scroll && !deferred.PoseChanged && water.IsEmpty && fall==null)return deferred;
        previousGrid=grid;
        int sample=0,j=0;
        CachedActors=0;
        int stride=region.Width,delta=dy*stride+dx;
        int first=scroll?Math.Max(-dx,0):0,end=scroll?stride-Math.Max(dx,0):stride;
        int count=stride*region.Height;
        if(lastOwners.Length<count)lastOwners=new int[count];
        // A contiguous run of empty owners in both frames cannot contain
        // a pose to draw or erase. Water, fades and newly exposed strips
        // still take the per-site path. Both snapshots are in camera order.
        int run=Vector<int>.Count;
        bool skip=!fresh && !opacityChanged && fall==null && Vector.IsHardwareAccelerated;
        for(int y=region.Y;y<region.Y+region.Height;y++)
        for(int x=region.X;x<region.X+region.Width;x++,j++)
        {
            if(skip && x-region.X>=first && x-region.X+run<=end &&
                (uint)(y-region.Y+dy)<(uint)region.Height &&
                (sample>=water.Length || water[sample].Index>=j+run) &&
                new Vector<int>(lastOwners,j+delta)==Vector<int>.Zero &&
                new Vector<int>(coverage.Owners,j)==Vector<int>.Zero)
            {
                x+=run-1;j+=run-1;
                continue;
            }
            int i=y*w+x,owner=coverage.Owners[j];
            bool wet=sample<water.Length && water[sample].Index==j;
            bool retained=!fresh && (!scroll || ((uint)(x-region.X+dx)<(uint)region.Width &&
                (uint)(y-region.Y+dy)<(uint)region.Height));
            if(retained && owner<0 && owner!=patch.Owner && !wet && !opacityChanged)
            {
                int old=lastOwners[j+delta];
                if(old<0 && old!=previousPatch && ReferenceEquals(lastActors![-1-old],poses[-1-owner]))
                {
                    CachedActors++;
                    continue;
                }
            }
            float through=rgb || wet || region.Mode!=DisplayMode.Lit?0:coverage.Through(i);
            if(retained && owner==0 && !wet && deferred.StaticAt(j) && fall?.Covers(x,y)!=true &&
                !(opacityChanged && (through>0 || ReceiverTag.Roof(deferred.Data[deferred.Address(j)].Position.W))))continue;
            if(owner==0 || owner==patch.Owner)
            {
                float z=map.Height[i];
                var m=map.Materials[i];
                Vector3 tint=Vector3.One,glow=haze,reflectedSun=default,bed=default;
                float reflection=-1;
                if(wet)
                {
                    ref readonly var surface=ref water[sample].Surface;
                    var image=ReflectionAt(j,surface,window.Fishing);
                    bed=surface.Apply(image,0,ref tint,ref glow,submerged,i);
                    reflection=Receiver.MirrorInk(image.Color*new Vector3(.76f,.90f,1)*surface.Coverage);
                    reflectedSun=image.Sun*new Vector3(.76f,.90f,1)*surface.Coverage;
                }
                if(rgb)
                {
                    uint ink=OrbitArt.Rgb(map.Frame,i);
                    tint*=new Vector3(ink&255,ink>>8&255,ink>>16&255);
                }
                // Water lighting follows the continuous wave field rather
                // than the repeating relief of each animated sprite tile.
                var shading=calibration.Normal(options.Normals?map.Normal[i]:map.SurfaceNormal[i]);
                if(wet && options.Normals && water[sample].Surface.Normal!=default)
                    shading=water[sample].Surface.Normal;
                int slot=owner==0?j:j+(region.Height-patch.Y)*region.Width;
                int id=map.Frame.Owner[i];
                bool sign=!deferred.Isolated && ModelLights.Finish(map,id,new(x+.5f,y+.5f+z,z),!wet,options.Torches,
                    null,ref tint,ref glow);
                var receiverFace=calibration.Normal(map.SurfaceNormal[i]);
                bool cliff=map.CliffFace(i);
                if(fall!=null && fall.Covers(x,y))
                {
                    // Replace the already composited native animation only
                    // inside its footprint. Restore the clean backing even
                    // on a frame whose current texel is transparent.
                    if(!rgb)
                    {
                        uint lower=OrbitArt.Rgb(map.Frame,i);
                        bed+=tint*new Vector3(lower&255,lower>>8&255,lower>>16&255);
                        tint=default;
                    }
                    if(fall.Sample(x,y,phase,out uint ink,out var p,out var flow) && p.Z>=z-.01f)
                    {
                        float remain=1-(ink>>24)/255f;
                        var color=new Vector3(ink&255,ink>>8&255,ink>>16&255);
                        tint*=remain;
                        bed=Vector3.Min(new(255),bed*remain+color);
                        reflectedSun*=remain;
                        glow=Vector3.Lerp(haze,glow,remain);
                        if(flow.Z<1 && RiverFall.SurfaceInk(ink))
                        {
                            z=p.Z;
                            shading=receiverFace=calibration.Normal(flow);
                            m=new(0,.18f);
                            cliff=false;
                        }
                    }
                }
                float materialInk=Receiver.BedInk(bed);
                if((sky.Underground || deferred.WindowRoom) && !rgb && !wet && materialInk==0)
                {
                    var pixels=map.Frame.Rgb;
                    materialInk=-(pixels[3*i]+256*pixels[3*i+1]+65536*pixels[3*i+2]);
                }
                var tile=Receiver.Static(map,id,ProbeSolids.PaintedPoint(map,id,x,y,z),shading,receiverFace,
                    m,options,tint,glow,sign?id:reflection,cliff,wet,materialInk,reflectedSun,deferred);
                if(through>0)tile=tile.ThroughRoof(through,coverage.CameraHeight(i));
                if(scroll && !retained)deferred.Expose(slot,tile);
                else deferred.Store(slot,tile);
            }
            if(wet)sample++;
            if(owner>=0)continue;
            var pose=poses[-1-owner];
            var face=pose.LocalNormal(x,y);
            var normal=pose.ShadingNormal(x,y,calibration,face);
            var finish=pose.MaterialAt(x,y);
            float height=coverage.Heights[j];
            var point=new Vector3(x+.5f,y+.5f+height,height)+pose.BodyOffset;
            deferred.Store(j,Receiver.Moving(point,calibration.Normal(normal),calibration.Normal(face),
                finish,options,Vector3.One,default,deferred.Supports[-1-owner],owner==patch.Owner,
                pose.PoseKey,pose.SourceTexel(x,y)));
        }
        Array.Copy(coverage.Owners,lastOwners,count);
        PoseSnapshot.Store(ref lastActors,poses);
        previousPatch=patch.Owner;
        return deferred;
    }
}
