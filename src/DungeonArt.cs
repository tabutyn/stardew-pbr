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

    internal const int CompactColumns=6;
    internal static bool CompactCave(string? map)=>map?.Replace('\\','/').ToLowerInvariant() is
        "maps/islandnorthcave1" or "maps/islandwestcave1";
    internal static bool CompactSheet(string name)=>
        name.Replace('\\','/').Equals("maps/cave",StringComparison.OrdinalIgnoreCase);
    internal static bool CompactMatte(int red,int green,int blue)=>(red,green,blue)==(6,1,7);
    // The compact atlas also contains freestanding stones and puzzle art.
    internal static Kind CompactSurface(int tile)=>tile is >=0 and <=4 or >=6 and <=12 or 17 or 18 or
        >=23 and <=29 or 35 or 41?Kind.Ridge:Kind.Ground;

    // A complete cave capture can include disconnected Back-layer strips
    // along its outside edges. They remain paint, with no floor behind it.
    internal static void CutDetachedBorderFloor(byte[] paint,int width,int height,Func<int,bool> water)
    {
        var visited=new bool[paint.Length];
        foreach(int edge in new[]{0,width-1})
        {
            if(visited[edge] || Enumerable.Range(0,height).Any(y=>paint[y*width+edge]!=MineLobbyArt.Floor))continue;
            var floor=new List<int>{edge};
            visited[edge]=true;
            bool outside=true;
            for(int j=0;j<floor.Count;j++)
            {
                int i=floor[j],x=i%width,y=i/width;
                if(x==width/2 || water(i))outside=false;
                if(x>0)Visit(i-1);
                if(x+1<width)Visit(i+1);
                if(y>0)Visit(i-width);
                if(y+1<height)Visit(i+width);
            }
            if(outside)
                foreach(int i in floor)paint[i]=MineLobbyArt.Void;

            void Visit(int i)
            {
                if(visited[i] || paint[i]!=MineLobbyArt.Floor)return;
                visited[i]=true;
                floor.Add(i);
            }
        }
    }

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
