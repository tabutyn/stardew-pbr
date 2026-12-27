using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class PickupVessel
{
    internal readonly record struct Ring(float Z,float Scale,float Shift=0);

    // Rings are ordered along the surface. After the lip, returning
    // inward and down models the inside of a cup or an inset lid.
    internal static void Turn(List<Facet> faces,Vector3 foot,float width,float depth,int sides,bool squared,
        params Ring[] rings)
    {
        Vector3 Point(int i,Ring ring)
        {
            float angle=(i%sides)*Tau/sides;
            float u=Cos(angle),v=Sin(angle);
            if(squared)
            {
                u=CopySign(Pow(Abs(u),.73f),u);
                v=CopySign(Pow(Abs(v),.73f),v);
            }
            return foot+new Vector3(ring.Shift+width*ring.Scale*u,depth*ring.Scale*v,ring.Z);
        }
        int end=rings.Length-1;
        var bottom=foot+new Vector3(rings[0].Shift,0,rings[0].Z);
        var top=foot+new Vector3(rings[end].Shift,0,rings[end].Z);
        for(int i=0;i<sides;i++)
        {
            for(int j=0;j<end;j++)
                SpriteProfiles.Quad(faces,Point(i,rings[j]),Point(i+1,rings[j]),
                    Point(i+1,rings[j+1]),Point(i,rings[j+1]));
            Cap(faces,bottom,Point(i+1,rings[0]),Point(i,rings[0]));
            Cap(faces,top,Point(i,rings[end]),Point(i+1,rings[end]));
        }
    }

    internal static void Cap(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c)
    {
        var n=Vector3.Cross(b-a,c-a);
        if(n.LengthSquared()>1e-8f)faces.Add(new(a,b,c,Vector3.Normalize(n)));
    }
}
