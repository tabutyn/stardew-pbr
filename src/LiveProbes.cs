using System.Numerics;

namespace StardewPBR;

// Physical, map-anchored lattice. Each level halves X, Y and Z and doubles
// the resolution of all six cube faces. Each slice has the same pixel area.
internal readonly record struct ProbeBox(Vector3 Corner,int Step,int X,int Y,int Z)
{
    internal Vector3 Extent=>new(X*Step,Y*Step,Z*Step);
    internal int Width=>X*4;
    internal int Height=>Y*4;
    internal int Reach=>Step<<(ProbeVolume.Levels-1);
    internal static ProbeBox Place(GpuFrame frame,ProbeBox? last)
    {
        var scene=frame.World!;
        var focus=frame.Scale.Physical(frame.Focus);
        // Void at the center of a cutaway should not turn the moving
        // cursor into a camera, or continuously invalidate the lattice.
        if(frame.Data[frame.Width/2+frame.Height/2*frame.Width].Position.W==0)
            focus=last is { } oldBox ? oldBox.Corner+oldBox.Extent*.5f :
                new Vector3(scene.W*.5f,scene.H*.5f,0);
        int width=Math.Min(scene.W,frame.Width),height=Math.Min(scene.H,frame.Height);
        int step=Math.Clamp(2*(int)MathF.Ceiling(Math.Max(width/64f,height/42f)),8,22);
        int nx=scene.W<=step*30?32:40,ny=scene.H<=step*22?24:32;
        float Axis(float target,int count,int length,float previous)
        {
            float span=step*count;
            if(length<=span)return step*MathF.Floor((length-span)/(2*step));
            float origin=target-span/2;
            if(last?.Step==step && Math.Abs(origin-previous)<step*3)return previous;
            return Math.Clamp(step*MathF.Floor(origin/step),0,step*MathF.Ceiling((length-span)/(float)step));
        }
        var old=last?.Corner??default;
        float floor=MathF.Max(-step,step*MathF.Floor(focus.Z/step)-step*3);
        if(last?.Step==step && focus.Z>=old.Z+step && focus.Z<=old.Z+step*6)floor=old.Z;
        var origin=new Vector3(Axis(focus.X,nx,scene.W,old.X),Axis(focus.Y,ny,scene.H+step*6,old.Y),floor);
        return new(origin,step,nx,ny,8);
    }
}

