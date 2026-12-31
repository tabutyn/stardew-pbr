namespace StardewPBR;

internal enum DungeonBackdrop { Mine,Slime,Desert,Quarry }

internal static class DungeonArt
{
    internal const int Columns=16;

    static string Palette(string name)
    {
        const string folder="maps/mines/";
        var asset=name.Replace((char)92,'/').ToLowerInvariant();
        return asset.StartsWith(folder,StringComparison.Ordinal)?asset[folder.Length..]:"";
    }

    static bool Standard(string palette)=>palette is
        "mine" or "mine_dark" or "mine_frost" or "mine_lava" or "mine_lava_dark" or
        "mine_desert" or "mine_desert_dark";

    internal static bool Sheet(string name)=>Standard(Palette(name));

    // These native palettes retain the terrain stamp layout. Fixture
    // recipes still require the original atlas validation.
    internal static bool TerrainSheet(string name)
    {
        string palette=Palette(name);
        return Standard(palette) || palette is "mine_slime" or "mine_quarryshaft" or "mine_dino" or "mine_frost_dark" or
            "mine_dangerous" or "mine_dark_dangerous" or "mine_frost_dangerous" or "mine_frost_dark_dangerous" or
            "mine_lava_dangerous" or "mine_lava_dark_dangerous" or "mine_desert_dangerous" or
            "mine_desert_dark_dangerous" or "mine_slime_dangerous";
    }

    internal static DungeonBackdrop Backdrop(string name)=>Palette(name) switch
    {
        "mine_slime_dangerous"=>DungeonBackdrop.Slime,
        "mine_desert_dark_dangerous"=>DungeonBackdrop.Desert,
        "mine_quarryshaft"=>DungeonBackdrop.Quarry,
        _=>DungeonBackdrop.Mine
    };

    internal static bool Matte(DungeonBackdrop backdrop,int red,int green,int blue)=>backdrop switch
    {
        DungeonBackdrop.Slime=>(red|green|blue)==0,
        DungeonBackdrop.Desert=>(red,green,blue)==(1,0,1),
        // The quarry has several dark mottled backdrop colors. Its
        // masonry starts at higher green values even in its toe shadows.
        DungeonBackdrop.Quarry=>red<50 && green<19 && blue<50,
        _=>MineLobbyArt.VoidInk(red,green,blue)
    };

    internal static bool FixedCave(string? map)=>map?.Replace('\\','/').ToLowerInvariant() is
        "maps/farmcave" or "maps/island_farmcave" or "maps/skullcave" or "maps/witchwarpcave" or "maps/islandsoutheastcave";

    internal static bool SkullEntry(string? path)=>path?.Replace((char)92,'/').Equals(
        "maps/skullcave",StringComparison.OrdinalIgnoreCase)==true;
    internal static bool WitchEntry(string? path)=>path?.Replace((char)92,'/').Equals(
        "maps/witchwarpcave",StringComparison.OrdinalIgnoreCase)==true;

    internal static bool EntryRoom(bool skull,int width,int height,Func<int,int,int> wall)=>
        skull ? width==16 && height==10 && (wall(6,0),wall(4,1),wall(9,4))==(93,65,133):
            width==10 && height==10 && (wall(1,1),wall(7,1),wall(0,5))==(85,109,148);

    // The painted skull and its plinth complete the right-hand stone
    // course. The wooden door is mounted against the left-hand course.
    internal static bool EntryWall(int tile)=>tile is 270 or 271 or 286 ||
        tile is >=299 and <=351 && (tile-299)%16<5;

    internal const int LairColumns=8;

    internal static bool Lair(string? map)=>map?.Replace('\\','/').Equals(
        "Maps/BugLand",StringComparison.OrdinalIgnoreCase)==true;

    internal static bool LairSheet(string name)=>
        name.Replace('\\','/').Equals("Maps/BugLandTiles",StringComparison.OrdinalIgnoreCase);

    // Native short ledges use two rows. The purple tiles underneath are
    // floor shadows, and the large violet rocks are separate props.
    internal static Kind LairSurface(int tile)=>tile is >=41 and <=43 or >=49 and <=51?
        Kind.Ridge:Kind.Ground;

