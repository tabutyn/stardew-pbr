using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal const int ObeliskWidth=44,ObeliskHeight=128,ObeliskDepth=32;
    internal const float ObeliskLip=96,ObeliskFloor=92.25f,ObeliskMiddle=14.5f;
    internal const float ObeliskBowlDepth=17.65f,ObeliskInnerWidth=16.1f,ObeliskInnerDepth=10.65f;
    const float HalfWidth=ObeliskWidth/2f;

    // The native building quads contain two transparent columns on each
    // side. The same 44 opaque columns are painted in all four skins.
    static readonly byte[] obeliskUpper={
        12,9,7,6,5,4,3,3,2,2,1,1,1,0,0,0,0,0,0,0,0,0,
        0,0,0,0,0,0,0,0,0,1,1,1,2,2,3,3,4,5,6,7,9,12
    };
    static readonly byte[] obeliskLower={
        117,119,120,121,122,123,123,124,124,125,125,126,126,126,127,127,127,127,127,127,127,127,
        127,127,127,127,127,127,127,127,126,126,126,126,125,125,124,124,123,122,121,120,119,117
    };

    internal static bool FarmObeliskModel(Design design)=>design is
        Design.EarthObelisk or Design.DesertObelisk or Design.WaterObelisk or Design.IslandObelisk;

    internal static bool ObeliskFrame(string name,float u,float v,float width,float height)=>
        name is "buildings/earth obelisk" or "buildings/desert obelisk" or "buildings/water obelisk" or "buildings/island obelisk" &&
        MathF.Abs(u)<.02f && MathF.Abs(v)<.02f && MathF.Abs(width-48)<.02f && MathF.Abs(height-ObeliskHeight)<.02f;

    static readonly float[] obeliskFront=ObeliskSection(false),obeliskBack=ObeliskSection(true);

    // Keep the curve within each painted pixel boundary while smoothing
    // the transitions between adjacent columns of the real shaft.
    static float[] ObeliskSection(bool rear)
    {
        var guide=new float[ObeliskWidth];
        var points=new float[ObeliskWidth];
        var smooth=new float[ObeliskWidth];
        float Fit(float d,int i)
        {
            float sample=rear?ObeliskDepth-obeliskUpper[i]:ObeliskHeight-1-obeliskLower[i];
            return Math.Clamp(d,Math.Max(0,sample-.48f),Math.Min(ObeliskDepth,sample+.48f));
        }
        float exponent=rear?2.5f:2.2f;
        for(int i=0;i<guide.Length;i++)
        {
            float x=(i+.5f-HalfWidth)/HalfWidth;
            float arc=MathF.Pow(1-MathF.Pow(MathF.Abs(x),exponent),1/exponent);
            guide[i]=ObeliskMiddle+(rear?17.75f:-14.75f)*arc;
            points[i]=Fit(guide[i],i);
        }
        smooth[0]=points[0];smooth[^1]=points[^1];
        for(int pass=0;pass<16;pass++)
        {
            for(int i=1;i<points.Length-1;i++)
                smooth[i]=Fit(.3f*guide[i]+.35f*(points[i-1]+points[i+1]),i);
            (points,smooth)=(smooth,points);
        }
        return points;
    }

    internal static float ObeliskToe(int x)=>obeliskFront[Math.Clamp(x,0,ObeliskWidth-1)];

    void ObeliskShaft()
    {
        var outline=new Vector3[2*ObeliskWidth+6];
        outline[0]=P(0,ObeliskMiddle,0);
        outline[ObeliskWidth+3]=P(ObeliskWidth,ObeliskMiddle,0);
        // Subpixel joins round the two sides in orbit without shifting
        // the first or last painted native column.
        float Side(float d)=>(ObeliskMiddle+d)*.5f;
        outline[1]=P(.125f,Side(obeliskFront[0]),0);
        outline[ObeliskWidth+2]=P(ObeliskWidth-.125f,Side(obeliskFront[^1]),0);
        outline[ObeliskWidth+4]=P(ObeliskWidth-.125f,Side(obeliskBack[^1]),0);
        outline[^1]=P(.125f,Side(obeliskBack[0]),0);
        for(int i=0;i<ObeliskWidth;i++)
        {
            outline[i+2]=P(i+.5f,obeliskFront[i],0);
            outline[outline.Length-2-i]=P(i+.5f,obeliskBack[i],0);
        }
        var shaftCenter=P(HalfWidth,ObeliskMiddle,0);
        var floor=P(HalfWidth,ObeliskBowlDepth,ObeliskFloor);
        for(int i=0;i<outline.Length;i++)
        {
            int j=(i+1)%outline.Length;
            var a=outline[i];var b=outline[j];
            var c=b with {Z=ObeliskLip};var d=a with {Z=ObeliskLip};
            var outside=(a+b)*.5f-shaftCenter;
            Quad(a,b,c,d,outside);
            Tri(shaftCenter,b,a,-Vector3.UnitZ);

            // In the native frame the rear inner lip is near row 4,
            // the dark inner wall ends near row 9, and the front lip
            // overlaps the spiral near row 25. The floor is level.
            Vector3 Bowl(Vector3 p,float rx,float rd,float z)
            {
                float x=(p.X-HalfWidth)/HalfWidth,depth=-p.Y-ObeliskMiddle;
                var direction=Vector2.Normalize(new Vector2(x,depth/(depth>0?17.5f:ObeliskMiddle)));
                return P(HalfWidth+direction.X*rx,ObeliskBowlDepth+direction.Y*rd,z);
            }
            var e=Bowl(d,ObeliskInnerWidth,ObeliskInnerDepth,ObeliskLip);var f=Bowl(c,ObeliskInnerWidth,ObeliskInnerDepth,ObeliskLip);
            var g=Bowl(d,14.65f,9.3f,ObeliskFloor);var h=Bowl(c,14.65f,9.3f,ObeliskFloor);
            Quad(d,c,f,e,Vector3.UnitZ);
            Quad(e,f,h,g,-outside+Vector3.UnitZ);
            Tri(floor,g,h,Vector3.UnitZ);
        }
    }
}
