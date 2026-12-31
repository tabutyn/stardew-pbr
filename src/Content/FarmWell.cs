using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal const int WellCenter=14;
    const int WellRim=20;
    const float PailWater=12.3f;
    static readonly Vector2 pailCenter=new(24,13.2f);
    // Blue spans in the native pail occupy rows 47–51. At this level
    // these are their plan-space corners, before the narrow wooden lip.
    static readonly Vector2[] pailOpening={
        new(21.25f,10.7f),new(26.75f,10.7f),new(29,12.3f),new(29,14.3f),
        new(28,15.7f),new(20,15.7f),new(19,14.3f),new(19,12.3f)
    };

    // Distance from the anchor to the last opaque stone in each
    // column of the native 48×75 drawing. The two outer posts cover
    // the back corners, so infer their depth from the opposite contour.
    static readonly int[] wellToe={
        11,10,8,7,5,4,4,3,3,3,2,2,2,2,1,1,1,1,1,1,1,1,1,1,
        1,1,1,1,1,1,1,1,1,1,2,2,2,2,3,3,4,5,6,7,8,9,11,14
    };
    static readonly int[] wellRear={
        17,18,20,21,22,23,23,24,25,25,26,26,26,27,27,27,27,27,27,27,27,27,27,27,
        27,27,27,27,27,27,27,27,27,27,27,26,26,26,25,25,24,24,23,22,20,19,17,16
    };

    // This premultiplied ink is the source's translucent ground falloff.
    internal static bool WellFootShadow(uint color)=>color==0xa307050fu || color==0x590b0012u;

    void FarmWell()
    {
        WellMasonry();
        WellRoof();
        foreach(int x in new[]{0,44})
            Box(x,x+4,WellCenter-1,WellCenter+1,WellRim,49);

        // The native rope occupies the three gold columns directly over
        // the pail. The upper end enters the underside of the canopy.
        Turn(24.5f,WellCenter,1.5f,.8f,12,(15,1),(48,1));
        WellPail();
    }

    void WellMasonry()
    {
        var outline=new List<Vector2>(100);
        outline.Add(new(0,wellToe[0]));
        for(int x=0;x<48;x++)outline.Add(new(x+.5f,wellToe[x]));
        outline.Add(new(48,wellToe[^1]));
        outline.Add(new(48,wellRear[^1]));
        for(int x=47;x>=0;x--)outline.Add(new(x+.5f,wellRear[x]));
        outline.Add(new(0,wellRear[0]));

        var center=new Vector2(24,WellCenter);
        for(int i=0;i<outline.Count;i++)
        {
            var a=outline[i];
            var b=outline[(i+1)%outline.Count];
            // The near lip is thinner in the art. A uniform inset
            // would cover the last blue rows of the hanging pail.
            Vector2 Inner(Vector2 p)=>center+(p-center)*new Vector2(.79f,p.Y<WellCenter?.86f:.76f);
            var c=Inner(b);var d=Inner(a);
            Vector3 At(Vector2 p,float z)=>P(p.X,p.Y,z);
            var outwards=At((a+b)*.5f-center,0);
            Quad(At(a,0),At(b,0),At(b,WellRim),At(a,WellRim),outwards);
            Quad(At(a,WellRim),At(b,WellRim),At(c,WellRim),At(d,WellRim),Vector3.UnitZ);
            Quad(At(d,1),At(c,1),At(c,WellRim),At(d,WellRim),-outwards);
            Quad(At(a,0),At(d,0),At(c,0),At(b,0),-Vector3.UnitZ);
            Tri(At(center,1),At(d,1),At(c,1),Vector3.UnitZ);
            Tri(At(center,0),At(c,0),At(d,0),-Vector3.UnitZ);
        }
    }

    void WellRoof()
    {
        float[] positions={0,1.125f,46.875f,48};
        Vector3[] Edge(float x)
        {
            bool corner=x is 0 or 48;
            float peak=corner?60:61,eave=corner?47:48;
            return new[]{P(x,1,eave),P(x,WellCenter,peak),P(x,27,eave),P(x,27,46),P(x,1,46)};
        }
        Vector3[] sides={Vector3.UnitZ,Vector3.UnitZ,-Vector3.UnitY,-Vector3.UnitZ,Vector3.UnitY};
        for(int i=1;i<positions.Length;i++)
        {
            var a=Edge(positions[i-1]);var b=Edge(positions[i]);
            for(int j=0;j<sides.Length;j++)
            {
                int next=(j+1)%sides.Length;
                Quad(a[j],b[j],b[next],a[next],sides[j]);
            }
            if(i==1)for(int j=1;j<a.Length-1;j++)Tri(a[0],a[j],a[j+1],-Vector3.UnitX);
            if(i==positions.Length-1)for(int j=1;j<b.Length-1;j++)Tri(b[0],b[j],b[j+1],Vector3.UnitX);
        }
    }

    void WellPail()
    {
        var handle=new (float X,float Z)[]{(20,12.75f),(21.5f,14.1f),(24.5f,15.3f),(27,14.1f),(28,12.75f)};
        var back=new Dictionary<float,float>{{20,16.05f},{21.5f,15.1f},{24.5f,14.05f},{27,15.1f},{28,16.05f}};
        // The rope meets an arched handle. Both ends attach on the far
        // side of the pail, leaving the painted water face in front open.
        Extrude(0,0,0,.45f,handle,frontAt:x=>back[x],backAt:x=>back[x]+.45f);

        Vector2 Expand(Vector2 p)=>pailCenter+(p-pailCenter)*new Vector2(1.17f,1.19f);
        Vector2 Taper(Vector2 p)=>pailCenter+(p-pailCenter)*.77f;
        Vector3 At(Vector2 p,float z)=>P(p.X,p.Y,z);
        for(int i=0;i<pailOpening.Length;i++)
        {
            var a=pailOpening[i];
            var b=pailOpening[(i+1)%pailOpening.Length];
            var c=Expand(b);var d=Expand(a);
            var e=Taper(d);var f=Taper(c);
            var g=Taper(b);var h=Taper(a);
            var outwards=At((a+b)*.5f-pailCenter,0);
            Quad(At(d,PailWater),At(c,PailWater),At(b,PailWater),At(a,PailWater),Vector3.UnitZ);
            Quad(At(e,10.45f),At(f,10.45f),At(c,PailWater),At(d,PailWater),outwards);
            Quad(At(a,PailWater),At(b,PailWater),At(g,10.9f),At(h,10.9f),-outwards);
            Tri(At(pailCenter,10.45f),At(e,10.45f),At(f,10.45f),-Vector3.UnitZ);
            Tri(At(pailCenter,10.9f),At(g,10.9f),At(h,10.9f),Vector3.UnitZ);
        }
    }

    static void WellPailWater(List<Facet> triangles,Vector3 scale)
    {
        Vector3 At(Vector2 p)=>P(p.X,p.Y,PailWater)*scale;
        for(int i=0;i<pailOpening.Length;i++)
            triangles.Add(new(At(pailCenter),At(pailOpening[i]),At(pailOpening[(i+1)%pailOpening.Length]),
                Vector3.UnitZ,CastsShadow:false));
    }
}
