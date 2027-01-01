namespace StardewPBR;

internal sealed unsafe partial class ShadowDevice
{
    internal ProbeQuality Quality {get;private set;}=ProbeQuality.Standard;
    // Only before the first allocation. Later changes go through the
    // normal memory check and atomic swap, including the reference grid.
    internal void StartLiveGrid()
    {
        if(Lattice!=null || pages.Any(p=>p.Id!=0))throw new InvalidOperationException("Grid already allocated");
        PaceVolume=true;
        Quality=ProbeQuality.Adaptive;
        GridLevel=Quality.Levels-1;
        pages=NewPages(Quality.Levels);
    }
    internal int GridSteps=>Lattice?.Planes.Length??Quality.Steps;
    internal string? GridMessage {get;private set;}
    internal int TextureLimit {get;private set;}=8192;
    internal long GridBudget {get;private set;}=768L<<20;
    internal bool Resizing=>requested!=null;
    ProbeQuality? requested;
    bool memoryInfo;
    int Capability(uint code)
    {
        int n=0;
        ((delegate* unmanaged<uint,int*,void>)gl.Get("GetIntegerv"))(code,&n);
        return n;
    }
    void GridLimits()
    {
        int* viewportLimits=stackalloc int[2];
        ((delegate* unmanaged<uint,int*,void>)gl.Get("GetIntegerv"))(0x0D3A,viewportLimits);
        TextureLimit=Math.Min(Capability(0x0D33),Math.Min(viewportLimits[0],viewportLimits[1]));
        if(!gl.Legacy)
        {
            int count=Capability(0x821D);
            var get=(delegate* unmanaged<uint,uint,nint>)gl.Get("GetStringi");
            for(uint i=0;i<count;i++)
                if(System.Runtime.InteropServices.Marshal.PtrToStringAnsi(get(0x1F03,i))=="GL_NVX_gpu_memory_info")
                {memoryInfo=true;break;}
        }
        UpdateBudget();
    }
    void UpdateBudget()
    {
        // Current free memory already excludes the live grid. Keep that
        // grid until all replacement textures have been accepted.
        if(memoryInfo)
        {
            long free=1024L*Math.Max(0,Capability(0x9049));
            GridBudget=Math.Min(3072L<<20,free*2/3);
        }
        else GridBudget=Math.Max(256L<<20,(1152L<<20)-VolumeBytes);
    }
    internal void RequestGrid(ProbeQuality next)
    {
        GridMessage=next.Warning(TextureLimit,GridBudget);
        if(GridMessage!=null || next==Quality)return;
        requested=next;
        RepaintLighting();
    }
    // Inspection images are lazy. An unrelated application can take the
    // reserved headroom between switching grids and opening the inspector.
    bool InspectTexture(Image image,int w,int h)
    {
        try{Allocate(image,w,h,false);return true;}
        catch(InvalidOperationException)
        {
            DiscardImage(image);
            GridMessage="Inspector out of memory";
            Watch(LightImage.Sites);
            UpdateBudget();
            return false;
        }
    }
    void DiscardImage(Image image)
    {
        if(image.Id==0)return;
        var id=image.Id;
        ((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteTextures"))(1,&id);
        image.Id=0;image.W=image.H=0;
    }
    void GridTextures(ProbeQuality q,Image[] layers,Image shown,Image work)
    {
        for(int i=0;i<layers.Length;i++)Allocate(layers[i],6*q.Page,(i==0?1:2)*q.Page,false);
        foreach(var image in new[]{shown,work})
        {
            Allocate(image,q.Components*q.Width*q.Columns,q.Width*q.Rows,false);
            // Only completed irradiance interpolates within a face.
            var parameter=(delegate* unmanaged<uint,uint,int,void>)gl.Get("TexParameteri");
            parameter(Texture,0x2800,0x2601);parameter(Texture,0x2801,0x2601);
        }
    }
    void ApplyGrid(GpuFrame data)
    {
        if(requested is not {} next)return;
        requested=null;
        UpdateBudget();
        GridMessage=next.Warning(TextureLimit,GridBudget);
        if(GridMessage!=null || next==Quality)return;
        var layers=NewPages(next.Levels);
        var a=new Image{Half=true};var b=new Image{Half=true};
        Unit(0);
        try
        {
            GridTextures(next,layers,a,b);
            if(next.Refine)EnsureLocal();
        }
        catch(InvalidOperationException)
        {
            foreach(var image in layers)DiscardImage(image);
            DiscardImage(a);DiscardImage(b);
            if(!Quality.Refine)FreeLocal();
            GridMessage="Allocation failed. Grid kept.";
            return;
        }
        var g=ProbeLattice.Create(data.World!,data.Landscape,next,data.Sky.Underground);
        foreach(var image in pages)DiscardImage(image);
        DiscardImage(published);DiscardImage(building);
        DiscardImage(statsA);DiscardImage(statsB);DiscardImage(inspectHit);DiscardImage(inspectRay);
        pages=layers;published=a;building=b;
        if(!next.Refine)FreeLocal();
        Quality=next;Lattice=g;contacts=null;
        GridLevel=Math.Min(GridLevel,next.Levels-1);
        TimedCycles=VolumeIterations=0;Array.Clear(VolumeLayerMs);
        ResetGrid();MeasureVolume();UpdateBudget();
    }
}
