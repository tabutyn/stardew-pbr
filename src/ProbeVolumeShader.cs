namespace StardewPBR;

internal static partial class GpuShader
{
    internal const string VolumeTrace=Sender+@"
uniform sampler2D nodes,surfaceZ,coarser,cached,finishMap;
uniform sampler2D roomLight;
uniform vec4 roomArea;
uniform int operation; // reference export, trace geometry, relight
uniform vec4 treeSize; // stream width, height, end, physical Z scale
uniform vec4 space;    // world dimensions and sender chart dimensions
uniform vec4 counts;   // columns, rows, layers, angular side
uniform vec4 limits;   // first distance, end distance, maximum, cube face
uniform vec3 corner;
uniform vec3 image;    // width, slice height, probe pitch
vec4 word(float i){
    return SAMPLE(nodes,(vec2(mod(i,treeSize.x),floor(i/treeSize.x))+.5)/treeSize.xy);
}
vec3 directionFor(vec2 f,float face) {
    if(face<.5)return vec3(f.x,-1.,-f.y);
    if(face<1.5)return vec3(1.,f.x,-f.y);
    if(face<2.5)return vec3(-f.x,1.,-f.y);
    if(face<3.5)return vec3(-1.,-f.x,-f.y);
    if(face<4.5)return vec3(f.x,-f.y,1.);
    return vec3(f.x,f.y,-1.);
}
// Search together for the exact first hit and the first hit in this
// cascade's interval. An obstacle before start cannot hide a later sender
// from a fine probe whose near segment happens to be clear.
vec4 castVolume(vec3 o,vec3 d){
    vec3 inv=1./d; // even-sized faces sample half texels, never zero
    vec4 best=vec4(limits.zy,0.,0.);
    float index=0.;
    while(index<treeSize.z) {
        vec4 lo=word(index),hi=word(index+1.);
        vec3 a=(lo.xyz-o)*inv,b=(hi.xyz-o)*inv;
        vec3 nearP=min(a,b),farP=max(a,b);
        float first=max(max(nearP.x,nearP.y),nearP.z);
        float last=min(min(farP.x,farP.y),farP.z);
        bool exact=operation==0 && first<best.x && last>.002;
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
            if(t<best.x)best.xz=vec2(t,index-3.);
            if(t>=limits.x && t<best.y)best.yw=vec2(t,index-3.);
        }
    }
    return best;
}
"+RadianceCascades.SenderLobe+@"
// Evaluate the hit on the actual triangle. A projected texel is an
// optional high-resolution material sample, never a visibility test.
// Negative distance labels a reconstructed material in the inspector.
vec4 incident(vec3 o,vec3 d,float t,float id){
    vec3 h=o+d*t;
    if(id<0.){
        vec2 cell=(h.xy-roomArea.xy)/16.-.5;
        vec2 f=fract(cell);
        vec3 sky=vec3(0.);
        for(int i=0;i<4;i++){
            vec2 k=vec2(mod(float(i),2.),floor(float(i)*.5));
            vec2 w=mix(1.-f,f,k);
            sky+=w.x*w.y*SAMPLE(roomLight,(floor(cell)+k+.5)/roomArea.zw).rgb;
        }
        return vec4(sky,-t);
    }
    vec4 a=word(id),b=word(id+1.),c=word(id+2.);
    vec3 geometric=normalize(cross(b.xyz,c.xyz));
    if(dot(geometric,d)>0.)geometric=-geometric;
    bool building=c.w< -1.;
    float owner=building?-c.w-2.:c.w;
    vec3 point=vec3(h.xy,h.z/treeSize.w);
    vec2 art=vec2(point.x,point.y-point.z);
    bool painted=false;
    float ink=a.w,finish=b.w;
    vec3 n=geometric;
    float view=geometric.y+geometric.z*treeSize.w;
    if(building && view<=.0001)ink=8421504.; // unpainted orbit side, 0x808080
    if(view>.0001 && all(greaterThanEqual(art,vec2(0.))) && all(lessThan(art,space.xy))) {
        vec2 center=floor(art)+.5;
        vec4 paint=SAMPLE(surfaceZ,center/space.xy);
        // Correct for slope between this hit and the pixel center.
        float delta=dot(center-art,geometric.xy)+(paint.x-point.z)*view;
        if(abs(delta)<=.85 && abs(paint.x-point.z)<2. && paint.w>=0. && (owner<0. || paint.w==owner)){
            painted=true;ink=paint.y;finish=paint.z;
            vec3 relief=SAMPLE(finishMap,(floor(art*.25)+.5)/space.zw).xyz;
            if(dot(geometric,relief)>.93)n=relief;
        }
    }
    vec3 pigment=mod(floor(ink/vec3(1.,256.,65536.)),256.)/255.;
    vec3 distant;
    vec4 lobe;
    vec3 power=shadeSender(point,n,geometric,vec4(pigment,owner),
        mod(finish,256.)/255.,floor(finish/256.)/255.,distant,lobe);
    return vec4(power*scatterLobe(lobe,-d),painted?t:-t);
}
// Bilinear filtering at the intersection of the four child directions
// integrates the matching parent cone. Interpolate the eight bracketing
// parent probe centres separately. Never filter across face boundaries.
vec4 farther(vec3 grid,vec2 pixel,float face) {
    vec3 p=(grid+.5)*.5-.5;
    vec3 alpha=fract(p),size=counts.xyz*.5;
    float faces=operation==0?1.:6.;
    vec4 avg=vec4(0.);
    for(int i=0;i<8;i++) {
        vec3 offset=mod(floor(float(i)/vec3(1.,2.,4.)),2.);
        vec3 w=mix(1.-alpha,alpha,offset);
        vec3 at=clamp(floor(p)+offset,vec3(0.),size-1.);
        vec2 uv=at.xy*(2.*counts.w)+2.*pixel;
        uv.y+=image.y*at.z;
        if(operation!=0)uv.x+=image.x*face;
        avg+=w.x*w.y*w.z*SAMPLE(coarser,uv/(image.xy*vec2(faces,size.z)));
    }
    return avg;
}
void main(){
    vec2 p=gl_FragCoord.xy;
    vec3 grid=vec3(floor(mod(p,image.xy)/counts.w),floor(p.y/image.y));
    vec2 pixel=mod(p,counts.w);
    vec3 o=corner+(grid+.5)*image.z;
    float face=operation==0?limits.w:floor(p.x/image.x);
    vec3 d=normalize(directionFor(2.*pixel/counts.w-1.,face));
    vec4 hit;
    if(operation==2){
        hit=vec4(limits.z,limits.y,0.,0.);
        hit.yw=SAMPLE(cached,p/(image.xy*vec2(6.,counts.z))).rg;
    }else{
        hit=castVolume(o,d);
        if(operation==1){MULT=vec4(hit.yw,0.,0.);return;}
    }
    // Optional indoor diffuse boundary for the ceiling omitted by the art.
    // Test against the triangles first, in the correct distance interval.
    if(roomArea.z>0. && d.z>0. && o.z<48.*treeSize.w){
        float t=(48.*treeSize.w-o.z)/d.z;
        vec2 uv=(o.xy+d.xy*t-roomArea.xy)/(16.*roomArea.zw);
        if(all(greaterThanEqual(uv,vec2(0.))) && all(lessThan(uv,vec2(1.)))){
            if(t<hit.x)hit.xz=vec2(t,-1.);
            if(t>=limits.x && t<hit.y)hit.yw=vec2(t,-1.);
        }
    }
    vec4 segment=hit.y<limits.y?incident(o,d,hit.y,hit.w):vec4(0.);
    vec4 merged=vec4(0.,0.,0.,1.);
    if(hit.y<limits.y)merged=vec4(segment.rgb,0.);
    else if(counts.z>1.)merged=farther(grid,pixel,face);
    if(operation==2){MULT=merged;return;}
    MULT=hit.x<limits.z?(hit.x==hit.y?segment:incident(o,d,hit.x,hit.z)):vec4(0.);
    ADD=segment;
    SCATTER=merged;
}
";
}
