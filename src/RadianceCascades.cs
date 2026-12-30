using System.Numerics;

namespace StardewPBR;

// Two-dimensional radiance intervals in the fixed artwork projection. A probe
// is anchored at its physical surface, never at the display camera. March
// increasing, contiguous ranges and merge back to front before integration.
internal static class RadianceCascades
{
    internal const int Levels=4, BaseRays=8, Block=32;
    internal static int Pitch(int layer)=>1<<layer;
    internal static int Rays(int layer)=>BaseRays<<layer;
    internal static int End(int layer)=>3*Pitch(layer)-1;
    internal static int Start(int layer)=>layer==0?1:End(layer-1)+1;
    // A positive guard row/column gives every fine cell all four neighbours.
    // All lattices align at the origin of a block, even at cropped edges.
    internal static int Side(int layer)=>Block/Pitch(layer)+(layer==0?0:1);
    internal static int Width=>Side(Levels-1)*Rays(Levels-1);
    // Farthest march, spatial interpolation, wall strip integration and
    // the final bilinear gather. Only the strip needs extra vertical reach.
    internal const int FaceSamples=5;
    internal static int Margin=>4*(End(Levels-1)+Pitch(Levels-1)+FaceSamples+1);

    // GLSL 1.20 + EXT_gpu_shader4 and 1.50 share this path. RGB is incoming
    // radiance, alpha is remaining transmittance (including a black hit).
    internal const string Fragment=@"
uniform sampler2D chartGeometry, exitance, frontDepth, parent;
uniform vec4 layoutInfo; // grid width, height, z scale, depth half range
uniform vec4 patchInfo;  // global corner, scratch width and height
uniform vec4 layerInfo;  // pitch, directions, probes/axis, parent probes/axis
uniform vec3 rangeInfo;  // first sample, last sample, resolve mode
vec4 plane(vec2 c) {
    return SAMPLE(chartGeometry,(c+.5)/layoutInfo.xy);
}
vec4 intervalAt(vec2 c,float binIndex,float side) {
    return SAMPLE(parent,(vec2(binIndex*side,0.)+c+.5)/patchInfo.zw);
}
vec3 physical(vec2 d,float dz) {
    return vec3(4.*d.x,4.*d.y+dz,layoutInfo.z*dz);
}
// At a change of tangent plane the surfaces exchange diffuse energy.
// Stop at the first face even when its pigment or incident light is black.
// A same-plane run is transparent and can continue into the next interval.
vec4 march(vec2 cell,vec4 receiver,vec2 direction) {
    // The parent probe may sit half a pitch nearer an obstacle. Check
    // the shared boundary as well, so interpolation cannot skip a thin
    // blocker between two levels. Only the interval itself adds light.
    if(layerInfo.x>1.) {
        vec2 seam=cell+direction*(rangeInfo.x-layerInfo.x*.5);
        float z=(.5-SAMPLE(frontDepth,(seam+.625)/layoutInfo.xy).r)*(2.*layoutInfo.w);
        if(z>receiver.w+1. && z>plane(floor(seam+.5)).w+1.)return vec4(0.);
    }
    for(float i=rangeInfo.x;i<=rangeInfo.y;i+=1.) {
        vec2 offset=floor(direction*i+.5);
        vec2 c=cell+offset;
        if(any(lessThan(c,vec2(0.))) || any(greaterThanEqual(c,layoutInfo.xy)))return vec4(0.,0.,0.,1.);
        vec4 hit=plane(c);
        vec3 ray=physical(offset,hit.w-receiver.w);
        float d2=dot(ray,ray);
        float above=dot(ray,receiver.xyz);
        float toward=dot(-ray,hit.xyz);
        // Sample the same landscape triangles between chart centres. Thin
        // screens missed by both centres must still stop distant radiance.
        vec2 p=cell+direction*(i-.5);
        float z=(.5-SAMPLE(frontDepth,(p+.625)/layoutInfo.xy).r)*(2.*layoutInfo.w);
        if(z>max(receiver.w,hit.w)+1.0)return vec4(0.);
        bool edge=dot(hit.xyz,receiver.xyz)<.84;
        if(edge || above>1.5 || abs(hit.w-receiver.w)>2. && toward<0.) {
            vec3 incident=SAMPLE(exitance,(c+.5)/layoutInfo.xy).rgb;
            float transfer=max(above,0.)*max(toward,0.)/max(.01,d2);
            vec3 light=incident*transfer/(1.+d2/950.);
            // Conversely a wall ray first reaches the strip of floor
            // directly at its foot. Integrate the remaining downward
            // elevations along this azimuth. Stop at a step, obstacle or
            // change of plane, including dark geometry between samples.
            if(receiver.z<.4 && hit.z>.9 && ray.z<0. && direction.y>0.) {
                light=vec3(0.);
                float height=-ray.z;
                for(int j=0;j<=12;j++) {
                    if(i+float(j)>23.)break;
                    vec2 q=c+direction*float(j);
                    if(any(lessThan(q,vec2(0.))) || any(greaterThanEqual(q,layoutInfo.xy)))break;
                    vec4 floorFace=plane(q);
                    if(floorFace.z<.9 || abs(hit.w-floorFace.w)>1.)break;
                    if(j>0) {
                        vec2 mid=q-direction*.5;
                        float top=(.5-SAMPLE(frontDepth,(mid+.625)/layoutInfo.xy).r)*(2.*layoutInfo.w);
                        if(top>hit.w+1.)break;
                    }
                    vec3 v=physical(q-cell,floorFace.w-receiver.w);
                    float dd=max(1.,dot(v,v));
                    float exchange=max(0.,dot(receiver.xyz,v))*max(0.,dot(floorFace.xyz,-v))/dd;
                    float width=min(1.,4.*height/dd);
                    light+=SAMPLE(exitance,(q+.5)/layoutInfo.xy).rgb*exchange*width/(1.+dd/2000.);
                }
            }
            // A horizontal ray sees the foot of a wall first. Integrate
            // the rest of that same face in elevation, without crossing
            // a silhouette, gap or bend into a different surface. One
            // stored Z unit projects one texel upward in the art chart.
            if(hit.z<.4 && receiver.z>.8 && above>0. && toward>0.) {
                for(int j=1;j<=STRIPS;j++) {
                    vec2 higher=c-vec2(0.,float(j));
                    if(higher.y<0.)break;
                    vec4 strip=plane(higher);
                    if(dot(hit.xyz,strip.xyz)<.94 || abs(strip.w-hit.w-4.*float(j))>1.5)break;
                    vec3 v=physical(higher-cell,strip.w-receiver.w);
                    float dd=dot(v,v);
                    float geometry=max(dot(v,receiver.xyz),0.)*max(dot(-v,strip.xyz),0.)/max(.01,dd);
                    // Width of this strip in elevation shrinks with range.
                    float width=min(1.,4.*layoutInfo.z*inversesqrt(max(1.,dd)));
                    light+=SAMPLE(exitance,(higher+.5)/layoutInfo.xy).rgb*geometry*width/(1.+dd/2000.);
                }
            }
            return vec4(light,0.);
        }
    }
    return vec4(0.,0.,0.,1.);
}
// A bin subtends exactly the union of its two children in the next,
// angularly finer, cascade. Interpolate only between compatible surfaces.
// A disocclusion has no known continuation, never borrow across a wall.
vec4 extend(vec2 local,vec4 receiver,float binIndex) {
    float side=layerInfo.w;
    vec2 uv=local*.5,base=floor(uv),f=fract(uv);
    vec4 sum=vec4(0.);
    float norm=0.;
    for(int j=0;j<4;j++) {
        vec2 bit=vec2(mod(float(j),2.),floor(float(j)*.5));
        vec2 wt=mix(1.-f,f,bit);
        float w=wt.x*wt.y;
        if(w<=0.)continue;
        vec2 sampleCell=base+bit;
        vec2 sourceCell=patchInfo.xy+sampleCell*(2.*layerInfo.x);
        if(any(greaterThanEqual(sourceCell,layoutInfo.xy)))continue;
        vec4 surface=plane(sourceCell);
        vec3 delta=physical((sampleCell*2.-local)*layerInfo.x,surface.w-receiver.w);
        if(dot(surface.xyz,receiver.xyz)<.9 || abs(dot(delta,receiver.xyz))>1.5)continue;
        vec4 l=intervalAt(sampleCell,binIndex*2.,side);
        vec4 r=intervalAt(sampleCell,binIndex*2.+1.,side);
        sum+=(l+r)*(.5*w);norm+=w;
    }
    return norm>0.?sum/norm:vec4(0.,0.,0.,1.);
}
// Sub-probe creases are absent from the triangle horizon. Approximate
// their local form factor from both normal maps, gathering only adjacent
// illuminated pigment on the same plane. Never read the bounce field.
vec3 reliefBounce(vec2 cell) {
    float slope=SAMPLE(exitance,(cell+.5)/layoutInfo.xy).a;
    if(slope<=.001)return vec3(0.);
    vec4 receiver=plane(cell);
    vec3 sum=vec3(0.);
    vec2 stepDir=vec2(1.,0.);
    for(int i=0;i<4;i++) {
        vec2 d=stepDir;
        stepDir=vec2(-d.y,d.x);
        vec2 c=cell+d;
        if(any(lessThan(c,vec2(0.))) || any(greaterThanEqual(c,layoutInfo.xy)))continue;
        vec4 hit=plane(c);
        if(dot(hit.xyz,receiver.xyz)<.97 || abs(dot(physical(d,hit.w-receiver.w),receiver.xyz))>1.)continue;
        float z=(.5-SAMPLE(frontDepth,(cell+.5*d+.625)/layoutInfo.xy).r)*(2.*layoutInfo.w);
        if(z>max(receiver.w,hit.w)+1.)continue;
        vec4 lit=SAMPLE(exitance,(c+.5)/layoutInfo.xy);
        sum+=lit.rgb*sqrt(slope*lit.a);
    }
    return sum*(.8/4.);
}
void main() {
    vec2 pixel=floor(gl_FragCoord.xy);
    if(rangeInfo.z>0.) {
        vec2 local=pixel-patchInfo.xy;
        vec3 total=vec3(0.);
        for(int j=0;j<8;j++)total+=intervalAt(local,float(j),layerInfo.z).rgb;
        // Each bin covers an eighth of the horizon. Preserve low energy
        // color bleed and roll off concentrated highlights without clipping hue.
        vec3 irradiance=total*(3.4/8.)+reliefBounce(pixel);
        float peak=max(irradiance.x,max(irradiance.y,irradiance.z));
        // Lift the weak, broad return while bounding even the hottest
        // torch cluster below half the intensity of a white receiver.
        MULT=vec4(irradiance/(.36+2.12*peak),1.);
        return;
    }
    float binIndex=floor(pixel.x/layerInfo.z);
    vec2 local=vec2(pixel.x-binIndex*layerInfo.z,pixel.y);
    vec2 cell=patchInfo.xy+local*layerInfo.x;
    if(any(greaterThanEqual(cell,layoutInfo.xy))){MULT=vec4(0.,0.,0.,1.);return;}
    float angle=6.2831853*(binIndex+.5)/layerInfo.y;
    vec4 receiver=plane(cell);
    vec4 nearPart=march(cell,receiver,vec2(cos(angle),sin(angle)));
    if(nearPart.a>0. && layerInfo.w>0.) {
        vec4 farPart=extend(local,receiver,binIndex);
        nearPart=vec4(nearPart.rgb+nearPart.a*farPart.rgb,nearPart.a*farPart.a);
    }
    MULT=nearPart;
}";
}

