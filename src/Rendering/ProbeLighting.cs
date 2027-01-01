using System.Numerics;

namespace StardewPBR;

internal enum LightInspection { Combined, Direct, Bounce, Send, Shadows, Height, Reflections, CursorShadow, BounceDirection, Grid0, Grid1, Grid2, Grid3 }

internal sealed unsafe partial class ShadowDevice
{
    readonly Image geometry=new(),albedo=new(),spread=new(),outgoing=new(),nearBounce=new();
    readonly Image finishes=new(),scattered=new(),nearDirection=new();
    readonly Image[] probeGrids=Enumerable.Range(0,RadianceCascades.Levels).Select(_=>new Image{Half=true}).ToArray();
    bool ProbeGridsActive=>probeGrids[0].Id!=0;
    internal bool GridMarkers=true,GridBlocked;
    internal long GridBytes=>probeGrids.Sum(i=>8L*i.W*i.H);
    uint probeProgram;
    readonly Dictionary<string,int> probeUniforms=new();
    int P(string name)
    {
        if(!probeUniforms.TryGetValue(name,out var id))probeUniforms[name]=id=Location(probeProgram,name);
        return id;
    }
    internal void RepaintLighting()=>PendingLights=true;
    internal LightInspection Inspect=LightInspection.Combined;
    internal int QueuedProbes=>dirtyProbes.Count;
    internal long OldestProbe=>dirtyProbes.Count==0?0:frame-dirtyProbes.Values.Min(job=>job.Since);
    internal int ProbePasses {get;private set;}
    internal long ProbeBytes=>(long)geometry.W*geometry.H*88+CascadeBytes+GridBytes;
    internal double ProbeSubmitMs {get;private set;}
    internal double? ProbeGpuMs {get;private set;}
    internal long? ProbeSettleMs {get;private set;}
    long? probeStarted;
    uint probeTimer;
    bool queryPending;
    const uint TimeElapsed=0x88BF;
    // Time the production cascade draws only. Leave the last completed
    // measurement visible instead of stalling the game for a pending query.
    void ReadProbeTime()
    {
        if(!queryPending)return;
        var read=(delegate* unmanaged<uint,uint,uint*,void>)gl.Get("GetQueryObjectuiv");
        uint result;
        read(probeTimer,0x8867,&result);
        if(result==0)return;
        read(probeTimer,0x8866,&result);
        ProbeGpuMs=result/1e6;
        queryPending=false;
    }
    const int PatchSize=RadianceCascades.Block;
    long lastSubmission;
    internal static int PatchBudget(double elapsedMs)=>elapsedMs>24?1:elapsedMs>18?2:3;
    WeakReference<Scene>? chartScene;
    WeakReference<ModelInstance[]>? chartModels;
    // Keep one pending job per world patch. A newer light edit restarts
    // the blend, retaining the waiting age of an already queued patch.
    readonly record struct Job(long Since,long Due,int Pass);
    readonly Dictionary<(int X,int Y),Job> dirtyProbes=new();
    readonly Dictionary<(LampKey Key,MineSource Profile),Emitter> lastSources=new(),currentSources=new();
    bool lastShadows,lastUnderground;
    void InitializeProbes(string output)
    {
        probeProgram=Link(GpuShader.Vertex,output+GpuShader.Probe);
        use(probeProgram);
        // Stage 2 has no outgoing input. Keep 13 dedicated to window transmission.
        number(P("frontSamples"),11);
        number(P("fireField"),0);number(P("cursorVisibility"),8);
        number(P("finishMap"),15);number(P("mergedDirection"),14);
        number(P("poses"),12);number(P("movingSun"),2);number(P("sunDepth"),1);number(P("cursorDepth"),3);
        number(P("cursorPose"),4);
        number(P("fixtures"),5);number(P("lightTable"),7);
        number(P("terrain"),9);number(P("paint"),10);number(P("outgoing"),11);
        if(gl.Legacy)return;
        int bits=0;
        ((delegate* unmanaged<uint,uint,int*,void>)gl.Get("GetQueryiv"))(TimeElapsed,0x8864,&bits);
        if(error()!=0 || bits==0)return;
        uint timer;
        ((delegate* unmanaged<int,uint*,void>)gl.Get("GenQueries"))(1,&timer);
        probeTimer=timer;
    }
    void DrawProbe(int x,int y,int w,int h,int phase,Image first,Image? second=null,Image? third=null,int vertices=3)
    {
        attach(Framebuffer,Color,Texture,first.Id,0);
        attach(Framebuffer,Color+1,Texture,second?.Id??0,0);
        if(third!=null)attach(Framebuffer,Color+2,Texture,third.Id,0);
        uint* buffers=stackalloc uint[3]{Color,Color+1,Color+2};
        ((delegate* unmanaged<int,uint*,void>)gl.Get("DrawBuffers"))(third!=null?3:second==null?1:2,buffers);
        Complete();
        if(phase>=0)number(P("stage"),phase);
        viewport(x,y,w,h);
        ((delegate* unmanaged<uint,int,int,void>)gl.Get("DrawArrays"))(4,0,vertices);
        attach(Framebuffer,Color,Texture,0,0);
        attach(Framebuffer,Color+1,Texture,0,0);
        if(third!=null)attach(Framebuffer,Color+2,Texture,0,0);
    }

