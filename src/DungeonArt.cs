namespace StardewPBR;

internal static class DungeonArt
{
    internal const int Columns=16;

    internal static bool Sheet(string name)
    {
        const string folder="maps/mines/";
        var asset=name.Replace((char)92,'/').ToLowerInvariant();
        return asset.StartsWith(folder,StringComparison.Ordinal) && asset[folder.Length..] is
            "mine" or "mine_dark" or "mine_frost" or "mine_lava" or "mine_lava_dark" or
            "mine_desert" or "mine_desert_dark";
    }

    internal static bool FixedCave(string? map)=>map?.Replace('\\','/').ToLowerInvariant() is
        "maps/farmcave" or "maps/island_farmcave" or "maps/skullcave" or "maps/witchwarpcave" or "maps/islandsoutheastcave";

    internal static bool Model(Design design)=>design is Design.MapDungeonLadder or Design.MapDungeonElevator;

    internal static bool Tile(Design design,int row,int tile)=>design switch
    {
        Design.MapDungeonLadder => (uint)row<=3 && tile==67+16*row,
        Design.MapDungeonElevator => (uint)row<=2 && tile==80+16*row,
        _=>false
    };

    // The same rails and steps are drawn into the native palettes. Use the
    // source alignment to leave their painted rock backing with the cave.
    internal static bool Ink(Design design,int u,int v)
    {
        int tile=u/16+Columns*(v/16),x=u&15,y=v&15;
        if(design==Design.MapDungeonLadder)
        {
            int row=(tile-67)/Columns*16+y;
            return x is >=1 and <=4 or >=11 and <=14 ||
                x is >=1 and <=14 && row is >=6 and <=57 && (row-6)%7<3;
        }
        return tile==80?y>=9 && x is >=1 and <=14 ||
            y is >=3 and <=8 && x is >=5 and <=10:x is >=1 and <=14;
    }

    internal static Kind Surface(int tile)
    {
        // The established wall stamps share indices across the palettes.
        // These additional stamps include wall-mounted ladders and doors
        // which follow the cave's silhouette until fitted as separate art.
        if(MineLobbyArt.WallTile(tile) || tile is 67 or 80 or 83 or 96 or 99 or 112 or 115)
            return Kind.Ridge;
        return MineLobbyArt.Rail(tile)?Kind.Paving:Kind.Ground;
    }
}

internal sealed partial class Builder
{
    void MapDungeonLadder()
    {
        Box(1.7f,4.4f,2,5,0,59);
        Box(11.6f,14.3f,2,5,0,59);
        for(int rung=0;rung<8;rung++)
        {
            float top=54-rung*7;
            Box(1.5f,14.5f,1,4,top-1.7f,top);
        }
    }

    void MapDungeonElevator()
    {
        Box(3,13,8,14,1,35);
        Box(1,4,4,12,0,36);
        Box(12,15,4,12,0,36);
        Box(1,15,4,12,32,37);
        Box(1,15,0,12,0,3);
        Box(1,15,3,12,3,5);
        Turn(8,7,2.8f,2.4f,10,(37,.73f),(40,1),(42,.65f));
    }
}
