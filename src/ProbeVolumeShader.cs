namespace StardewPBR;

internal static partial class GpuShader
{
    internal const string VolumeTrace=Sender+@"
uniform sampler2D nodes,surfaceZ,coarser,parentHits,cached,finishMap;
uniform sampler2D roomLight;
uniform vec4 roomArea;
uniform int cutaway;
uniform int operation; // reference export, trace geometry, relight
uniform vec4 treeSize; // stream width, height, end, physical Z scale
uniform vec4 space;    // world dimensions and sender chart dimensions
uniform vec4 counts;   // columns, rows, layers, angular side
uniform vec4 limits;   // face-normal near, far, last far, cube face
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
// d is the vector to a unit-depth face, not unit length. Thus t is
// axial and the four disjoint slabs meet even at cube edges and corners.
// Keep the first contact after near, even past far. Its address validates
// the continuation once per static scene, without tracing on relights.
vec4 castVolume(vec3 o,vec3 d){
    vec3 inv=1./d; // even-sized faces sample half texels, never zero
    vec4 best=vec4(limits.zz,0.,0.);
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
            if(operation==0 && t<best.x)best.xz=vec2(t,index-3.);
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
// Reproject the child continuation hit into each neighbouring parent
// camera. Reject a different first triangle, an opposite side, a sample
// outside this face or a parent whose near plane skips the contact.
// Match texel centres explicitly: filtering triangle addresses is invalid.
float linkParent(vec3 grid,float face,vec3 d,vec3 normal,float axial,float id) {
    vec3 p=(grid+.5)*.5-.5;
    vec3 alpha=fract(p),size=counts.xyz*.5;
    vec3 forward=directionFor(vec2(0.),face);
    vec3 right=directionFor(vec2(1.,0.),face)-forward;
    vec3 down=directionFor(vec2(0.,1.),face)-forward;
    vec2 dims=image.xy*vec2(operation==0?1.:6.,size.z);
    float q=2.*counts.w;
    float best=16.,link=-1.;
    for(int i=0;i<8;i++) {
        vec3 offset=mod(floor(float(i)/vec3(1.,2.,4.)),2.);
        vec3 at=clamp(floor(p)+offset,vec3(0.),size-1.);
        vec3 v=d*axial+(grid+.5-2.*(at+.5))*image.z;
        float z=dot(v,forward);
        if(z<limits.y || z>=limits.z)continue;
        vec2 local=vec2(dot(v,right),dot(v,down))/z;
        if(max(abs(local.x),abs(local.y))>=1.)continue;
        vec2 samplePos=floor((local+1.)*counts.w)+.5;
        vec3 ray=directionFor(samplePos/counts.w-1.,face);
        if(dot(normal,ray)*dot(normal,d)<=0.)continue;
        vec2 uv=at.xy*q+samplePos;
        uv.y+=image.y*at.z;
        if(operation!=0)uv.x+=image.x*face;
        vec4 parent=SAMPLE(parentHits,uv/dims);
        float address=operation==0?abs(parent.w)*256.:parent.y;
        if(address!=id)continue;
        // Same triangle can span a whole wall. Limit the actual footprint
        // of the angular sample, particularly for grazing oblique rays.
        float depth=dot(normal,v)/dot(normal,ray);
        vec3 residual=v-depth*ray;
        vec3 weights=mix(1.-alpha,alpha,offset);
        float cost=dot(residual,residual)+1.-weights.x*weights.y*weights.z;
        if(cost<best){
            best=cost;
            link=floor(uv.y)*dims.x+floor(uv.x);
        }
    }
    return link;
}
void main(){
    vec2 p=gl_FragCoord.xy;
    vec3 grid=vec3(floor(mod(p,image.xy)/counts.w),floor(p.y/image.y));
    vec2 pixel=mod(p,counts.w);
    vec3 o=corner+(grid+.5)*image.z;
    float face=operation==0?limits.w:floor(p.x/image.x);
    vec3 d=directionFor(2.*pixel/counts.w-1.,face);
    vec4 hit;
    // A negative cache depth encodes the selected parent texel. All
    // addresses fit exactly in FP32. Far hits never occlude a receiver
    // inside one cell, so only near hits need a positive depth there.
    float link=-1.;
    if(operation==2){
        hit=vec4(limits.zz,0.,0.);
        hit.yw=SAMPLE(cached,p/(image.xy*vec2(6.,counts.z))).rg;
        if(hit.y<0.){
            link=-1.-hit.y;
            hit.y=limits.y;
        }
    }else{
        hit=castVolume(o,d);
        // Keep exact depths around the optional ceiling. A parent hit
        // can drift by up to four pixels. RefreshChart invalidates this
        // cache on a cutaway toggle, even before ceilingMap is ready.
        bool nearRoof=cutaway!=0 && o.z+d.z*hit.y>=48.*treeSize.w-4.;
        if(hit.y>=limits.y && hit.y<limits.z && !nearRoof){
            vec3 normal=normalize(cross(word(hit.w+1.).xyz,word(hit.w+2.).xyz));
            link=linkParent(grid,face,d,normal,hit.y,hit.w);
        }
        if(operation==1){
            MULT=vec4(link>=0.?-1.-link:hit.y,hit.w,0.,0.);
            return;
        }
    }
    // Evaluate the current room footprint after geometry caching.
    if(roomArea.z>0. && d.z>0. && o.z<48.*treeSize.w){
        float t=(48.*treeSize.w-o.z)/d.z;
        vec2 uv=(o.xy+d.xy*t-roomArea.xy)/(16.*roomArea.zw);
        if(all(greaterThanEqual(uv,vec2(0.))) && all(lessThan(uv,vec2(1.)))){
            if(t<hit.x)hit.xz=vec2(t,-1.);
            if(t>=limits.x && t<hit.y){hit.yw=vec2(t,-1.);link=-1.;}
        }
    }
    float len=length(d);
    bool covered=hit.y<limits.z;
    bool local=hit.y<limits.y;
    bool reuse=link>=0.;
    vec2 dims=image.xy*vec2(operation==0?1.:6.,counts.z*.5);
    float row=floor((link+.5)/dims.x);
    vec2 uv=(vec2(link-row*dims.x,row)+.5)/dims;
    // An open path stays open. If no compatible parent sees the target
    // (thin wall, disocclusion, face seam), shade the cached triangle here.
    vec4 direct=vec4(0.);
    if(covered && (operation==0 || !reuse))
        direct=incident(o,d/len,hit.y*len,hit.w);
    vec4 merged=covered?vec4(reuse?SAMPLE(coarser,uv).rgb:direct.rgb,0.):vec4(0.,0.,0.,1.);
    if(operation==2){MULT=merged;return;}
    MULT=hit.x<limits.z?(hit.x==hit.y?direct:incident(o,d/len,hit.x*len,hit.z)):vec4(0.);
    ADD=local?direct:vec4(0.);
    SCATTER=merged;
    // FP32 while sampling this level as parent. Power-of-two scaling
    // keeps the sign and nonzero status representable in the FP16 file.
    // Address one is reserved for the analytic ceiling. Negative = reused.
    REFERENCE=vec4(direct.rgb,abs(hit.w)*(reuse?-1.:1.)/256.);
}
";
}
