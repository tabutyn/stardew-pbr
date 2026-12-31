using System.Numerics;

namespace StardewPBR;

internal sealed unsafe partial class ShadowDevice
{
    readonly AreaGeometry staticLightTree=new(),movingLightTree=new();
    readonly Image staticNodes=new(),movingNodes=new(),sampleTable=new(),areaField=new(),areaView=new();
    readonly Image intervalsLeft=new(),intervalsRight=new(),labSamples=new(),levelView=new(),scratchView=new();
    Image running=new(),previousEstimate=new();
    readonly Dictionary<string,int> areaLocations=new();
    int A(string name)
    {
        if(!areaLocations.TryGetValue(name,out int id))areaLocations[name]=id=Location(areaProgram,name);
        return id;
    }
    uint areaProgram;
    AreaEmitter? previousArea;
    AreaEmitter? studySource;
    GpuFrame? areaFrame;
    (int Width,int Rows,int W,int H,float Z,bool Shadows) lastAreaLayout;
    int lastAreaView=-1;
    long areaRevision,areaSince;
    bool settlingArea;
    Vector3 areaEye,senderColor;
    (Vector4 Position,Vector4 Face)[] areaReceivers=Array.Empty<(Vector4,Vector4)>();

    // Orbit resubmits its whole film, even at rest. Advancing a presentation
    // revision alone must not throw out the accumulated visibility reference.
    bool ReceiverChanges(GpuFrame data)
    {
        if(areaFrame==data && (areaRevision==data.Revision || !data.SurfaceChanged))return false;
        int count=data.Width*data.Rows;
        bool changed=areaReceivers.Length!=count;
        if(changed)areaReceivers=new (Vector4,Vector4)[count];
        for(int i=0;i<count;i++)
        {
            ref readonly var r=ref data.Data[i];
            var sample=(r.Position,r.Face);
            if(areaReceivers[i]!=sample){changed=true;areaReceivers[i]=sample;}
        }
        return changed;
    }
    void FinishArea()
    {
        if(!settlingArea || PendingLights)return;
        LightSettledMs=Environment.TickCount64-areaSince;
        settlingArea=false;
    }
    internal int ReferenceCount {get;private set;}
    internal int AreaPanes {get;private set;}
    internal int AreaDraws {get;private set;}
    internal long LightSettledMs {get;private set;}
    internal double AreaGpuMs {get;private set;}
    internal int AreaTriangles=>staticLightTree.Triangles+movingLightTree.Triangles;
    internal int AreaProbes {get;private set;}
    internal long AreaBytes {get;private set;}
    internal bool AreaBusy=>studySource.HasValue && (studySource.Value.Lamp.Method==AreaMethod.Reference ||
        Inspect==LightInspection.Error) && ReferenceCount<AreaEmitter.Samples;
    uint timeQuery;
    bool measuring,pendingQuery;
    const uint TimeElapsed=0x88BF;
    void InitArea()
    {
        string output=gl.Legacy?"#define MULT gl_FragData[0]\n#define ADD gl_FragData[1]\n#define SAMPLE texture2D\n":
            "out vec4 results[2];\n#define MULT results[0]\n#define ADD results[1]\n#define SAMPLE texture\n";
        areaProgram=Link(GpuShader.Vertex,output+AreaTransport.Fragment);
        use(areaProgram);
        number(A("surfaces"),0);number(A("permanentTree"),6);number(A("poseTree"),10);
        number(A("chartGrid"),9);number(A("sources"),11);number(A("farther"),12);
        number(A("history"),14);number(A("candidate"),15);
        int bits=0;
        ((delegate* unmanaged<uint,uint,int*,void>)gl.Get("GetQueryiv"))(TimeElapsed,0x8864,&bits);
        if(error()!=0 || bits==0)return;
        uint id;
        ((delegate* unmanaged<int,uint*,void>)gl.Get("GenQueries"))(1,&id);
        timeQuery=id;
    }
    void ReadAreaTime()
    {
        if(timeQuery==0 || !pendingQuery)return;
        uint state;
        var get=(delegate* unmanaged<uint,uint,uint*,void>)gl.Get("GetQueryObjectuiv");
        get(timeQuery,0x8867,&state);
        if(state==0)return;
        get(timeQuery,0x8866,&state);
        pendingQuery=false;
        AreaGpuMs=state/1e6;
    }
    void SendArea(Image target,int w,int h,Vector4[] data)
    {
        Unit(6);
        Allocate(target,w,h,false);
        fixed(Vector4* values=data)
            ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                (Texture,0,0,0,w,h,RGBA,Float,values);
    }

