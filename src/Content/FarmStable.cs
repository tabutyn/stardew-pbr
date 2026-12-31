using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    const float StableDeck=2,StableWallNear=28,StableWallFar=29;
    const float StableWater=10;
    static readonly Vector2 stablePail=new(54,20.5f);
    static float StableRoofAt(float x)=>51.625f+x*.25f;

    void FarmStable()
    {
        // The two front posts and knee brace rise from the plank deck.
        Box(2,62,0,32,0,StableDeck);
        Extrude(0,20,0,0,new[]{(0f,StableDeck),(2f,StableDeck)},backAt:x=>18.5f+1.25f*x);
        Extrude(0,20,0,0,new[]{(62f,StableDeck),(64f,StableDeck)},backAt:x=>20.5f+1.25f*(64-x));

        // Opposite roof edges follow the same 1:4 rise along X. The cover
        // has one pitch and does not lean from front to back.
        // The red edge ends at rise 58 at x32. Keep the rear
        // silhouette fixed while clearing the dark wall boards.
        Eaves(0,StableWallFar,2,(0,StableRoofAt(0)),(64,StableRoofAt(64)));
        StablePost(2,8);
        // Binding around the left post projects one column over the
        // slab. The horizontal strap crosses the shaft at rise 19.
        foreach(int x in new[]{1,8,56,62})Box(x,x+1,0,3,16,20);
        StablePost(57,62);
        Box(1,9,0,5,StableDeck,4);
        Box(56,63,0,5,StableDeck,4.5f);
        // At x49..57 the dark diagonal runs up eight rows to the post.
        Extrude(0,2,0,3,new[]{(49f,4.75f),(57f,12.75f)});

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
        Roof(0,4,StableDeck,(left,StableRoofAt(left)-2),(right,StableRoofAt(right)-2));

    void StableWall(float left,float right,float bottom)=>
        Roof(StableWallNear,StableWallFar,bottom,(left,StableRoofAt(left)-2),(right,StableRoofAt(right)-2));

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
        // In the 96-row frame hay begins at row 63. Keep the upper
        // tangent on that row and the bottom tangent on the deck.
        DisplayRod(P(15.5f,15,6),P(15.5f,23,6),4,4,24);
        // The loose golden course continues at x8..14, rows 81..91.
        Across(8,15,StableDeck,(1,3),(3,5),(9,5),(11,4));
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
