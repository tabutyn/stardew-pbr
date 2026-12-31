namespace StardewPBR;

// A finite, one-sided source in front of a wall. The angular domain here
// is the solid angle of the source. Bisect its parameter space at each
// coarser spatial level. For a diffuse emitter everything else is black.
// This specializes the interval merge to opaque rays, with T in {0,1}.
// Secondary transport still uses the full azimuth chart in RadianceCascades.
internal static class AreaTransport
{
    internal const string Fragment=AreaGeometry.Trace+@"
uniform sampler2D surfaces,chartGrid,sources,farther,history,candidate;
uniform vec4 sizeIn; // receiver width, rows, sender grid width and height
uniform vec4 film; // film width and height, stored Z scale, shadows
uniform vec4 level; // spacing, directions, first and last distance
uniform vec4 gridSpan; // current row width, parent width, allocated interval dimensions
uniform vec4 emitter; // origin and shape
uniform vec3 extent; // artwork width, height and power
uniform int passType,inspect,method,sequence;
uniform vec3 sourceColor,eyeStored;
vec3 metric(vec3 v){return v*vec3(1.,1.,film.z);}
vec4 table(float i,float row){return SAMPLE(sources,(vec2(i,row)+.5)/vec2(64.,29.));}
vec4 sampleAt(float i,float row){return table(i*2.,row);}
bool surface(vec2 pixel,out vec3 pos,out vec3 normal) {
    if(any(lessThan(pixel,vec2(0.))))return false;
    if(pixel.y>=sizeIn.y){
        vec2 c=pixel-vec2(0.,sizeIn.y);
        if(any(greaterThanEqual(c,sizeIn.zw)))return false;
        vec4 g=SAMPLE(chartGrid,(c+.5)/sizeIn.zw);
        pos=vec3(4.*c+2.5+vec2(0.,g.w),g.w);
        normal=g.xyz;
        return dot(normal,normal)>.1;
    }
    if(pixel.x>=sizeIn.x)return false;
    vec2 texel=(pixel+.5)/sizeIn.xy;
    vec4 p=SAMPLE(surfaces,texel-vec2(2.5/(6.*sizeIn.x),0.));
    normal=SAMPLE(surfaces,texel-vec2(.5/(6.*sizeIn.x),0.)).xyz;
    pos=p.xyz;
    return p.w>0. && dot(normal,normal)>.1;
}
vec4 binAt(vec2 cell,float bin,float width){
    return SAMPLE(farther,(cell+vec2(width*bin,0.)+.5)/gridSpan.zw);
}
// Reproject to four parents on the same actual surface. No sharing across
// the actor cutout, a wall, a step or between the two receiver charts.
vec4 extendArea(vec2 cell,float bin,vec3 p,vec3 n) {
    vec2 at=cell*.5,base=floor(at),f=fract(at);
    vec4 sum=vec4(0.);float weight=0.;
    for(int j=0;j<4;j++){
        vec2 bit=vec2(mod(float(j),2.),floor(float(j)*.5));
        vec2 w=mix(1.-f,f,bit);
        if(w.x*w.y<=0.)continue;
        vec2 q=(base+bit)*(2.*level.x);
        vec3 parent,face;
        if((cell.y*level.x>=sizeIn.y)!=(q.y>=sizeIn.y) || !surface(q,parent,face))continue;
        vec3 delta=metric(parent-p);
        if(dot(face,n)<.96 || abs(dot(delta,n))>.8 || length(delta)>level.x*3.5)continue;
        vec4 a=binAt(base+bit,bin*2.,gridSpan.y);
        vec4 b=binAt(base+bit,bin*2.+1.,gridSpan.y);
        // A source nearer than this parent's interval does not supply a
        // far sample. Let the current level complete its own ray instead.
        if(a.a<0. || b.a<0.)continue;
        weight+=w.x*w.y;
        sum+=(a+b)*(.5*w.x*w.y);
    }
    return weight>0.?sum/weight:vec4(-1.);
}
// The falloff and angular terms are shared by all estimators. Power
// belongs to the whole light, so a larger panel does not add energy.
vec3 emission(vec3 n,vec3 dir,float dist,float row,float j){
    float kernel=max(0.,dot(n,dir))*max(0.,-dir.y)*4600./(240.+dist*dist);
    return table(j*2.+1.,row).rgb*kernel;
}
// Once a complete angular bin is clear, evaluate its geometric falloff
// at the receiver. This is quadrature only, without more visibility rays.
vec3 clearField(vec3 p,vec3 n){
    vec3 start=p+n*vec3(.28,.28,.28/film.z);
    vec3 sum=vec3(0.);
    for(int i=0;i<32;i++){
        vec3 ray=metric(sampleAt(float(i),3.).xyz-start);
        float dist=max(.001,length(ray));
        sum+=emission(n,ray/dist,dist,3.,float(i));
    }
    return sum/32.;
}
vec4 incident(vec2 cell,vec3 p,vec3 n,float row,float j,bool cascade){
    vec3 start=p+n*vec3(.28,.28,.28/film.z);
    vec3 d=sampleAt(j,row).xyz-start;
    vec3 ray=metric(d);
    float dist=max(.001,length(ray));
    vec3 dir=ray/dist;
    float first=cascade?level.z:0.;
    float last=cascade?level.w:4096.;
    vec3 v=d/dist;
    if(dist<first)return vec4(0.,0.,0.,-1.);
    if(dir.y>=0.)return vec4(0.);
    // Overlap the coarse interval by a parent pitch to prevent an
    // occluder on the merge boundary slipping between neighboring rays.
    if(film.w>0. && shadowed(start,v,first,min(last+(cascade?level.x*2.:0.),dist-.04)))return vec4(0.);
    if(cascade && dist>last){
        vec4 parentValue=extendArea(cell,j,p,n);
        if(parentValue.a>=0.)return parentValue;
        // An isolated silhouette has no parent. Complete its own ray.
        if(film.w>0. && shadowed(start,v,last,dist-.04))return vec4(0.);
    }
    return vec4(emission(n,dir,dist,row,j),1.);
}
vec3 paintSource(vec3 p){
    // Project the same emitting plane along the actual orthographic ray.
    // The hearth socket sits in front of the recessed firebox, not on its back.
    if(eyeStored.y<=.001 || p.y>emitter.y+.5)return vec3(0.);
    vec2 uv;
    if(emitter.w==1.)uv=vec2(p.x-emitter.x,p.y-p.z-emitter.y+emitter.z)/extent.xy;
    else{
        p+=eyeStored*((emitter.y-p.y)/eyeStored.y);
        uv=(p.xz-emitter.xz)/extent.xy*vec2(1.,-1.);
    }
    vec3 tint=sourceColor;
    if(emitter.w==5.){
        bool right=uv.x>0.;
        uv.x+=right?-1.:1.;
        tint*=right?vec3(.18,.55,1.):vec3(1.,.22,.08);
    }
    if(any(greaterThanEqual(abs(uv),vec2(.5))))return vec3(0.);
    if(emitter.w==1.) {
        vec2 ij=floor((uv+.5)*vec2(16.,32.));
        float k=ij.x+16.*ij.y;
        float glassY=table(mod(k,64.),21.+floor(k/64.)).x;
        if(glassY==0. || abs(glassY-p.y)>1.5)return vec3(0.);
    }
    if(emitter.w==2. && length(uv*extent.xy)>1.)return vec3(0.);
    if(emitter.w==3. && abs(length(uv)-.45)>.05)return vec3(0.);
    if(emitter.w==4. && length(uv)>.5)return vec3(0.);
    return tint*extent.z;
}
void main(){
    vec2 pixel=floor(gl_FragCoord.xy);
    vec3 p,n;
    MULT=vec4(0.);ADD=vec4(0.);
    if(passType==0){
        float bin=floor(pixel.x/gridSpan.x);
        vec2 cell=pixel-vec2(gridSpan.x*bin,0.);
        if(surface(cell*level.x,p,n))MULT=incident(cell,p,n,log2(level.x),bin,true);
        return;
    }
    if(!surface(pixel,p,n))return;
    vec2 uv=(pixel+.5)/film.xy;
    vec4 value=vec4(0.);
    if(passType==1 || passType==2){
        float row=passType==2?5.+float(sequence):method==3?4.:2.;
        int count=row==4.?1:16;
        for(int i=0;i<16;i++){
            if(i>=count)break;
            value+=incident(pixel,p,n,row,float(i),false);
        }
        value/=float(count);
        if(passType==2 && sequence>0)value=mix(SAMPLE(history,uv),value,1./float(sequence+1));
        MULT=value;return;
    }
    vec3 direction=vec3(0.);
    if(passType==3){
        vec2 cell=floor(pixel/level.x);
        for(int i=0;i<32;i++){
            if(float(i)>=level.y)break;
            vec4 s=binAt(cell,float(i),gridSpan.x);
            value+=s;
            vec3 d=metric(sampleAt(float(i),log2(level.x)).xyz-p);
            direction+=d/max(.001,length(d))*dot(s.rgb,vec3(.2126,.7152,.0722));
        }
        value/=level.y;
        if(level.x==1. && value.a>.9999)value.rgb=clearField(p,n);
    }else value=SAMPLE(candidate,uv);
    value.rgb*=sourceColor;
    vec3 glow=paintSource(p);
    // Keep the native flame animation visible in combined color.
    vec3 ink=floor(clamp(glow*(emitter.w==6.?.045:.25),0.,1.)*255.+.5);
    MULT=vec4(value.rgb,dot(ink,vec3(1.,256.,65536.)));
    vec3 display=value.rgb;
    if(inspect==7)display=glow;
    if(inspect==12){
        // Probe coverage. Invalid parents and the spaces between them
        // have no contribution to the marker.
        display=vec3(.045);
        for(int i=3;i>=0;i--){
            float pitch=exp2(float(i));
            if(any(greaterThanEqual(mod(pixel,vec2(pitch)),vec2(.5))))continue;
            display=i==3?vec3(1.,.54,.12):i==2?vec3(.22,.95,.74):i==1?vec3(.23,.5,.96):vec3(.08);
            break;
        }
    }
    if(inspect==13){
        float strong=length(direction);
        display=strong<.00001 || dot(sourceColor,sourceColor)==0.?vec3(0.):(.5+.5*direction/strong)*min(1.,strong);
    }
    if(inspect==14)display=vec3(dot(sourceColor,sourceColor)>0. && extent.z>0.?value.a:0.);
    if(inspect==15)display=abs(value.rgb-SAMPLE(history,uv).rgb*sourceColor)*4.;
    ADD=vec4(display,1.);
}
";
}
