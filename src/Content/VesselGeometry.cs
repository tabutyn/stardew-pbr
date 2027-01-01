using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // Sections can vary in center, width, depth and curvature.
    // An inward step at a shared elevation is a level rim or hoop.
    readonly record struct VesselCourse(float Z,float X,float Width,float Depth,float Radius,float Power=2);

    const int VesselSegments=48;

    static Vector3 VesselVertex(VesselCourse a,int step,int sides=VesselSegments)
    {
        float theta=step*(2*MathF.PI/sides);
        float c=MathF.Cos(theta),s=MathF.Sin(theta);
        float u=MathF.CopySign(MathF.Pow(MathF.Abs(c),2/a.Power),c);
        float v=MathF.CopySign(MathF.Pow(MathF.Abs(s),2/a.Power),s);
        return P(a.X+u*a.Width,a.Depth+v*a.Radius,a.Z);
    }

    void Vase(VesselCourse[] courses,int inner,int sides=VesselSegments)
    {
        var first=courses[0];var last=courses[^1];
        for(int i=0;i<sides;i++)
        {
            Tri(P(first.X,first.Depth,first.Z),VesselVertex(first,i,sides),VesselVertex(first,i+1,sides),-Vector3.UnitZ);
            for(int k=1;k<courses.Length;k++)
            {
                var low=courses[k-1];var high=courses[k];
                var a=VesselVertex(low,i,sides);var b=VesselVertex(low,i+1,sides);
                var c=VesselVertex(high,i+1,sides);var e=VesselVertex(high,i,sides);
                var radial=(a+b+c+e)*.25f-P(high.X,high.Depth,(a.Z+c.Z)*.5f);
                bool flat=low.Z==high.Z;
                Quad(a,b,c,e,flat?(high.Width>low.Width?-Vector3.UnitZ:Vector3.UnitZ):k>inner?-radial:radial);
            }
            Tri(P(last.X,last.Depth,last.Z),VesselVertex(last,i,sides),VesselVertex(last,i+1,sides),Vector3.UnitZ);
        }
    }
}