internal sealed unsafe partial class ShadowDevice
{
    sealed record VolumeData(ProbeVolume.Tree Mesh,Vector4[]? Paint);
    readonly Image volumeNodes=new(),volumePaint=new(),irradiance=new(),arrival=new();
    readonly Image[] bands={new(),new(),new(),new()};
    readonly Image[] segments={new(),new(),new(),new()};
    Image spareHits=new();
    ProbeBox? volumePlan,displayPlan;
    CancellationTokenSource? building;
    Task<VolumeData>? preparedVolume;
    uint integrateProgram;
    bool paintValid;
    string? volumeFailure;
    int volumeWords,volumeTriangles,traceLevel,traceRow,lightLevel;
    bool volumeBusy,relight;
    bool volumeReady=>displayPlan.HasValue;
    Image displayHits=>displayPlan==volumePlan?segments[0]:spareHits;
    internal int VolumePasses {get;private set;}
    internal int VolumeTraces {get;private set;}
    internal string VolumeStatus=>Grids!=ProbeMode.Volume?"":volumeFailure!=null?
        $"projected fallback ({volumeFailure})":volumePlan is { } b
        ?$"{b.X}x{b.Y}x{b.Z} pitch {b.Step}, {(volumeReady?"lit":"preparing")}, {VolumeTraces} trace batches, {VolumePasses} merges":"idle";
    long VolumeBytes
    {
        get
        {
            static long Size(Image map)=>(long)map.W*map.H;
            return 16*(Size(volumeNodes)+Size(volumePaint))+(gl.Legacy?16:8)*(segments.Sum(Size)+Size(spareHits))+
                8*(Size(irradiance)+Size(arrival)+bands.Sum(Size));
        }
    }
    void ResetVolume(bool preserve=false)
    {
        building?.Cancel();building?.Dispose();building=null;
        preparedVolume=null;
        volumePlan=null;
        volumeBusy=relight=false;
        if(!preserve){displayPlan=null;paintValid=false;volumeFailure=null;}
        lightLevel=-1;
        traceLevel=3;traceRow=0;volumeWords=0;
    }
    void ReleaseVolume()
    {
        ResetVolume();
        foreach(var image in segments.Concat(bands).Concat(new[]{volumeNodes,volumePaint,irradiance,arrival,spareHits}))
        {
            uint id=image.Id;
            if(id!=0)((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteTextures"))(1,&id);
        }
        if(integrateProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(integrateProgram);
        if(sliceProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(sliceProgram);
    }
    void BeginVolume(GpuFrame data,ProbeBox plan)
    {
        // Keep the previous probes *and their own visibility distances*
        // during a pan. Scene replacement always clears both in RefreshChart.
        if(volumeReady)(segments[0],spareHits)=(spareHits,segments[0]);
        ResetVolume(preserve:true);
        volumePlan=plan;
        volumeBusy=relight=true;
        var scene=data.World!;
        var models=data.Landscape;
        var camera=data.Scale;
        bool needsPaint=!paintValid;
        building=new();
        var token=building.Token;
        // Nothing from Game1, the mutable display packet or GL may be read
        // on this thread. A warp cancels the build and discards its result.
        preparedVolume=Task.Run(()=>new VolumeData(
            new ProbeVolume.Tree(models,camera,plan.Corner,scene,plan.Extent,token,plan.Reach),
            needsPaint?ProbeVolume.Paint(scene,token):null),token);
    }

    void UpdateVolume(GpuFrame data)
    {
        var desired=ProbeBox.Place(data,volumePlan);
        // Finish the current crop even during a continuous walk. Starting
        // from scratch at every snapped cell can starve the entire field.
        if(volumePlan!=desired && (volumePlan==null || traceLevel<0 && lightLevel<0))
            BeginVolume(data,desired);
        var plan=volumePlan!.Value;
        PendingLights|=plan!=desired;
        if(dirtyProbes.Count>0)
        {
            relight=true;
            dirtyProbes.Clear();
        }
        if(!relight && !volumeBusy)return;
        volumeBusy=true;
        if(preparedVolume is { } pending)
        {
            if(!pending.IsCompleted){PendingLights=true;return;}
            // An unusually dense custom region can exceed the bounded
            // triangle stream. Keep this scene playable with the projected
            // solver and surface the reason in pbr_probes status.
            if(pending.IsFaulted)
            {
                string reason=pending.Exception!.GetBaseException().Message;
                ResetVolume();
                volumeFailure=reason;
                EnvironmentChanges(data,true);
                PendingLights=true;
                return;
            }
            var set=pending.GetAwaiter().GetResult();
            preparedVolume=null;
            building?.Dispose();building=null;
            UploadVolume(volumeNodes,volumePaint,set.Mesh,set.Paint,data.World!);
            paintValid=true;
            volumeWords=set.Mesh.Size;
            volumeTriangles=set.Mesh.Triangles;
            Unit(8);
            for(int i=0;i<4;i++)
            {
                int height=plan.Height*(plan.Z>>i);
                Allocate(segments[i],plan.Width*6,height,false);
                Allocate(bands[i],plan.Width*6,height,false);
            }
            Unit(8);bindTexture(Texture,fixturePose.Depth.Id);
        }
        if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
        // Geometry is invariant across cursor movement, fixture changes
        // and time previews. Cache a depth or parent link plus the triangle
        // address. Each parent is complete before its children start.
        if(traceLevel>=0)
        {
            BindVolume(data,volumeNodes,volumePaint,volumeWords,plan.Corner,1);
            VolumeLevel(plan,traceLevel);
            VolumeSampler("parentHits",10,traceLevel==3?field:segments[traceLevel+1]);
            var dest=segments[traceLevel];
            int rows=Math.Min(dest.H-traceRow,Math.Max(1,65536/dest.W));
            DrawProbe(0,traceRow,dest.W,rows,-1,dest);
            VolumeTraces++;
            traceRow+=rows;
            if(traceRow>=dest.H){traceRow=0;traceLevel--;}
            RestoreVolumeBindings();
            PendingLights=true;
            return;
        }
        // A second change during a sweep requests one more complete sweep.
        // Keep displaying the previous complete field until all four levels
        // and their integrations are valid. Never expose a half-lit slice.
        if(lightLevel<0)
        {
            lightLevel=3;
            relight=false;
            VolumeSources(data);
        }
        BindVolume(data,volumeNodes,volumePaint,volumeWords,plan.Corner,2);
        VolumeLevel(plan,lightLevel);
        var cache=segments[lightLevel];
        VolumeSampler("cached",6,cache);
        VolumeSampler("coarser",4,lightLevel==3?field:bands[lightLevel+1]);
        DrawProbe(0,0,cache.W,cache.H,-1,bands[lightLevel]);
        VolumePasses++;
        if(--lightLevel<0)
        {
            IntegrateVolume(plan);
            displayPlan=plan;
            volumeBusy=relight;
        }
        RestoreVolumeBindings();
        PendingLights|=volumeBusy;
    }

    void VolumeLevel(ProbeBox b,int level)
    {
        VolumeUniforms(new ProbeVolume(level,b),b.Width,b.Height,0);
    }

    void VolumeSources(GpuFrame data)
    {
        if(roomReturn)PrepareIntervals(data);
        use(probeProgram);
        BindEnvironment(data);
        BindWindows(data,probePanes);
        four(P("tileGrid"),tiles.Left,tiles.Top,tiles.Width,tiles.Height);
        triple(P("tableSize"),listMap.W,listMap.H,FixtureTiles.Side);
        triple(P("atlas"),geometry.W,geometry.H,data.Scale.ZScale);
        four(P("localGrid"),columns,rows,side,data.Sky.OutdoorExposure);
        Unit(9);bindTexture(Texture,geometry.Id);
        Unit(10);bindTexture(Texture,albedo.Id);
        Unit(11);bindTexture(Texture,albedo.Id);
        Unit(14);bindTexture(Texture,field.Id);
        Unit(15);bindTexture(Texture,finishes.Id);
        if(dirtyDirect.Count>0)
        {
            // Send diagnostic and diffuse ceiling use the original 4 px
            // chart. The volume itself shades contacts at their true XYZ.
            DrawProbe(0,0,geometry.W,geometry.H,0,spread,outgoing,scattered);
            dirtyDirect.Clear();ceilingKey=null;
        }
        if(roomReturn)
        {
            Unit(11);bindTexture(Texture,outgoing.Id);
            Unit(14);bindTexture(Texture,scattered.Id);
            use(intervalProgram);
            four(gridParams,geometry.W,geometry.H,data.Scale.ZScale,HalfDepth);
            number(roomParam,2);
            var xy=ArtCamera.Project(data.Focus)/4;
            PrepareCeiling(data,(int)xy.X,(int)xy.Y);
        }
        ProbePasses++;
    }

    void IntegrateVolume(ProbeBox plan)
    {
        if(integrateProgram==0)
        {
            string outputs=gl.Legacy?
                "#define MULT gl_FragData[0]\n#define ADD gl_FragData[1]\n#define SAMPLE texture2D\n":
                "out vec4 results[2];\n#define MULT results[0]\n#define ADD results[1]\n#define SAMPLE texture\n";
            integrateProgram=Link(GpuShader.Vertex,outputs+GpuShader.IntegrateVolume);
        }
        Unit(8);
        Allocate(irradiance,plan.X*6,plan.Y*plan.Z,false);
        Allocate(arrival,plan.X*6,plan.Y*plan.Z,false);
        bindTexture(Texture,fixturePose.Depth.Id);
        use(integrateProgram);
        number(Location(integrateProgram,"rays"),4);
        Unit(4);bindTexture(Texture,bands[0].Id);
        triple(Location(integrateProgram,"lattice"),plan.X,plan.Y,plan.Z);
        DrawProbe(0,0,irradiance.W,irradiance.H,-1,irradiance,arrival);
    }
}
