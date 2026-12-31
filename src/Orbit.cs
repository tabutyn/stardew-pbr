using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Orthographic inspection camera. Keep a constant pixel scale while orbiting
// so edge-on sheets and the depth of the footprint can be compared directly.
internal readonly record struct Orbit(float Yaw,float Elevation)
{
    public bool Active=>Elevation!=0;
    public Orbit Approach(Orbit target,float fraction)
    {
        float yaw=(target.Yaw-Yaw+540)%360-180,pitch=target.Elevation-Elevation;
        return Max(Abs(yaw),Abs(pitch))<.04f?target:Rotate(yaw*fraction,pitch*fraction);
    }
    public Orbit Rotate(float yaw,float pitch)=>new(((Yaw+yaw)%360+360)%360,
        Math.Clamp((Active?Elevation:45)+pitch,15,85));
}

// Measure from mouse-down, not from the most recently rendered frame.
// A slow render can skip intermediate poses without losing mouse travel.
internal readonly record struct OrbitDrag(Orbit Start,int X,int Y)
{
    public bool Moved(int x,int y)=>Abs(x-X)>=4 || Abs(y-Y)>=4;
    public Orbit At(int x,int y)=>Start.Rotate((X-x)*.32f,(y-Y)*.25f);
}

// Immutable map patches shared by the art camera, free camera and lights.
internal sealed class WorldMesh
{
    internal readonly record struct Patch(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 N,bool UnderDeck,bool Unpainted=false,bool RockSide=false,bool PaintHiddenGround=false,bool Liquid=false,bool Transmits=false,uint FixtureInk=0);
    internal readonly List<Patch> Ground=new();
    internal int AssetStart,AssetEnd;
    internal readonly List<CliffWall> Walls=new();
    internal readonly Dictionary<Vector3,Vector3> CoastNormals=new();
    internal Scene? Source;
    internal readonly record struct Batch(int Start,int End,Vector3 Center,Vector3 Radius);
    internal readonly List<Batch> Batches=new();
    // The capture visits nearby columns together. Preserve draw order
    // while rejecting entire runs outside a zoomed inspection window.
    internal void Finish(Scene scene)
    {
        Batches.Clear();
        for(int i=0;i<Ground.Count;)
        {
            int start=i,end=Math.Min(i+32,Ground.Count);
            Vector3 lo=Ground[i].A,hi=lo;
            for(;i<end;i++)
            {
                var p=Ground[i];
                lo=Vector3.Min(lo,Vector3.Min(Vector3.Min(p.A,p.B),Vector3.Min(p.C,p.D)));
                hi=Vector3.Max(hi,Vector3.Max(Vector3.Max(p.A,p.B),Vector3.Max(p.C,p.D)));
            }
            Batches.Add(new(start,end,(lo+hi)*.5f,(hi-lo)*.5f));
        }
        Source=scene;
    }
}

// Owned by one serial orbit worker. Picks use the depth buffer, so
// normals and owner IDs are free to reuse once a frame has completed.
internal sealed class OrbitBuffers
{
    internal BedBuffer? Bottom;
    internal GpuFrame? Receivers;
    internal readonly ReflectionImage Reflections=new();
    internal readonly Vector3[] Normals;
    internal readonly int[] Owners;
    internal readonly bool[] Metal;
    internal OrbitBuffers(int length)
    {
        Normals=new Vector3[length];
        Owners=new int[length];
        Metal=new bool[length];
    }
}

internal sealed partial class Survey
{
    readonly int w,h,rw,rh;
    readonly float[] depth;
    readonly uint[] pixels;
    readonly float sin,cos,up,forward,scale,vertical;
    readonly bool normals,paint,artAngle,elevationMap;
    readonly Reconstruction calibration;
    readonly Orbit view;
    readonly DisplayMode channel;
    readonly bool materialChannel;
    internal SoilPaint? Soil {get;init;}
    internal SoilPaint? OriginalInk {get;init;}
    internal CursorRipples.Field Rings {get;init;}
    readonly Vector3 pivot,horizontal,down;
    readonly Vector2 anchor;
    WorldMesh? mesh;
    Scene scene=null!;
    Cutout? sheet;
    int owner=-1;
    float foundation;
    bool collecting;
    Timber timber;
    Vector3[]? fragmentNormal;
    int[]? fragmentOwner;
    bool[]? fragmentMetal;

    // Depth and selection live as long as the image being displayed.
    // The lighting scratch buffer is reused for reflections and the next
    // draw, and diagnostic channels do not necessarily light fragments.
    internal int[]? PickOwners {get;set;}
    Cutout[]? pickActors;
    int sheetPick=-1;
    internal Scene DisplayedScene=>scene;
    internal NoteSurface? SurfaceOwner(int x,int y)
    {
        if(PickOwners==null || SurfaceAt(x,y) is not Vector3 hit)return null;
        int id=PickOwners[y*rw+x],actor=ActorRays.Owner(0)-id;
        if(pickActors!=null && (uint)actor<pickActors.Length)
            return NoteSurface.Actor(pickActors[actor],scene.Frame.Area,actor);
        if(id<0)
        {
            int u=(int)Floor(hit.X),v=(int)Floor(hit.Y-hit.Z);
            if((uint)u<w && (uint)v<h)
            {
                int back=scene.Frame.Owner[v*w+u];
                if((uint)back<scene.Frame.Sprites.Length &&
                    scene.Frame.Sprites[back].Kind is Kind.Ground or Kind.Paving or Kind.Water or Kind.Ridge or Kind.Wood)
                    id=back;
            }
        }
        return NoteSurface.Static(scene,id,(uint)id<scene.Proxies.Length?scene.Proxies[id].Form.ToString():"Terrain");
    }

    public float Scale=>scale;
    public float[] Depth=>depth;

    public Survey(int w,int h,Orbit view,bool normals,uint[] pixels,float[]? reuse=null,
        OrbitLens? lens=null,WorldMesh? mesh=null,bool paint=true,
        Reconstruction calibration=default,bool elevationMap=false,DisplayMode channel=DisplayMode.Lit)
    {
        this.w=w;this.h=h;this.pixels=pixels;this.normals=normals;this.mesh=mesh;
        this.calibration=calibration;this.view=view;
        this.elevationMap=elevationMap;
        this.channel=channel;
        materialChannel=ReviewLayers.IsMaterial(channel);
        this.paint=paint && !normals && !elevationMap;
        artAngle=!elevationMap && view.Yaw==0 && view.Elevation==calibration.Pitch;
        rw=lens?.Width??w;rh=lens?.Height??h;
        depth=reuse??new float[rw*rh];
        sin=Sin(view.Yaw*PI/180);cos=Cos(view.Yaw*PI/180);
        up=elevationMap?1:Sin(view.Elevation*PI/180);forward=elevationMap?0:Cos(view.Elevation*PI/180);
        scale=lens?.Zoom??Min(w,h)/(Sqrt((float)w*w+(float)h*h)+32);
        vertical=elevationMap?scale:scale*calibration.PreviewStretch(cos,forward);
        horizontal=Vector3.Abs(new Vector3(cos,-sin,0))*scale;
        down=Vector3.Abs(new Vector3(sin*up,cos*up,-forward*calibration.ZScale))*vertical;
        pivot=lens?.Pivot??new(w*.5f,h*.5f,0);
        anchor=lens?.Anchor??new(w*.5f,h*.5f);
    }

    public Vector3 Project(Vector3 p)
    {
        var v=calibration.Physical(p-pivot);
        float d=v.X*sin+v.Y*cos;
        return new(anchor.X+scale*(v.X*cos-v.Y*sin),anchor.Y+vertical*(d*up-v.Z*forward),d*forward+v.Z*up);
    }

    Vector3 Unproject(int x,int y,float z)
    {
        float a=(x+.5f-anchor.X)/scale,b=(y+.5f-anchor.Y)/vertical;
        float d=b*up+z*forward;
        return pivot+calibration.Stored(new Vector3(a*cos+d*sin,d*cos-a*sin,z*up-b*forward));
    }

    public Vector3? SurfaceAt(int x,int y)
    {
        if((uint)x>=rw || (uint)y>=rh)return null;
        float z=depth[y*rw+x];
        return float.IsFinite(z)?Unproject(x,y,z):null;
    }

    // The presented depth buffer stays paired with the displayed image
    // while the worker fills the next one. Measure a small sphere in
    // camera space so the ring narrows on slopes and stops at depth gaps.
    internal bool CursorStamp(int x,int y,Span<byte> stamp)
    {
        const int size=Scene.CursorStampSize,half=size/2;
        stamp.Clear();
        if((uint)x>=rw || (uint)y>=rh || !float.IsFinite(depth[y*rw+x]))return false;
        float center=depth[y*rw+x],dy=scale/vertical;
        for(int v=Math.Max(-half,-y);v<=Math.Min(half,rh-1-y);v++)
        for(int u=Math.Max(-4,-x);u<=Math.Min(4,rw-1-x);u++)
        {
            float z=(depth[(y+v)*rw+x+u]-center)*scale;
            float d=u*u+v*v*dy*dy+z*z;
            if(d is >=4 and <=18)
                stamp[(v+half)*size+u+half]=(byte)(d is >=7 and <=12?2:1);
        }
        return true;
    }

    // Only read between completed draws. The worker reuses the normal
    // and owner buffers, while the visible depth remains double buffered.
    internal Contact? LightContact(int x,int y)
    {
        if(fragmentNormal==null || fragmentOwner==null || SurfaceAt(x,y) is not Vector3 point)return null;
        int i=y*rw+x,id=fragmentOwner[i];
        if(id==-2 || fragmentNormal[i].LengthSquared()<.01f)return null;
        var shape=(uint)id<scene.Proxies.Length?scene.Proxies[id].Form:Form.Plane;
        return new Contact(point,fragmentNormal[i],shape,id){Calibration=calibration};
    }

    // Project the cursor ray back onto the undisturbed receiver. A crest
    // must not kick the pointer out of the water or drag its own source.
    internal Vector3 WaterHit(Vector3 hit)
    {
        if(up<.05f || scene.Water==null || Rings.Tide==0 && (!Rings.Active || !Rings.Reaches(hit,hit)))return hit;
        foreach(int level in scene.Water.Levels)
        {
            float dz=hit.Z-level;
            if(level!=TidalArt.BeachWater && !Rings.Active)continue;
            if(Abs(dz)>(Rings.Active?CursorRipples.Amplitude:0)+Rings.Tide+.01f)continue;
            float run=dz*calibration.ZScale*forward/up;
            Vector3 rest=new(hit.X-sin*run,hit.Y-cos*run,level);
            if(CursorRipples.Wet(scene,rest) && CursorRipples.Wet(scene,hit with { Z=level }))return rest;
        }
        return hit;
    }

    static uint Pack(Vector3 c)=>0xff000000u|(uint)c.X|((uint)c.Y<<8)|((uint)c.Z<<16);
    uint Shade(Vector3 normal,float z)
    {
        normal=calibration.Normal(normal);
        if(normals)return Pack(Scene.EncodeNormal(normal));
        z*=calibration.ZScale;
        float v=112+Vector3.Dot(normal,new Vector3(-47,33,71))+Min(34,z*.48f);
        return Clay(v);
    }

    static uint Clay(float v)=>Pack(new(v*.91f,v*.98f,v*1.06f));

    // Only the stationary terrain is cached. No graphics resources are touched.
    public static WorldMesh Prepare(Scene scene)=>scene.World.Ground.Value;

    internal static WorldMesh Assemble(Scene scene)
    {
        var mesh=new WorldMesh();
        var setup=new Survey(scene.W,scene.H,new Orbit(0,scene.Frame.Reconstruction.Pitch),false,Array.Empty<uint>(),
            Array.Empty<float>(),mesh:mesh,calibration:scene.Frame.Reconstruction);
        setup.collecting=true;
        setup.BuildGround(scene);
        mesh.Finish(scene);
        return mesh;
    }

    OrbitBuffers? scratch;
    internal GpuFrame? Deferred {get;private set;}
    internal void Reuse(OrbitBuffers scratch)
    {
        if(scratch.Normals.Length!=rw*rh)throw new ArgumentException("Mismatched survey buffers");
        this.scratch=scratch;
        fragmentNormal=scratch.Normals;
        fragmentOwner=scratch.Owners;
        fragmentMetal=scratch.Metal;
    }

    FishLayer? normalFish;
    int firstRow,endRow;
    static readonly ParallelOptions lightWorkers=new(){MaxDegreeOfParallelism=Math.Clamp(Environment.ProcessorCount-4,2,8)};
    public void Draw(Scene scene,Cutout[]? actors=null,OrbitLight? light=null)
    {
        int bands=mesh!=null && rw*rh>=32768 ? Math.Clamp(Environment.ProcessorCount-3,1,4) : 1;
        DrawBands(scene,actors,light,bands);
    }

    internal void DrawBands(Scene scene,Cutout[]? actors,OrbitLight? light,int bands)
    {
        if(PickOwners!=null)pickActors=actors;
        this.scene=scene;owner=-1;sheet=null;firstRow=0;endRow=rh;
        if(paint && light!=null && !materialChannel && channel!=DisplayMode.Original)
        {
            fragmentNormal??=new Vector3[rw*rh];
            fragmentOwner??=new int[rw*rh];
            fragmentMetal??=new bool[rw*rh];
            Array.Clear(fragmentMetal);
        }
        else fragmentNormal=null;
        Array.Fill(depth,float.NegativeInfinity);
        Array.Fill(pixels,0xff221c17u);
        if(mesh?.Source!=scene)mesh=Prepare(scene);
        normalFish=null;
        if(WaterMode!=WaterView.Hidden && (normals || materialChannel) && scene.Water is {Fish.Length:>0} water)
        {
            var eyeRay=calibration.Stored(new(sin*forward,cos*forward,up));
            normalFish=new FishLayer();
            normalFish.RenderNormals(scene,null,eyeRay,water.SwimTime);
        }
        // Split the screen, not the scene. Each strip traverses the same
        // primitives in the same order. The mutable drawing cursor stays
        // private and only this strip can write its color and depth rows.
        var signs=scene.Signs;
        if(bands==1)Raster(actors,signs);
        else Parallel.For(0,bands,new ParallelOptions{MaxDegreeOfParallelism=bands},i=>{
            var strip=(Survey)MemberwiseClone();
            strip.firstRow=rh*i/bands;
            strip.endRow=rh*(i+1)/bands;
            strip.Raster(actors,signs);
        });
        var eye=new Vector3(sin*forward,cos*forward,up);
        var fish=WaterMode==WaterView.Hidden || fragmentNormal==null?null:light?.Underwater(eye);
        ThroughWater(fish);
        DrawFall();
        if(fragmentNormal==null || light==null)
        {
            DrawGlazing();
            return;
        }
        // Lighting runs only once per opaque pixel after depth testing. Discarded
        // faces and buried terrain cost no shadow rays.
        // Composite through visible water only. The depth buffer continues
        // to describe the surface that catches the lamp and its ripples.
        bool Below(int id,Vector3 p,out (Vector3 Color,Vector3 Transmission) sample)
        {
            sample=default;
            if(WaterMode==WaterView.Hidden || id!=-1 || fish==null)return false;
            // Project through the undisturbed surface, then bend the
            // transmitted ray by the local slope, never by whole rows.
            var rest=WaterHit(p);
            int x=(int)Floor(rest.X),y=(int)Floor(rest.Y-rest.Z);
            if((uint)x>=w || (uint)y>=h)return false;
            int i=y*w+x;
            if(Abs(rest.Z-scene.Height[i])>.001f || !scene.Water!.Receiver(i))return false;
            var below=fish.Through(i,w,Reflections.SubmergedShift(scene.Water.WakeBend(i,Rings)));
            sample=(below.Color,new Vector3(below.Open));
            return true;
        }
        if(GpuComposite.Active)
        {
            // The camera supplies only visible material samples. A single
            // compositor lights both these and the native sprite camera.
            DrawGlazing();
            var target=Deferred=scratch==null?new GpuFrame():scratch.Receivers??=new GpuFrame();
            light.Begin(target,rw,rh,eye,actors);
            target.InspectOcclusion=channel==DisplayMode.Occlusion;
            Parallel.For(0,rh,lightWorkers,y=>
            {
                for(int x=0;x<rw;x++)
                {
                    int i=y*rw+x;
                    var rgb=Rgb(pixels[i]);
                    if(!float.IsFinite(depth[i]) || fragmentOwner![i]==-2)
                    {
                        target.Data[i]=Receiver.Background(rgb);
                        continue;
                    }
                    var point=Unproject(x,y,depth[i]);
                    int id=fragmentOwner[i];
                    var face=fragmentNormal[i];
                    var normal=light.Painted(point,face,id);
                    bool metal=fragmentMetal![i];
                    var glow=Vector3.Zero;
                    if(Below(id,point,out var below))
                    {
                        rgb*=below.Transmission;
                        glow+=below.Color;
                    }
                    if(WaterMode!=WaterView.Hidden && Rings.Active && id==-1 && Abs(face.Z-1)>.0001f)
                    {
                        float rise=point.Z-WaterHit(point).Z;
                        rgb*=Reflections.WakeGain(rise);glow+=Reflections.Glint(3*Max(0,rise)/CursorRipples.Amplitude);
                    }
                    bool sign=(uint)id<scene.Proxies.Length && scene.Proxies[id].Art.Design==Design.MapMarket &&
                        ModelLights.JojaPanel(point.X-scene.Proxies[id].Art.X,point.Y-point.Z-scene.Proxies[id].Art.Y);
                    if(sign && light.Settings.Torches)glow+=ModelLights.SignLight(rgb);
                    int actor=ActorRays.Owner(0)-id;
                    float support=0;
                    var finish=metal?new Material(.86f,.24f):new Material(0,.9f);
                    int sx=(int)Floor(point.X),sy=(int)Floor(point.Y-point.Z);
                    if(actors!=null && (uint)actor<actors.Length)
                    {
                        support=target.Supports[actor];
                        finish=actors[actor].SurfaceFinish(pixels[i],metal);
                    }
                    else if(id==-1 && scene.Frame.Swatch!=null && (uint)sx<scene.W && (uint)sy<scene.H &&
                        scene.Ground[sy*scene.W+sx] && Abs(point.Z-scene.Height[sy*scene.W+sx])<=1)
                        finish=scene.Materials[sy*scene.W+sx];
                    else if(id==-1 && face.Y+face.Z>.001f && scene.Terrain is {Landscape:not null} land &&
                        land.LayerMaterial(sx,sy,out var surface))finish=surface;
                    else if(!metal && id>=0 && (uint)sx<scene.W && (uint)sy<scene.H)
                    {
                        int src=sy*scene.W+sx;
                        if(scene.Frame.Owner[src]==id && Abs(point.Z-scene.Height[src])<=1)finish=scene.Materials[src];
                    }
                    if(face.Y>.45f && (uint)id<scene.Proxies.Length && scene.Proxies[id].Art.Kind==Kind.Furniture)
                    {
                        float glass=ModelLights.Glass(scene.Frame,id,sx,sy,target.Sky.PaneDarkness,out var emitted);
                        glow+=emitted+rgb*(glass*.71f);
                        rgb*=1-glass;
                    }
                    target.Data[i]=new(new(point,id<=-3?3:1),new(normal,finish.Metal*light.Metal),
                        new(calibration.Normal(face),finish.Rough+light.Roughness),new(rgb,sign?id:-1),new(glow,support),new(Vector3.Zero,scene.AirHeight(id,point.Z)));
                }
            });
            if(WaterMode!=WaterView.Hidden && scene.Water is {Levels.Length:1,Bed.Patches.Count:>0})ReflectChannel(actors,light);
            return;
        }
        Parallel.For(0,rh,lightWorkers,y=>
        {
            for(int x=0;x<rw;x++)
            {
                int i=y*rw+x;
                if(!float.IsFinite(depth[i]) || fragmentOwner![i]==-2)continue;
                var point=Unproject(x,y,depth[i]);
                uint color=pixels[i];
                var rgb=new Vector3(color&255,color>>8&255,color>>16&255);
                var factor=light.Exposure(point,fragmentNormal[i],fragmentOwner[i]);
                var glint=fragmentMetal![i]?light.HandleGlint(point,fragmentNormal[i],eye,fragmentOwner[i]):Vector3.Zero;
                var lit=rgb*factor+glint;
                if(Below(fragmentOwner[i],point,out var below))
                    lit=lit*below.Transmission+below.Color;
                if(WaterMode!=WaterView.Hidden && Rings.Active && channel==DisplayMode.Lit && fragmentOwner[i]==-1 && Abs(fragmentNormal[i].Z-1)>.0001f)
                {
                    // The triangles already supply the lamp normal. Use
                    // their actual height for a narrow crest highlight.
                    float rise=point.Z-WaterHit(point).Z;
                    lit=lit*Reflections.WakeGain(rise)+Reflections.Glint(3*Max(0,rise)/CursorRipples.Amplitude);
                }
                pixels[i]=Pack(Vector3.Min(new Vector3(255),lit));
            }
        });
        if(WaterMode!=WaterView.Hidden && scene.Water is {Levels.Length:1,Bed.Patches.Count:>0})ReflectChannel(actors,light);
        DrawGlazing();
    }

