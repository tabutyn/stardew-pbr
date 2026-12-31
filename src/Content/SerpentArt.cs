using System.Numerics;

namespace StardewPBR;

internal static class SerpentArt
{
    internal readonly record struct Pose(Vector2 Center,Vector2 Foot)
    {
        internal bool Matches(Vector2 center)=>Vector2.DistanceSquared(Center,center)<=.5f;
    }

    // The native 32-pixel quads rotate around the same center for the
    // head, each body link and the tail. The collision plane lies below
    // that pivot. Segment.Z stores its angle rather than its height.
    internal static Pose At(float gameX,float gameY,int originX,int originY)
    {
        var center=new Vector2(gameX*.25f-originX+16,gameY*.25f-originY+12);
        return new(center,center+new Vector2(0,12));
    }

    internal static bool Stock(string? asset)=>asset!=null &&
        (Royal(asset) || asset.Replace((char)92,'/').Equals("Characters/Monsters/Serpent",StringComparison.OrdinalIgnoreCase));

    internal static bool Royal(string? asset)=>asset!=null && asset.Replace((char)92,'/')
        .Equals("Characters/Monsters/Royal Serpent",StringComparison.OrdinalIgnoreCase);

    internal static bool Part(float u,float v,float width,float height)
    {
        float frame=MathF.Round(u/32),row=MathF.Round(v/32);
        return frame is >=0 and <=3 && row>=0 && MathF.Abs(u-32*frame)<.01f &&
            MathF.Abs(v-32*row)<.01f &&
            MathF.Abs(MathF.Abs(width)-32)<.01f && MathF.Abs(MathF.Abs(height)-32)<.01f;
    }

    internal static bool Accessory(string? asset,float u,float v)=>Royal(asset) &&
        MathF.Abs(u-96)<.01f && MathF.Abs(v)<.01f;
}
