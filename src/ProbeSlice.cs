namespace StardewPBR;

internal enum ProbeImage { Light, Paths, Surface }

// A face is already a tiled image on the GPU. Copy just that rectangle
// from the last complete sweep, without a new trace or a CPU readback.
internal readonly record struct ProbeSlice(ProbeBox Box,int Sweep,int Level,int Layer,int Face,ProbeImage Mode,int Gain)
{
    internal ProbeVolume Grid=>new(Level,Box);
    internal bool Valid=>(uint)Level<ProbeVolume.Levels && (uint)Layer<Grid.Layers && (uint)Face<6 &&
        Gain>0 && (Mode!=ProbeImage.Surface || Level==0);
    // The six cosine integrals are packed in +XYZ,-XYZ order. The
    // angular cubes use north, east, south, west, up, down.
    internal int ImageIndex=>Mode!=ProbeImage.Surface?Face:
        Face switch {0=>4,1=>0,2=>1,3=>3,4=>2,_=>5};
}

internal sealed unsafe partial class ShadowDevice
{
    uint sliceProgram;
    internal bool SliceFallback=>volumeFailure!=null;
    internal ProbeBox? CurrentGrid(Scene scene)=>Grids==ProbeMode.Volume && !SliceFallback &&
        chartScene!=null && chartScene.TryGetTarget(out var active) && active==scene ? displayPlan:null;
    internal bool SliceReady=>displayPlan!=null && displayPlan==volumePlan && traceLevel<0 && lightLevel<0;
    const string sliceShader=@"
uniform sampler2D rays, depths;
uniform vec4 crop;
uniform vec3 options;
void main(){
    vec2 p=(gl_FragCoord.xy+crop.xy)/crop.zw;
    // Replicate the one signed-axis integral across each Grid 0 tile.
    if(options.z>0.)p=(floor(p*crop.zw*.25)+.5)*4./crop.zw;
    vec4 hit=SAMPLE(rays,p);
    vec3 v=max(hit.rgb,vec3(0.))*options.x;
    vec3 color=pow(v/(1.+v),vec3(1./2.2));
    if(options.y>0.){
        // A negative address is a genuine parent link. Positive depths
        // also include seam repairs and the analytic indoor ceiling.
        float t=SAMPLE(depths,p).r;
        color=hit.a>.5?vec3(.085,.12,.18):t<0.?vec3(.43,.7,1.):vec3(1.,.79,.36);
    }
    MULT=vec4(color,1.);
}";
    internal bool DrawSlice(Scene scene,ProbeSlice s,uint target)
    {
        if(!s.Valid || !SliceReady || target==0 || s.Sweep!=VolumePasses || CurrentGrid(scene)!=s.Box)return false;
        var incoming=gl.Shared?Signal():0;
        gl.Begin();
        nint outgoing=0;
        try
        {
            if(incoming!=0)Wait(incoming);
            if(sliceProgram==0)
                sliceProgram=Link(GpuShader.Vertex,(gl.Legacy?
                    "#define MULT gl_FragData[0]\n#define SAMPLE texture2D\n":
                    "out vec4 result;\n#define MULT result\n#define SAMPLE texture\n")+sliceShader);
            ((delegate* unmanaged<uint,uint,void>)gl.Get("BindFramebuffer"))(Framebuffer,fbo);
            ((delegate* unmanaged<uint,void>)gl.Get("Disable"))(0x0B71);
            if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
            use(sliceProgram);
            bool surface=s.Mode==ProbeImage.Surface;
            Unit(0);bindTexture(Texture,surface?irradiance.Id:bands[s.Level].Id);
            Unit(2);bindTexture(Texture,segments[s.Level].Id);
            number(Location(sliceProgram,"rays"),0);
            number(Location(sliceProgram,"depths"),2);
            int w=s.Box.Width,h=s.Box.Height;
            four(Location(sliceProgram,"crop"),s.ImageIndex*w,s.Layer*h,w*6,h*s.Grid.Layers);
            triple(Location(sliceProgram,"options"),s.Gain,s.Mode==ProbeImage.Paths?1:0,surface?1:0);
            DrawProbe(0,0,w,h,-1,new Image{Id=target});
            CheckError();
            return true;
        }
        finally
        {
            try
            {
                RestoreVolumeBindings();
                if(gl.Shared)outgoing=Signal();
            }
            finally{gl.End();}
            if(outgoing!=0)Wait(outgoing);
        }
    }
}
