using System.Numerics;

namespace StardewPBR;

// Rear-wall furniture registers the original pane at (X,Y-Z). Keep the
// game's day/night alpha stencil, including opaque muntins and curtains.
// Each row of the atlas starts with the top left world point, then 16x32
// transmission samples in reading order. No per-frame atlas rebuild.
internal sealed record WindowLight(Vector4[] Atlas)
{
    internal const float ParallelEpsilon=1e-5f;
    internal const int Stride=1+16*32;
    internal int Count=>Atlas.Length/Stride;
    internal static readonly WindowLight Empty=new(Array.Empty<Vector4>());
    internal bool At(Vector3 point,out float center)
    {
        for(int i=0;i<Atlas.Length;i+=Stride)
        {
            var origin=Atlas[i];
            if(MathF.Abs(origin.Y-point.Y)>.25f)continue;
            int u=(int)MathF.Floor(point.X-origin.X),v=(int)MathF.Floor(origin.Z-point.Z);
            if((uint)u>=16 || (uint)v>=32 || Atlas[i+1+u+v*16].X<=.5f)continue;
            center=origin.X+8;
            return true;
        }
        center=0;
        return false;
    }

    // Match throughPane() for moving surfaces. A cutout is stored in
    // screen coordinates, so reconstruct its world contact before testing
    // the muntins. Tangent and nighttime rays never enter the room.
    internal float Coverage(Vector3 p,Vector3 sun)
    {
        if(MathF.Abs(sun.Y)<ParallelEpsilon)return 0;
        float coverage=0;
        float Texel(int row,int x,int y)=>(uint)x<16 && (uint)y<32?Atlas[row+1+x+16*y].X:0;
        for(int i=0;i<Atlas.Length;i+=Stride)
        {
            var origin=Atlas[i];
            float dy=origin.Y-p.Y;
            if(dy*MathF.Sign(sun.Y)<=origin.W+.01f)continue;
            var hit=p+sun*(dy/sun.Y);
            float u=hit.X-origin.X-.5f,v=origin.Z-hit.Z-.5f;
            int x=(int)MathF.Floor(u),y=(int)MathF.Floor(v);
            float fx=u-x,fy=v-y;
            coverage=Math.Max(coverage,(1-fy)*((1-fx)*Texel(i,x,y)+fx*Texel(i,x+1,y))+
                fy*((1-fx)*Texel(i,x,y+1)+fx*Texel(i,x+1,y+1)));
        }
        return coverage;
    }

    // Direct sunlight uses every texel. Integrate the diffuse opening in
    // 4x4 patches, so a blocked corner cannot eclipse the entire window.
    // Keep the actual wall plane separate from the room-side frame depth.
    internal readonly record struct Opening(Vector4 Center,Vector4 Frame);
    internal void AddOpenings(List<Opening> openings,bool front)
    {
        float side=front?-1:1;
        for(int i=0;i<Atlas.Length;i+=Stride)
        {
            var origin=Atlas[i];
            for(int v=0;v<32;v+=4)
            for(int u=0;u<16;u+=4)
            {
                Vector2 sum=default;
                int area=0;
                for(int y=v;y<v+4;y++)
                for(int x=u;x<u+4;x++)
                {
                    if(Atlas[i+1+x+16*y].X<=.5f)continue;
                    sum+=new Vector2(x+.5f,y+.5f);
                    area++;
                }
                if(area==0)continue;
                var center=sum/area;
                // A patch can straddle an opaque mullion. In that case
                // trace from the closest open pixel instead of the bar.
                if(Atlas[i+1+(int)center.X+16*(int)center.Y].X<=.5f)
                {
                    var mean=center;
                    float best=float.PositiveInfinity;
                    for(int y=v;y<v+4;y++)
                    for(int x=u;x<u+4;x++)
                    {
                        if(Atlas[i+1+x+y*16].X<=.5f)continue;
                        var sample=new Vector2(x+.5f,y+.5f);
                        float d=Vector2.DistanceSquared(sample,mean);
                        if(d<best){center=sample;best=d;}
                    }
                }
                openings.Add(new(new(origin.X+center.X,origin.Y,origin.Z-center.Y,side*area),
                    new(origin.W,0,0,0)));
            }
        }
    }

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

