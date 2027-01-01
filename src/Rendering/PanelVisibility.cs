using System.Numerics;

namespace StardewPBR;

internal sealed partial class ProbeSolids
{
    // These are the very same texels traced by the volume walker. Lamp
    // paint is at the endpoint and does not cast a shadow on itself.
    internal int LastFurnitureSite()
    {
        int last=0;
        foreach(var group in resident.Values)
            if(group.Id< -1)
                foreach(var hit in group.Hits)last=Math.Max(last,hit.Site);
        return last;
    }

    // The solid sheet already names every 8^3 brick. Within it, flag the
    // eight 4^3 children which contain moving geometry. Use the actual
    // raster addresses so contacts on an integer boundary stay in their
    // correct cell. Reused pages, empty pages and stacked hits are legal.
    internal int PanelDirectory(ref Vector2[] directory,ref int[] children)
    {
        if(!Sparse)return 0;
        int count=BX*BY*((Z+7)/8);
        if(count>1024*1024)return 0;
        int rows=(count+1023)/1024;
        if(directory.Length<rows*1024)Array.Resize(ref directory,rows*1024);
        if(children.Length<used/512)Array.Resize(ref children,used/512);
        Array.Clear(children,0,used/512);
        foreach(var group in resident.Values)
        {
            if(group.Id<0)continue;
            foreach(var hit in group.Hits)
            {
                int i=hit.Cell;
                int child=((i>>2)&1)|((i>>4)&2)|((i>>6)&4);
                children[i>>9]|=1<<child;
            }
        }
        for(int i=0;i<count;i++)
        {
            int page=(int)Cells[i];
            directory[i]=new(page,children[page]);
        }
        return rows;
    }

    internal int PanelCasters(Vector3[] boxes)
    {
        int count=0;
        foreach(var group in resident.Values)
        {
            if(group.Hits.Count==0 || group.Id<0)continue;
            var lo=group.Low-new Vector3(2);
            var hi=group.High+new Vector3(2);
            if(count==boxes.Length)
            {
                boxes[count-2]=Vector3.Min(boxes[count-2],lo);
                boxes[count-1]=Vector3.Max(boxes[count-1],hi);
                continue;
            }
            boxes[count++]=lo;
            boxes[count++]=hi;
        }
        return count;
    }
}

internal sealed unsafe partial class ShadowDevice
{
    // One immutable band per emitter, indexed by both sides of each
    // stationary surface. Visibility occupies two 24-bit words. The rest
    // stores unscaled geometric weight, visible energy and its first
    // angular moment. Color, power, reflectance and bounce stay live.
    readonly Image panelMasks=new(),panelMoments=new();
    // Live receivers have no stationary mask. One fragment per ray
    // keeps the long, irregular walks parallel. One visibility bit is shared
    // by the two sides of a surface (only one can face a given point).
    readonly Image panelRays=new(){Scalar=true,Binary=true},rayIndex=new();
    readonly Image actorDirectory=new(){Pair=true};
    Vector2[] actorPages=Array.Empty<Vector2>();
    int[] actorChildren=Array.Empty<int>();
    void BindActorPages(ProbeSolids map)
    {
        int rows=map.PanelDirectory(ref actorPages,ref actorChildren);
        number(QP("actorRows"),rows);
        if(rows==0)return;
        Unit(15);
        bool resize=actorDirectory.H!=rows;
        try{Allocate(actorDirectory,1024,rows,false);}
        catch(InvalidOperationException)
        {
            // Directory is optional. Traverse the ordinary solid pages.
            DiscardImage(actorDirectory);MeasureVolume();
            number(QP("actorRows"),0);
            return;
        }
        if(resize)MeasureVolume();
        fixed(Vector2* src=actorPages)
            ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                (Texture,0,0,0,1024,rows,0x8227,Float,src);
    }

