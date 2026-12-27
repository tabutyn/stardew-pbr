using System.Text.Json;
using Microsoft.Xna.Framework.Content;
using StardewPBR;
using xTile.Tiles;

if(args.Length!=1 || !Directory.Exists(Path.Combine(args[0],"Maps")))
{
    Console.Error.WriteLine("Pass the game's Content directory to the cliff audit.");
    return 2;
}
var root=Path.GetFullPath(args[0]);
using var content=new ContentManager(new Services(),root);
var maps=new SortedDictionary<string,xTile.Map>(StringComparer.Ordinal);
var sheets=new SortedDictionary<string,Sheet>(StringComparer.Ordinal);
int localized=0;
foreach(var file in Directory.EnumerateFiles(Path.Combine(root,"Maps"),"*.xnb",SearchOption.AllDirectories))
{
    string name=Path.GetRelativePath(root,file)[..^4].Replace('\\','/');
    if(Path.GetFileName(name).Contains('.')){ localized++;continue; }
    if(Sheet.Inspect(file) is { } sheet)sheets.Add(name,sheet);
    else maps.Add(name,content.Load<xTile.Map>(name));
}

// Count original frames once per sheet family, retaining the different
// painted seasons. The mine palettes can also be swapped at runtime.
const string Main="outdoorsTileSheet",Second="outdoorsTileSheet2";
string Family(string name)=>ShoreCatalog.Family(name);
var families=sheets.Keys.GroupBy(Family,StringComparer.OrdinalIgnoreCase)
    .ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
var pages=CliffAssembly.Build().ToArray();
var review=pages.SelectMany(p=>p.Stations.Values).ToHashSet(StringComparer.Ordinal);
var yard=new HashSet<CliffArt>();
foreach(var p in pages)
foreach(var ((x,y),id) in p.Rock)
{
    int Above(int j)=>p.Rock.GetValueOrDefault((x,y-j),-1);
    if(CliffArt.Match(id,Above) is { } stack)yard.Add(stack);
}
var use=new Dictionary<(string family,int id),string>();
var courses=new Dictionary<CliffArt,Uses>();
var unknown=new Dictionary<string,Uses>();
var elsewhere=new Dictionary<string,Uses>();
var unresolved=new HashSet<string>();
int layers=0,frames=0;
foreach(var (location,map) in maps)
foreach(var layer in map.Layers)
{
    layers++;
    for(int y=0;y<layer.LayerHeight;y++)
    for(int x=0;x<layer.LayerWidth;x++)
    {
        if(layer.Tiles[x,y] is not { } tile)continue;
        void Index(Tile frame)
        {
            frames++;
            string family=Family(frame.TileSheet.ImageSource);
            if(!families.TryGetValue(family,out var assets)){unresolved.Add(frame.TileSheet.ImageSource);return;}
            var key=(Family(assets[0]),frame.TileIndex);
            if(!use.ContainsKey(key))use.Add(key,$"{location} {layer.Id} ({x},{y})");
        }
        if(tile is AnimatedTile animation)
            foreach(var f in animation.TileFrames)Index(f);
        else Index(tile);
        if(tile is AnimatedTile ||
            tile.TileSheet.SheetWidth!=25 || Family(tile.TileSheet.ImageSource)!=Main)continue;
        int At(int u,int v)=>(uint)u<layer.LayerWidth && (uint)v<layer.LayerHeight &&
            layer.Tiles[u,v] is { } other && other.TileSheet==tile.TileSheet?other.TileIndex:-1;
        int Above(int n)=>At(x,y-n);
        int foot=tile.TileIndex;
        // Try the library independently of the tile heuristics. A single
        // taper tip also occurs in unrelated art, so flag partial bends.
        var match=CliffArt.Match(foot,Above);
        bool taper=CliffTaper.Foot(foot,x,y,At)!=0;
        if(match is { } stack)
        {
            if(layer.Id=="Buildings" && (foot is <545 or >548 || taper))
                Record(courses,stack,location,x,y);
            else Record(elsewhere,layer.Id+" "+string.Join("/",Above(3),Above(2),Above(1),foot),location,x,y);
        }
        else if(layer.Id=="Buildings" && (Terrain.CliffStack(foot,Above(1),Above(2),Above(3)) ||
            Terrain.SewerStack(foot,Above(1),Above(2),Above(3),Above(4)) ||
            taper || foot is 1708 or 1710 or >=1956 and <=1958))
            Record(unknown,string.Join("/",Above(3),Above(2),Above(1),foot),location,x,y);
    }
}