    // Approximate the spread of relief normals over the 4x4 source texels.
    // A smooth plane exchanges no energy with its coplanar neighbours.
    static float Relief(Scene scene,int x,int y,Vector3 face)
    {
        float energy=0;
        int count=0;
        for(int v=y;v<Math.Min(y+4,scene.H);v++)
        for(int u=x;u<Math.Min(x+4,scene.W);u++)
        {
            int i=v*scene.W+u;
            var plane=scene.SurfaceNormal[i];
            if(Vector3.Dot(face,plane)<.97f)continue;
            float tilt=1-Vector3.Dot(plane,scene.Normal[i]);
            if(tilt<.5f)energy+=MathF.Max(0,2*tilt);
            count++;
        }
        return MathF.Min(.45f,MathF.Sqrt(energy/Math.Max(1,count)));
    }

    // The upper byte of the exact 24-bit integer contains the emitting
    // area of this sender. Retain the existing two material bytes. Reject
    // adjacent owners and trim before counting the source's actual pixels.
    internal static int EmissionMask(Frame f,int owner,int x0,int y0)
    {
        if((uint)owner>=f.Sprites.Length)return 0;
        ref readonly var art=ref f.Sprites[owner];
        bool sign=art.Design==Design.MapMarket;
        if(!sign && art.Kind!=Kind.Furniture)return 0;
        bool screen=art.Design==Design.FurnitureTubeTV && f.World.ActiveScreens.Contains(owner);
        if(!sign && !screen)return 0;
        int area=0;float cyan=0;
        for(int y=y0;y<y0+4 && y<f.Height;y++)
        for(int x=x0;x<x0+4 && x<f.Width;x++)
        {
            int i=y*f.Width+x;
            if(f.Owner[i]!=owner)continue;
            if(sign)
            {
                if(ModelLights.JojaPanel(x-art.X,y-art.Y))
                    cyan+=ModelLights.SignLight(new(f.Rgb[3*i],f.Rgb[3*i+1],f.Rgb[3*i+2])).Z/181f;
            }
            else if(ModelLights.Screen(f,owner,x,y,out _)>0)area++;
        }
        return sign?cyan>0?32+(int)MathF.Ceiling(12*cyan):0:area==0?0:16+area;
    }
    void Clear(Image image,int width,int height)
    {
        Allocate(image,width,height,false);
        attach(Framebuffer,Color,Texture,image.Id,0);
        ((delegate* unmanaged<uint,void>)gl.Get("DrawBuffer"))(Color);
        Complete();
        ((delegate* unmanaged<uint,void>)gl.Get("Clear"))(0x4000);
        attach(Framebuffer,Color,Texture,0,0);
    }
    void StartGrids()
    {
        Unit(9);
        for(int l=0;l<probeGrids.Length;l++)
        {
            int pitch=RadianceCascades.Pitch(l);
            Clear(probeGrids[l],(geometry.W+pitch-1)/pitch,(geometry.H+pitch-1)/pitch);
        }
        // A settled chart no longer holds its directional scratch data.
        // Reuse the normal bounded trace queue, keeping the lit history.
        for(int y=0;y*PatchSize<geometry.H;y++)
        for(int x=0;x*PatchSize<geometry.W;x++)Queue((x,y));
    }
    void StartChart(Scene scene)
    {
        chartScene=new(scene);
        StartFrontWall(scene);
        ceilingKey=null;
        routesReady=false;
        lastSources.Clear();dirtyProbes.Clear();dirtyDirect.Clear();
        int w=(scene.W+3)/4,h=(scene.H+3)/4;
        Unit(9);
        Clear(spread,w,h);Clear(outgoing,w,h);
        Clear(nearDirection,w,h);Clear(scattered,w,h);
        Clear(nearBounce,w,h);
        var buffer=System.Buffers.ArrayPool<Vector4>.Shared.Rent(w*h*3);
        try
        {
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int u=Math.Min(x*4+2,scene.W-1),v=Math.Min(y*4+2,scene.H-1),i=v*scene.W+u;
                int owner=scene.Frame.Owner[i];
                var rgb=scene.Frame.Rgb;
                var tint=owner<0?new Vector3(.5f):new Vector3(rgb[3*i],rgb[3*i+1],rgb[3*i+2])/255;
                buffer[y*w+x]=new(scene.Frame.Reconstruction.Normal(scene.SurfaceNormal[i]),scene.Height[i]);
                // RGBA32F. Integer alpha identifies the fixture to exclude,
                // fractional alpha carries the local spread to the GPU.
                float relief=Relief(scene,x*4,y*4,scene.SurfaceNormal[i]);
                buffer[w*h+y*w+x]=new(tint,owner+relief);
                // The fourth RGBA32F component holds two exact 8-bit material
                // values. Geometric normals remain separate for visibility.
                var m=scene.Materials[i];
                float packed=MathF.Round(Math.Clamp(m.Metal,0,1)*255)+256*MathF.Round(Math.Clamp(m.Rough,0,1)*255);
                var normal=scene.Normal[i]!=default?scene.Normal[i]:scene.SurfaceNormal[i];
                int emission=EmissionMask(scene.Frame,owner,4*x,4*y);
                // Glass is a sightline. It must not return the vanilla
                // white artwork as an illuminated wall in the chart.
                if(scene.Windows.Count>0 && scene.Frame.World.Fixtures.TryGetValue(owner,out var fixture) &&
                    fixture.Pane(u-scene.Frame.Sprites[owner].X,v-scene.Frame.Sprites[owner].Y))emission=-1;
                buffer[2*w*h+y*w+x]=new(scene.Frame.Reconstruction.Normal(normal),packed+65536*emission);
            }
            fixed(Vector4* samples=buffer)
            {
                var upload=(delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D");
                Allocate(geometry,w,h,false);
                upload(Texture,0,0,0,w,h,RGBA,Float,samples);
                Allocate(albedo,w,h,false);
                upload(Texture,0,0,0,w,h,RGBA,Float,samples+w*h);
                Allocate(finishes,w,h,false);
                upload(Texture,0,0,0,w,h,RGBA,Float,samples+2*w*h);
            }
        }
        finally{System.Buffers.ArrayPool<Vector4>.Shared.Return(buffer);}
    }
    Vector3? lastLamp;
    Vector3 lastBeam,lastDir,lastFill,lastWindowSky,lastWindowGround;
    float lastCursorGain;
    bool lastCursorField;
    long lampUpdate;
    float lastExposure;
    bool lastScreens;
    static bool ScreenPower(GpuFrame data)=>!data.Isolated && data.Settings.Fixtures;