    // Reflect the inspection camera across a single water plane. Use
    // independent depth so the reflection can never win a cursor pick.
    // The main pass is already shaded, so its lighting scratch is free.
    void ReflectChannel(Cutout[]? actors,OrbitLight light)
    {
        var water=scene.Water!;
        int level=water.Levels[0];
        int first=rh,last=0;
        var z=System.Buffers.ArrayPool<float>.Shared.Rent(rw*rh);
        var ink=System.Buffers.ArrayPool<uint>.Shared.Rent(rw*rh);
        try
        {
            Array.Fill(z,float.PositiveInfinity,0,rw*rh);
            for(int y=0;y<rh;y++)
            for(int x=0;x<rw;x++)
            {
                int i=y*rw+x;
                if(fragmentOwner![i]!=-1 || !float.IsFinite(depth[i]))continue;
                var p=Unproject(x,y,depth[i]);
                if(Abs(p.Z-level)>.001f && (!Rings.Active || Abs(p.Z-level)>CursorRipples.Amplitude+.01f ||
                    !CursorRipples.Wet(scene,p with { Z=level })))continue;
                int u=(int)Floor(p.X),v=(int)Floor(p.Y-level);
                if((uint)u>=w || (uint)v>=h || !water.Receiver(v*w+u))continue;
                int row=rh-1-y;
                z[row*rw+x]=float.NegativeInfinity;
                first=Math.Min(first,row);
                last=Math.Max(last,row+1);
            }
            if(first>=last)return;
            var lens=new OrbitLens(rw,rh,new(pivot.X,pivot.Y,2*level-pivot.Z),new(anchor.X,rh-anchor.Y),scale);
            var mirror=new Survey(w,h,new(view.Yaw,-view.Elevation),false,ink,z,lens,mesh,calibration:calibration){
                scene=scene,firstRow=first,endRow=last,fragmentOwner=fragmentOwner,
                fragmentNormal=fragmentNormal,fragmentMetal=fragmentMetal
            };
            if(mesh==null)mirror.BuildGround(scene);
            mirror.Raster(actors,Array.Empty<Cutout>());
            var image=scratch?.Reflections??new ReflectionImage();
            image.Begin(rw,first,last);
            Parallel.For(first,last,lightWorkers,y=>
            {
                for(int x=0;x<rw;x++)
                {
                    int j=y*rw+x;
                    if(float.IsPositiveInfinity(z[j]))continue;
                    int i=(rh-y-1)*rw+x;
                    var point=Unproject(x,rh-1-y,depth[i]);
                    // First resolve the unbroken planar image, then offset
                    // the filtered result along the wake in mirror space.
                    var hit=mirror.SurfaceAt(x,y);
                    Vector3 color=light.Horizon;
                    float mix=.21f;
                    if(hit is Vector3 p)
                    {
                        color=Rgb(ink[j])*(Deferred?.Ambient??light.Exposure(p,fragmentNormal![j],fragmentOwner![j]));
                        mix=.66f/(1+Abs(p.Z-level)*.018f);
                    }
                    int source=(int)Floor(point.X)+(int)Floor(point.Y-level)*w;
                    int actor=ActorRays.Owner(0)-fragmentOwner![j];
                    bool farmer=hit.HasValue && actors!=null && (uint)actor<actors.Length && actors[actor].IsFarmer;
                    image.Set(j,MirrorRay.From(color,default,mix,water.Clearance(source),farmer));
                }
            });
            image.BlurRows();
            Parallel.For(first,last,lightWorkers,y=>
            {
                for(int x=0;x<rw;x++)
                {
                    int j=y*rw+x;
                    if(float.IsPositiveInfinity(z[j]))continue;
                    int i=(rh-y-1)*rw+x;
                    var point=Unproject(x,rh-1-y,depth[i]);
                    int source=(int)Floor(point.X)+(int)Floor(point.Y-level)*w;
                    Vector2 offset=default;
                    if(Rings.Active && water.Clearance(source)>2)
                    {
                        var bend=water.WakeBend(source,Rings);
                        var shift=Reflections.ReflectionShift(bend);
                        offset=new(scale*(cos*shift.X-sin*shift.Y),-vertical*up*(sin*shift.X+cos*shift.Y));
                    }
                    var ray=image.At(j,offset);
                    float strength=WaterMode==WaterView.Transparent?.15f:1;
                    var reflected=ray.Color*new Vector3(.76f,.90f,1)*strength;
                    var transmission=Vector3.Lerp(Vector3.One,water.Tint(source),strength)*(1-ray.Mix*strength);
                    if(Deferred!=null)
                    {
                        ref var input=ref Deferred.Data[i];
                        input=input with {
                            Position=new Vector4(input.Position.X,input.Position.Y,input.Position.Z,1.5f),
                            Tint=new Vector4(new Vector3(input.Tint.X,input.Tint.Y,input.Tint.Z)*transmission,Receiver.MirrorInk(reflected)),
                            Glow=input.Glow*(1-ray.Mix*strength)+new Vector4(reflected,0)
                        };
                        continue;
                    }
                    pixels[i]=Pack(Vector3.Min(new Vector3(255),Rgb(pixels[i])*transmission+reflected));
                }
            });
        }
        finally
        {
            System.Buffers.ArrayPool<float>.Shared.Return(z);
            System.Buffers.ArrayPool<uint>.Shared.Return(ink);
        }

    }

    static Vector3 Rgb(uint c)=>new(c&255,c>>8&255,c>>16&255);
    bool InView(Vector3 point,Vector3 radius)
    {
        var center=Project(point);
        float dx=Vector3.Dot(horizontal,radius)+1,dy=Vector3.Dot(down,radius)+1;
        return center.X>=-dx && center.X<=rw+dx && center.Y>=firstRow-dy && center.Y<=endRow+dy;
    }

    // The ends of an assembly are cuts through a larger landscape.
    // Continue the meadow below the exposed shelf, never a side wall.
    // Only cast onto the lower plane where the real mesh left open sky.
    void CliffFloor()
    {
        if(w<16 || h<16)return;
        uint flat=Shade(Vector3.UnitZ,0);
        for(int y=firstRow;y<endRow;y++)
        {
            float z=((y+.5f-anchor.Y)/vertical*forward-pivot.Z*calibration.ZScale)/up;
            for(int x=0;x<rw;x++)
            {
                int i=y*rw+x;
                if(float.IsFinite(depth[i]))continue;
                var p=Unproject(x,y,z);
                if(p.X<0 || p.X>=w || p.Y<0 || p.Y>=h)continue;
                // The southwest tile is grass on all four assemblies.
                int u=(int)p.X&15,v=h-16+((int)p.Y&15);
                uint ink=paint?OrbitArt.Sample(scene,-1,null,u,v):flat;
                pixels[i]=materialChannel?MaterialPixel(-1,u,v,ink,false):ink;
                depth[i]=z;
                if(PickOwners!=null)PickOwners[i]=-1;
                if(fragmentNormal==null)continue;
                fragmentNormal[i]=Vector3.UnitZ;
                fragmentOwner![i]=-1;
            }
        }
    }

    void Raster(Cutout[]? actors,Cutout[] signs)
    {
        if(mesh!=null)
        {
            foreach(var batch in mesh.Batches)
            {
                if(!InView(batch.Center,batch.Radius+(Rings.Active?new Vector3(0,0,CursorRipples.Amplitude):Vector3.Zero)))continue;
                for(int j=batch.Start;j<batch.End;j++)
                {
                    var p=mesh.Ground[j];
                    Quad(p.A,p.B,p.C,p.D,p.N,p.UnderDeck,p.Unpainted,p.RockSide,p.PaintHiddenGround,p.Liquid,p.Transmits,p.FixtureInk);
                }
            }
        }
        if(!artAngle && scene.Frame.World.PortalStone!=null)DrawPortal();
        // The Town sheet and the outdoor sheet overlap in Front and
        // AlwaysFront. At the game angle use the captured owner and its
        // actual pick depth. Rotate either kind of tree as normal in orbit.
        bool townCrowns=artAngle && (paint || normals) && scene.Frame.World.TownPlants!=null;
        bool Crown(int id)=>townCrowns && (uint)id<scene.Proxies.Length &&
            scene.Frame.Sprites[id].Kind==Kind.Canopy;
        for(int id=0;id<scene.Proxies.Length;id++)
        {
            var p=scene.Proxies[id];
            if(Crown(id))continue;
            if(elevationMap && p.Art.Kind is not (Kind.Ridge or Kind.Ledge or Kind.DiagonalRidge or Kind.DescendingRidge) &&
               p.Art.Design!=Design.IslandSuspension && !GorgeBridge.Model(p.Art.Design))continue;
            if(scene.Frame.World.FenceOwners.Contains(id) || scene.Frame.World.Signs.ContainsKey(id))continue;
            if(artAngle && (paint || normals && scene.HasRelief(id)) && p.Mesh?.NativeContacts==true)continue;
            if(!Placed(scene,p))continue;
            float support=scene.Support(p);
            float level=support+p.Lift;
            if(p.Mesh is { } solid)
            {
                var offset=Placement(p,level);
                if(!(artAngle && paint && scene.Frame.World.RoomTrim.ContainsKey(id)) &&
                    !InView(solid.Center+offset,solid.Radius))continue;
            }
            else
            {
                int mid=p.Art.X+p.Art.Width/2;
                var center=Project(new(mid,p.Front+support,support));
                float extent=p.Width+p.Span+p.Depth+p.Lift+8;
                if(center.X < -scale*extent || center.X>rw+scale*extent ||
                   center.Y < firstRow-vertical*extent || center.Y>endRow+vertical*extent)continue;
            }
            owner=id;foundation=level;
            Solid(p,support);
            if(!artAngle && p.Art.Design==Design.MapCarpenter)
                RoofVane(Placement(p,level),p.Width/160f);
        }
        if(elevationMap)return;
        foreach(var part in scene.Fences.Parts)
            if(!artAngle || !paint || !scene.Fences.UsesNativeWood(part.Owner))Bar(part);
        if(!townCrowns && artAngle && (paint || normals) &&
            (scene.Fences.HasNativeWood || Array.Exists(scene.Proxies,p=>p.Mesh?.NativeContacts==true)))
            NativeSurfaces();
        timber=default;owner=-1;
        foreach(var s in scene.Sheets)
        {
            if(Crown(s.ProxyOwner))continue;
            sheetPick=s.ProxyOwner;
            Panel(s);
        }
        sheetPick=-1;
        if(townCrowns)
        {
            sheet=null;
            NativeSurfaces(true);
        }
        if(actors!=null)
        for(int i=0;i<actors.Length;i++)
        {
            owner=ActorRays.Owner(i);
            Panel(actors[i]);
        }
        sheet=null;
        var land=scene.Terrain;
        var jungle=scene.Frame.World.Jungle;
        if(artAngle && paint && !materialChannel && (land?.HasOrbitBackdrop==true || jungle!=null))
            for(int y=firstRow;y<endRow;y++)
            for(int x=0;x<rw;x++)
            {
                int i=y*rw+x;
                int sx=(int)Floor(pivot.X+(x+.5f-anchor.X)/scale);
                int sy=(int)Floor(pivot.Y-pivot.Z+(y+.5f-anchor.Y)/scale);
                if((uint)sx>=w || (uint)sy>=h)continue;
                int source=sy*w+sx;
                bool overlay=jungle?[source]==JunglePaint.Matte;
                if(!overlay && (float.IsFinite(depth[i]) || land?.OrbitBackdropAt(sx,sy)!=true))continue;
                if(scene.Frame.World.RoomTrim.Count>0 && !overlay &&
                    scene.Frame.Sprites[scene.Frame.Owner[source]].Kind is not (Kind.Ground or Kind.Paving or Kind.Wood))
                    continue;
                pixels[i]=OrbitArt.Rgb(scene.Frame,source);
                if(overlay && fragmentOwner!=null)fragmentOwner[i]=-2;
            }
        owner=-2; // output markers are UI and cannot cast shadows
        foreach(var sign in signs)
        {
            owner=sign.OrchardFruit?-1:-2;
            Panel(sign);
        }
        sheet=null;
        if(scene.Frame.World.CliffYard && !artAngle && up>.001f)CliffFloor();
    }

    void NativeSurfaces(bool townCrowns=false)
    {
        for(int y=firstRow;y<endRow;y++)
        for(int x=0;x<rw;x++)
        {
            int sx=(int)Floor(pivot.X+(x+.5f-anchor.X)/scale);
            int sy=(int)Floor(pivot.Y-pivot.Z+(y+.5f-anchor.Y)/scale);
            if((uint)sx>=w || (uint)sy>=h)continue;
            int i=sy*w+sx,id=scene.Frame.Owner[i];
            bool crown=townCrowns && scene.Frame.Sprites[id].Kind==Kind.Canopy;
            if(!crown && !scene.Fences.UsesNativeWood(id) && scene.Proxies[id].Mesh?.NativeContacts!=true)continue;
            if(normals && !crown && !scene.HasRelief(id))continue;
            // Preserve the capture's paint order with the same fitted
            // depth as live picking. Rotated views use the physical mesh.
            var sprite=scene.Frame.Sprites[id];
            bool metal=MachinePaint.MetalTexel(sprite.Design,sprite.Width,sx-sprite.X,sprite.Y+sprite.Height-sy);
            if(scene.Proxies[id].Mesh is { Mineral:not Boulder.None } stone)
                metal=FieldStone.Polished(stone.Mineral,OrbitArt.Rgb(scene.Frame,i));
            if(ArchitecturalRelief.HasPolish(sprite.Design))
                metal=ArchitecturalRelief.Polished(sprite.Design,OrbitArt.Rgb(scene.Frame,i),sx-sprite.X,sy-sprite.Y);
            var n=scene.HasRelief(id) && fragmentNormal!=null?scene.SurfaceNormal[i]:scene.Normal[i];
            NativePixel(x,y,scene.Height[i],n,OrbitArt.Rgb(scene.Frame,i),id,true,metal);
        }
    }

    void NativePixel(int x,int y,float z,Vector3 normal,uint ink,int id,bool authoredOrder,bool metal=false)
    {
        float worldY=pivot.Y-pivot.Z+(y+.5f-anchor.Y)/scale+z;
        float d=Project(new(pivot.X,worldY,z)).Z;
        int i=y*rw+x;
        if(!authoredOrder && d<=depth[i])return;
        depth[i]=d;
        if(PickOwners!=null)PickOwners[i]=id==-1 && sheetPick>=0?sheetPick:id;
        if(normals)
        {
            pixels[i]=Pack(Scene.EncodeNormal(calibration.Normal(normal)));
            return;
        }
        if(materialChannel)
        {
            int sx=(int)Floor(pivot.X+(x+.5f-anchor.X)/scale);
            int sy=(int)Floor(worldY-z);
            pixels[i]=MaterialPixel(id,sx,sy,ink,metal);
            return;
        }
        pixels[i]=fragmentNormal==null && channel!=DisplayMode.Original?Pack(OrbitArt.Tint(ink,normal)):ink;
        if(fragmentNormal==null)return;
        fragmentNormal[i]=normal;fragmentOwner![i]=id;fragmentMetal![i]=metal;
    }

