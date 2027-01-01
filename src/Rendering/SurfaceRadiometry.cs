using System.Numerics;

namespace StardewPBR;

// Artwork and final framebuffer colors are sRGB. Sources, shadowed
// irradiance, reflected radiance and every interreflection stay linear.
// Radiance units absorb the Lambertian 1/pi in incident irradiance.
internal static class SurfaceRadiometry
{
    internal static float Linear(float x)=>x<=.04045f?x/12.92f:MathF.Pow((x+.055f)/1.055f,2.4f);
    internal static float Reflectance(float srgb,float metal)=>
        .96f*Linear(Math.Clamp(srgb,0,1))*(1-Math.Clamp(metal,0,1));
    internal static float Srgb(float x)=>x<=.0031308f?12.92f*x:1.055f*MathF.Pow(x,1f/2.4f)-.055f;

    // The map is prefiltered in premultiplied linear space. Return to the
    // ordinary premultiplied sRGB artwork format only after filtering.
    internal static Vector4 LinearArt(Vector4 p)
    {
        float a=p.W;
        if(a<=0)return default;
        return new(Linear(Math.Min(p.X/a,1))*a,Linear(Math.Min(p.Y/a,1))*a,Linear(Math.Min(p.Z/a,1))*a,a);
    }
    internal static Vector4 SrgbArt(Vector4 p)
    {
        float a=p.W;
        if(a<=0)return default;
        return new(Srgb(p.X/a)*a,Srgb(p.Y/a)*a,Srgb(p.Z/a)*a,a);
    }
    internal static float Display(float value,float exposure=1)
    {
        float x=Math.Max(0,value*exposure);
        if(x>.75f)x=.75f+.25f*(x-.75f)/(x-.5f);
        return Srgb(x);
    }

    // The optional eye adaptation runs on the completed game image. Mirror
    // its display-space gain only for comparison in the developer panel.
    internal static Vector3 Camera(Vector3 rgb,float stops)
    {
        var color=new Vector3(Display(rgb.X),Display(rgb.Y),Display(rgb.Z));
        float gain=MathF.Pow(2,stops);
        float peak=MathF.Max(color.X,MathF.Max(color.Y,color.Z));
        return color*(gain/(1+MathF.Max(0,gain-1)*peak));
    }
    internal static Vector3 Bounce(Vector4 dye,Vector3 incident)=>
        incident*new Vector3(Reflectance(dye.X,dye.W),Reflectance(dye.Y,dye.W),Reflectance(dye.Z,dye.W));

    // A negative finish word stores a detail normal (2 x 8-bit octahedral)
    // and roughness (8 bits). Positive values are unperturbed roughness.
    // The other three channels always describe the actual triangle plane.
    internal static float Finish(Vector3 plane,Vector3 detail,float roughness)
    {
        float d=Vector3.Dot(plane,detail);
        if(MathF.Abs(d) is <.45f or >.99994f || !float.IsFinite(d))return roughness;
        var v=detail*((d<0?-1:1)/(MathF.Abs(detail.X)+MathF.Abs(detail.Y)+MathF.Abs(detail.Z)));
        static float Wrap(float x,float y)=>x<0?MathF.Abs(y)-1:1-MathF.Abs(y);
        static int Byte(float x)=>(int)MathF.Round(Math.Clamp(x,0,1)*255);
        float x=v.Z<0?Wrap(v.X,v.Y):v.X,y=v.Z<0?Wrap(v.Y,v.X):v.Y;
        return -1-(Byte(.5f*x+.5f)+256*Byte(.5f*y+.5f)+65536*Byte(roughness));
    }
    internal static float Roughness(float value)=>value>=0?value:((int)(-1-value)>>16)/255f;

    internal const string Transport=@"
uniform int reliefOn;
vec3 detailNormal(vec4 face) {
    if(reliefOn==0 || face.w>=0.)return face.xyz;
    vec2 a=mod(floor((-1.-face.w)/vec2(1.,256.)),256.)*(2./255.)-1.;
    vec3 n=vec3(a,1.-abs(a.x)-abs(a.y));
    float t=max(0.,-n.z);
    n.xy+=mix(vec2(t),vec2(-t),step(vec2(0.),n.xy));
    return normalize(n);
}
float finishRoughness(float value) {
    return value>=0.?value:floor((-1.-value)/65536.)/255.;
}
vec3 linearPaint(vec3 rgb) {
    rgb=clamp(rgb,0.,1.);
    return mix(rgb/12.92,pow((rgb+.055)/1.055,vec3(2.4)),step(vec3(.04045),rgb));
}
vec3 reflectance(vec4 paint) {
    // Reserve the dielectric interface reflection. Metal contributes
    // through view-dependent reflections instead of diffuse feedback.
    return .96*(1.-clamp(paint.w,0.,1.))*linearPaint(paint.rgb);
}
";
    internal const string DisplayShader=@"
vec3 displayRGB(vec3 linearRGB) {
    vec3 v=max(vec3(0.),linearRGB);
    vec3 excess=max(vec3(0.),v-.75);
    v=min(v,vec3(.75))+.25*excess/(.25+excess);
    return mix(12.92*v,1.055*pow(v,vec3(1./2.4))-.055,step(vec3(.0031308),v));
}
";
}
