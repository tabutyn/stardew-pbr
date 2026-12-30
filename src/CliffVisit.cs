using System.Text.Json;

namespace StardewPBR;

// Stops are map coordinates. All stops on a map share one walkable
// assembly and one note space, even if the queue changes its order.
internal sealed record CliffVisit(string Label,string Source,int X,int Y,int Phase=0,string? Through=null)
{
    internal string Page=>Source+(Through!=null?"-through-"+Through:Phase==0?"":"-foam");
    internal string MapKey=>CliffAssembly.Prefix+"map-"+Page.Replace('/','-');
    internal string Asset=>"Maps/"+Source;
    internal string Region=>Source switch {
        "Island_N"=>"IslandNorth","Island_W"=>"IslandWest","Island_SE"=>"IslandSouthEast",
        "Island_Secret"=>"IslandSecret","Island_S"=>"IslandSouth","Island_FarmCave"=>"IslandFarmCave",
        "IslandSouthEastCave_pirates"=>"IslandSouthEastCave",
        "Desert-Festival"=>"Desert","Beach-NightMarket"=>"BeachNightMarket",
        "Beach-Luau" or "Beach-Luau2" or "Beach-Jellies" or "Beach-Jellies2"=>"Beach",
        "Forest-FlowerFestival" or "Forest-FlowerFestival2" or "Forest-SewerClean" or "Forest-IceFestival" or "Forest-IceFestival2"=>"Forest",
        "Town-EggFestival" or "Town-EggFestival2" or "Town-Fair" or "Town-Fair2" or
        "Town-Christmas" or "Town-Christmas2" or "Town-Halloween" or "Town-Halloween2"=>"Town",_=>Source
    };
    internal bool Dungeon=>Source.StartsWith("Mines/",StringComparison.Ordinal);
    internal bool Underground=>Dungeon || Source is "BugLand" or "Mine" or "FarmCave" or
        "Island_House_Cave" or "IslandSouthEastCave" or "IslandNorthCave1" or "IslandWestCave1" or
        "SkullCave" or "WitchWarpCave" or "Caldera" or "Sewer" or "Submarine" or "Island_FarmCave" or
        "IslandSouthEastCave_pirates" or "BoatTunnel";

    static T Read<T>(string name)
    {
        using var data=typeof(CliffVisit).Assembly.GetManifestResourceStream("StardewPBR."+name+".json")!;
        return JsonSerializer.Deserialize<T>(data)!;
    }
    internal static readonly CliffVisit[] Stops=Read<CliffVisit[]>("CliffVisits");
    internal static readonly Dictionary<string,CliffVisit> Pages=Stops.DistinctBy(s=>s.MapKey).ToDictionary(s=>s.MapKey);
    // Keep the route independent of model approvals and the cliff index.
    // Reuse native map keys so terrain guides and positional notes coincide.
    internal static readonly CliffVisit[] WaterStops=Read<CliffVisit[]>("WaterVisits");
    internal static readonly Dictionary<string,CliffVisit[]> WaterMaps=WaterStops.GroupBy(v=>v.MapKey)
        .ToDictionary(g=>g.Key,g=>g.ToArray());

    internal static CliffVisit? ForAsset(string? asset)
    {
        var key=TerrainMapKey.From(asset,"");
        return Pages.Values.FirstOrDefault(visit=>visit.Through==null && visit.Phase==0 &&
            TerrainMapKey.From(visit.Asset,visit.Region)==key);
    }

    static readonly Lazy<Dictionary<string,Dictionary<string,int[]>>> index=new(()=>
        Read<Dictionary<string,Dictionary<string,int[]>>>("CliffIndex"));

    // No map loads or texture reads while building the queue. The offline
    // audit derives this index from the same pixel ownership as the yard.
    internal string[] Models()=>index.Value[Page].SelectMany(p=>p.Value.Select(i=>Id(p.Key,i))).ToArray();
    internal static string Id(string family,int tile)=>$"cliff:{family}:{tile}";

    internal static bool Target(string source,string family,string layer,int x,int y,int id)
    {
        if(source is "Forest-IceFestival" or "Forest-IceFestival2" &&
            (x is <85 or >105 || y is <93 or >107))return false;
        switch(family)
        {
            case "outdoorsTileSheet":
                if(layer.StartsWith("Back",StringComparison.Ordinal))
                    return id is 265 or 266 or 269 or 270 or 312 or 322 or 338 or 339 or 343 or 347 or 397;
                // Staggered rock returns and half-buried bases on the
                // forest, rail and quarry boundaries use separate frames.
                return source=="Forest" && layer=="Buildings" && id==324 ||
                    source=="Farm_Fishing" && layer=="Front" && id is 413 or 414 ||
                    SpriteProfiles.RockTile(id) || id is 349 or 372 or 373 or 398 or 399 or
                    426 or 429 or 450 or 475 or 497 or 498 or 500 or 523 or 525 or 550 or 575 or 576 or
                    600 or 602 or 605 or 646 or 649 or 772 or 797 or 799 or 822 or 823 or 847 or 872 or
                    897 or 922 || source=="Mountain" && id is 483 or 484 or 485 or 508 or 510 or 533 or 535;
            case "outdoorsTileSheet2":
                if(source=="Summit")return SummitArt.Edge(id);
                if(id is 567 or 644 or 645)return false; // Empty animation spacers.
                if(id is 736 or 737 or 752 or 753 or 768 or 769)return layer=="Back";
                // Upper-left rock courses, grass caps, diagonal returns
                // and the sea-facing variants. Skip prop and tree columns.
                return id is 0 or 1 or 2 or 6 or 7 or 8 or 16 or 17 or 22 or 23 or
                    32 or 33 or 34 or 38 or 39 or 40 or 41 or >=48 and <=55 or 57 or
                    64 or 66 or 67 or 68 or 69 or 70 or 71 or 80 or 82 or 96 or 98 ||
                    id is >=368 and <=383 || id is >=384 and <=519 && id%16<8 ||
                    id is >=544 and <=663 && id%16<8;
            case "DesertTiles":
                return source=="Desert" && layer!="Back" && id!=65 &&
                    (DesertCliff.WestRock(id)||DesertCliff.SouthRock(id)||DesertCliff.MesaRock(id));
            case "island_tilesheet_1":
                return source=="Island_Secret" && layer=="Buildings" && id is 697 or 729 ||
                    source=="Island_N" && IslandCavern.Covers(x,y) && IslandCavern.Stone(id);
            case "mine":
                // These four tiles are opaque void in the standard palette.
                return source=="SkullCave" && DungeonArt.EntryWall(id) ||
                    id is not (77 or 78 or 79 or 95) && DungeonArt.Surface(id)==Kind.Ridge;
            case "Mines/volcano_dungeon":return VolcanoArt.Wall(id);
            case "Mines/volcano_caldera":return source=="Caldera" && layer=="Buildings" && CalderaCrown.Tile(x,y,id);
            case "bugLandTiles":return DungeonArt.LairSurface(id)==Kind.Ridge;
            case "cave":return DungeonArt.CompactSurface(id)==Kind.Ridge;
            default:return false;
        }
    }
}
