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
    internal static float Display(float value,float exposure=1)
    {
        float x=Math.Max(0,value*exposure);
        if(x>.75f)x=.75f+.25f*(x-.75f)/(x-.5f);
        return x<=.0031308f?12.92f*x:1.055f*MathF.Pow(x,1f/2.4f)-.055f;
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

    internal const string Transport=@"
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
