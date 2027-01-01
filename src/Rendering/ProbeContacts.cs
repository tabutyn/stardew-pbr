using System.Numerics;

namespace StardewPBR;

// The triangle rasterizer is shared with the fixed world. Replacing a pose
// restores exactly the cells it covered. Each contact stores the original
// world point, surface finish and paint, independent of the viewport.
internal sealed partial class ProbeSolids
{
    readonly List<(int Index,int Original)> covered=new();
    bool addingLive;
    ModelInstance[]? moving;
    bool hasBodies;
    internal bool NewPose(GpuFrame data)=>!ReferenceEquals(moving,data.Moving) &&
        (hasBodies || data.WindowActors.Length!=0);
    CeilingLamp? fixture;
    float power;

    void Paint(int index,Cutout art,Vector3 point,Vector3 geometric)
    {
        // Both faces project to the same painted texel. A side triangle
        // projects exactly onto a pixel boundary. Choose the covered side.
        Vector3 p=point-art.BodyOffset;
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y-p.Z);
        if(!art.Covers(x,y))
        {
            if(art.Covers(x-1,y))x--;
            else if(art.Covers(x,y-1))y--;
            else return;
        }
        uint rgba=art.Pixel(x,y);
        if(rgba==0)return;
        var pigment=new Vector3(rgba&255,(rgba>>8)&255,(rgba>>16)&255)/255f;
        var material=art.MaterialAt(x,y);
        var n=art.ShadingNormal(x,y,scene.Frame.Reconstruction,art.LocalNormal(x,y));
        n.Z/=lattice.Scale;
        n=n.LengthSquared()>1e-8f?Vector3.Normalize(n):geometric;
        if(MathF.Abs(Vector3.Dot(n,geometric))<.4f)n=geometric;
        Add(index,new(point,art.IsFarmer?2:1),new(pigment,material.Metal),new(n,material.Rough));
    }

    void Panel(MountedPanel panel,float height,CeilingLamp lamp)
    {
        int z=(int)MathF.Floor(height-lattice.Low.Z);
        if((uint)z>=Z)return;
        var mask=panel.Mask(lamp.Shape);
        var radiance=lamp.Color*panel.Density(lamp,power);
        int x0=(int)(panel.Center.X-panel.Size*.5f),y0=(int)(panel.Center.Y-panel.Size*.5f);
        for(int y=Math.Max(0,y0);y<Y && y<y0+panel.Size;y++)
        for(int x=Math.Max(0,x0);x<X && x<x0+panel.Size;x++)
        {
            float coverage=mask[x-x0+(y-y0)*panel.Size];
            if(coverage<=0 || !Region.Contains(x,y))continue;
            Add(Cell(x,y,z),new(x+.5f,y+.5f,height,3),new(radiance*coverage,0),new(-Vector3.UnitZ,1));
        }
    }

    internal bool Update(GpuFrame data)
    {
        var lamp=data.Fixtures.Any(e=>e.Ceiling)?data.Settings.Ceiling:null;
        float gain=lamp==null?0:CeilingPanel.Gain(data.Sky)*lamp.Power*.01f;
        if(moving!=null && !NewPose(data) && fixture==lamp && gain==power)return false;
        Epoch++;
        foreach(var (index,original) in covered)
        {
            Cells[index]=original;
            Mark(index);
        }
        Count=FixedCount;Farmers=0;addingLive=true;
        covered.Clear();
        moving=data.Moving;fixture=lamp;power=gain;hasBodies=data.WindowActors.Length!=0;
        int instance=0;
        foreach(var body in data.WindowActors)
        {
            if(body.Flame)continue;
            if(instance>=moving.Length)break;
            var item=moving[instance++];
            var m=item.Model;
            var shift=item.Offset-lattice.Low;
            var verts=m.Vertices;var ix=m.Indices;
            for(int i=0;i<ix.Length;i+=3)
                Raster((verts[ix[i]]+shift),(verts[ix[i+1]]+shift),
                    (verts[ix[i+2]]+shift),-1,body);
        }
        if(lamp!=null && gain>0)
        {
            var scene=data.World!;
            foreach(var panel in scene.Frame.World.Panels(lamp))
                if(data.Fixtures.Any(e=>e.Ceiling && Vector2.DistanceSquared(panel.Center,new(e.Point.X,e.Point.Y))<=panel.Size*panel.Size*.25f))
                    Panel(panel,scene.PanelHeight,lamp);
        }
        return true;
    }
}