// Inspect the source frames themselves. This also finds unused slots
// and seasonal differences that a map-only walk cannot reveal.
var painted=new Dictionary<(string family,int id),List<string>>();
var possible=new HashSet<(string family,int id)>();
var minerals=new HashSet<uint>();
foreach(var (asset,sheet) in sheets.Where(kv=>Family(kv.Key)==Main))
{
    foreach(int id in new[]{447,448,492,493,517,518})
        foreach(uint ink in Pixels(sheet,id))if(ink>>24==255)minerals.Add(ink);
    foreach(int id in new[]{175,351,352,353,354,355})
        foreach(uint ink in Pixels(sheet,id))minerals.Remove(ink);
}
foreach(var (asset,sheet) in sheets)
{
    string family=Family(asset);
    for(int id=0;id<(sheet.Width/16)*(sheet.Height/16);id++)
    {
        int solid=0,similar=0;
        foreach(uint ink in Pixels(sheet,id))
        {
            if(ink>>24<128)continue;
            solid++;
            if(minerals.Contains(ink))similar++;
        }
        if(solid==0)continue;
        var key=(family,id);
        if(!painted.TryGetValue(key,out var variants))painted[key]=variants=new();
        variants.Add(asset);
        if(similar<48 || similar*3<solid*2)continue;
        possible.Add(key);
    }
}
string? Rule(string family,int id)
{
    if(review.Contains($"cliff:{family}:{id}"))return "assembly";
    if(family==Main && SpriteProfiles.RockTile(id))return "outdoor rock mask";
    if(family==Second && SummitArt.Edge(id))return "summit";
    if(family=="DesertTiles" && (DesertCliff.WestRock(id)||DesertCliff.SouthRock(id)||DesertCliff.MesaRock(id)))return "desert";
    if(family=="island_tilesheet_1" && IslandCavern.Stone(id))return "island cavern";
    if(family=="mine" && DungeonArt.Surface(id)==Kind.Ridge)return "mine";
    if(family=="Mines/volcano_dungeon" && VolcanoArt.Wall(id))return "volcano";
    if(family=="bugLandTiles" && DungeonArt.LairSurface(id)==Kind.Ridge)return "bug lair";
    if(family=="cave" && DungeonArt.CompactSurface(id)==Kind.Ridge)return "island cave";
    return null;
}
// Keep matched stacks distinct from unconfirmed rock-mask hits. A
// wildcard on the layer above the crest must not create a new variant.
var seasons=new[]{"spring","summer","fall","winter"};
var outdoor=seasons.Select(s=>sheets["Maps/"+s+"_"+Main]).ToArray();
int Fit(CliffArt art,Sheet sheet)
{
    if(sheet.Width!=400)throw new InvalidDataException("Changed outdoor tile grid");
    uint Ink(int id,int x,int y)=>BitConverter.ToUInt32(sheet.Bytes,4*((id/25*16+y)*sheet.Width+id%25*16+x));
    var profile=new CliffProfile(art,Ink,CliffProfile.TurfPalette(Ink));
    return profile.Columns.Count(c=>c.HasValue);
}

var profiles=courses.OrderBy(p=>p.Key.Foot).ThenBy(p=>p.Key.Crest).ThenBy(p=>p.Key.Upper)
    .ThenBy(p=>p.Key.Lower).ThenBy(p=>p.Key.Cap)
    .Select(p=>new { stack=Enumerable.Range(0,5).Reverse().Select(p.Key.At).Where(i=>i>=0).ToArray(),
        inAssembly=yard.Contains(p.Key), placements=p.Value.Count,first=p.Value.First,
        locations=p.Value.Maps,fittedColumns=outdoor.Select(s=>Fit(p.Key,s)).ToArray() }).ToArray();
