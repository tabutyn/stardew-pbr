using System.Numerics;

namespace StardewPBR;

internal sealed unsafe partial class ShadowDevice
{
    int Page=>Quality.Page;
    int AtlasWidth=>6*Page;
    static Image[] NewPages(int levels)=>Enumerable.Range(0,levels).Select(_=>new Image { Half=true }).ToArray();
    Image[] pages=NewPages(ProbeQuality.Standard.Levels);
    readonly Image volumePanes=new();
    Image published=new(){Half=true},building=new(){Half=true};
    readonly Image statsA=new(){Half=true},statsB=new(){Half=true},inspectRay=new(){Half=true},inspectHit=new(){Half=true};
    uint volumeProgram,queryProgram;
    readonly Dictionary<string,int> queryParams=new();
    int QP(string key)
    {
        if(!queryParams.TryGetValue(key,out int id))queryParams[key]=id=Location(queryProgram,key);
        return id;
    }
    int volumePass,volumeWindows,volumeWarm;
    bool volumeReady,volumeIsolated,flatOutdoor,volumeSourcesReady,analyticPlane;
    Vector3 previousBeam,previousSky;
    // Presentation only. The transport pass always consumes a complete,
    // unmodified previous solution. Reuse the old atlas for the fade only
    // until the next sweep reuses each individual fine slice.
    long volumeSwap;
    bool previousField;
    internal static float FieldBlend(long elapsed,bool previous,int pass,int length)
    {
        float t=Math.Clamp(elapsed/(previous?550f:1150f),0,1);
        t=Math.Max(t,Math.Min(1,pass/(float)Math.Max(1,length-1)));
        return t*t*(3-2*t);
    }
    int volumeDirty;
    Vector4 volumeDims;
    internal ProbeLattice? Lattice {get;private set;}
    internal int VolumeIterations {get;private set;}
    internal long VolumeBytes {get;private set;}
    internal int RetainedFaces=>Lattice?.Layers.Sum(l=>l.FaceCount)??0;
    readonly Dictionary<string,int> volumeParams=new();
    int V(string key)
    {
        if(!volumeParams.TryGetValue(key,out int result))volumeParams[key]=result=Location(volumeProgram,key);
        return result;
    }
    void V3(string name,Vector3 value)=>triple(V(name),value.X,value.Y,value.Z);
    void V4(string name,Vector4 value)=>four(V(name),value.X,value.Y,value.Z,value.W);
    void VolumeInit(string output)
    {
        GridLimits();
        var vertex=(gl.Legacy?"attribute":"in")+SpanVertex;
        volumeProgram=Link(vertex,output+VolumeShader.Pass);
        queryProgram=Link(vertex,output+"#define PANEL_QUERY\n"+VolumeShader.Pass);
        use(queryProgram);
        string[] names={"solids","livePaint","holes","previous","liveLight","sunContact","priorReturn","localHistory","localTable","","yard","part","farther","panelIrradiance","panelDirection","gelReturn"};
        foreach(int i in new[]{0,1,2,6,11,12,13,14,15})number(QP(names[i]),i);
        use(volumeProgram);
        for(int i=0;i<names.Length;i++)if(names[i]!="")number(V(names[i]),i);
    }
    IEnumerable<Image> VolumeMaps()
    {
        foreach(var page in pages)yield return page;
        foreach(var img in SurfaceMaps())yield return img;
        yield return localHistory;yield return localTable;yield return localRays;
        yield return volumePanes;yield return building;
        yield return statsA;yield return statsB;yield return inspectRay;yield return inspectHit;yield return published;
    }
    void ReleaseVolume()
    {
        StopGridTimer();
        if(spanBuffer!=0){uint id=spanBuffer;delete(1,&id);spanBuffer=0;}
        if(staging!=0){uint id=staging;delete(1,&id);staging=0;stagingPeak=0;}
        foreach(var map in VolumeMaps())DiscardImage(map);
        if(volumeProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(volumeProgram);
        if(queryProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(queryProgram);
        volumeParams.Clear();queryParams.Clear();
        volumeProgram=queryProgram=0;
    }
    void Texels(Image map,int w,int h,Vector4[] values)
    {
        Allocate(map,w,h,false);
        fixed(Vector4* src=values)
            ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                (Texture,0,0,0,w,h,RGBA,Float,src);
    }
    void BuildLattice(GpuFrame data)
    {
        var scene=data.World!;
        Lattice=ProbeLattice.Create(scene,data.Landscape,Quality,data.Sky.Underground);
        // A single open plane cannot illuminate itself. The analytical sky
        // covers that case, including transient silhouettes on the plane.
        float planeZ=data.Landscape[0].Model.Min.Z+data.Landscape[0].Offset.Z;
        flatOutdoor=!roomReturn && data.Landscape.All(p=>
            Math.Abs(p.Model.Min.Z+p.Offset.Z-planeZ)<.01f && Math.Abs(p.Model.Max.Z+p.Offset.Z-planeZ)<.01f);
        ReleasePanelMasks();panelResult=default;
        contacts=null;current=pinned=null;linkMap=null;linkReady=false;
        // A smaller map may never need the outdoor staging texture or the
        // second pose. Do not keep a Farm-sized reserve in a small room.
        if(scene.W*scene.H<262144)
        {
            if(nextIncoming.H>512)DiscardImage(nextIncoming);
            // No new scene can be tracing the retired pose sheet. A quiet
            // room might never need a second sheet again.
            DiscardImage(secondary.Light);DiscardImage(secondary.Solids);DiscardImage(secondary.Paint);
            secondary.Source=null;secondary.Revision=-1;
        }
        if(reflectors.Count==0)DiscardImage(gelSites);
        if(!data.Fixtures.Any(e=>e.Ceiling))
        {
            DiscardImage(areaSites);DiscardImage(areaDirections);panelRevision=-1;
        }
        Unit(0);
        var front=scene.Frame.World.FrontGlass;
        var back=scene.Windows;
        volumeWindows=front.Count+back.Count;
        var panes=new Vector4[WindowLight.Stride*Math.Max(1,volumeWindows)];
        front.Atlas.CopyTo(panes,0);back.Atlas.CopyTo(panes,front.Atlas.Length);
        for(int i=0;i<volumeWindows;i++)
        {
            ref var plane=ref panes[i*WindowLight.Stride];
            plane.W=(plane.W+1)*(i<front.Count?1:-1);
        }
        Texels(volumePanes,WindowLight.Stride,Math.Max(1,volumeWindows),panes);
        if(Quality.Refine)
        {
            try {EnsureLocal();}
            catch(InvalidOperationException)
            {
                FreeLocal();Quality=ProbeQuality.Fast;
                Lattice=ProbeLattice.Create(scene,data.Landscape,Quality,data.Sky.Underground);
                GridMessage="Local atlas unavailable. Fast grid active.";
            }
        }
        GridTextures(Quality,pages,published,building);
        MeasureVolume();UpdateBudget();
        CubeView=null;VolumeIterations=0;
        ResetGrid();
    }
    internal bool CeilingOnly=>volumeIsolated;
    CeilingLamp? lastPanel;
    Vector2? lastView;
    Vector2 lookAhead;
    int holdCourse;
    ProbeRegion Residency(ProbeLattice grid,GpuFrame data)
    {
        if(data.ProbeView is not {} view || data.World!.Frame.Indoors || data.Sky.Underground ||
            flatOutdoor && data.WindowActors.Length==0 || GridBudget<(640L<<20))
            return ProbeRegion.Demand(grid,data);
        // Extra residency is optional on a constrained device. The current
        // camera remains the minimum when the user resizes or zooms farther.
        view=data.WideProbeView??view;
        Vector2 center=new(view.X+.5f*view.Width,view.Y+.5f*view.Height);
        var delta=center-(lastView??center);
        lastView=center;
        // Padded captures can shift by half a cell just by changing zoom.
        // Accept a definite direction and coast over duplicate presentations.
        if(delta.LengthSquared()>=1)
        {
            lookAhead=new(MathF.Abs(delta.X)>=1?Math.Sign(delta.X):0,MathF.Abs(delta.Y)>=1?Math.Sign(delta.Y):0);
            holdCourse=GridSteps+32;
        }
        else if(holdCourse>0)holdCourse--;
        else lookAhead=default;
        return ProbeRegion.Ahead(grid,view,lookAhead,GridBudget>(1536L<<20)?576:288);
    }
    void ResetGrid()
    {
        CubeView=null;imageDue=0;
        lastView=null;lookAhead=default;holdCourse=0;
        surfaceDirty=true;publishedRegion=default;pinned=current=null;
        if(Watching==LightImage.Sites)Picture=null;
        Array.Clear(stripCost);Array.Clear(planeCosts);
        ResetLocal();
        planeRow=volumePass=volumeWarm=receiveRow=returnFramesLeft=0;volumeReady=false;
        gatheredLayout=-1;gatheredCycle=-1;
        siteCost=typicalGather=localCharge=deferredMs=0;
        gatherCost=LastReturnMs=0;sliceBudget=4;
        gridEpoch++;VolumeGpuMs=null;VolumeCycleMs=null;
    }
    void MeasureVolume()=>VolumeBytes=stagingPeak+VolumeMaps().Sum(m=>(long)m.W*m.H*m.PixelBytes);

    void VolumeDraw(int step,int w,int h,Image output)
    {
        number(V("stage"),step);
        DrawProbe(0,0,w,h,-1,output);
    }
    void VolumeBind(int unit,Image? img)
    {
        Unit(unit);bindTexture(Texture,img is {Id:>0}?img.Id:field.Id);
    }
    void SolvePlane(ProbeLattice grid,ProbeLattice.Plane plane)
    {
        var level=plane.Level;
        var layer=grid.Layers[level];
        var shift=grid.Phase(level);
        var parentShift=grid.Phase(Math.Min(level+1,pages.Length-1));
        four(V("phase"),shift.X,shift.Y,parentShift.X,parentShift.Y);
        V4("nodeRect",solving.Nodes(grid,level));
        int z=plane.Z,offset=plane.Row*Page;
        var output=pages[level];
        triple(V("grid"),layer.X,layer.Y,layer.Z);
        four(V("faceGrid"),0,0,layer.Size,0);
        V3("positiveSkip",layer.Positive);V3("negativeSkip",layer.Negative);
        four(V("band"),layer.Near,float.IsFinite(layer.Far)?layer.Far:0,z,level==pages.Length-1?1:0);
        VolumeBind(11,null);
        if(level==pages.Length-1)VolumeBind(12,null);
        else
        {
            var parent=grid.Layers[level+1];
            triple(V("parentGrid"),parent.X,parent.Y,parent.Z);
            VolumeBind(12,pages[level+1]);
        }
        number(V("stage"),3);
        int count=Page-planeRow;
        if(PaceVolume)
        {
            double rate=roomReturn?PlaneCost(level):stripCost[level];
            count=TraceRows(Page,planeRow,rate,volumeReady?GlobalBudget:5);
            if(!roomReturn && patches!=null && volumeReady && rate>0)
            {
                int normal=TraceRows(Page,planeRow,rate,sliceBudget);
                deferredMs=Debt(deferredMs,normal,count,rate);
            }
        }
        BeginPlaneTime(level,count);
        DrawProbe(0,offset+planeRow,AtlasWidth,count,-1,output);
        planeRow+=count;
        // No child sees a partial parent. Keep the page, orientation
        // and surface snapshot pinned until the final strip completes.
        if(planeRow<Page)return;
        planeRow=0;
        if(level==0)
        {
            VolumeBind(12,output);
            number(V("stage"),4);
            int dx=z%Quality.Columns,dy=z/Quality.Columns;
            DrawProbe(dx*Quality.Components*layer.X,dy*layer.Y,Quality.Components*layer.X,layer.Y,-1,building);
        }
        if(Watching==LightImage.Grid && level==GridLevel && z==layer.Slice(GridPick.Z) &&
            BeginCubeRead(layer,level,output,offset) is {} view)
        {
            int w=AtlasWidth,h=Page;
            var src=output;
            Unit(11);
            if(layer.Size>2 && !InspectTexture(statsA,w/2,h/2))return;
            if(layer.Size>4 && !InspectTexture(statsB,w/4,h/4))return;
            var dst=statsA;
            for(int stride=layer.Size;stride>2;stride/=2)
            {
                VolumeBind(11,src);
                four(V("sheets"),src.W,src.H,stride==layer.Size?CubePicture.SliceGain(stride):0,src==output?offset:0);
                w/=2;h/=2;
                VolumeDraw(2,w,h,dst);
                src=dst;dst=src==statsA?statsB:statsA;
            }
            FinishCubeRead(layer,view,src,src==output?offset:0);
            MeasureVolume();
        }
    }
    bool descending;
    internal int GridProgress=>volumePass;
    sealed class RetrySurfaceUpload:Exception { }
    void UpdateVolume(GpuFrame data,bool active,bool changed)
    {
        cameraReady=false;
        localCharge=0;
        long queryStart=Ticks();
        CollectGridTimes();
        QueryPollMs=Elapsed(queryStart);
        // Static node positions cover the whole captured region, including
        // the off-camera halo. Never use the moving display rectangle as bounds.
        if(!active || !data.Scale.Calibrated || data.Landscape.Length==0)
        {
            volumeReady=false;Lattice=null;CubeView=null;
            return;
        }
        if(Lattice==null || changed)BuildLattice(data);
        ApplyGrid(data);
        var g=Lattice!;
        // A cut between lighting conditions invalidates a partly captured set.
        // Ordinary day progression keeps the preceding complete return.
        var sky=data.Sky.WindowSky+data.Sky.DiffuseSky;
        bool cut=Vector3.DistanceSquared(previousBeam,data.Sky.Beam)>.004f ||
            Vector3.DistanceSquared(previousSky,sky)>.0004f;
        previousBeam=data.Sky.Beam;previousSky=sky;
        if(cut || volumeIsolated!=data.Isolated || lastPanel!=data.Settings.Ceiling)
        {
            volumeIsolated=data.Isolated;lastPanel=data.Settings.Ceiling;
            ResetGrid();
        }
        if(volumeDirty!=ProbePasses || volumeWarm==0)
        {
            volumeDirty=ProbePasses;
            volumeWarm=1;
        }
        // Changed inputs restart the idle budget. Allow ten complete returns
        // after the last change. This is a work limit, not a residual test.
        if(pendingLamps.Count>FixtureUpdates || !volumeSourcesReady || data.Isolated && dirtyDirect.Count!=0)
        {PendingLights=true;return;}
        var demand=Residency(g,data);
        var inputs=SurfaceInputs(data);
        if(contacts==null || demand!=contacts.Region || contacts.NewPose(data) || inputs!=lastInputs)
        {volumeWarm=1;surfaceDirty=true;}
        // An isolated horizontal plane with no other painted surfaces has
        // exactly zero interreflection. Its open sky integral is analytic.
        bool simple=flatOutdoor && data.WindowActors.Length==0 && Watching!=LightImage.Grid;
        if(simple!=analyticPlane)
        {
            analyticPlane=simple;
            ResetGrid();
        }
        bool activeSweep=!simple && (volumeWarm<11 || !StartingSweep || Watching is LightImage.Grid or LightImage.Sites);
        var fine=g.Layers[0];
        if(StartingSweep)descending=Watching==LightImage.Grid && GridPick.Z>=.5f;
        var plane=g.Planes[volumePass];
        if(descending)plane=plane with {Z=g.Layers[plane.Level].Z-1-plane.Z};
        bool exchange=activeSweep || ReturnPending || pendingBlock!=null;
        bool receiving=exchange && (Receiving || returnFramesLeft>1);
        use(volumeProgram);
        if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
        triple(V("packing"),Quality.Columns,Quality.Rows,Page);
        number(V("terms"),Quality.Components);
        V4("lastRect",publishedRegion.Bounds);
        V3("baseShift",new(g.Phase(0),0));
        if(contacts==null)
        {
            contacts=new ProbeSolids(g,data.Landscape,data.World!,demand,data.Sky.Underground);
            geometryRevision++;
        }
        var sites=contacts;
        volumeDims=new(sites.X,sites.Y,sites.Z,1);
        triple(V("brick"),sites.BX,sites.BY,sites.Sparse?1:0);
        V3("low",g.Low);V3("extent",g.Span);
        triple(V("fine"),fine.X,fine.Y,fine.Z);
        V4("cells",volumeDims);
        four(V("params"),g.Scale,roomReturn?1:0,data.Sky.Shutters?0:volumeWindows,volumeReady?1:0);
        V3("skyRGB",data.Sky.WindowSky);V3("groundRGB",data.Sky.WindowGround);
        V3("ambientRGB",data.Sky.DiffuseSky);
        four(V("transport"),Math.Clamp(data.Settings.IndirectPercent*.01f,0f,1f),data.Shadows?1:0,
            data.Settings.Occlusion*.01f,simple?1:0);
        // The window-to-Farm transform is geometric and stays valid with
        // the shutters closed. Only the illumination depends on the clock.
        var ground=data.World!.Frame.World.OutsideGround;
        V4("farm",ground?.Transform??default);
        var walls=ground?.Walls??default;
        four(V("walls"),walls.X,walls.Y,0,0);
        VolumeBind(2,volumePanes);VolumeBind(3,published);VolumeBind(10,outsideMap);
        if(exchange || simple)LightSurfaces(data,demand,inputs,receiving);
        if(activeSweep && !receiving)
        {
            use(volumeProgram);
            // The light sender binds the moving shadow textures on these
            // units. Restore all ray inputs before consuming the snapshot.
            VolumeBind(2,volumePanes);VolumeBind(3,published);VolumeBind(10,outsideMap);
            BindSheet(pinned!);
            SolvePlane(g,plane);
            EndPlaneTime();
        }
        ProjectSites(data);
        if(activeSweep && !receiving && planeRow==0 && ++volumePass==g.Planes.Length)
        {
            // Every slice saw the same previous field. Commit all base
            // slices together, including both physical height endpoints.
            previousField=volumeReady && publishedRegion==solving;
            volumeSwap=Environment.TickCount64;
            (published,building)=(building,published);
            volumePass=0;volumeReady=true;volumeWarm++;
            VolumeIterations++;publishedRegion=solving;
        }
        PendingLights|=receiving || ReturnPending || !simple && volumeWarm<11 || surfaceDirty || WaitingForCube || pendingBlock!=null;
        use(composite);
        VolumeBind(1,sunLand.Depth);VolumeBind(2,sunPose.Samples);VolumeBind(3,lampLand.Depth);
        VolumeBind(4,lampPose.Samples);VolumeBind(5,fixedLamps.Depth);
        // The compositor still uses the fixture table after the local solve.
        Unit(7);bindTexture(Texture,listMap.Id);
    }
}