    Vector4[] rayJobs=Array.Empty<Vector4>();
    (Vector3 Low,Vector3 High)[] batches=Array.Empty<(Vector3,Vector3)>();
    ProbeSolids? batchOwner;
    int batchLayout;
    float batchHeight;
    const int PanelBatch=32;
    // Sites retain their atlas addresses. Reject a whole run only when
    // even the cone from its enclosing box misses every moving caster.
    static bool Overlap(Vector3 low,Vector3 high,Vector4 panel,float z,Vector3 lo,Vector3 hi)
    {
        if(low.Z>hi.Z || z<=low.Z)return false;
        float a=high.Z>=lo.Z?0:(lo.Z-high.Z)/(z-high.Z);
        float b=Math.Min(1,(hi.Z-low.Z)/(z-low.Z));
        var l=new Vector2(low.X,low.Y);
        var h=new Vector2(high.X,high.Y);
        var dl=new Vector2(panel.X,panel.Y)-new Vector2(panel.Z*.5f)-l;
        var dh=new Vector2(panel.X,panel.Y)+new Vector2(panel.Z*.5f)-h;
        var near=l+Vector2.Min(a*dl,b*dl);
        var far=h+Vector2.Max(a*dh,b*dh);
        return near.X<=hi.X && far.X>=lo.X && near.Y<=hi.Y && far.Y>=lo.Y;
    }
    int SchedulePanelRays(ProbeSolids map,Vector4[] lights,float z,int count,int limit,bool partial)
    {
        int groups=(map.Count+PanelBatch-1)/PanelBatch;
        int fixedGroups=(map.Ceiling+PanelBatch-1)/PanelBatch;
        if(batchOwner!=map || batchLayout!=map.Layout || batchHeight!=z || fixedGroups!=batches.Length)
        {
            batches=new (Vector3,Vector3)[fixedGroups];
            for(int g=0;g<fixedGroups;g++)batches[g]=Bounds(g,map.Ceiling,out _);
            batchOwner=map;batchLayout=map.Layout;batchHeight=z;
        }
        // Keep the positions in the surface sheet stable. Only the shadow
        // work is compacted. A recycled pose slot can lie between two props.
        (Vector3,Vector3) Bounds(int group,int end,out bool live)
        {
            live=false;
            var low=new Vector3(float.PositiveInfinity);
            var high=new Vector3(float.NegativeInfinity);
            for(int i=group*PanelBatch;i<Math.Min(end,(group+1)*PanelBatch);i++)
            {
                var p=map.PaintData[i*4];
                if(p.W<=0 || p.W==3 || p.Z>=z)continue;
                var v=new Vector3(p.X,p.Y,p.Z);
                low=Vector3.Min(low,v);high=Vector3.Max(high,v);
                if(i>=map.FixedCount && map.PaintData[i*4+3].W>=-1)live=true;
            }
            return (low,high);
        }
        int entries=groups*lights.Length;
        if(entries>1<<24 || entries>TextureLimit*1024)return -1;
        int height=(entries+1023)/1024;
        if(rayJobs.Length<height*1024)Array.Resize(ref rayJobs,height*1024);
        int jobs=0;
        var from=map.PanelMin-new Vector3(2.01f);
        var to=map.PanelMax+new Vector3(2.01f);
        for(int g=0;g<groups;g++)
        {
            bool live=false;
            for(int k=0;k<lights.Length;k++)rayJobs[k*groups+g].X=-1;
            if(g>=fixedGroups && g<map.FixedCount/PanelBatch)continue;
            bool stationary=g<fixedGroups && (g+1)*PanelBatch<=map.FixedCount;
            var (low,high)=stationary?batches[g]:Bounds(g,map.Count,out live);
            if(low.X>high.X)continue;
            if(partial && !live)
            {
                bool affected=false;
                foreach(var source in lights)
                    if(Overlap(low,high,source,z,from,to)){affected=true;break;}
                if(!affected)continue;
            }
            for(int k=0;k<lights.Length;k++)
            for(int b=0;b<count;b+=2)
            {
                if(!live && !Overlap(low,high,lights[k],z,panelBoxes[b],panelBoxes[b+1]))continue;
                if(jobs>=limit)return -1;
                int index=k*groups+g;
                rayJobs[index].X=jobs;
                rayJobs[jobs++].Y=index;
                break;
            }
        }
        Unit(14);
        try{Texels(rayIndex,1024,height,rayJobs);}
        catch(InvalidOperationException){DiscardImage(rayIndex);MeasureVolume();return -1;}
        return jobs;
    }
    readonly Vector3[] panelBoxes=new Vector3[16];
    readonly record struct PanelKey(Vector4 Source,float Height,CeilingShape Shape,int Samples);
    PanelKey[] panelKeys=Array.Empty<PanelKey>();
    ProbeSolids? panelOwner;
    int panelLayout,panelProps,furnitureEnd,panelEpoch;
    bool panelShutters,panelNormals;
    internal int PanelBakes {get;private set;}
    internal int PanelRepairs {get;private set;}
    internal bool AuditFullPanels {get;set;}

