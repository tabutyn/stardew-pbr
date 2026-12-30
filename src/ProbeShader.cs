namespace StardewPBR;

internal static partial class GpuShader
{
    // Each probe is attached to the baked world surface at a native art
    // coordinate. The stored height disambiguates vertically stacked floors.
    // These coordinates are independent of the current display camera.
    internal const string Probe=@"
uniform sampler2D terrain, paint, fixtures, outgoing, sunDepth, cursorDepth;
uniform vec3 skyFill, solarBeam, solarDir, lampOrigin, lampGrid;
uniform vec4 sourceFlags; // cascades, sun bias, cursor tap count, cursor weight
uniform mat4 sunMatrix;
uniform vec3 lampPoints[4];
uniform vec4 localGrid;
uniform vec3 atlas;
uniform int stage;
"+Lookup+Cube+WindowLight.Shader+@"
vec3 pointAt(vec2 cell,float z) {
    vec2 art=cell*4.+2.5;
    return vec3(art.x,art.y+z,z);
}
// Illuminate the sending surface, using the world shadow maps already
// rendered for direct shading. Never include last frame's bounced light.
vec3 environment(vec3 point,vec3 normal) {
    vec3 light=skyFill;
    float cosine=dot(normal,solarDir);
    if(cosine>0. && dot(solarBeam,solarBeam)>0.) {
        vec3 uv=(sunMatrix*vec4(point,1.)).xyz*.5+.5;
        bool outside=any(lessThan(uv.xy,vec2(0.))) || any(greaterThanEqual(uv.xy,vec2(1.)));
        // The shadow volume encloses casters. A receiver can lie beyond
        // its far plane. A clear texel still means open sky there.
        float depth=SAMPLE(sunDepth,uv.xy).r;
        if(sourceFlags.y<0. || outside || depth>=1. || uv.z<=depth+sourceFlags.y)
            light+=cosine*solarBeam*throughPane(point,false);
    }
    vec3 units=vec3(1.,1.,atlas.z);
    vec3 delta=(lampOrigin-point)*units;
    if(dot(delta,delta)<18000.) {
        float pool=0.;
        for(int i=0;i<4;i++) {
            if(float(i)>=sourceFlags.z)break;
            vec3 ray=(lampPoints[i]-point)*units;
            float d2=dot(ray,ray);
            float fall=1.-d2/17689.;
            if(fall<=0. || d2<.0001 || dot(normal,ray)<=0.)continue;
            if(lampGrid.z>0.) {
                vec3 uv=cube(-ray+normal*(.12+sqrt(d2)/lampGrid.z),float(i)*4.,lampGrid,vec3(0.));
                if(uv.z>SAMPLE(cursorDepth,uv.xy).r)continue;
            }
            pool+=dot(normal,ray)*inversesqrt(d2)*1.82*fall*sqrt(fall)/(1.+d2/3800.);
        }
        light+=vec3(1.,.74,.43)*(pool*sourceFlags.w/sourceFlags.z);
    }
    return light;
}
void direct(vec2 cell) {
    vec2 uv=(cell+.5)/atlas.xy;
    vec4 info=SAMPLE(terrain,uv);
    vec4 pigment=SAMPLE(paint,uv);
    vec3 point=pointAt(cell,info.w);
    vec2 span=nearby(point);
    vec3 distant=vec3(0.), incident=vec3(0.);
    for(int i=0;i<int(span.y);i++) {
        float address=span.x+3.*float(i);
        vec4 source=entry(address);
        if(source.w<=0.)continue;
        vec3 ray=(source.xyz-point)*vec3(1.,1.,atlas.z);
        float d2=dot(ray,ray);
        float fall=1.-d2/(source.w*source.w);
        if(fall<=0. || d2<.0001)continue;
        vec4 color=entry(address+1.);
        if(color.w>=0. && color.w==floor(pigment.w))continue;
        float slot=entry(address+2.).x;
        if(slot>=0.) {
            vec3 test=cube(-ray+info.xyz*.2,slot,localGrid.xyz,info.xyz);
            if(test.z>SAMPLE(fixtures,test.xy).r)continue;
        }
        float nl=max(0.,dot(info.xyz,ray)*inversesqrt(d2));
        vec3 intensity=color.rgb*1.45*fall*fall/(1.+d2/2050.);
        distant+=intensity*(.10+.94*nl)*smoothstep(28.,48.,sqrt(d2));
        incident+=intensity*nl;
    }
    // Separate direct-only exitance. No previous bounce can enter this pass.
    // Apply daylight adaptation to artificial lights exactly once.
    if(sourceFlags.x>0.)incident=incident*mix(1.,.53,localGrid.w)+environment(point,info.xyz);
    MULT=vec4(distant,1.);
    ADD=vec4(pigment.rgb*min(incident,vec3(3.)),fract(pigment.w));
}
// March in the fixed art chart, testing the physical height of the segment
// against the frontmost surface. Do not see through an intervening crest.
bool openPath(vec2 cell,vec2 offset,float z0,float z1) {
    float count=max(abs(offset.x),abs(offset.y));
    for(float i=1.;i<count;i+=1.) {
        float t=i/count;
        vec4 blocker=SAMPLE(terrain,(cell+.5+offset*t)/atlas.xy);
        if(blocker.w>mix(z0,z1,t)+1.5)return false;
    }
    return true;
}
void main() {
    vec2 cell=floor(gl_FragCoord.xy);
    if(stage==0){direct(cell);return;}
    if(stage==4){MULT=SAMPLE(outgoing,(cell+.5)/atlas.xy);return;}
    bool farBand=stage==2;
    if(farBand)cell*=2.;
    vec4 info=SAMPLE(terrain,(cell+.5)/atlas.xy);
    vec3 point=pointAt(cell,info.w);
    vec3 total=vec3(0.);
    int count=stage==3?24:(farBand?16:8);
    for(int j=0;j<count;j++) {
        float angle=6.2831853*(stage==3?(j<8?float(j)/8.:float(j-8)/16.):float(j)/float(count));
        vec2 dir=vec2(cos(angle),sin(angle));
        // Two disjoint annuli. The comparison mode uses one dense grid
        // with the same two bands and more directions per probe.
        for(int k=0;k<2;k++) {
            bool wide=farBand || (stage==3 && j>=8);
            float radius=wide?4.+3.*float(k):1.+float(k);
            vec2 delta=floor(dir*radius+.5);
            vec2 neighbor=cell+delta;
            if(any(lessThan(neighbor,vec2(0.))) || any(greaterThanEqual(neighbor,atlas.xy)))continue;
            vec2 uv=(neighbor+.5)/atlas.xy;
            vec3 light=SAMPLE(outgoing,uv).rgb;
            if(dot(light,light)<.000001)continue;
            vec4 source=SAMPLE(terrain,uv);
            vec3 ray=(pointAt(neighbor,source.w)-point)*vec3(1.,1.,atlas.z);
            float d2=dot(ray,ray);
            float exchange=max(0.,dot(info.xyz,ray))*max(0.,dot(source.xyz,-ray))/max(.01,d2);
            if(exchange<=0. || !openPath(cell,delta,info.w,source.w))continue;
            total+=light*exchange*(wide?.055:.14)/(1.+d2/320.);
        }
    }
    MULT=vec4(total,1.);ADD=vec4(0.);
}";
    internal const string Gather=@"
uniform sampler2D terrain, spread, closeBounce, distantBounce;
uniform vec3 chart;
uniform int inspectLight;
void gatherLight(vec3 point,vec3 face,out vec3 wide,out vec3 bounce,out float weight) {
    wide=vec3(0.);bounce=vec3(0.);weight=0.;
    float coverage=0.;
    vec2 grid=(vec2(point.x,point.y-point.z)-2.5)*.25;
    vec2 base=floor(grid),f=fract(grid);
    for(int j=0;j<4;j++) {
        vec2 corner=vec2(mod(float(j),2.),floor(float(j)*.5));
        vec2 cell=base+corner;
        if(any(lessThan(cell,vec2(0.))) || any(greaterThanEqual(cell,chart.xy)))continue;
        vec2 uv=(cell+.5)/chart.xy;
        vec4 sampleFace=SAMPLE(terrain,uv);
        if(dot(sampleFace.xyz,face)<.94)continue;
        float dz=sampleFace.w-point.z;
        if(chart.z==3.) {
            // A vertical wall changes Z every row. Test distance to the
            // receiving plane so adjacent taps on that wall still blend.
            vec2 d=(cell-grid)*4.;
            if(abs(dot(face,vec3(d.x,d.y+dz,dz*params.x)))>1.5)continue;
        } else if(abs(dz)>2.5)continue;
        vec2 w=mix(1.-f,f,corner);
        float a=w.x*w.y;
        vec4 fieldLight=SAMPLE(spread,uv);
        wide+=a*fieldLight.rgb;
        weight+=a*fieldLight.a;
        coverage+=a;
        bounce+=a*SAMPLE(closeBounce,uv).rgb;
    }
    // Incompatible taps carry no estimate. A valid occluded (black)
    // sample still counts. Fade to zero when only a sliver is supported.
    if(chart.z==3.)bounce/=max(.25,coverage);
    // The wide grid has its own interpolation phase and receiver tests.
    // Rounding each near coordinate to a wide cell creates alternating
    // plateaus and sharp transitions as a lit surface rotates.
    if(chart.z!=2.)return;
    grid*=.5; base=floor(grid);f=fract(grid);
    vec2 size=ceil(chart.xy*.5);
    for(int j=0;j<4;j++) {
        vec2 corner=vec2(mod(float(j),2.),floor(float(j)*.5));
        vec2 cell=base+corner;
        if(any(lessThan(cell,vec2(0.))) || any(greaterThanEqual(cell,size)))continue;
        vec4 refFace=SAMPLE(terrain,(cell*2.+.5)/chart.xy);
        if(abs(refFace.w-point.z)>=3. || dot(refFace.xyz,face)<=.94)continue;
        vec2 w=mix(1.-f,f,corner);
        bounce+=w.x*w.y*SAMPLE(distantBounce,(cell+.5)/size).rgb;
    }
}";
}
