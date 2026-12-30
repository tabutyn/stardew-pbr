using System.Text.Json;
using Microsoft.Xna.Framework.Content;
using StardewPBR;
using xTile.Tiles;

if(args.Length!=2 || !Directory.Exists(Path.Combine(args[0],"Maps")))
{
    Console.Error.WriteLine("Usage: WaterAudit <Content> <output.json>");
    return 2;
}
var root=Path.GetFullPath(args[0]);
using var content=new ContentManager(new Services(),root);
var layouts=new SortedDictionary<string,xTile.Map>(StringComparer.Ordinal);
var sheets=new SortedDictionary<string,Sheet>(StringComparer.Ordinal);
int localized=0;
foreach(string path in Directory.EnumerateFiles(Path.Combine(root,"Maps"),"*.xnb",SearchOption.AllDirectories))
{
    string asset=Path.GetRelativePath(root,path)[..^4].Replace('\\','/');
    if(Path.GetFileName(asset).Contains('.')){ localized++; continue; }
    if(Sheet.Inspect(path) is { } sheet)sheets.Add(asset,sheet);
    else layouts.Add(asset,content.Load<xTile.Map>(asset));
}
var families=sheets.Keys.GroupBy(ShoreCatalog.Family,StringComparer.OrdinalIgnoreCase)
    .ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
string? Atlas(string family,int id)
{
    if(!families.TryGetValue(family,out var choices))return null;
    bool Contains(string a)=>id>=0 && id<sheets[a].Width/16*(sheets[a].Height/16);
    // Ginger Island's full sheet has rows that its seasonal variants omit.
    return choices.FirstOrDefault(a=>a.Equals("Maps/"+family,StringComparison.OrdinalIgnoreCase)&&Contains(a))
        ?? choices.FirstOrDefault(Contains);
}