    // The renderer cuts away the near wall. Match the ground-storey glass
    // from Buildings/houses to the map entrance, using the door at x=104
    // as the common registration. The floor meets the front wall one row
    // behind the entry tile. Skip openings with no corresponding wall.
    internal static WindowLight Farmhouse(int level,int doorX,int entryY,MapWindow area,
        RoomPerimeter room,Func<int,int,bool> glass)
    {
        var rows=new List<Vector4>();
        int door=doorX*16+8;
        void Pane(int left,int right,int top,int bottom,int sillRow)
        {
            // Put the single cottage window on the right-hand wall. Move
            // the entire sash together, keeping both halves in art order.
            const int facadeDoor=104;
            int x0=door+(level switch {
                0=>facadeDoor-84,
                1=>facadeDoor-78+(left-60),
                _=>left-facadeDoor
            });
            int end=x0+right-left;
            if(x0<0)return;
            int y0=0;
            for(int x=x0/16;x<=(end-1)/16;x++)
            {
                if(!room.Caps.TryGetValue((x,entryY-1),out var wall) ||
                    wall.Trim is not {Rear:false,Cutaway:false,Side:IndoorWall.Side.Front,Strip:{South:>0} band} ||
                    Math.Max(x0,x*16)<x*16+band.Left || Math.Min(end,x*16+16)>x*16+band.Right ||
                    wall.Trim.Height<sillRow-top)return;
                // Match the inner face of IndoorWall.Cap, even on a setback.
                int plane=(entryY-1)*16+band.Top+band.South;
                if(y0!=0 && y0!=plane)return;
                y0=plane;
            }
            var line=new Vector4[Stride];
            line[0]=new(x0-area.X,y0-area.Y,sillRow-top,0);
            int count=0;
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
                if(glass(x,144*Math.Min(level,2)+y))
                {
                    line[1+(x-left)+16*(y-top)]=Vector4.One;
                    count++;
                }
            if(count>=8)rows.AddRange(line);
        }
        switch(level)
        {
            case 0:Pane(75,84,80,93,111);break;
            case 1:
                // The 18-pixel cottage window spans two atlas rows.
                // Split on a mullion so each transmitting pixel lives once.
                Pane(60,73,78,95,111);
                Pane(74,78,78,95,111);
                break;
            case 2:case 3:
                Pane(65,80,81,93,110);
                Pane(132,141,81,93,110);
                break;
        }
        return rows.Count==0?Empty:new(rows.ToArray());
    }

    // The direction is in physical coordinates. Convert the slope to the
    // same vertical units as the mesh before intersecting the wall.
    internal const string Shader=@"
uniform sampler2D paneMap;
uniform int panes;
uniform vec3 wallSlope;
// Sun points above the horizon. Its vertical slope changes sign at
// the cutaway front wall. Only the room-facing half-space receives.
float paneSide(){return wallSlope.z<0.?-1.:1.;}
// Integrate a one-texel footprint without filtering between atlas rows.
float paneTexel(vec2 t,float row) {
    if(t.x<0. || t.y<0. || t.x>=16. || t.y>=32.)return 0.;
    return SAMPLE(paneMap,vec2((1.5+t.x+16.*t.y)/513.,row)).r;
}
float throughPane(vec3 point,bool caster) {
    if(panes==0)return 1.;
    float coverage=0.;
    for(int i=0;i<panes;i++) {
        float row=(float(i)+.5)/float(panes);
        vec4 origin=SAMPLE(paneMap,vec2(.5/513.,row));
        float dy=point.y-origin.y;
        float inside=dy*paneSide();
        if(caster ? inside>origin.w+.01 : inside<=origin.w+.01)continue;
        vec3 hit=point+dy*wallSlope;
        vec2 uv=vec2(hit.x-origin.x,origin.z-hit.z);
        // Clip the exterior wall and frame from the sun depth pass only.
        // The transmitting pixels below supply the exact aperture. Other
        // objects between the pane and the receiver still cast shadows.
        float pad=caster?1.:.5;
        if(uv.x< -pad || uv.x>=16.+pad || uv.y< -pad || uv.y>=32.+pad)continue;
        if(caster)return 1.;
        vec2 t=floor(uv-.5),f=fract(uv-.5);
        coverage=max(coverage,mix(mix(paneTexel(t,row),paneTexel(t+vec2(1.,0.),row),f.x),
            mix(paneTexel(t+vec2(0.,1.),row),paneTexel(t+vec2(1.),row),f.x),f.y));
    }
    return coverage;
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
