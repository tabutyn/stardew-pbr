using System.Numerics;

namespace StardewPBR;

internal static class CapsuleArt
{
    internal static bool Model(Design design)=>design is Design.StrangeCapsule or Design.BrokenCapsule;

    internal static Design Frame(int index)=>index switch {
        96 or 97=>Design.StrangeCapsule,98=>Design.BrokenCapsule,_=>Design.None
    };

    // Filled glass, the pale fracture and solid rims are native paint.
    // Alpha 171 belongs to the purple contact stamp under the vessel.
    internal static bool Solid(uint ink)=>(ink>>24) is 120 or >=231;
}

internal sealed partial class Builder
{
    void Capsule(bool broken)
    {
        Turn(8,5.85f,7.75f,5.0f,24,(0,.66f),(1.0f,.93f),(3.15f,1),(4.5f,.85f));
        Turn(8,5.85f,7.55f,4.9f,24,(18.6f,.88f),(19.6f,1),(21.15f,.99f),(22.05f,.79f),
            (22.05f,.53f),(21.35f,.49f));
        Box(3.65f,5.55f,3.75f,5.45f,20.9f,22.2f);
        Box(10.45f,12.35f,3.75f,5.45f,20.9f,22.2f);

        const int sides=24;
        const float bottom=4.08f,top=19.15f;
        int glassStart=faces.Count;
        float Edge(int i)
        {
            if(!broken)return bottom;
            return (i%sides) switch {
                14=>5.5f, 15=>6.55f, 16=>7.0f, 17=>9.75f,
                18=>11.4f, 19=>9.4f, 20=>8.45f, 21=>6.15f,
                _=>bottom
            };
        }
        Vector3 At(int i,float z,bool outside)
        {
            float angle=(i%sides)*MathF.Tau/sides;
            float rx=outside?7.15f:6.77f,ry=outside?4.62f:4.23f;
            return P(8+rx*MathF.Cos(angle),5.85f+ry*MathF.Sin(angle),z);
        }
        for(int i=0;i<sides;i++)
        {
            float a=Edge(i),b=Edge(i+1);
            var outerA=At(i,a,true);var outerB=At(i+1,b,true);
            var innerA=At(i,a,false);var innerB=At(i+1,b,false);
            var topA=At(i,top,true);var topB=At(i+1,top,true);
            var innerTopA=At(i,top,false);var innerTopB=At(i+1,top,false);
            var outward=(outerA+outerB)*.5f-P(8,5.85f,(a+b)*.5f);
            Quad(outerA,outerB,topB,topA,outward);
            Quad(innerB,innerA,innerTopA,innerTopB,-outward);
            Quad(innerA,innerB,outerB,outerA,-Vector3.UnitZ);
            Quad(topA,topB,innerTopB,innerTopA,Vector3.UnitZ);
        }
        transparentFaces??=new();
        for(int i=glassStart;i<faces.Count;i++)transparentFaces.Add(i);
    }
}
