using System.Numerics;

namespace StardewPBR;

internal sealed unsafe partial class ShadowDevice
{
    const int Page=ProbeLattice.Edge,AtlasWidth=Page*ProbeLattice.Directions;
    readonly Image[] pages=Enumerable.Range(0,ProbeLattice.Levels).Select(_=>new Image { Half=true }).ToArray();
    readonly Image volumeSolids=new(),volumePanes=new();
    Image published=new(){Half=true},building=new(){Half=true};
    readonly Image statsA=new(){Half=true},statsB=new(){Half=true},inspectRay=new(){Half=true},inspectHit=new(){Half=true};
    uint volumeProgram;
    int volumePass,volumeWindows,volumeWarm;
    bool volumeReady,volumeIsolated,flatOutdoor,volumeSourcesReady;
    Vector3 previousBeam,previousSky;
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
        volumeProgram=Link(GpuShader.Vertex,output+VolumeShader.Pass);
        use(volumeProgram);
        string[] names={"solids","livePaint","holes","previous","liveLight","sent","pigment","","finish","inward","yard","part","farther","","surface","upper"};
        for(int i=0;i<names.Length;i++)if(names[i]!="")number(V(names[i]),i);
    }
    IEnumerable<Image> VolumeMaps()
    {
        foreach(var page in pages)yield return page;
        yield return poseData;yield return poseLight;
        yield return volumePanes;yield return volumeSolids;yield return building;
        yield return statsA;yield return statsB;yield return inspectRay;yield return inspectHit;yield return published;
    }
    void ReleaseVolume()
    {
        StopGridTimer();
        foreach(var map in VolumeMaps())if(map.Id!=0)
        {
            var id=map.Id;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteTextures"))(1,&id);
            map.Id=0;map.W=map.H=0;
        }
        if(volumeProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(volumeProgram);
        volumeProgram=0;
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
        var grid=Lattice=ProbeLattice.Create(scene,data.Landscape);
        // A single open plane cannot illuminate itself. The analytical sky
        // covers that case, including transient silhouettes on the plane.
        float planeZ=data.Landscape[0].Model.Min.Z+data.Landscape[0].Offset.Z;
        flatOutdoor=!roomReturn && data.Landscape.All(p=>
            Math.Abs(p.Model.Min.Z+p.Offset.Z-planeZ)<.01f && Math.Abs(p.Model.Max.Z+p.Offset.Z-planeZ)<.01f);
        var map=contacts=new ProbeSolids(grid,data.Landscape,scene.Frame.World);
        volumeDims=new(map.X,map.Y,map.Z,map.Pitch);
        Unit(0);
        Allocate(volumeSolids,ProbeSolids.Width,map.Cells.Length/ProbeSolids.Width,false);
        fixed(float* src=map.Cells)
            ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                (Texture,0,0,0,volumeSolids.W,volumeSolids.H,0x1903,Float,src);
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
        // Every slice is 6 x 512 x 512 RGBA16F samples. The rolling
        // schedule retains two parent slices and a single finest slice.
        for(int i=0;i<pages.Length;i++)Allocate(pages[i],AtlasWidth,i==0?Page:2*Page,false);
        var fine=grid.Layers[0];
        foreach(var image in new[]{published,building})
        {
            Allocate(image,6*fine.X*ProbeLattice.Columns,fine.Y*(fine.Z/ProbeLattice.Columns),false);
            // Only the completed irradiance images interpolate within a
            // face. All directional pages stay on exact texel centers.
            var parameter=(delegate* unmanaged<uint,uint,int,void>)gl.Get("TexParameteri");
            parameter(Texture,0x2800,0x2601);parameter(Texture,0x2801,0x2601);
        }
        MeasureVolume();
        CubeView=null;VolumeIterations=0;
        ResetGrid();
    }
    internal bool CeilingOnly=>volumeIsolated;
    CeilingLamp? lastPanel;
    void ResetGrid()
    {
        CubeView=null;imageDue=0;
        poseShade=-1;
        volumePass=volumeWarm=0;volumeReady=false;
        gridEpoch++;VolumeGpuMs=null;VolumeCycleMs=null;
    }
    void MeasureVolume()=>VolumeBytes=VolumeMaps().Sum(m=>(long)m.W*m.H*(m==volumeSolids?4:m.Half?8:16));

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
        int z=plane.Z,offset=plane.Row*Page;
        var output=pages[level];
        triple(V("grid"),layer.X,layer.Y,layer.Z);
        four(V("faceGrid"),0,0,layer.Size,0);
        four(V("lookupGrid"),layer.Skip.X,layer.Skip.Y,layer.Skip.Z,0);
        four(V("band"),layer.Near,layer.Far,z,level==pages.Length-1?1:0);
        VolumeBind(11,null);
        if(level==pages.Length-1)VolumeBind(12,null);
        else
        {
            var parent=grid.Layers[level+1];
            triple(V("parentGrid"),parent.X,parent.Y,parent.Z);
            VolumeBind(12,pages[level+1]);
        }
        number(V("stage"),3);
        DrawProbe(0,offset,AtlasWidth,Page,-1,output);
        if(level==0)
        {
            VolumeBind(12,output);
            number(V("stage"),4);
            int dx=z%ProbeLattice.Columns,dy=z/ProbeLattice.Columns;
            DrawProbe(dx*6*layer.X,dy*layer.Y,6*layer.X,layer.Y,-1,building);
        }
        if(Watching==LightImage.Grid && level==GridLevel && z==layer.Slice(GridPick.Z) &&
            BeginCubeRead(layer,level,output,offset) is {} view)
        {
            int w=AtlasWidth,h=Page;
            var src=output;
            Unit(11);
            Allocate(statsA,w/2,h/2,false);
            if(layer.Size>4)Allocate(statsB,w/4,h/4,false);
            var dst=statsA;
            for(int stride=layer.Size;stride>2;stride/=2)
            {
                VolumeBind(11,src);
                four(V("sheets"),src.W,src.H,stride==layer.Size?1:0,src==output?offset:0);
                w/=2;h/=2;
                VolumeDraw(2,w,h,dst);
                src=dst;dst=src==statsA?statsB:statsA;
            }
            FinishCubeRead(layer,view,src);
            MeasureVolume();
        }
    }
    bool descending;
    internal int GridProgress=>volumePass;
    void UpdateVolume(GpuFrame data,bool active,bool changed)
    {
        CollectGridTimes();
        // Static node positions cover the whole captured region, including
        // the off-camera halo. Never use the moving display rectangle as bounds.
        if(!active || !data.Scale.Calibrated || data.Landscape.Length==0)
        {
            volumeReady=false;Lattice=null;CubeView=null;
            return;
        }
        if(Lattice==null || changed)BuildLattice(data);
        var g=Lattice!;
        // In the all-plane outdoor case composite uses the analytical sky.
        // Continue to solve when inspecting, including offscreen nodes.
        if(flatOutdoor && data.WindowActors.Length==0 && Watching!=LightImage.Grid)return;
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
        // Keep exchanging on presented frames. Stop requesting idle frames
        // once the maximum residual of a new input falls below one 8-bit step.
        if(pendingLamps.Count>FixtureUpdates || !volumeSourcesReady || data.Isolated && dirtyDirect.Count!=0)
        {PendingLights=true;return;}
        ShadeContacts(data);
        if(volumeWarm>=11 && volumePass==0 && Watching!=LightImage.Grid)return;
        var fine=g.Layers[0];
        use(volumeProgram);
        if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
        V3("low",g.Low);V3("extent",g.Span);V3("limits",g.Range);
        triple(V("fine"),fine.X,fine.Y,fine.Z);
        V4("cells",volumeDims);
        four(V("sourceSize"),geometry.W,geometry.H,volumeSolids.W,volumeSolids.H);
        four(V("wallSize"),wallSamples.W,wallRows,WallBand,0);
        four(V("params"),g.Scale,roomReturn?1:0,data.Sky.Shutters?0:volumeWindows,volumeReady?1:0);
        V3("skyRGB",data.Sky.WindowSky);V3("groundRGB",data.Sky.WindowGround);
        V3("ambientRGB",data.Sky.DiffuseSky);
        // The window-to-Farm transform is geometric and stays valid with
        // the shutters closed. Only the illumination depends on the clock.
        var ground=data.World!.Frame.World.OutsideGround;
        V4("farm",ground?.Transform??default);
        var walls=ground?.Walls??default;
        four(V("walls"),walls.X,walls.Y,0,0);
        triple(V("liveSize"),poseLight.W,poseLight.H,0);
        VolumeBind(1,poseData);VolumeBind(4,poseLight);
        VolumeBind(0,volumeSolids);VolumeBind(2,volumePanes);VolumeBind(3,published);
        VolumeBind(5,outgoing);VolumeBind(6,albedo);VolumeBind(8,finishes);
        VolumeBind(9,wallLight);VolumeBind(10,outsideMap);VolumeBind(14,geometry);
        VolumeBind(15,roomReturn?roomReflect:null);
        if(volumePass==0)descending=Watching==LightImage.Grid && GridPick.Z>=.5f;
        var plane=ProbeLattice.Schedule[volumePass];
        if(descending)plane=plane with {Z=g.Layers[plane.Level].Z-1-plane.Z};
        BeginPlaneTime(plane.Level);
        SolvePlane(g,plane);
        EndPlaneTime();
        if(++volumePass==ProbeLattice.Schedule.Length)
        {
            // Every slice saw the same previous field. Commit all 65
            // slices together, including both physical height endpoints.
            (published,building)=(building,published);
            volumePass=0;volumeReady=true;volumeWarm++;
            VolumeIterations++;
        }
        PendingLights|=volumeWarm<11 || WaitingForCube;
        use(composite);
        VolumeBind(1,sunLand.Depth);VolumeBind(2,sunPose.Samples);VolumeBind(3,lampLand.Depth);
        VolumeBind(4,lampPose.Samples);VolumeBind(5,fixedLamps.Depth);
    }
}
