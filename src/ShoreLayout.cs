namespace StardewPBR;

// Coordinates are Back-layer tiles. An empty string is open water. An absent
// coordinate is dry land, including the paths between bodies of water.
internal sealed class ShoreLayout
{
    internal const string Prefix="shoreline-banks-";
    internal readonly string Key,Label;
    internal readonly (int X,int Y) Entrance;
    internal readonly string[] Models;
    internal readonly Dictionary<(int X,int Y),string> Water=new();
    internal int End {get;private set;}=5;

    // Read the silhouette first so both sides of every join use the same
    // eight neighbours as Capture.ReadCoast. Leave the front aisle open.
    static readonly string[] pond={
        "..~~~~~~..",
        ".~~~~~~~~.",
        "~~~~~~~~~~",
        "~~~~~~~~~~",
        "~~~~~~~~~~",
        "~~~~~~~~~~",
        "~~~~~~~~~~",
        "~~~~~~~~~~",
        ".~~~~~~~~~",
        "..~~~~~~.."
    };
    static readonly string[] river={
        "..........~~~~~~.............",
        ".........~~~~~~~~............",
        ".~~~~~...~~~~~~~~~...........",
        "~~~~~~~..~~~..~~~~....~~~~~~.",
        "~~~~~~~..~~~...~~~...~~~~~~~~",
        "~~~.~~~~~~~~...~~~...~~~~~~~~",
        "~~~..~~~~~~....~~~~..~~~..~~~",
        "~~~...~~~~......~~~~~~~~..~~~",
        "~~~.............~~~~~~~...~~~",
        ".~~...............~~~~....~~."
    };

    static readonly string[] lagoon={
        "..~~~~~~~........~~....~~~~~....",
        ".~~~~~~~~~~.....~~~...~~~~~~~...",
        "~~~~~~~~~~~~~...~~~...~~~~~~~~~~",
        "~~~~~...~~~~~~..~~~..~~~~..~~~~~",
        "~~~~....~~~~~~~~~~~~~~~~...~~~~~",
        "~~~~....~~~~~~~~~~~~~~~~...~~~~~",
        "~~~~~...~~~~~..~~~~~~~~~...~~~~~",
        ".~~~~~~~~~~~....~~~..~~~~~~~~~~~",
        "..~~~~~~~~~.....~~~...~~~~~~~~~~",
        "....~~~~~.......~~~.....~~~~~~.."
    };

    internal static Dry Role(Dry dry)
    {
        const Dry sides=Dry.N|Dry.E|Dry.S|Dry.W;
        return (dry&sides)!=0?dry&sides:dry;
    }

    sealed record Frame(string Id,string Family,int Number,string?[] Patch)
    {
        internal readonly Dry Mask=ShoreTile.Neighbours(1,1,(x,y)=>Patch[3*y+x]==null);
    }

    internal static IEnumerable<ShoreLayout> Build(IReadOnlyDictionary<string,SpriteEntry> entries,int aisle)
    {
        var frames=entries.Where(p=>p.Value.Category==ShoreCatalog.Category && p.Value.ShoreJoin!=null)
            .Select(p=>new Frame(p.Key,ShoreCatalog.Family(p.Value.Asset!),p.Value.Frame!.Value,
                ShoreCatalog.Neighbourhood(p.Value)))
            .OrderBy(f=>f.Family,StringComparer.Ordinal).ThenBy(f=>f.Number).ToArray();
        // The two oasis sheets supply opposite corners of the same bank.
        // Keep the large second outdoor sheet in its two atlas ranges.
        string Palette(Frame f)=>f.Family switch
        {
            "outdoorsTileSheet"=>"River",
            "outdoorsTileSheet2"=>f.Number<884?"River II":"River III",
            "DesertTiles" or "DesertTiles_Extended"=>"Oasis",
            "beach"=>"Beach","island_tilesheet_1"=>"Island","mine"=>"Cavern",
            "bugLandTiles"=>"Marsh","witchSwampTiles"=>"Swamp",_=>f.Family
        };
        var turns=frames.Where(f=>f.Family=="outdoorsTileSheet").ToLookup(f=>Role(f.Mask));
        foreach(var group in frames.GroupBy(Palette).OrderBy(g=>g.Key.StartsWith("River",StringComparison.Ordinal)?0:1)
            .ThenBy(g=>g.Key,StringComparer.Ordinal))
            yield return new ShoreLayout(group.Key,group.ToArray(),turns,aisle);
    }

    ShoreLayout(string label,Frame[] frames,ILookup<Dry,Frame> turns,int aisle)
    {
        Key=Prefix+label.Replace(' ','-').ToLowerInvariant();
        Label=label;
        Models=frames.Select(f=>f.Id).ToArray();
        void Add(string[] rows)
        {
            for(int y=0;y<rows.Length;y++)
            for(int x=0;x<rows[y].Length;x++)
                if(rows[y][x]=='~')Water.Add((End+x,aisle-rows.Length+y),"");
            End+=rows[0].Length+3;
        }
        Add(pond);
        // Stand on the path between the pond and the first river bend.
        Entrance=(End-2,aisle-pond.Length/2);
        Add(river);
        bool DryAt(int x,int y)=>!Water.ContainsKey((x,y));
        Dry Mask((int X,int Y) p)=>ShoreTile.Neighbours(p.X,p.Y,DryAt);
        var choices=frames.ToLookup(f=>Role(f.Mask));
        var places=Water.Keys.ToLookup(p=>Role(Mask(p)));
        // Give larger palettes extra side runs and inside corners by
        // splitting the flow around two islands.
        if(choices.Any(g=>places[g.Key].Count()<2*g.Count()))
        {
            Add(lagoon);
            places=Water.Keys.ToLookup(p=>Role(Mask(p)));
        }

        foreach(var group in places)
        {
            if(group.Key==0)continue;
            // Beach and a few other sheets lack some return turns. Borrow
            // the matching outdoor turn, keeping its real review identity.
            var pool=(choices.Contains(group.Key)?choices[group.Key]:turns[group.Key]).ToArray();
            if(pool.Length==0)continue;
            var remaining=group.OrderBy(p=>p.X).ThenBy(p=>p.Y).ToList();
            // Give each frame a place before repeating a variant. Prefer
            // the original dry diagonals and actual adjacent atlas frames.
            for(int i=0;remaining.Count!=0;i++)
            {
                var frame=pool[i%pool.Length];
                int Score((int X,int Y) p)
                {
                    int score=Mask(p)==frame.Mask?4:0;
                    for(int j=0;j<9;j++)
                        if(frame.Patch[j] is {Length:>0} neighbour &&
                            Water.GetValueOrDefault((p.X+j%3-1,p.Y+j/3-1))==neighbour)score+=2;
                    return score;
                }
                var at=remaining.MaxBy(Score);
                Water[at]=frame.Id;
                remaining.Remove(at);
            }
        }
    }

    internal (int X,int Y)? TileAt(float x,float projectedY)
    {
        var tile=((int)MathF.Floor(x/16),(int)MathF.Floor(projectedY/16));
        return Water.TryGetValue(tile,out var id) && id.Length>0?tile:null;
    }
}