internal sealed unsafe partial class ShadowDevice
{
    // The camera sees the current surface sheet. A volume solve pins a
    // particular generation until its last slice is finished. Allocate a
    // second sheet lazily only when a light, a pose or residency changes
    // mid-sweep. No camera position or receiver index is part of a site.
    sealed class SurfaceSheet
    {
        internal readonly Image Solids=new(){Scalar=true},Paint=new(),Light=new(){Half=true};
        internal int Revision=-1,Count,Ceiling,Epoch;
        internal WeakReference<ProbeSolids>? Source;
        internal ProbeRegion Region;
    }
    readonly SurfaceSheet primary=new(),secondary=new();
    SurfaceSheet? pinned,current;
    readonly Image directSites=new(){Half=true},incomingSites=new(){Half=true},
        cameraSites=new(),baseSites=new(){Half=true},panelList=new(),areaSites=new(){Half=true};
    Image poseLight=>current!.Light;
    ProbeSolids? contacts;
    internal int SurfaceCount=>contacts?.ActiveCount??0;
    internal int FarmerSamples=>contacts?.Farmers??0;
    internal long SurfaceCpuBytes=>contacts?.Storage??0;
    internal long SurfaceGpuBytes=>SurfaceMaps().Sum(m=>(long)m.W*m.H*(m.Scalar?4:m.Half?8:16));
    IEnumerable<Image> SurfaceMaps()
    {
        yield return panelList;yield return areaSites;
        yield return primary.Solids;yield return primary.Paint;yield return primary.Light;
        yield return secondary.Solids;yield return secondary.Paint;yield return secondary.Light;
        yield return baseSites;yield return directSites;yield return incomingSites;yield return cameraSites;
    }
    internal double SurfaceBuildMs {get;private set;}
    internal int SurfaceGeneration {get;private set;}
    ProbeRegion publishedRegion,solving;
    bool surfaceDirty;
    int geometryRevision;
    bool cameraReady;
    readonly record struct Inputs(Vector3 Source,float CursorGain,Sky Sky,Vector3 Ambient,int Lamps,int ShadowPasses,ModelInstance[] Bodies,int Indirect,bool Shadows);
    Inputs lastInputs;
    Inputs SurfaceInputs(GpuFrame data)
    {
        var hash=new HashCode();
        foreach(var e in data.Fixtures)hash.Add(e);
        return new(data.CursorLight?data.Source:default,data.CursorGain,data.Sky,data.Ambient,hash.ToHashCode(),DepthPasses,data.Moving,
            data.Settings.IndirectPercent,data.Shadows);
    }

