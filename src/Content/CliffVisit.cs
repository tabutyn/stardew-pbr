using System.Text.Json;

namespace StardewPBR;

// Native asset coordinates shared by the map scanner and live navigation.
internal sealed record CliffVisit(string Label,string Source,int X,int Y,int Phase=0,string? Through=null)
{
    internal string Page=>Source+(Through!=null?"-through-"+Through:Phase==0?"":"-foam");
    internal string MapKey=>"cliffs-map-"+Page.Replace('/','-');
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

    // The offline audit derives this index from the same pixel ownership as the game.
    internal string[] Models()=>index.Value[Page].SelectMany(p=>p.Value.Select(i=>CliffAtlas.Id(p.Key,i))).ToArray();
}
