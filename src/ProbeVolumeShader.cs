namespace StardewPBR;

internal static partial class GpuShader
{
    internal const string VolumeTrace=@"
uniform sampler2D nodes,senders,lobes,cells,surfaceZ,coarser;
uniform vec4 treeSize; // stream width, height, end, physical Z scale
uniform vec4 space;    // world dimensions and sender chart dimensions
uniform vec4 counts;   // columns, rows, layers, angular side
uniform vec4 limits;   // first distance, end distance, maximum, cube face
uniform vec3 corner;
uniform vec3 image;    // width, slice height, probe pitch
vec4 word(float i){
    return SAMPLE(nodes,(vec2(mod(i,treeSize.x),floor(i/treeSize.x))+.5)/treeSize.xy);
}
vec3 directionFor(vec2 f) {
    if(limits.w<.5)return vec3(f.x,-1.,-f.y);
    if(limits.w<1.5)return vec3(1.,f.x,-f.y);
    if(limits.w<2.5)return vec3(-f.x,1.,-f.y);
    if(limits.w<3.5)return vec3(-1.,-f.x,-f.y);
    if(limits.w<4.5)return vec3(f.x,-f.y,1.);
    return vec3(f.x,f.y,-1.);
}
// Search together for the exact first hit and the first hit in this
// cascade's interval. An obstacle before start cannot hide a later sender
// from a fine probe whose near segment happens to be clear.
vec2 castVolume(vec3 o,vec3 d){
    vec3 inv=1./d; // even-sized faces sample half texels, never zero
    vec2 best=limits.zy;
    float index=0.;
    while(index<treeSize.z) {
        vec4 lo=word(index),hi=word(index+1.);
        vec3 a=(lo.xyz-o)*inv,b=(hi.xyz-o)*inv;
        vec3 nearP=min(a,b),farP=max(a,b);
        float first=max(max(nearP.x,nearP.y),nearP.z);
        float last=min(min(farP.x,farP.y),farP.z);
        bool exact=first<best.x && last>.002;
        bool range=first<best.y && last>=limits.x;
        if(last<first || !(exact || range)){index=lo.w;continue;}
        index+=2.;
        for(int j=0;j<6;j++) {
            if(float(j)>=hi.w)break;
            vec3 v=word(index).xyz,e=word(index+1.).xyz,f=word(index+2.).xyz;
            index+=3.;
            vec3 h=cross(d,f),s=o-v;
            float det=dot(e,h);
            if(abs(det)<1e-8)continue;
            float u=dot(s,h)/det;
            if(u<-.00001 || u>1.00001)continue;
            vec3 q=cross(s,e);
            float w=dot(d,q)/det;
            if(w<-.00001 || u+w>1.00001)continue;
            float t=dot(f,q)/det;
            if(t<=.002)continue;
            best.x=min(best.x,t);
            if(t>=limits.x)best.y=min(best.y,t);
        }
    }
    return best;
}
"+RadianceCascades.SenderLobe+@"
// RGB is linear incoming radiance. Signed distance distinguishes a
// hidden or unpainted triangle from a dark sender. Zero is open air.
vec4 incident(vec3 o,vec3 d,float t){
    vec3 h=o+d*t;
    float z=h.z/treeSize.w;
    vec2 art=vec2(h.x,h.y-z);
    vec4 unknown=vec4(0.,0.,0.,-t);
    if(any(lessThan(art,vec2(0.))) || any(greaterThanEqual(art,space.xy)))return unknown;
    if(abs(SAMPLE(surfaceZ,(floor(art)+.5)/space.xy).x-z)>1.5)return unknown;
    vec2 first=floor((art-2.5)/4.);
    float total=0.;
    vec3 sum=vec3(0.);
    for(int i=0;i<4;i++){
        vec2 cell=first+vec2(mod(float(i),2.),floor(float(i)/2.));
        if(any(lessThan(cell,vec2(0.))) || any(greaterThanEqual(cell,space.zw)))continue;
        vec2 uv=(cell+.5)/space.zw;
        vec4 shape=SAMPLE(cells,uv);
        vec2 center=cell*4.+2.5;
        vec3 delta=vec3(center.x,center.y+shape.w,shape.w*treeSize.w)-h;
        // A sender only emits into its own hemisphere. Reject samples
        // across depth discontinuities before interpolating incident light.
        if(dot(shape.xyz,-d)<=0. || abs(dot(shape.xyz,delta))>1.6 || dot(delta,delta)>56.)continue;
        vec2 w=max(vec2(0.),1.-abs(center-art)/4.);
        float weight=w.x*w.y;
        sum+=weight*SAMPLE(senders,uv).xyz*scatterLobe(SAMPLE(lobes,uv),-d);
        total+=weight;
    }
    if(total<.0001)return unknown;
    return vec4(sum/total,t);
}
// Bilinear filtering at the intersection of the four child directions
// integrates the matching parent cone. Interpolate the eight bracketing
// parent probe centres separately. Never filter across face boundaries.
vec4 farther(vec3 grid,vec2 pixel) {
    vec3 p=(grid+.5)*.5-.5;
    vec3 alpha=fract(p),size=counts.xyz*.5;
    vec4 avg=vec4(0.);
    for(int i=0;i<8;i++) {
        vec3 offset=mod(floor(float(i)/vec3(1.,2.,4.)),2.);
        vec3 w=mix(1.-alpha,alpha,offset);
        vec3 at=clamp(floor(p)+offset,vec3(0.),size-1.);
        vec2 uv=at.xy*(2.*counts.w)+2.*pixel;
        uv.y+=image.y*at.z;
        avg+=w.x*w.y*w.z*SAMPLE(coarser,uv/(image.xy*vec2(1.,size.z)));
    }
    return avg;
}
void main(){
    vec2 p=gl_FragCoord.xy;
    vec3 grid=vec3(floor(mod(p,image.xy)/counts.w),floor(p.y/image.y));
    vec2 pixel=mod(p,counts.w);
    vec3 o=corner+(grid+.5)*image.z;
    vec3 d=normalize(directionFor(2.*pixel/counts.w-1.));
    vec2 hit=castVolume(o,d);
    MULT=hit.x<limits.z?incident(o,d,hit.x):vec4(0.);
    vec4 segment=hit.y<limits.y?incident(o,d,hit.y):vec4(0.);
    ADD=segment;
    if(hit.y<limits.y)SCATTER=vec4(segment.rgb,0.);
    else if(counts.z>1.)SCATTER=farther(grid,pixel);
    else SCATTER=vec4(0.,0.,0.,1.);
}
";
}