    void ReleasePanelMasks()
    {
        DiscardImage(panelMasks);
        DiscardImage(panelMoments);
        DiscardImage(panelRays);
        DiscardImage(actorDirectory);
        DiscardImage(rayIndex);
        batchOwner=null;
        panelOwner=null;
        panelKeys=Array.Empty<PanelKey>();
    }

    bool DrawPanelJobs(ProbeSolids map,Vector4[] lights,int samples,float z,bool partial,Vector3 color,bool repair=false)
    {
        VolumeBind(13,null);VolumeBind(14,null);
        // Furniture edits also use parallel rays. The replacement mask
        // traces the entire stationary scene inside the changed cones.
        int count=repair?2:map.PanelCasters(panelBoxes);
        if(repair)
        {
            panelBoxes[0]=map.FurnitureMin-new Vector3(2.01f);
            panelBoxes[1]=map.FurnitureMax+new Vector3(2.01f);
        }
        if(panelOwner!=map || AuditFullPanels || count==0)return false;
        int width=PanelBatch*samples;
        int limit=(int)Math.Min(TextureLimit,Math.Min(64L<<20,GridBudget/8)/(width*panelRays.PixelBytes));
        if(width>TextureLimit)return false;
        int rows=SchedulePanelRays(map,lights,z,count,limit,partial);
        if(rows<=0)return false;
        if(panelRays.W!=width || panelRays.H<rows)
        {
            Unit(9);
            try{Allocate(panelRays,width,Math.Min(limit,((rows+63)/64)*64),false);}
            catch(InvalidOperationException){DiscardImage(panelRays);MeasureVolume();return false;}
            MeasureVolume();
        }
        // The ray pass runs millions of lanes. Compile the same traversal
        // as an any-hit query without carrying the material and cascade paths.
        use(queryProgram);
        try
        {
            var grid=Lattice!;
            var sheet=current!;
            if(!repair)BindActorPages(map);
            number(QP("reliefOn"),panelNormals?1:0);
            triple(QP("liveSize"),sheet.Light.W,sheet.Light.H,sheet.Count);
            triple(QP("siteInfo"),sheet.Ceiling,sheet.Bottom,sheet.Top);
            triple(QP("brick"),map.BX,map.BY,map.Sparse?1:0);
            triple(QP("low"),grid.Low.X,grid.Low.Y,grid.Low.Z);
            triple(QP("extent"),grid.Span.X,grid.Span.Y,grid.Span.Z);
            four(QP("sourceSize"),0,0,sheet.Solids.W,sheet.Solids.H);
            four(QP("cells"),map.X,map.Y,map.Z,1);
            four(QP("params"),grid.Scale,roomReturn?1:0,panelShutters?0:volumeWindows,0);
            four(QP("panelInfo"),lights.Length,z,(int)panelKeys[0].Shape,samples);
            triple(QP("jobLayout"),PanelBatch,(map.Count+PanelBatch-1)/PanelBatch,rayIndex.H);
            int fixedRows=(map.Ceiling+ProbeSolids.Row-1)/ProbeSolids.Row;
            triple(QP("roomRows"),fixedRows,Math.Max(0,map.FixedCount/ProbeSolids.Row-fixedRows),map.FixedCount);
            triple(QP("panelCache"),map.Ceiling,panelMasks.H/lights.Length,count);
            fixed(Vector3* p=panelBoxes)
                ((delegate* unmanaged<int,int,float*,void>)gl.Get("Uniform3fv"))(QP("panelBoxes[0]"),count,(float*)p);
            number(QP("stage"),repair?-3:-2);
            DrawProbe(0,0,width,rows,-1,panelRays);
            VolumeBind(15,null);
            VolumeBind(13,panelRays);
            if(repair)return true;
            number(QP("stage"),8);
            triple(QP("rayLayout"),map.FixedCount,width,panelRays.H);
            triple(QP("panelRGB"),color.X,color.Y,color.Z);
            var lo=partial?map.PanelMin-new Vector3(2):Vector3.One;
            var hi=partial?map.PanelMax+new Vector3(2):Vector3.Zero;
            triple(QP("panelMin"),lo.X,lo.Y,lo.Z);
            triple(QP("panelMax"),hi.X,hi.Y,hi.Z);
            DrawProbe(0,0,sheet.Light.W,map.Rows,-1,areaSites,areaDirections);
            return true;
        }
        finally{use(volumeProgram);}
    }

