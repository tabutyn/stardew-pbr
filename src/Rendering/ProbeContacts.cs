using System.Numerics;

namespace StardewPBR;

// The triangle rasterizer is shared with the fixed world. Replacing a pose
// restores exactly the cells it covered. Each contact stores the original
// world point, surface finish and paint, independent of the viewport.
internal sealed partial class ProbeSolids
{
    // Cutouts include large, stationary crowns and props. Residency belongs
    // to each immutable instance, not to the array whose order changes as
    // actors walk. Unlink individual hits even in the middle of a stack.
    sealed class PoseSites
    {
        internal readonly List<(int Cell,int Site)> Hits=new();
        internal int Id,Seen;
        internal Vector3 Low=new(float.PositiveInfinity),High=new(float.NegativeInfinity);
        internal void Track(Vector3 p)
        {
            Low=Vector3.Min(Low,p);High=Vector3.Max(High,p);
        }
        internal ModelInstance Model;
    }
    readonly Dictionary<Cutout,PoseSites> resident=new();
    readonly List<Cutout> retired=new();
    readonly Stack<PoseSites> recycled=new();
    readonly Stack<int> liveFree=new();
    readonly PoseSites lampSites=new(){Id=-1};
    PoseSites drawing=null!;
    int serial=1;
    internal int PanelProps {get;private set;}
    // Include the old and the new silhouette. Some contacts (hair, hat,
    // thin cards) extend beyond the solid used by the depth renderer.
    internal Vector3 ChangedMin {get;private set;}
    internal Vector3 ChangedMax {get;private set;}
    internal bool PoseOnly {get;private set;}
    void Include(Vector3 p)
    {
        ChangedMin=Vector3.Min(ChangedMin,p);
        ChangedMax=Vector3.Max(ChangedMax,p);
    }
    internal readonly List<(Vector3 Low,Vector3 High)> Swept=new();
    void Include(PoseSites group)
    {
        var part=group.Model;
        var a=Vector3.Min(part.Model.Min+part.Offset,group.Low);
        var b=Vector3.Max(part.Model.Max+part.Offset,group.High);
        Include(a);Include(b);
        Swept.Add((a,b));
    }

    // Panel visibility uses the voxel contacts, which can be smaller
    // than the full mesh envelope needed by directional shadow maps.
    internal Vector3 PanelMin {get;private set;}
    internal Vector3 PanelMax {get;private set;}
    internal Vector3 FurnitureMin {get;private set;}
    internal Vector3 FurnitureMax {get;private set;}
    void PanelChange(PoseSites group)
    {
        if(group.Id < -1)
        {
            FurnitureMin=Vector3.Min(FurnitureMin,group.Low);
            FurnitureMax=Vector3.Max(FurnitureMax,group.High);
        }
        PanelMin=Vector3.Min(PanelMin,group.Low);
        PanelMax=Vector3.Max(PanelMax,group.High);
    }

    void Retire(PoseSites group)
    {
        PanelChange(group);
        if(group.Id < -1)PanelProps++;
        Links.Touch(group.Low,group.High,Epoch);
        for(int k=group.Hits.Count-1;k>=0;k--)
        {
            var (cell,site)=group.Hits[k];
            int head=(int)Cells[cell],i=4*(site-1);
            float next=PaintData[i+3].X;
            if(head==site)
            {
                Cells[cell]=next;Mark(cell);
            }
            else
            {
                while(head>0 && PaintData[head*4-1].X!=site)
                    head=(int)PaintData[head*4-1].X;
                if(head==0)throw new InvalidOperationException("Missing surface in a pose stack.");
                PaintData[head*4-1].X=next;
                MarkPaint(head-1);
            }
            Include(new Vector3(PaintData[i].X,PaintData[i].Y,PaintData[i].Z));
            if(PaintData[i].W==2)Farmers--;
            PaintData[i]=default;
            MarkPaint(site-1);liveFree.Push(site-1);
        }
        group.Hits.Clear();group.Model=default;
        group.Low=new(float.PositiveInfinity);group.High=new(float.NegativeInfinity);
    }

    // A pose wholly inside both rectangles cannot have gained or lost
    // contacts. Keep its slots, even if the active terrain grew past them.
    void CropPoses(ProbeRegion next)
    {
        retired.Clear();
        foreach(var (body,group) in resident)
        {
            var part=group.Model;
            var shift=part.Offset-lattice.Low;
            var lo=part.Model.Min+shift;var hi=part.Model.Max+shift;
            bool Within(ProbeRegion r)=>lo.X>=r.Left && lo.Y>=r.Top && hi.X<r.Right && hi.Y<r.Bottom;
            if(Within(retained) && Within(next))continue;
            if(group.Hits.Count==0 && (hi.X<next.Left || hi.Y<next.Top || lo.X>next.Right || lo.Y>next.Bottom))continue;
            retired.Add(body);
        }
        RemoveRetired();
    }
    void RemoveRetired()
    {
        foreach(var body in retired)
        {
            var group=resident[body];
            Retire(group);resident.Remove(body);recycled.Push(group);
        }
        retired.Clear();
    }

    void ClearPoses()
    {
        Retire(lampSites);
        foreach(var group in resident.Values){Retire(group);recycled.Push(group);}
        resident.Clear();liveFree.Clear();
        fixture=null;power=0;
    }
    bool addingLive;
    ModelInstance[]? moving;
    bool hasBodies;
    internal bool NewPose(GpuFrame data)=>!ReferenceEquals(moving,data.Moving) &&
        (hasBodies || data.WindowActors.Length!=0);
    CeilingLamp? fixture;
    float power;