    uint MaterialPixel(int id,int x,int y,uint ink,bool metal,bool underDeck=false)
    {
        Kind kind=id>=0?scene.Frame.Sprites[id].Kind:Kind.Ground;
        if(underDeck)kind=Kind.Water;
        else if(sheet?.Gate!=null)kind=Kind.Fence;
        else if(sheet!=null)kind=sheet.Prop?.Kind??(id==-2?Kind.Decor:Kind.Farmer);
        var value=metal && id>=0 && ArchitecturalRelief.HasGlazing(scene.Frame.Sprites[id].Design)
            ?new Material(.46f,.18f):Scene.ReviewMaterial(kind,ink,metal);
        if(!metal && !underDeck && sheet==null && timber.Ink==0 && (uint)x<w && (uint)y<h)
        {
            int i=y*w+x;
            if(id==-1 && scene.Terrain?.LayerMaterial(x,y,out var surface)==true)value=surface;
            else if(id==scene.Frame.Owner[i] || id==-1 && scene.Ground[i])value=scene.Materials[i];
        }
        if(MachinePaint.Matte(id>=0?scene.Frame.Sprites[id].Design:sheet?.Prop?.Design??Design.None))
            value=new(0,.97f);
        return Pack(ReviewLayers.MaterialColor(value,channel));
    }

    void Cap(Vector3 a,Vector3 b,Vector3 c,Vector3 n,float height)
    {
        if(bake!=null)bake.Face(a,b,c);
        else Triangle(Project(a),Project(b),Project(c),n,height);
    }

    // The upper atlas frame is animated. Keep the hub on the annex
    // mast, and rotate only the two paddles in the vertical plane.
    void RoofVane(Vector3 offset,float scaleX)
    {
        var pivot=offset+new Vector3(19*scaleX,-96,86);
        float a=(float)(AnimationTime*Math.PI);
        var axis=new Vector3(Cos(a),0,Sin(a));
        var across=new Vector3(-axis.Z,0,axis.X);
        void Blade(Vector3 center,Vector3 length,Vector3 width,uint ink)
        {
            var p=Project(center-length-width);
            var q=Project(center+length-width);
            var r=Project(center+length+width);
            var s=Project(center-length+width);
            var n=cos<0?-Vector3.UnitY:Vector3.UnitY;
            Triangle(p,q,r,n,center.Z,spriteInk:ink);
            Triangle(r,s,p,n,center.Z,spriteInk:ink);
        }
        Blade(pivot-Vector3.UnitZ*3,Vector3.UnitZ*3,Vector3.UnitX,0xff504439u);
        Blade(pivot,axis*7,across*.6f,0xff655142u);
        for(int sign=-1;sign<=1;sign+=2)
            Blade(pivot+axis*(sign*5.6f),axis*1.8f,across*1.6f,0xffad967au);
    }

    void Bar(Timber bar)
    {
        owner=bar.Owner;timber=bar;
        if(bar.Oval)
        {
            var center=(bar.Lo+bar.Hi)*.5f;center.Z=bar.Lo.Z;
            var dz=Vector3.UnitZ*(bar.Hi.Z-bar.Lo.Z);
            for(int i=0;i<Timber.OvalSides;i++)
            {
                var start=bar.OvalPoint(i);var end=bar.OvalPoint(i+1);
                var edge=end-start;
                Quad(start,end,end+dz,start+dz,Vector3.Normalize(new Vector3(edge.Y,-edge.X,0)));
                Cap(center,start,end,-Vector3.UnitZ,bar.Lo.Z);
                Cap(center+dz,start+dz,end+dz,Vector3.UnitZ,bar.Hi.Z);
            }
            return;
        }
        if(bar.Bevel>0)
        {
            var lo=bar.Lo;var hi=bar.Hi;float cut=bar.Bevel;
            Span<Vector3> ring=stackalloc Vector3[]{
                new(lo.X+cut,lo.Y,lo.Z),new(hi.X-cut,lo.Y,lo.Z),
                new(hi.X,lo.Y+cut,lo.Z),new(hi.X,hi.Y-cut,lo.Z),
                new(hi.X-cut,hi.Y,lo.Z),new(lo.X+cut,hi.Y,lo.Z),
                new(lo.X,hi.Y-cut,lo.Z),new(lo.X,lo.Y+cut,lo.Z)};
            var center=(lo+hi)*.5f;center.Z=lo.Z;
            var dz=Vector3.UnitZ*(hi.Z-lo.Z);
            for(int i=0;i<ring.Length;i++)
            {
                var start=ring[i];var end=ring[(i+1)%ring.Length];
                var edge=end-start;
                var side=Vector3.Normalize(new Vector3(edge.Y,-edge.X,0));
                Quad(start,end,end+dz,start+dz,side);
                Cap(center,start,end,-Vector3.UnitZ,lo.Z);
                Cap(center+dz,start+dz,end+dz,Vector3.UnitZ,hi.Z);
            }
            return;
        }
        var a=bar.Lo;var b=new Vector3(bar.Hi.X,a.Y,a.Z);
        var c=new Vector3(b.X,bar.Hi.Y,a.Z);var d=new Vector3(a.X,c.Y,a.Z);
        var rise=Vector3.UnitZ*(bar.Hi.Z-a.Z);
        if(bar.Taper>0)
        {
            var u=Vector3.UnitX*bar.CutX;var v=Vector3.UnitY*bar.CutY;
            var aa=a+rise+u+v;var bb=b+rise-u+v;var cc=c+rise-u-v;var dd=d+rise+u-v;
            Quad(a,b,c,d,-Vector3.UnitZ);
            Quad(aa,bb,cc,dd,Vector3.UnitZ);
            Quad(a,b,bb,aa,Vector3.Normalize(new Vector3(0,-rise.Z,v.Y)));
            Quad(c,d,dd,cc,Vector3.Normalize(new Vector3(0,rise.Z,v.Y)));
            Quad(b,c,cc,bb,Vector3.Normalize(new Vector3(rise.Z,0,u.X)));
            Quad(d,a,aa,dd,Vector3.Normalize(new Vector3(-rise.Z,0,u.X)));
            return;
        }
        c.Z+=bar.Grade;d.Z+=bar.Grade;
        var top=bar.TopNormal;
        Quad(a,b,c,d,-top);
        Quad(a+rise,b+rise,c+rise,d+rise,top);
        Quad(a,b,b+rise,a+rise,-Vector3.UnitY);
        Quad(c,d,d+rise,c+rise,Vector3.UnitY);
        Quad(b,c,c+rise,b+rise,Vector3.UnitX);
        Quad(d,a,a+rise,d+rise,-Vector3.UnitX);
    }

    void Body(Cutout art,ActorVolume volume)
    {
        sheet=art;
        float support=scene.ActorSupport(art);
        float front=art.AnchorY+support;
        var phase=art.BodyOffset;
        var center=Project(new Vector3(art.Left+art.Width*.5f,front,front-art.Y+art.Top*.5f)+phase);
        float dx=(Abs(cos)*art.Width*.5f+Abs(sin)*volume.Reach)*scale;
        float dy=(Abs(sin)*art.Width*.5f*up+forward*art.Top*.5f+(up+forward)*volume.Reach)*vertical;
        if(bake==null && (center.X+dx<0 || center.X-dx>rw || center.Y+dy<firstRow || center.Y-dy>endRow))return;
        var eye=new Vector3(sin*forward,cos*forward,up);
        uint ink=0;
        void Face(Vector3 a,Vector3 b,Vector3 c)
        {
            if(bake!=null){bake.Face(a+phase,b+phase,c+phase);return;}
            var normal=Vector3.Cross(b-a,c-a);
            if(Vector3.Dot(normal,eye)<=1e-7f)return;
            Triangle(Project(a+phase),Project(b+phase),Project(c+phase),
                Vector3.Normalize(normal),(a.Z+b.Z+c.Z)/3,spriteInk:ink);
        }
        foreach(var (left,right,row) in art.Rows())
        {
            int y=art.Y-1-row;
            for(int x=left;x<right;x++)
            {
                int step=volume.Step(x,y);
                if(step==0)continue;
                ink=step==1?art.Pixel(x,y):0;
                var a=volume.Corner(x,y,front,1);
                var b=volume.Corner(x+step,y,front,1);
                var c=volume.Corner(x+step,y+step,front,1);
                var d=volume.Corner(x,y+step,front,1);
                var e=volume.Corner(x,y,front,-1);
                var f=volume.Corner(x+step,y,front,-1);
                var g=volume.Corner(x+step,y+step,front,-1);
                var h=volume.Corner(x,y+step,front,-1);
                Face(a,b,c);Face(a,c,d);
                Face(e,h,g);Face(e,g,f);
                if(step==2)continue;
                if(!art.Covers(x,y-1)){Face(b,a,e);Face(b,e,f);}
                if(x+1==right){Face(c,b,f);Face(c,f,g);}
                if(!art.Covers(x,y+1)){Face(d,c,g);Face(d,g,h);}
                if(x==left){Face(a,d,h);Face(a,h,e);}
            }
        }
    }

    void NativeCutout(Cutout s,float support)
    {
        int left=Math.Max(0,(int)Floor(Project(new(s.Left,pivot.Y,pivot.Z)).X));
        int right=Math.Min(rw,(int)Ceiling(Project(new(s.Left+s.Width,pivot.Y,pivot.Z)).X));
        for(int row=firstRow;row<endRow;row++)
        {
            int sy=(int)Floor(pivot.Y-pivot.Z+(row+.5f-anchor.Y)/scale);
            if(sy<s.Y-s.Height || sy>=s.Y)continue;
            for(int col=left;col<right;col++)
            {
                int sx=(int)Floor(pivot.X+(col+.5f-anchor.X)/scale);
                uint ink=s.Pixel(sx,sy);
                if(ink==0)continue;
                bool metal=s.Prop?.MetalAt(sx-s.Left,s.Y-sy)==true;
                var face=s.LocalNormal(sx,sy);
                NativePixel(col,row,s.LocalHeight(sx,sy)+support,normals?s.ShadingNormal(sx,sy,calibration,face):face,ink,owner,false,metal);
            }
        }
    }

    void Panel(Cutout s)
    {
        if(s.Volume is { } body){Body(s,body);return;}
        sheet=s;
        float support=scene.SheetSupport(s);
        float y=s.PlaneY+support,offset=y-s.Y;
        if(artAngle && (paint && (s.Gate?.NativeWood==true || s.Prop?.NativeContacts==true) ||
            normals && s.Prop is {NativeContacts:true,HasRelief:true}))
        {
            NativeCutout(s,support);
            return;
        }
        if(s.Gate is { } gate)
        {
            int id=owner;
            var offset3=new Vector3(0,support,support);
            void Rail(in Timber b)=>Bar(b with {Owner=id,Lo=b.Lo+offset3,Hi=b.Hi+offset3});
            foreach(var part in gate.Parts)Rail(part);
            timber=default;
            return;
        }
        if(s.Prop is { } volume)
        {
            support=PropSupport(scene,s);
            var p3=volume.At(s);
            var solid=p3.Mesh!;
            float level=p3.Lift+support;
            if(!InView(solid.Center+Placement(p3,level),solid.Radius))return;
            foundation=support;
            Solid(p3,support);
            return;
        }
        var p=Project(new(s.Left+s.Width*.5f,y,offset+s.Top*.5f));
        float dx=Abs(cos)*s.Width*scale*.5f;
        float dy=(Abs(sin*up)*s.Width+forward*s.Top)*vertical*.5f;
        if(bake==null && (p.X+dx<0 || p.X-dx>rw || p.Y+dy<firstRow || p.Y-dy>endRow))return;
        bool tree=normals && scene.Frame.Trees!=null && Array.IndexOf(scene.Frame.Trees,s)>=0;
        var normal=cos<0?-Vector3.UnitY:Vector3.UnitY;
        foreach(var (l,r,row) in s.Rows())
        {
            float z=row+offset;
            if(tree)
            {
                int sy=s.Y-row-1;
                for(int x=l;x<r;x++)
                {
                    var n=normal;
                    if((uint)x<w && (uint)sy<h && TreeRelief.IsTree(scene.Frame.Sprites[scene.Frame.Owner[sy*w+x]].Kind))
                    {
                        n=scene.Normal[sy*w+x];
                        if(cos<0)n.Y=-n.Y;
                    }
                    Quad(new(x,y,z),new(x+1,y,z),new(x+1,y,z+1),new(x,y,z+1),n);
                }
                continue;
            }
            Quad(new(l,y,z),new(r,y,z),new(r,y,z+1),new(l,y,z+1),normal);
        }
    }

