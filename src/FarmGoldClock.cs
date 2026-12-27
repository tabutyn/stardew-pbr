using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    const float ClockSeat=7.5f;
    const int ClockWidth=48,ClockHeight=80;
    static readonly Vector2 clockFace=new(23.5f,38.5f);
    internal static bool ClockToeShadow(int row,byte alpha)=>row is >=77 and <ClockHeight && alpha<255;

    // The native clock draws two rotating arms and a center pin from
    // Cursors over the dial. They are paint under the bezel.
    internal static bool ClockHandFrame(float u,float v,float width,float height)
    {
        static bool Near(float a,float b)=>MathF.Abs(a-b)<.02f;
        return Near(width,5) && (Near(u,369) && Near(v,399) && Near(height,9) ||
            Near(u,363) && Near(v,395) && Near(height,13)) ||
            Near(width,4) && Near(height,4) && Near(u,375) && Near(v,404);
    }

    internal static bool ClockDialContains(Vector2 lo,Vector2 hi,float left,float bottom)=>
        lo.X>=left+11 && hi.X<=left+36 &&
        lo.Y>=bottom-ClockHeight+26 && hi.Y<=bottom-ClockHeight+51;

    // Projected outer metal edge. The lower side shoulders step in at the
    // same rows as the paint, while the bezel rounds into the case at the top.
    static readonly Vector2[] clockOutline={
        new(16,20),new(23.5f,19),new(31,20),new(37,23),new(40,27.5f),new(41.5f,30),
        new(42,34),new(42,39),new(41.75f,44.75f),new(41,46.25f),new(40.5f,48),
        new(36,52),new(30,55),new(23.5f,56),new(17,55),new(11,52),new(7,48),
        new(6,46.25f),new(5,44.75f),new(5,39),new(5,34),new(5.5f,30),new(7,27.5f),new(10,23)
    };

    void GoldClock()
    {
        ClockPlinth();

        // The lower flourishes and vertical gold rails are all paint
        // on the same panel. Only the dial projects from the case.
        // The dark border bends two rows around both ends. The centre
        // extends forward to the last orange row above the gold base.
        float Edge(float x)=>x<11?2+2*Square((11-x)/4):x>36?2+2*Square((x-36)/4):2;
        static float Square(float t)=>t*t;
        // Keep that face continuous from the seat up behind the dial.
        float Crown(float x)=>54-8*Math.Max(0,Math.Max(14-x,x-33))/7;
        Extrude(2,26,ClockSeat,0,new[]{7f,8,9,10,11,14,33,36,37,38,39,40}
            .Select(x=>(x,Crown(x))).ToArray(),Edge);
        ClockBezel();
    }

    void ClockPlinth()
    {
        // The exposed wings are horizontal. At source rows 48–51 the
        // outer rear corners turn into the slab, not into the clock case.
        Vector2[] outline={
            new(3,0),new(45,0),new(48,3.3f),new(48,20.7f),
            new(44,26.35f),new(4,26.35f),new(0,20.7f),new(0,3.3f)
        };
        var pivot=new Vector2(24,12.5f);
        Vector3 At(Vector2 v,float z)=>P(v.X,v.Y,z);
        for(int i=0;i<outline.Length;i++)
        {
            var a=outline[i];var b=outline[(i+1)%outline.Length];
            var innerA=Vector2.Lerp(a,pivot,.022f);var innerB=Vector2.Lerp(b,pivot,.022f);
            var side=At((a+b)*.5f-pivot,0);
            Quad(At(a,0),At(b,0),At(b,6.65f),At(a,6.65f),side);
            Quad(At(a,6.65f),At(b,6.65f),At(innerB,ClockSeat),At(innerA,ClockSeat),Vector3.UnitZ);
            Tri(At(pivot,ClockSeat),At(innerA,ClockSeat),At(innerB,ClockSeat),Vector3.UnitZ);
            Tri(At(pivot,0),At(b,0),At(a,0),-Vector3.UnitZ);
        }
    }

    void ClockBezel()
    {
        // Retain a flat white dial behind the raised gold lip. Its dark
        // markings are paint on that plane. Close the ring's back so the
        // rounded outer lip joins the case on either side of the dial.
        const float backing=5,rim=.25f,dial=1.5f,shoulder=1.85f;
        Vector3 At(Vector2 p,float d)=>P(p.X,d,ClockHeight-p.Y-d);
        Vector2 Radial(Vector2 outer,float x,float y)
        {
            var v=outer-clockFace;
            float angle=MathF.Atan2(v.Y/16,v.X/18.5f);
            return clockFace+new Vector2(MathF.Cos(angle)*x,MathF.Sin(angle)*y);
        }
        for(int i=0;i<clockOutline.Length;i++)
        {
            var a=clockOutline[i];var b=clockOutline[(i+1)%clockOutline.Length];
            var c=Radial(a,15.4f,14.6f);var d=Radial(b,15.4f,14.6f);
            var e=Radial(a,11.85f,12.15f);var f=Radial(b,11.85f,12.15f);
            var side=(At(a,backing)+At(b,backing))*.5f-At(clockFace,backing);
            Quad(At(a,backing),At(b,backing),At(b,shoulder),At(a,shoulder),side);
            Quad(At(a,shoulder),At(b,shoulder),At(d,rim),At(c,rim),side+Vector3.UnitY*2);
            Quad(At(c,rim),At(d,rim),At(f,dial),At(e,dial),Vector3.UnitY-side*.15f);
            Tri(At(clockFace,dial),At(e,dial),At(f,dial),Vector3.UnitY);
            Tri(At(clockFace,backing),At(b,backing),At(a,backing),-Vector3.UnitY);
        }
    }
}
