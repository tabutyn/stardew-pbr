namespace StardewPBR;

internal static class ElevationScale
{
    internal const int Step=16,LastBand=7;
    static readonly uint[] colors=
    {
        0xff844b22, // water and other depressions
        0xff58794c, 0xff60a482, 0xff69acb9, 0xff649fd9,
        0xff5680bd, 0xff5d6aa6, 0xffa49cb9, 0xffe7dfe5
    };

    internal static uint Color(float height)
    {
        if(height<-.01f)return colors[0];
        int band=Math.Clamp((int)MathF.Floor(height/Step),0,colors.Length-2);
        return colors[band+1];
    }
}
