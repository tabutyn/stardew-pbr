namespace StardewPBR;

// The cutaway art omits the ceiling. Estimate an unpainted diffuse return
// three tiles above indoor floors. This is a lighting boundary condition,
// never a visible surface or an extra shadow caster.
internal static class RoomTransport
{
    internal const int Height=48, Pitch=16, Steps=5;
    // Radius-two separable filters plus a ring of receiving taps.
    // Projections of raised receivers may be up to Height further south.
    internal const int Halo=(2*Steps+1)*Pitch;
    internal const int Width=(4*RadianceCascades.Block+2*Halo)/Pitch;
    internal const int Rows=Width+Height/Pitch;
    internal const int Margin=Halo+Pitch+Height;

    // Clip padded room edges while keeping two uncovered texels for
    // the separable filter. All origins stay on the same patch lattice.
    internal static int Count(int cells)=>(cells*4+Pitch-1)/Pitch;
    internal static int Origin(int cell,int extent,int size)=>
        Math.Clamp(cell*4-Halo,-2*Pitch,(Count(extent)+2-size)*Pitch);

    internal const string Shader=GpuShader.Lookup+GpuShader.Cube+@"
uniform sampler2D chamberDepth;
uniform vec3 chamberGrid;
uniform sampler2D roomDepth, ceilingMap, roomRoutes;
uniform vec3 roomFill,roomSun,roomSky,roomGround;
uniform int openings;
uniform int enclosed;
uniform vec4 roomGrid; // pitch, ceiling elevation, width and rows
uniform vec3 roomOrigin;
vec2 ceilingOrigin(){return roomOrigin.xy;}
vec3 contactAt(vec2 cell,float z){
    return vec3(cell*4.+2.5+vec2(0.,z),z);
}
// Match the oblique projection of the actual landscape triangles.
// The tilt gives paper-thin vertical partitions a finite footprint.
float roomTop(vec2 xy,float height) {
    vec2 uv=(xy+vec2(.125,-.125)*height)/(layoutInfo.xy*4.);
    return (.5-SAMPLE(roomDepth,uv).r)*(2.*layoutInfo.w);
}
bool openCeiling(vec3 p,vec2 q) {
    vec3 d=vec3(q,roomGrid.y)-p;
    for(int i=0;i<=16;i++) {
        float t=min(1.,(float(i)+.5)/16.);
        vec3 a=p+d*t;
        if(roomTop(a.xy,a.z)>a.z+1.)return false;
    }
    return true;
}
float connected(vec2 q,vec2 stepDir) {
    if(any(greaterThanEqual(q+stepDir,layoutInfo.xy*4.)))return 0.;
    float z=roomGrid.y*.5;
    for(int i=0;i<=8;i++)
        if(roomTop(q+stepDir*(float(i)/8.),z)>z+1.)return 0.;
    return 1.;
}
// Only the static routing pass binds the glass table in place of
// ceilingMap. Look up through a pane from the floor to the sky, or down
// through it from the ceiling to the sunlit ground outside.
// An overcast sky and windows facing away from the sun can still feed
// diffuse light, but neither can bypass a partition or a closed pane.
float apertureView(vec3 p,vec3 n) {
    float visible=0.;
    for(int i=0;i<openings;i++) {
        float row=(float(i)+.5)/float(openings);
        vec4 pane=SAMPLE(ceilingMap,vec2(.25,row));
        float depth=SAMPLE(ceilingMap,vec2(.75,row)).x;
        vec3 delta=pane.xyz-p;
        vec3 ray=delta*vec3(1.,1.,layoutInfo.z);
        float facing=-ray.y*sign(pane.w);
        float d2=dot(ray,ray);
        // The exterior half-ray ends on an infinite, uniform ground
        // plane below the room or in the sky. Only the path inside the
        // room needs marching. No distance cutoff at the opposite wall.
        if(facing<=depth || ray.z*n.z<=0. || pane.z<=0. || pane.z>=roomGrid.y)continue;
        float area=abs(pane.w)*layoutInfo.z;
        float projected=facing*max(0.,dot(n,ray))/d2;
        if(projected<=0.)continue;
        bool clear=true;
        int steps=int(ceil(max(abs(delta.x),abs(delta.y))));
        for(int k=0;k<steps;k++) {
            vec3 q=p+delta*((float(k)+.5)/float(steps));
            // A cutaway wall of height h projects inward by (h-z)/8
            // in roomDepth. Stop at the actual opening, excluding only
            // this wall footprint and the mounted frame at the far end.
            float top=roomTop(q.xy,q.z);
            float inset=max(depth,pane.w<0.?max(0.,top-q.z)*.125:0.);
            if(top>q.z+1. && abs(q.y-pane.y)>inset+.75){clear=false;break;}
        }
        if(clear)visible+=projected*area/(3.14159*d2+area);
    }
    return min(1.,visible);
}
// Every patch uses the same global ceiling lattice. Cache only the
// occlusion tests on the fixed triangles. Incoming color, outgoing
// lobes and moving lights are still evaluated for each lighting update.
// Two nine-bit masks plus two link bits. Half floats store all
// integers through 2048 exactly, including the packed 11-bit word.
vec4 traceRoomRoutes(vec2 cell) {
    vec4 hit=plane(cell);
    vec2 bits=vec2(0.);
    if(hit.w>=-1. && hit.w<roomGrid.y) {
        vec3 p=contactAt(cell,hit.w);
        vec2 base=floor(p.xy/roomGrid.x)+.5;
        vec3 start=p+vec3(hit.xy*1.5,0.);
        float bit=1.;
        for(int j=-1;j<=1;j++)
        for(int i=-1;i<=1;i++) {
            vec2 q=(base+vec2(float(i),float(j)))*roomGrid.x;
            bool receive=openCeiling(start,q);
            if(receive)bits.y+=bit;
            if(hit.z>=.45 && hit.w<=16. && all(lessThan(abs(q-p.xy),vec2(roomGrid.x)))) {
                bool send=all(equal(hit.xy,vec2(0.)))?receive:openCeiling(p,q);
                if(send)bits.x+=bit;
            }
            bit*=2.;
        }
    }
    // The ceiling centers coincide with one in sixteen surface cells.
    vec2 q=cell*4.,stepDir=vec2(roomGrid.x,0.);
    float exterior=0.;
    if(all(equal(mod(q,roomGrid.x),vec2(.5*roomGrid.x)))) {
        float links=connected(q,stepDir)+2.*connected(q,stepDir.yx);
        bits.x+=512.*links;
        exterior=apertureView(vec3(q,roomGrid.y),vec3(0.,0.,-1.));
    }
    float sky=hit.z>=.45 && hit.w>=-1. && hit.w<=16.?apertureView(contactAt(cell,hit.w),hit.xyz):0.;
    return vec4(bits,exterior,sky);
}
float linkAt(vec4 sampleAt,float bit){return mod(floor(sampleAt.a/bit),2.);}
// A wall lamp also shines up. Feed this light into the ceiling transport
// directly, even on dark floors that reflect very little. Sample inside
// the wall height so a roof cannot bridge a sealed rock partition.
vec3 lightCeiling(vec2 xy) {
    vec3 roof=vec3(xy,roomGrid.y-6.);
    vec2 span=nearby(roof);
    vec3 total=vec3(0.);
    for(int j=0;j<int(span.y);j++) {
        float address=span.x+3.*float(j);
        vec4 socket=entry(address);
        if(socket.w<=0.)continue;
        vec3 ray=(roof-socket.xyz)*vec3(1.,1.,layoutInfo.z);
        float d2=dot(ray,ray),fall=1.-d2/(socket.w*socket.w);
        if(fall<=0. || ray.z<0.)continue;
        vec4 slots=entry(address+2.);
        float slot=slots.x;
        if(slot< -1.)continue;
        if(slot>=0.) {
            vec3 sampleAt=cube(ray,slot,chamberGrid,vec3(0.,0.,-1.));
            if(sampleAt.z>SAMPLE(chamberDepth,sampleAt.xy).r)continue;
        }
        float upward=(ray.z+4.)*inversesqrt(16.+d2+8.*ray.z);
        total+=entry(address+1.).rgb*emissionProfile(roof-socket.xyz,slots.w).rgb*(.15*upward*fall/(1.+d2/5600.));
    }
    return total;
}
// A small tent filter gives each emitting texel a continuous footprint.
// The parent sampler is unlit albedo here. Avoid recycling either the
// ambient fill or a previous solution through the next lighting pass.
vec4 toCeiling(vec2 pixel) {
    vec2 q=ceilingOrigin()+(pixel+.5)*roomGrid.x;
    if(any(lessThan(q,vec2(0.))) || any(greaterThanEqual(q,layoutInfo.xy*4.)))return vec4(0.);
    vec3 total=vec3(0.);
    for(int j=-8;j<4;j++)
    for(int i=-4;i<4;i++) {
        vec2 c=q*.25+vec2(float(i),float(j));
        if(any(lessThan(c,vec2(0.))) || any(greaterThanEqual(c,layoutInfo.xy)))continue;
        vec4 hit=plane(c);
        if(hit.z<.45 || hit.w< -1. || hit.w>16.)continue;
        vec3 p=contactAt(c,hit.w);
        vec2 blend=1.-abs(q-p.xy)/roomGrid.x;
        if(min(blend.x,blend.y)<=0.)continue;
        vec2 uv=(c+.5)/layoutInfo.xy;
        vec2 tap=floor(q/roomGrid.x)-floor(p.xy/roomGrid.x);
        float bit=exp2(4.+tap.x+3.*tap.y);
        vec4 routes=SAMPLE(roomRoutes,uv);
        if(mod(floor(routes.x/bit),2.)<.5)continue;
        vec4 lobe=SAMPLE(reflection,uv);
        vec3 color=mix(SAMPLE(parent,uv).rgb,vec3(1.),.04*(1.-lobe.w));
        vec3 lit=max(vec3(0.),SAMPLE(exitance,uv).rgb-color*roomFill);
        vec3 diffuseSky=color*roomSky*routes.w;
        // A window covers a small fraction of a room. Account for diffuse
        // interreflection of that footprint in the ceiling solve, before
        // spreading over connected paths. Never amplify a lamp or ambient.
        float solar=max(0.,SAMPLE(parentDirection,uv).a-1.);
        vec3 sunlit=min(lit,color*roomSun*solar);
        // Surface samples are display-referred. A direct sun patch has
        // already been exposed, whereas the sky term is still weighted by
        // the small solid angle of the opening. Keep a soft shoulder on
        // bright patches so a wider pane cannot wash out the whole floor.
        vec3 window=32.*sunlit+160.*diffuseSky;
        float peak=max(window.r,max(window.g,window.b));
        lit+=window*((1.-lobe.w)/(1.+peak/9.));
        if(max(lit.r,max(lit.g,lit.b))<.0005)continue;
        vec3 v=normalize(vec3(q-p.xy,(roomGrid.y-p.z)*layoutInfo.z));
        float share=blend.x*blend.y*max(0.,dot(hit.xyz,v))*(16./(roomGrid.x*roomGrid.x));
        total+=lit*(share*scatterLobe(lobe,v));
    }
    // Store east and south links once. The reverse paths read the same
    // edge, so the diffusion never crosses a closed room in either direction.
    vec4 ceilingRoute=SAMPLE(roomRoutes,(q*.25+.5)/layoutInfo.xy);
    float links=floor(ceilingRoute.x/512.);
    // Upward light reaches the ceiling even when a high sun misses the
    // floor. Distribute it with the floor return over connected paths.
    total+=roomGround*(270.*ceilingRoute.z);
    if(enclosed==3)total+=lightCeiling(q);
    return vec4(.8*total,links);
}
vec4 spreadCeiling(vec2 pixel) {
    vec2 uv=(pixel+.5)/roomGrid.zw;
    bool horizontal=rangeInfo.z==3.;
    float bit=horizontal?1.:2.;
    vec2 stride=(horizontal?vec2(1.,0.):vec2(0.,1.))/roomGrid.zw;
    vec4 base=SAMPLE(ceilingMap,uv);
    vec4 a=SAMPLE(ceilingMap,uv-stride), b=SAMPLE(ceilingMap,uv+stride);
    vec4 aa=SAMPLE(ceilingMap,uv-2.*stride), bb=SAMPLE(ceilingMap,uv+2.*stride);
    float left=linkAt(a,bit),right=linkAt(base,bit);
    // A compact normalized kernel approximates the two long diffuse
    // paths. Return the reflected part of a blocked tap to its own side.
    vec3 x=mix(.85*base.rgb,a.rgb,left)+mix(.85*base.rgb,b.rgb,right);
    vec3 y=mix(.85*base.rgb,aa.rgb,left*linkAt(aa,bit))
          +mix(.85*base.rgb,bb.rgb,right*linkAt(b,bit));
    return vec4((4.*base.rgb+3.*x+2.*y)/14.,base.a);
}
vec3 fromCeiling(vec2 cell,inout vec4 moment) {
    vec4 hit=plane(cell);
    if(hit.w< -1. || hit.w>=roomGrid.y)return vec3(0.);
    vec3 p=contactAt(cell,hit.w);
    vec2 origin=ceilingOrigin(),base=floor(p.xy/roomGrid.x)-origin/roomGrid.x;
    float routes=SAMPLE(roomRoutes,(cell+.5)/layoutInfo.xy).y;
    vec3 total=vec3(0.);
    for(int j=-1;j<=1;j++)
    for(int i=-1;i<=1;i++) {
        float visible=mod(routes,2.);
        routes=floor(routes*.5);
        if(visible<.5)continue;
        vec2 sampleAt=base+vec2(float(i),float(j))+.5;
        vec2 q=origin+sampleAt*roomGrid.x;
        vec3 v=vec3(q-p.xy,(roomGrid.y-p.z)*layoutInfo.z);
        // A quadratic B-spline is a partition of unity over the nine
        // taps. Uniform incident light must not pulse every sixteen pixels.
        vec2 d=abs(v.xy)/roomGrid.x,tail=max(vec2(0.),1.5-d);
        vec2 b=mix(.75-d*d,.5*tail*tail,step(vec2(.5),d));
        // The diffuse upper hemisphere covers half a vertical face and
        // all of an upward one. Keep a directional first moment as well.
        float weight=b.x*b.y*clamp(.5+.5*hit.z,0.,1.);
        if(weight<=0.)continue;
        vec3 rgb=weight*SAMPLE(ceilingMap,sampleAt/roomGrid.zw).rgb;
        if(dot(rgb,rgb)<1e-13)continue;
        total+=rgb;
        moment+=vec4(normalize(v),1.)*powerOf(rgb);
    }
    return total;
}
";
}