internal sealed unsafe partial class ShadowDevice
{
    readonly Image intervalsA=new(),intervalsB=new(),resolved=new();
    readonly LayerCache frontChart=new();
    readonly HashSet<(int X,int Y)> dirtyDirect=new();
    uint intervalProgram;
    int layerParams,patchParams,rangeParams,gridParams;
    internal int RadiancePasses {get;private set;}
    internal long CascadeBytes=>8L*(intervalsA.W*intervalsA.H+intervalsB.W*intervalsB.H+resolved.W*resolved.H)
        +4L*frontChart.Depth.W*frontChart.Depth.H;
    const float HalfDepth=2048f;
    bool frontValid;
    void InitializeIntervals(string output)
    {
        intervalProgram=Link(GpuShader.Vertex,output+"#define STRIPS "+RadianceCascades.FaceSamples+"\n"+RadianceCascades.Fragment);
        use(intervalProgram);
        number(Location(intervalProgram,"chartGeometry"),9);
        number(Location(intervalProgram,"exitance"),11);
        number(Location(intervalProgram,"frontDepth"),12);
        number(Location(intervalProgram,"parent"),10);
        layerParams=Location(intervalProgram,"layerInfo");
        patchParams=Location(intervalProgram,"patchInfo");
        rangeParams=Location(intervalProgram,"rangeInfo");
        gridParams=Location(intervalProgram,"layoutInfo");
    }