    bool PreparePanelMasks(GpuFrame data,ProbeSolids map,int width,Vector4[] sources,int samples)
    {
        V3("panelCache",default);V3("rayLayout",default);
        // Only enclosed rooms put all moving addresses after the static
        // ones. Changing the layout of a cropped room retires the bands.
        int rows=(map.Ceiling+ProbeSolids.Row-1)/ProbeSolids.Row;
        // Pack stationary furniture just after the room. Skip the dense
        // ceiling itself, which faces away from the emitting panels.
        if(panelOwner!=map || panelProps!=map.PanelProps || panelLayout!=map.Layout)
            furnitureEnd=map.LastFurnitureSite();
        int skip=Math.Max(0,map.FixedCount/ProbeSolids.Row-rows);
        triple(V("roomRows"),rows,skip,map.FixedCount);
        rows=Math.Max(rows,(furnitureEnd+ProbeSolids.Row-1)/ProbeSolids.Row-skip);
        long height=(long)rows*sources.Length;
        if(AuditFullPanels || !data.Shadows || map.Ceiling<=0 || height>TextureLimit)return false;
        // Leave space for a few more props. Keeping a stable stride lets
        // the GPU repair just the old and new shadow cones in-place.
        bool resize=panelMasks.W!=width || panelMasks.H<height || panelKeys.Length!=sources.Length;
        if(resize)
        {
            ReleasePanelMasks();
            MeasureVolume();
            UpdateBudget();
            long rowCost=(long)(panelMasks.PixelBytes+panelMoments.PixelBytes)*width*sources.Length;
            long capacity=Math.Min(TextureLimit/sources.Length,Math.Min(256L<<20,GridBudget/2)/rowCost);
            if(rows>capacity)return false;
            int h=(int)Math.Min(rows+12,capacity)*sources.Length;
            Unit(9);
            try{Allocate(panelMasks,width,h,false);Allocate(panelMoments,width,h,false);}
            catch(InvalidOperationException){ReleasePanelMasks();return false;}
            MeasureVolume();
        }
        rows=panelMasks.H/sources.Length;
        bool changed=panelProps!=map.PanelProps;
        bool rebuild=resize || panelOwner!=map || panelLayout!=map.Layout ||
            panelShutters!=data.Sky.Shutters || panelNormals!=data.Settings.NormalMaps ||
            panelKeys.Length!=sources.Length;
        if(panelKeys.Length!=sources.Length)panelKeys=new PanelKey[sources.Length];
        var lamp=data.Settings.Ceiling;
        float z=data.World!.PanelHeight;
        // Unit 6 holds the previous return only during the exchange.
        VolumeBind(6,null);VolumeBind(12,null);
        bool repair=changed && !rebuild && panelEpoch+1==map.Epoch && map.FurnitureMin.X<=map.FurnitureMax.X;
        for(int k=0;repair && k<sources.Length;k++)
            repair=panelKeys[k]==new PanelKey(sources[k],z,lamp.Shape,samples);
        if(repair && DrawPanelJobs(map,sources,samples,z,false,default,repair:true))
        {
            triple(V("jobLayout"),PanelBatch,(map.Count+PanelBatch-1)/PanelBatch,rayIndex.H);
            triple(V("rayLayout"),map.FixedCount,panelRays.W,panelRays.H);
        }
        for(int k=0;k<sources.Length;k++)
        {
            var key=new PanelKey(sources[k],z,lamp.Shape,samples);
            if(!rebuild && !changed && panelKeys[k]==key)continue;
            V3("panelMin",repair?map.FurnitureMin-new Vector3(2):Vector3.One);
            V3("panelMax",repair?map.FurnitureMax+new Vector3(2):Vector3.Zero);
            if(repair)PanelRepairs++;
            triple(V("panelCache"),map.FixedCount,rows,k);
            number(V("stage"),-1);
            DrawProbe(0,k*rows,width,rows,-1,panelMasks,panelMoments);
            panelKeys[k]=key;
            PanelBakes++;
        }
        panelOwner=map;panelLayout=map.Layout;panelProps=map.PanelProps;panelEpoch=map.Epoch;
        panelShutters=data.Sky.Shutters;panelNormals=data.Settings.NormalMaps;
        int count=map.PanelCasters(panelBoxes);
        if(count>0)fixed(Vector3* p=panelBoxes)
            ((delegate* unmanaged<int,int,float*,void>)gl.Get("Uniform3fv"))(V("panelBoxes[0]"),count,(float*)p);
        triple(V("panelCache"),map.Ceiling,rows,count);
        VolumeBind(6,panelMasks);VolumeBind(12,panelMoments);
        return true;
    }
}
