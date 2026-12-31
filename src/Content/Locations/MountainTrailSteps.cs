namespace StardewPBR;

internal static class MountainTrailSteps
{
    internal const int Left=9*16,Right=11*16,End=3*16;

    // The upper approach belongs beyond this map's north border.
    // Leave a forward run on the three visible board tiles.
    internal static readonly WalkLevels.NativeStair Stair=new(
        new GroundRamp(Left,Right,0,End,WalkLevels.Rise,0,0,0){High=42},31);

    internal static bool Native(Func<int,int,int> floor,Func<int,int,int> stone)=>
        (floor(9,0),floor(10,0),floor(9,1),floor(10,1),floor(9,2),floor(10,2))==
            (338,339,339,338,338,339) &&
        (floor(9,3),floor(10,3),floor(9,4),floor(10,4),stone(8,4),stone(11,4))==
            (405,405,276,278,544,541);

    internal static ElevationEdits Guides(ElevationEdits survey)=>
        WalkLevels.MarkStairs(survey,(Left,Right,0,End));
}
