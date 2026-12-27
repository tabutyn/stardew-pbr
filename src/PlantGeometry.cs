using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class PlantGeometry
{
    internal static Structure Stencil(List<Facet> faces,int width,int height,byte[] mask,float minimumHeight=0,
        bool separateShadowParts=false,bool physicalStencil=false)
    {
        int back=Math.Max(1,(int)Ceiling(-faces.Min(f=>Min(f.A.Y,Min(f.B.Y,f.C.Y)))));
        int front=Math.Max(0,(int)Ceiling(faces.Max(f=>Max(f.A.Y,Max(f.B.Y,f.C.Y)))));
        return SpriteSkin.Shape(new Structure(faces.ToArray(),width,height,back,true,front,separateShadowParts:separateShadowParts),mask,false,
            preserveSolid:!physicalStencil,measuredContacts:true,minimumHeight:minimumHeight,
            stenciledShadowGaps:physicalStencil && separateShadowParts);
    }

    // Seat a shaped pickup without moving its painted projection.
    internal static void Seat(List<Facet> faces)
    {
        float bottom=faces.Min(f=>Min(f.A.Z,Min(f.B.Z,f.C.Z)));
        if(MathF.Abs(bottom)<.0001f)return;
        var shift=new Vector3(0,-bottom,-bottom);
        for(int i=0;i<faces.Count;i++)
        {
            var f=faces[i];
            faces[i]=f with {A=f.A+shift,B=f.B+shift,C=f.C+shift};
        }
    }

    internal static void Mirror(List<Facet> faces,float edgeSum)
    {
        Vector3 Flip(Vector3 p)=>p with {X=edgeSum-p.X};
        for(int i=0;i<faces.Count;i++)
        {
            var f=faces[i];
            faces[i]=new(Flip(f.A),Flip(f.C),Flip(f.B),f.Normal with {X=-f.Normal.X},f.CastsShadow);
        }
    }

    // A curved blade has a thin underside and a raised midrib. Its
    // width is perpendicular to growth in the ground plane.
    internal static void Blade(List<Facet> faces,Vector3 start,Vector3 end,float breadth,float arch)
    {
        var across=Vector3.Normalize(Vector3.Cross(end-start,Vector3.UnitZ));
        var middle=Vector3.Lerp(start,end,.52f)+Vector3.UnitZ*arch;
        var shoulder=Vector3.Lerp(start,end,.79f)+Vector3.UnitZ*(arch*.74f);
        var raised=Vector3.UnitZ*.3f;
        var thin=Vector3.UnitZ*.23f;
        Band(start,0,middle,breadth);
        Band(middle,breadth,shoulder,breadth*.58f);
        Band(shoulder,breadth*.58f,end,0);

        void Band(Vector3 a,float wa,Vector3 b,float wb)
        {
            var l=a+across*wa;var r=a-across*wa;
            var nextL=b+across*wb;var nextR=b-across*wb;
            SpriteProfiles.Quad(faces,l,nextL,b+raised,a+raised);
            SpriteProfiles.Quad(faces,a+raised,b+raised,nextR,r);
            SpriteProfiles.Quad(faces,a-thin,b-thin,nextL,l);
            SpriteProfiles.Quad(faces,r,nextR,b-thin,a-thin);
        }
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
