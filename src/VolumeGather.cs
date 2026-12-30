namespace StardewPBR;

internal static partial class GpuShader
{
    // One integral per signed axis. Bin centers on a cube are not equal
    // solid angles. Integrate dOmega = du dv / |(1,u,v)|^3 before filtering.
    internal const string IntegrateVolume=RadianceCascades.Response+@"
uniform sampler2D rays;
uniform vec3 lattice;
void main(){
    vec2 cell=floor(gl_FragCoord.xy);
    float axis=floor(cell.x/lattice.x);
    cell.x=mod(cell.x,lattice.x);
    vec3 sum=vec3(0.),moment=vec3(0.);
    float mass=0.;
    for(int f=0;f<6;f++) {
        for(int j=0;j<4;j++)for(int i=0;i<4;i++){
            vec2 uv=vec2(float(i),float(j))+.5;
            vec2 s=.5*uv-1.;
            // Orient the cubemap exactly as directionFor in the trace.
            vec3 d=f==0?vec3(s.x,-1.,-s.y):f==1?vec3(1.,s.x,-s.y):
                f==2?vec3(-s.x,1.,-s.y):f==3?vec3(-1.,-s.x,-s.y):
                f==4?vec3(s.x,-s.y,1.):vec3(s.x,s.y,-1.);
            float cosine=axis==0.?d.x:axis==1.?d.y:axis==2.?d.z:
                axis==3.?-d.x:axis==4.?-d.y:-d.z;
            if(cosine<=0.)continue;
            float len2=dot(d,d);
            vec2 coord=(cell+vec2(lattice.x*float(f),0.)+uv*.25)/vec2(6.*lattice.x,lattice.y*lattice.z);
            vec3 energy=SAMPLE(rays,coord).rgb;
            float weight=cosine/(len2*len2);
            sum+=energy*weight;
            moment+=d*inversesqrt(len2)*(weight*dot(energy,vec3(.2126,.7152,.0722)));
            mass+=weight;
        }
    }
    float scale=bounceResponse(sum/mass)/mass;
    MULT=vec4(sum*scale,1.);
    ADD=vec4(moment,dot(sum,vec3(.2126,.7152,.0722)))*scale;
}
";

    internal const string VolumeGather=@"
uniform vec4 volumeBox; // minimum XYZ and spacing, zero until a complete bake
uniform vec3 volumeSize;
float probeVisibility(vec3 cell,vec3 v){
    // Depth toward the receiver, in the first distance band. The last
    // fraction of a cell is soft so a receiving plane does not shadow itself.
    vec3 a=abs(v);
    float m=max(a.x,max(a.y,a.z));
    if(m<.07)return 1.;
    float face;
    vec2 uv;
    if(m==a.x){
        face=v.x<0.?3.:1.;uv=vec2(v.x<0.?-v.y:v.y,-v.z);
    }else if(m==a.y){
        face=v.y<0.?0.:2.;uv=vec2(v.y<0.?v.x:-v.x,-v.z);
    }else{
        face=v.z<0.?5.:4.;uv=vec2(v.x,v.z<0.?v.y:-v.y);
    }
    vec2 texel=clamp(floor(2.+2.*uv/m),vec2(0.),vec2(3.))+.5;
    vec2 p=vec2(cell.x+face*volumeSize.x,cell.y+cell.z*volumeSize.y);
    vec2 contact=SAMPLE(distantBounce,(p+texel*.25)/vec2(volumeSize.x*6.,volumeSize.y*volumeSize.z)).rg;
    // Negative depth is a validated far link. The gather only tests the near cell.
    if(contact.y<1. || contact.x<0. || contact.x>=volumeBox.w)return 1.;
    float depth=contact.x/volumeBox.w;
    return 1.-smoothstep(.08,.29,m-depth);
}
void gatherVolume(vec3 point,vec3 n,out vec3 color,out vec4 moment){
    color=vec3(0.);moment=vec4(0.);
    if(volumeBox.w<=0.)return;
    vec3 index=(point*vec3(1.,1.,params.x)-volumeBox.xyz)/volumeBox.w-.5;
    vec3 pos=clamp(index+.18*n,vec3(0.),volumeSize-1.);
    vec3 base=floor(pos),alpha=fract(pos);
    vec2 size=vec2(volumeSize.x*6.,volumeSize.y*volumeSize.z);
    vec3 lobes=n*n;
    float mass=0.;
    for(int i=0;i<8;i++){
        vec3 delta=mod(floor(float(i)/vec3(1.,2.,4.)),2.);
        vec3 w=mix(1.-alpha,alpha,delta);
        vec3 at=base+delta;
        float weight=w.x*w.y*w.z*smoothstep(-.1,.21,dot(at-index,n));
        if(weight<=.00001)continue;
        weight*=probeVisibility(at,index-at);
        if(weight<=.00001)continue;
        vec2 xy=vec2(at.x+.5,at.y+at.z*volumeSize.y+.5);
        for(int k=0;k<3;k++){
            if(lobes[k]<.0001)continue;
            vec2 uv=(xy+vec2((float(k)+(n[k]<0.?3.:0.))*volumeSize.x,0.))/size;
            color+=SAMPLE(closeBounce,uv).rgb*(weight*lobes[k]);
            moment+=SAMPLE(incidentDirection,uv)*(weight*lobes[k]);
        }
        mass+=weight;
    }
    color/=max(.06,mass);
    moment/=max(.06,mass);
}
";
}
