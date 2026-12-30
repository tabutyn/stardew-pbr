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

    internal static uint Ink(Facet face)
    {
        // The timber is inside the bore, clear of the stone lining.
        if(face.A.Z==Bottom && face.B.Z==Bottom && face.C.Z==Bottom)return 0xff0d0910;
        if(Vector2.Distance(new(face.A.X,face.A.Y),new(8,-8))>=6.74f)
            return face.Normal.Z>.3f?0xff525c79u:0xff343149u;
        return face.Normal.Z>.5f?0xff5584beu:0xff2c517du;
    }
}
