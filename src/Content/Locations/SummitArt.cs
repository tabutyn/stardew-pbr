namespace StardewPBR;

internal static class SummitArt
{
    internal const int Columns=16, RimSearch=16;
    internal const byte Sky=0, Floor=1, Rim=2;
    internal static bool Sheet(string name)=>name.Replace((char)92,'/').EndsWith("_outdoorstilesheet2",
        StringComparison.OrdinalIgnoreCase);
    internal static bool Native(Func<int,int,int> wall,Func<int,int,int> floor)=>
        wall(10,14)==157 && wall(11,14)==158 && wall(12,14)==159 &&
        wall(11,11)==45 && wall(13,12)==62 && floor(11,16)==125 && floor(13,16)==94;

    // The ending uses small decorative draws from menus, icons and other
    // atlases. Ordinary placed items are recognized before this check.
    internal static bool Overlay(string name)=>name.StartsWith("loosesprites/cursors",StringComparison.Ordinal) ||
        name.StartsWith("maps/menutiles",StringComparison.Ordinal) ||
        name is "maps/springobjects" or "tilesheets/crops" or "tilesheets/craftables";

    internal static bool Edge(int tile)=>tile is 44 or 45 or 46 or 47 or 59 or 60 or 61 or 62 or
        74 or 79 or 90 or 95;

    internal static byte TerrainInk(int tile,Design prop,byte r,byte g,byte b,byte alpha)=>
        alpha<128 || Model(prop) && Ink(prop,r,g,b)?Sky:Edge(tile)?Rim:Floor;

    internal static Design Prop(int tile)=>tile switch
    {
        13=>Design.MapSummitLimbLeft,
        15=>Design.MapSummitStump,
        30=>Design.MapSummitLimbRight,
        77=>Design.MapSummitBoulder,
        _=>Design.None
    };
    internal static bool Model(Design design)=>design is Design.MapSummitSeat or Design.MapSummitStump or
        Design.MapSummitLimbLeft or Design.MapSummitLimbRight or Design.MapSummitBoulder;

    internal static bool Ink(Design design,int r,int g,int b)
    {
        bool timber=b==0 && r>=51 && r>g;
        return design switch
        {
            Design.MapSummitBoulder => r>=58 && r>g && g>b && g-b<=11,
            Design.MapSummitLimbLeft or Design.MapSummitLimbRight => timber || g>r && g>b,
            _ => timber
        };
    }

    // The painted slope has no plane in the sky. The maximum rate of
    // change keeps Y=screen row+Z monotonic toward the edge.
    internal static float Rise(float distance)=>-Math.Clamp((distance-1)*.64f,0,8);
}

internal sealed partial class Builder
{
    // The bench is carved wood. Keep the seat and back together and leave
    // the clear ground below between the two short supports.
    void MapSummitSeat()
    {
        Box(1,47,0,11,3,6);
        Box(1,47,9,13,5,11);
        Box(2,7,1,11,0,4);
        Box(41,46,1,11,0,4);
    }

    void MapSummitStump()=>Turn(8,7,6.7f,6.5f,12,(0,1),(3,.81f),(6,.70f),(10,.72f));
    void MapSummitBoulder()=>Turn(8,7,6f,6.4f,14,(0,.72f),(2,.91f),(5,1),(9,.78f),(11,.3f));

    void MapSummitLimb(bool left)
    {
        float X(float x)=>left?x:16-x;
        var a=P(X(14),8,1.5f);
        var fork=P(X(6),6,4);
        Beam(a,fork,1.5f,1);
        Beam(fork,P(X(1),3,2),1,.25f);
        Beam(fork,P(X(4),11,6),1,.2f);
    }
}
