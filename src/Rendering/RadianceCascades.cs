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

    internal const string SenderLobe=@"
// Evaluate the sender toward this receiver rather than toward the camera.
// Bound the power-cosine lobe to the angular resolution of the probes.
float scatterLobe(vec4 lobe,vec3 outgoingDir) {
    float gloss=min(1.,length(lobe.xyz));
    float alignment=clamp(dot(outgoingDir,lobe.xyz)/max(.0001,gloss),0.,1.);
    float exponent=1.+15.*gloss*gloss;
    float distribution=(1.+.5*exponent)*pow(alignment,exponent);
    return mix(1.,distribution,gloss*mix(.04,1.,lobe.w));
}
";

    // Apply the hue-preserving display response after merging all intervals.
    // Never feed this gain back into the raw radiance or probe readback.
    internal const string Response=@"
float bounceResponse(vec3 rgb) {
    return 1./(.36+2.12*max(rgb.x,max(rgb.y,rgb.z)));
}
";

    // GLSL 1.20 + EXT_gpu_shader4 and 1.50 share this path. RGB is incoming
    // radiance, alpha is remaining transmittance (including a black hit).
    internal const string Fragment=Response+@"
uniform sampler2D chartGeometry, exitance, frontDepth, parent, reflection, parentDirection;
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
vec4 directionAt(vec2 c,float binIndex,float side) {
    return SAMPLE(parentDirection,(vec2(binIndex*side,0.)+c+.5)/patchInfo.zw);
}
float powerOf(vec3 c){return dot(c,vec3(.2126,.7152,.0722));}
"+SenderLobe+RoomTransport.Shader+@"
// In the art projection a front trim can cover the floor several tiles
// behind it. Confirm high silhouettes at the actual world sample before
// stopping a ray. Retain the full cutaway geometry for real shadows.
bool blocked(vec2 at,float height){
    vec2 uv=(at+.625)/layoutInfo.xy;
    float z=(.5-SAMPLE(frontDepth,uv).r)*(2.*layoutInfo.w);
    if(z<=height+1.)return false;
    if(enclosed==0)return true;
    return roomTop(uv*layoutInfo.xy*4.+vec2(0.,height),height)>height+1.;
}
vec3 returned(vec2 c,vec3 ray,float d2,float weight,inout vec4 moment) {
    if(weight<=0.)return vec3(0.);
    vec2 uv=(c+.5)/layoutInfo.xy;
    vec3 dir=ray*inversesqrt(max(.001,d2));
    float response=scatterLobe(SAMPLE(reflection,uv),-dir);
    vec3 rgb=SAMPLE(exitance,uv).rgb*(weight*response);
    moment+=vec4(dir,1.)*powerOf(rgb);
    return rgb;
}
vec3 physical(vec2 d,float dz) {
    return vec3(4.*d.x,4.*d.y+dz,layoutInfo.z*dz);
}
// At a change of tangent plane the surfaces exchange diffuse energy.
// Stop at the first face even when its pigment or incident light is black.
// A same-plane run is transparent and can continue into the next interval.
vec4 march(vec2 cell,vec4 receiver,vec2 direction,out vec4 moment) {
    moment=vec4(0.);
    // The parent probe may sit half a pitch nearer an obstacle. Check
    // the shared boundary as well, so interpolation cannot skip a thin
    // blocker between two levels. Only the interval itself adds light.
    if(layerInfo.x>1.) {
        vec2 seam=cell+direction*(rangeInfo.x-layerInfo.x*.5);
        if(blocked(seam,max(receiver.w,plane(floor(seam+.5)).w)))return vec4(0.);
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
        if(blocked(p,max(receiver.w,hit.w)))return vec4(0.);
        bool edge=dot(hit.xyz,receiver.xyz)<.84;
        if(edge || above>1.5 || abs(hit.w-receiver.w)>2. && toward<0.) {
            float transfer=max(above,0.)*max(toward,0.)/max(.01,d2);
            vec3 light=vec3(0.);
            // Conversely a wall ray first reaches the strip of floor
            // directly at its foot. Integrate the remaining downward
            // elevations along this azimuth. Stop at a step, obstacle or
            // change of plane, including dark geometry between samples.
            if(receiver.z<.4 && hit.z>.9 && ray.z<0. && direction.y>0.) {
                float height=-ray.z;
                for(int j=0;j<=12;j++) {
                    if(i+float(j)>23.)break;
                    vec2 q=c+direction*float(j);
                    if(any(lessThan(q,vec2(0.))) || any(greaterThanEqual(q,layoutInfo.xy)))break;
                    vec4 floorFace=plane(q);
                    if(floorFace.z<.9 || abs(hit.w-floorFace.w)>1.)break;
                    if(j>0) {
                        vec2 mid=q-direction*.5;
                        if(blocked(mid,hit.w))break;
                    }
                    vec3 v=physical(q-cell,floorFace.w-receiver.w);
                    float dd=max(1.,dot(v,v));
                    float exchange=max(0.,dot(receiver.xyz,v))*max(0.,dot(floorFace.xyz,-v))/dd;
                    float width=min(1.,4.*height/dd);
                    light+=returned(q,v,dd,exchange*width/(1.+dd/2000.),moment);
                }
            }
            else light=returned(c,ray,d2,transfer/(1.+d2/950.),moment);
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
                    light+=returned(higher,v,dd,geometry*width/(1.+dd/2000.),moment);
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
vec4 extend(vec2 local,vec4 receiver,float binIndex,out vec4 moment) {
    moment=vec4(0.);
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
        moment+=(directionAt(sampleCell,binIndex*2.,side)+directionAt(sampleCell,binIndex*2.+1.,side))*(.5*w);
    }
    moment/=max(.00001,norm);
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
        if(blocked(cell+.5*d,max(receiver.w,hit.w)))continue;
        vec4 lit=SAMPLE(exitance,(c+.5)/layoutInfo.xy);
        sum+=lit.rgb*sqrt(slope*lit.a);
    }
    return sum*(.8/4.);
}
void main() {
    vec2 pixel=floor(gl_FragCoord.xy);
    // Retain the merged angular mean for inspection before this patch's
    // ping-pong buffers are reused. Alpha zero is reserved for pending work.
    if(rangeInfo.z==7.) {
        vec2 local=pixel-patchInfo.xy/layerInfo.x;
        vec4 mean=vec4(0.);
        for(int j=0;j<int(layerInfo.y);j++)
            mean+=intervalAt(local,float(j),layerInfo.z);
        mean/=layerInfo.y;
        MULT=vec4(mean.rgb,1.+clamp(1.-mean.a,0.,1.));
        return;
    }
    if(rangeInfo.z==6.) {
        vec3 p=vec3((pixel+.5)*roomGrid.x,roomGrid.y);
        MULT=vec4(apertureView(p,vec3(0.,0.,-1.)),0.);return;
    }
    if(rangeInfo.z==5.){ MULT=traceRoomRoutes(pixel);return; }
    if(rangeInfo.z==2.){ MULT=toCeiling(pixel);return; }
    if(rangeInfo.z>2.){ MULT=spreadCeiling(pixel);return; }
    if(rangeInfo.z>0.) {
        vec2 local=pixel-patchInfo.xy;
        vec3 total=vec3(0.);
        vec4 moment=vec4(0.);
        float cover=0.;
        for(int j=0;j<8;j++) {
            vec4 interval=intervalAt(local,float(j),layerInfo.z);
            total+=interval.rgb;
            // The merged transmittance already includes all farther bins.
            // Retain the blocked fraction independently of sky brightness.
            cover+=1.-interval.a;
            moment+=directionAt(local,float(j),layerInfo.z);
        }
        // Each bin covers an eighth of the horizon. Preserve low energy
        // color bleed and roll off concentrated highlights without clipping hue.
        moment*=3.4/8.;
        vec3 irradiance=total*(3.4/8.)+reliefBounce(pixel);
        if(enclosed>=2)irradiance+=fromCeiling(pixel,moment);
        // Lift the weak, broad return while bounding even the hottest
        // torch cluster below half the intensity of a white receiver.
        float response=bounceResponse(irradiance);
        MULT=vec4(irradiance*response,clamp(cover/8.,0.,1.));
        // Relief is diffuse. Filter premultiplied moments with the same
        // response and history weights as RGB before normalizing.
        ADD=vec4(moment.xyz,powerOf(irradiance))*response;
        return;
    }
    float binIndex=floor(pixel.x/layerInfo.z);
    vec2 local=vec2(pixel.x-binIndex*layerInfo.z,pixel.y);
    vec2 cell=patchInfo.xy+local*layerInfo.x;
    if(any(greaterThanEqual(cell,layoutInfo.xy))){MULT=vec4(0.,0.,0.,1.);ADD=vec4(0.);return;}
    float angle=6.2831853*(binIndex+.5)/layerInfo.y;
    vec4 receiver=plane(cell);
    vec4 moment;
    vec4 nearPart=march(cell,receiver,vec2(cos(angle),sin(angle)),moment);
    if(nearPart.a>0. && layerInfo.w>0.) {
        vec4 farther;
        vec4 farPart=extend(local,receiver,binIndex,farther);
        moment+=nearPart.a*farther;
        nearPart=vec4(nearPart.rgb+nearPart.a*farPart.rgb,nearPart.a*farPart.a);
    }
    MULT=nearPart;ADD=moment;
}";
}

