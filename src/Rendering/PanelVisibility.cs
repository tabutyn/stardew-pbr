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
    // An entry is visibility to at most 48 positions on one emitter.
    // It never contains brightness, pigment, a reflected value or a pose.
    // Each panel owns one band, indexed by both sides of every static site.
    readonly Image panelMasks=new(){Pair=true}; // RG32F, 24 integer bits each
    // Live receivers have no stationary mask. One fragment per ray
    // keeps the long, irregular walks parallel. One visibility bit is shared
    // by the two sides of a surface (only one can face a given point).
    readonly Image panelRays=new(){Scalar=true,Binary=true},rayIndex=new();
    Vector4[] rayJobs=Array.Empty<Vector4>();
    (Vector3 Low,Vector3 High)[] batches=Array.Empty<(Vector3,Vector3)>();
    ProbeSolids? batchOwner;
    int batchLayout;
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
        int groups=(map.Ceiling+PanelBatch-1)/PanelBatch;
        if(batchOwner!=map || batchLayout!=map.Layout)
        {
            batches=new (Vector3,Vector3)[groups];
            for(int g=0;g<groups;g++)
            {
                var low=new Vector3(float.PositiveInfinity);
                var high=new Vector3(float.NegativeInfinity);
                for(int i=g*PanelBatch;i<Math.Min(map.Ceiling,(g+1)*PanelBatch);i++)
                {
                    var p=map.PaintData[i*4];
                    var v=new Vector3(p.X,p.Y,p.Z);
                    low=Vector3.Min(low,v);high=Vector3.Max(high,v);
                }
                batches[g]=(low,high);
            }
            batchOwner=map;batchLayout=map.Layout;
        }
        int entries=groups*lights.Length;
        int height=(entries+1023)/1024;
        if(rayJobs.Length<height*1024)Array.Resize(ref rayJobs,height*1024);
        int jobs=0;
        var from=map.PanelMin-new Vector3(2.01f);
        var to=map.PanelMax+new Vector3(2.01f);
        for(int g=0;g<groups;g++)
        {
            var (low,high)=batches[g];
            for(int k=0;k<lights.Length;k++)rayJobs[k*groups+g].X=-1;
            if(partial)
            {
                bool affected=false;
                foreach(var source in lights)
                    if(Overlap(low,high,source,z,from,to)){affected=true;break;}
                if(!affected)continue;
            }
            for(int k=0;k<lights.Length;k++)
            for(int b=0;b<count;b+=2)
            {
                if(!Overlap(low,high,lights[k],z,panelBoxes[b],panelBoxes[b+1]))continue;
                if(jobs>=limit)return -1;
                int index=k*groups+g;
                rayJobs[index].X=jobs;
                rayJobs[jobs++].Y=index;
                break;
            }
        }
        Unit(14);Texels(rayIndex,1024,height,rayJobs);
        return jobs;
    }
    readonly Vector3[] panelBoxes=new Vector3[16];
    readonly record struct PanelKey(Vector4 Source,float Height,CeilingShape Shape,int Samples);
    PanelKey[] panelKeys=Array.Empty<PanelKey>();
    ProbeSolids? panelOwner;
    int panelLayout,panelProps,furnitureEnd;
    bool panelShutters,panelNormals;
    internal int PanelBakes {get;private set;}
    internal bool AuditFullPanels {get;set;}

    void ReleasePanelMasks()
    {
        DiscardImage(panelMasks);
        DiscardImage(panelRays);
        DiscardImage(rayIndex);
        batchOwner=null;
        panelOwner=null;
        panelKeys=Array.Empty<PanelKey>();
    }

    void TracePanelRays(ProbeSolids map,Vector4[] lights,int samples,float z,bool partial)
    {
        V3("rayLayout",default);
        VolumeBind(13,null);VolumeBind(14,null);
        if(panelOwner!=map || AuditFullPanels || map.Count<=map.FixedCount || map.PanelCasters(panelBoxes)==0)return;
        int width=PanelBatch*samples;
        int rows=((map.Count-map.FixedCount+PanelBatch-1)/PanelBatch)*lights.Length;
        int limit=(int)Math.Min(TextureLimit,Math.Min(64L<<20,GridBudget/8)/(width*panelRays.PixelBytes));
        if(rows>limit || width>TextureLimit)return;
        int jobs=SchedulePanelRays(map,lights,z,map.PanelCasters(panelBoxes),limit-rows,partial);
        triple(V("jobLayout"),jobs,(map.Ceiling+PanelBatch-1)/PanelBatch,rayIndex.H);
        rows+=Math.Max(0,jobs);
        if(panelRays.W!=width || panelRays.H<rows)
        {
            Unit(9);
            try{Allocate(panelRays,width,Math.Min(limit,((rows+63)/64)*64),false);}
            catch(InvalidOperationException){DiscardImage(panelRays);MeasureVolume();return;}
            MeasureVolume();
        }
        triple(V("rayLayout"),map.FixedCount,width,panelRays.H);
        number(V("stage"),-2);
        DrawProbe(0,0,width,rows,-1,panelRays);
        VolumeBind(13,panelRays);
    }

    bool PreparePanelMasks(GpuFrame data,ProbeSolids map,int width,Vector4[] sources,int samples)
    {
        V3("panelCache",default);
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
        int h=(int)height;
        bool resize=panelMasks.W!=width || panelMasks.H!=h;
        if(resize)
        {
            ReleasePanelMasks();
            MeasureVolume();
            UpdateBudget();
            long cost=(long)panelMasks.PixelBytes*width*h;
            if(cost>Math.Min(256L<<20,GridBudget/2))return false;
            Unit(9);
            try{Allocate(panelMasks,width,h,false);}
            catch(InvalidOperationException){ReleasePanelMasks();return false;}
            MeasureVolume();
        }
        bool rebuild=resize || panelOwner!=map || panelLayout!=map.Layout || panelProps!=map.PanelProps ||
            panelShutters!=data.Sky.Shutters || panelNormals!=data.Settings.NormalMaps ||
            panelKeys.Length!=sources.Length;
        if(panelKeys.Length!=sources.Length)panelKeys=new PanelKey[sources.Length];
        var lamp=data.Settings.Ceiling;
        float z=data.World!.PanelHeight;
        // Unit 6 holds the previous return only during the exchange.
        VolumeBind(6,null);
        for(int k=0;k<sources.Length;k++)
        {
            var key=new PanelKey(sources[k],z,lamp.Shape,samples);
            if(!rebuild && panelKeys[k]==key)continue;
            triple(V("panelCache"),map.FixedCount,rows,k);
            number(V("stage"),-1);
            DrawProbe(0,k*rows,width,rows,-1,panelMasks);
            panelKeys[k]=key;
            PanelBakes++;
        }
        panelOwner=map;panelLayout=map.Layout;panelProps=map.PanelProps;
        panelShutters=data.Sky.Shutters;panelNormals=data.Settings.NormalMaps;
        int count=map.PanelCasters(panelBoxes);
        if(count>0)fixed(Vector3* p=panelBoxes)
            ((delegate* unmanaged<int,int,float*,void>)gl.Get("Uniform3fv"))(V("panelBoxes[0]"),count,(float*)p);
        triple(V("panelCache"),map.Ceiling,rows,count);
        VolumeBind(6,panelMasks);
        return true;
    }
}