    // Render the actual visible receiver rows plus the world-space sender
    // chart immediately below. The chart also covers off-camera pigment,
    // and the sender pass never samples the previous indirect field.
    bool UpdateArea(GpuFrame data,bool reset)
    {
        if(studySource is not AreaEmitter source)
        {
            bool was=previousArea!=null;
            previousArea=null;areaFrame=null;ReferenceCount=0;settlingArea=false;
            if(was)
            {
                ReleaseAreaImages();
                staticLightTree.Clear();
                movingLightTree.Clear();
                areaReceivers=Array.Empty<(Vector4,Vector4)>();
            }
            return was;
        }
        if(areaProgram==0){InitArea();use(composite);}
        ReadAreaTime();
        var lamp=source.Lamp;
        int view=(int)Inspect;
        int w=Math.Max(data.Width,geometry.W),h=data.Rows+geometry.H;
        var layout=(data.Width,data.Rows,geometry.W,geometry.H,data.Scale.ZScale,data.Shadows);
        bool newSource=previousArea is not AreaEmitter old || (old with {Color=source.Color})!=source;
        bool staticChange=staticLightTree.Fit(data.Landscape),poseChange=movingLightTree.Fit(data.Moving);
        bool changes=ReceiverChanges(data) || reset || newSource || staticChange || poseChange || lastAreaLayout!=layout;
        // Follow live flame color in the composite on every frame. Coalesce
        // tiny shifts before restarting the slower bounce queue.
        bool relight=changes || previousArea!=source;
        bool refresh=changes || (senderColor==default)!=(source.Color==default) ||
            Vector3.DistanceSquared(senderColor,source.Color)>.012f*.012f;
        if(refresh)senderColor=source.Color;
        bool resolve=changes || lastAreaView!=view;
        areaFrame=data;areaRevision=data.Revision;
        if(changes)ReferenceCount=0;
        if(!relight && !AreaBusy && !resolve && areaEye==data.Eye)return false;
        if(refresh || resolve && AreaBusy)
        {
            areaSince=Environment.TickCount64;
            settlingArea=true;
        }
        previousArea=source;areaEye=data.Eye;
        lastAreaLayout=layout;lastAreaView=view;
        if(staticChange)SendArea(staticNodes,AreaGeometry.Row,staticLightTree.Rows,staticLightTree.Data);
        if(poseChange)SendArea(movingNodes,AreaGeometry.Row,movingLightTree.Rows,movingLightTree.Data);
        if(newSource)
        {
            var samples=source.Atlas();
            AreaPanes=samples.Skip(AreaEmitter.AtlasRows*64).Count(p=>p.X!=0);
            SendArea(sampleTable,64,AreaEmitter.AtlasRows+8,samples);
        }

        Unit(6);
        int atlasWidth=((w+7)/8)*32;
        foreach(var image in new[]{areaField,areaView,labSamples,running,previousEstimate,levelView,scratchView})
            Allocate(image,w,h,false);
        Allocate(intervalsLeft,atlasWidth,h,false);
        Allocate(intervalsRight,atlasWidth,h,false);
        AreaBytes=16L*(7L*w*h+2L*atlasWidth*h+sampleTable.W*sampleTable.H+
            AreaGeometry.Row*(staticNodes.H+movingNodes.H));
        AreaProbes=0;
        for(int l=0;l<AreaEmitter.Levels;l++)
        {
            int step=AreaEmitter.Pitch(l);
            AreaProbes+=((w+step-1)/step)*((h+step-1)/step);
        }
        use(areaProgram);
        if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
        void Set(int slot,Image image){Unit(slot);bindTexture(Texture,image.Id);}
        Set(0,field);Set(9,geometry);Set(6,staticNodes);Set(10,movingNodes);Set(11,sampleTable);
        Set(12,field);Set(14,field);Set(15,field);
        four(A("trees"),staticLightTree.Count,staticNodes.H,movingLightTree.Count,movingNodes.H);
        four(A("sizeIn"),data.Width,data.Rows,geometry.W,geometry.H);
        four(A("film"),w,h,data.Scale.ZScale,data.Shadows?1:0);
        four(A("emitter"),source.Origin.X,source.Origin.Y,source.Origin.Z,(int)lamp.Shape);
        triple(A("extent"),lamp.Width,lamp.Height,lamp.Power*.01f);
        triple(A("sourceColor"),source.Color.X,source.Color.Y,source.Color.Z);
        triple(A("eyeStored"),data.Eye.X,data.Eye.Y,data.Eye.Z/data.Scale.ZScale);
        number(A("method"),(int)lamp.Method);number(A("inspect"),view);
        void Pass(int mode,int width,int height,Image output,Image? aux=null)
        {
            number(A("passType"),mode);
            DrawProbe(0,0,width,height,-1,output,aux);
            AreaDraws++;
        }
        measuring=timeQuery!=0 && !pendingQuery;
        if(measuring)((delegate* unmanaged<uint,uint,void>)gl.Get("BeginQuery"))(TimeElapsed,timeQuery);

        if(AreaBusy)
        {
            number(A("sequence"),ReferenceCount/AreaEmitter.Batch);
            Set(14,previousEstimate);
            Pass(2,w,h,running);
            (running,previousEstimate)=(previousEstimate,running);
            ReferenceCount+=AreaEmitter.Batch;
            if(lamp.Method==AreaMethod.Reference && (ReferenceCount==AreaEmitter.Batch || !AreaBusy))refresh=true;
            PendingLights|=AreaBusy;
        }
        Set(14,previousEstimate);
        bool cascades=lamp.Method==AreaMethod.Cascades;
        bool showLevel=view>=8 && view<=11;
        bool runHierarchy=cascades || showLevel || view==13;
        // Retain the exact candidate throughout the reference batches.
        // The four alternating passes leave level zero in intervalsLeft.
        if(runHierarchy && resolve)
        {
            Image input=intervalsLeft,output=intervalsRight;
            for(int l=AreaEmitter.Levels-1;l>=0;l--)
            {
                int pitch=AreaEmitter.Pitch(l),bins=AreaEmitter.Rays(l),across=(w+pitch-1)/pitch;
                four(A("level"),pitch,bins,AreaEmitter.Start(l),AreaEmitter.End(l));
                four(A("gridSpan"),across,(w+2*pitch-1)/(2*pitch),atlasWidth,h);
                Set(12,input);
                Pass(0,across*bins,(h+pitch-1)/pitch,output);
                (input,output)=(output,input);
                if(showLevel && view-8==l || view==13 && l==0)
                {
                    Set(12,input);
                    Pass(3,w,h,scratchView,levelView);
                }
            }
            Set(12,input);
        }
        else if(cascades)
        {
            four(A("level"),1,AreaEmitter.Rays(0),0,AreaEmitter.End(0));
            four(A("gridSpan"),w,(w+1)/2,atlasWidth,h);
            Set(12,intervalsLeft);
        }
        bool reference=lamp.Method==AreaMethod.Reference;
        if(resolve && !cascades && (!reference || Inspect==LightInspection.Error))Pass(1,w,h,labSamples);
        Set(15,reference?previousEstimate:labSamples);
        Pass(cascades?3:4,w,h,areaField,areaView);
        if(reference && Inspect==LightInspection.Error)
        {
            // Error of a reference against itself would always be black.
            Set(15,labSamples);
            Pass(4,w,h,scratchView,areaView);
        }
        if(measuring)
        {
            ((delegate* unmanaged<uint,void>)gl.Get("EndQuery"))(TimeElapsed);
            pendingQuery=true;
        }
        use(composite);
        return refresh;
    }
    void ReleaseAreaImages()
    {
        foreach(var texture in new[]{staticNodes,movingNodes,sampleTable,areaField,areaView,intervalsLeft,intervalsRight,
            labSamples,levelView,scratchView,running,previousEstimate})
        {
            uint id=texture.Id;
            if(id==0)continue;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteTextures"))(1,&id);
            texture.Id=0;texture.W=texture.H=0;
        }
        AreaBytes=0;AreaProbes=0;AreaPanes=0;
    }
    void EndArea()
    {
        ReleaseAreaImages();
        if(timeQuery!=0)
        {
            uint id=timeQuery;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteQueries"))(1,&id);
        }
        if(areaProgram!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(areaProgram);
    }
}