    // Global changes must reach unlit rooms and distant surfaces as well.
    // Ignore sub-minute sky drift until the accumulated difference matters.
    void EnvironmentChanges(GpuFrame data,bool reset)
    {
        var sky=data.Sky;
        var fill=data.Ambient;
        if(reset || lastScreens!=ScreenPower(data) || Vector3.DistanceSquared(fill,lastFill)>.0004f ||
           (fill==default)!=(lastFill==default) || MathF.Abs(lastExposure-sky.OutdoorExposure)>.025f ||
           Vector3.DistanceSquared(lastWindowGround,sky.WindowGround)>.0004f ||
           (lastWindowGround==default)!=(sky.WindowGround==default) ||
           Vector3.DistanceSquared(lastWindowSky,sky.WindowSky)>.0004f ||
           (lastWindowSky==default)!=(sky.WindowSky==default) ||
           Vector3.DistanceSquared(lastBeam,sky.Beam)>.0004f ||
           (lastBeam==default)!=(sky.Beam==default) ||
           sky.Beam!=default && Vector3.DistanceSquared(lastDir,sky.Direction)>
               (data.Windows.Count>0?.0000001f:.0016f))
        {
            lastExposure=sky.OutdoorExposure;lastScreens=ScreenPower(data);
            lastWindowSky=sky.WindowSky;lastWindowGround=sky.WindowGround;
            lastBeam=sky.Beam;lastDir=sky.Direction;lastFill=fill;
            for(int y=0;y*PatchSize<geometry.H;y++)
            for(int x=0;x*PatchSize<geometry.W;x++)
            {
                dirtyDirect.Add((x,y));
                Queue((x,y));
            }
        }
        if(reset)lastLamp=null;
        if(!data.CursorLight)
        {
            // Clear the last lit footprint once, even if the pointer hasn't moved.
            if(lastLamp is { } removed)Dirty(new(removed,default,134),data.Scale);
            lastLamp=null;
            return;
        }
        // Limit cursor changes to the two footprints plus the ray halo.
        // Fast direct lighting stays pixel accurate even within a probe cell.
        bool field=HasCursorField(data);
        bool redraw=field!=lastCursorField || field && chartVersion!=cursorVersion;
        if(lastLamp is { } previous && data.CursorGain==lastCursorGain)
        {
            float travel=data.Scale.Physical(previous-data.Source).LengthSquared();
            if(travel<.01f && !redraw)return;
            // Coalesce small movements. Request a final draw so a cursor
            // that comes to rest between refreshes still settles in place.
            if(!data.Scale.Calibrated && travel<32*32 && frame-lampUpdate<6)
            {
                PendingLights=true;
                return;
            }
        }
        lastCursorField=field;
        CursorSenders(data,reset);
        lampUpdate=frame;
        if(lastLamp is { } old)Dirty(new(old,default,134),data.Scale);
        Dirty(new(data.Source,default,134),data.Scale);
        lastLamp=data.Source;lastCursorGain=data.CursorGain;
    }

