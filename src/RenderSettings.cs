using System.Numerics;

namespace StardewPBR;

// Source pixels in the horizontal world plane, degrees at the lens.
// Keep settings immutable so a worker sees a complete set of controls.
internal sealed record RenderSettings(float ApertureRadius=.45f,int CameraCount=16,
    float LightRadius=4,int PointCount=16)
{
    internal static volatile RenderSettings Current=new();
    internal RenderSettings Limit()=>new(
        float.IsFinite(ApertureRadius)?Math.Clamp(ApertureRadius,0,2):.45f,
        Math.Clamp(CameraCount,1,16),
        float.IsFinite(LightRadius)?Math.Clamp(LightRadius,0,16):4,
        Math.Clamp(PointCount,1,16));
    static readonly float[] slopes=Enumerable.Range(0,201).Select(i=>MathF.Tan(i*MathF.PI/18000f)).ToArray();
    internal float Slope=>slopes[Math.Clamp((int)MathF.Round(ApertureRadius*100),0,200)];
    internal int Samples=>LightRadius==0?1:PointCount;
    internal Vector3 Point(Vector3 center,int i)
    {
        if(Samples==1)return center;
        float angle=MathF.Tau*i/Samples;
        return center+LightRadius*new Vector3(MathF.Cos(angle),MathF.Sin(angle),0);
    }
}
