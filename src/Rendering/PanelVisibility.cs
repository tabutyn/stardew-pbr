using System.Numerics;

namespace StardewPBR;

internal sealed partial class ProbeSolids
{
    // These are the very same texels traced by the volume walker. Lamp
    // paint is at the endpoint and does not cast a shadow on itself.
    internal int PanelCasters(Vector3[] boxes)
    {
        int count=0;
        foreach(var group in resident.Values)
        {
            if(group.Hits.Count==0)continue;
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
    readonly Vector3[] panelBoxes=new Vector3[16];
    readonly record struct PanelKey(Vector4 Source,float Height,CeilingShape Shape,int Samples);
    PanelKey[] panelKeys=Array.Empty<PanelKey>();
    ProbeSolids? panelOwner;
    int panelLayout;
    bool panelShutters,panelNormals;
    internal int PanelBakes {get;private set;}
    internal bool AuditFullPanels {get;set;}

    void ReleasePanelMasks()
    {
        DiscardImage(panelMasks);
        panelOwner=null;
        panelKeys=Array.Empty<PanelKey>();
    }

    void PreparePanelMasks(GpuFrame data,ProbeSolids map,int width,Vector4[] sources,int samples)
    {
        V3("panelCache",default);
        // Only enclosed rooms put all moving addresses after the static
        // ones. Changing the layout of a cropped room retires the bands.
        int rows=(map.Ceiling+ProbeSolids.Row-1)/ProbeSolids.Row;
        long height=(long)rows*sources.Length;
        if(AuditFullPanels || !data.Shadows || map.Ceiling<=0 || height>TextureLimit)return;
        int h=(int)height;
        bool resize=panelMasks.W!=width || panelMasks.H!=h;
        if(resize)
        {
            ReleasePanelMasks();
            MeasureVolume();
            UpdateBudget();
            long cost=(long)panelMasks.PixelBytes*width*h;
            if(cost>Math.Min(256L<<20,GridBudget/2))return;
            Unit(9);
            try{Allocate(panelMasks,width,h,false);}
            catch(InvalidOperationException){ReleasePanelMasks();return;}
            MeasureVolume();
        }
        bool rebuild=resize || panelOwner!=map || panelLayout!=map.Layout ||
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
        panelOwner=map;panelLayout=map.Layout;
        panelShutters=data.Sky.Shutters;panelNormals=data.Settings.NormalMaps;
        int count=map.PanelCasters(panelBoxes);
        if(count>0)fixed(Vector3* p=panelBoxes)
            ((delegate* unmanaged<int,int,float*,void>)gl.Get("Uniform3fv"))(V("panelBoxes[0]"),count,(float*)p);
        triple(V("panelCache"),map.Ceiling,rows,count);
        VolumeBind(6,panelMasks);
    }
}