internal sealed unsafe partial class ShadowDevice
{
    readonly Image intervalsA=new(),intervalsB=new(),resolved=new();
    readonly Image directionsA=new(),directionsB=new(),resolvedDirection=new();
    readonly LayerCache frontChart=new(),overhead=new();
    readonly Image ceilingMap=new(),ceilingScratch=new(),roomRoutes=new(),openings=new();
    readonly Image outsideMap=new(),roomReflect=new();
    OutsideGround.SunPatch? routedGround;
    (Vector3 Sky,Vector3 Ground)? daylightKey;
    int groundTransform,exteriorWalls;
    bool roomReturn,overheadValid,routesReady;
    internal int RoutePasses {get;private set;}
    int roomParam,fillParam,sunParam,skyParam,groundParam,openingCount,ceilingGrid,ceilingOrigin;
    int chamberTile,chamberTable,chamberGrid;
    (int X,int Y,Vector3 Fill)? ceilingKey;
    internal int CeilingSolves {get;private set;}
    readonly HashSet<(int X,int Y)> dirtyDirect=new();
    uint intervalProgram;
    int layerParams,patchParams,rangeParams,gridParams;
    internal int RadiancePasses {get;private set;}
    internal long CascadeBytes=>16L*(intervalsA.W*intervalsA.H+intervalsB.W*intervalsB.H+resolved.W*resolved.H)
        +4L*frontChart.Depth.W*frontChart.Depth.H+4L*overhead.Depth.W*overhead.Depth.H
        +16L*ceilingMap.W*ceilingMap.H+8L*roomRoutes.W*roomRoutes.H+8L*roomReflect.W*roomReflect.H+16L*openings.W*openings.H
        +32L*wallLight.W*wallLight.H+16L*outsideMap.W*outsideMap.H+16L*daylightSamples.W*daylightSamples.H;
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
        number(Location(intervalProgram,"reflection"),14);
        number(Location(intervalProgram,"parentDirection"),15);
        number(Location(intervalProgram,"roomDepth"),6);
        number(Location(intervalProgram,"frontReturn"),13);
        wallGrid=Location(intervalProgram,"frontGrid");
        number(Location(intervalProgram,"ceilingMap"),2);
        number(Location(intervalProgram,"roomRoutes"),4);
        number(Location(intervalProgram,"exteriorTex"),0);
        groundTransform=Location(intervalProgram,"mapTransform");
        exteriorWalls=Location(intervalProgram,"exteriorWalls");
        number(Location(intervalProgram,"daylight"),8);
        number(Location(intervalProgram,"landSun"),1);
        number(Location(intervalProgram,"actorSun"),3);
        daylightInfo=Location(intervalProgram,"daylightInfo");
        number(Location(intervalProgram,"lightTable"),7);
        number(Location(intervalProgram,"chamberDepth"),5);
        chamberTile=Location(intervalProgram,"tileGrid");
        chamberTable=Location(intervalProgram,"tableSize");
        chamberGrid=Location(intervalProgram,"chamberGrid");
        roomParam=Location(intervalProgram,"enclosed");
        fillParam=Location(intervalProgram,"roomFill");
        sunParam=Location(intervalProgram,"roomSun");
        skyParam=Location(intervalProgram,"roomSky");
        groundParam=Location(intervalProgram,"roomGround");
        openingCount=Location(intervalProgram,"openings");
        ceilingGrid=Location(intervalProgram,"roomGrid");
        ceilingOrigin=Location(intervalProgram,"roomOrigin");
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
        Allocate(directionsA,intervalsA.W,intervalsA.H,false);
        Allocate(directionsB,intervalsB.W,intervalsB.H,false);
        Allocate(resolvedDirection,geometry.W,geometry.H,false);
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
        // These bindings must be complete on GL 3.2 even outdoors.
        Unit(6);
        if(!roomReturn && data.World?.Frame.Indoors!=true){bindTexture(Texture,field.Id);return;}
        if(roomReturn)
        {
            Allocate(roomRoutes,geometry.W,geometry.H,false);
            Allocate(roomReflect,RoomTransport.Count(geometry.W),RoomTransport.Count(geometry.H),false);
        }
        int nx=Math.Min(RoomTransport.Count(geometry.W)+4,RoomTransport.Width);
        int ny=Math.Min(RoomTransport.Count(geometry.H)+4,RoomTransport.Rows);
        Allocate(ceilingMap,nx,ny,false);
        Allocate(ceilingScratch,nx,ny,false);
        if(!overheadValid || overhead.Depth.W!=w || overhead.Depth.H!=h || !overhead.Uses(data.Scale,data.Landscape))
        {
            use(depthProgram);
            ((delegate* unmanaged<uint,void>)gl.Get("EnableVertexAttribArray"))(0);
            ((delegate* unmanaged<uint,void>)gl.Get("Enable"))(0x0B71);
            ((delegate* unmanaged<uint,void>)gl.Get("DrawBuffer"))(0);
            DepthTarget(overhead,data.Scale,data.Landscape,w,h);
            overheadValid=true;
            ceilingKey=null;
            routesReady=false;
            const float tilt=2f/RoomTransport.Height;
            var view=new LightView(new(2f/w,0,2*tilt/w,-1),new(0,2f/h,-.25f/h,-1),
                new(0,0,-1f/HalfDepth,0),Vector4.UnitW);
            Render(view,0,0,w,h,data.Landscape);
            attach(Framebuffer,0x8D00,Texture,0,0);
            ((delegate* unmanaged<uint,void>)gl.Get("Disable"))(0x0B71);
        }
        bindTexture(Texture,overhead.Depth.Id);
    }

    void PrepareCeiling(GpuFrame data,int x,int y)
    {
        Unit(13);bindTexture(Texture,wallRows>0?wallLight.Id:field.Id);
        triple(wallGrid,wallLight.W,wallRows,WallBand);
        four(ceilingGrid,RoomTransport.Pitch,data.LightingRoof,ceilingMap.W,ceilingMap.H);
        // The moving lamp depth texture is only needed for the final
        // composite. Reuse its sampler for indoor static paths.
        Unit(4);
        if(!routesReady)
        {
            bindTexture(Texture,field.Id);
            // Both sides admit diffuse daylight, even at solar noon when
            // no direct beam goes through the walls. Cache visibility once.
            var glass=new List<WindowLight.Opening>();
            if(data.World is { } scene && !data.Sky.Underground)
            {
                scene.Windows.AddOpenings(glass,false);
                scene.Frame.World.FrontGlass.AddOpenings(glass,true);
            }
            number(openingCount,glass.Count);
            if(glass.Count>0)
            {
                Unit(2);
                Allocate(openings,2,glass.Count,false);
                fixed(WindowLight.Opening* samples=glass.ToArray())
                    ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                        (Texture,0,0,0,openings.W,openings.H,RGBA,Float,samples);
                Unit(4);
            }
            triple(rangeParams,0,0,5);
            DrawProbe(0,0,geometry.W,geometry.H,-1,roomRoutes);
            routesReady=true;
            daylightKey=null;
            RoutePasses++;
        }
        Unit(4);bindTexture(Texture,roomRoutes.Id);
        if(!ReferenceEquals(routedGround,data.Yard) || daylightKey!=(data.Sky.WindowSky,data.Sky.WindowGround))
        {
            // Only the downward rays through the openings need refreshing.
            // The indoor triangle links are independent of exterior light.
            Unit(0);
            if(data.Yard is { Ground:var land } yard)
            {
                if(!ReferenceEquals(yard,routedGround))
                {
                    Allocate(outsideMap,land.Width,land.Height,false);
                    fixed(Vector4* pixels=yard.Texels)
                        ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                            (Texture,0,0,0,land.Width,land.Height,RGBA,Float,pixels);
                }
                else bindTexture(Texture,outsideMap.Id);
            }
            else bindTexture(Texture,field.Id);
            routedGround=data.Yard;
            var map=routedGround?.Ground.Transform??default;
            four(groundTransform,map.X,map.Y,map.Z,map.W);
            var edges=routedGround?.Ground.Walls??default;
            triple(exteriorWalls,edges.X,edges.Y,0);
            var sky=data.Sky.WindowSky;
            var ground=data.Sky.WindowGround;
            triple(skyParam,sky.X,sky.Y,sky.Z);
            triple(groundParam,ground.X,ground.Y,ground.Z);
            Unit(2);bindTexture(Texture,openings.Id==0?field.Id:openings.Id);
            triple(rangeParams,0,0,6);
            DrawProbe(0,0,roomReflect.W,roomReflect.H,-1,roomReflect);
            daylightKey=(sky,ground);
            ceilingKey=null;
        }
        Unit(0);bindTexture(Texture,roomReflect.Id);
        // The same lit ceiling can serve adjacent floor patches.
        // Any new outgoing light, layout or room ambient invalidates it.
        int u=RoomTransport.Origin(x,geometry.W,ceilingMap.W);
        int v=RoomTransport.Origin(y,geometry.H,ceilingMap.H);
        var fill=data.Ambient*.30f;
        if(ceilingKey!=(u,v,fill))
        {
            BindDaylight();
            triple(ceilingOrigin,u,v,0);
            triple(fillParam,fill.X,fill.Y,fill.Z);
            var sun=data.Windows.Count>0?data.Sky.Beam:Vector3.Zero;
            triple(sunParam,sun.X,sun.Y,sun.Z);
            // No interval parent exists during the ceiling solve. Reuse
            // its direction sampler for the already shadow-tested floor.
            Unit(15);bindTexture(Texture,spread.Id);
            Unit(10);bindTexture(Texture,albedo.Id);
            Unit(2);bindTexture(Texture,field.Id);
            triple(rangeParams,0,0,2);
            DrawProbe(0,0,ceilingMap.W,ceilingMap.H,-1,ceilingMap);
            bindTexture(Texture,ceilingMap.Id);
            for(int i=0;i<RoomTransport.Steps;i++)
            {
                triple(rangeParams,0,0,3);
                DrawProbe(0,0,ceilingMap.W,ceilingMap.H,-1,ceilingScratch);
                bindTexture(Texture,ceilingScratch.Id);
                triple(rangeParams,0,0,4);
                DrawProbe(0,0,ceilingMap.W,ceilingMap.H,-1,ceilingMap);
                bindTexture(Texture,ceilingMap.Id);
            }
            ceilingKey=(u,v,fill);
            CeilingSolves++;
        }
        else { Unit(2);bindTexture(Texture,ceilingMap.Id); }
    }

    void TraceIntervals(GpuFrame data,int x,int y,int w,int h)
    {
        // Ceiling transport may span two patches. Shade each overlapping
        // block once before tracing so no cell reads a stale source.
        int halo=roomReturn?2:1;
        Unit(11);bindTexture(Texture,albedo.Id);
        for(int j=y/PatchSize-halo;j<=y/PatchSize+halo;j++)
        for(int i=x/PatchSize-halo;i<=x/PatchSize+halo;i++)
        {
            if(!dirtyDirect.Remove((i,j)))continue;
            ceilingKey=null;
            int u=i*PatchSize,v=j*PatchSize;
            DrawProbe(u,v,Math.Min(PatchSize,geometry.W-u),Math.Min(PatchSize,geometry.H-v),0,spread,outgoing,scattered);
        }
        bindTexture(Texture,outgoing.Id);
        use(intervalProgram);
        // Probe lighting uses unit 12 for moving casters. Every interval pass
        // needs the landscape depth again, including outdoor and repeat patches.
        Unit(12);bindTexture(Texture,frontChart.Depth.Id);
        four(gridParams,geometry.W,geometry.H,data.Scale.ZScale,HalfDepth);
        four(patchParams,x,y,intervalsA.W,intervalsA.H);
        Unit(14);bindTexture(Texture,scattered.Id);
        bool chamber=roomReturn && data.Sky.Underground && data.Fixtures.Count>0;
        number(roomParam,chamber?3:roomReturn?2:data.World?.Frame.Indoors==true?1:0);
        if(chamber)
        {
            four(chamberTile,tiles.Left,tiles.Top,tiles.Width,tiles.Height);
            triple(chamberTable,listMap.W,listMap.H,FixtureTiles.Side);
            triple(chamberGrid,columns,rows,side);
        }
        if(roomReturn){PrepareCeiling(data,x,y);InspectCeiling(x,y);}
        Image input=intervalsA,output=intervalsB;
        Image inDir=directionsA,outDir=directionsB;
        for(int l=RadianceCascades.Levels-1;l>=0;l--)
        {
            int side=RadianceCascades.Side(l),rays=RadianceCascades.Rays(l);
            four(layerParams,RadianceCascades.Pitch(l),rays,side,l+1<RadianceCascades.Levels?RadianceCascades.Side(l+1):0);
            triple(rangeParams,RadianceCascades.Start(l),RadianceCascades.End(l),0);
            Unit(10);bindTexture(Texture,input.Id);
            Unit(15);bindTexture(Texture,inDir.Id);
            DrawProbe(0,0,side*rays,side,-1,output,outDir);
            InspectInterval(output,l,x,y);
            (input,output)=(output,input);
            (inDir,outDir)=(outDir,inDir);
            if(ProbeGridsActive)
            {
                // Only publish owned probes. Parent halo cells overlap
                // adjacent patches and must never replace their samples.
                int pitch=RadianceCascades.Pitch(l);
                Unit(10);bindTexture(Texture,input.Id);
                triple(rangeParams,0,0,7);
                DrawProbe(x/pitch,y/pitch,(w+pitch-1)/pitch,(h+pitch-1)/pitch,-1,probeGrids[l]);
            }
            RadiancePasses++;
        }
        Unit(10);bindTexture(Texture,input.Id);
        Unit(15);bindTexture(Texture,inDir.Id);
        triple(rangeParams,0,0,1);
        DrawProbe(x,y,w,h,-1,resolved,resolvedDirection);
        if(roomReturn)
        {
            // A translucent pose needs both depth channels and the tint.
            // Restore the same samplers used on frames with no probe work.
            Unit(0);bindTexture(Texture,fires.Count==0?field.Id:fireChart.Id);
            Unit(2);bindTexture(Texture,sunPose.Samples.Id);
            Unit(4);bindTexture(Texture,lampPose.Samples.Id);
            Unit(3);bindTexture(Texture,lampLand.Depth.Id);
            Unit(8);bindTexture(Texture,HasCursorField(data) && chartVersion>=0?cursorChart.Id:field.Id);
        }
        Unit(10);bindTexture(Texture,albedo.Id);
        Unit(14);bindTexture(Texture,resolvedDirection.Id);
        Unit(15);bindTexture(Texture,finishes.Id);
        use(probeProgram);
        Unit(12);bindTexture(Texture,fixturePose.Samples.Id);
        if(roomReturn)BindWindows(data,probePanes);
    }
}