    internal const int CompactColumns=6;
    internal static bool CompactCave(string? map)=>map?.Replace('\\','/').ToLowerInvariant() is
        "maps/islandnorthcave1" or "maps/islandwestcave1";
    internal static bool CompactSheet(string name)=>
        name.Replace('\\','/').Equals("maps/cave",StringComparison.OrdinalIgnoreCase);
    internal static bool CompactMatte(int red,int green,int blue)=>(red,green,blue)==(6,1,7);
    // The compact atlas also contains freestanding stones and puzzle art.
    internal static Kind CompactSurface(int tile)=>tile is >=0 and <=4 or >=6 and <=12 or 17 or 18 or
        >=23 and <=29 or 35 or 41?Kind.Ridge:Kind.Ground;

    // Mine layouts don't all paint the unused margins with black tiles.
    // Only empty cells connected to the outside are matte. Never cut an
    // internal gap under a furnishing or cross painted floor or stone.
    internal static void Outside(byte[] paint,int width,int height)
    {
        var pending=new Queue<int>();
        for(int i=0;i<paint.Length;i++)
            if(paint[i]==0 && (i<width || i>=paint.Length-width || i%width==0 || i%width==width-1 ||
                paint[i-1]==MineLobbyArt.Void || paint[i+1]==MineLobbyArt.Void ||
                paint[i-width]==MineLobbyArt.Void || paint[i+width]==MineLobbyArt.Void))Fill(i);
        while(pending.TryDequeue(out int i))
        {
            if(i%width>0)Fill(i-1);
            if(i%width+1<width)Fill(i+1);
            if(i>=width)Fill(i-width);
            if(i+width<paint.Length)Fill(i+width);
        }
        void Fill(int i)
        {
            if(paint[i]!=0)return;
            paint[i]=MineLobbyArt.Void;
            pending.Enqueue(i);
        }
    }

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

    // Retain the continuous stone shell joined to the original floor.
    // Isolated scenery outside the room still exists in the source image.
    internal static void CutDetachedStone(byte[] paint,int width,int height)
    {
        var attached=new bool[paint.Length];
        var pending=new Queue<int>();
        for(int i=0;i<paint.Length;i++)
        {
            if(paint[i]!=MineLobbyArt.Floor)continue;
            attached[i]=true;
            pending.Enqueue(i);
        }
        while(pending.TryDequeue(out int i))
        {
            int x=i%width,y=i/width;
            if(x>0)Join(i-1);
            if(x+1<width)Join(i+1);
            if(y>0)Join(i-width);
            if(y+1<height)Join(i+width);
        }
        for(int i=0;i<paint.Length;i++)
            if(paint[i]==MineLobbyArt.Rock && !attached[i])paint[i]=MineLobbyArt.Void;

        void Join(int i)
        {
            if(attached[i] || paint[i]!=MineLobbyArt.Rock)return;
            attached[i]=true;
            pending.Enqueue(i);
        }
    }

    internal static bool Model(Design design)=>design is Design.MapDungeonLadder or Design.MapDungeonElevator or Design.MapDungeonTimber or Design.MapDungeonBell;

    // Each end and each repeated centre is one post, irrespective of the
    // number of bays. The winch replaces a centre beam, not its backing.
    internal static bool Timber(int cap,int row,int tile)=>cap is >=4 and <=6 && (uint)row<4 &&
        (tile==cap+Columns*row || (cap,row,tile) is (5,2,50) or (6,1,51));

    internal static bool Tile(Design design,int row,int tile)=>design switch
    {
        Design.MapDungeonLadder => (uint)row<=3 && tile==67+16*row,
        Design.MapDungeonElevator => row==0 && tile==48 || (uint)row<=2 && tile==80+16*row,
        _=>false
    };