    void BuildGround(Scene scene)
    {
        if(scene.Terrain is Terrain land)
        {
            if(collecting)mesh!.CoastNormals.Clear();
            var basin=scene.Frame.World.ReviewBasin;
            var area=scene.Frame.Area;
            bool loft=basin!=null && !land.HasElevationEdits && area.Y<=basin.North && area.Y+h>=basin.South;
            if(loft)DrawBasin(basin!,area);
            // Only the diagonal and its two touching ground strips need
            // fractional edges. Flat runs remain batched across the map.
            bool Diagonal(int i)=>land.Slope(i)!=0 ||
                i>=w && land.Slope(i-w)!=0 || i+w<w*h && land.Slope(i+w)!=0;
            (float left,float right) Edge(int i)
            {
                float center=i/w+.5f+land.Height(i),half=land.Slope(i)*.5f;
                return (center-half,center+half);
            }
            // A flat plateau can span hundreds of rows. Its artwork is
            // indexed in world space, so combining adjacent strips is exact.
            bool backdrop=land.HasOrbitBackdrop;
            HashSet<int>? removed=null;
            foreach(var hatch in scene.Proxies)
            {
                if(hatch.Art.Design!=Design.MapMineHatch || hatch.Mesh==null)continue;
                var at=Placement(hatch,hatch.Lift+scene.Support(hatch));
                removed??=new();
                for(int v=Math.Max(0,hatch.Art.Y);v<Math.Min(h,hatch.Art.Y+16);v++)
                for(int u=Math.Max(0,hatch.Art.X);u<Math.Min(w,hatch.Art.X+16);u++)removed.Add(v*w+u);
                for(int k=0;k<MineShaftMouth.Sides;k++)
                    Quad(at+MineShaftMouth.Square(k),at+MineShaftMouth.Square(k+1),
                        at+MineShaftMouth.Lip(k+1),at+MineShaftMouth.Lip(k),Vector3.UnitZ);
            }
            bool BackdropAt(int x,int y)=>removed?.Contains(y*w+x)==true || land.Instanced(x,y) || land.SideCell(y*w+x) || backdrop && land.OrbitBackdropAt(x,y) || Fitted(x,y);
            bool Fitted(int x,int y)=>land.CoastAt(x,y)!=null;
            var runs=new Dictionary<(int,int,float,bool),int>();
            var inclinedRuns=new Dictionary<(int,int,float,float),int>();
            var wallRuns=new Dictionary<(int,int),int>();
            for(int y=0;y<h;y++)
            for(int x=0;x<w;)
            {
                if(loft && y+area.Y>=basin!.North && y+area.Y<basin.South)break;
                if(Fitted(x,y))
                {
                    if(y%16==0)
                    {
                        int level=land.ShoreLevel(x,y);
                        var offset=new Vector3(x,y+level,level);
                        foreach(var p in land.CoastAt(x,y)!.Panels)
                        {
                            Vector3 n=p.Normal;
                            Quad(p.A+offset,p.B+offset,p.C+offset,p.D+offset,n,
                                liquid:n.Z>.99999f && p.A.Z==land.CoastAt(x,y)!.Level);
                            if(!collecting || n.Z>=.9999f)continue;
                            // Accumulate in map coordinates so the clay
                            // highlight crosses a boundary between frames.
                            var normals=mesh!.CoastNormals;
                            void Sum(Vector3 v)=>normals[v+offset]=normals.GetValueOrDefault(v+offset)+n;
                            Sum(p.A);Sum(p.B);Sum(p.C);Sum(p.D);
                        }
                    }
                    x+=16;
                    continue;
                }
                int first=x,i=y*w+x;
                if(land.ExistingShelf(i) || BackdropAt(x,y)){x++;continue;}
                if(land.HasCorners(i))
                {
                    var cell=land.Corners(i);
                    float topRight=cell.B,bottomRight=cell.C;
                    x++;
                    if(land.GradedCourse(i) && land.ReturnDetail(i) is { } parts)
                    {
                        for(int j=0;j<parts.Length;j++)
                        {
                            var part=parts[j];
                            float l=first+j/(float)parts.Length,r=first+(j+1)/(float)parts.Length;
                            // Each part spans a fraction of a projected pixel.
                            var n=part.Normal;
                            n.X*=parts.Length;
                            Quad(new(l,y+part.A,part.A),new(r,y+part.B,part.B),
                                new(r,y+1+part.C,part.C),new(l,y+1+part.D,part.D),Vector3.Normalize(n));
                        }
                        continue;
                    }
                    bool across=land.CrossGrade(i) && cell.A==cell.D && cell.B==cell.C;
                    if(across)
                    {
                        float change=cell.B-cell.A;
                        while(x<w && !BackdropAt(x,y) && land.CrossGrade(y*w+x))
                        {
                            var next=land.Corners(y*w+x);
                            if(next.A!=topRight || next.A!=next.D || next.B!=next.C ||
                                next.B-next.A!=change)break;
                            topRight=next.B;
                            bottomRight=next.C;
                            x++;
                        }
                        if(collecting)
                        {
                            var key=(first,x,cell.A,topRight);
                            if(inclinedRuns.TryGetValue(key,out int previous))
                            {
                                var strip=mesh!.Ground[previous];
                                if(strip.D.Y==y+cell.A)
                                {
                                    mesh.Ground[previous]=strip with {
                                        C=new(x,y+1+bottomRight,bottomRight),D=new(first,y+1+cell.D,cell.D)};
                                    continue;
                                }
                            }
                            inclinedRuns[key]=mesh!.Ground.Count;
                        }
                    }
                    else if(cell.A==cell.B && cell.C==cell.D && !land.Bank(i))
                    {
                        while(x<w && !BackdropAt(x,y) &&
                            (land.CrossGrade(y*w+x) || land.GradedCourse(y*w+x)) &&
                            land.ReturnDetail(y*w+x)==null && land.Corners(y*w+x)==cell)x++;
                    }
                    var a=new Vector3(first,y+cell.A,cell.A);
                    var b=new Vector3(x,y+topRight,topRight);
                    var c=new Vector3(x,y+1+bottomRight,bottomRight);
                    var d=new Vector3(first,y+1+cell.D,cell.D);
                    // Store the actual vertical panel once. A turn, ledge,
                    // gap or relief sample terminates the solid at its seam.
                    if(collecting && land.GradedCourse(i) && a.Y==d.Y && b.Y==c.Y &&
                        cell.A-cell.D==1 && topRight-bottomRight==1)
                    {
                        var key=(first,x);
                        if(wallRuns.TryGetValue(key,out int previous))
                        {
                            var panel=mesh!.Ground[previous];
                            if(panel.D==a && panel.C==b && panel.N==cell.Normal)
                            {
                                mesh.Ground[previous]=panel with {C=c,D=d};
                                continue;
                            }
                        }
                        wallRuns[key]=mesh!.Ground.Count;
                    }
                    Quad(a,b,c,d,cell.Normal);
                    continue;
                }
                // Batch only identical stair spans. A rock can project
                // over the edge of one tread and recede on the next.
                if(land.IsRamp(i))
                {
                    var (a,b)=land.Edges(i);
                    while(++x<w && !BackdropAt(x,y) && land.IsRamp(y*w+x) && land.Edges(y*w+x)==(a,b)){}
                    Quad(new(first,y+a,a),new(x,y+a,a),new(x,y+1+b,b),new(first,y+1+b,b),land.RampNormal(i));
                    continue;
                }
                if(land.Plank(i))
                {
                    float waterZ=land.Bed(i);
                    while(++x<w && !BackdropAt(x,y) && land.Plank(y*w+x) && land.Bed(y*w+x)==waterZ){}
                    Quad(new(first,y+waterZ,waterZ),new(x,y+waterZ,waterZ),
                        new(x,y+1+waterZ,waterZ),new(first,y+1+waterZ,waterZ),Vector3.UnitZ,true);
                    continue;
                }
                float z=land.Height(i);
                bool face=land.IsFace(i);
                if(land.Traced(i))
                {
                    x++;
                    if(!land.Knot(i) && land.Traced(i-w))continue;
                    int end=y+1;
                    while(end<h && !land.Knot(end*w+first) && land.Traced(end*w+first))end++;
                    float a=land.Edges(i).Top,b=land.Edges((end-1)*w+first).Bottom;
                    // Keep each diagonal's fractional wall plane between
                    // the two independent pixel-cut silhouettes. A centre
                    // seam keeps the picked texel exact on twisted shoulders.
                    float u=land.CrossSlope(i),v=land.CrossSlope(end*w+first);
                    var n=land.FaceNormal((y+end-1)/2*w+first);
                    Vector3 Top(float t)=>new(first+.5f+t,y+a+t*u,a);
                    Vector3 Bottom(float t)=>new(first+.5f+t,end+b+t*v,b);
                    if(u==v)Quad(Top(-.5f),Top(.5f),Bottom(.5f),Bottom(-.5f),n);
                    else
                    {
                        Quad(Top(-.5f),Top(0),Bottom(0),Bottom(-.5f),n);
                        Quad(Top(0),Top(.5f),Bottom(.5f),Bottom(0),n);
                    }
                    continue;
                }
                if(Diagonal(i))
                {
                    x++;
                    if(face)
                    {
                        // All rows on this vertical strip have identical
                        // XY edges. Emit the full face once, including a
                        // break if an override interrupts the stack.
                        float slope=land.Slope(i);
                        if(y>0 && land.IsFace(i-w) && slope==land.Slope(i-w) &&
                            land.Level(first,y-1)==land.Level(first,y)+1)continue;
                        int bottom=y;
                        while(bottom+1<h && land.IsFace((bottom+1)*w+first) &&
                            land.Slope((bottom+1)*w+first)==slope &&
                            land.Level(first,bottom+1)==land.Level(first,bottom)-1)bottom++;
                        var (a,b)=Edge(i);
                        float low=land.Level(first,bottom),high=land.Level(first,y)+1;
                        Quad(new(first,a,low),new(x,b,low),new(x,b,high),new(first,a,high),land.FaceNormal(i));
                    }
                    else
                    {
                        var (a,b)=y>0 && land.Slope(i-w)!=0?Edge(i-w):(y+z,y+z);
                        var (c,d)=y+1<h && land.Slope(i+w)!=0?Edge(i+w):(y+z+1,y+z+1);
                        Quad(new(first,a,z),new(x,b,z),new(x,d,z),new(first,c,z),Vector3.UnitZ);
                    }
                    continue;
                }
                bool IsWater(int j)=>land.Visible(j) &&
                    (basin!=null || scene.Frame.Sprites[scene.Frame.Owner[j]].Kind==Kind.Water);
                bool water=IsWater(i);
                while(++x<w && !BackdropAt(x,y) && land.Height(y*w+x)==z && land.IsFace(y*w+x)==face && !Diagonal(y*w+x) && !land.Traced(y*w+x)
                    && !land.IsRamp(y*w+x) && !land.HasCorners(y*w+x) && !land.Plank(y*w+x) &&
                    !land.ExistingShelf(y*w+x) && IsWater(y*w+x)==water){}
                float row=y+z;
                if(face)
                    Quad(new(first,row+.5f,z-.5f),new(x,row+.5f,z-.5f),
                        new(x,row+.5f,z+.5f),new(first,row+.5f,z+.5f),Vector3.UnitY);
                else
                {
                    var key=(first,x,z,water);
                    if(collecting && runs.TryGetValue(key,out int previous))
                    {
                        var strip=mesh!.Ground[previous];
                        if(strip.D.Y==row)
                        {
                            mesh.Ground[previous]=strip with {C=new(x,row+1,z),D=new(first,row+1,z)};
                            continue;
                        }
                    }
                    if(collecting)runs[key]=mesh!.Ground.Count;
                    Quad(new(first,row,z),new(x,row,z),new(x,row+1,z),new(first,row+1,z),Vector3.UnitZ,liquid:water);
                }
            }
            // Native pad ink already occupies the surface. Include the
            // exact opaque triangles in the shared caster mesh as well.
            if(scene.Water is { } pond)
                foreach(var pad in pond.Pads)
                for(int k=0;k<pad.Faces.Length;k+=2)
                {
                    var f=pad.Faces[k];
                    Quad(pad.Points[f.A],pad.Points[f.B],pad.Points[f.C],pad.Points[pad.Faces[k+1].C],Vector3.UnitZ);
                }
            foreach(var (left,right,start,rise) in scene.Frame.World.ShelfApproaches)
            {
                int back=start+rise;
                Quad(new(left,start,0),new(right,start,0),new(right,back,0),new(left,back,0),Vector3.UnitZ);
                Quad(new(right,back,0),new(left,back,0),new(left,back,rise),new(right,back,rise),-Vector3.UnitY);
            }
            // The stream passes through the opening under this rock.
            // Keep its fitted bed and draw the native stone in front of it.
            foreach(var course in land.WaterfallArchRock.GroupBy(i=>i/w))
            {
                int y=course.Key;
                var columns=course.Select(i=>i%w).OrderBy(x=>x).ToArray();
                for(int i=0;i<columns.Length;)
                {
                    int start=columns[i++],end=start+1;
                    float z=land.Height(y*w+start);
                    while(i<columns.Length && columns[i]==end && land.Height(y*w+end)==z){i++;end++;}
                    float row=y+z+.5f;
                    Quad(new(start,row,z-.5f),new(end,row,z-.5f),new(end,row,z+.5f),new(start,row,z+.5f),Vector3.UnitY);
                }
            }
            foreach(var course in land.RiverlandCapOverWater.GroupBy(i=>i/w))
            {
                int y=course.Key;
                var columns=course.Select(i=>i%w).OrderBy(x=>x).ToArray();
                for(int i=0;i<columns.Length;)
                {
                    int start=columns[i++],end=start+1;
                    float z=land.Height(y*w+start);
                    while(i<columns.Length && columns[i]==end && land.Height(y*w+end)==z){i++;end++;}
                    float row=y+z;
                    Quad(new(start,row,z),new(end,row,z),new(end,row+1,z),new(start,row+1,z),Vector3.UnitZ);
                }
            }
            if(land.HasRiverlandCrownWall)DrawRiverlandCrown(land,area);
            DrawIslandOutletShell(land,area);
            DrawMountainMineArch(scene,land,area);
            if(scene.Frame.Profiles?.IslandSoutheastArch is { } arch)
                DrawStreamArchRoof(land,area,IslandSoutheastCliffs.StampLeft,
                    IslandSoutheastCliffs.StampLeft+StreamArch.Width,x=>land.IslandSoutheastRoof(x,arch));
            foreach(var side in land.TidalSides)
                Quad(side.A,side.B,side.C,side.D,side.Normal,unpainted:true,rockSide:side.Rock);
            foreach(var seam in land.ShoreSeams)
                Quad(seam.A,seam.B,seam.C,seam.D,seam.Normal,unpainted:true,rockSide:true);
            // A coastal jamb may occupy the foreground where the sea
            // mesh supplies the layer behind it.
            if(land.HasWetCliff && scene.Frame.Profiles is { } coastArt)
                foreach(var cliff in coastArt.WetCliffs)
                {
                    const int z=Terrain.DefaultWater;
                    int left=Math.Max(0,cliff.Left),right=Math.Min(w,cliff.Left+WetCliff.Width);
                    int bottom=Math.Min(h,cliff.Top+WetCliff.Length);
                    // The two exposed ocean strips continue under the
                    // occupied parts of the same native rock footprint.
                    for(int y=Math.Max(0,cliff.Top);y<bottom;y+=16)
                    for(int x=left;x<right;x+=16)
                    {
                        if(land.Tile(x,y).Water || land.Edited(y*w+x))continue;
                        int end=Math.Min(right,x+16),front=Math.Min(bottom,y+16);
                        Quad(new(x,y+z,z),new(end,y+z,z),new(end,front+z,z),new(x,front+z,z),
                            Vector3.UnitZ,underDeck:true);
                    }
                }
            foreach(int i in land.WetCliffFaces)
            {
                int x=i%w,y=i/w;
                if(!Fitted(x,y))continue;
                var cell=land.Corners(i);
                Quad(new(x,y+cell.A,cell.A),new(x+1,y+cell.B,cell.B),
                    new(x+1,y+1+cell.C,cell.C),new(x,y+1+cell.D,cell.D),cell.Normal);
            }
            foreach(var side in land.SideRuns)
            {
                var offset=new Vector3(side.Left,side.Top+side.High,side.High);
                for(int j=0;j<side.Panels.Count;j++)
                {
                    var panel=side.Panels[j];
                    Quad(panel.A+offset,panel.B+offset,panel.C+offset,panel.D+offset,panel.Normal,
                        unpainted:j>=side.VisiblePanels,rockSide:panel.Normal.Z<.8f,paintHiddenGround:true);
                }
            }
            foreach(var (i,tuft) in land.CliffGrass)
            {
                int x=i%w,y=i/w;
                var stone=land.Corners(i);
                Vector3 At(int u,int v,float z)=>new(x+u,y+v+z,z);
                var a=At(0,0,tuft.A);var b=At(1,0,tuft.B);
                var c=At(1,1,tuft.C);var d=At(0,1,tuft.D);
                Quad(a,b,c,d,tuft.Normal);
                // Close the silhouette once, leaving internal seams shared.
                var edge=Vector3.Normalize(new Vector3(0,-1,1));
                if(!land.CliffGrass.ContainsKey(i-w))Quad(a,b,At(1,0,stone.B),At(0,0,stone.A),edge);
                if(!land.CliffGrass.ContainsKey(i+w))Quad(d,c,At(1,1,stone.C),At(0,1,stone.D),-edge);
                if(x==0 || !land.CliffGrass.ContainsKey(i-1))Quad(a,d,At(0,1,stone.D),At(0,0,stone.A),-Vector3.UnitX);
                if(x==w-1 || !land.CliffGrass.ContainsKey(i+1))Quad(b,c,At(1,1,stone.C),At(1,0,stone.B),Vector3.UnitX);
            }
            foreach(var wall in land.AuthoredWalls)
                if(wall.Normal.Y<=0)Quad(wall.A,wall.B,wall.C,wall.D,wall.Normal);
            DrawDeck(land);
            if(!loft)
            {
                int start=mesh?.Ground.Count??0;
                JoinGround(scene,land,area,scene.Frame.PlumbBanks,scene.Frame.ReviewChannel,basin!=null,
                    scene.Frame.World.PortalStone==null?-1:BackwoodsPortal.East-area.X);
                if(collecting)CliffWall.Assemble(mesh!,start,area);
            }
            foreach(var edge in land.CaveWalls())
            {
                // Turn from the painted silhouette into the continuous
                // wall within six units. Extending individual notches to
                // the ceiling produces long needles along the near rim.
                static Vector3 Shoulder(Vector3 p,Vector3 cap)=>cap with {Z=Math.Min(cap.Z,p.Z+6)};
                var a=Shoulder(edge.A,edge.D);
                var b=Shoulder(edge.B,edge.C);
                if(a!=edge.D || b!=edge.C)
                    Quad(a,b,edge.C,edge.D,edge.N,unpainted:true,rockSide:true);
                Quad(edge.A,edge.B,b,a,edge.N,unpainted:true,rockSide:true);
            }
            if(collecting)mesh!.AssetStart=mesh.Ground.Count;
            foreach(var lamp in land.CaveBulbs.Values)
            foreach(var panel in CaveLantern.Panels)
            {
                var p=lamp.Center;
                Quad(p+panel.A,p+panel.B,p+panel.C,p+panel.D,panel.N,transmits:panel.Glass,
                    fixtureInk:panel.Glass?lamp.Wick:panel.N.Z>0?0xff637889u:0xff353138u);
            }
            foreach(var (_,part,offset) in land.Instances)
                foreach(var p in part.Panels)
                    Quad(p.A+offset,p.B+offset,p.C+offset,p.D+offset,p.Normal,rockSide:p.RockSide);
            if(collecting)mesh!.AssetEnd=mesh.Ground.Count;
        }
        else if(scene.Shore.Spans.Count==0)
            Quad(new(0,0,0),new(w,0,0),new(w,h,0),new(0,h,0),Vector3.UnitZ);
        else
        {
            for(int y=0;y<h;y++)
            for(int x=0;x<w;)
            {
                if(scene.Shore.Basin[y*w+x]){x++;continue;}
                int first=x;
                while(++x<w && !scene.Shore.Basin[y*w+x]){}
                Quad(new(first,y,0),new(x,y,0),new(x,y+1,0),new(first,y+1,0),Vector3.UnitZ);
            }
        }
        foreach(var (x,y,end) in scene.Shore.Spans)
        {
            const float z=-Shoreline.Drop;
            Quad(new(x,y,z),new(end,y,z),new(end,y+1,z),new(x,y+1,z),Vector3.UnitZ);
        }
        foreach(var (x,y,dx,dy) in scene.Shore.Walls)
            Quad(new(x,y,0),new(x+dx,y+dy,0),new(x+dx,y+dy,-Shoreline.Drop),
                new(x,y,-Shoreline.Drop),new(-dy,dx,0));
    }

    // The authored channel and the capture both end on tile boundaries.
    // Keep the shared, oblique contour vertices in model preview instead
    // of turning the lookup grid back into one rectangle per sample.
    void DrawBasin(ReviewRiver.Basin basin,MapWindow area)
    {
        var offset=new Vector3(area.X,area.Y,0);
        foreach(var p in basin.Panels)
        {
            if(Max(Max(p.A.X,p.B.X),Max(p.C.X,p.D.X))<=area.X ||
                Min(Min(p.A.X,p.B.X),Min(p.C.X,p.D.X))>=area.X+w)continue;
            Quad(p.A-offset,p.B-offset,p.C-offset,p.D-offset,p.Normal,
                liquid:p.Normal.Z>.99999f && p.A.Z==ReviewRiver.WaterLevel);
        }
        Margin(0,Math.Min(w,ReviewRiver.Basin.Start-area.X));
        Margin(Math.Max(0,basin.End-area.X),w);
        void Margin(int left,int right)
        {
            if(left>=right)return;
            int top=basin.North-area.Y,bottom=basin.South-area.Y;
            Quad(new(left,top,0),new(right,top,0),new(right,bottom,0),new(left,bottom,0),Vector3.UnitZ);
        }
    }

    // The exposed sides use broad stone faces beneath the cap. Leave
    // the original camera's water and painted stone silhouettes intact.
    void DrawRiverlandCrown(Terrain land,MapWindow area)
    {
        var outline=RiverlandRims.CrownWalls;
        float z=land.RiverlandCrownLevel;
        for(int i=1;i<outline.Length;i++)
        {
            var rear=outline[i-1];
            var front=outline[i];
            float start=Math.Max(rear.Row,area.Y),end=Math.Min(front.Row,area.Y+h);
            if(start>=end)continue;
            Side(rear.Left,front.Left,false);
            Side(rear.Right,front.Right,true);

            void Side(int from,int to,bool east)
            {
                if(Math.Max(from,to)<area.X || Math.Min(from,to)>area.X+w)return;
                float dx=(to-from)/(float)(front.Row-rear.Row);
                Vector3 At(float y)=>new(
                    Math.Clamp(from+dx*(y-rear.Row)-area.X,0,w),y-area.Y+z,z);
                var n=Vector3.Normalize(new Vector3(1,-dx,0));
                Wall(At(start),At(end),east?n:-n);
            }
        }
        var lip=outline[^1];
        int next=(RiverlandRims.LipColumn+1)*16;
        if(lip.Right<area.X+w && next>area.X && lip.Row<area.Y+h && RiverlandRims.LipEnd>area.Y)
        {
            float endZ=RiverlandRims.LipZ(RiverlandRims.LipEnd,(int)z);
            var a=new Vector3(lip.Right-area.X,lip.Row+z-area.Y,z);
            var b=new Vector3(next-area.X,RiverlandRims.LipEnd+endZ-area.Y,endZ);
            var normal=Vector3.Normalize(new Vector3(b.Y-a.Y,a.X-b.X,0));
            Wall(a,b,normal);
        }
        if(area.Y==0)
        {
            int left=Math.Max(0,outline[0].Left-area.X),right=Math.Min(w,outline[0].Right-area.X);
            if(left<right)Wall(new(left,z,z),new(right,z,z),-Vector3.UnitY);
        }

        void Wall(Vector3 a,Vector3 b,Vector3 n)=>
            Quad(a with {Z=Terrain.DefaultWater},b with {Z=Terrain.DefaultWater},b,a,n,unpainted:true,rockSide:true);
    }