    void Queue((int X,int Y) key)
    {
        dirtyProbes[key]=new(dirtyProbes.TryGetValue(key,out var existing)?existing.Since:frame,frame,0);
    }

    void BindEnvironment(GpuFrame data,bool native)
    {
        void Set(string name,Vector3 v)=>triple(P(name),v.X,v.Y,v.Z);
        var sun=sunLand.Sun;
        var m=sun?.Views[0].Matrix??default;
        transform(P("sunMatrix"),1,0,(float*)&m);
        var dynamicSun=native?sunPose.Sun:lastSolarPose;
        var moving=dynamicSun?.Views[0].Matrix??default;
        transform(P("movingMatrix"),1,0,(float*)&moving);
        triple(P("movingInfo"),dynamicSun?.Bias??-1,fixturePose.Tinted?1:0,sunPose.Tinted?1:0);
        four(P("shadowSize"),sunLand.Depth.W,sunLand.Depth.H,sunPose.Depth.W,sunPose.Depth.H);
        Set("fixedDX",sun?.SunStepX??default);Set("fixedDY",sun?.SunStepY??default);
        Set("movingDX",dynamicSun?.SunStepX??default);Set("movingDY",dynamicSun?.SunStepY??default);
        number(P("screensOn"),ScreenPower(data)?1:0);
        number(P("reliefOn"),data.Settings.NormalMaps?1:0);
        Set("solarBeam",data.Sky.Beam);Set("solarDir",data.Sky.Direction);
        // Native contacts receive skylight through the hemisphere integral.
        // Adding an ambient term here would relight fully occluded surfaces.
        Set("skyFill",native?Vector3.Zero:data.Ambient*.30f);
        bool field=!native && HasCursorField(data) && chartVersion>=0;
        Set("lampOrigin",field?chartSource:data.Source);
        int count=data.CursorLight?1:0;
        triple(P("lampGrid"),1,1,native || lampLand.Positions.Length>0?CursorSize:0);
        four(P("sourceShape"),data.Shadows && lampLand.Positions.Length>0?0:-1,
            data.Shadows && lampPose.Positions.Length>0?0:-1,lampPose.Tinted?1:0,
            LanternMotion.BaseRadius*data.Settings.OrbScale);
        four(P("cursorPatch"),chartX,chartY,field?cursorChart.W:0,field?cursorChart.H:0);
        if(field){Unit(8);bindTexture(Texture,cursorChart.Id);}
        triple(P("sourceFlags"),sun?.Bias??-1,count,data.CursorGain*(1-.51f*data.Sky.OutdoorExposure));
    }

