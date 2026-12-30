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

    internal const string Shader=@"
uniform sampler2D roomDepth, ceilingMap;
uniform vec3 roomFill;
uniform int enclosed;
uniform vec4 roomGrid; // pitch, ceiling elevation, width and rows
vec2 ceilingOrigin(){return patchInfo.xy*4.-vec2((roomGrid.z*roomGrid.x-4.*patchInfo.w)*.5);}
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
        vec4 lobe=SAMPLE(reflection,uv);
        vec3 color=mix(SAMPLE(parent,uv).rgb,vec3(1.),.04*(1.-lobe.w));
        vec3 lit=max(vec3(0.),SAMPLE(exitance,uv).rgb-color*roomFill);
        if(max(lit.r,max(lit.g,lit.b))<.0005 || !openCeiling(p,q))continue;
        vec3 v=normalize(vec3(q-p.xy,(roomGrid.y-p.z)*layoutInfo.z));
        float share=blend.x*blend.y*max(0.,dot(hit.xyz,v))*(16./(roomGrid.x*roomGrid.x));
        total+=lit*(share*scatterLobe(lobe,v));
    }
    // Store east and south links once. The reverse paths read the same
    // edge, so the diffusion never crosses a closed room in either direction.
    vec2 stepDir=vec2(roomGrid.x,0.);
    float links=connected(q,stepDir)+2.*connected(q,stepDir.yx);
    return vec4(.8*total,links);
}
float linkAt(vec4 sampleAt,float bit){return mod(floor(sampleAt.a/bit),2.);}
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
    vec2 origin=ceilingOrigin(),base=floor((p.xy-origin)/roomGrid.x);
    vec3 total=vec3(0.);
    for(int j=-1;j<=1;j++)
    for(int i=-1;i<=1;i++) {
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
        vec3 start=p+vec3(hit.xy*1.5,0.);
        if(dot(rgb,rgb)<1e-13 || !openCeiling(start,q))continue;
        total+=rgb;
        moment+=vec4(normalize(v),1.)*powerOf(rgb);
    }
    return total;
}
";
}
