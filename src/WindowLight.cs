using System.Numerics;

namespace StardewPBR;

// Rear-wall furniture registers the original pane at (X,Y-Z). Keep the
// game's day/night alpha stencil, including opaque muntins and curtains.
// Each row of the atlas starts with the top left world point, then 16x32
// transmission samples in reading order. No per-frame atlas rebuild.
internal sealed record WindowLight(Vector4[] Atlas)
{
    internal const int Stride=1+16*32;
    internal int Count=>Atlas.Length/Stride;
    internal static readonly WindowLight Empty=new(Array.Empty<Vector4>());
    internal static WindowLight Read(Frame frame)
    {
        var world=frame.World;
        if(!frame.Indoors || world.Fixtures.Count==0)return Empty;
        var rows=new List<Vector4>();
        foreach(var (owner,art) in world.Fixtures)
        {
            if(art.Layout.Kind!=FixtureKind.Window || !world.WallMounts.TryGetValue(owner,out var wall))continue;
            var sprite=frame.Sprites[owner];
            if(sprite.Width!=16 || sprite.Height!=32)continue;
            int y=wall.Bottom-frame.Area.Y;
            int first=rows.Count;
            rows.Add(new(sprite.X,y,y-sprite.Y,art.Layout.Depth));
            bool open=false;
            for(int v=0;v<32;v++)
            for(int x=0;x<16;x++)
            {
                bool pane=art.Pane(x,v);
                open|=pane;
                rows.Add(pane?Vector4.One:Vector4.Zero);
            }
            if(!open)rows.RemoveRange(first,Stride);
        }
        return rows.Count>0?new(rows.ToArray()):Empty;
    }

    // The direction is in physical coordinates. Convert the slope to the
    // same vertical units as the mesh before intersecting the wall.
    internal const string Shader=@"
uniform sampler2D paneMap;
uniform int panes;
uniform vec3 wallSlope;
float throughPane(vec3 point,bool caster) {
    if(panes==0)return 1.;
    for(int i=0;i<panes;i++) {
        float row=(float(i)+.5)/float(panes);
        vec4 origin=SAMPLE(paneMap,vec2(.5/513.,row));
        float dy=point.y-origin.y;
        if(caster ? dy>origin.w+.01 : dy<=origin.w+.01)continue;
        vec3 hit=point+dy*wallSlope;
        vec2 uv=vec2(hit.x-origin.x,origin.z-hit.z);
        // Clip the rear wall and frame from the sun depth pass only.
        // The transmitting pixels below supply the exact aperture. Other
        // objects between the pane and the receiver still cast shadows.
        float pad=caster?1.:0.;
        if(uv.x< -pad || uv.x>=16.+pad || uv.y< -pad || uv.y>=32.+pad)continue;
        if(caster)return 1.;
        vec2 t=floor(uv);
        if(SAMPLE(paneMap,vec2((1.5+t.x+16.*t.y)/513.,row)).r>.5)return 1.;
    }
    return 0.;
}
";
}

internal sealed unsafe partial class ShadowDevice
{
    readonly Image paneMap=new();
    WindowLight cachedPanes=WindowLight.Empty;
    uint apertureDepth;
    int apertureMatrix,apertureOffsets;
    readonly record struct PaneLocations(int Count,int Sampler,int Slope);
    PaneLocations depthPanes,probePanes,viewPanes;
    PaneLocations PaneUniforms(uint program)=>new(Location(program,"panes"),Location(program,"paneMap"),Location(program,"wallSlope"));
    void InitWindows()
    {
        // A distinct depth program keeps discard and its early-Z cost out
        // of all the outdoor, local-light and moving shadow passes.
        apertureDepth=Link((gl.Legacy?"attribute":"in")+" vec3 position; uniform mat4 light; uniform vec3 offsets["+Batch+"];"+
            (gl.Legacy?"varying":"out")+" vec3 p; void main(){p=position+offsets[gl_InstanceID];gl_Position=light*vec4(p,1.);}",
            (gl.Legacy?"#define SAMPLE texture2D\nvarying":"#define SAMPLE texture\nin")+" vec3 p;"+WindowLight.Shader+
            "void main(){if(throughPane(p,true)>.5)discard;}");
        depthPanes=PaneUniforms(apertureDepth);
        viewPanes=PaneUniforms(composite);
        probePanes=PaneUniforms(probeProgram);
        apertureMatrix=Location(apertureDepth,"light");
        apertureOffsets=Location(apertureDepth,"offsets[0]");
    }

    void UploadWindows(WindowLight panes)
    {
        if(panes.Count==0 || ReferenceEquals(cachedPanes,panes))return;
        Unit(13);
        Allocate(paneMap,WindowLight.Stride,panes.Count,false);
        fixed(Vector4* pixels=panes.Atlas)
            ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                (Texture,0,0,0,paneMap.W,paneMap.H,RGBA,Float,pixels);
        cachedPanes=panes;
        Unit(0);
    }

    void BindWindows(GpuFrame data,PaneLocations locations)
    {
        var panes=data.Windows;
        number(locations.Count,panes.Count);
        number(locations.Sampler,13);
        // DesktopGL validates the pane sampler even on outdoor draws
        // that never enter the window branch. Reuse the receiver texture.
        Unit(13);bindTexture(Texture,panes.Count==0?field.Id:paneMap.Id);
        Unit(0);
        if(panes.Count==0)return;
        var dir=data.Scale.Stored(data.Sky.Direction);
        var slope=dir / -dir.Y;
        triple(locations.Slope,slope.X,slope.Y,slope.Z);
    }
}