    void Dirty(Emitter e,Reconstruction scale)
    {
        var center=ArtCamera.Project(e.Point);
        float padding=roomReturn?RoomTransport.Margin:RadianceCascades.Margin;
        float dx=e.Reach+padding,dy=e.Reach*scale.ProjectedRadius+padding;
        int block=4*PatchSize;
        for(int y=Math.Max(0,(int)(center.Y-dy)/block);y*PatchSize<geometry.H && y*block<=center.Y+dy;y++)
        for(int x=Math.Max(0,(int)(center.X-dx)/block);x*PatchSize<geometry.W && x*block<=center.X+dx;x++)
        {
            var key=(x,y);
            if(x*block<=center.X+e.Reach && (x+1)*block>=center.X-e.Reach &&
                y*block<=center.Y+e.Reach*scale.ProjectedRadius && (y+1)*block>=center.Y-e.Reach*scale.ProjectedRadius)
                dirtyDirect.Add(key);
            Queue(key);
        }
    }
    bool chartDeferred;
    ModelInstance[]? chartPose;
    void BindSenders(GpuFrame data,bool native=false)
    {
        number(P("underground"),data.Sky.Underground?1:0);
        Unit(8);bindTexture(Texture,field.Id);
        // The volume pass reuses units 1 through 4. Rebind depth here,
        // including the pose pass in open air, independently of window rays.
        Unit(1);bindTexture(Texture,sunLand.Depth.Id);
        Unit(2);bindTexture(Texture,sunPose.Samples.Id);
        Unit(3);bindTexture(Texture,lampLand.Depth.Id);
        Unit(4);bindTexture(Texture,lampPose.Samples.Id);
        Unit(5);bindTexture(Texture,fixedLamps.Depth.Id);
        Unit(7);bindTexture(Texture,listMap.Id);
        BindEnvironment(data,native);
        bool panels=roomReturn && data.Fixtures.Any(e=>e.Ceiling);
        triple(P("movingGrid"),movingColumns,movingRows,panels || native?movingSide:0);
        Unit(12);bindTexture(Texture,fixturePose.Samples.Id);
        triple(P("firePatch"),fireChart.W,fireChart.H,Math.Max(1,fires.Count));
        Unit(0);bindTexture(Texture,fires.Count==0?field.Id:fireChart.Id);
        BindWindows(data,probePanes);
        four(P("tileGrid"),tiles.Left,tiles.Top,tiles.Width,tiles.Height);
        triple(P("tableSize"),listMap.W,listMap.H,FixtureTiles.Side);
        triple(P("atlas"),geometry.W,geometry.H,data.Scale.ZScale);
        four(P("localGrid"),columns,rows,side,data.Sky.OutdoorExposure);
        Unit(9);bindTexture(Texture,geometry.Id);
        Unit(10);bindTexture(Texture,albedo.Id);
        Unit(15);bindTexture(Texture,finishes.Id);
        Unit(14);bindTexture(Texture,resolvedDirection.Id);
    }