    // Side walls are edge-on in gameplay. Join the surface boundaries
    // that separate when the inspector camera turns. At a bridge only
    // the river bed participates in these joins, never the raised boards.
    // A projected row spans both sides of the rear plane. Split it
    // at the wall and at the hidden floor, leaving open air above that
    // floor. A diagonal connection here projects a fin past the corner.
    void CornerSide(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int row,Vector3[] path)
    {
        bool west=a.Z>c.Z;
        if(!west){(a,c)=(c,a);(b,d)=(d,b);}
        Vector3 n=west?Vector3.UnitX:-Vector3.UnitX;
        float wall=path[^1].Y;
        if(c.Y>=wall || d.Y<=c.Y)
        {
            if(a!=c || b!=d)Quad(a,c,d,b,n,unpainted:true,rockSide:true);
            return;
        }
        // Above the physical cut the grass meets a plumb wall. Below
        // it only differences between the two ground profiles need rock.
        var start=new Vector3(a.X,wall,wall-row);
        var end=d.Y<=wall?d:Terrain.RearStrip.AtY(c,d,wall);
        if(d.Y<=wall)
            Quad(a,start,start with {Z=wall-row-1},b,n,unpainted:true,rockSide:true);
        else
        {
            Quad(a,start,end,b,n,unpainted:true,rockSide:true);
            Quad(end,d,b,b,n,unpainted:true,rockSide:true);
        }
        CloseToPath(c,end,path,n);
    }

    // Split at every vertex of the hidden path. Where the two
    // profiles agree, no side triangle or shadow caster exists.
    void CloseToPath(Vector3 c,Vector3 end,Vector3[] path,Vector3 n)
    {
        var low=c;
        var high=c with {Z=Terrain.RearStrip.Height(path,c.Y)};
        for(int k=1;k<path.Length;k++)
        {
            var p=path[k];
            if(p.Y<=low.Y)continue;
            bool last=p.Y>=end.Y;
            var next=last?end:Terrain.RearStrip.AtY(c,end,p.Y);
            var other=last?next with {Z=Terrain.RearStrip.Height(path,next.Y)}:p;
            if(Math.Abs(high.Z-low.Z)>.0001f || Math.Abs(other.Z-next.Z)>.0001f)
                Quad(high,low,next,other,high.Z+other.Z>low.Z+next.Z?n:-n,unpainted:true,rockSide:true);
            if(last)break;
            low=next;
            high=other;
        }
    }

    // Adjacent columns of a painted turn can begin on different rows.
    // Between their two wall planes the longer concealed approach is
    // exposed along one side. Close it down to the actual graded floor.
    bool JoinRearStrip(Terrain land,int neighbor,int stride,int row,int tileRow,int delta,Vector3[] path,Vector3 crest)
    {
        var normal=delta<0?Vector3.UnitX:-Vector3.UnitX;
        int first=neighbor-tileRow*stride;
        for(int k=0;k<16;k++)
        {
            int index=first+k*stride;
            if(!land.StairFloor(index,out var other) || !land.StairShoulderBack(index))continue;
            var beside=delta<0?other.East:other.West;
            if(Math.Abs(beside[^1].Y-(row-tileRow+k)-crest.Z)>.001f)continue;
            float start=beside[^1].Y;
            if(start<path[0].Y)return false;
            for(int j=1;j<path.Length;j++)
            {
                var a=path[j-1];
                var b=path[j];
                if(b.Y<=start)continue;
                if(a.Y<start)a=Terrain.RearStrip.AtY(a,b,start);
                Quad(a,b,b with {Z=crest.Z},a with {Z=crest.Z},normal,unpainted:true,rockSide:true);
            }
            return true;
        }
        return false;
    }

    void HiddenApproach(Terrain.RearStrip strip)
    {
        for(int k=0;k<strip.Count;k++)
        {
            var (a,b,c,d)=strip.Quad(k);
            var cross=Vector3.Cross(c-a,d-b);
            if(cross.Z>0)
                Quad(a,b,c,d,Vector3.Normalize(cross),unpainted:true,paintHiddenGround:true);
        }
    }

