namespace StardewPBR;

internal readonly record struct TerrainHeightRange(float Min,float Max)
{
    internal int Shade(float height)=>Max>Min
        ?(int)MathF.Round(255*Math.Clamp((height-Min)/(Max-Min),0,1)):128;

    internal static uint Gray(int shade)=>0xff000000u|(uint)shade*0x00010101u;
}

internal static class TerrainOverlay
{
    internal static TerrainHeightRange DrawHeight(Scene scene,Span<uint> gray,bool visibleSurfaces)
    {
        var height=new float[gray.Length];
        float scale=scene.Frame.Reconstruction.ZScale;
        var terrain=scene.Terrain;
        float low=float.PositiveInfinity,high=float.NegativeInfinity;
        for(int i=0;i<height.Length;i++)
        {
            int x=i%scene.W,y=i/scene.W;
            float z=terrain?.OrbitBackdropAt(x,y)==true?float.NaN:
                (visibleSurfaces?scene.Height[i]:
                 scene.Water is { } water && float.IsFinite(water.Bed.Height(i)) && terrain?.Visible(i)==true
                     ?water.Bed.Height(i):terrain?.Height(i)??scene.Height[i])*scale;
            height[i]=z;
            if(!float.IsFinite(z))continue;
            low=Math.Min(low,z);
            high=Math.Max(high,z);
        }
        var range=float.IsFinite(low)?new TerrainHeightRange(low,high):default;
        for(int i=0;i<height.Length;i++)
            gray[i]=float.IsFinite(height[i])?TerrainHeightRange.Gray(range.Shade(height[i])):0;
        return range;
    }
}