    void RefreshChart(GpuFrame data,int limit)
    {
        var scene=data.World!;
        bool ceiling=scene.Frame.Indoors || data.Sky.Underground;
        bool mapChanged=ceiling && !ReferenceEquals(routedGround,data.Yard);
        bool reset=roomReturn!=ceiling || chartScene==null || !chartScene.TryGetTarget(out var previous) || previous!=scene ||
            data.Shadows!=lastShadows || data.Sky.Underground!=lastUnderground ||
            chartModels==null || !chartModels.TryGetTarget(out var models) || !ReferenceEquals(models,data.Landscape);
        if(reset)
        {
            resetVolume=true;volumeSourcesReady=false;
            roomReturn=ceiling;
            if(!ceiling){overhead.Models=Array.Empty<ModelInstance>();overheadValid=false;}
            StartChart(scene);
            chartModels=new(data.Landscape);
        }
        if(Inspect is >=LightInspection.Grid0 and <=LightInspection.Grid3 && (reset || !ProbeGridsActive))
            StartGrids();
        PreparePicture(reset);
        FireSenders(data,reset);
        // WindowSenders is the legacy 2D projection of actors. In rooms
        // their illuminated faces already participate in the 3D exchange.
        // Keep exterior and sky updates live. On entering a chart view
        // WindowSenders compares against its last actual projection.
        bool surfaceRoom=!reset && volumeSourcesReady && Lattice!=null && scene.Frame.Indoors &&
            !data.Sky.Underground && !flatOutdoor && Inspect is LightInspection.Combined or LightInspection.Bounce &&
            Watching is LightImage.Off or LightImage.Grid or LightImage.Sites;
        // The volume reads the exterior texture directly. A new exterior
        // or a chart inspector still requires a complete chart refresh.
        if(surfaceRoom && !mapChanged && daylightKey==(data.Sky.WindowSky,data.Sky.WindowGround))
        {
            dirtyProbes.Clear();dirtyDirect.Clear();
            chartDeferred=true;
            return;
        }
        bool daylightChanged=WindowSenders(data) || chartDeferred;
        chartDeferred=false;
        EnvironmentChanges(data,reset || fireLayout || daylightChanged || mapChanged);
        lastShadows=data.Shadows;
        lastUnderground=data.Sky.Underground;
        currentSources.Clear();
        foreach(var e in data.Fixtures)
        {
            if(e.Reach<=0)continue;
            var key=(Key(e),data.Sky.Underground?MineEmission.Profile(e):MineSource.Automatic);
            // Keep separate spectra for co-located lights sharing a shadow cube.
            currentSources[key]=currentSources.TryGetValue(key,out var old)?e with {Color=e.Color+old.Color}:e;
        }
        foreach(var (key,e) in lastSources)
        {
            if(!currentSources.TryGetValue(key,out var now))
            {
                Dirty(e,data.Scale);
                lastSources.Remove(key);
            }
            else if(now.Reach!=e.Reach)Dirty(e,data.Scale);
        }
        foreach(var (key,e) in currentSources)
        {
            if(lastSources.TryGetValue(key,out var old))
            {
                if(old==e)continue;
                // Keep the last *traced* reference when the only change is
                // a tiny tint fluctuation. A gradual fade accumulates until
                // it crosses the threshold. Nearby direct stays per-frame.
                if(e.ReplacedLive && old with {Color=e.Color}==e &&
                   e.Color!=default && old.Color!=default &&
                   Vector3.DistanceSquared(old.Color,e.Color)<.012f*.012f)continue;
            }
            Dirty(e,data.Scale);
            lastSources[key]=e;
        }
        if(!surfaceRoom && !ReferenceEquals(chartPose,data.Moving))
        {
            if(roomReturn && (data.Moving.Length>0 || chartPose is { Length:>0 }))
                foreach(var e in data.Fixtures)if(e.Ceiling)Dirty(e,data.Scale);
            chartPose=data.Moving;
        }
        // Wait for complete static visibility. Never bake unshadowed
        // placeholders into the chart while new depth faces are queued.
        if(pendingLamps.Count>FixtureUpdates)return;
        if(dirtyProbes.Count==0)return;
        probeStarted??=Environment.TickCount64;
        bool measuring=probeTimer!=0 && !queryPending && dirtyProbes.Values.Any(job=>job.Due<=frame && job.Pass==0);
        if(measuring)((delegate* unmanaged<uint,uint,void>)gl.Get("BeginQuery"))(TimeElapsed,probeTimer);
        PrepareIntervals(data);
        use(probeProgram);
        if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
        BindSenders(data);
        ShadeFrontWall();
        var focus=ArtCamera.Project(data.Focus)/(PatchSize*4);
        // A fixed work unit plus a host submission deadline. Keep the
        // original enqueue time across edits so the outskirts make progress.
        long started=System.Diagnostics.Stopwatch.GetTimestamp();
        // A fade is a single filtered copy. Give it a separate small
        // allowance so a row of lamps doesn't wait behind its own fades.
        int copies=limit*3;
        int traces=limit;
        while((traces>0 || copies>0) && dirtyProbes.Count!=0)
        {
            (int X,int Y) next=default;
            float best=float.PositiveInfinity;
            foreach(var (cell,job) in dirtyProbes)
            {
                bool copy=job.Pass>0;
                if(frame<job.Due || (copy?copies:traces)<=0)continue;
                float distance=Vector2.Distance(focus,new(cell.X+.5f,cell.Y+.5f));
                float priority=distance-(frame-job.Since)*.25f;
                if(priority<best){best=priority;next=cell;}
            }
            if(float.IsPositiveInfinity(best))break;
            int phase=dirtyProbes[next].Pass;
            if(phase>0)copies--;
            else traces--;
            if(phase==3)dirtyProbes.Remove(next);
            else dirtyProbes[next]=new(frame,frame+7,phase+1);
            int x=next.X*PatchSize,y=next.Y*PatchSize;
            int w=Math.Min(PatchSize,geometry.W-x),h=Math.Min(PatchSize,geometry.H-y);
            if(phase==0){TraceIntervals(data,x,y,w,h);volumeSourcesReady=true;}
            Unit(11);bindTexture(Texture,resolved.Id);
            // Blend only reflected energy. Immediate light is never delayed,
            // and the final pass overwrites any remaining energy exactly.
            if(phase<3)
            {
                ((delegate* unmanaged<uint,void>)gl.Get("Enable"))(0x0BE2);
                ((delegate* unmanaged<float,float,float,float,void>)gl.Get("BlendColor"))(0,0,0,.35f+.15f*phase);
                ((delegate* unmanaged<uint,uint,void>)gl.Get("BlendFunc"))(0x8003,0x8004);
            }
            DrawProbe(x,y,w,h,1,nearBounce,nearDirection);
            if(phase<3)((delegate* unmanaged<uint,void>)gl.Get("Disable"))(0x0BE2);
            ProbePasses++;
            if((System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0/System.Diagnostics.Stopwatch.Frequency>.65)break;
        }
        if(measuring)
        {
            ((delegate* unmanaged<uint,void>)gl.Get("EndQuery"))(TimeElapsed);
            queryPending=true;
        }
        use(composite);
    }
    bool resetVolume;
    void BindChart(GpuFrame data)
    {
        bool environment=data.World is { } world &&
            (data.Sky.Beam!=default || data.Ambient!=default || data.Sky.DiffuseSky!=default ||
             data.Sky.WindowSky!=default || data.Sky.WindowGround!=default ||
             // Keep room visibility cached when the last daylight fades.
             data.WindowRoom ||
             ScreenPower(data) && world.Frame.World.ActiveScreens.Count>0 ||
             data.CursorLight && new Emitter(data.Source,default,134).Reaches(new(0,0,world.W,world.H,0,0),data.Scale));
        int level=Inspect-LightInspection.Grid0;
        bool showGrid=data.World!=null && (uint)level<probeGrids.Length;
        if(!showGrid && ProbeGridsActive)ReleaseImages(probeGrids);
        bool active=data.World!=null && (showGrid || environment || data.Fixtures.Any(e=>e.Reach>0) ||
            data.Isolated && Watching is LightImage.Grid or LightImage.Sites);
        long start=System.Diagnostics.Stopwatch.GetTimestamp();
        // Use observed presentation cadence, without a GPU synchronization.
        // Skip long idle gaps when the previous scene had no pending work.
        double interval=PendingLights || dirtyProbes.Count>0
            ?(start-lastSubmission)*1000.0/System.Diagnostics.Stopwatch.Frequency:0;
        lastSubmission=start;
        if(PaceVolume)sliceBudget=NextBudget(sliceBudget,interval);
        ReadProbeTime();
        if(active)RefreshChart(data,PatchBudget(interval));
        else
        {
            dirtyProbes.Clear();dirtyDirect.Clear();lastSources.Clear();chartScene=null;
            if(!ReferenceEquals(data.Landscape,overhead.Models)){overhead.Models=Array.Empty<ModelInstance>();overheadValid=false;}
            if(!ReferenceEquals(data.Landscape,frontChart.Models))
            {
                frontChart.Models=Array.Empty<ModelInstance>();
                frontValid=false;
            }
        }
        if(dirtyProbes.Count==0 && probeStarted is long begun)
        {
            if(active)ProbeSettleMs=Environment.TickCount64-begun;
            probeStarted=null;
        }
        PendingLights|=dirtyProbes.Count!=0;
        try {UpdateVolume(data,active,resetVolume);}
        catch(RetrySurfaceUpload)
        {
            UpdateVolume(data,active,false);
        }
        resetVolume=false;
        PublishPicture(data,active);
        ProbeSubmitMs=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        // Alpha carries the per-sample cache weight. Missing cells always
        // use exact lighting. An animated sign cannot stall other cells.
        triple(U("chart"),geometry.W,geometry.H,active?1:0);
        Unit(0);bindTexture(Texture,field.Id);
        Unit(8);bindTexture(Texture,fixturePose.Samples.Id);
        number(U("inspectLight"),(int)Inspect);
        void Sample(int unit,Image map){Unit(unit);bindTexture(Texture,active?map.Id:field.Id);}
        number(U("cameraReady"),cameraReady?1:0);
        Sample(9,geometry);Sample(10,spread);Sample(11,cameraReady?cameraSites:nearBounce);
        bool dual=false;
        number(U("gridRoom"),active && Lattice!=null && !flatOutdoor && data.World?.Frame.Indoors==true &&
            !data.Sky.Underground && (Inspect is LightInspection.Combined or LightInspection.Bounce)?1:0);
        var selected=showGrid?probeGrids[level]:outgoing;
        four(U("probeGrid"),selected.W,selected.H,showGrid?4*RadianceCascades.Pitch(level):0,
            (GridMarkers?1:0)+(GridBlocked?2:0));
        if(!showGrid && volumeReady && (!flatOutdoor || data.WindowActors.Length>0) && Lattice is { } grid && Inspect!=LightInspection.Send)
        {
            var l=grid.Layers[0];
            four(U("volumeRegion"),publishedRegion.Left,publishedRegion.Top,publishedRegion.Right,publishedRegion.Bottom);
            float blend=FieldBlend(Environment.TickCount64-volumeSwap,previousField,volumePass,grid.Planes.Length);
            PendingLights|=blend<1;
            dual=previousField && blend<1;
            Vec("volumePack",new(Quality.Columns,Quality.Rows,blend));
            number(U("volumeTerms"),Quality.Components);
            number(U("previousGrid"),dual?1:0);
            Vec("sliceReuse",new(volumePass,Quality.Levels-1,descending?1:0));
            Vec("volumeCount",new(l.X,l.Y,l.Z));Vec("volumeLow",grid.Low+new Vector3(grid.Phase(0),0));Vec("volumeSpan",grid.Span);
            Sample(14,published);
        }
        else {Vec("volumeCount",default);Sample(14,selected);}
        Sample(15,dual?building:nearDirection);
    }
}
