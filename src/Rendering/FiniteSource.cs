namespace StardewPBR;

internal static partial class GpuShader
{
    // Common angular visibility kernel for camera highlights, the low
    // resolution chart, and two-sided, world-space surface illumination.
    // Both kinds of shadow depth are rasterized once per emitter.
    internal const string AreaTransport=@"
vec3 sampleSegment(sampler2D fixedMap,sampler2D posedMap,vec4 fixedGrid,vec4 poseGrid,
                   vec3 policy,float guard,vec3 v,vec3 n,vec3 s,float k,float lo,float hi){
    // For a blocker t of the way from source to receiver, a lateral source
    // coordinate s projects into the central cube at v + s*(1/t - 1).
    vec3 r=v+s*k;
    float axis=max(abs(r.x),max(abs(r.y),abs(r.z)));
    float gain=axis*(1.-.25/224.)/.25;
    // Only opaque hits overlap. Do not charge twice for tinted glass.
    float low=max(0.,lo-guard*(1.+lo)),high=hi+guard*(1.+hi);
    vec3 tap=cube(r,max(0.,fixedGrid.w),fixedGrid.xyz,n);
    if(fixedGrid.w>=0.){
        float parallax=(tap.z-SAMPLE(fixedMap,tap.xy).r)*gain;
        if(parallax>low && parallax<=high)return vec3(0.);
    }
    if(poseGrid.w<0.)return vec3(1.);
    if(policy.x>0.)tap=cube(r,poseGrid.w,poseGrid.xyz,n);
    vec4 moving=SAMPLE(posedMap,tap.xy);
    float d=(tap.z-moving.r)*gain;
    if(d>low && d<=high)return vec3(1.-policy.y);
    float glass=(tap.z-moving.g)*gain;
    if(policy.z>0. && glass>lo && glass<=hi)
        return mix(vec3(1.),vec3(floor(moving.b/256.),mod(moving.b,256.),moving.a)/255.,policy.y);
    return vec3(1.);
}
vec3 emitterPoint(vec2 uv,vec3 v,float flame,float radius,float metricZ){
    if(flame>0.)return vec3(6.*uv.x,0.,4.*metricZ*uv.y);
    // Concentric square-to-disk mapping. A sphere presents a filled
    // disk perpendicular to the light ray regardless of camera pose.
    bool x=abs(uv.x)>abs(uv.y);
    float angle=x?.785398163*uv.y/uv.x:1.570796327-.785398163*uv.x/uv.y;
    vec2 xy=vec2(cos(angle),sin(angle))*(x?uv.x:uv.y)*radius;
    vec3 axis=normalize(v);
    if(axis.z>.9999)return vec3(xy,0.);
    float d=dot(axis.xy,xy);
    return vec3(xy-axis.xy*(d/(1.-axis.z)),d);
}
";
    // Hidden and overlapping surfaces have no unique address in a film
    // or 4x4 chart. Complete the same intervals at each real contact.
    internal const string SurfaceVisibility=AreaTransport+@"
vec3 finiteLight(sampler2D fixedMap,sampler2D posedMap,vec4 fixedGrid,vec4 poseGrid,
                 vec3 policy,vec3 ray,vec3 face,float radius,float metricZ){
    if(fixedGrid.w<0. && poseGrid.w<0.)return vec3(1.);
    vec3 v=-ray+face*(.12+length(ray)/max(1.,fixedGrid.z));
    vec3 sum=vec3(0.);
    // Stratify the projected area. Keep the pattern fixed in light
    // space; changing display zoom must not relight the surface.
    for(int i=0;i<8;i++){
        vec2 uv=vec2(float(i),mod(3.*float(i)+1.,8.));
        vec3 offset=emitterPoint((uv-3.5)*.25,v,policy.x,radius,metricZ);
        vec3 t=vec3(1.);
        for(int j=0;j<4;j++){
            float lo=j==0?0.:j==1?.4:j==2?1.4:3.6;
            float hi=j==0?.4:j==1?1.4:j==2?3.6:10000.;
            float k=j==0?.13:j==1?.85:j==2?2.2:5.6;
            t*=sampleSegment(fixedMap,posedMap,fixedGrid,poseGrid,policy,.14,v,face,offset,k,lo,hi);
            if(dot(t,t)==0.)break;
        }
        sum+=t;
    }
    return sum*.125;
}
";
}
