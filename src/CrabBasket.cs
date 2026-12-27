using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class CrabBasket
{
    internal static bool Frame(int columns,Vector2 origin,Vector2 extent)
    {
        int x=(int)Round(origin.X/16),y=(int)Round(origin.Y/16);
        return columns==24 && x>=0 && x<columns && y>=0 &&
            Abs(origin.X-x*16)<.025f && Abs(origin.Y-y*16)<.025f &&
            Abs(Abs(extent.X)-16)<.025f && Abs(extent.Y-16)<.025f &&
            x+y*columns is >=710 and <=714;
    }

    // The art projector samples source pixel centres.
    internal static int ScreenOrigin(float coordinate)=>(int)Ceiling(coordinate-.5f);

    // The stock draw adds its shoreline offset, then bobs by up to four
    // source pixels. These bounds also admit subpixel shake.
    internal static bool Position(Vector2 expected,Vector2 actual)
    {
        var offset=actual-expected;
        return Abs(offset.X)<=1.0f && offset.Y is >=-1 and <=5;
    }
}

internal sealed partial class Builder
{
    void CrabPotBasket()
    {
        // The broad wooden hoops and the lower floor remain solid. The
        // upright pieces are separate staves with daylight between them.
        const float x=8,depth=5;
        const int segments=20,staves=12;
        Turn(x,depth,6.18f,3.99f,24,(0,.92f),(.30f,1),(1.17f,1),(1.59f,.91f));
        Annulus(6.56f,1,7.34f,1.07f,.62f,.75f);
        Annulus(4.82f,.92f,5.81f,1.03f,.71f,.76f);
        Annulus(.84f,.91f,1.83f,1.02f,.74f,.69f);

        for(int i=0;i<staves;i++)
        {
            float angle=Tau*(i+.12f)/staves;
            Vector3 a=Edge(angle-.058f,.90f,1.28f),b=Edge(angle+.058f,.90f,1.28f);
            Vector3 c=Edge(angle+.05f,.96f,5.24f),d=Edge(angle-.05f,.96f,5.24f);
            Vector3 e=Edge(angle-.058f,.78f,1.28f),f=Edge(angle+.058f,.78f,1.28f);
            Vector3 g=Edge(angle+.05f,.84f,5.24f),h=Edge(angle-.05f,.84f,5.24f);
            Vector3 normal=new(Cos(angle),-Sin(angle),0);
            var tangent=new Vector3(-Sin(angle),-Cos(angle),0);
            Quad(a,b,c,d,normal);Quad(f,e,h,g,-normal);
            Quad(e,a,d,h,-tangent);Quad(b,f,g,c,tangent);
            Quad(d,c,g,h,Vector3.UnitZ);Quad(e,f,b,a,-Vector3.UnitZ);
        }

        // Thin sloping entrance funnel ends before the centre. The
        // interior has an open throat over the submerged basket floor.
        Annulus(3.48f,.49f,6.81f,.76f,.41f,.61f);

        Vector3 Edge(float angle,float radius,float z)=>
            P(x+6.78f*radius*Cos(angle),depth+4.44f*radius*Sin(angle),z);

        void Annulus(float z0,float outside0,float z1,float outside1,float inside0,float inside1)
        {
            for(int i=0;i<segments;i++)
            {
                float a=Tau*i/segments,b=Tau*(i+1)/segments,mid=(a+b)*.5f;
                Vector3 outside=new(Cos(mid),-Sin(mid),0);
                var p=Edge(a,outside0,z0);var q=Edge(b,outside0,z0);
                var r=Edge(b,outside1,z1);var s=Edge(a,outside1,z1);
                var t=Edge(a,inside0,z0);var u=Edge(b,inside0,z0);
                var v=Edge(b,inside1,z1);var w=Edge(a,inside1,z1);
                Quad(p,q,r,s,outside);Quad(u,t,w,v,-outside);
                Quad(s,r,v,w,Vector3.UnitZ);Quad(t,u,q,p,-Vector3.UnitZ);
            }
        }
    }
}