    void PrepareIntervals(GpuFrame data)
    {
        Unit(12);
        Allocate(intervalsA,RadianceCascades.Width,PatchSize,false);
        Allocate(intervalsB,RadianceCascades.Width,PatchSize,false);
        Allocate(resolved,geometry.W,geometry.H,false);
        int w=geometry.W*4,h=geometry.H*4;
        // Native art camera. Larger Z wins at (X,Y-Z). Use a regular depth
        // attachment so even sub-probe-width triangles occlude a march.
        if(!frontValid || frontChart.Depth.W!=w || frontChart.Depth.H!=h || !frontChart.Uses(data.Scale,data.Landscape))
        {
            use(depthProgram);
            ((delegate* unmanaged<uint,void>)gl.Get("EnableVertexAttribArray"))(0);
            ((delegate* unmanaged<uint,void>)gl.Get("Enable"))(0x0B71);
            ((delegate* unmanaged<uint,void>)gl.Get("DrawBuffer"))(0);
            DepthTarget(frontChart,data.Scale,data.Landscape,w,h);
            var view=new LightView(new(2f/w,0,0,-1),new(0,2f/h,-2f/h,-1),
                new(0,0,-1f/HalfDepth,0),Vector4.UnitW);
            Render(view,0,0,w,h,data.Landscape);
            frontValid=true;
            attach(Framebuffer,0x8D00,Texture,0,0);
            ((delegate* unmanaged<uint,void>)gl.Get("Disable"))(0x0B71);
        }
        bindTexture(Texture,frontChart.Depth.Id);
    }