var stackFrames=profiles.SelectMany(p=>p.stack).Distinct().Order().ToArray();
var absent=stackFrames.Where(id=>!review.Contains($"cliff:{Main}:{id}")).ToArray();

var entries=painted.Keys.Select(k=>new {k.family,k.id,rule=Rule(k.family,k.id)??"palette only"})
    .Where(r=>r.rule!="palette only" || possible.Contains((r.family,r.id)))
    .OrderBy(r=>r.family,StringComparer.Ordinal).ThenBy(r=>r.id).ToArray();
var groups=entries.GroupBy(e=>(e.family,e.rule)).Select(g=>new {
    g.Key.family, g.Key.rule,
    referenced=g.Where(k=>use.ContainsKey((k.family,k.id))).ToDictionary(k=>k.id,k=>use[(k.family,k.id)]),
    noPlacement=g.Where(k=>!use.ContainsKey((k.family,k.id))).Select(k=>k.id),
    variantGaps=g.Where(k=>families[k.family].Length!=painted[(k.family,k.id)].Count)
        .ToDictionary(k=>k.id,k=>families[k.family].Except(painted[(k.family,k.id)]))
}).ToArray();
var missingPaint=review.Order(StringComparer.Ordinal).Where(key=>{
    var parts=key.Split(':');
    var assets=painted.GetValueOrDefault((parts[1],int.Parse(parts[2])));
    return assets==null || !seasons.All(s=>assets.Contains("Maps/"+s+"_"+parts[1]));
}).ToArray();
var report=new {
    scope="Stock Maps XNBs. Frames are sheet-relative candidates. A placement is a static Buildings column before live map edits or visibility checks.",
    layouts=maps.Count,textures=sheets.Count,localizedSkipped=localized,layers,frameReferences=frames,
    unresolved=unresolved.Order(StringComparer.Ordinal),reviewIds=review.Count,missingReviewPaint=missingPaint,
    outdoor=new {
        seasons,profileTypes=profiles.Length,typesInReview=profiles.Count(p=>p.inAssembly),
        distinctFrames=stackFrames.Length,framesInReview=stackFrames.Length-absent.Length,
        matchedColumns=profiles.Sum(p=>p.placements),matchedColumnsInReview=profiles.Where(p=>p.inAssembly).Sum(p=>p.placements),
        missingReviewFrames=absent,profiles,
        otherLayersOrPartialTapers=elsewhere.OrderBy(p=>p.Key,StringComparer.Ordinal)
            .Select(p=>new {stack=p.Key,placements=p.Value.Count,first=p.Value.First,locations=p.Value.Maps}),
        otherStacks=unknown.OrderBy(p=>p.Key,StringComparer.Ordinal)
            .Select(p=>new {stack=p.Key,placements=p.Value.Count,first=p.Value.First,locations=p.Value.Maps})
    },
    groups
};
Console.WriteLine(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
return unresolved.Count==0 && missingPaint.Length==0 &&
    profiles.All(p=>p.fittedColumns.All(n=>n>0))?0:1;

static IEnumerable<uint> Pixels(Sheet sheet,int id)
{
    int w=sheet.Width/16;
    int start=(id/w*sheet.Width+id%w)*16;
    for(int y=0;y<16;y++)
    for(int x=0;x<16;x++)yield return BitConverter.ToUInt32(sheet.Bytes,4*(start+y*sheet.Width+x));
}

static void Record<T>(Dictionary<T,Uses> groups,T key,string name,int x,int y) where T:notnull
{
    if(!groups.TryGetValue(key,out var group))groups[key]=group=new($"{name} ({x},{y})");
    group.Count++;
    group.Maps.Add(name);
}

sealed record Uses(string First)
{
    internal int Count;
    internal readonly SortedSet<string> Maps=new(StringComparer.Ordinal);
}
sealed class Services:IServiceProvider{public object? GetService(Type t)=>null;}