    void Paint(int index,Cutout art,Vector3 point,Vector3 geometric,Vector3 face=default)
    {
        // Both faces project to the same painted texel. A side triangle
        // projects exactly onto a pixel boundary. Choose the covered side.
        Vector3 p=point-art.BodyOffset;
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y-p.Z);
        if(!art.Covers(x,y))
        {
            // The original sprite is a projection. A solid can expose a
            // painted top or rear where that projection has no texel.
            // Use its own orbit material in model space, never the image
            // behind it. Plain cards and transparent holes stay empty.
            if(art.Prop is { } shape && face!=default)
            {
                var local=point-drawing.Model.Offset;
                bool shiny=false;
                uint ink=shape.Upholstery?.Sample(local,face)??0;
                if(ink==0)ink=shape.MachineTexture is { } texture?texture.Sample(local,face,out shiny):
                    shape.LidPaint?.Sample(local,face)??0;
                if(ink!=0)
                {
                    if(shape.Mineral!=Boulder.None)shiny=FieldStone.Polished(shape.Mineral,ink);
                    var finish=art.SurfaceFinish(ink,shiny);
                    Add(index,new(point,1),new(Color(ink),finish.Metal),new(geometric,finish.Rough));
                    return;
                }
            }
            if(art.Covers(x-1,y))x--;
            else if(art.Covers(x,y-1))y--;
            else return;
        }
        uint rgba=art.Pixel(x,y);
        if(rgba==0)return;
        var pigment=Color(rgba);
        var material=art.MaterialAt(x,y);
        var n=art.ShadingNormal(x,y,scene.Frame.Reconstruction,art.LocalNormal(x,y));
        float rough=SurfaceRadiometry.Finish(geometric,scene.Frame.Reconstruction.Normal(n),material.Rough);
        Add(index,new(point,art.IsFarmer?2:1),new(pigment,material.Metal),new(geometric,rough),
            art.PoseKey,art.SourceTexel(x,y));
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
        ChangedMin=new(float.PositiveInfinity);ChangedMax=new(float.NegativeInfinity);
        PanelMin=FurnitureMin=ChangedMin;PanelMax=FurnitureMax=ChangedMax;
        Swept.Clear();
        PoseOnly=moving!=null && fixture==lamp && gain==power;
        Epoch++;
        addingLive=true;
        moving=data.Moving;hasBodies=data.WindowActors.Length!=0;
        int instance=0;
        foreach(var body in data.WindowActors)
        {
            if(body.Flame)continue;
            if(instance>=moving.Length)break;
            if(resident.TryGetValue(body,out var existing) && existing.Model==moving[instance])
                existing.Seen=Epoch;
            instance++;
        }
        retired.Clear();
        foreach(var entry in resident)
            if(entry.Value.Seen!=Epoch){Include(entry.Value);retired.Add(entry.Key);}
        RemoveRetired();
        bool relight=fixture!=lamp || power!=gain;
        if(relight)Retire(lampSites);
        fixture=lamp;power=gain;
        if(enclosed && liveFree.Count==Count-FixedCount){Count=FixedCount;liveFree.Clear();}
        instance=0;
        foreach(var body in data.WindowActors)
        {
            if(body.Flame)continue;
            if(instance>=moving.Length)break;
            var item=moving[instance++];
            if(resident.ContainsKey(body))continue;
            drawing=recycled.TryPop(out var previous)?previous:new PoseSites{Id=++serial};
            // Fixed furniture shares the room mask while the same model
            // and transform are resident. A move or removal invalidates it.
            bool anchored=enclosed && body.Prop!=null && !body.IsFarmer && !body.IsCarried && !body.IsHeldTool;
            drawing.Id=anchored?-Math.Abs(drawing.Id):Math.Abs(drawing.Id);
            if(anchored)PanelProps++;
            drawing.Model=item;
            resident.Add(body,drawing);
            var m=item.Model;
            var shift=item.Offset-lattice.Low;
            var verts=m.Vertices;var ix=m.Indices;
            for(int i=0;i<ix.Length;i+=3)
                Raster((verts[ix[i]]+shift),(verts[ix[i+1]]+shift),
                    (verts[ix[i+2]]+shift),-1,body);
            CompleteArt(body,scene.ActorSupport(body));
            Include(drawing);
            PanelChange(drawing);
            Links.Touch(drawing.Low,drawing.High,Epoch);
        }
        if(relight && lamp!=null && gain>0)
        {
            drawing=lampSites;
            var scene=data.World!;
            foreach(var panel in scene.Frame.World.Panels(lamp))
                if(data.Fixtures.Any(e=>e.Ceiling && Vector2.DistanceSquared(panel.Center,new(e.Point.X,e.Point.Y))<=panel.Size*panel.Size*.25f))
                    Panel(panel,scene.PanelHeight,lamp);
            Links.Touch(drawing.Low,drawing.High,Epoch);
        }
        ReserveGrowth();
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
        internal int Revision=-1,Count,Ceiling,Epoch,Bottom,Top,CellRows,PaintRows;
        internal WeakReference<ProbeSolids>? Source;
        internal ProbeRegion Region;
    }
    readonly SurfaceSheet primary=new(),secondary=new();
    SurfaceSheet? pinned,current;
    readonly Image directSites=new(){Half=true},
        cameraSites=new(),baseSites=new(){Half=true},panelList=new(),areaSites=new(){Half=true},areaDirections=new(){Half=true};
    // The common case stores one cosine in the alpha of baseSites.
    // Only colored shadow casters require a separate spectral coefficient.
    readonly Image sunFilter=new(){Half=true};
    bool spectral;
    Image poseLight=>current!.Light;
    ProbeSolids? contacts;
    internal int SurfaceCount=>contacts?.ActiveCount??0;
    internal int FarmerSamples=>contacts?.Farmers??0;
    internal long SurfaceCpuBytes=>contacts is {} sites?sites.Storage+sites.PreparedBytes:0;
    internal long SurfaceGpuBytes=>stagingPeak+SurfaceMaps().Sum(m=>(long)m.W*m.H*m.PixelBytes);
    IEnumerable<Image> SurfaceMaps()
    {
        yield return linkRead;yield return linkWrite;yield return linkEpochs;
        yield return affectedLights;yield return panelMasks;yield return panelMoments;yield return actorDirectory;yield return panelRays;yield return rayIndex;yield return panelList;yield return areaSites;yield return areaDirections;yield return gelSites;yield return sunFilter;
        yield return primary.Solids;yield return primary.Paint;yield return primary.Light;
        yield return secondary.Solids;yield return secondary.Paint;yield return secondary.Light;
        yield return baseSites;yield return directSites;yield return incomingSites;yield return nextIncoming;yield return cameraSites;
    }
    internal double SurfaceBuildMs {get;private set;}
    internal double RegionMs {get;private set;}
    internal double PoseMs {get;private set;}
    internal double TransferMs {get;private set;}
    internal int SurfaceGeneration {get;private set;}
    ProbeRegion publishedRegion,solving;
    bool surfaceDirty;
    int geometryRevision;
    bool cameraReady;
    readonly record struct Inputs(bool Cursor,Vector3 Source,float CursorGain,float CursorSize,Sky Sky,Vector3 Ambient,int Lamps,int ShadowPasses,ModelInstance[] Bodies,int Indirect,bool Shadows,bool Powered,bool Relief,int Occlusion);
    Inputs lastInputs;
    readonly List<Emitter> previousFixtures=new();
    readonly List<(int Land,int Moving,float Weight)> previousSlots=new();
    internal static bool ReachesChange(Vector3 p,float reach,Vector3 lo,Vector3 hi)
    {
        if(lo.X>hi.X)return false;
        float x=p.X-Math.Clamp(p.X,lo.X,hi.X),y=p.Y-Math.Clamp(p.Y,lo.Y,hi.Y);
        float r=MathF.Abs(reach)+4;
        return x*x+y*y<=r*r;
    }

    // Direct radiance lives at persistent world sites. Preserve the sum
    // outside each changed source and the swept shadow of each moving caster.
    LightView? lastMovingSun;
    int ChangedLights(GpuFrame data,Inputs inputs,bool moved,ProbeSolids map)
    {
        int count=0;
        void Visit(Vector3 p,float r,bool changed)
        {
            if(!changed)
            {
                if(!moved || !data.Shadows || !ReachesChange(p,r,map.ChangedMin,map.ChangedMax))return;
                bool near=false;
                foreach(var pair in map.Swept)
                    if(ReachesChange(p,r,pair.Low,pair.High)){near=true;break;}
                if(!near)return;
            }
            var area=new Vector3(p.X,p.Y,MathF.Abs(r)+1);
            if(dirtyLamps.AsSpan(0,count).Contains(area))return;
            if(count==dirtyLamps.Length)Array.Resize(ref dirtyLamps,count*2);
            dirtyLamps[count++]=area;
        }
        bool cursor=lastInputs.Cursor!=inputs.Cursor || inputs.Source!=lastInputs.Source ||
            inputs.CursorSize!=lastInputs.CursorSize || inputs.CursorGain!=lastInputs.CursorGain;
        if(lastInputs.Cursor && cursor)Visit(lastInputs.Source,134,true);
        if(inputs.Cursor)Visit(inputs.Source,134,cursor);
        // Compare each light and both atlas slots, including the fade.
        // A changing slot invalidates both old and new projected footprints.
        bool lamps=inputs.Lamps!=lastInputs.Lamps;
        for(int i=0;i<Math.Max(previousFixtures.Count,data.Fixtures.Count);i++)
        {
            bool old=i<previousFixtures.Count,now=i<data.Fixtures.Count;
            bool changed=lamps && (!old || !now || previousFixtures[i]!=data.Fixtures[i] ||
                i>=previousSlots.Count || i>=sentLights.Count || previousSlots[i]!=(sentLand[i],sentMoving[i],sentWeights[i]));
            if(changed && old && !previousFixtures[i].Ceiling)
                Visit(previousFixtures[i].Point,previousFixtures[i].Reach,true);
            if(now && !data.Fixtures[i].Ceiling)
                Visit(data.Fixtures[i].Point,data.Fixtures[i].Reach,changed);
        }
        // The moving depth atlas crops to its casters. A different crop
        // can shift filtered depth even at an unchanged pose. Refresh its
        // projected footprint too, including the floor below tall bodies.
        var sun=data.Sky.Direction;
        if(sunPose.Sun is {} depth && lastMovingSun!=depth.Views[0] && sun.Z>.001f)
        {
            foreach(var body in data.Moving)
            {
                var low=body.Model.Min+body.Offset;
                var high=body.Model.Max+body.Offset;
                float height=Math.Max(0,high.Z-Lattice!.Low.Z+4);
                var shadow=-sun*(height*data.Scale.ZScale/sun.Z);
                var span=high-low+Vector3.Abs(shadow);
                float radius=.5f*new Vector2(span.X,span.Y).Length()+4+4/Math.Max(.01f,sun.Z);
                Visit((low+high+shadow)*.5f,radius,true);
            }
        }
        return count;
    }
    Inputs SurfaceInputs(GpuFrame data)
    {
        var hash=new HashCode();
        foreach(var e in data.Fixtures)hash.Add(e);
        // Shadow slots fade between selected lights while the list of
        // emitters can be identical. Each intermediate weight changes
        // the direct illumination on every receiver under that lamp.
        int n=sentLights.Count;
        for(int i=0;i<n;i++)
        {
            hash.Add(sentLand[i]);
            hash.Add(sentMoving[i]);
            hash.Add(sentWeights[i]);
        }
        return new(data.CursorLight,data.CursorLight?data.Source:default,data.CursorGain,data.Settings.OrbScale,data.Sky,data.Ambient,hash.ToHashCode(),DepthPasses,data.Moving,
            data.Settings.IndirectPercent,data.Shadows,ScreenPower(data),data.Settings.NormalMaps,data.Settings.Occlusion);
    }

    internal long SurfaceTransferBytes {get;private set;}
    // Two alternating sheets share the irradiance targets. Grow in sizeable
    // multiples on wide maps, otherwise each entered column can discard a
    // full texture. Keep the smaller room footprint after a map change.
    bool compactSheets;
    internal bool CompactSheets=>compactSheets;
    int Capacity(int need,int previous,int block,bool wide,bool same)
    {
        if(same && previous>=need)return previous;
        int extra=0;
        if(!compactSheets && wide && GridBudget>(512L<<20))
        {
            // For a large streaming window allow for a quarter-step zoom out
            // on a roomy device. Bound extra space for either staging sheet.
            int reserve=same && previous>0?16:44;
            extra=GridBudget>(1536L<<20)?Math.Min(need*7/25,block*reserve):Math.Min(need/6,block*16);
        }
        return Math.Max(need,Math.Min(TextureLimit,(need+extra+block-1)/block*block));
    }
    const uint UnpackBuffer=0x88EC;
    uint staging;
    int stagingPeak;
    // Seed the second sheet from the immutable GPU snapshot rather than
    // uploading the same terrain twice. Only copy initialized rows. On
    // growth preserve the old allocation until the copy has been queued.
    int SheetRows(Image target,int width,int height,int initialized,Image? seed,
        int existing,int epoch,Func<int,int,bool> newer)
    {
        if(target.H!=height || seed==null)existing=0;
        bool grow=target.H!=height && initialized!=0 && seed==null;
        if(grow)
        {
            seed=new(){Id=target.Id,W=target.W,H=target.H,Scalar=target.Scalar};
            target.Id=0;target.W=target.H=0;
        }
        try {Allocate(target,width,height,false);}
        catch
        {
            if(grow)DiscardImage(seed!);
            throw;
        }
        if(seed!=null && initialized>0)
        {
            initialized=Math.Min(initialized,height);
            attach(Framebuffer,Color,Texture,seed.Id,0);
            var read=(delegate* unmanaged<uint,void>)gl.Get("ReadBuffer");
            read(Color);
            var copy=(delegate* unmanaged<uint,int,int,int,int,int,int,int,void>)gl.Get("CopyTexSubImage2D");
            // A pinned sheet can miss hundreds of disjoint row changes.
            // One contiguous device copy avoids a driver stall per island.
            // Unchanged rows inside the span are identical in both sheets.
            int first=0,last=initialized;
            while(first<last && first<existing && !newer(first,epoch))first++;
            while(last>first && last<=existing && !newer(last-1,epoch))last--;
            if(last>first)copy(Texture,0,0,first,0,first,width,last-first);
            read(0);
            attach(Framebuffer,Color,Texture,0,0);
        }
        if(grow)DiscardImage(seed!);
        return initialized;
    }
    void UploadSheet(ProbeSolids map,SurfaceSheet sheet)
    {
        if(sheet.Revision==geometryRevision)return;
        sheet.Count=map.Count;sheet.Ceiling=map.Ceiling;sheet.Region=map.Region;
        sheet.Bottom=map.Bottom;sheet.Top=map.Top;
        bool paged=map.Sparse && map.Count>=524288;
        bool same=sheet.Source!=null && sheet.Source.TryGetTarget(out var old) && old==map;
        bool full=!same || sheet.Epoch<map.Layout;
        SurfaceSheet? seed=null;
        if(full)sheet.Source=new(map);
        int prior=sheet.Epoch;
        // A returning sheet has its own row epochs. Replay its changed runs
        // directly instead of copying a long span between GPU frames.
        if(paged && full && pinned!=null && pinned!=sheet && pinned.Epoch>=map.Layout &&
            pinned.Source!=null && pinned.Source.TryGetTarget(out var source) && source==map)
        {
            seed=pinned;
            sheet.Epoch=pinned.Epoch;
        }
        int cells=seed?.CellRows??(full?0:sheet.CellRows);
        int paint=seed?.PaintRows??(full?0:sheet.PaintRows);
        var send=(delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D");
        // Stream dirty runs in chunks so a small edit never synchronizes the
        // CPU against the driver's copy of the entire surface atlas.
        void Transfer(int first,int end,int w,uint format,int stride,void* start)
        {
            if(!paged && (map.Ceiling<=0 || full))send(Texture,0,0,first,w,end-first,format,Float,start);
            else
            {
                if(staging==0){uint id;generate(1,&id);staging=id;}
                bind(UnpackBuffer,staging);
                try
                {
                    int step=(paged?4<<20:256<<10)/stride;
                    for(int y=first;y<end;y+=step)
                    {
                        int n=Math.Min(end-y,step);
                        stagingPeak=Math.Max(stagingPeak,n*stride);
                        upload(UnpackBuffer,n*stride,(byte*)start+(y-first)*stride,0x88E0);
                        send(Texture,0,0,y,w,n,format,Float,null);
                    }
                }
                finally {bind(UnpackBuffer,0);}
            }
            SurfaceTransferBytes+=(long)stride*(end-first);
        }
        var solids=sheet.Solids;
        Unit(0);
        int h=map.GridRows;
        cells=SheetRows(solids,ProbeSolids.Width,Capacity(h,solids.H,paged?64:8,paged,same),cells,seed?.Solids,
            full?0:sheet.CellRows,prior,map.NewerRow);
        fixed(float* src=map.Cells)
        {
            for(int row=0;row<h;)
            {
                if(row<cells && !map.NewerRow(row,sheet.Epoch)){row++;continue;}
                int first=row++;
                while(row<h && (row>=cells || map.NewerRow(row,sheet.Epoch)))row++;
                Transfer(first,row,solids.W,0x1903,4*solids.W,src+first*solids.W);
            }
        }
        // A row reserves paint, two orientations and every light channel.
        // Small scenes do not need outdoor streaming headroom in all of them.
        int rows=Capacity(map.Rows,sheet.Paint.H,paged?16:4,paged,same);
        // When a solve alternates sheets, reuse the larger allocation on
        // this map. Never oscillate the shared direct and incident buffers.
        if(same)rows=Math.Max(rows,baseSites.H);
        if(pinned!=null)rows=Math.Max(rows,pinned.Paint.H);
        paint=SheetRows(sheet.Paint,4*ProbeSolids.Row,rows,paint,seed?.Paint,
            full?0:sheet.PaintRows,prior,map.NewerPaint);
        fixed(Vector4* src=map.PaintData)
        {
            for(int row=0;row<map.Rows;)
            {
                if(row<paint && !map.NewerPaint(row,sheet.Epoch)){row++;continue;}
                int first=row++;
                while(row<map.Rows && (row>=paint || map.NewerPaint(row,sheet.Epoch)))row++;
                Transfer(first,row,sheet.Paint.W,RGBA,16*sheet.Paint.W,src+first*sheet.Paint.W);
            }
        }
        Allocate(baseSites,2*ProbeSolids.Row,rows,false);
        Allocate(directSites,2*ProbeSolids.Row,rows,false);
        // Camera expansion can grow the atlas during a staggered return.
        // Preserve both sides of that return. Re-evaluating millions of
        // unchanged visibility links here stalls a single walking frame.
        if(paged && incomingSites.H>0 && rows>incomingSites.H &&
            gatheredHeight==incomingSites.H && gatheredLayout==map.Layout &&
            gatheredSource!=null && gatheredSource.TryGetTarget(out var sourceMap) && sourceMap==map)
        {
            void Grow(Image buffer)=>SheetRows(buffer,2*ProbeSolids.Row,rows,
                buffer.H,null,0,0,map.NewerPaint);
            Grow(incomingSites);
            if(receiveRow>0 || returnFramesLeft>0)Grow(nextIncoming);
            gatheredHeight=rows;
        }
        else Allocate(incomingSites,2*ProbeSolids.Row,rows,false);
        Allocate(sheet.Light,2*ProbeSolids.Row,rows,false);
        sheet.CellRows=h;sheet.PaintRows=map.Rows;
        sheet.Epoch=map.Epoch;
        sheet.Revision=geometryRevision;
        // Seed both versions while building a large world. On the first
        // moving frame the back sheet only needs changes since this epoch.
        if(!compactSheets && paged && full && sheet==primary && pinned==null && GridBudget>(1536L<<20) &&
            VolumeBytes+2L*(4L*solids.W*solids.H+16L*sheet.Paint.W*rows+8L*sheet.Light.W*rows)<GridBudget)
        {
            SheetRows(secondary.Solids,solids.W,solids.H,h,solids,0,0,map.NewerRow);
            SheetRows(secondary.Paint,sheet.Paint.W,rows,map.Rows,sheet.Paint,0,0,map.NewerPaint);
            Allocate(secondary.Light,sheet.Light.W,rows,false);
            Allocate(nextIncoming,sheet.Light.W,rows,false);
            secondary.Source=new(map);secondary.Epoch=map.Epoch;secondary.Revision=-1;
            secondary.CellRows=h;secondary.PaintRows=map.Rows;
        }
        MeasureVolume();
    }

    void BindSheet(SurfaceSheet sheet)
    {
        V4("activeRect",sheet.Region.Bounds);
        triple(V("siteInfo"),sheet.Ceiling,sheet.Bottom,sheet.Top);
        four(V("sourceSize"),geometry.W,geometry.H,sheet.Solids.W,sheet.Solids.H);
        triple(V("liveSize"),sheet.Light.W,sheet.Light.H,sheet.Count);
        VolumeBind(1,sheet.Paint);VolumeBind(0,sheet.Solids);VolumeBind(4,sheet.Light);
    }

    // The shape is sampled on the real mounted panel, in the same units as
    // its visible texels. Static visibility survives changes to the cursor,
    // sunlight, camera or the incoming field.
    bool hasScatterDepth,hasGel;
    readonly Image gelSites=new(){Half=true};
    int panelRevision=-1;
    // A completed result can be reused even when the geometric cache
    // does not fit or shadows were disabled.
    (ProbeSolids Owner,int Props,int Layout,bool Shutters) panelResult;
    bool panelRelief,panelShadows;
    int gatheredCycle=-1,gatheredLayout=-1,gatheredHeight=-1,gatheredEpoch;
    WeakReference<ProbeSolids>? gatheredSource;
    // A flickering fireplace changes the direct-light sum, but none of the
    // visibility rays to the ceiling. Compare the active emitters in draw
    // order, including additions/removals at the edge of a room.
    internal static bool SamePanels(List<Emitter> prior,List<Emitter> next)
    {
        int i=0;
        foreach(var panel in next)
        {
            if(!panel.Ceiling)continue;
            while(i<prior.Count && !prior[i].Ceiling)i++;
            if(i==prior.Count || prior[i++]!=panel)return false;
        }
        while(i<prior.Count)if(prior[i++].Ceiling)return false;
        return true;
    }

    bool LightPanels(GpuFrame data,SurfaceSheet sheet,bool local,ProbeSolids map)
    {
        if(!data.Fixtures.Any(e=>e.Ceiling))return false;
        var key=(map,map.PanelProps,map.Layout,data.Shadows && data.Sky.Shutters);
        bool compatible=!AuditFullPanels && panelResult==key &&
            panelRelief==data.Settings.NormalMaps && panelShadows==data.Shadows &&
            areaSites.H==sheet.Light.H && SamePanels(previousFixtures,data.Fixtures);
        if(compatible && panelRevision==sheet.Revision)return true;
        bool partial=compatible && local && panelRevision==sheet.Revision-1;
        // Include one voxel on each side for cell traversal and receiver bias.
        partial&=map.PanelMin.X<=map.PanelMax.X;
        panelRelief=data.Settings.NormalMaps;panelShadows=data.Shadows;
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
        Allocate(areaDirections,sheet.Light.W,sheet.Light.H,false);
        int samples=room.Frame.World.CeilingRooms.Any(r=>r.ManualSize>0)?48:Math.Clamp(48/(lamp.Grid*lamp.Grid),8,48);
        four(V("panelInfo"),sources.Length,room.PanelHeight,(int)lamp.Shape,samples);
        bool masked=PreparePanelMasks(data,map,sheet.Light.W,sources,samples);
        V3("panelMin",partial?map.PanelMin-new Vector3(2):Vector3.One);
        V3("panelMax",partial?map.PanelMax+new Vector3(2):Vector3.Zero);
        var color=lamp.Color*(MountedPanel.ReferenceFlux*lamp.Power*.01f*CeilingPanel.Gain(data.Sky)/MathF.PI);
        V3("panelRGB",color);
        if(!masked || !DrawPanelJobs(map,sources,samples,room.PanelHeight,partial,color))
        {
            V3("rayLayout",default);
            number(V("stage"),8);
            DrawProbe(0,0,sheet.Light.W,map.Rows,-1,areaSites,areaDirections);
        }
        VolumeBind(6,null);VolumeBind(12,null);VolumeBind(13,null);VolumeBind(14,null);
        // Re-render the very same sheet for the test. Toggling shadows
        // first rebuilds the sheet and can permute the lamp and body slots.
        if(AuditPanelSides!=null && masked)
        {
            var flux=new Image{Half=true};
            var directions=new Image{Half=true};
            try
            {
                int w=areaSites.W,h=map.Rows;
                AuditPanelSides(map,ReadLight(areaSites,w,h),ReadLight(areaDirections,w,h));
                number(V("stage"),8);
                V3("rayLayout",default);V3("panelCache",default);
                V3("panelMin",Vector3.One);V3("panelMax",default);
                Unit(9);
                Allocate(flux,w,h,false);Allocate(directions,w,h,false);
                DrawProbe(0,0,w,h,-1,flux,directions);
                AuditPanelSides(map,ReadLight(flux,w,h),ReadLight(directions,w,h));
            }
            finally{DiscardImage(flux);DiscardImage(directions);}
        }
        panelResult=key;
        panelRevision=AuditFullPanels?-1:sheet.Revision;
        return true;
    }

    // Directional reception on the outdoor atlas can take longer than all
    // the other passes together. Build the next return in strips while
    // the last complete return stays visible. Back and front are swapped
    // only as a unit. New geometry must never read the retired pose's data.
    Image incomingSites=new(){Half=true},nextIncoming=new(){Half=true};
    // Interpolate two completed irradiance estimates at the same surface
    // address. Never retain screen-space pixels, or interpolate direct light.
    // Wait for the handoff before pinning the next transport snapshot.
    int ReturnFrames=>Math.Clamp(GridSteps/6,3,16);
    internal bool ReturnPending=>volumeReady && (gatheredCycle!=VolumeIterations || returnFramesLeft>0);
    int receiveRow,returnFramesLeft;
    ProbeRegion gatheredRegion;
    float PreviousReturn
    {
        get
        {
            float t=(float)returnFramesLeft/ReturnFrames;
            return t*t*(3-2*t);
        }
    }
    void BindReturn()
    {
        VolumeBind(6,returnFramesLeft>0?nextIncoming:null);
        triple(V("priorWeight"),PreviousReturn,0,0);
    }
    internal int ReceptionRow=>receiveRow;
    internal static int ReturnStage(bool changed,bool local)=>local?(changed?14:12):changed?13:0;
    const int ReceiveBatch=112;
    bool Receiving=>volumeReady && !analyticPlane && StartingSweep && gatheredCycle!=VolumeIterations &&
        contacts!=null && (nextIncoming.Id!=0 || GridBudget>(256L<<20));
    void Receive(ProbeSolids map,int w,int h,bool changed,bool stagger)
    {
        bool reset=changed || gatheredLayout!=map.Layout || gatheredHeight!=h ||
            gatheredSource==null || !gatheredSource.TryGetTarget(out var last) || last!=map;
        bool partial=stagger && !reset && gatheredCycle!=VolumeIterations;
        bool full=reset || (!partial && gatheredCycle!=VolumeIterations);
        if(reset)
        {
            gatheredSource=new(map);
            returnFramesLeft=0;
        }
        if(returnFramesLeft>0)returnFramesLeft--;
        // Each row has one union of pending work. If both sides of a
        // fade need the same fresh value, one fragment writes both targets.
        bool[]? local=full?null:LocalSchedule(map);
        int paired=returnFramesLeft>0?map.Rows:partial?receiveRow:0;
        int Work(int row)=>full?9:ReturnStage(map.NewerPaint(row,gatheredEpoch),local?[row]==true);
        V4("retainReturn",full?default:gatheredRegion.Bounds);
        number(V("lastGather"),gatheredEpoch);
        if(full || partial && receiveRow==0)linkWriting=linkActive;
        runs.Clear();
        for(int row=0;row<map.Rows;)
        {
            int mode=Work(row);
            if(mode==0){row++;continue;}
            int first=row++,limit=first<paired?paired:map.Rows;
            while(row<limit && Work(row)==mode)row++;
            if(full)
            {
                number(V("stage"),mode);
                DrawProbe(0,first,w,row-first,-1,incomingSites,linkActive?linkWrite:null);
            }
            else runs.Add(new(first,row-first,mode));
        }
        if(PaceVolume && patches!=null && runs.Count!=0)
        {
            int sites=ScheduledSites(map);
            BeginPlaneTime(LocalGather,sites);
            GatherRuns(map,paired);
            EndPlaneTime();
            localCharge=siteCost*sites;
        }
        else GatherRuns(map,paired);
        map.FinishReturns();
        pendingBlock=null;
        gatheredRegion=map.Region;
        gatheredEpoch=map.Epoch;gatheredLayout=map.Layout;gatheredHeight=h;
        if(partial)
        {
            number(V("stage"),9);
            V4("retainReturn",default);
            if(receiveRow==0)
            {
                Unit(9);
                Allocate(nextIncoming,w,h,false);
                MeasureVolume();
            }
            // The wider spacing of a coarse outdoor grid makes each
            // visibility link longer. Bound this work independently of
            // the local return so motion stays responsive during a sweep.
            int rows=patches!=null && map.Rows>512?16:48;
            if(PaceVolume)rows=roomReturn?TraceRows(2*rows,0,gatherCost,GlobalBudget):
                ReturnRows(rows,gatherCost,GlobalBudget);
            int end=PaceVolume?Math.Min(receiveRow+rows,map.Rows):
                map.Rows<=512?map.Rows:Math.Min(receiveRow+ReceiveBatch,map.Rows);
            if(PaceVolume && !roomReturn && patches!=null && gatherCost>0)
            {
                int normal=Math.Min(map.Rows-receiveRow,ReturnRows(map.Rows>512?16:48,gatherCost,sliceBudget));
                deferredMs=Debt(deferredMs,normal,end-receiveRow,gatherCost);
            }
            if(end>receiveRow)
            {
                if(PaceVolume)BeginPlaneTime(-1,end-receiveRow);
                DrawProbe(0,receiveRow,w,end-receiveRow,-1,nextIncoming,linkActive?linkWrite:null);
                if(PaceVolume)EndPlaneTime();
                if(AuditLinks!=null)VerifyLinks(w,receiveRow,end-receiveRow);
            }
            receiveRow=end;
            if(receiveRow<map.Rows)return;
            (incomingSites,nextIncoming)=(nextIncoming,incomingSites);
            returnFramesLeft=ReturnFrames-1;
        }
        if(full || partial)PublishLinks();
        gatheredCycle=VolumeIterations;
        receiveRow=0;
    }

    // Opt-in parity checks redraw only the same frozen frame. Read back in
    // strips to avoid creating a second full-size CPU atlas for the test.
    internal Action<string,int,Vector4[],Vector4[]>? AuditSurfaceReuse {get;set;}
    void CheckReuse(string pass,Image target,int rows,Action<int,int> redraw)
    {
        if(AuditSurfaceReuse is not {} inspect)return;
        for(int y=0;y<rows;y+=96)
        {
            int h=Math.Min(96,rows-y);
            var cached=ReadLight(target,target.W,h,y);
            redraw(y,h);
            inspect(pass,y,cached,ReadLight(target,target.W,h,y));
        }
    }

    void LightSurfaces(GpuFrame data,ProbeRegion region,Inputs inputs,bool stagger)
    {
        var start=System.Diagnostics.Stopwatch.GetTimestamp();
        bool fresh=contacts==null || contacts.Region!=region;
        if(fresh)contacts!.Move(data.Landscape,region);
        var map=contacts!;
        if(GridBudget>(1536L<<20) && data.ProbeView!=null && !data.Preview)
            map.Prefetch(data.Landscape,lookAhead);
        double Clock()=>(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        RegionMs=Clock();
        bool moved=map.Update(data);
        PoseMs=Clock()-RegionMs;
        if(moved || fresh)geometryRevision++;
        if((!StartingSweep || analyticPlane) && !fresh && !moved && current!=null && inputs==lastInputs && !surfaceDirty && patches==null)return;
        if(StartingSweep)pinned=null;
        var sheet=current==null || current==pinned ? (pinned==primary?secondary:primary) : current;
        bool directChanged=fresh || moved || current==null || inputs!=lastInputs;
        bool continued=sheet==current && !ReturnPending;
        bool local=moved && !fresh && current!=null && map.PoseOnly && map.ChangedMin.X<=map.ChangedMax.X;
        bool localSun=!fresh && current!=null && (!moved || local) &&
            inputs==(lastInputs with {Bodies=inputs.Bodies,ShadowPasses=inputs.ShadowPasses,
                Cursor=inputs.Cursor,Source=inputs.Source,CursorSize=inputs.CursorSize,CursorGain=inputs.CursorGain,
                Lamps=inputs.Lamps}) &&
            (moved || inputs.Bodies==lastInputs.Bodies && (inputs.ShadowPasses==lastInputs.ShadowPasses ||
             inputs.Cursor!=lastInputs.Cursor || inputs.Source!=lastInputs.Source || inputs.Lamps!=lastInputs.Lamps)) &&
            data.Moving.Length==data.WindowActors.Length;
        current=sheet;
        int before=baseSites.H;
        try {UploadSheet(map,sheet);}
        catch(TextureMemoryException) when(!compactSheets && map.Sparse)
        {
            // Retry once without speculative storage. A pinned solve cannot
            // outlive its sheets. Retain the CPU contacts, including poses,
            // and restart from a complete snapshot at the selected quality.
            compactSheets=true;
            foreach(var version in new[]{primary,secondary})
            {
                DiscardImage(version.Paint);DiscardImage(version.Solids);DiscardImage(version.Light);
                version.Source=null;version.Revision=-1;version.Epoch=0;
            }
            foreach(var target in new[]{baseSites,directSites,incomingSites,nextIncoming})
                DiscardImage(target);
            ResetGrid();
            linkReady=false;panelRevision=-1;
            MeasureVolume();
            throw new RetrySurfaceUpload();
        }
        directChanged|=baseSites.H!=before;
        TransferMs=Clock()-RegionMs-PoseMs;
        localSun&=baseSites.H==before && !hasGel && !spectral;
        Vector3 lo=Vector3.One,hi=Vector3.Zero;
        if(directChanged)
        {
            use(probeProgram);
            BindSenders(data,true);
            Unit(11);bindTexture(Texture,sheet.Paint.Id);
            triple(P("frontSize"),sheet.Paint.W,sheet.Paint.H,map.Count);
            hasGel=reflectors.Count>0 && data.Settings.IndirectPercent>0;
            if(hasGel)
            {
                Unit(9);bindTexture(Texture,overheadValid?overhead.Depth.Id:field.Id);
                Unit(10);bindTexture(Texture,hasScatterDepth?scatterDepth.Depth.Id:field.Id);
                Unit(6);Allocate(gelSites,baseSites.W,baseSites.H,false);
                four(P("gel"),overheadValid && data.Shadows?HalfDepth*2:0,
                    hasScatterDepth?HalfDepth*2:0,data.World!.W,data.World.H);
                MeasureVolume();
            }
            else four(P("gel"),0,0,0,0);
            spectral=sunPose.Tinted && data.Sky.Beam!=Vector3.Zero;
            if(spectral)
            {
                Unit(6);Allocate(sunFilter,baseSites.W,baseSites.H,false);
                MeasureVolume();
            }
            else if(sunFilter.Id!=0){DiscardImage(sunFilter);MeasureVolume();}
            int lights=localSun && !hasGel && !spectral?ChangedLights(data,inputs,moved,map):0;
            lastMovingSun=sunPose.Sun?.Views[0];
            bool partial=localSun && !hasGel && !spectral;
            if(partial && moved)
            {
                // The solar depth projection uses a world-anchored lattice.
                // Extrude the swept caster bounds down to the lowest receiver.
                var sun=data.Sky.Direction;
                float dz=map.ChangedMax.Z-Lattice!.Low.Z+4;
                var delta=data.Shadows && data.Sky.Beam!=Vector3.Zero && sun.Z>.001f?
                    -sun*(dz*data.Scale.ZScale/sun.Z):Vector3.Zero;
                if(sun.Z>.001f || !data.Shadows || data.Sky.Beam==Vector3.Zero)
                {
                    float padding=4+4/Math.Max(.01f,sun.Z);
                    lo=map.ChangedMin+Vector3.Min(delta,Vector3.Zero)-new Vector3(padding);
                    hi=map.ChangedMax+Vector3.Max(delta,Vector3.Zero)+new Vector3(padding);
                    lo.Z=Lattice.Low.Z-4;
                }
            }
            partial&=!moved || lo.X<=hi.X;
            // Separate old and new models in XY. The larger box still
            // bounds the outgoing pass and remains the single-caster path.
            bool separate=partial && moved && map.Swept.Count>1;
            SendLightChanges(map,partial?lights:-1,separate?data:null);
            triple(P("dirtyMin"),separate?float.MaxValue:lo.X,lo.Y,lo.Z);
            triple(P("dirtyMax"),hi.X,hi.Y,hi.Z);
            DrawProbe(0,0,baseSites.W,map.Rows,3,baseSites,hasGel?gelSites:spectral?sunFilter:null,
                hasGel && spectral?sunFilter:null);
            if(partial && AuditSurfaceReuse!=null)
            {
                number(P("dirtyCount"),-1);
                CheckReuse("direct",baseSites,map.Rows,(y,h)=>DrawProbe(0,y,baseSites.W,h,3,baseSites));
            }
            if(separate || lights>InlineLamps){Unit(15);bindTexture(Texture,finishes.Id);}
            if(partial)for(int i=0;i<lights;i++)
            {
                // Include the whole vertical extent in the outgoing return.
                var d=dirtyLamps[i];
                lo=Vector3.Min(lo,new(d.X-d.Z,d.Y-d.Z,-1e8f));
                hi=Vector3.Max(hi,new(d.X+d.Z,d.Y+d.Z,1e8f));
            }
        }
        use(volumeProgram);
        BindSheet(sheet);
        VolumeBind(2,volumePanes);VolumeBind(3,published);VolumeBind(10,outsideMap);
        number(V("reliefOn"),inputs.Relief?1:0);
        BindLocal();
        PrepareLinks(map,sheet.Light.W,sheet.Light.H,data.Sky.Shutters);
        var refreshed=pendingBlock;
        Receive(map,sheet.Light.W,sheet.Light.H,inputs.Indirect!=lastInputs.Indirect ||
            inputs.Relief!=lastInputs.Relief || inputs.Occlusion!=lastInputs.Occlusion,stagger);
        bool panels=LightPanels(data,sheet,local,map);
        if(directChanged)
        {
            previousFixtures.Clear();previousFixtures.AddRange(data.Fixtures);
            previousSlots.Clear();
            for(int i=0;i<sentLights.Count;i++)previousSlots.Add((sentLand[i],sentMoving[i],sentWeights[i]));
        }
        lastInputs=inputs;
        bool reuse=continued && !panels && !stagger && !ReturnPending && lo.X<=hi.X;
        if(reuse && refreshed is {} change && patches!=null)
        {
            // The swept sun shadow and the changed diffuse neighborhoods
            // share one publication. Keep all other surface values intact.
            void Include(LocalProbes.Key key)
            {
                var p=patches.Corner(key);
                lo=Vector3.Min(lo,p-patches.Pitch);
                hi=Vector3.Max(hi,p+9*patches.Pitch);
            }
            Include(change.Key);
            if(change.Removed is {} removed)Include(removed);
        }
        V3("exchangeMin",reuse?lo:Vector3.One);
        V3("exchangeMax",reuse?hi:Vector3.Zero);
        number(V("panelActive"),panels?1:0);
        number(V("hasGel"),hasGel?1:0);
        VolumeBind(15,hasGel?gelSites:null);
        VolumeBind(11,panels?areaSites:field);
        VolumeBind(4,baseSites);
        VolumeBind(12,incomingSites);
        BindReturn();
        number(V("stage"),6);
        DrawProbe(0,0,sheet.Light.W,map.Rows,-1,sheet.Light,directSites);
        if(reuse && AuditSurfaceReuse!=null)
        {
            V3("exchangeMin",Vector3.One);V3("exchangeMax",Vector3.Zero);
            CheckReuse("outgoing",sheet.Light,map.Rows,(y,h)=>DrawProbe(0,y,sheet.Light.W,h,-1,sheet.Light,directSites));
        }
        VolumeBind(15,null);VolumeBind(6,null);
        VolumeBind(4,sheet.Light);
        if(StartingSweep && !stagger){pinned=sheet;solving=region;}
        if(volumeWarm<11 || Watching is LightImage.Grid or LightImage.Sites)Refine(data,map);
        surfaceDirty=false;
        SurfaceGeneration++;
        SurfaceBuildMs=Clock();
    }

    // Opt-in receipt for hardware comparisons. A readback stalls the GPU,
    // so the live view never enables this per frame.
    internal Action<ProbeSolids,Vector4[],Vector4[]>? AuditPanelSides {get;set;}
    internal bool AuditCamera {get;set;}
    internal Vector4[]? CameraAudit {get;private set;}
    internal Vector4[]? ProjectedAudit {get;private set;}
    internal int CameraHits {get;private set;}
    internal int CameraTotal {get;private set;}
    internal int BodyHits {get;private set;}
    internal int BodyTotal {get;private set;}
    void ProjectSites(GpuFrame data)
    {
        if(current==null || (int)Inspect>(int)LightInspection.Send || data.InspectOcclusion)return;
        use(volumeProgram);
        BindSheet(current);
        VolumeBind(11,field);
        Unit(9);
        Allocate(cameraSites,data.Width,data.Rows,false);
        // Direct and reflected are independent linear terms. Both views
        // use the very same physical side and material as the lit camera.
        VolumeBind(12,Inspect==LightInspection.Bounce?incomingSites:directSites);
        VolumeBind(13,areaSites);VolumeBind(14,areaDirections);
        four(V("cameraSize"),data.Width,data.Rows,Receiver.Texels,(int)Inspect);
        VolumeBind(15,hasGel?gelSites:null);
        BindReturn();
        V3("cameraEye",data.Eye);
        // The sender has already filtered the solar disk against both
        // shadow maps and the window. The eye must reuse that exact result.
        V3("incidentSun",data.Sky.Beam);
        V4("incidentDirection",new(data.Sky.Direction,spectral?1f:0f));
        VolumeBind(5,spectral?sunFilter:baseSites);
        VolumeDraw(7,data.Width,data.Rows,cameraSites);
        VolumeBind(6,null);
        cameraReady=true;
        VolumeBind(13,null);VolumeBind(14,null);VolumeBind(15,null);
        if(AuditCamera)
        {
            ProjectedAudit=ReadLight(cameraSites,cameraSites.W,cameraSites.H);
            CameraAudit=ProjectedAudit;
            if(Inspect==LightInspection.Combined && (data.Fixtures.Any(e=>e.Ceiling) || data.Sky.Beam!=Vector3.Zero))
            {
                // Audit the exact outgoing term as well as the view-dependent
                // result, leaving the live camera buffer untouched.
                var diffuse=new Image();
                try
                {
                    Unit(9);Allocate(diffuse,data.Width,data.Rows,false);
                    four(V("cameraSize"),data.Width,data.Rows,Receiver.Texels,(int)LightInspection.Send);
                    VolumeDraw(7,data.Width,data.Rows,diffuse);
                    CameraAudit=ReadLight(diffuse,cameraSites.W,cameraSites.H);
                }
                finally {DiscardImage(diffuse);}
            }
            int matching=0,moving=0,total=0,live=0;
            for(int i=0;i<data.Height*data.Width;i++)
            {
                float kind=data.Data[data.Address(i)].Position.W;
                if(!ReceiverTag.SendsLight(kind))continue;
                if(ReceiverTag.Moving(kind))live++;
                total++;
                if(CameraAudit[i].W==0)continue;
                if(ReceiverTag.Moving(kind))moving++;
                matching++;
            }
            CameraHits=matching;CameraTotal=total;
            BodyHits=moving;BodyTotal=live;
            AuditCamera=false;
        }
        MeasureVolume();
    }
}