    void TraceIntervals(GpuFrame data,int x,int y,int w,int h)
    {
        // The outermost ray and all spatial interpolation taps fit inside a
        // one-block halo. Shade each dirty block once, including blocks that
        // overlap other pending jobs. Never sample partially updated sources.
        Unit(11);bindTexture(Texture,albedo.Id);
        for(int j=y/PatchSize-1;j<=y/PatchSize+1;j++)
        for(int i=x/PatchSize-1;i<=x/PatchSize+1;i++)
        {
            if(!dirtyDirect.Remove((i,j)))continue;
            int u=i*PatchSize,v=j*PatchSize;
            DrawProbe(u,v,Math.Min(PatchSize,geometry.W-u),Math.Min(PatchSize,geometry.H-v),0,spread,outgoing);
        }
        bindTexture(Texture,outgoing.Id);
        use(intervalProgram);
        four(gridParams,geometry.W,geometry.H,data.Scale.ZScale,HalfDepth);
        four(patchParams,x,y,intervalsA.W,intervalsA.H);
        Unit(10);
        Image input=intervalsA,output=intervalsB;
        for(int l=RadianceCascades.Levels-1;l>=0;l--)
        {
            int side=RadianceCascades.Side(l),rays=RadianceCascades.Rays(l);
            four(layerParams,RadianceCascades.Pitch(l),rays,side,l+1<RadianceCascades.Levels?RadianceCascades.Side(l+1):0);
            triple(rangeParams,RadianceCascades.Start(l),RadianceCascades.End(l),0);
            bindTexture(Texture,input.Id);
            DrawProbe(0,0,side*rays,side,-1,output);
            (input,output)=(output,input);
            RadiancePasses++;
        }
        bindTexture(Texture,input.Id);
        triple(rangeParams,0,0,1);
        DrawProbe(x,y,w,h,-1,resolved);
        bindTexture(Texture,albedo.Id);
        use(probeProgram);
    }
}
