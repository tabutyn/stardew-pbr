using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Section measurements for the two closed casks on townInterior. At the
// native angle each end of a hoop projects higher than its middle. Its
// height comes from the center of that arc and the depth of the stave.
internal sealed partial class Builder
{
    // These paintings include two shades of the floor below the
    // wooden staves. Keep that ink flat, outside the solid and its UVs.
    internal static bool StrawShadow(uint ink)=>(ink&0xffffff) is 0x0e335a or 0x054778;

    void FarmBarrel()
    {
        // The dark hoop at row 22 and the rim at 13 are separate
        // raised courses. The planked lid sits level at height 19.
        VesselCourse[] courses={
            new(0,8,6,6,4),new(1,8,6.875f,6,4.625f,2.25f),
            new(3.875f,8.5f,7.5f,6.5f,5.125f,2.125f),
            new(5.375f,7.5f,7.5f,6.125f,5.625f,2.875f),
            new(7,8,7.75f,6.5f,6),new(7,8,8,6.5f,6.375f),
            new(9,8,8,6.5f,6.5f),new(9,8,7.875f,6.5f,6.25f),
            new(11,8,8,6.5f,6.5f),new(15.75f,8,7.625f,6.5f,5.5f),
            new(15.75f,8,8,6.5f,5.875f),new(18,8,8,6.375f,5),
            new(18,8,7.8f,6.125f,4.875f),new(19,8,7.8f,5.25f,4.75f)
        };
        Vase(courses,courses.Length,16);
    }

    void WaterPail()
    {
        // The blue water sits below the rolled edge, leaving the
        // inside of the pail exposed all the way around.
        VesselCourse[] courses={
            new(0,7.5f,4.125f,4,4,2.25f),new(1.375f,7.5f,6,4,4),
            new(3,7.5f,6.375f,4.625f,4.25f),new(5,7.5f,6.625f,5,4.5f),
            new(6,7.5f,7,5,4.75f),new(6,7.5f,7.5f,4.875f,4.75f,2.875f),
            new(7,7.5f,7.5f,4.5f,4.5f,3.375f),new(7,7.5f,6,4.5f,3.25f),
            new(5.75f,7.5f,5.625f,4.5f,3)
        };
        Vase(courses,courses.Length-2,16);
    }

    // The small steel vessel has two pressed ribs, a narrower
    // shoulder, a rolled edge and a recessed top with a central plug.
    void SteelKeg()
    {
        VesselCourse[] contour={
            new(0,8,4.2f,5.5f,4),new(.5f,8,5.5f,5.75f,5.15f),new(1.5f,8,6.2f,5.625f,5.5f,2.25f),
            new(2.25f,8,6.8f,5.875f,5.5f),new(2.95f,8,6.8f,5.875f,5.5f),new(3.5f,8,6.3f,6,5.5f),
            new(6,8,6.3f,6,5.5f),new(6.65f,8,6.875f,6,6),new(7.35f,8,6.875f,6,6),new(8.5f,8,6,6,5),
            new(9,8,5,6,4.5f),new(9,8,6,6,4.7f),new(10,8,6,6,4.75f,2.2f),
            new(10,8,4.7f,6,3.6f),new(9.4f,8,4.7f,6,3.6f)
        };
        Vase(contour,contour.Length-2,16);
        Turn(8,6,1.7f,1.2f,8,(9.4f,1),(9.95f,.9f));
    }

    // The dock drawing has its own lower edge and a broader head.
    // The right foot extends one pixel past the left at the outer staves.
    void DockKeg()
    {
        VesselCourse[] shape={
            new(0,8.375f,7.625f,7.75f,7,2.25f),new(1.125f,8,7.975f,7.25f,7.175f,2.4f),
            new(4,8,7.55f,8,7),new(4,8,7.96f,8,7.5f),new(6,8,7.96f,8,7.7f),
            new(6,8,7.7f,8,7.1f),new(8.5f,8,8,8,7.6f),new(13,8,7.5f,8,6.1f),
            new(13,8,7.875f,8,6.5f),new(14.875f,8,7.875f,8,6.375f,1.875f),
            new(14.875f,8,7.3f,8,5.75f),new(16,8,7,8,5,2.25f),
            new(16,8,5,8,3.75f),new(15.375f,8,5,8,3.75f)
        };
        Vase(shape,shape.Length-2,16);
    }

    void Cooperage(bool wide)
    {
        // The broad head runs from rows 1 to 12, centered at x=16.5.
        // The smaller lid starts at row 3 and has a much rounder belly.
        VesselCourse[] contour=wide?
            new VesselCourse[]{
                new(0,16.5f,11.375f,7.875f,7.75f),new(4,16.5f,12,8,7.5f),
                new(4,16.5f,12.55f,7.75f,7.625f,2.125f),new(6,16.5f,12.5f,8,8),
                new(6,16.5f,12,8,7.5f),new(10,16.5f,12.5f,8,7.6f),
                new(14,16.5f,11.6f,8,6.6f),new(14,16.5f,11.975f,8,7),new(16,16.5f,11.7f,8,6.6f),
                new(16,16.5f,11,8,6),new(17.625f,16.5f,10.625f,8,5.625f,2.375f),
                new(17.625f,16.5f,8,8,4.3f),new(16.875f,16.5f,8,8,4.3f)}:
            new VesselCourse[]{
                new(0,8.75f,7,7.875f,7.375f,2.25f),new(1.25f,8,7.96f,7.75f,7.125f,3),
                new(4,8,7.5f,8,7.2f),new(4,8,8,8,7.8f),new(6,8,8,8,8),
                new(6,8,7.6f,8,7.5f),new(9,8,8,8,7.7f),new(13,8,7.25f,8,6),
                new(13,8,7.85f,8,6.6f),new(15,8,7.65f,8,6.2f),new(15,8,7,8,5.6f),
                new(16,8,6.45f,8,5),new(16,8,4.9f,8,3.8f),new(15.4f,8,4.9f,8,3.8f)};
        Vase(contour,contour.Length-2,wide?24:16);
    }
}

internal static class CooperagePaint
{
    internal static uint Sample(Cutout art,Vector3 point,bool wide)
    {
        uint Ink(int x,int y)=>art.Pixel(art.X-art.Width/2+x,art.Y-art.Height+y);
        float d=-point.Y,z=point.Z;
        int center=wide?16:8;
        float dx=point.X-(wide?16.5f:8);
        float r=dx/(wide?10.5f:6.45f),t=(8-d)/(wide?5.5f:5);
        float top=wide?17.625f:16;
        // Map the end grain, narrow rim and parallel lid boards onto
        // their own surfaces. No copy of the head goes on a side.
        if(z>=top-.78f)
        {
            int y=(int)(24-top+8-d);
            uint paint=Ink((int)point.X,Math.Clamp(y,wide?1:3,12));
            return paint>>24>=128?paint:Ink(center,wide?2:4);
        }
        if(z>=(wide?16:15))return Ink(center,wide?2:4);
        if(z is >=4 and <6 || z>=(wide?14:13) && z<(wide?16:15))
            return Ink(center,z is >=5 and <6 || z>=(wide?15:14)?14:15);
        // Continue the painted wood grain around the back, reversing
        // at each tangency. The shade changes below the lower hoop.
        float s=r/Max(.01f,Sqrt(r*r+t*t));
        int u=(int)(center+s*(wide?10:6));
        return Ink(u,z<4?28:z>=13?17:Math.Clamp((int)(29-z),17,20));
    }
}
