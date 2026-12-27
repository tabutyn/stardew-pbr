using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    const float StableDeck=2,StableWallNear=28,StableWallFar=30;
    const float StableWater=10;
    static readonly Vector2 stablePail=new(54,20.5f);
    static float StableRoofAt(float x)=>48.625f+x*.25f;

    void FarmStable()
    {
        // The planks in rows 78–95 form a low level deck. The yellow
        // paint at the left and the diagonal board are in that floor plane.
        Box(2,62,0,32,0,StableDeck);
        Extrude(0,20,0,0,new[]{(0f,StableDeck),(2f,StableDeck)},backAt:x=>18.5f+1.25f*x);
        Extrude(0,20,0,0,new[]{(62f,StableDeck),(64f,StableDeck)},backAt:x=>20.5f+1.25f*(64-x));

        // Opposite roof edges follow the same 1:4 rise along X. The cover
        // has one pitch and does not lean from front to back.
        Eaves(3.75f,32,3,(0,StableRoofAt(0)),(64,StableRoofAt(64)));
        StablePost(2,8);
        StablePost(57,62);
        Box(1,9,16.5f,18.5f,StableDeck,4);
        Box(55,63,16.5f,19,StableDeck,4.5f);

        // The four open panes come from the transparent sections of the
        // back wall. A thin horizontal rail splits both pairs of panes.
        StableWall(2,40,StableDeck);
        StableWall(43,46,StableDeck);
        StableWall(49,62,StableDeck);
        foreach(int x in new[]{40,46})
        {
            Box(x,x+3,StableWallNear,StableWallFar,StableDeck,21);
            Box(x,x+3,StableWallNear,StableWallFar,27,28);
            StableWall(x,x+3,34);
        }

        StableFeedTrough();
        StableHayRoll();
        StableWaterPail();
    }

    void StablePost(float left,float right)=>
        Roof(16.5f,20.5f,StableDeck,(left,StableRoofAt(left)-3),(right,StableRoofAt(right)-3));

    void StableWall(float left,float right,float bottom)=>
        Roof(StableWallNear,StableWallFar,bottom,(left,StableRoofAt(left)-3),(right,StableRoofAt(right)-3));

    void StableFeedTrough()
    {
        // The back lip is painted at y61 and the near lip at y68.
        // The dark fill between them lies below the horizontal rim.
        const float left=21,right=47,near=19.5f,far=26.5f,rim=8.5f;
        Box(left,right,near,far,StableDeck,6.5f);
        Box(left,right,near,near+1.25f,6.5f,rim);
        Box(left,right,far-1.25f,far,6.5f,rim);
        Box(left,left+1,near+1.25f,far-1.25f,6.5f,rim);
        Box(right-1,right,near+1.25f,far-1.25f,6.5f,rim);
    }

    void StableHayRoll()
    {
        // Rounded ends face along Y. The painted dark center sits low
        // above the deck, to the left of the square trough.
        const float cx=15.5f,cz=6.5f,rx=5.5f,rz=4.5f;
        const int sides=20;
        for(int i=0;i<sides;i++)
        {
            Vector3 At(int sample,float d,float scale)
            {
                float angle=2*MathF.PI*sample/sides;
                return P(cx+rx*scale*MathF.Cos(angle),d,cz+rz*scale*MathF.Sin(angle));
            }
            var a=At(i,19,.84f);var b=At(i+1,19,.84f);
            var c=At(i,20,1);var d=At(i+1,20,1);
            var e=At(i,24,1);var f=At(i+1,24,1);
            var g=At(i,25,.86f);var h=At(i+1,25,.86f);
            var side=(c+d)*.5f-P(cx,20,cz);
            Quad(a,b,d,c,side+Vector3.UnitY);
            Quad(c,d,f,e,side);
            Quad(e,f,h,g,side-Vector3.UnitY);
            Tri(P(cx,19,cz),a,b,Vector3.UnitY);
            Tri(P(cx,25,cz),h,g,-Vector3.UnitY);
        }
    }

    // The blue water occupies x50–56, rows 63–67. This ellipse is
    // horizontal in the stall, with its visible right lip behind the post.
    static Vector2 StablePailRim(int i)
    {
        float angle=2*MathF.PI*i/20;
        return stablePail+new Vector2(3.85f*MathF.Cos(angle),2.65f*MathF.Sin(angle));
    }

    void StableWaterPail()
    {
        for(int i=0;i<20;i++)
        {
            var a=StablePailRim(i);var b=StablePailRim(i+1);
            Vector3 At(Vector2 p,float size,float z)
            {
                var xy=stablePail+(p-stablePail)*size;
                return P(xy.X,xy.Y,z);
            }
            var side=P((a.X+b.X)*.5f-stablePail.X,(a.Y+b.Y)*.5f-stablePail.Y,0);
            var center=P(stablePail.X,stablePail.Y,StableDeck);
            var c=At(a,1.3f,StableWater);var d=At(b,1.3f,StableWater);
            var e=At(a,1,StableWater);var f=At(b,1,StableWater);
            var g=At(a,.96f,StableDeck);var h=At(b,.96f,StableDeck);
            Quad(g,h,d,c,side);
            Quad(c,d,f,e,Vector3.UnitZ);
            Quad(e,f,At(b,.75f,StableDeck+.5f),At(a,.75f,StableDeck+.5f),-side);
            Tri(center,h,g,-Vector3.UnitZ);
            Tri(center+Vector3.UnitZ*.5f,At(a,.75f,StableDeck+.5f),At(b,.75f,StableDeck+.5f),Vector3.UnitZ);
        }
    }

    static void StablePailWater(List<Facet> faces,Vector3 scale)
    {
        Vector3 At(Vector2 p)=>P(p.X,p.Y,StableWater)*scale;
        for(int i=0;i<20;i++)
            faces.Add(new(At(stablePail),At(StablePailRim(i)),At(StablePailRim(i+1)),
                Vector3.UnitZ,CastsShadow:false));
    }
}
