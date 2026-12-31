using System.Numerics;

namespace StardewPBR;

// Positions are local to the front left corner of a 16px dungeon tile.
// One perimeter drives the cut in the floor, the lip and the inner wall.
internal static class MineShaftMouth
{
    internal const int Sides=32;
    internal const float Bottom=-24;
    internal static readonly Vector3 Center=new(8,-8,0);
    internal static Vector3 Square(int i)
    {
        int t=2*(i%8);
        return (i%Sides/8) switch {
            0=>new(t,-16,0),1=>new(16,t-16,0),2=>new(16-t,0,0),_=>new(0,-t,0)
        };
    }
    internal static Vector3 Lip(int i)=>Center+7.5f*Vector3.Normalize(Square(i)-Center);
    internal static Vector3 Bore(int i)=>Center+.9f*(Lip(i)-Center)-Vector3.UnitZ;

    // Reuse the cylinder, rails and rungs in orbit and all light passes.
    // At the painted angle the lip has an irregular outline, and the two
    // projecting rail tips extend outside the bore. Carry the physical
    // intersections through that exact atlas alpha mask, including Z < 0.
    internal static Structure Fit(Structure body,byte[] mask)
    {
        var faces=new List<Facet>();
        for(int y=0;y<16;y++)
        for(int x=0;x<16;x++)
        {
            if(mask[y*16+x]==0)continue;
            if(!body.Hit(x,y,out float z,out var normal))
            {
                z=0;
                normal=Vector3.UnitZ;
            }
            if(y<10 && x is 2 or 3 or 4 or 11 or 12 or 13)
            {
                // Edge pixels of each wooden post share its front plane.
                if(body.Hit(x<8?3:12,y,out float rail,out var n)){z=rail;normal=n;}
            }
            var a=ArtCamera.Surface(x,y-16,z);
            var b=a+Vector3.UnitX;var d=a+Vector3.UnitY;
            var c=b+Vector3.UnitY;
            faces.Add(new(a,b,c,normal,false));
            faces.Add(new(a,c,d,normal,false));
        }
        return new(faces.ToArray(),16,16,body.RearDepth,physicalFaces:body.WorldFaces,signedContacts:true)
            {NativeContacts=true};
    }

    internal static uint Ink(Facet face)
    {
        // The timber is inside the bore, clear of the stone lining.
        if(face.A.Z==Bottom && face.B.Z==Bottom && face.C.Z==Bottom)return 0xff0d0910;
        if(Vector2.Distance(new(face.A.X,face.A.Y),new(8,-8))>=6.74f)
            return face.Normal.Z>.3f?0xff525c79u:0xff343149u;
        return face.Normal.Z>.5f?0xff5584beu:0xff2c517du;
    }
}