    // The same rails and steps are drawn into the native palettes. Use the
    // source alignment to leave their painted rock backing with the cave.
    internal static bool Ink(Design design,int u,int v)
    {
        int tile=u/16+Columns*(v/16),x=u&15,y=v&15;
        if(design is Design.MapDungeonTimber or Design.MapDungeonBell)
        {
            // The slivers between the posts and both headers show the
            // actual chamber rock, even though the atlas is opaque.
            if(tile==51)return true;
            int row=tile==50?2:tile/Columns;
            int column=tile==50?5:tile%Columns;
            int line=16*row+y;
            bool beam=line is >=14 and <=19 or >=36 and <=41;
            return beam && !(column==4 && x==0 || column==6 && x==15) ||
                line>=9 && x is >=5 and <=10 || tile==50 && y<=9;
        }
        if(design==Design.MapDungeonLadder)
        {
            int row=(tile-67)/Columns*16+y;
            return x is >=1 and <=4 or >=11 and <=14 ||
                x is >=1 and <=14 && row is >=6 and <=57 && (row-6)%7<3;
        }
        return tile is 48 or 80?y>=9 && x is >=1 and <=14 ||
            y is >=3 and <=8 && x is >=5 and <=10:x is >=1 and <=14;
    }

    internal static Kind Surface(int tile)
    {
        // The established wall stamps share indices across the palettes.
        // These additional stamps include wall-mounted ladders and doors
        // which follow the cave's silhouette until fitted as separate art.
        if(MineLobbyArt.WallTile(tile) || tile is 48 or 64 or 67 or 80 or 83 or 96 or 99 or 112 or 115)
            return Kind.Ridge;
        return MineLobbyArt.Rail(tile)?Kind.Paving:Kind.Ground;
    }
}

internal static class MasteryCaveArt
{
    internal const int Width=240,Height=224;
    static readonly (byte Top,byte Bottom)[] Floor=FloorBands();

    internal static bool Native(string? asset)=>asset?.Replace('\\','/').Equals(
        "Maps/MasteryCave",StringComparison.OrdinalIgnoreCase)==true;

    internal static bool Sheet(string asset)=>asset.Replace('\\','/').ToLowerInvariant() is
        "maps/masterycavetilesheet" or "masterycavetilesheet";

    // The native Back layer combines the altar wall, walkable floor,
    // rim stones and painted foliage in one continuous atlas.
    internal static byte Surface(int x,int y,int red,int green)
    {
        if((uint)x>=Width || (uint)y>=Height)return MineLobbyArt.Void;
        var band=Floor[x];
        if(y>=band.Top && y<band.Bottom)return MineLobbyArt.Floor;
        return x is >=32 and <208 && y is >=30 and <208 && red>=16 && red>=green+4?
            MineLobbyArt.Rock:MineLobbyArt.Void;
    }


    static (byte Top,byte Bottom)[] FloorBands()
    {
        // Join the plinth feet, room rim and entrance lips in source space.
        (int X,int Top,int Bottom)[] marks=
        {
            (44,119,134),(47,112,143),(55,112,149),(64,112,153),
            (68,108,157),(72,100,161),(80,96,161),(88,96,159),
            (96,96,162),(103,96,164),(104,96,170),(110,96,186),
            (114,96,193),(120,96,195),(125,96,193),(130,96,181),
            (135,96,165),(140,96,161),(149,96,161),(160,96,163),
            (168,100,161),(176,112,158),(184,112,153),(192,112,144),
            (196,118,136)
        };
        var bands=new (byte Top,byte Bottom)[Width];
        for(int i=1;i<marks.Length;i++)
        {
            var a=marks[i-1];
            var b=marks[i];
            for(int x=a.X;x<b.X;x++)
            {
                float t=(x-a.X)/(float)(b.X-a.X);
                bands[x]=((byte)MathF.Round(a.Top+(b.Top-a.Top)*t),
                    (byte)MathF.Round(a.Bottom+(b.Bottom-a.Bottom)*t));
            }
        }
        return bands;
    }
}

internal sealed partial class Builder
{
    void MapDungeonTimber()
    {
        // At game pitch a point on a post occupies row 64-depth-Z.
        // Keep both headers proud of the uprights and the rock behind.
        Box(5,11,-3,1,0,54);
        Box(0,16,-5,-2,47,51);
        Box(0,16,-5,-2,25,29);
    }

    void MapDungeonBell()
    {
        // Sprite 51 hangs from the front of the upper beam. Keep its
        // mouth and clapper clear of the wood, even in an oblique view.
        Box(6.8f,9.2f,-7,-3,48,50);
        Turn(8,-6.5f,4.8f,2.9f,12,(40,1),(41,1),(42,.74f),(46,.55f),(47,.34f),(48,.19f));
        Turn(8,-6.5f,1,1,8,(38,.65f),(39,1),(40,.65f));
    }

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
