namespace StardewPBR;

internal static class StandardFarmLayout
{
    internal const int Width=80*16,Height=65*16;

    internal static bool Native(Func<int,int,int> wall)=>
        (wall(10,7),wall(39,7),wall(42,7),wall(46,6))==(543,544,541,371) &&
        (wall(0,19),wall(3,35),wall(75,62))==(543,371,542);
}
