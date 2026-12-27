using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class PlantGeometry
{
    internal static Structure Stencil(List<Facet> faces,int width,int height,byte[] mask,float minimumHeight=0)
    {
        int back=Math.Max(1,(int)Ceiling(-faces.Min(f=>Min(f.A.Y,Min(f.B.Y,f.C.Y)))));
        int front=Math.Max(0,(int)Ceiling(faces.Max(f=>Max(f.A.Y,Max(f.B.Y,f.C.Y)))));
        return SpriteSkin.Shape(new Structure(faces.ToArray(),width,height,back,true,front),mask,false,
            preserveSolid:true,measuredContacts:true,minimumHeight:minimumHeight);
    }

    internal static void Stem(List<Facet> faces,Vector3 start,Vector3 end,float baseRadius,float tipRadius)
    {
        const int sides=10;
        Vector3 Point(Vector3 center,float radius,int i)
        {
            float angle=i*Tau/sides;
            return center+new Vector3(Cos(angle)*radius,Sin(angle)*radius,0);
        }
        for(int i=0;i<sides;i++)
        {
            var a=Point(start,baseRadius,i);
            var b=Point(start,baseRadius,i+1);
            var c=Point(end,tipRadius,i+1);
            var d=Point(end,tipRadius,i);
            SpriteProfiles.Quad(faces,a,b,c,d);
            faces.Add(new(start,b,a,-Vector3.UnitZ));
            faces.Add(new(end,d,c,Vector3.UnitZ));
        }
    }

    internal static void Lobe(List<Facet> faces,Vector3 center,Vector3 radii)
    {
        const int rings=5,sides=10;
        Vector3 Point(int ring,int side)
        {
            float phi=ring*PI/rings,theta=side*Tau/sides;
            return center+radii*new Vector3(Sin(phi)*Cos(theta),Sin(phi)*Sin(theta),-Cos(phi));
        }
        for(int ring=0;ring<rings;ring++)
        for(int i=0;i<sides;i++)
            SpriteProfiles.Quad(faces,Point(ring,i),Point(ring,i+1),Point(ring+1,i+1),Point(ring+1,i));
    }
}
