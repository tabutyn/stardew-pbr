using System.Numerics;

namespace StardewPBR;

internal static class IslandTreehouseArt
{
    // One aligned atlas block spans the trunk, canopy, veranda and
    // root flare. Unrelated stair and jungle tiles overlay this block.
    internal static bool Tile(int x,int y,int index)=>
        (uint)x<8 && (uint)y<8 && index==780+y*32+x;

    internal static bool Step(int x,int y,int index) =>
        x is 21 or 22 && (y==11 && index==944+x-21 ||
                         y is 12 or 13 && index==976+x-21);

    internal static float Height(float row)=>Math.Clamp((224-row)*.5f,0,24);

    // Only the front of the trunk has a window and entrance. Map bark
    // and leafy parts from their own swatches onto the hidden surfaces.
    internal static Vector2 HiddenPaint(Proxy proxy,Vector3 point,float level)
    {
        var art=proxy.Art;
        float z=(point.Z-level)/art.Height;
        float along=point.X-art.X+(proxy.Front+level-point.Y)*.7f;
        float u,v;
        if(z>.56f)
        {
            u=70+MathF.Abs(along)%27;
            v=11+MathF.Abs(along+z*46)%22;
        }
        else
        {
            u=46+MathF.Abs(along)%16;
            v=65+MathF.Abs((.56f-z)*72)%37;
        }
        return new(art.X+u*art.Width/128,art.Y+v*art.Height/128);
    }
}

internal sealed partial class Builder
{
    void MapIslandTreehouse()
    {
        // An irregular trunk sits behind the carved doorway. Its
        // widening base is separate from the projecting veranda.
        Turn(72,41,40,25,18,(0,1),(8,1),(16,.89f),(28,.77f),(53,.63f),(65,.69f),(75,.62f));
        Turn(76,43,50,24,18,(60,.56f),(70,.83f),(81,1),(89,.79f),(94,.48f));
        Across(19,56,0,(23,0),(29,15),(37,35),(43,42),(51,29));
        Across(99,123,0,(22,0),(26,10),(35,30),(43,28),(51,0));

        Box(57,102,0,27,1,7);
        Box(61,67,8,25,6,19);
        Box(92,99,8,25,6,19);
        Box(64,70,18,33,14,33);
        Box(91,97,18,33,14,33);
        Box(64,97,19,36,33,39);

        // The boards around the doorway follow the outer curve, while
        // the open center looks into the darker, recessed trunk.
        Box(70,90,30,36,10,14);
        Box(69,75,32,39,20,44);
        Box(87,93,32,39,20,44);
        Box(69,93,32,39,44,48);
    }
}
