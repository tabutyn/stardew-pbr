using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class PickupVessel
{
    internal readonly record struct Ring(float Z,float Scale,float Shift=0);

    // Rings are ordered along the surface. After the lip, returning
    // inward and down models the inside of a cup or an inset lid.
    internal static void Turn(List<Facet> faces,Vector3 foot,float width,float depth,int sides,bool squared,
        params Ring[] rings)=>
        Turn(faces,foot,width,depth,sides,squared,Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ,rings);

    internal static void Bottle(List<Facet> faces,Vector3 foot,Vector3 neck,float width,float depth,params Ring[] rings)
    {
        var axis=Vector3.Normalize(neck-foot);
        var across=Abs(axis.Z)>.999f?Vector3.UnitX:Vector3.Normalize(Vector3.Cross(Vector3.UnitZ,axis));
        Turn(faces,foot,width,depth,20,false,across,Vector3.Cross(axis,across),axis,rings);
    }

    static void Turn(List<Facet> faces,Vector3 foot,float width,float depth,int sides,bool squared,
        Vector3 across,Vector3 around,Vector3 axis,Ring[] rings)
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
            return foot+(ring.Shift+width*ring.Scale*u)*across+depth*ring.Scale*v*around+ring.Z*axis;
        }
        int end=rings.Length-1;
        var bottom=foot+rings[0].Shift*across+rings[0].Z*axis;
        var top=foot+rings[end].Shift*across+rings[end].Z*axis;
        for(int i=0;i<sides;i++)
        {
            for(int j=0;j<end;j++)
                SpriteProfiles.Quad(faces,Point(i,rings[j]),Point(i+1,rings[j]),
                    Point(i+1,rings[j+1]),Point(i,rings[j+1]));
            Cap(faces,bottom,Point(i+1,rings[0]),Point(i,rings[0]));
            Cap(faces,top,Point(i,rings[end]),Point(i+1,rings[end]));
        }
    }

    internal static void Handle(List<Facet> faces,Vector3 middle,float wide,float tall,float thickness)
    {
        const int sides=18;
        Vector3 At(int i,bool inside,bool rear)
        {
            float angle=i*Tau/sides;
            float scale=inside?.59f:1;
            return middle+new Vector3(wide*scale*Cos(angle),rear?-thickness:thickness,tall*scale*Sin(angle));
        }
        for(int i=0;i<sides;i++)
        {
            var a=At(i,false,false);var b=At(i+1,false,false);
            var c=At(i+1,true,false);var d=At(i,true,false);
            var e=At(i,false,true);var f=At(i+1,false,true);
            var g=At(i+1,true,true);var h=At(i,true,true);
            SpriteProfiles.Quad(faces,a,d,c,b);
            SpriteProfiles.Quad(faces,e,f,g,h);
            SpriteProfiles.Quad(faces,a,b,f,e);
            SpriteProfiles.Quad(faces,d,h,g,c);
        }
    }


    internal static void ThinTriangle(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c,float thickness)
    {
        var n=Vector3.Cross(b-a,c-a);
        if(n.LengthSquared()<.00001f)return;
        var rise=Vector3.Normalize(n)*thickness*.5f;
        Cap(faces,a+rise,b+rise,c+rise);
        Cap(faces,c-rise,b-rise,a-rise);
        SpriteProfiles.Quad(faces,a-rise,b-rise,b+rise,a+rise);
        SpriteProfiles.Quad(faces,b-rise,c-rise,c+rise,b+rise);
        SpriteProfiles.Quad(faces,c-rise,a-rise,a+rise,c+rise);
    }

    internal static void Cap(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c)
    {
        var n=Vector3.Cross(b-a,c-a);
        if(n.LengthSquared()>1e-8f)faces.Add(new(a,b,c,Vector3.Normalize(n)));
    }
}
