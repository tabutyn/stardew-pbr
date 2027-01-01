using System.Numerics;

namespace StardewPBR;

// Only the presentation thread owns this device. The independent CPU
// reference and the optional depth comparison harness never publish maps
// to a live renderer.
internal static class GpuComposite
{
    static volatile ShadowDevice? device;
    internal static bool Active=>device!=null;
    internal static ShadowDevice? Device=>device;
    internal static void Start(Action<string> report)
    {
        ShadowContext? context=null;
        ShadowDevice? gpu=null;
        try
        {
            context=new(share:true);
            gpu=new(context);
            gpu.StartLiveGrid();
            gpu.InitializeComposite();
            device=gpu;
        }
        catch(Exception error)
        {
            if(gpu!=null)gpu.Dispose();else context?.Dispose();
            report("GPU compositor unavailable. Using software lighting. "+error.Message);
        }
    }
    internal static void Stop()
    {
        var old=device;device=null;
        old?.Dispose();
    }
}

internal readonly record struct Targets(uint Color,uint Emit=0,uint PatchColor=0,uint PatchEmit=0);

internal sealed unsafe partial class ShadowDevice
{
    const uint Texture=0x0DE1,Color=0x8CE0,RGBA=0x1908;
    sealed class Image
    {
        internal bool Half,Scalar,Pair,Binary;
        internal int PixelBytes=>Binary?1:Scalar?4:Half || Pair?8:16;
        internal uint Id;
        internal int W,H;
    }
    sealed class LayerCache
    {
        internal readonly Image Depth=new(),Filtered=new();
        internal bool Tinted;
        internal Image Samples=>Tinted?Filtered:Depth;
        internal Reconstruction Scale;
        internal ModelInstance[] Models=Array.Empty<ModelInstance>();
        internal Vector3 Direction;
        internal DepthField? Sun;
        internal WindowLight Panes=WindowLight.Empty;
        internal Vector3[] Positions=Array.Empty<Vector3>();
        internal int[] Excludes=Array.Empty<int>();
        internal bool Uses(Reconstruction scale,ModelInstance[] items)=>
            Depth.Id!=0 && Scale==scale && (ReferenceEquals(Models,items) || Models.AsSpan().SequenceEqual(items));
    }
    Image field=new(),scrollField=new();
    readonly Image menuField=new(),occlusionMap=new();
    bool ambientReady;
    (Reconstruction Scale,int Height,int PatchY) ambientLayout;
    internal int AmbientPasses {get;private set;}
    WeakReference<GpuFrame>? menuFrame;
    long menuRevision;
    readonly LayerCache sunLand=new(),sunPose=new(),lampLand=new(),lampPose=new(),fixedLamps=new();
    readonly Dictionary<string,int> uniforms=new();
    uint composite,fbo;
    internal int Compositions {get;private set;}
    internal int DepthPasses {get;private set;}
    internal long TransferBytes {get;private set;}
    internal bool Legacy=>gl.Legacy;
    delegate* unmanaged<uint,uint,void> bindTexture;
    delegate* unmanaged<uint,uint,uint,uint,int,void> attach;
    delegate* unmanaged<uint,void> use;
    delegate* unmanaged<int,int,void> number;
    delegate* unmanaged<int,float,float,float,void> triple;
    delegate* unmanaged<int,float,float,float,float,void> four;
    delegate* unmanaged<uint,uint,nint> fence;
    delegate* unmanaged<nint,uint,ulong,void> wait;
    delegate* unmanaged<nint,void> release;
    delegate* unmanaged<void> flush;
    int U(string name)
    {
        if(!uniforms.TryGetValue(name,out var id))uniforms[name]=id=Location(composite,name);
        return id;
    }
    void Vec(string name,Vector3 v)=>triple(U(name),v.X,v.Y,v.Z);
    internal void InitializeComposite()
    {
        gl.Begin();
        try
        {
            bindTexture=(delegate* unmanaged<uint,uint,void>)gl.Get("BindTexture");
            attach=(delegate* unmanaged<uint,uint,uint,uint,int,void>)gl.Get("FramebufferTexture2D");
            use=(delegate* unmanaged<uint,void>)gl.Get("UseProgram");
            number=(delegate* unmanaged<int,int,void>)gl.Get("Uniform1i");
            triple=(delegate* unmanaged<int,float,float,float,void>)gl.Get("Uniform3f");
            four=(delegate* unmanaged<int,float,float,float,float,void>)gl.Get("Uniform4f");
            fence=(delegate* unmanaged<uint,uint,nint>)gl.Get("FenceSync");
            wait=(delegate* unmanaged<nint,uint,ulong,void>)gl.Get("WaitSync");
            release=(delegate* unmanaged<nint,void>)gl.Get("DeleteSync");
            flush=(delegate* unmanaged<void>)gl.Get("Flush");
            string output=gl.Legacy?"#define MULT gl_FragData[0]\n#define ADD gl_FragData[1]\n#define SAMPLE texture2D\n":
                "out vec4 results[2];\n#define MULT results[0]\n#define ADD results[1]\n#define SAMPLE texture\n";
            composite=Link(GpuShader.Vertex,output+GpuShader.Fragment);
            string three=gl.Legacy?output+"#define SCATTER gl_FragData[2]\n":
                output.Replace("results[2];","results[3];")+"#define SCATTER results[2]\n";
            InitializeProbes(three);
            InitWindows();
            VolumeInit(three);
            InitializeIntervals(output);
            uint id;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("GenFramebuffers"))(1,&id);fbo=id;
            ((delegate* unmanaged<uint,uint,void>)gl.Get("BindFramebuffer"))(Framebuffer,fbo);
            ((delegate* unmanaged<uint,void>)gl.Get("ReadBuffer"))(0);
            use(composite);
            number(U("scatterDepth"),12);
            number(U("sentLight"),14);
            number(U("incidentDirection"),15);
            int slot=0;
            foreach(var sampler in new[]{"receivers","sunA","sunB","areaA","areaB","fixtures","visibilityMap","lightTable","poses","terrain","spread","closeBounce"})
                number(U(sampler),slot++);
            CheckError();
        }
        finally{gl.End();}
    }
    void Unit(int i)=>((delegate* unmanaged<uint,void>)gl.Get("ActiveTexture"))(0x84C0u+(uint)i);
    void Allocate(Image image,int w,int h,bool depth)
    {
        if(image.Id==0)
        {
            uint id;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("GenTextures"))(1,&id);
            image.Id=id;
            bindTexture(Texture,id);
            var parameter=(delegate* unmanaged<uint,uint,int,void>)gl.Get("TexParameteri");
            parameter(Texture,0x2800,0x2600);parameter(Texture,0x2801,0x2600);
            parameter(Texture,0x2802,0x812F);parameter(Texture,0x2803,0x812F);
        }
        else bindTexture(Texture,image.Id);
        if(image.W==w && image.H==h)return;
        ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexImage2D"))
            (Texture,0,depth?0x8CAC:image.Binary?0x8229:image.Scalar?0x822E:image.Pair?0x8230:(image.Half || image==cursorFilm || image==cursorChart || image==cursorOdd || image==cursorEven || image==occlusionMap || image==spread || image==outgoing || image==nearBounce ||
                image==intervalsA || image==intervalsB || image==resolved ||
                image==scattered || image==directionsA || image==directionsB || image==resolvedDirection || image==nearDirection || image==ceilingMap || image==ceilingScratch || image==roomRoutes || image==roomReflect)?0x881A:0x8814,w,h,0,depth?Depth:image.Scalar?0x1903u:image.Pair?0x8227u:RGBA,Float,null);
        // A failed allocation must not masquerade as a valid cache hit.
        CheckError();
        image.W=w;image.H=h;
    }
    void Complete()
    {
        var status=((delegate* unmanaged<uint,uint>)gl.Get("CheckFramebufferStatus"))(Framebuffer);
        if(status!=0x8CD5)throw new InvalidOperationException($"Incomplete composite target 0x{status:x}");
    }
    void DepthTarget(LayerCache layer,Reconstruction scale,ModelInstance[] items,int w,int h)
    {
        Allocate(layer.Depth,w,h,true);
        bindTexture(Texture,0);
        attach(Framebuffer,0x8D00,Texture,layer.Depth.Id,0);
        layer.Tinted=filterPass=w>1 && (layer==sunPose || layer==lampPose || layer==fixturePose) &&
            Array.Exists(items,m=>m.Transmission!=default);
        if(filterPass)
        {
            Allocate(layer.Filtered,w,h,false);
            bindTexture(Texture,0);
            attach(Framebuffer,Color,Texture,layer.Filtered.Id,0);
            ((delegate* unmanaged<uint,void>)gl.Get("DrawBuffer"))(Color);
            ((delegate* unmanaged<float,float,float,float,void>)gl.Get("ClearColor"))(1,1,0,0);
            ((delegate* unmanaged<uint,void>)gl.Get("Clear"))(0x4000);
            ((delegate* unmanaged<float,float,float,float,void>)gl.Get("ClearColor"))(0,0,0,0);
            colorMask(1,0,0,0);
        }
        Complete();
        ((delegate* unmanaged<uint,void>)gl.Get("Clear"))(0x0100);
        layer.Scale=scale;layer.Models=items;
        DepthPasses++;
    }
    void EndFilters()
    {
        if(!filterPass)return;
        colorMask(1,1,1,1);
        ((delegate* unmanaged<uint,void>)gl.Get("DrawBuffer"))(0);
        attach(Framebuffer,Color,Texture,0,0);
        filterPass=false;
    }
    void SunLayer(GpuFrame data,LayerCache layer,ModelInstance[] models)
    {
        var dir=data.Sky.Direction;
        if(!data.Shadows || data.Sky.Beam==Vector3.Zero || models.Length==0)dir=default;
        bool cut=data.World is { } scene && (dir.Y>0?scene.FrontOpen:scene.RearOpen);
        // Only legacy uncut walls need a fragment-discard override.
        var panes=layer==sunLand && dir!=default && !cut?data.Windows:WindowLight.Empty;
        if(layer.Direction==dir && ReferenceEquals(layer.Panes,panes) &&
            (dir==default?layer.Depth.Id!=0:layer.Uses(data.Scale,models)))return;
        layer.Panes=panes;
        layer.Direction=dir;
        var sun=layer.Sun=dir==default?null:DepthField.Sun(data.Scale,models,dir,cpu:false,
            shadowLimit:Math.Min(4096,TextureLimit));
        DepthTarget(layer,data.Scale,models,sun?.Width??1,sun?.Height??1);
        if(sun==null)return;
        bool clip=panes.Count>0;
        if(clip)
        {
            use(apertureDepth);
            BindWindows(data,depthPanes);
        }
        Render(sun.Views[0],0,0,sun.W,sun.H,models,clip:clip);
        if(clip)use(depthProgram);
        EndFilters();
    }

    const int FixtureSize=96;
    void Cubes(GpuFrame data,LayerCache layer,ModelInstance[] models,int points,int columns,int rows,bool local)
    {
        int size=local?movingSide:CursorSize;
        if(!data.Shadows || models.Length==0)points=0;
        if(layer.Uses(data.Scale,models) && layer.Positions.Length==points &&
            (points==0 || layer.Depth.W==3*columns*size && layer.Depth.H==2*rows*size))
        {
            int i=0;
            for(;i<points;i++)
                if(layer.Positions[i]!=(local?posedLights[i].Point:data.Source) ||
                    local && layer.Excludes[i]!=posedLights[i].Exclude)break;
            if(i==points)return;
        }
        if(layer.Positions.Length!=points)
        {
            layer.Positions=new Vector3[points];layer.Excludes=new int[points];
        }
        DepthTarget(layer,data.Scale,models,points==0?1:3*columns*size,points==0?1:2*rows*size);
        for(int i=0;i<points;i++)
        {
            Vector3 source=layer.Positions[i]=local?posedLights[i].Point:data.Source;
            int omit=layer.Excludes[i]=local?posedLights[i].Exclude:int.MinValue;
            var cube=DepthField.Lamp(data.Scale,source,size,cpu:false);
            for(int face=0;face<6;face++)
                Render(cube.Views[face],(i%columns*3+face%3)*size,(i/columns*2+face/3)*size,size,size,models,omit);
        }
        EndFilters();
    }
    static ModelInstance[] Local(GpuFrame data,LayerCache layer,ModelInstance[] models)
    {
        if(!data.CursorLight)return Array.Empty<ModelInstance>();
        if(models.Length==0)return models;
        float reach=144+data.Settings.OrbScale;
        bool Nearby(ModelInstance m)
        {
            var v=data.Source-m.Offset;
            return data.Scale.Physical(Vector3.Clamp(v,m.Model.Min,m.Model.Max)-v).LengthSquared()<=reach*reach;
        }
        int count=0;
        foreach(var m in models)
            if(Nearby(m) && (count>=layer.Models.Length || layer.Models[count++]!=m))
                return Array.FindAll(models,Nearby);
        return count==layer.Models.Length?layer.Models:Array.FindAll(models,Nearby);
    }
    WeakReference<GpuFrame>? lastField;
    long revision;
    readonly List<(int X,int Y,int W,int H,int Offset)> strips=new();
    Receiver[] packedReceivers=Array.Empty<Receiver>();
    void UploadReceivers(GpuFrame data)
    {
        int width=data.Width*Receiver.Texels;
        bool full=data.Full || lastField==null || !lastField.TryGetTarget(out var prior) ||
            prior!=data || revision+1!=data.Revision || field.W!=width || field.H!=data.Rows;
        var layout=(data.Scale,data.Height,data.Patch?.Y??0);
        if(full || data.SurfaceChanged || layout!=ambientLayout)ambientReady=false;
        ambientLayout=layout;
        int dx=data.ScrollX,dy=data.ScrollY;
        bool scroll=!full && (dx!=0 || dy!=0);
        if(scroll)
        {
            // Keep the full-precision contacts already on the GPU. A
            // different target avoids reading from an attached texture.
            (field,scrollField)=(scrollField,field);
            Allocate(field,width,data.Rows,false);
            attach(Framebuffer,Color,Texture,scrollField.Id,0);
            var read=(delegate* unmanaged<uint,void>)gl.Get("ReadBuffer");
            read(Color);
            ((delegate* unmanaged<uint,int,int,int,int,int,int,int,void>)gl.Get("CopyTexSubImage2D"))
                (Texture,0,Math.Max(0,-dx)*Receiver.Texels,Math.Max(0,-dy),
                    Math.Max(0,dx)*Receiver.Texels,Math.Max(0,dy),
                    (data.Width-Math.Abs(dx))*Receiver.Texels,data.Height-Math.Abs(dy));
            read(0);
            attach(Framebuffer,Color,Texture,0,0);
        }
        else Allocate(field,width,data.Rows,false);
        var store=(delegate* unmanaged<uint,int,void>)gl.Get("PixelStorei");
        var send=(delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D");
        int packed=0;
        strips.Clear();
        // Stream even a large scroll through bounded, orphaned batches.
        // Passing an overflow rectangle as a CPU pointer can synchronize
        // with GPU work that is still using the destination texture.
        int budget=Math.Max(data.Width,(4<<20)/sizeof(Receiver));
        if(!full && packedReceivers.Length<budget)packedReceivers=new Receiver[budget];
        void FlushStrips()
        {
            if(packed==0)return;
            if(staging==0){uint id;generate(1,&id);staging=id;}
            bind(UnpackBuffer,staging);
            try
            {
                stagingPeak=Math.Max(stagingPeak,packed*sizeof(Receiver));
                fixed(Receiver* p=packedReceivers)upload(UnpackBuffer,packed*sizeof(Receiver),p,0x88E0);
                foreach(var (x,y,w,h,offset) in strips)
                    send(Texture,0,x*Receiver.Texels,y,w*Receiver.Texels,h,RGBA,Float,(void*)(offset*sizeof(Receiver)));
            }
            finally {bind(UnpackBuffer,0);}
            packed=0;strips.Clear();
        }
        store(0x0CF2,full?width:0);
        // The CPU cache is circular. Split a dirty rectangle only where
        // it wraps. Keep the GPU texture in camera order for all shaders.
        void Send(Receiver* origin,int x,int y,int w,int h)
        {
            while(h>0)
            {
                int sy=y<data.Height?(y+data.HeadY)%data.Height:y;
                int rows=y<data.Height?Math.Min(h,data.Height-sy):h;
                rows=y<data.Height?Math.Min(rows,data.Height-y):rows;
                for(int i=0;i<w;)
                {
                    int sx=y<data.Height?(x+i+data.HeadX)%data.Width:x+i;
                    int cols=Math.Min(w-i,data.Width-sx);
                    var first=origin+sy*data.Width+sx;
                    if(full)send(Texture,0,(x+i)*Receiver.Texels,y,cols*Receiver.Texels,rows,RGBA,Float,first);
                    else for(int row=0;row<rows;)
                    {
                        if(packed+cols>budget)FlushStrips();
                        int count=Math.Min(rows-row,(budget-packed)/cols);
                        strips.Add((x+i,y+row,cols,count,packed));
                        for(int r=0;r<count;r++)
                        {
                            new ReadOnlySpan<Receiver>(first+(row+r)*data.Width,cols).CopyTo(packedReceivers.AsSpan(packed));
                            packed+=cols;
                        }
                        row+=count;
                    }
                    i+=cols;
                }
                h-=rows;y+=rows;
            }
        }
        fixed(Receiver* pixels=data.Data)
        {
            if(scroll)
            {
                // The actor patch has its own origin and extent. Its rows
                // cannot be translated with the world under the actor.
                if(dx!=0)
                {
                    int x=dx>0?data.Width-dx:0;
                    Send(pixels,x,0,Math.Abs(dx),data.Height);
                    TransferBytes+=(long)Math.Abs(dx)*data.Height*sizeof(Receiver);
                }
                if(dy!=0)
                {
                    int y=dy>0?data.Height-dy:0;
                    Send(pixels,0,y,data.Width,Math.Abs(dy));
                    TransferBytes+=(long)Math.Abs(dy)*data.Width*sizeof(Receiver);
                }
                if(data.Patch is { } patch)
                {
                    int x=patch.X,cols=patch.Width/4,rows=patch.Height/4;
                    Send(pixels,x,data.Height,cols,rows);
                    TransferBytes+=(long)rows*cols*sizeof(Receiver);
                }
            }
            int step=full?data.Rows:GpuFrame.Band;
            for(int y=0;y<data.Rows;y+=step)
            {
                (int l,int r)=full?(0,data.Width):data.Changes[y/step];
                if(l>=r)continue;
                int rows=Math.Min(step,data.Rows-y);
                Send(pixels,l,y,r-l,rows);
                TransferBytes+=(long)(r-l)*rows*sizeof(Receiver);
            }
        }
        store(0x0CF2,0);
        FlushStrips();
        if(lastField==null)lastField=new(data);
        else lastField.SetTarget(data);
        revision=data.Revision;
    }
    readonly List<Emitter> originalFixtures=new();
    void Shading(GpuFrame data,Targets targets)
    {
        data.ResolveLights();
        bool mine=data.Sky.Underground && data.Fixtures.Count>0;
        if(!mine){ShadeFrame(data,targets);return;}

        originalFixtures.Clear();
        originalFixtures.AddRange(data.Fixtures);
        try
        {
            data.Fixtures.Clear();
            foreach(var lamp in originalFixtures)
            {
                if(lamp.Hearth)data.Fixtures.Add(lamp);
                else MineEmission.Expand(lamp,data.Fixtures);
            }
            ShadeFrame(data,targets);
        }
        finally
        {
            data.Fixtures.Clear();
            data.Fixtures.AddRange(originalFixtures);
        }
    }
    void ShadeFrame(GpuFrame data,Targets targets)
    {
        int n=data.CursorLight?1:0;
        Unit(0);
        use(depthProgram);
        ((delegate* unmanaged<uint,void>)gl.Get("EnableVertexAttribArray"))(0);
        ((delegate* unmanaged<uint,void>)gl.Get("Enable"))(0x0B71);
        ((delegate* unmanaged<uint,void>)gl.Get("DrawBuffer"))(0);
        UploadWindows(data.Windows);
        SunLayer(data,sunLand,data.Landscape);
        SunLayer(data,sunPose,data.Moving);
        int before=DepthPasses;
        Cubes(data,lampLand,Local(data,lampLand,data.Landscape),n,1,1,false);
        Cubes(data,lampPose,Local(data,lampPose,data.Moving),n,1,1,false);
        CursorFaces=6*(lampLand.Positions.Length+lampPose.Positions.Length);
        if(DepthPasses!=before || cursorRadius!=data.Settings.OrbScale)cursorVersion++;
        cursorRadius=data.Settings.OrbScale;
        before=DepthPasses;
        FixtureDepth(data);
        SelectFires(data,before!=DepthPasses);
        bool useScatter=hasScatterDepth=ScatterDepth(data);
        attach(Framebuffer,0x8D00,Texture,0,0);
        ((delegate* unmanaged<uint,void>)gl.Get("Disable"))(0x0B71);
        use(composite);
        int width=data.Width*Receiver.Texels;
        long transferStart=Ticks();
        UploadReceivers(data);
        ReceiverUploadMs=Elapsed(transferStart);
        void Set(int i,Image image){Unit(i);bindTexture(Texture,image.Id);}
        Set(1,sunLand.Depth);Set(2,sunPose.Samples);Set(3,lampLand.Depth);Set(4,lampPose.Samples);Set(5,fixedLamps.Depth);
        var a=sunLand.Sun?.Views[0].Matrix??default;
        var b=sunPose.Sun?.Views[0].Matrix??default;
        transform(U("sunlightA"),1,0,(float*)&a);transform(U("sunlightB"),1,0,(float*)&b);
        Vec("stepXA",sunLand.Sun?.SunStepX??default);Vec("stepYA",sunLand.Sun?.SunStepY??default);
        Vec("stepXB",sunPose.Sun?.SunStepX??default);Vec("stepYB",sunPose.Sun?.SunStepY??default);
        four(U("sunSize"),sunLand.Depth.W,sunLand.Depth.H,sunPose.Depth.W,sunPose.Depth.H);
        triple(U("bias"),sunLand.Sun?.Bias??-1,sunPose.Sun?.Bias??-1,n);
        triple(U("dims"),width,data.Rows,data.Height);
        four(U("params"),data.Scale.ZScale,data.Preview?0:data.Sky.Night,133+data.Settings.OrbScale,CursorSize);
        UploadTiles(data);
        BindChart(data);
        // The sun slot is idle in closed caves. Reuse the ceiling pass's
        // full-resolution static triangle depth alongside the moving one.
        // No second landscape draw or seventeenth sampler on GL 3.2.
        bool solid=reflectors.Count!=0 && data.Sky.Underground && data.Sky.Beam==Vector3.Zero &&
            roomReturn && overheadValid && overhead.Uses(data.Scale,data.Landscape);
        if(solid)Set(1,overhead.Depth);
        four(U("scatterView"),scatterDepth.Depth.W,scatterDepth.Depth.H,useScatter?HalfDepth*2:0,solid?HalfDepth*2:0);
        BindWindows(data,viewPanes);
        four(U("localGrid"),columns,this.rows,side,data.Sky.OutdoorExposure);
        four(U("tileGrid"),tiles.Left,tiles.Top,tiles.Width,tiles.Height);
        triple(U("tableSize"),listMap.W,listMap.H,FixtureTiles.Side);
        triple(U("movingGrid"),movingColumns,movingRows,movingSide);
        Vec("skyRadiance",data.World?.Frame.Indoors==true || data.Sky.Underground?Vector3.Zero:data.Sky.DiffuseSky);
        Vec("ambient",data.Ambient);Vec("eye",data.Eye);four(U("center"),data.Source.X,data.Source.Y,data.Source.Z,data.CursorGain);
        Vec("beam",data.Sky.Beam);Vec("sunDir",data.Sky.Direction);
        var lamp=data.Settings.Ceiling;
        int panels=0;
        float panelHeight=data.World?.PanelHeight??CeilingPanel.Height;
        if(data.Isolated && lamp.Power>0)
        {
            float gain=lamp.Power*.01f*CeilingPanel.Gain(data.Sky);
            foreach(var panel in data.World!.Frame.World.Panels(lamp))
            {
                var center=panel.Center;
                float r=panel.Size*.5f;
                if(data.Window is View crop && (center.X<crop.X-r || center.X>crop.X+crop.Width+r ||
                   center.Y-panelHeight<crop.Y-r || center.Y-panelHeight>crop.Y+crop.Height+r))continue;
                four(U($"panelCenters[{panels++}]"),center.X,center.Y,panel.Size,panel.Density(lamp,gain));
                if(panels==32)break;
            }
            Vec("panelColor",lamp.Color);
        }
        four(U("ceilingSource"),panels,panelHeight,0,(int)lamp.Shape);
        number(U("airRoof"),data.LightingRoof);
        number(U("count"),n);number(U("preview"),data.Preview?1:0);number(U("occlude"),data.Shadows?1:0);
        number(U("fixedCount"),data.Fixtures.Count);
        number(U("reflectorCount"),reflectors.Count);
        number(U("aoPercent"),data.Settings.Occlusion);
        number(U("indirectPercent"),data.Settings.IndirectPercent);
        number(U("underground"),data.Sky.Underground?1:0);
        number(U("windowRoom"),data.WindowRoom?1:0);
        // The pointer ring marks a picked receiver. Draw the separate,
        // collision-tested emitter only in the lit world.
        triple(U("orb"),LanternMotion.BaseRadius*data.Settings.OrbScale,data.Settings.OrbScale,
            data.World!=null && data.CursorLight && Inspect==LightInspection.Combined?data.OrbStretch:0);
        triple(U("filters"),sunPose.Tinted?1:0,lampPose.Tinted?1:0,fixturePose.Tinted?1:0);
        number(U("inspectAO"),data.InspectOcclusion?1:0);
        number(U("airMode"),(int)Air);
        number(U("airScope"),(int)AirScope);
        number(U("airInside"),data.Sky.Room || data.Windows.Count>0 || data.World?.Frame.Indoors==true?1:0);
        var patch=data.Patch;
        if(patch!=null)
        {
            four(U("rect"),patch.X,patch.Y,patch.X+patch.Width/4,patch.Y+patch.Height/4);
            triple(U("patchOffset"),patch.Dx,patch.Dy,0);
        }
        else four(U("rect"),0,0,0,0);
        AmbientMap(data);
        ResolveFiniteLights(data);
        Set(12,useScatter?scatterDepth.Depth:field);
        Output(data,targets);
        CheckError();
        Compositions++;
        frame++;Collect();
    }
    // Weight, sun motion and direct lights are deliberately downstream of
    // this map. Render the extra rows behind the farmer in the same pass.
    void AmbientMap(GpuFrame data)
    {
        Unit(6);
        if(!data.Shadows || data.Settings.Occlusion==0)
        {
            bindTexture(Texture,field.Id);
            return;
        }
        if(!ambientReady)
        {
            Allocate(occlusionMap,data.Width,data.Rows,false);
            bindTexture(Texture,field.Id); // Never sample the active attachment.
            attach(Framebuffer,Color,Texture,occlusionMap.Id,0);
            ((delegate* unmanaged<uint,void>)gl.Get("DrawBuffer"))(Color);
            Complete();
            if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
            number(U("preview"),3);
            viewport(0,0,data.Width,data.Rows);
            ((delegate* unmanaged<uint,int,int,void>)gl.Get("DrawArrays"))(4,0,3);
            attach(Framebuffer,Color,Texture,0,0);
            number(U("preview"),data.Preview?1:0);
            ambientReady=true;
            AmbientPasses++;
        }
        bindTexture(Texture,occlusionMap.Id);
    }
    void Output(GpuFrame data,Targets targets)
    {
        // Until here every atlas, buffer and target belongs to this context.
        // Order the first write to MonoGame's shared textures after its
        // previous sample, leaving private shadow and probe work independent.
        if(incomingFence!=0)
        {
            Wait(incomingFence);
            incomingFence=0;
        }
        // The full-screen triangle uses gl_VertexID alone. An enabled
        // array without a mesh buffer is invalid on core GL at title.
        if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
        var patch=data.Patch;
        void Pass(uint color,uint emit,int w,int h,bool sub)
        {
            if(color==0 || !data.Preview && emit==0)throw new InvalidOperationException("Missing native render texture");
            attach(Framebuffer,Color,Texture,color,0);attach(Framebuffer,Color+1,Texture,emit,0);
            uint* buffers=stackalloc uint[2]{Color,Color+1};
            ((delegate* unmanaged<int,uint*,void>)gl.Get("DrawBuffers"))(emit==0?1:2,buffers);
            Complete();
            number(U("crop"),sub?1:0);
            viewport(0,0,w,h);
            ((delegate* unmanaged<uint,int,int,void>)gl.Get("DrawArrays"))(4,0,3);
            attach(Framebuffer,Color,Texture,0,0);attach(Framebuffer,Color+1,Texture,0,0);
        }
        Pass(targets.Color,targets.Emit,data.Width,data.Height,false);
        if(patch!=null)Pass(targets.PatchColor,targets.PatchEmit,patch.Width,patch.Height,true);
    }
    void MenuPass(GpuFrame data,Targets targets)
    {
        Unit(0);
        use(composite);
        int width=data.Width*2;
        Allocate(menuField,width,data.Height,false);
        if(menuFrame==null || !menuFrame.TryGetTarget(out var last) || last!=data || menuRevision!=data.Revision)
        {
            fixed(Vector4* pixels=data.Menu)
                ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                    (Texture,0,0,0,width,data.Height,RGBA,Float,pixels);
            TransferBytes+=(long)width*data.Height*sizeof(Vector4);
            menuFrame??=new(data);
            menuFrame.SetTarget(data);menuRevision=data.Revision;
        }
        // Before the first world frame all the unused sampler slots
        // still need complete textures on legacy DesktopGL drivers.
        if(field.Id==0)
        {
            for(int i=1;i<=15;i++){Unit(i);bindTexture(Texture,menuField.Id);}
            Unit(0);
        }
        number(U("preview"),2);
        triple(U("dims"),width,data.Height,data.MenuVisibility);
        four(U("center"),data.Source.X,data.Source.Y,data.Source.Z,data.CursorGain);Vec("eye",Vector3.UnitZ);
        number(U("count"),1);
        Output(data,targets);
        CheckError();
        Compositions++;
        frame++;Collect();
    }

    // Cross-context GPU waits order both the preceding SpriteBatch sample
    // and the next one. Neither wait maps memory or stalls for a CPU copy.
    nint Signal()
    {
        var sync=fence(0x9117,0);
        if(sync==0)throw new InvalidOperationException("Cannot share a graphics fence");
        flush();return sync;
    }
    void Wait(nint sync){wait(sync,0,ulong.MaxValue);release(sync);}
    nint incomingFence;
    static long Ticks()=>System.Diagnostics.Stopwatch.GetTimestamp();
    static double Elapsed(long start)=>(Ticks()-start)*1000d/System.Diagnostics.Stopwatch.Frequency;
    internal double ReceiverUploadMs {get;private set;}
    internal double ContextInMs {get;private set;}
    internal double ContextOutMs {get;private set;}
    internal double QueryPollMs {get;private set;}
    internal double PresentationMs {get;set;}
    internal void Composite(GpuFrame data,Targets targets)
    {
        long start=Ticks();
        incomingFence=gl.Shared?Signal():0;
        gl.Begin();
        ContextInMs=Elapsed(start);
        nint outgoing=0;
        try
        {
            if(data.Menu!=null)MenuPass(data,targets);else Shading(data,targets);
        }
        finally
        {
            start=Ticks();
            try
            {
                if(incomingFence!=0){release(incomingFence);incomingFence=0;}
                if(gl.Shared)outgoing=Signal();
            }
            finally{gl.End();}
            if(outgoing!=0)Wait(outgoing);
            ContextOutMs=Elapsed(start);
        }
    }
    void ReleaseImages(Image[] images)
    {
        foreach(var image in images)
        {
            uint id=image.Id;
            if(id==0)continue;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteTextures"))(1,&id);
            image.Id=0;image.W=image.H=0;
        }
    }
    void ReleaseComposite()
    {
        ReleaseVolume();
        if(composite==0)return;
        ReleaseImages(probeGrids);
        if(probeTimer!=0)
        {
            uint timer=probeTimer;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteQueries"))(1,&timer);
            probeTimer=0;
        }
        if(cursorProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(cursorProgram);
        foreach(var image in new[]{meterTiles[0],meterTiles[1],meterStops[0],meterStops[1],paneMap,field,scrollField,menuField,cursorFilm,cursorChart,fireChart,cursorOdd,cursorEven,occlusionMap,scatterDepth.Depth,sunLand.Depth,sunPose.Depth,lampLand.Depth,lampPose.Depth,fixedLamps.Depth,fixturePose.Depth,sunPose.Filtered,lampPose.Filtered,fixturePose.Filtered,listMap,geometry,albedo,spread,outgoing,nearBounce,intervalsA,intervalsB,resolved,frontChart.Depth,
            finishes,scattered,nearDirection,directionsA,directionsB,resolvedDirection,ceilingMap,ceilingScratch,roomRoutes,openings,roomReflect,wallSamples,wallLight,outsideMap,daylightSamples,overhead.Depth})
        {
            uint id=image.Id;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteTextures"))(1,&id);
        }
        if(meterProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(meterProgram);
        if(apertureDepth!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(apertureDepth);
        if(intervalProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(intervalProgram);
        if(probeProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(probeProgram);
        ((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(composite);
    }
}