    internal long SurfaceTransferBytes {get;private set;}
    void UploadSheet(ProbeSolids map,SurfaceSheet sheet)
    {
        if(sheet.Revision==geometryRevision)return;
        sheet.Count=map.Count;sheet.Ceiling=map.Ceiling;sheet.Region=map.Region;
        bool full=sheet.Source==null || !sheet.Source.TryGetTarget(out var old) ||
            old!=map || sheet.Epoch<map.Layout;
        if(full)sheet.Source=new(map);
        var send=(delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D");
        var solids=sheet.Solids;
        Unit(0);
        int h=map.GridRows;
        bool replace=full || h>solids.H;
        Allocate(solids,ProbeSolids.Width,replace?(h+63)&~63:solids.H,false);
        fixed(float* src=map.Cells)
        {
            for(int row=0;row<h;)
            {
                if(!replace && !map.NewerRow(row,sheet.Epoch)){row++;continue;}
                int first=row++;
                while(row<h && (replace || map.NewerRow(row,sheet.Epoch)))row++;
                send(Texture,0,0,first,solids.W,row-first,0x1903,Float,src+first*solids.W);
                SurfaceTransferBytes+=4L*solids.W*(row-first);
            }
        }
        int rows=(map.Rows+15)&~15;
        int firstLive=full || sheet.Paint.H!=rows?0:map.FixedCount/ProbeSolids.Row;
        Allocate(sheet.Paint,4*ProbeSolids.Row,rows,false);
        if(firstLive<map.Rows)
        {
            fixed(Vector4* src=map.PaintData)
                send(Texture,0,0,firstLive,sheet.Paint.W,map.Rows-firstLive,RGBA,Float,src+firstLive*sheet.Paint.W);
            SurfaceTransferBytes+=16L*sheet.Paint.W*(map.Rows-firstLive);
        }
        Allocate(baseSites,2*ProbeSolids.Row,rows,false);
        Allocate(directSites,2*ProbeSolids.Row,rows,false);
        Allocate(incomingSites,2*ProbeSolids.Row,rows,false);
        Allocate(sheet.Light,2*ProbeSolids.Row,rows,false);
        sheet.Epoch=map.Epoch;
        sheet.Revision=geometryRevision;
        MeasureVolume();
    }

    void BindSheet(SurfaceSheet sheet)
    {
        V4("activeRect",sheet.Region.Bounds);
        triple(V("siteInfo"),sheet.Ceiling,0,0);
        four(V("sourceSize"),geometry.W,geometry.H,sheet.Solids.W,sheet.Solids.H);
        triple(V("liveSize"),sheet.Light.W,sheet.Light.H,sheet.Count);
        VolumeBind(1,sheet.Paint);VolumeBind(0,sheet.Solids);VolumeBind(4,sheet.Light);
    }

    // The shape is sampled on the real mounted panel, in the same units as
    // its visible texels. Static visibility survives changes to the cursor,
    // sunlight, camera or the incoming field.
    int panelRevision=-1;
    int gatheredCycle=-1,gatheredLayout=-1,gatheredHeight=-1;
    bool LightPanels(GpuFrame data,SurfaceSheet sheet)
    {
        if(!data.Fixtures.Any(e=>e.Ceiling))return false;
        if(panelRevision==sheet.Revision)return true;
        var lamp=data.Settings.Ceiling;
        var room=data.World!;
        var sources=room.Frame.World.Panels(lamp).Where(p=>data.Fixtures.Any(e=>
            e.Ceiling && e.Point.X==p.Center.X && e.Point.Y==p.Center.Y))
            .Select(p=>new Vector4(p.Center,p.Size,p.Share)).ToArray();
        if(sources.Length==0)return false;
        Unit(11);
        Texels(panelList,1,sources.Length,sources);
        Unit(9);
        Allocate(areaSites,sheet.Light.W,sheet.Light.H,false);
        four(V("panelInfo"),sources.Length,room.PanelHeight,(int)lamp.Shape,
            Math.Clamp(48/(lamp.Grid*lamp.Grid),8,48));
        V3("panelRGB",lamp.Color*(MountedPanel.ReferenceFlux*lamp.Power*.01f*CeilingPanel.Gain(data.Sky)/MathF.PI));
        VolumeDraw(8,sheet.Light.W,sheet.Light.H,areaSites);
        panelRevision=sheet.Revision;
        return true;
    }

    void LightSurfaces(GpuFrame data,ProbeRegion region,Inputs inputs)
    {
        var start=System.Diagnostics.Stopwatch.GetTimestamp();
        bool fresh=contacts==null || contacts.Region!=region;
        if(fresh)contacts!.Move(data.Landscape,region);
        var map=contacts!;
        bool moved=map.Update(data);
        if(moved || fresh)geometryRevision++;
        if((volumePass!=0 || analyticPlane) && !fresh && !moved && current!=null && inputs==lastInputs && !surfaceDirty)return;
        if(volumePass==0)pinned=null;
        var sheet=current==null || current==pinned ? (pinned==primary?secondary:primary) : current;
        bool directChanged=fresh || moved || current==null || inputs!=lastInputs;
        current=sheet;
        UploadSheet(map,sheet);
        if(directChanged)
        {
            use(probeProgram);
            BindSenders(data,true);
            Unit(11);bindTexture(Texture,sheet.Paint.Id);
            triple(P("frontSize"),sheet.Paint.W,sheet.Paint.H,map.Count);
            DrawProbe(0,0,baseSites.W,baseSites.H,3,baseSites);
        }
        // Stationary contacts and the published field are immutable for
        // the sweep. Re-evaluate only the moving suffix between sweeps.
        int first=volumePass==0 || gatheredCycle!=VolumeIterations || gatheredLayout!=map.Layout ||
            gatheredHeight!=sheet.Light.H || lastInputs.Indirect!=inputs.Indirect
            ?0:map.FixedCount/ProbeSolids.Row;
        lastInputs=inputs;
        use(volumeProgram);
        BindSheet(sheet);
        VolumeBind(2,volumePanes);VolumeBind(3,published);VolumeBind(10,outsideMap);
        if(first<map.Rows)
        {
            number(V("stage"),9);
            DrawProbe(0,first,sheet.Light.W,map.Rows-first,-1,incomingSites);
        }
        gatheredCycle=VolumeIterations;gatheredLayout=map.Layout;gatheredHeight=sheet.Light.H;
        bool panels=LightPanels(data,sheet);
        number(V("panelActive"),panels?1:0);
        VolumeBind(11,panels?areaSites:field);
        VolumeBind(4,baseSites);
        VolumeBind(12,incomingSites);
        number(V("stage"),6);
        DrawProbe(0,0,sheet.Light.W,map.Rows,-1,sheet.Light,directSites);
        VolumeBind(4,sheet.Light);
        if(volumePass==0){pinned=sheet;solving=region;surfaceDirty=false;}
        surfaceDirty=false;
        SurfaceGeneration++;
        SurfaceBuildMs=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
    }

    void ProjectSites(GpuFrame data)
    {
        if(current==null || Inspect is not LightInspection.Combined || data.InspectOcclusion)return;
        use(volumeProgram);
        BindSheet(current);
        VolumeBind(11,field);
        Unit(9);
        Allocate(cameraSites,data.Width,data.Rows,false);
        four(V("cameraSize"),data.Width,data.Rows,Receiver.Texels,data.Preview?1:0);
        V3("cameraEye",data.Eye);
        VolumeDraw(7,data.Width,data.Rows,cameraSites);
        cameraReady=true;
        MeasureVolume();
    }
}
