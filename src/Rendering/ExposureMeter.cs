namespace StardewPBR;

// Read final, unadjusted display RGB before the HUD. Sum luminance, its log and
// pixel count together so partial groups at the screen edges have exactly
// the same influence as every other pixel. No readback or feedback from
// the adjusted image into the lights, probes or the next frame's meter.
internal sealed unsafe partial class ShadowDevice
{
    readonly Image[] meterTiles={new(),new()}, meterStops={new(),new()};
    uint meterProgram;
    int meterShape,meterControl,meterMode,meterIndex;
    double? lastMeterTime;
    internal int MeterFrames {get;private set;}
    float inspectedStops;
    long nextMeterRead;
    internal float InspectorStops=>RenderSettings.Current.LevelView && Inspect==LightInspection.Combined &&
        Air!=AirMode.Only?inspectedStops:0;
    const string MeterShader=@"
uniform sampler2D imageRGB, previousGain;
uniform vec4 shape; // active width, height and allocated width, height
uniform vec4 control; // strength, stop limit, elapsed seconds, valid history
uniform int mode;
void main() {
    if(mode<=1) {
        vec3 result=vec3(0.);
        vec2 first=floor(gl_FragCoord.xy)*4.;
        for(int j=0;j<4;j++)for(int i=0;i<4;i++) {
            vec2 p=first+vec2(float(i),float(j));
            if(any(greaterThanEqual(p,shape.xy)))continue;
            vec3 tap=SAMPLE(imageRGB,(p+.5)/shape.zw).rgb;
            if(mode==0) {
                float y=.025+dot(tap,vec3(.2126,.7152,.0722));
                result+=vec3(log2(y),1.,y);
            } else result+=tap;
        }
        OUT=vec4(result,1.);return;
    }
    float stops=SAMPLE(previousGain,vec2(.5)).r;
    if(mode==2) {
        vec3 meter=SAMPLE(imageRGB,vec2(.5)/shape.zw).rgb;
        // Keep an isolated window from setting exposure for the whole
        // room. The linear mean also keeps a wide bright floor in range.
        float pixels=max(1.,meter.y);
        float average=mix(meter.x/pixels,log2(meter.z/pixels),.35);
        float delta=log2(.29)-average;
        float target=clamp(delta*(.92*control.x),-control.y,control.y);
        // Adapt gradually to darkness and recover faster on returning
        // to sunshine. The time constants are independent of frame rate.
        float current=control.w>0.?stops:0.;
        float seconds=target>current?.72:.38;
        float next=mix(current,target,1.-exp(-control.z/seconds));
        OUT=vec4(clamp(next,-control.y,control.y),0.,0.,1.);return;
    }
    vec4 c=SAMPLE(imageRGB,gl_FragCoord.xy/shape.xy);
    float gain=exp2(stops);
    // Use one hue-preserving shoulder when lifting a dark room.
    float peak=max(c.r,max(c.g,c.b));
    c.rgb*=gain/(1.+max(0.,gain-1.)*peak);
    OUT=c;
}";

    void InitMeter()
    {
        string header=gl.Legacy?"#define OUT gl_FragColor\n#define SAMPLE texture2D\n":
            "out vec4 OUT;\n#define SAMPLE texture\n";
        meterProgram=Link(GpuShader.Vertex,header+MeterShader);
        use(meterProgram);
        number(Location(meterProgram,"imageRGB"),0);
        number(Location(meterProgram,"previousGain"),1);
        meterShape=Location(meterProgram,"shape");
        meterControl=Location(meterProgram,"control");
        meterMode=Location(meterProgram,"mode");
    }

    internal void LevelView(uint source,uint output,int width,int height,RenderSettings settings,double now)
    {
        if(source==0 || output==0 || source==output)throw new ArgumentException("Exposure requires separate images");
        var incoming=gl.Shared?Signal():0;
        gl.Begin();
        nint outgoing=0;
        try
        {
            if(incoming!=0)Wait(incoming);
            if(meterProgram==0)InitMeter();
            use(meterProgram);
            if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
            ((delegate* unmanaged<uint,void>)gl.Get("DrawBuffer"))(Color);
            var drawScreen=(delegate* unmanaged<uint,int,int,void>)gl.Get("DrawArrays");
            Unit(0);
            int rw=(width+3)/4,rh=(height+3)/4;
            Allocate(meterTiles[0],rw,rh,false);
            Allocate(meterTiles[1],(rw+3)/4,(rh+3)/4,false);
            Allocate(meterStops[0],1,1,false);
            Allocate(meterStops[1],1,1,false);
            Unit(1);bindTexture(Texture,meterStops[meterIndex].Id);
            double dt=now-(lastMeterTime??(now-1.0/60));
            bool continuing=lastMeterTime.HasValue && dt>=0 && dt<1;
            four(meterControl,settings.LevelingPercent*.01f,settings.LevelLimit*.1f,
                (float)Math.Clamp(dt,0,.1),continuing?1:0);
            Unit(0);
            void Draw(int mode,uint input,uint destination,int w,int h,int allocatedW,int allocatedH,int outW,int outH)
            {
                bindTexture(Texture,input);
                attach(Framebuffer,Color,Texture,destination,0);
                number(meterMode,mode);
                four(meterShape,w,h,allocatedW,allocatedH);
                viewport(0,0,outW,outH);
                drawScreen(4,0,3);
            }
            int x=width,y=height,index=0,aw=x,ah=y;
            uint image=source;
            do
            {
                var tile=meterTiles[index];
                int u=(x+3)/4,v=(y+3)/4;
                Draw(image==source?0:1,image,tile.Id,x,y,aw,ah,u,v);
                x=u;y=v;aw=tile.W;ah=tile.H;image=tile.Id;
                index^=1;
            }while(x>1 || y>1);
            meterIndex^=1;
            Draw(2,image,meterStops[meterIndex].Id,1,1,aw,ah,1,1);
            Unit(1);bindTexture(Texture,meterStops[meterIndex].Id);
            Unit(0);
            Draw(3,source,output,width,height,width,height,width,height);
            if(Watching!=LightImage.Off && Environment.TickCount64>=nextMeterRead)
            {
                // Diagnostic read only, never an input to the rendering loop.
                inspectedStops=ReadLight(meterStops[meterIndex],1,1)[0].X;
                nextMeterRead=Environment.TickCount64+200;
            }
            CheckError();
            lastMeterTime=now;
            MeterFrames++;
        }
        finally
        {
            attach(Framebuffer,Color,Texture,0,0);
            try{if(gl.Shared)outgoing=Signal();}
            finally{gl.End();}
            if(outgoing!=0)Wait(outgoing);
        }
    }
}