    void JoinGround(Scene scene,Terrain land,MapWindow area,bool plumbBanks,bool reviewChannel,bool continuousBasin,int portalEdge)
    {
        // Use the same fractional rim as the diagonal strips above.
        (Vector3 top,Vector3 bottom) Edge(int i,int x,int y,float side)=>land.GroundEdge(i,x,y,side);
        bool backdrop=land.HasOrbitBackdrop;
        bool Fitted(int x,int y)=>land.CoastAt(x,y)!=null;
        var caps=scene.Frame.Profiles;
        bool raisedCliff=caps?.CliffCaps.Count>0;
        bool caves=land.HasCaveCourses;
        bool returns=land.HasPaintedReturns;
        bool wetCliffs=land.HasWetCliff;
        var mine=caps?.MountainMineCourse;
        bool MineStone(int i)=>!land.Edited(i) && mine!.ArchRock(i%w+area.X,i/w+area.Y);
        bool CoastalCut(int a,int b)=>wetCliffs && (land.WetCliffRock(a) || land.WetCliffRock(b)) ||
            mine!=null && MineStone(a)!=MineStone(b);
        bool CliffCap(int i)=>raisedCliff && caps!.CliffCapToe(i)>=0 && !land.Edited(i);
        bool LowerSide(int low,int high)=>!land.IsFace(low) && land.Bed(low)+8<land.Bed(high);
        // The fitted bank and the raised field can meet along a source
        // row at different heights. Connect their actual world edges
        // without spreading the bank over the painted grass.
        if(scene.Frame.TerraceRise==WalkLevels.HilltopRise)
        for(int y=Math.Max(0,448-area.Y);y<Math.Min(h,608-area.Y);y++)
        for(int x=Math.Max(0,160-area.X);x<Math.Min(w,528-area.X);x++)
        {
            if(!land.Tile(x,y).HilltopCreek || backdrop && land.OrbitBackdropAt(x,y))continue;
            int i=y*w+x;
            if(x>0 && Fitted(x,y)!=Fitted(x-1,y))
            {
                var (a,b)=land.ShoreEdge(i-1,x,y,.5f);
                var (c,d)=land.ShoreEdge(i,x,y,-.5f);
                if(a!=c || b!=d)Quad(a,c,d,b,a.Z+b.Z>c.Z+d.Z?Vector3.UnitX:-Vector3.UnitX);
            }
            if(y==0 || Fitted(x,y)==Fitted(x,y-1))continue;
            var (_,left)=land.ShoreEdge(i-w,x,y-1,-.5f);
            var (_,right)=land.ShoreEdge(i-w,x+1,y-1,.5f);
            var (nearLeft,_)=land.ShoreEdge(i,x,y,-.5f);
            var (nearRight,_)=land.ShoreEdge(i,x+1,y,.5f);
            if(left==nearLeft && right==nearRight)continue;
            var normal=Vector3.Cross(nearRight-left,nearLeft-right);
            if(normal.LengthSquared()>0)Quad(left,right,nearRight,nearLeft,Vector3.Normalize(normal.Z<0?-normal:normal));
        }
        // A vertical back and its hidden floor replace a diagonal join.
        // At either end of that run the neighbour can still have a
        // diagonal, especially where the stair paint meets a broken toe.
        // Seal the triangular difference once at each exposed end.
        Vector3 endFloor=default,endFoot=default,endCrest=default;
        void FinishBack()
        {
            if(endFloor!=endFoot && endFloor.X<w)
                Quad(endFloor,endFoot,endCrest,endCrest,Vector3.UnitX,unpainted:true,rockSide:true);
        }
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(land.SideCell(y*w+x) || backdrop && land.OrbitBackdropAt(x,y) || Fitted(x,y))continue;
            int i=y*w+x;
            float z=land.Bed(i);
            bool wall=land.IsFace(i);
            bool bank=land.Bank(i);
            // The opaque parts of the near-bank tiles move the dry edge
            // a few texels into the channel. Close those small steps at
            // their world-space position instead of stretching a join
            // back to the projected water row.
            if(x>0 && raisedCliff && CliffCap(i)!=CliffCap(i-1) &&
                (CliffCap(i)?LowerSide(i-1,i):LowerSide(i,i-1)))
            {
                bool west=CliffCap(i-1);
                var (a,b)=Edge(west?i-1:i,x,y,west?.5f:-.5f);
                float foot=land.Bed(west?i:i-1);
                Quad(a with {Z=foot},b with {Z=foot},b,a,west?Vector3.UnitX:-Vector3.UnitX,unpainted:true,rockSide:true);
            }
            else if(reviewChannel && !continuousBasin && x>0 && land.Tile(x,y).Water && land.Tile(x-1,y).Water &&
                !bank && !land.Bank(i-1) && land.OpenWater(i)!=land.OpenWater(i-1))
            {
                const int bottom=ReviewRiver.WaterLevel;
                Quad(new(x,y,bottom),new(x,y+1,bottom),new(x,y+1,0),new(x,y,0),
                    land.OpenWater(i)?Vector3.UnitX:-Vector3.UnitX);
            }
            else if(x>0 && !(x==portalEdge &&
                y+area.Y is >=BackwoodsPortal.Top and <BackwoodsPortal.Foot) &&
                !land.SideCell(i-1) && !Fitted(x-1,y) && !CoastalCut(i,i-1) && (!land.SharedEdit(i,i-1) || land.CapJoint(i,i-1)) && !(bank && land.Bank(i-1) && !land.NativeRiser(i) && !land.NativeRiser(i-1)) && (!backdrop || !land.OrbitBackdropAt(x-1,y)))
            {
                float other=land.Bed(i-1);
                bool oldShelf=land.ExistingShelf(i)||land.ExistingShelf(i-1);
                bool shoreTurn=bank || land.Bank(i-1);
                if((!oldShelf || shoreTurn || land.CrossGrade(i) || land.CrossGrade(i-1)) &&
                    (shoreTurn || other!=z || land.Slope(i)!=land.Slope(i-1) || land.Traced(i) || land.Traced(i-1) ||
                    land.CrossGrade(i) || land.CrossGrade(i-1) || land.GradedCourse(i) || land.GradedCourse(i-1)))
                {
                    bool pair=land.Traced(i) && land.Traced(i-1);
                    if(pair && !land.Knot(i) && !land.Knot(i-1) && land.Traced(i-w) && land.Traced(i-w-1))continue;
                    var (a,b)=Edge(i-1,x,y,.5f);
                    var (c,d)=Edge(i,x,y,-.5f);
                    if(pair)
                    {
                        int end=y+1;
                        while(end<h && !land.Knot(end*w+x) && !land.Knot(end*w+x-1) && land.Traced(end*w+x) && land.Traced(end*w+x-1))end++;
                        b=Edge((end-1)*w+x-1,x,end-1,.5f).bottom;
                        d=Edge((end-1)*w+x,x,end-1,-.5f).bottom;
                    }
                    // Two diagonal strips already share a vertical line.
                    // Different row cuts on that line have no side area.
                    if(land.Landscape!=null && land.RearCorner(i,out var foot))
                    {
                        CornerSide(a,b,c,d,y,foot);
                        // A cap can replace a tread at the very next row.
                        // The join between those rows also has a side,
                        // clipped against the same concealed ground.
                        bool west=a.Z>c.Z;
                        var from=west?d:b;
                        if(y+1<h && from.Y<foot[^1].Y)
                        {
                            var to=Edge((west?i:i-1)+w,x,y+1,west?-.5f:.5f).top;
                            // When the high side ends on a tread before
                            // the concealed floor reaches the wall, close
                            // the remaining wedge on that same shared ray.
                            var far=Edge((west?i-1:i)+w,x,y+1,west?.5f:-.5f).top;
                            if(far==to && far.Y<=from.Y+.0001f)to=west?b:d;
                            if(to.Y>from.Y+.0001f)
                            {
                                if(to.Y>foot[^1].Y)to=Terrain.RearStrip.AtY(from,to,foot[^1].Y);
                                CloseToPath(from,to,foot,west?Vector3.UnitX:-Vector3.UnitX);
                            }
                        }
                    }
                    else if(!(a.Y==b.Y && a.Y==c.Y && a.Y==d.Y) && (a!=c || b!=d))
                    {
                        bool stone=!shoreTurn && (land.Landscape!=null
                            ?land.StructuralContact(x,y) || land.StructuralContact(x-1,y)
                            :wall || land.IsFace(i-1) ||
                            land.Tile(x,y).Cliff!=null || land.Tile(x-1,y).Cliff!=null || land.FarmBack(i));
                        Quad(a,c,d,b,other>z?Vector3.UnitX:-Vector3.UnitX,
                            unpainted:stone || caves && (land.CaveCourse(i) || land.CaveCourse(i-1)),rockSide:stone);
                    }
                }
            }
            if(y>0 && land.SideCell(i-w))continue;
            if(y>0 && raisedCliff && CliffCap(i)!=CliffCap(i-w) &&
                (CliffCap(i)?LowerSide(i-w,i):LowerSide(i,i-w)))
            {
                bool north=CliffCap(i-w);
                var (topLeft,bottomLeft)=north?Edge(i-w,x,y-1,-.5f):Edge(i,x,y,-.5f);
                var (topRight,bottomRight)=north?Edge(i-w,x+1,y-1,.5f):Edge(i,x+1,y,.5f);
                var a=north?bottomLeft:topLeft;
                var b=north?bottomRight:topRight;
                int lower=north?i:i-w;
                int lowerRow=lower/w;
                float foot=land.Bed(lower);
                // A shallow bank sample can sit above the lake. Keep the
                // continuation beneath the raised cap on the liquid plane
                // so it cannot cover the exposed water on the same ray.
                if(foot<0 && land.Tile(x,lowerRow).Water)
                    foot=Math.Min(foot,land.WaterLevel(x,lowerRow));
                Quad(a with {Z=foot},b with {Z=foot},b,a,north?Vector3.UnitY:-Vector3.UnitY,unpainted:true,rockSide:foot>=0);
                // The water or low shelf extends beneath the projected
                // crest until it meets the foot of this vertical return.
                Quad(new(x,y+foot,foot),new(x+1,y+foot,foot),
                    b with {Z=foot},a with {Z=foot},Vector3.UnitZ,underDeck:foot<0,unpainted:foot>=0);
                continue;
            }
            // Rock cutouts turn into the bank horizontally. Close the
            // remaining height with a plumb riser, never a camera-facing
            // diagonal. Other boundaries include the rear of the river.
            if(y==0 || Fitted(x,y-1) || CoastalCut(i,i-w) || land.SharedEdit(i,i-w) && !land.CapJoint(i,i-w) ||
                bank || land.Bank(i-w) || land.Slope(i)!=0 || land.Slope(i-w)!=0 ||
                backdrop && land.OrbitBackdropAt(x,y-1))continue;
            if((land.ExistingShelf(i)||land.ExistingShelf(i-w)) && !land.CrossGrade(i) && !land.CrossGrade(i-w))continue;
            // The chamber owns its joins. Only close a real stone/floor
            // boundary, on its shared ray. A box here extends over the
            // next turn or across a passage in the original camera.
            if(land.CaveFace(i) || land.CaveFace(i-w))
            {
                if(land.CaveContact(i,i-w))
                {
                    var (_,left)=Edge(i-w,x,y-1,-.5f);
                    var (_,right)=Edge(i-w,x+1,y-1,.5f);
                    var (lo,_)=Edge(i,x,y,-.5f);
                    var (hi,_)=Edge(i,x+1,y,.5f);
                    if(left!=lo || right!=hi)
                    {
                        var n=Vector3.Normalize(new Vector3(0,1,-1));
                        Quad(left,right,hi,lo,land.CaveFace(i)?-n:n,unpainted:true,rockSide:true);
                    }
                }
                continue;
            }
            // These measured rims and shaped treads keep joins on the
            // shared painted row so a flat cap cannot cover the original face.
            var current=land.Tile(x,y);
            var above=land.Tile(x,y-1);
            bool paintedSeam=land.Landscape!=null || current.TownTerrace || above.TownTerrace ||
                current.HilltopCreek || above.HilltopCreek ||
                current.GroveTerrace || above.GroveTerrace ||
                current.WildernessRim || above.WildernessRim || current.MeadowCliff || above.MeadowCliff ||
                current.BeachEastReturn || above.BeachEastReturn ||
                current.ForestFarmRim || above.ForestFarmRim ||
                current.IslandSoutheastCliff || above.IslandSoutheastCliff;
            bool shapedStair=land.IsRamp(i) &&
                    (current.NativeStair!=null || current.NativeGrade is {Shape:not WalkLevels.GradeShape.FullTile}) ||
                land.IsRamp(i-w) &&
                    (above.NativeStair!=null || above.NativeGrade is {Shape:not WalkLevels.GradeShape.FullTile});
            if(land.FarmBack(i) || land.CrossGrade(i) || land.CrossGrade(i-w) || land.GradedCourse(i) || land.GradedCourse(i-w) ||
                land.Landscape!=null && z>land.Bed(i-w) && land.StairShoulderBack(i))
            {
                var (_,b)=Edge(i-w,x,y-1,-.5f);
                var (_,c)=Edge(i-w,x+1,y-1,.5f);
                var (d,_)=Edge(i,x,y,-.5f);
                var (e,_)=Edge(i,x+1,y,.5f);
                if(b==d && c==e)continue;
                bool cavern=land.CavernCourse(i) || land.CavernCourse(i-w);
                if(cavern && (land.CavernOpening(i) && land.CutGround(i) ||
                    land.CavernOpening(i-w) && land.CutGround(i-w)))continue;
                // A one-pixel turn in a drawn side stays on its shared
                // ray. Boxing it back to the other shelf creates a long
                // horizontal sliver in front of the exposed wall.
                bool side=land.Edited(i) && land.Edited(i-w) &&
                    (land.FittedRockColumns>0 || scene.Frame.NativeFarmCourses || land.Tile(x,y).BackwoodsBand!=0);
                bool cave=caves && (land.CaveCourse(i) || land.CaveCourse(i-w));
                bool fittedReturn=returns && (land.PaintedReturnCell(i) || land.PaintedReturnCell(i-w) ||
                    land.CoversPaintedReturn(x,y,d.Z-b.Z) || land.CoversPaintedReturn(x,y,e.Z-c.Z));
                bool retainingCut=land.StairShoulderBack(i) || land.FarmBack(i);
                if(!retainingCut && (side || land.CapJoint(i,i-w) || cavern || cave || fittedReturn || paintedSeam || shapedStair ||
                    land.OutletGrade(i) || land.OutletGrade(i-w) ||
                    land.WaterfallCourse(i) || land.WaterfallCourse(i-w) ||
                    land.CrossGrade(i) && land.Tile(x,y).IslandSandCrossing ||
                    land.CrossGrade(i-w) && land.Tile(x,y-1).IslandSandCrossing))
                {
                    // Cap the exposed joint on its shared projected row.
                    // A horizontal shelf here would cover upstream rock
                    // and open water in the original view.
                    Vector3 n=Vector3.Normalize(new Vector3(0,1,-1));
                    Quad(b,c,e,d,b.Z+c.Z>d.Z+e.Z?n:-n,unpainted:cave || fittedReturn,
                        rockSide:land.SplitAt(x,y) || land.SplitAt(x,y-1));
                    continue;
                }
                var f=new Vector3(d.X,d.Y,b.Z);
                var g=new Vector3(e.X,e.Y,c.Z);
                // The backing at the turn of a vine face has no
                // visible game texels. Keep its join behind the painted
                // crest when the native camera looks down the same ray.
                bool hiddenVineTurn=land.VineFace(i) || land.VineFace(i-w);
                // The original camera sees only the painted rear lip.
                // Its underside and the new vertical wall exist in orbit.
                bool rearRock=land.FarmBack(i) && !scene.Frame.NativeFarmCourses ||
                    land.Landscape!=null && land.StairShoulderBack(i);
                if(rearRock && land.StairFloor(i,out var floor))
                {
                    HiddenApproach(floor);
                    f=floor.West[^1];
                    g=floor.East[^1];
                }
                else Quad(b,c,g,f,Vector3.UnitZ,unpainted:hiddenVineTurn || rearRock,paintHiddenGround:rearRock);
                Quad(f,g,e,d,b.Z+c.Z>d.Z+e.Z?Vector3.UnitY:-Vector3.UnitY,
                    unpainted:hiddenVineTurn || rearRock,rockSide:rearRock);
                // At the ends of a rear stair cut, the lower plane runs
                // behind the shoulder. Close its triangle against the
                // side wall, where the projected edges meet at a point.
                if(retainingCut)
                {
                    if(x>0 && !land.StairShoulderBack(i-1) && !land.FarmBack(i-1) && b!=f && !land.RearCorner(i,out _) &&
                        !(land.StairFloor(i,out var westStrip) && JoinRearStrip(land,i-1,w,y,(y+area.Y)&15,-1,westStrip.West,d)))
                        Quad(b,f,d,d,-Vector3.UnitX,unpainted:rearRock,rockSide:rearRock);
                    if(x+1<w && !land.StairShoulderBack(i+1) && !land.FarmBack(i+1) && c!=g && !land.RearCorner(i+1,out _) &&
                        !(land.StairFloor(i,out var eastStrip) && JoinRearStrip(land,i+1,w,y,(y+area.Y)&15,1,eastStrip.East,e)))
                        Quad(c,g,e,e,Vector3.UnitX,unpainted:rearRock,rockSide:rearRock);
                }
                continue;
            }
            float low=land.Traced(i-w)||land.IsRamp(i-w)?land.Edges(i-w).Bottom:land.Bed(i-w)-(land.IsFace(i-w)?.5f:0);
            float high=land.Traced(i)||land.IsRamp(i)?land.Edges(i).Top:z+(wall?.5f:0);
            if(Math.Abs(low-high)<.0001f)continue;
            if(land.Landscape!=null && high>low && !land.OpenWater(i) && !land.OpenWater(i-w) &&
                (land.StructuralContact(x,y) || land.StructuralContact(x,y-1)))
            {
                // The far edge is a retaining wall. Extend the hidden floor
                // to the back of its foot instead of leaning the wall
                // along a camera ray. Both panels enter the shadow mesh.
                var a=new Vector3(x,y+low,low);
                var b=new Vector3(x,y+high,low);
                var c=new Vector3(x,y+high,high);
                var dx=Vector3.UnitX;
                Quad(a,a+dx,b+dx,b,Vector3.UnitZ,unpainted:true);
                Quad(b,b+dx,c+dx,c,-Vector3.UnitY,unpainted:true,rockSide:true);
                if(a!=endFloor || c!=endCrest)
                {
                    FinishBack();
                    if(x>0)Quad(a,b,c,c,-Vector3.UnitX,unpainted:true,rockSide:true);
                }
                endFloor=a+dx;endFoot=b+dx;endCrest=c+dx;
                continue;
            }
            if(returns && (land.PaintedReturnCell(i) || land.PaintedReturnCell(i-w) ||
                land.CoversPaintedReturn(x,y,high-low)))
            {
                // A shelf generated across this seam would cover the
                // painted side higher up. The hidden joint stays on
                // the shared native projection of the two endpoints.
                var a=new Vector3(x,y+low,low);
                var b=new Vector3(x,y+high,high);
                var dx=Vector3.UnitX;
                var n=Vector3.Normalize(new Vector3(0,1,-1));
                Quad(a,a+dx,b+dx,b,low>high?n:-n,unpainted:true);
                continue;
            }
            // A narrow part of the painted tent return meets the lower
            // sand on this very row. A forward cap would extend over it.
            bool sandTurn=land.Tile(x,y).IslandSandCrossing &&
                IslandSandCrossing.TurnRow(x+area.X,y+area.Y);
            if(!paintedSeam && !sandTurn && !shapedStair && (land.Traced(i) || land.Traced(i-w) || land.IsRamp(i) || land.IsRamp(i-w) ||
                land.CutGround(i) || land.CutGround(i-w)) && !land.CapCoversNativeFloor(x,y,low,high))
            {
                var a=new Vector3(x,y+low,low);
                var b=new Vector3(x,y+high,high);
                var turn=new Vector3(x,b.Y,a.Z);
                var dx=Vector3.UnitX;
                Quad(a,a+dx,turn+dx,turn,low>high?-Vector3.UnitZ:Vector3.UnitZ);
                Quad(turn,turn+dx,b+dx,b,low>high?Vector3.UnitY:-Vector3.UnitY);
                Quad(a,turn,b,b,-Vector3.UnitX);
                Quad(a+dx,turn+dx,b+dx,b+dx,Vector3.UnitX);
                continue;
            }
            // Natural Standard Farm shore walls stand vertically. The
            // water remains level; the lip meets the dry ground at Z=0.
            bool upperWater=land.OpenWater(i-w),lowerWater=land.OpenWater(i);
            int waterLevel=land.WaterLevel(x,upperWater?y-1:y);
            if(plumbBanks && upperWater!=lowerWater &&
                (high==0 && low==waterLevel || low==0 && high==waterLevel))
            {
                float top=Math.Max(low,high),bottom=Math.Min(low,high);
                float toe=reviewChannel && upperWater?y+bottom:y;
                var n=lowerWater?Vector3.UnitY:Vector3.Normalize(new Vector3(0,-(top-bottom),y-toe));
                Quad(new(x,y,top),new(x+1,y,top),new(x+1,toe,bottom),new(x,toe,bottom),n);
            }
            else Quad(new(x,y+low,low),new(x+1,y+low,low),new(x+1,y+high,high),new(x,y+high,high),
                new(0,-.7071068f,.7071068f),rockSide:land.SplitAt(x,y) || land.SplitAt(x,y-1));
        }
        FinishBack();
    }

    void DrawDeck(Terrain land)
    {
        // Extrude a board along the projection ray. Only its exposed
        // perimeter needs caps. The underside stops well above the water.
        var down=new Vector3(0,-1,-1);
        foreach(var (i,level) in land.Planks)
        {
            int x=i%w,y=i/w;
            bool Same(int j)=>land.Plank(j) && land.Height(j)==level;
            if(x>0 && Same(i-1))continue;
            int end=x+1;
            while(end<w && Same(y*w+end))end++;
            var a=new Vector3(x,y+level,level);
            var b=new Vector3(end,y+level,level);
            var c=b+Vector3.UnitY;var d=a+Vector3.UnitY;
            Quad(a,b,c,d,Vector3.UnitZ);
            Quad(d+down,c+down,b+down,a+down,-Vector3.UnitZ);
            Quad(a,d,d+down,a+down,-Vector3.UnitX);
            Quad(b,c,c+down,b+down,Vector3.UnitX);
            for(int u=x;u<end;u++)
            {
                var start=new Vector3(u,y+level,level);
                var stop=start+Vector3.UnitX;
                var normal=new Vector3(0,.7071068f,-.7071068f);
                if(y==0 || !Same((y-1)*w+u))Quad(start,stop,stop+down,start+down,-normal);
                start.Y++;stop.Y++;
                if(y+1==h || !Same((y+1)*w+u))Quad(start,stop,stop+down,start+down,normal);
            }
        }
    }

    // Tessellate the same footprint and height functions used for shadows.
    // Include side and rear walls hidden from the game view.
    void Solid(Proxy p,float baseZ)
    {
        if(p.Mesh!=null)
        {
            float level=p.Lift+baseZ;
            var offset=Placement(p,level);
            bool closed=p.Form is Form.Branch or Form.Shrub or Form.Stone;
            bool building=paint && Builder.Shell(p.Art.Design).Width>0;
            MachinePaint? machine=paint?sheet?.Prop?.MachineTexture:null;
            if(paint && owner>=0 && (Builder.AuthoredCraftablePaint(p.Art.Design) ||
                ((p.Art.Kind is Kind.FallenLog or Kind.Stump or Kind.Rock or Kind.Plant or Kind.Bush or Kind.Brush or Kind.Grass or Kind.Tree or Kind.Canopy or Kind.Twig or Kind.FruitTree) ||
                 p.Art.Kind==Kind.Prop && p.Form is Form.Stone or Form.Shrub or Form.Branch) && p.Mesh.NativeContacts) &&
                scene.Frame.World.Paint.TryGetValue(owner,out var art))
            {
                scene.Frame.World.PlacardInk.TryGetValue(owner,out var glyph);
                machine=MachinePaint.From(art,p.Art.Design,p.Art.Kind is Kind.Bush or Kind.Brush or Kind.Grass or Kind.Tree or Kind.Canopy or Kind.FruitTree || PlanterArt.Model(p.Art.Design)?MachinePaint.LeafWrap.From(art,p):default,
                    new MachinePaint.FaceDecal(glyph,p.Art.X,(int)p.Front));
            }
            // Compare with normals in stored coordinates, where the
            // native 30 degree camera views (0,1,1) scaled uniformly.
            var eye=calibration.Stored(new Vector3(sin*forward,cos*forward,up));
            // The native color view can match authored sprite edges.
            // Untextured mesh inspection always shows the physical caster.
            var world=scene.Frame.World;
            bool glazed=paint && !artAngle && owner>=0 &&
                (world.Aquariums.ContainsKey(owner) || world.FixtureGlazing.Contains(owner));
            foreach(var f in artAngle && paint?p.Mesh.Faces:p.Mesh.WorldFaces)
            {
                if(glazed && !f.CastsShadow)continue;
                if((closed || p.Art.Kind==Kind.Transport) && Vector3.Dot(f.Normal,eye)<=0)continue;
                // A chimney or inset gable starts at its own front edge.
                float corner=building && Abs(f.Normal.X)>.99f
                    ?-Max(f.A.Y,Max(f.B.Y,f.C.Y)):-1;
                Triangle(Project(f.A+offset),Project(f.B+offset),Project(f.C+offset),
                    f.Normal,(f.A.Z+f.B.Z+f.C.Z)/3+level,corner:corner,machine:machine,machineOrigin:offset,
                    spriteInk:!artAngle && p.Art.Design==Design.MapMineHatch?MineShaftMouth.Ink(f):0);
            }
            return;
        }
        bool round=p.Form is Form.Cylinder or Form.Stone;
        int nx=p.Form==Form.Cliff?Math.Max(1,p.Art.Width/4):round?20:1;
        int ny=p.Form switch {Form.Cliff=>10,Form.Gable=>2,Form.Arch=>8,_=>round?12:1};
        // Split exactly at the diagonal's end and at the crest. No facets
        // should straddle a change of slope, even in a grazing side view.
        if(p.Descending){nx=4;ny=2;}
        if(p.Diagonal){nx=p.Art.Depth<p.Width?2:1;ny=2;}
        Vector3 At(int i,int j)
        {
            float x=p.Art.X+p.Width*i/nx;
            if(p.Diagonal && i==1)x=p.Art.X+p.Art.Depth;
            var (a,b)=p.Limits(x);
            float d=p.Descending && j==1?p.Crest(x)*Proxy.FaceRun/MapGeometry.Lift:
                p.Diagonal && j==1?a+Proxy.FaceRun:a+(b-a)*j/ny;
            return new(x,p.Front-d+baseZ,p.Roof(x,d)+baseZ);
        }
        void Wall(Vector3 a,Vector3 b,Vector3 normal)=>
            Quad(new(a.X,a.Y,baseZ),new(b.X,b.Y,baseZ),b,a,normal);
        for(int i=0;i<nx;i++)
        for(int j=0;j<ny;j++)
        {
            var a=At(i,j);var b=At(i+1,j);var c=At(i+1,j+1);var d=At(i,j+1);
            var mid=(a+b+c+d)*.25f;
            Quad(a,b,c,d,p.RoofNormal(mid.X,p.Front+baseZ-mid.Y));
            // Continuous shelf pieces meet other shelf pieces or an
            // authored cliff. Their internal ends do not draw rock over
            // the painted rock profile or lower land.
            if(j==0 && !p.Art.OpenShelfEnds)Wall(a,b,Vector3.Normalize(new Vector3(a.Y-b.Y,b.X-a.X,0)));
            if(j==ny-1 && !p.Art.OpenShelfEnds)Wall(d,c,Vector3.Normalize(new Vector3(c.Y-d.Y,d.X-c.X,0)));
            if(!round && i==0)Wall(a,d,-Vector3.UnitX);
            if(!round && i==nx-1)Wall(b,c,Vector3.UnitX);
        }
    }

    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,bool underDeck=false,bool unpainted=false,bool rockSide=false,bool paintHiddenGround=false,bool liquid=false,bool transmits=false,uint fixtureInk=0)
    {
        if(bake!=null){if(!transmits)bake.Quad(a,b,c,d);return;}
        if(collecting)
        {
            mesh!.Ground.Add(new(a,b,c,d,normal,underDeck,unpainted,rockSide,paintHiddenGround,liquid || underDeck,transmits,fixtureInk));
            return;
        }
        if(unpainted && artAngle)return;
        float height=(a.Z+b.Z+c.Z+d.Z)*.25f;
        if(up<0 && owner==-1 && scene.Water is {Levels.Length:1} water && height==water.Levels[0])return;
        if(Rings.Active && channel is DisplayMode.Lit or DisplayMode.Mesh && !normals && !underDeck &&
            owner==-1 && a.Z==b.Z && b.Z==c.Z && c.Z==d.Z && normal.Z>.9999f &&
            scene.Water!=null && scene.Water.Levels.Contains((int)a.Z) && a.Z==(int)a.Z)
        {
            var lo=Vector3.Min(Vector3.Min(a,b),Vector3.Min(c,d));
            var hi=Vector3.Max(Vector3.Max(a,b),Vector3.Max(c,d));
            if(Rings.Reaches(lo,hi))
            {
                if(a.X==d.X && b.X==c.X && a.Y==b.Y && c.Y==d.Y)
                    WaterPatch(stackalloc Vector3[]{a,b,c,d});
                else
                {
                    WaterPatch(stackalloc Vector3[]{a,b,c});
                    WaterPatch(stackalloc Vector3[]{a,c,d});
                }
                return;
            }
        }
        if(Rings.Tide>0 && owner==-1 && normal.Z>0 && height<0 &&
            channel is DisplayMode.Lit or DisplayMode.Mesh && !normals)
        {
            // Lift the water and its shared edge vertices together. Leave
            // the exposed strand and every solid silhouette stationary.
            const float level=TidalArt.BeachWater;
            if(a.Z==level)a.Z+=Rings.Tide;
            if(b.Z==level)b.Z+=Rings.Tide;
            if(c.Z==level)c.Z+=Rings.Tide;
            if(d.Z==level)d.Z+=Rings.Tide;
        }
        if(!paint && !normals && !elevationMap && owner==-1 && height<0 && normal.Z<.9999f &&
            (scene.Frame.World.ReviewBasin!=null || mesh?.CoastNormals.ContainsKey(a)==true))
        {
            // One continuous clay highlight across the turn. A top key
            // keeps the shallow face distinct from the horizontal water.
            var area=scene.Frame.Area;
            var offset=new Vector3(area.X,area.Y,0);
            Vector3 At(Vector3 p)=>mesh!=null && mesh.CoastNormals.TryGetValue(p,out var sum)
                ?Vector3.Normalize(sum):scene.Frame.World.ReviewBasin?.VertexNormal(p+offset,normal)??normal;
            float Tone(Vector3 p)=>112+Vector3.Dot(calibration.Normal(At(p)),
                new Vector3(-22,-10,71))+p.Z*calibration.ZScale*.48f;
            float l=Tone(a),r=Tone(b),s=Tone(c),t=Tone(d);
            a=Project(a);b=Project(b);c=Project(c);d=Project(d);
            Triangle(a,b,c,normal,height,tones:new(l,r-l,s-l));
            Triangle(a,c,d,normal,height,tones:new(l,s-l,t-l));
            return;
        }
        a=Project(a);b=Project(b);c=Project(c);d=Project(d);
        uint ink=!artAngle && fixtureInk!=0?fixtureInk:
            unpainted && !rockSide && !underDeck && !paintHiddenGround?OrbitArt.UnpaintedBuilding:0;
        bool backFloor=paintHiddenGround && unpainted && !rockSide && !underDeck && scene.Terrain?.Landscape!=null;
        Triangle(a,b,c,normal,height,underDeck,spriteInk:ink,rockSide:rockSide,backFloor:backFloor,fixtureMetal:fixtureInk!=0 && !transmits);
        Triangle(a,c,d,normal,height,underDeck,spriteInk:ink,rockSide:rockSide,backFloor:backFloor,fixtureMetal:fixtureInk!=0 && !transmits);
    }

    // Keep each child inside its parent on BOTH axes. A weighted float
    // lerp can move a grid-aligned edge by an ulp, reopening a cut just
    // closed on the other axis. Order endpoints for identical shared seams.
    internal static Vector3 WaterCut(Vector3 a,Vector3 b,bool across,float cut)
    {
        float first=across?a.X:a.Y,last=across?b.X:b.Y;
        if(first>last){(a,b)=(b,a);(first,last)=(last,first);}
        float u=across?a.Y:a.X,v=across?b.Y:b.X;
        double t=((double)cut-first)/((double)last-first);
        float along=Math.Clamp((float)(u+((double)v-u)*t),Math.Min(u,v),Math.Max(u,v));
        return across?new(cut,along,a.Z):new(along,cut,a.Z);
    }

    // Cut flat panels on the same world texel grid, including the
    // slanted triangles between bank knots. Clipping a triangle or
    // rectangle to an axis-aligned window gives at most eight corners.
    void WaterPatch(Span<Vector3> points,int depth=0)
    {
        if(points.Length<3)return;
        var lo=points[0];var hi=lo;
        foreach(var p in points){lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
        if(!InView((lo+hi)*.5f,(hi-lo)*.5f+new Vector3(0,0,CursorRipples.Amplitude)))return;
        if(hi.X<=lo.X || hi.Y<=lo.Y)return;
        bool across=Ceiling(hi.X)-Floor(lo.X)>=Ceiling(hi.Y)-Floor(lo.Y);
        float start=across?lo.X:lo.Y,end=across?hi.X:hi.Y;
        float cut=Floor((Floor(start)+Ceiling(end))*.5f);
        // Even a 65536 by 65536 panel reaches single texels in 32 bisections.
        if(depth<32 && cut>start && cut<end && Rings.Reaches(lo,hi))
        {
            Span<Vector3> left=stackalloc Vector3[8],right=stackalloc Vector3[8];
            int l=0,r=0;
            var prev=points[^1];
            foreach(var next in points)
            {
                float a=across?prev.X:prev.Y,b=across?next.X:next.Y;
                if(a<cut && b>cut || b<cut && a>cut)
                {
                    var q=WaterCut(prev,next,across,cut);
                    left[l++]=right[r++]=q;
                }
                if(b<=cut)left[l++]=next;
                if(b>=cut)right[r++]=next;
                prev=next;
            }
            WaterPatch(left[..l],depth+1);
            WaterPatch(right[..r],depth+1);
            return;
        }
        float tide=lo.Z==TidalArt.BeachWater?Rings.Tide:0;
        for(int i=0;i<points.Length;i++)points[i].Z+=Rings.At(scene,points[i])+tide;
        var origin=points[0];
        if(points.Length==4 && hi.X-lo.X==1 && hi.Y-lo.Y==1 &&
            lo.X==Floor(lo.X) && lo.Y==Floor(lo.Y) &&
            (points[0].Z!=lo.Z || points[1].Z!=lo.Z || points[2].Z!=lo.Z || points[3].Z!=lo.Z))
        {
            // Only refine complete grid squares. Clipped bank polygons
            // retain all their exact knots and the same outer edges.
            int corners=0;
            foreach(var p in points)
                if((p.X==lo.X || p.X==hi.X) && (p.Y==lo.Y || p.Y==hi.Y))
                    corners|=1<<((p.X==lo.X?0:1)+(p.Y==lo.Y?0:2));
            if(corners==15)
            {
                var center=Project(lo+new Vector3(.5f,.5f,Rings.Center(scene,lo)+tide));
                // The cross of the diagonals gives the same smooth tangent
                // as the four-corner derivative used in the reflection pass.
                var normal=Vector3.Normalize(Vector3.Cross(points[2]-origin,points[3]-points[1]));
                if(normal.Z<=0)return;
                var a=Project(points[3]);
                foreach(var p in points)
                {
                    var b=Project(p);
                    Triangle(center,a,b,normal,lo.Z,wave:true);
                    a=b;
                }
                return;
            }
        }
        var projected=Project(origin);
        for(int i=2;i<points.Length;i++)
        {
            var b=points[i-1];var c=points[i];
            var n=Vector3.Cross(b-origin,c-origin);
            if(n.Z<=0)continue;
            Triangle(projected,Project(b),Project(c),Vector3.Normalize(n),lo.Z,wave:true);
        }
    }

    void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 normal,float height,bool underDeck=false,float corner=-1,
        uint spriteInk=0,MachinePaint? machine=null,Vector3 machineOrigin=default,Vector3 tones=default,bool wave=false,bool rockSide=false,bool backFloor=false,bool fixtureMetal=false)
    {
        IndoorWall.Trim trim=default;
        bool roomTrim=owner>=0 && scene.Frame.World.RoomTrim.TryGetValue(owner,out trim);
        bool glassRim=roomTrim && trim.GlassTile>=0;
        if(roomTrim && !glassRim && normal.Z<.8f)spriteInk=0xff808080u;
        bool glassFrame=owner>=0 && GlassRoomArt.Frame(scene.Proxies[owner].Art.Design);
        if(owner>=0 && (!glassFrame && IndoorWall.Model(scene.Proxies[owner].Art.Design) && IndoorWall.Unpainted(normal) ||
            !artAngle && scene.Frame.Indoors && scene.Proxies[owner].Art.Kind==Kind.Furniture && normal.Y<-.6f))
            spriteInk=0xff808080u;
        var min=Vector3.Min(a,Vector3.Min(b,c));
        var max=Vector3.Max(a,Vector3.Max(b,c));
        if(max.X<0 || min.X>=rw || max.Y<firstRow || min.Y>=endRow)return;
        bool wall=paint && owner>=0 && !glassFrame && scene.Proxies[owner].Art.Design!=Design.None &&
            scene.Proxies[owner].Mesh!=null && MathF.Abs(normal.Z)<.01f &&
            (MathF.Abs(normal.X)>.99f || normal.Y<-.99f ||
             scene.Proxies[owner].Art.Design==Design.MapOasis && normal.Y<0);
        bool detailed=normals && sheet==null && !underDeck && spriteInk==0 &&
            scene.HasRelief(owner);
        bool buildingPaint=spriteInk==0 && (paint || detailed) && !artAngle && owner>=0 && sheet==null &&
            OrbitArt.Building(scene.Proxies[owner].Art);
        bool ranch=paint && owner>=0 && RanchArt.Model(scene.Proxies[owner].Art.Design);
        bool treehouse=paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.MapIslandTreehouse &&
            (Abs(normal.X)>.48f || normal.Y<-.2f);
        bool islandThatch=paint && owner>=0 && scene.Proxies[owner].Art.Design==Design.MapIslandCabin &&
            normal.Z>.03f && normal.Y+normal.Z<.23f && height>foundation+53;
        bool fountain=paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.MapTownFountain;
        bool fountainWall=fountain && normal.Y+normal.Z<.08f &&
            Abs(normal.Z)<.4f && height<foundation+scene.Proxies[owner].Art.Height*.29f;
        bool fountainPool=fountain && normal.Z>.999f &&
            Abs(height-foundation-PublicScenery.FountainWater)<.01f;
        bool transportWall=paint && owner>=0 && scene.Proxies[owner].Art.Kind==Kind.Transport &&
            normal.Y+normal.Z<.15f && normal.Z>-.4f;
        bool reviewGround=owner<0 && sheet==null && scene.Frame.World.ReviewBasin!=null;
        // The near face projects to a line in the original view. It has
        // no source texels, so never smear the pool across its back.
        bool unseenBank=!wave && reviewGround && height<0 && Abs(normal.Y+normal.Z)<.0001f;
        if(unseenBank && artAngle)return;
        if(unseenBank)spriteInk=OrbitArt.UnpaintedBuilding;
        bool coastGround=owner<0 && height<0 && scene.Frame.World.Coast!=null;
        bool rockLight=!wave && !unseenBank && (paint || normals) && (normal.Y>.15f || reviewGround || coastGround) && sheet==null &&
            (owner<0 || scene.Proxies[owner].Form==Form.Cliff);
        var rock=scene.Frame.World.Rock;
        var stonePaint=scene.Frame.World.RockPaint??rock;
        bool meadowBankFace=!artAngle && owner<0 && sheet==null && rock!=null && height<0 &&
            Abs(normal.Z)<.93f && scene.Terrain?.HasMeadowCreek==true;
        // Only invent rock paint where the original game camera
        // cannot see the slope. Preserve the visible bank's own texels.
        bool shoreRock=!wave && rock!=null && owner<0 && sheet==null && height<0 &&
            (normal.Z>0 && normal.Z<.99f && normal.Y+normal.Z<=0 ||
             scene.Frame.FarmCliffs && normal.Y>.99f && Abs(normal.Z)<.01f);
        bool sideRock=rock!=null && sheet==null && (rockSide && !artAngle || Abs(normal.X)>.99f && Abs(normal.Z)<.01f &&
            (owner>=0 ? scene.Proxies[owner].Form is Form.Plateau or Form.Cliff : scene.Terrain!=null));
        bool mesaBack=rock!=null && sheet==null && owner<0 && !artAngle && normal.Y<-.99f &&
            Abs(normal.Z)<.01f && scene.Terrain!=null;
        // The game's rope pass overlays the bank at the posts. Keep
        // that authored coverage where the camera matches the sprite;
        // rotated views still resolve actual terrain and rope depth.
        bool bridgeMask=artAngle && (scene.Frame.Suspensions.Length!=0 || scene.Frame.World.GorgeSpans.Length!=0) &&
            owner<0 && sheet==null;
        var jungle=scene.Frame.World.Jungle;
        bool jungleMask=artAngle && jungle!=null && owner!=-2;
        var cavernPlants=scene.Frame.World.CavernPlants;
        bool shrubMask=artAngle && cavernPlants!=null && owner>=-1;
        bool cavernShrub=shrubMask && cavernPlants!.Contains(owner);
        // The warehouse's painted crates overlap in several layers.
        // Match their native order only at the original game angle.
        bool warehouseMask=artAngle && scene.Frame.World.CenterWarehouse && owner>=0 && sheet==null;
        // Native hedge crowns and foreground props overlap across the
        // maze lanes. Preserve their paint order at the game angle.
        bool mazeMask=artAngle && scene.Frame.World.Maze && owner>=-1 && sheet==null;
        bool mazePart=mazeMask && owner>=0 && MazeArt.Model(scene.Proxies[owner].Art.Design);
        uint color=paint?0:Shade(normal,height);
        b-=a;c-=a;
        float det=b.X*c.Y-c.X*b.Y;
        if(Abs(det)<.0001f)return;
        float inv=1/det;
        // Neighboring strips may be hundreds of pixels long but less
        // than a pixel deep. Use a screen-space edge tolerance so a
        // shared edge cannot drop a sample through float roundoff.
        float pad=.00025f*Abs(inv);
        float uPad=pad*(Abs(c.X)+Abs(c.Y)),vPad=pad*(Abs(b.X)+Abs(b.Y));
        float sumPad=pad*(Abs(b.X-c.X)+Abs(b.Y-c.Y));
        // Clip the three half-planes on each scanline. Long diagonal
        // ground strips cover only a few samples of their bounding box.
        static void Clip(float slope,float bias,ref float l,ref float r)
        {
            if(slope>0)l=Max(l,-bias/slope);
            if(slope<0)r=Min(r,-bias/slope);
        }
        bool inferredCliff=owner>=0 && scene.Proxies[owner].Form is Form.Cliff or Form.Plateau;
        var editedTerrain=inferredCliff?scene.Terrain:null;
        var fish=normalFish!=null && owner==-1 && normal.Z>.999f &&
            scene.Water!.Levels.Contains((int)height)?normalFish:null;
        for(int y=Math.Max(firstRow,(int)min.Y);y<=Math.Min(endRow-1,(int)max.Y);y++)
        {
            float l=min.X,r=max.X;
            if(max.X-min.X>12)
            {
                float t=y+.5f-a.Y;
                l-=a.X;r-=a.X;
                Clip(c.Y*inv,uPad-t*c.X*inv,ref l,ref r);
                Clip(-b.Y*inv,vPad+t*b.X*inv,ref l,ref r);
                Clip((b.Y-c.Y)*inv,1+sumPad+t*(c.X-b.X)*inv,ref l,ref r);
                l+=a.X;r+=a.X;
            }
            for(int x=Math.Max(0,(int)l);x<=Math.Min(rw-1,(int)r);x++)
            {
                float dx=x+.5f-a.X,dy=y+.5f-a.Y;
                float u=(dx*c.Y-dy*c.X)*inv,v=(dy*b.X-dx*b.Y)*inv;
                if(u < -uPad || v < -vPad || u+v>1+sumPad)continue;
                float z=a.Z+u*b.Z+v*c.Z;
                int i=y*rw+x;
                if(z<=depth[i])continue;
                // A mirrored camera looks up from below the surface.
                // Clip at the waterline per sample, even for a triangle
                // whose other end is an exposed piece of shoreline.
                if(up<0 && scene.Water is {Levels.Length:1} lake &&
                    Unproject(x,y,z).Z<=lake.Levels[0]+.0001f)continue;
                if(drawingBed!=null)
                {
                    BottomFragment(x,y,i,z,normal,spriteInk);
                    continue;
                }
                if(editedTerrain?.HasElevationEdits==true)
                {
                    var point=Unproject(x,y,z);
                    if(editedTerrain.ReplacesInferredCliff(point))continue;
                }
                if(bridgeMask || jungleMask || warehouseMask || shrubMask || mazeMask || glassRim && artAngle && paint)
                {
                    int sx=(int)Floor(pivot.X+(x+.5f-anchor.X)/scale);
                    int sy=(int)Floor(pivot.Y-pivot.Z+(y+.5f-anchor.Y)/scale);
                    if((uint)sx<w && (uint)sy<h)
                    {
                        int source=sy*w+sx,visibleOwner=scene.Frame.Owner[source];
                        if(glassRim && artAngle && paint && visibleOwner!=owner)continue;
                        // The native AlwaysFront border draws over scene
                        // depth in the game camera. The fitted crowns
                        // use actual depth once the camera rotates.
                        if(jungleMask && jungle![source]==JunglePaint.Crown && visibleOwner!=owner)continue;
                        // The cliff vegetation uses authored drawing order
                        // at game pitch and physical depth in orbit.
                        if(shrubMask && visibleOwner!=owner &&
                            (cavernShrub || cavernPlants!.Contains(visibleOwner)))continue;
                        if(mazeMask && visibleOwner!=owner &&
                            (mazePart || MazeArt.Model(scene.Proxies[visibleOwner].Art.Design)))continue;
                        if(warehouseMask && visibleOwner!=owner && CenterRoomArt.Box(scene.Proxies[visibleOwner].Art.Design))
                            continue;
                        if(bridgeMask)
                        {
                            var prop=scene.Proxies[visibleOwner];
                            if((prop.Art.Design==Design.IslandSuspension || GorgeBridge.Model(prop.Art.Design)) && prop.Mesh!=null)continue;
                        }
                    }
                }
                depth[i]=z;
                if(PickOwners!=null)PickOwners[i]=owner==-1 && sheetPick>=0?sheetPick:owner;
                if(tones.X>0)
                {
                    pixels[i]=Clay(tones.X+u*tones.Y+v*tones.Z);
                    continue;
                }
                if(elevationMap)
                {
                    pixels[i]=ElevationScale.Color(z+pivot.Z*calibration.ZScale);
                    continue;
                }
                if(paint || detailed || rockLight || normals && (sideRock || mesaBack))
                {
                    var p=Unproject(x,y,z);
                    var uv=wave?new Vector2(p.X,p.Y-height):transportWall?OrbitArt.TransportWall(scene.Proxies[owner],p,normal,foundation):
                        wall?OrbitArt.Wall(scene.Proxies[owner],p,normal,foundation,corner):ArtCamera.Project(p);
                    if(timber.Oval && normal.Z>.99f && !artAngle && scene.Fences.ShortCap(owner))
                        uv.Y=timber.CapRow(p.Y);
                    if(roomTrim && !artAngle)uv=ArtCamera.Project(p)+new Vector2(0,trim.PaintShift);
                    if(ranch)uv=RanchArt.Wrap(scene.Proxies[owner],p,normal,foundation,uv);
                    if(treehouse)uv=IslandTreehouseArt.HiddenPaint(scene.Proxies[owner],p,foundation);
                    if(fountainWall)uv=PublicScenery.FountainWall(scene.Proxies[owner],p,foundation);
                    if(fountainPool && scene.Frame.World.Paint.TryGetValue(owner,out var poolArt))
                        uv=PublicScenery.FountainPoolPaint(poolArt,scene.Proxies[owner].Art,uv);
                    if(paint && !artAngle && owner>=0 &&
                       scene.Proxies[owner].Art.Design is (Design.MapTheater or Design.MapTheaterSign or Design.MapLimousine))
                        uv=OrbitArt.TheaterPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(islandThatch)uv=IslandArt.CabinRoof(scene.Proxies[owner],p,foundation);
                    if(paint && !artAngle && owner>=0 &&
                       scene.Proxies[owner].Art.Design is (Design.MapSwampHut or Design.MapSwampTree))
                        uv=SwampArt.OrbitPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && FestivalArt.Model(scene.Proxies[owner].Art.Design))
                        uv=FestivalArt.OrbitPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && scene.Frame.World.Maze)
                        uv=MazeArt.OrbitPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && TownUpgradeArt.Model(scene.Proxies[owner].Art.Design))
                        uv=TownUpgradeArt.OrbitPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && WoodlandArt.Model(scene.Proxies[owner].Art.Design))
                        uv=WoodlandArt.OrbitPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.MapStationCanopy)
                        uv=RailStationArt.Paint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.Well)
                        uv=OrbitArt.WellRoofPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.Mill)
                        uv=OrbitArt.MillPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.Stable)
                        uv=OrbitArt.StablePaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.Hutch)
                        uv=OrbitArt.HutchPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.GoldClock)
                        uv=OrbitArt.GoldClockPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.Hut)
                        uv=OrbitArt.HutPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    bool obelisk=paint && !artAngle && owner>=0 && Builder.FarmObeliskModel(scene.Proxies[owner].Art.Design);
                    if(obelisk)uv=OrbitArt.ObeliskCrown(scene.Proxies[owner],p,normal,foundation,uv);
                    if(paint && !artAngle && owner>=0 && MuseumArt.Model(scene.Proxies[owner].Art.Design))
                        uv=MuseumArt.HiddenPaint(scene.Proxies[owner],p,normal,foundation,uv);
                    if(sheet?.Volume!=null)uv-=new Vector2(sheet.OffsetX*.25f,sheet.OffsetY*.25f);
                    int sx=(int)Floor(uv.X),sy=(int)Floor(uv.Y);
                    if(glassFrame && !artAngle && normal.Z>.5f && height>=GlassRoomArt.RailHeight-1)
                        sy=GlassRoomArt.CapRow(scene.Proxies[owner].Art,sx,sy);
                    var lightNormal=normal;
                    bool metal=fixtureMetal;
                    // The concealed part of the approach projects onto
                    // the grass above it. Only the Back sprite owns the
                    // dirt and surface detail on this side of the wall.
                    uint backInk=0;
                    if(backFloor && (uint)sx<w && (uint)sy<h && scene.Frame.TerrainSprites is { } map)
                    {
                        int mx=sx+scene.Frame.Area.X,my=sy+scene.Frame.Area.Y;
                        if(map.BackFloor(mx/16,my/16) is { } floor)
                        {
                            int pixel=(my&15)*16+(mx&15);
                            if(floor.Color(pixel)>>24==255)
                            {
                                backInk=floor.Color(pixel);
                                lightNormal=floor.Relief(pixel,normal);
                            }
                        }
                    }
                    else if(rockLight && (uint)sx<w && (uint)sy<h)
                    {
                        int j=sy*w+sx;
                        if((reviewGround || coastGround && scene.Terrain?.CoastAt(sx,sy)!=null) &&
                            scene.Terrain?.Bank(j)==true)lightNormal=scene.Normal[j];
                        else if((scene.Terrain is { } normalLand && (normalLand.IsFace(j) || normalLand.NativeRiser(j)) ||
                            scene.Proxies[scene.Frame.Owner[j]].Form==Form.Cliff)
                            && Vector3.Dot(scene.SurfaceNormal[j],normal)>.99f)
                            lightNormal=scene.Normal[j];
                    }
                    bool terrainSample=owner<0 && sheet==null && (uint)sx<w && (uint)sy<h;
                    int sample=sy*w+sx;
                    bool quarryWall=terrainSample && scene.Terrain?.QuarryWall(sample)==true;
                    bool westGorge=terrainSample && scene.Terrain?.WestGorgeSurface(sample)==true;
                    bool islandWest=artAngle && terrainSample && scene.Terrain is { } land &&
                        land.GradedCourse(sample) && land.Tile(sx,sy).IslandWestLanding;
                    bool islandTrail=terrainSample && scene.Terrain is { } trail &&
                        trail.GradedCourse(sample) && trail.Tile(sx,sy).IslandTrailReturn;
                    bool eastReturn=terrainSample && scene.Terrain is { } east &&
                        east.GradedCourse(sample) && east.Tile(sx,sy).IslandEastReturn;
                    bool cavern=terrainSample && scene.Terrain?.CavernCourse(sample)==true;
                    bool cliffArt=artAngle && (quarryWall || westGorge || islandWest || islandTrail || cavern || eastReturn);
                    bool quarrySide=rock!=null && !artAngle && quarryWall &&
                        (scene.Terrain!.QuarryReturn(sample) && Abs(normal.Z)<.96f ||
                         Abs(normal.X)>.52f && Abs(normal.Z)<.48f);
                    bool westGorgeSide=rock!=null && !artAngle && westGorge &&
                        Abs(normal.X)>.52f && Abs(normal.Z)<.48f && scene.Terrain!.WestGorgeFace(sample);
                    bool trailSide=rock!=null && !artAngle && Abs(normal.Z)<.8f &&
                        (islandTrail && normal.X>.42f || eastReturn && normal.X<-.42f);
                    bool returnSide=rock!=null && !artAngle && terrainSample && Abs(normal.X)>.48f &&
                        Abs(normal.Z)<.75f && scene.Terrain is { } cliff &&
                        (cliff.CliffReturn(sx,sy) || cliff.ReturnDetail(sample)!=null ||
                         cliff.Tile(sx,sy).IslandSoutheastCliff && cliff.IsFace(sample));
                    bool creekSide=meadowBankFace && terrainSample &&
                        scene.Terrain?.Tile(sx,sy) is {MeadowCreek:true,Water:true} &&
                        (normal.Y+normal.Z<=.03f || WaterSurface.PaintedWater(OrbitArt.Rgb(scene.Frame,sample)));
                    bool groveSide=rock!=null && !artAngle && terrainSample && Abs(normal.Z)<.75f &&
                        (Abs(normal.X)>.5f || normal.Y+normal.Z<.04f) &&
                        scene.Terrain?.Tile(sx,sy).GroveTerrace==true;
                    bool behindGrass=rock!=null && terrainSample && !artAngle &&
                        scene.Terrain is {CliffGrass.Count:>0} turf && turf.CliffGrass.TryGetValue(sample,out var grass) &&
                        p.Z<grass.Center-.5f && p.Z<=turf.Height(sample)+.35f;
                    bool caveFace=terrainSample && spriteInk==0 && scene.Terrain?.CaveFace(sample)==true;
                    if(caveFace && !sideRock && Vector3.Dot(scene.SurfaceNormal[sample],normal)>.85f)
                        lightNormal=scene.Normal[sample];
                    bool caveSide=rock!=null && !artAngle && caveFace && Abs(normal.X)>.96f;
                    bool exposedStone=behindGrass || sideRock || caveSide || returnSide || creekSide || groveSide || quarrySide || westGorgeSide || trailSide || mesaBack && (uint)sx<w && (uint)sy<h &&
                        scene.Terrain!.Tile(sx,sy).DesertMesa;
                    var coolingRock=scene.Frame.World.CalderaRock;
                    bool hiddenCooling=terrainSample && !artAngle && coolingRock!=null &&
                        p.Z is >=Terrain.DefaultWater and <=0 && Abs(normal.Z)<.94f &&
                        scene.Terrain?.Tile(sx,sy).CalderaLava==true &&
                        (normal.Y+normal.Z<=.03f || CalderaArt.LavaInk(OrbitArt.Rgb(scene.Frame,sample)));
                    uint rockInk=0;
                    if(hiddenCooling)(rockInk,lightNormal)=OrbitArt.RockSide(coolingRock!,p,normal);
                    else if(exposedStone)(rockInk,lightNormal)=OrbitArt.RockSide(rock!,p,normal,stonePaint);
                    if(normals)
                    {
                        if(detailed && (!buildingPaint || OrbitArt.HasBuildingPaint(scene,owner,p,normal,foundation)))
                            lightNormal=scene.PaintedNormal(p,lightNormal,owner);
                        if(sheet?.Prop?.HasRelief==true)
                            lightNormal=sheet.ShadingNormal((int)Floor(p.X),(int)Floor(p.Y-p.Z),calibration,lightNormal);
                        color=Pack(Scene.EncodeNormal(calibration.Normal(lightNormal)));
                    }
                    else
                    {
                        uint gateInk=sheet?.Gate!=null?sheet.Pixel(sx,sy):0;
                        uint trimInk=roomTrim?scene.Frame.World.Paint[owner].Pixel(sx,sy):0;
                        // The barn divider uses two painted elbows to hide
                        // the cutaway. On the physical west wall, continue
                        // the adjacent straight beam through both tiles.
                        if(roomTrim && !artAngle && normal.Z>.8f &&
                            trim.Strip is {StraightOffset:var stripOffset} && stripOffset!=0 &&
                            (uint)sx<w && (uint)(sy+stripOffset)<h &&
                            scene.Frame.World.Paint.TryGetValue(scene.Frame.Owner[(sy+stripOffset)*w+sx],out var straight))
                            trimInk=straight.Pixel(sx,sy+stripOffset);
                        if(glassRim && !artAngle && (normal.Z<.8f || trimInk==0))
                            trimInk=GlassRoomArt.WallInk(scene.Frame.World.Paint[owner],trim,p,foundation);
                        // The fitted channel is a single-valued surface in
                        // sprite space. Every rotation has the same painted
                        // UV, including the two different rock courses.
                        bool pasturePond=terrainSample && !artAngle && scene.Terrain?.Tile(sx,sy).FourCornersPond==true;
                        uint shoreInk=terrainSample && paint && scene.Frame.World.ReviewBasin==null &&
                            (scene.Terrain?.CoastAt(sx,sy)==null || pasturePond)
                            ?OrbitArt.Shore(scene,sample,normal,artAngle):0;
                        uint obeliskInk=obelisk?OrbitArt.ObeliskBack(scene,owner,p,normal,foundation):0;
                        uint bowlInk=0;
                        if(paint && !artAngle && owner>=0 && scene.Frame.World.PetBowls.TryGetValue(owner,out var bowl))
                        {
                            var proxy=scene.Proxies[owner];
                            bowlInk=bowl.Sample(proxy.Art.Design,p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation),normal);
                        }
                        uint bedInk=0;
                        if(paint && !artAngle && owner>=0 && scene.Frame.World.Beds.TryGetValue(owner,out var bed))
                        {
                            var proxy=scene.Proxies[owner];
                            bedInk=bed.Sample(p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation),normal);
                        }
                        uint shelfInk=0;
                        if(paint && !artAngle && owner>=0 && scene.Frame.World.Bookcases.TryGetValue(owner,out var shelves))
                        {
                            var proxy=scene.Proxies[owner];
                            shelfInk=shelves.Sample(p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation),normal);
                        }
                        if(paint && !artAngle && owner>=0 && scene.Frame.World.Dressers.TryGetValue(owner,out var cabinet))
                        {
                            var proxy=scene.Proxies[owner];
                            shelfInk=cabinet.Sample(p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation),normal);
                        }
                        if(paint && !artAngle)
                        {
                            if(sheet?.Prop?.Upholstery is { } cushions)
                                shelfInk=cushions.Sample(p-machineOrigin,normal);
                            else if(owner>=0 && scene.Proxies[owner].Mesh?.NativeContacts==true &&
                                scene.Frame.World.Upholstered.TryGetValue(owner,out var couch))
                            {
                                var proxy=scene.Proxies[owner];
                                shelfInk=couch.Sample(p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation),normal);
                            }
                        }
                        if(paint && !artAngle && owner>=0 && scene.Frame.World.Aquariums.TryGetValue(owner,out var tankArt))
                        {
                            var proxy=scene.Proxies[owner];
                            shelfInk=tankArt.SolidInk(p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation),normal);
                        }
                        if(paint && !artAngle && owner>=0 && scene.Frame.World.Fixtures.TryGetValue(owner,out var fixture))
                        {
                            var proxy=scene.Proxies[owner];
                            shelfInk=fixture.Sample(p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation),normal);
                        }
                        if(paint && !artAngle && owner>=0 && scene.Frame.World.Hearths.TryGetValue(owner,out var hearth))
                        {
                            var proxy=scene.Proxies[owner];
                            shelfInk=hearth.Sample(p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation),normal);
                        }
                        bool belowWetCliff=terrainSample && normal.Z>.7f && height<0 &&
                            scene.Terrain is { } shoreLand && (shoreLand.WetCliffRock(sample) || shoreLand.Plank(sample)) &&
                            height<=shoreLand.WaterLevel(sx,sy)+Rings.Tide;
                        // Keep the original tint and shadows at the game angle.
                        // In orbit a cut surface samples its own sheet. Exposed
                        // joins use rock, never a tread below the wall.
                        uint layerInk=backInk;
                        if(backInk==0 && !artAngle && terrainSample && !underDeck && !wave && !exposedStone &&
                            normal.Y+normal.Z>.001f && scene.Terrain is {Landscape:not null} layerLand &&
                            layerLand.LayerPaint(sx,sy) && layerLand.LayerAt(sx,sy,out var layer))
                        {
                            uint srcInk=layer.Color(layerLand.LayerPixel(sx,sy));
                            if(srcInk>>24==255)layerInk=srcInk;
                        }
                        // A captured lamp halo already includes the native
                        // lighting. Shade the underlying stone once in orbit.
                        if(caveFace && !artAngle && !exposedStone && scene.Frame.Underlay?[sample] is uint stone &&
                            stone>>24==255 && scene.Frame.Sprites[scene.Frame.Owner[sample]].Kind==Kind.Ridge)
                            layerInk=stone;
                        if(caveFace && !artAngle && !exposedStone && scene.Terrain!.LampBacking(sample) is uint backing && backing!=0)
                            layerInk=backing;
                        uint ink=portalPart!=PortalPart.None?PortalInk(p,normal):
                            buildingPaint && !OrbitArt.HasBuildingPaint(scene,owner,p,normal,foundation)
                            ?OrbitArt.UnpaintedBuilding:
                            rockSide && exposedStone?rockInk:shoreInk!=0?shoreInk:
                            obeliskInk!=0?obeliskInk:bowlInk!=0?bowlInk:bedInk!=0?bedInk:shelfInk!=0?shelfInk:
                            cliffArt?OrbitArt.Rgb(scene.Frame,sy*w+sx):spriteInk!=0?spriteInk:
                            roomTrim?(trimInk!=0?trimInk:0xff808080u):gateInk!=0?gateInk:
                            timber.Ink!=0?scene.Fences.UsesNativeWood(owner) && (uint)sx<w && (uint)sy<h &&
                                scene.Frame.Owner[sy*w+sx]==owner
                                ?OrbitArt.Rgb(scene.Frame,sy*w+sx):timber.Sample(scene.Frame.World.RailPaint,p,normal):
                            belowWetCliff?OrbitArt.River(scene,sx,sy,scene.Terrain!.WaterLevel(sx,sy)):
                            underDeck?OrbitArt.River(scene,sx,sy,height):
                            exposedStone || hiddenCooling?rockInk:layerInk!=0?layerInk:
                            shoreRock && (!terrainSample || scene.Terrain?.NativeRiser(sample)!=true)?stonePaint![((int)Floor(p.X+p.Y)&15)+16*((int)Floor(8-p.Z)&31)]:
                            machine!=null?machine.Sample(p-machineOrigin,normal,out metal):
                            sheet?.Prop?.LidPaint is { } lidPaint?lidPaint.Sample(p-machineOrigin,normal):
                            OrbitArt.Sample(scene,owner,sheet,sx,sy);
                        if(owner<0 && sheet==null && normal.Z>.7f && !underDeck)
                        {
                            if(Soil!=null)ink=Soil.Sample(sx,sy,ink);
                            if(channel==DisplayMode.Original && OriginalInk!=null)ink=OriginalInk.Sample(sx,sy,ink);
                        }
                        if(machine!=null)
                        {
                            var mineral=owner>=0?scene.Proxies[owner].Mesh?.Mineral:sheet?.Prop?.Mineral;
                            if(mineral is Boulder form && form!=Boulder.None)metal=FieldStone.Polished(form,ink);
                        }
                        if(owner>=0 && ArchitecturalRelief.HasPolish(scene.Frame.Sprites[owner].Design))
                        {
                            var surface=scene.Frame.Sprites[owner];
                            metal=ArchitecturalRelief.Polished(surface.Design,ink,sx-surface.X,sy-surface.Y);
                        }
                        if(owner>=0 && scene.Frame.Sprites[owner].Design==Design.MapHaleyHouse &&
                            normal.Y>0 && !hiddenCooling)
                        {
                            var house=scene.Frame.Sprites[owner];
                            metal=MachinePaint.MetalTexel(house.Design,house.Width,sx-house.X,house.Y+house.Height-sy);
                        }
                        if(materialChannel)color=MaterialPixel(owner,sx,sy,ink,metal,underDeck || belowWetCliff);
                        else if(fragmentNormal!=null)
                        {
                            fragmentNormal[i]=lightNormal;fragmentOwner![i]=owner;fragmentMetal![i]=metal;
                            color=ink;
                        }
                        else color=cliffArt || channel==DisplayMode.Original?ink:Pack(OrbitArt.Tint(ink,lightNormal));
                    }
                }
                // Only replace the visible water triangle's diagnostic
                // color. Keep depth and all subsequent occlusion tests.
                if(fish!=null)
                {
                    var hit=Unproject(x,y,z);
                    int col=(int)Floor(hit.X),row=(int)Floor(hit.Y-hit.Z);
                    int source=row*w+col;
                    if((uint)col<w && (uint)row<h && Abs(hit.Z-scene.Height[source])<.01f &&
                        fish.Read(source,out var body))color=body.Inspection(channel);
                }
                pixels[i]=color;
            }
        }
    }
}
