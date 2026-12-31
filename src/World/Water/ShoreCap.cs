namespace StardewPBR;

// Native upper rim profiles shared by coast fitting, capture and terrain.
internal static class ShoreCap
{
    internal const int NorthFace=184;
    internal const int ArtSize=16;
    static readonly byte[] westCap={16,16,15,14,12,11,10,9,8,7,6,5,4,4,3,3};
    internal static bool NorthBank(int tile)=>tile is 183 or NorthFace or 185 or 211;
    internal static int CapRows(int tile,int column)=>tile switch
    {
        183=>westCap[column],
        185=>westCap[ArtSize-1-column],
        NorthFace or 211=>3,
        _=>0
    };
    internal static bool NorthCap(int tile,int x,int y)=>y%ArtSize<CapRows(tile,x%ArtSize);
}
