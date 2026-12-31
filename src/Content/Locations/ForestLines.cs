using Point=System.ValueTuple<int,int>;

namespace StardewPBR;

internal static class ForestLines
{
    internal const int Size=120*16;
    internal const int SewerStairTop=1513,SewerStairBottom=1584;
    internal static readonly Point[] SewerCrest={(1473,1539),(1490,1522),(1535,1522),(1550,1537),(1564,1537)};
    internal const int SewerApronRight=1624;
    internal static readonly Point[] SewerToe={(1473,1591),(1504,1591),(1536,1594),(1564,1584)};

    // The paired seven-tile faces use mixed, interrupted rock stacks.
    // Require the actual native contacts on both sides of the river.
    internal static bool Matches(Func<int,int,int> tile)=>
        (tile(30,100),tile(30,101),tile(30,106),tile(30,107))==(467,492,518,543) &&
        (tile(80,100),tile(80,101),tile(80,106),tile(80,107))==(468,492,517,542);
}
