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

internal sealed partial class Survey : WorldPrimitives
{
    readonly int w,h,rw,rh;
    readonly float[] depth;
    readonly uint[] pixels;
    readonly float sin,cos,up,forward,scale,vertical;
    readonly bool normals,paint,artAngle;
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
    internal RoomDraw? OnlyRoomSprite {get;init;}
    internal bool OnlyGround {get;init;}
    Cutout? sheet;
    float foundation;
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
        Reconstruction calibration=default,DisplayMode channel=DisplayMode.Lit)
    {
        this.w=w;this.h=h;this.pixels=pixels;this.normals=normals;this.mesh=mesh;
        this.calibration=calibration;this.view=view;
        this.channel=channel;
        materialChannel=ReviewLayers.IsMaterial(channel);
        this.paint=paint && !normals;
        artAngle=view.Yaw==0 && view.Elevation==calibration.Pitch;
        rw=lens?.Width??w;rh=lens?.Height??h;
        depth=reuse??new float[rw*rh];
        sin=Sin(view.Yaw*PI/180);cos=Cos(view.Yaw*PI/180);
        up=view.Elevation==90?1:Sin(view.Elevation*PI/180);forward=view.Elevation==90?0:Cos(view.Elevation*PI/180);
        scale=lens?.Zoom??Min(w,h)/(Sqrt((float)w*w+(float)h*h)+32);
        vertical=view.Elevation==90?scale:scale*calibration.PreviewStretch(cos,forward);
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

    // A pan changes the point under the middle of the pane. Preserve the
    // precise centre ray even on even-sized targets and over empty sky.
    internal Vector3 CenterPoint()
    {
        float z=depth[(rh/2)*rw+rw/2];
        return Unproject((rw-1)*.5f,(rh-1)*.5f,float.IsFinite(z)?z:0);
    }

    Vector3 Unproject(float x,float y,float z)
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
        if(OnlyRoomSprite!=null || OnlyGround)return;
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
                    int actor=ActorRays.Owner(0)-id;
                    float support=0;
                    var finish=metal?new Material(.86f,.24f):new Material(0,.9f);
                    int sx=(int)Floor(point.X),sy=(int)Floor(point.Y-point.Z);
                    if(actors!=null && (uint)actor<actors.Length)
                    {
                        support=target.Supports[actor];
                        finish=actors[actor].SurfaceFinish(pixels[i],metal);
                    }
                    else if(id==-1 && (uint)sx<scene.W && (uint)sy<scene.H &&
                        scene.Ground[sy*scene.W+sx] && Abs(point.Z-scene.Height[sy*scene.W+sx])<=1)
                        finish=scene.Materials[sy*scene.W+sx];
                    else if(id==-1 && face.Y+face.Z>.001f && scene.Terrain is {Landscape:not null} land &&
                        land.LayerMaterial(sx,sy,out var surface))finish=surface;
                    else if(!metal && id>=0 && (uint)sx<scene.W && (uint)sy<scene.H)
                    {
                        int src=sy*scene.W+sx;
                        if(scene.Frame.Owner[src]==id && Abs(point.Z-scene.Height[src])<=1)finish=scene.Materials[src];
                    }
                    var physical=calibration.Normal(face);
                    if(id<=-3)
                        target.Data[i]=Receiver.Moving(point,normal,physical,finish,light.Settings,rgb,glow,support);
                    else
                    {
                        bool sign=ModelLights.Finish(scene,id,point,face.Y>.45f,light.Settings.Torches,
                            target.Sky.PaneDarkness,rgb,ref rgb,ref glow);
                        bool cliff=(uint)sx<scene.W && (uint)sy<scene.H && scene.CliffFace(sy*scene.W+sx) &&
                            Abs(point.Z-scene.Height[sy*scene.W+sx])<=1;
                        target.Data[i]=Receiver.Static(scene,id,point,normal,physical,finish,
                            light.Settings,rgb,glow,sign?id:-1,cliff);
                    }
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

    void Raster(Cutout[]? actors,Cutout[] signs)
    {
        if(OnlyRoomSprite is { } solo)
        {
            owner=solo.Owner;
            if(solo.Piece.Role=="Fixture")
            {
                var fixture=scene.Proxies[owner];
                float support=scene.Support(fixture);
                foundation=support+fixture.Lift;
                Solid(fixture,support);
                return;
            }
            var at=solo.Offset;
            foreach(var f in solo.Faces)
                Triangle(Project(f.A+at),Project(f.B+at),Project(f.C+at),f.Normal,
                    at.Z+(f.A.Z+f.B.Z+f.C.Z)/3);
            return;
        }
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
        if(OnlyGround)return;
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

    protected override void Cap(Vector3 a,Vector3 b,Vector3 c,Vector3 n,float height)
    {
        Triangle(Project(a),Project(b),Project(c),n,height);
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

    void Body(Cutout art,ActorVolume volume)
    {
        sheet=art;
        float support=scene.ActorSupport(art);
        float front=art.AnchorY+support;
        var phase=art.BodyOffset;
        var center=Project(new Vector3(art.Left+art.Width*.5f,front,front-art.Y+art.Top*.5f)+phase);
        float dx=(Abs(cos)*art.Width*.5f+Abs(sin)*volume.Reach)*scale;
        float dy=(Abs(sin)*art.Width*.5f*up+forward*art.Top*.5f+(up+forward)*volume.Reach)*vertical;
        if((center.X+dx<0 || center.X-dx>rw || center.Y+dy<firstRow || center.Y-dy>endRow))return;
        EmitBody(art,volume,front,phase);
    }

    protected override void BodyFace(Vector3 a,Vector3 b,Vector3 c,Vector3 phase,uint ink)
    {
        var normal=Vector3.Cross(b-a,c-a);
        if(Vector3.Dot(normal,new Vector3(sin*forward,cos*forward,up))<=1e-7f)return;
        Triangle(Project(a+phase),Project(b+phase),Project(c+phase),
            Vector3.Normalize(normal),(a.Z+b.Z+c.Z)/3,spriteInk:ink);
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
        if(s.Gate!=null){Gate(s,support);return;}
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
        if((p.X+dx<0 || p.X-dx>rw || p.Y+dy<firstRow || p.Y-dy>endRow))return;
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
            Strip(l,r,y,z,normal);
        }
    }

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
        Loft(p,baseZ);
    }

    protected override void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,bool underDeck=false,bool unpainted=false,bool rockSide=false,bool paintHiddenGround=false,bool liquid=false,bool transmits=false,uint fixtureInk=0)
    {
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
        if(!paint && !normals && owner==-1 && height<0 && normal.Z<.9999f &&
            (mesh?.CoastNormals.ContainsKey(a)==true))
        {
            // One continuous clay highlight across the turn. A top key
            // keeps the shallow face distinct from the horizontal water.
            Vector3 At(Vector3 p)=>mesh!=null && mesh.CoastNormals.TryGetValue(p,out var sum)
                ?Vector3.Normalize(sum):normal;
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
        var fixtureUV=owner>=0 && !artAngle ? scene.Proxies[owner].Mesh?.FixtureUV??default : default;
        var fold=owner>=0 && scene.Proxies[owner].Art.Design==Design.RoomWall &&
            scene.Frame.World.RoomParts.TryGetValue(owner,out var panel)?panel.Fold:null;
        bool glassRim=roomTrim && trim.GlassTile>=0;
        bool returnFace=roomTrim && !glassRim && normal.Z<.8f;
        bool glassFrame=owner>=0 && scene.Proxies[owner].Art.Design==Design.RoomWall && scene.Frame.World.FixtureGlazing.Contains(owner);
        if(owner>=0 && (!roomTrim && !glassFrame && scene.Proxies[owner].Art.Design!=Design.RoomWall && IndoorWall.Model(scene.Proxies[owner].Art.Design) && IndoorWall.Unpainted(normal) ||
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
        // The near face projects to a line in the original view. It has
        // no source texels, so never smear the pool across its back.
        bool coastGround=owner<0 && height<0 && scene.Frame.World.Coast!=null;
        bool rockLight=!wave && (paint || normals) && (normal.Y>.15f || coastGround) && sheet==null &&
            (owner<0 || scene.Proxies[owner].Form==Form.Cliff);
        var rock=scene.Frame.World.Rock;
        var stonePaint=scene.Frame.World.RockPaint??rock;
        bool meadowBankFace=!artAngle && owner<0 && sheet==null && rock!=null && height<0 &&
            Abs(normal.Z)<.93f && scene.Terrain?.HasMeadowCreek==true;
        // Only invent rock paint where the original game camera
        // cannot see the slope. Preserve the visible bank's own texels.
        bool shoreRock=!wave && rock!=null && owner<0 && sheet==null && height<0 &&
            (normal.Z>0 && normal.Z<.99f && normal.Y+normal.Z<=0 ||
             scene.Frame.PlumbBanks && normal.Y>.99f && Abs(normal.Z)<.01f);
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
                if(paint || detailed || rockLight || normals && (sideRock || mesaBack))
                {
                    var p=Unproject(x,y,z);
                    var uv=wave?new Vector2(p.X,p.Y-height):transportWall?OrbitArt.TransportWall(scene.Proxies[owner],p,normal,foundation):
                        wall?OrbitArt.Wall(scene.Proxies[owner],p,normal,foundation,corner):ArtCamera.Project(p);
                    if(fold!=null)
                    {
                        var sprite=scene.Proxies[owner].Art;
                        uv=ArtCamera.Project(p);
                        if(normal.Y<-.001f)uv.Y+=fold.Thickness;
                        uv.X=Math.Clamp(uv.X,sprite.X,sprite.X+15.999f);
                        uv.Y=Math.Clamp(uv.Y,sprite.Y,sprite.Y+15.999f);
                    }
                    if(fixtureUV.X!=0)
                    {
                        var proxy=scene.Proxies[owner];
                        uv.X+=(p.X-proxy.Art.X)*(fixtureUV.X-1)+fixtureUV.Z;
                        uv.Y+=(p.Y-proxy.Front-foundation)*(fixtureUV.Y-1)+fixtureUV.W;
                    }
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
                        if((coastGround && scene.Terrain?.CoastAt(sx,sy)!=null) &&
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
                        (cliff.CliffReturn(sx,sy) ||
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
                        uint trimInk=returnFace?scene.RoomPaint!.Sample(owner,p,normal,foundation):
                            roomTrim?scene.Frame.World.Paint[owner].Pixel(sx,sy):0;
                        if(roomTrim && !returnFace && trim.Timber is {Start:<0} && trimInk==0)
                        {
                            var cap=scene.Frame.World.Paint[owner];
                            trimInk=cap.Pixel(sx,cap.Y-16);
                        }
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
                        uint shoreInk=terrainSample && paint &&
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
                        if(paint && !artAngle && owner>=0 && scene.Proxies[owner].Art.Design==Design.MapFieldCanvas &&
                            scene.Frame.World.Paint.TryGetValue(owner,out var cloth))
                        {
                            var proxy=scene.Proxies[owner];
                            shelfInk=FieldOfficeArt.CanvasPaint(cloth,p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation));
                        }
                        if(paint && !artAngle && owner>=0 && (FarmKitchen.Model(scene.Proxies[owner].Art.Design) ||
                            Builder.SharedFitting(scene.Proxies[owner].Art.Design)) &&
                            scene.Frame.World.Paint.TryGetValue(owner,out var kitchen))
                        {
                            var proxy=scene.Proxies[owner];
                            var local=p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation);
                            if(fixtureUV.X!=0)local=local with {X=local.X*fixtureUV.X+fixtureUV.Z,Y=local.Y*fixtureUV.Y+fixtureUV.W};
                            shelfInk=FarmKitchen.Model(proxy.Art.Design)
                                ?FarmKitchen.Paint(kitchen,proxy.Art.Design,local,normal)
                                :RoomFinish.Sample(kitchen,proxy.Art.Design,local,normal);
                        }
                        if(paint && !artAngle && owner>=0 && scene.Frame.World.Bookcases.TryGetValue(owner,out var shelves))
                        {
                            var proxy=scene.Proxies[owner];
                            var local=p-new Vector3(proxy.Art.X,proxy.Front+foundation,foundation);
                            if(fixtureUV.X!=0)local=local with {X=local.X*fixtureUV.X+fixtureUV.Z,Y=local.Y*fixtureUV.Y+fixtureUV.W};
                            shelfInk=shelves.Sample(local,normal);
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
                            layerLand.SplitAt(sx,sy) && layerLand.LayerAt(sx,sy,out var layer))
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
                                ?OrbitArt.Rgb(scene.Frame,sy*w+sx):
                                scene.Frame.World.Objects.TryGetValue(owner,out var log) && log.Paint.Pixel(sx,sy) is uint wood && wood!=0
                                    ?wood:timber.Sample(scene.Frame.World.RailPaint,p,normal):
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