var maps=new List<object>();
var records=new SortedDictionary<string,Use>(StringComparer.Ordinal);
var borders=new SortedDictionary<string,SortedSet<int>>(StringComparer.Ordinal);
var invalid=new SortedSet<string>(StringComparer.Ordinal);
int wet=0,animations=0,studied=0;
foreach(var (asset,map) in layouts)
{
    var counts=new SortedDictionary<string,int>(StringComparer.Ordinal);
    var back=map.GetLayer("Back");
    var buildings=map.GetLayer("Buildings");
    var front=map.GetLayer("Front");
    int Town(xTile.Layers.Layer? layer,int x,int y)=>layer!=null && (uint)x<layer.LayerWidth &&
        (uint)y<layer.LayerHeight && layer.Tiles[x,y] is { } t && TownUpgradeArt.Sheet(t.TileSheet.ImageSource)
            ?t.TileIndex:-1;
    var tidal=new WorldGeometry();
    if(back!=null && asset is "Maps/Farm_Island" or "Maps/Island_SE")
    {
        var terrain=new TerrainSpriteMap.Builder(back.LayerWidth,back.LayerHeight);
        var source=asset[5..];
        foreach(var layer in map.Layers)
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
        {
            if(layer.Tiles[x,y] is not { } t)continue;
            string sheet=ShoreCatalog.Family(t.TileSheet.ImageSource);
            int id=t.TileIndex;
            if(!TidalArt.NeedsInk(source,false,sheet,id) || Atlas(sheet,id) is not { } match)continue;
            var image=sheets[match];
            int columns=image.Width/16;
            uint Ink(int u,int v)=>BitConverter.ToUInt32(image.Bytes,4*((16*(id/columns)+v)*image.Width+16*(id%columns)+u));
            terrain.Add(x,y,new(sheet,layer.Id,id,TerrainRole.Ground),Array.IndexOf(map.TileSheets.ToArray(),t.TileSheet),sample:Ink);
        }
        TidalArt.Read(tidal,terrain.Finish(),new TileInfo[back.LayerWidth*back.LayerHeight],
            back.LayerWidth,0,0,source=="Farm_Island",source=="Island_SE",false);
    }
    int cells=0;
    if(back!=null)
    for(int y=0;y<back.LayerHeight;y++)
    for(int x=0;x<back.LayerWidth;x++)
    {
        studied++;
        Tile? floor=back.Tiles[x,y],top=buildings?.Tiles[x,y];
        bool Desert(Tile? t)=>t!=null && DesertPond.Tile(t.TileSheet.ImageSource,t.TileIndex);
        string family=floor==null?"":ShoreCatalog.Family(floor.TileSheet.ImageSource);
        bool tagged=floor!=null && (floor.Properties.ContainsKey("Water") || floor.TileIndexProperties.ContainsKey("Water"));
        string? role=floor!=null && (VolcanoArt.LavaFloor(floor.TileSheet.ImageSource,floor.TileIndex) ||
            CalderaArt.LavaFloor(floor.TileSheet.ImageSource,floor.TileIndex,floor.TileSheet.SheetWidth))?"molten":
            asset=="Maps/Sewer" && floor!=null && SewerArt.Sheet(floor.TileSheet.ImageSource) && SewerArt.Channel(floor.TileIndex)?"sewer":
            asset.StartsWith("Maps/Desert",StringComparison.Ordinal) && (Desert(floor)||Desert(top))?"oasis":
            asset=="Maps/Beach" && floor!=null && family=="beach" && BeachPierArt.Board(floor.TileIndex)?"pier":
            asset.StartsWith("Maps/Town",StringComparison.Ordinal) && TownDetails.BridgeDeckTile(x,y,
                (u,v)=>Town(back,u,v),(u,v)=>Town(buildings,u,v),(u,v)=>Town(front,u,v))?"town deck":
            tidal.Tidal?.ContainsKey(y*back.LayerWidth+x)==true?"tidal support":
            tagged?"water":null;
        if(role!=null){counts[role]=counts.GetValueOrDefault(role)+1;if(role!="molten")cells++;}
        foreach(var layer in map.Layers)
        {
            if(x>=layer.LayerWidth || y>=layer.LayerHeight || layer.Id=="Paths" || layer.Tiles[x,y] is not { } tile)continue;
            void Read(Tile t)
            {
                string sheet=ShoreCatalog.Family(t.TileSheet.ImageSource);
                int id=t.TileIndex;
                bool shore=ShoreCatalog.Known(sheet,id);
                if(role==null && !shore)return;
                string? atlas=Atlas(sheet,id);
                if(atlas==null){invalid.Add($"{asset} {sheet} {id}");return;}
                string key=$"{ShoreCatalog.Family(atlas)}/{id}";
                if(!records.TryGetValue(key,out var use))records[key]=use=new(atlas,id,asset,layer.Id,x,y);
                use.Count++;
                if(tile is AnimatedTile){use.Animated++;animations++;}
                use.Maps.Add(asset);
                use.Layers.Add(layer.Id);
                use.Roles.Add(role??"bank candidate");
                if(shore)
                {
                    if(!borders.TryGetValue(sheet,out var ids))borders[sheet]=ids=new();
                    ids.Add(id);
                }
            }
            if(tile is AnimatedTile a)foreach(var t in a.TileFrames)Read(t);
            else Read(tile);
        }
    }
    wet+=cells;
    maps.Add(new{asset,cells,counts});
}
using var inventory=typeof(SpriteInventory).Assembly.GetManifestResourceStream(SpriteInventory.ResourceName)!;
var catalog=SpriteInventory.Read(inventory).Where(e=>e.Value.Category==ShoreCatalog.Category).Select(e=>e.Key)
    .OrderBy(key=>key,StringComparer.Ordinal).ToArray();
var placed=borders.SelectMany(p=>p.Value.Select(id=>$"shore:{p.Key}:{id}")).ToHashSet(StringComparer.OrdinalIgnoreCase);
var report=new{
    layoutCount=layouts.Count,localizedCopiesSkipped=localized,textureCount=sheets.Count,backCells=studied,
    wetCells=wet,animatedReferences=animations,shoreFrames=borders.Values.Sum(set=>set.Count),
    families=families.OrderBy(p=>p.Key,StringComparer.Ordinal).Where(p=>records.Values.Any(r=>p.Value.Contains(r.Asset))),
    catalogOnly=catalog.Where(id=>!placed.Contains(id)),unresolved=invalid,maps,borders,frames=records
};
Console.WriteLine($"Scanned {layouts.Count} maps, {sheets.Count} textures, {wet} wet cells, {records.Count} frame groups");
var options=new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
File.WriteAllText(args[1],JsonSerializer.Serialize(report,options).Replace("},\"","},\n\"").Replace("},{","},\n{")+"\n");
return 0;
sealed record Use(string Asset,int Frame,string FirstMap,string FirstLayer,int X,int Y)
{
    public int Count {get;set;}
    public int Animated {get;set;}
    public SortedSet<string> Maps {get;}=new(StringComparer.Ordinal);
    public SortedSet<string> Layers {get;}=new(StringComparer.Ordinal);
    public SortedSet<string> Roles {get;}=new(StringComparer.Ordinal);
}
sealed class Services:IServiceProvider{public object? GetService(Type t)=>null;}
