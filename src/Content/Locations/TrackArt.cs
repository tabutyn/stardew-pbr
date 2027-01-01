namespace StardewPBR;

internal static class TrackArt
{
    internal static bool FenceTile(int tile)=>tile is >=358 and <=361 or >=383 and <=386 or 409;
}

internal static class OutdoorPair
{
    internal static Design? Match(int top,int bottom)=>(top,bottom) switch
    {
        (933,958)=>Design.TownCart,
        (1032,1057)=>Design.MapFareMeter,
        (100,129)=>Design.TownStump,
        (243,268)=>Design.MapTrailBox,
        (410,435)=>Design.MapTrailPost,
        (123,148)=>Design.ValleyPlanter,
        (220,245)=>Design.ValleyHay,
        _=>null
    };
}
