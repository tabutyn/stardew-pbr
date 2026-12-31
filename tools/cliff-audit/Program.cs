using System.Text.Json;
using Microsoft.Xna.Framework.Content;
using StardewPBR;
using xTile.Tiles;

bool returns=args.Length>=2 && args[1]=="--returns";
bool final=returns || args.Length>=2 && args[1]=="--final";
bool survey=args.Length>=3 && args[1]=="--pins";
if((!survey && !final && args.Length is (<1 or >2)) || !Directory.Exists(Path.Combine(args[0],"Maps")))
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

if(args.Length==2 && args[1]=="--mine-walls")return MineWallAudit.Run(maps,sheets);
if(final)
{
    var names=maps.Keys.Where(k=>args.Length==2 || args.Skip(2).Contains(k)).ToArray();
    int count=0;
    foreach(var surface in Replay.Check(maps,sheets,names,true,returns))
    {
        Console.WriteLine(JsonSerializer.Serialize(surface));
        count++;
    }
    if(count==0)throw new InvalidDataException("No outdoor cliff assemblies matched.");
    return FinalSurface.Failures==0?0:1;
}

if(survey)
{
    PinSurvey.Run(args[2],maps,sheets,args[3..]);
    return 0;
}

var seasons=new[]{"spring","summer","fall","winter"};
var visitIndex=new SortedDictionary<string,SortedDictionary<string,int[]>>(StringComparer.Ordinal);
var nearby=seasons.ToDictionary(season=>season,_=>new HashSet<string>());
var sampled=new HashSet<string>();
var closest=new Dictionary<string,(CliffVisit Stop,int Distance)>();
var candidates=new HashSet<string>();
var seenTiles=new Dictionary<(string Asset,string Layer,int X,int Y),int>();
var routes=CliffVisit.Stops.Where(v=>v.Through==null && v.Phase==0).GroupBy(v=>v.Asset).ToDictionary(g=>g.Key,g=>g.ToArray());
var checks=new List<object>();
var vineVisits=new SortedDictionary<string,int>(StringComparer.Ordinal);
int vinePlacements=0;
var failures=new SortedSet<string>(StringComparer.Ordinal);
foreach(var tour in CliffVisit.Stops.GroupBy(v=>v.Page))
{
    var visit=tour.First();
    var original=maps[visit.Asset];
    var models=new HashSet<string>();
    var counts=new List<int>();
    foreach(string season in seasons)
    {
        byte Alpha(string name,int id,int offset)
        {
            var s=sheets[name];
            int cols=s.Width/16;
            if(id<0 || id>=cols*(s.Height/16))throw new InvalidDataException($"{name} {id}");
            return s.Bytes[4*((id/cols*16+offset/16)*s.Width+id%cols*16+offset%16)+3];
        }
        var copy=new ReviewCliffMap(visit,original,season,Alpha);
        var map=copy.Map;
        if(map.GetLayer("Paths")!=null || map.Properties.ContainsKey("Warp"))failures.Add(visit.Source+" unsafe layer");
        foreach(var sheet in map.TileSheets)
            if(!sheets.ContainsKey(sheet.ImageSource))failures.Add(visit.Source+" missing sheet "+sheet.ImageSource);
        foreach(var layer in map.Layers)
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
        {
            if(layer.Tiles[x,y] is not { } tile)continue;
            if(tile.Properties.ContainsKey("Action") || tile.Properties.ContainsKey("TouchAction"))
                failures.Add(tour.Key+" interactive tile");
            if(tile is StaticTile)
            {
                var family=ShoreCatalog.Family(tile.TileSheet.ImageSource);
                if(CliffVisit.Target(visit.Source,family,layer.Id,x,y,tile.TileIndex))
                    candidates.Add(CliffVisit.Id(family,tile.TileIndex));
            }
        }
        if(season=="spring" && visit.Phase==0 && visit.Through==null)
        foreach(string name in new[]{"Buildings","Front","AlwaysFront"})
        {
            if(map.GetLayer(name) is not { } layer)continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
                if(layer.Tiles[x,y] is StaticTile t && ShoreCatalog.Family(t.TileSheet.ImageSource)=="outdoorsTileSheet")
                    seenTiles[(visit.Asset,name,x,y)]=t.TileIndex;
        }
        if(visit.Through==null && visit.Phase==0 && map.GetLayer("Buildings") is { } stone)
            for(int y=3;y<stone.LayerHeight;y++)
            for(int x=0;x<stone.LayerWidth;x++)
            {
                if(!ReviewCliffMap.VineWall(stone,x,y))continue;
                if(season=="spring")vinePlacements++;
                bool upper=copy.Stations.TryGetValue((x,y-2),out var a) && a.Contains(CliffVisit.Id("island_tilesheet_1",697));
                bool lower=copy.Stations.TryGetValue((x,y-1),out var b) && b.Contains(CliffVisit.Id("island_tilesheet_1",729));
                bool nearbyStop=tour.Any(s=>Math.Abs(s.X-x)<=10 && Math.Abs(s.Y-y+2)<=7 && Math.Abs(s.Y-y+1)<=7);
                if(!upper || !lower || !nearbyStop)failures.Add($"{visit.Asset} vine wall ({x},{y}) {season}");
                else vineVisits[season]=vineVisits.GetValueOrDefault(season)+1;
            }
        var walls=map.GetLayer("Buildings");
        bool Clear(int x,int y)=>walls?.Tiles[x,y]==null;
        if(copy.Landing(visit.X,visit.Y,(x,y)=>Clear(x,y) && (x,y)!=(visit.X,visit.Y)) is not { } alternate ||
            !Clear(alternate.X,alternate.Y) || copy.Water[alternate.X,alternate.Y])
            failures.Add(visit.Page+" lacks an alternate dry entrance");
        foreach(var stop in tour)
        {
            int border=copy.Water.GetLength(0)>4?2:1;
            if(copy.Landing(stop.X,stop.Y,Clear)!=(stop.X,stop.Y))
                failures.Add(stop.Label+" moved off its original entrance");
            if(map.GetLayer("Back").Tiles[stop.X,stop.Y]==null || map.GetLayer("Buildings").Tiles[stop.X,stop.Y]!=null ||
               copy.Water[stop.X,stop.Y] || stop.X<border || stop.X>=copy.Water.GetLength(0)-border)
                failures.Add(stop.Label+" entrance");
            // A shared water-tour stop may be a pond with no cliff
            // sprites. Require an actual shoreline within the viewport.
            bool Shore()
            {
                int w=copy.Water.GetLength(0),h=copy.Water.GetLength(1);
                for(int y=Math.Max(1,stop.Y-10);y<Math.Min(h-1,stop.Y+11);y++)
                for(int x=Math.Max(1,stop.X-13);x<Math.Min(w-1,stop.X+14);x++)
                {
                    if(!copy.Water[x,y])continue;
                    int wet=(copy.Water[x-1,y]?1:0)+(copy.Water[x+1,y]?1:0)+
                        (copy.Water[x,y-1]?1:0)+(copy.Water[x,y+1]?1:0);
                    if(wet is 2 or 3)return true;
                }
                return false;
            }
            if(!copy.Stations.Keys.Any(k=>Math.Abs(k.X-stop.X)<=13 && Math.Abs(k.Y-stop.Y)<=10) &&
                !(CliffVisit.WaterStops.Contains(stop) && Shore()))
                failures.Add(stop.Label+" empty");
        }
        foreach(var ((x,y),ids) in copy.Stations)
        {
            if(ids.Any(id=>!Enumerable.Range(0,256).Any(i=>copy.Hit(x*16+i%16,y*16+i/16)==id)))
                failures.Add(tour.Key+" unreachable station");
            models.UnionWith(ids);
            foreach(var stop in tour)
            {
                int dx=Math.Abs(stop.X-x),dy=Math.Abs(stop.Y-y);
                if(dx>10 || dy>7)continue;
                nearby[season].UnionWith(ids);
                if(season!="spring")continue;
                int d=dx*dx+dy*dy;
                foreach(string id in ids)
                    if(!closest.TryGetValue(id,out var previous) || d<previous.Distance)
                        closest[id]=(stop,d);
            }
        }
        counts.Add(copy.Stations.Count);
    }
    sampled.UnionWith(models);
    var assets=visitIndex[tour.Key]=new(StringComparer.Ordinal);
    foreach(var family in models.Select(id=>id.Split(':')).GroupBy(p=>p[1]))
        assets[family.Key]=family.Select(p=>int.Parse(p[2])).Order().ToArray();

    checks.Add(new {map=visit.Asset,phase=visit.Phase,through=visit.Through,stops=tour.Count(),frames=models.Count,stations=counts});
}
if(args.Length==2)
{
    if(failures.Count>0 || Path.GetFileName(args[1])!="CliffIndex.json")
    {
        foreach(var failure in failures)Console.Error.WriteLine(failure);
        return 1;
    }
    File.WriteAllText(args[1],"{\n"+string.Join(",\n",visitIndex.Select(p=>
        "  "+JsonSerializer.Serialize(p.Key)+":"+JsonSerializer.Serialize(p.Value)))+"\n}\n");
    return 0;
}

// Count original frames once per sheet family, retaining the different
// painted seasons. The mine palettes can also be swapped at runtime.
const string Main="outdoorsTileSheet",Second="outdoorsTileSheet2";
string Family(string name)=>ShoreCatalog.Family(name);
var families=sheets.Keys.GroupBy(Family,StringComparer.OrdinalIgnoreCase)
    .ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
var pages=CliffAssembly.Build().ToArray();
var demos=pages.SelectMany(p=>p.Stations.Values).ToHashSet(StringComparer.Ordinal);
var review=CliffAssembly.Native().SelectMany(p=>p.Models).ToHashSet(StringComparer.Ordinal);
foreach(var page in CliffAssembly.Native())
{
    var index=visitIndex[page.Visit!.Page];
    if(!page.Models.ToHashSet().SetEquals(index.SelectMany(p=>p.Value.Select(id=>CliffVisit.Id(p.Key,id)))))
        failures.Add(page.Key+" stale frame index");
}
using var fileStream=typeof(SpriteInventory).Assembly.GetManifestResourceStream(SpriteInventory.ResourceName)!;
var inventory=SpriteInventory.Read(fileStream);
if(!review.SetEquals(inventory.Where(p=>p.Value.Category==CliffAssembly.Category).Select(p=>p.Key)) ||
    !demos.IsSubsetOf(review))failures.Add("Cliffs inventory mismatch");
var yard=new HashSet<CliffArt>();
foreach(var p in pages)
foreach(var ((x,y),id) in p.Rock)
{
    int Above(int j)=>p.Rock.GetValueOrDefault((x,y-j),-1);
    if(CliffArt.Match(id,Above) is { } stack)yard.Add(stack);
}
var use=new Dictionary<(string family,int id),string>();
var courses=new Dictionary<CliffArt,Uses>();
var coveredCourses=new Dictionary<CliffArt,Uses>();
var shortCourses=new Dictionary<CliffArt,Uses>();
var northEdges=new Dictionary<CliffArt,Uses>();
var paintedReturns=new Dictionary<(int Crest,int Upper,int Lower,int Foot,bool NorthEdge,bool Covered),Uses>();
var caveMouths=new List<object>();
var missingMouthStops=new List<string>();
var sewerGrates=new List<object>();
var sewerShoulderMaps=new HashSet<string>(StringComparer.Ordinal);
var missingGrateStops=new List<string>();
var wetCliffs=new List<object>();
var missingWetCliffStops=new List<string>();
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
        var front=layer.Id=="Buildings"?map.GetLayer("Front"):null;
        int frontCrest=y>=3 && front!=null && x<front.LayerWidth && y-3<front.LayerHeight &&
            front.Tiles[x,y-3] is StaticTile overlay && overlay.TileSheet==tile.TileSheet
                ?overlay.TileIndex:-1;
        var match=CliffArt.Match(foot,Above,frontCrest);
        var always=layer.Id=="Buildings"?map.GetLayer("AlwaysFront"):null;
        int UpperPaint(int u,int v)=>always!=null && (uint)u<always.LayerWidth &&
            (uint)v<always.LayerHeight && always.Tiles[u,v] is StaticTile t && t.TileSheet==tile.TileSheet?t.TileIndex:-1;
        bool mazeCrest=match==null && Above(3)<0 && TownCliffCourses.MazeColumn(x,y) &&
            TownCliffCourses.MazeSite(At,UpperPaint);
        if(mazeCrest)match=CliffArt.Match(foot,n=>n==3?UpperPaint(x,y-3):Above(n));
        var townShort=layer.Id=="Buildings" && Above(3)<0 && TownCliffCourses.SouthShort(x,y) &&
            TownCliffCourses.SouthSite(At)?CliffArt.ShortCourse(foot,Above(2),Above(1)):null;
        if(townShort.HasValue)Record(shortCourses,townShort.Value,location,x,y,3);
        if(layer.Id=="Buildings" && y==FlowerDanceCliffs.NorthFoot &&
            FlowerDanceCliffs.NorthCourse(x,y,foot,Above) is {Short:true} shortCourse &&
            FlowerDanceCliffs.Native(At,(u,v)=>front!=null &&
                (uint)u<front.LayerWidth && (uint)v<front.LayerHeight &&
                front.Tiles[u,v] is { } overlay && overlay.TileSheet==tile.TileSheet?overlay.TileIndex:-1))
            Record(shortCourses,shortCourse,location,x,y,3);
        if(layer.Id=="Buildings" && PaintedCliffReturn.Matches(foot,Above(2),Above(1)))
            Record(paintedReturns,(Above(3),Above(2),Above(1),foot,y==2,false),location,x,y,y==2?3:4);
        if(layer.Id=="Buildings" && y>=2 && y+1<layer.LayerHeight && layer.Tiles[x,y+1]==null &&
            PaintedCliffReturn.CoveredFoot(foot,Above(2),Above(1)))
            Record(paintedReturns,(Above(2),Above(1),foot,foot+25,false,true),location,x,y,3);
        if(layer.Id=="Buildings" && foot==1708 &&
            CliffMouthMap.Match(layer,front,map.GetLayer("AlwaysFront"),x+1,y)!=null)
        {
            var stop=routes.GetValueOrDefault(location)?.OrderBy(v=>Math.Max(Math.Abs(v.X-x-1),Math.Abs(v.Y-y))).FirstOrDefault();
            if(stop==null || Math.Abs(stop.X-x-1)>10 || Math.Abs(stop.Y-y)>7)missingMouthStops.Add($"{location} ({x+1},{y})");
            caveMouths.Add(new {map=location,x=x+1,y,review=stop?.Label,existingFarmMesh=location=="Maps/Farm"});
        }
        if(layer.Id=="Buildings" && foot==1394 && SewerGrate.Matches((u,v)=>At(x-1+u,y-2+v)))
        {
            var stop=routes.GetValueOrDefault(location)?.OrderBy(v=>Math.Max(Math.Abs(v.X-x),Math.Abs(v.Y-y))).FirstOrDefault();
            if(stop==null || Math.Abs(stop.X-x)>10 || Math.Abs(stop.Y-y)>7)missingGrateStops.Add($"{location} ({x},{y})");
            int StaticAt(int u,int v)=>(uint)u<layer.LayerWidth && (uint)v<layer.LayerHeight &&
                layer.Tiles[u,v] is StaticTile frame && frame.TileSheet==tile.TileSheet?frame.TileIndex:-1;
            bool compact=layer.LayerWidth==SewerCliff.CleanMapColumns && layer.LayerHeight==SewerCliff.CleanMapRows;
            int dx=compact?SewerCliff.CleanMapX:0,dy=compact?SewerCliff.CleanMapY:0;
            var floor=map.GetLayer("Back");
            int FloorAt(int u,int v)=>floor!=null && (uint)(u-dx)<floor.LayerWidth &&
                (uint)(v-dy)<floor.LayerHeight && floor.Tiles[u-dx,v-dy] is StaticTile ground &&
                Family(ground.TileSheet.ImageSource)==Main?ground.TileIndex:-1;
            bool shoulder=x+dx==94 && y+dy==99 && ((!compact && SewerCliff.Native(StaticAt)) ||
                SewerCliff.Restored((u,v)=>StaticAt(u-dx,v-dy),FloorAt));
            if(shoulder)sewerShoulderMaps.Add(location);
            sewerGrates.Add(new {map=location,x,y,review=stop?.Label,shoulder});
        }
        if(layer.Id=="Buildings" && foot==541 && map.GetLayer("Back") is { } coast &&
            WetCliff.Matches((u,v)=>At(x+u,y-3+v),(u,v)=>
                (uint)(x+u)<coast.LayerWidth && (uint)(y-3+v)<coast.LayerHeight &&
                coast.Tiles[x+u,y-3+v] is { } baseTile &&
                (baseTile.Properties.ContainsKey("Water") || baseTile.TileIndexProperties.ContainsKey("Water"))))
        {
            var stop=routes.GetValueOrDefault(location)?.OrderBy(v=>Math.Max(Math.Abs(v.X-x),Math.Abs(v.Y-y))).FirstOrDefault();
            if(stop==null || Math.Abs(stop.X-x)>10 || Math.Abs(stop.Y-y)>7)missingWetCliffStops.Add($"{location} ({x},{y})");
            wetCliffs.Add(new {map=location,x,y,review=stop?.Label});
        }
        bool taper=CliffTaper.Foot(foot,x,y,At)!=0;
        if(match is { } stack)
        {
            if(layer.Id=="Buildings" && (foot is <545 or >548 || taper))
                Record(courses,stack,location,x,y,stack.Cap<0?4:5,
                    stack.Crest==Above(3)?-1:mazeCrest?stack.Crest:frontCrest,mazeCrest?"AlwaysFront":"Front");
            else Record(elsewhere,layer.Id+" "+string.Join("/",Above(3),Above(2),Above(1),foot),location,x,y);
        }
        else if(layer.Id=="Buildings" && y>=3 && layer.Tiles[x,y-3] is StaticTile
            {TileSheet:{SheetWidth:16} other} cover && Family(other.ImageSource)==Second &&
            CliffArt.UnderCover(foot,Above(2),Above(1),cover.TileIndex) is { } covered)
            Record(coveredCourses,covered,location,x,y,3);
        else if(layer.Id=="Buildings" && y==2 && CliffArt.Match(foot,Above,northEdge:true) is {NorthEdge:true} clipped)
            Record(northEdges,clipped,location,x,y,3);
        else if(townShort==null && layer.Id=="Buildings" && (Terrain.CliffStack(foot,Above(1),Above(2),Above(3)) ||
            Terrain.SewerStack(foot,Above(1),Above(2),Above(3),Above(4)) ||
            taper || foot is 1708 or 1710 or >=1956 and <=1958))
            Record(unknown,string.Join("/",Above(3),Above(2),Above(1),foot),location,x,y);
    }

    // Match the complete column on the copy, including any blank
    // upper cells. A frame elsewhere on the map is insufficient.
    void Record<T>(Dictionary<T,Uses> groups,T key,string asset,int u,int v,int depth=4,int frontCrest=-1,string paintLayer="Front") where T:notnull
    {
        if(!groups.TryGetValue(key,out var group))groups[key]=group=new($"{asset} ({u},{v})");
        group.Count++;
        group.Maps.Add(asset);
        if(!routes.TryGetValue(asset,out var stops) || layer.Id=="Paths")return;
        if(frontCrest>=0 && seenTiles.GetValueOrDefault((asset,paintLayer,u,v-3),-1)!=frontCrest)return;
        for(int j=0;j<depth;j++)
        {
            int original=(uint)(v-j)<layer.LayerHeight && layer.Tiles[u,v-j] is StaticTile t &&
                Family(t.TileSheet.ImageSource)==Main?t.TileIndex:-1;
            if(original!=seenTiles.GetValueOrDefault((asset,layer.Id,u,v-j),-1))return;
        }
        foreach(var stop in stops)
        {
            int distance=Math.Max(Math.Abs(u-stop.X),Math.Abs(v-stop.Y));
            if(distance>=group.Distance)continue;
            group.Distance=distance;
            group.Review=$"{asset} ({u},{v}) · {stop.Label}";
        }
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
    if(demos.Contains(CliffVisit.Id(family,id)))return "assembly";
    if(family==Main && SpriteProfiles.RockTile(id))return "outdoor rock mask";
    if(family==Second && SummitArt.Edge(id))return "summit";
    if(family=="DesertTiles" && (DesertCliff.WestRock(id)||DesertCliff.SouthRock(id)||DesertCliff.MesaRock(id)))return "desert";
    if(family=="island_tilesheet_1" && IslandCavern.Stone(id))return "island cavern";
    if(family=="mine" && DungeonArt.EntryWall(id) && review.Contains(CliffVisit.Id(family,id)))
        return "Skull Cavern door and shrine";
    if(family=="mine" && DungeonArt.Surface(id)==Kind.Ridge)return "mine";
    if(family=="Mines/volcano_caldera" && review.Contains(CliffVisit.Id(family,id)))return "Caldera carved rim";
    if(family=="Mines/volcano_dungeon" && VolcanoArt.Wall(id))return "volcano";
    if(family=="bugLandTiles" && DungeonArt.LairSurface(id)==Kind.Ridge)return "bug lair";
    if(family=="cave" && DungeonArt.CompactSurface(id)==Kind.Ridge)return "island cave";
    if(review.Contains(CliffVisit.Id(family,id)))return "native return or landing";
    return null;
}
// Keep matched stacks distinct from unconfirmed rock-mask hits. A
// wildcard on the layer above the crest must not create a new variant.

var outdoor=seasons.Select(s=>sheets["Maps/"+s+"_"+Main]).ToArray();
int Fit(CliffArt art,Sheet sheet)
{
    if(sheet.Width!=400)throw new InvalidDataException("Changed outdoor tile grid");
    uint Ink(int id,int x,int y)=>OutdoorInk(sheet,id,x,y);
    var profile=new CliffProfile(art,Ink,CliffProfile.TurfPalette(Ink));
    return profile.Columns.Count(c=>c.HasValue);
}

uint OutdoorInk(Sheet sheet,int id,int x,int y)=>BitConverter.ToUInt32(sheet.Bytes,
    4*((id/25*16+y)*sheet.Width+id%25*16+x));

float? ReturnWidth(Sheet sheet,int foot,bool clipped,bool covered)
{
    uint Ink(int id,int x,int y)=>OutdoorInk(sheet,id,x,y);
    return PaintedCliffReturn.FindGrass(foot,clipped,Ink,CliffProfile.TurfPalette(Ink),covered);
}

var gratePaint=outdoor.Select((sheet,i)=>{
    var grate=new SewerGrate(0,0,(id,x,y)=>OutdoorInk(sheet,id,x,y));
    var cells=Enumerable.Range(0,SewerGrate.Size*SewerGrate.Size)
        .Select(n=>grate.Offset(n%SewerGrate.Size,n/SewerGrate.Size)).ToArray();
    return new {season=seasons[i],iron=cells.Count(z=>z==0),recess=cells.Count(z=>z<0)};
}).ToArray();

var mountain=maps["Maps/Mountain"];
var trailRock=mountain.GetLayer("Buildings");
var trailBoards=mountain.GetLayer("Back");
int TrailTile(xTile.Layers.Layer layer,int x,int y)=>layer.Tiles[x,y] is StaticTile t &&
    Family(t.TileSheet.ImageSource)==Main?t.TileIndex:-1;
bool nativeStair=MountainTrailSteps.Native((x,y)=>TrailTile(trailBoards,x,y),(x,y)=>TrailTile(trailRock,x,y));
var trailStop=CliffVisit.Stops.Single(s=>s.Source=="Mountain" && s.Label=="Mountain trail");
var trailBanks=new[]{MountainTrailSteps.Left-StairCliffBank.Width,MountainTrailSteps.Right}.Select(left=>{
    bool west=left<MountainTrailSteps.Left;
    const int cols=StairCliffBank.Width/16,rows=StairCliffBank.Height/16;
    var atlasCells=Enumerable.Range(0,cols*rows).Select(i=>{
        var cell=(StaticTile)trailRock.Tiles[left/16+i%cols,i/cols];
        return (Family(cell.TileSheet.ImageSource),cell.TileIndex);
    }).ToArray();
    var frames=atlasCells.Select(tile=>CliffVisit.Id(tile.Item1,tile.TileIndex)).Distinct().Order(StringComparer.Ordinal).ToArray();
    var ramp=MountainTrailSteps.Stair.Ramp;
    var fits=seasons.Select((season,i)=>{
        uint Ink(int x,int y)
        {
            var (family,id)=atlasCells[y/16*cols+x/16];
            var sheet=sheets["Maps/"+season+"_"+family];
            int stride=sheet.Width/16;
            return BitConverter.ToUInt32(sheet.Bytes,4*((id/stride*16+y%16)*sheet.Width+id%stride*16+x%16));
        }
        var relief=new CliffReliefField(StairCliffBank.Width,StairCliffBank.Height,(x,y)=>(Ink(x,y),false),
            CliffProfile.TurfPalette((id,x,y)=>OutdoorInk(outdoor[i],id,x,y)));
        var bank=new StairCliffBank(left,west,relief);
        float edge=west?StairCliffBank.Width:0;
        int solid=Enumerable.Range(0,StairCliffBank.Width).Count(x=>bank.At(x+.5f,32,ramp)>ramp.Z(32)+2);
        bool clear=Enumerable.Range(0,StairCliffBank.Height+1).All(y=>bank.At(edge,y,ramp)==ramp.Z(y));
        return new {season,solid,clear};
    }).ToArray();
    if(frames.Any(id=>!review.Contains(id)) || fits.Any(f=>f.solid<32 || !f.clear))
        failures.Add($"Mountain stair cliff {left}");
    return new {left,west,frames,fits,review=trailStop.Label};
}).ToArray();

var turns=new[]{
    (Map:"Maps/Mountain",Site:NativeCliffTurn.MountainWest,Review:"Mountain trail"),
    (Map:"Maps/Farm_FourCorners",Site:NativeCliffTurn.FourCornersSouth,Review:"Four Corners grass return")
}.Select(turn=>{
    var map=maps[turn.Map];
    var walls=map.GetLayer("Buildings");
    var back=map.GetLayer("Back");
    int Wall(int x,int y)=>TrailTile(walls,x,y);
    int Back(int x,int y)=>TrailTile(back,x,y);
    bool native=turn.Site.Mountain?NativeCliffTurn.Mountain(Wall):NativeCliffTurn.FourCorners(Wall,Back);
    int left=turn.Site.Left/16,top=turn.Site.Top/16;
    var frames=(from y in Enumerable.Range(top,turn.Site.Height/16)
                from x in Enumerable.Range(left,turn.Site.Width/16)
                let id=Wall(x,y)
                where SpriteProfiles.RockTile(id)
                select CliffVisit.Id(Main,id)).Distinct().Order(StringComparer.Ordinal).ToArray();
    if(!native || !routes[turn.Map].Any(stop=>stop.Label==turn.Review) || frames.Any(id=>!review.Contains(id)))
        failures.Add(turn.Review+" cliff geometry");
    return new {map=turn.Map,left=turn.Site.Left,top=turn.Site.Top,frames,review=turn.Review};
}).ToArray();

var profiles=courses.OrderBy(p=>p.Key.Foot).ThenBy(p=>p.Key.Crest).ThenBy(p=>p.Key.Upper)
    .ThenBy(p=>p.Key.Lower).ThenBy(p=>p.Key.Cap)
    .Select(p=>new { stack=Enumerable.Range(0,5).Reverse().Select(p.Key.At).Where(i=>i>=0).ToArray(),
        inAssembly=p.Value.Review!=null, demo=yard.Contains(p.Key), review=p.Value.Review, distance=p.Value.Distance, placements=p.Value.Count,first=p.Value.First,
        locations=p.Value.Maps,fittedColumns=outdoor.Select(s=>Fit(p.Key,s)).ToArray() }).ToArray();
var stackFrames=profiles.SelectMany(p=>p.stack).Distinct().Order().ToArray();
var absent=stackFrames.Where(id=>!review.Contains($"cliff:{Main}:{id}")).ToArray();

var entries=painted.Keys.Select(k=>new {k.family,k.id,rule=Rule(k.family,k.id)??"palette only"})
    .Where(r=>r.rule!="palette only" || possible.Contains((r.family,r.id)))
    .OrderBy(r=>r.family,StringComparer.Ordinal).ThenBy(r=>r.id).ToArray();
var groups=entries.GroupBy(e=>(e.family,e.rule)).Select(g=>new {
    g.Key.family, g.Key.rule,
    inReview=g.Where(k=>review.Contains(CliffVisit.Id(k.family,k.id))).Select(k=>k.id),
    referenced=g.Where(k=>use.ContainsKey((k.family,k.id))).ToDictionary(k=>k.id,k=>use[(k.family,k.id)]),
    noPlacement=g.Where(k=>!use.ContainsKey((k.family,k.id))).Select(k=>k.id),
    variantGaps=g.Where(k=>families[k.family].Length!=painted[(k.family,k.id)].Count)
        .ToDictionary(k=>k.id,k=>families[k.family].Except(painted[(k.family,k.id)]))
}).ToArray();
var missingPaint=review.Order(StringComparer.Ordinal).Where(key=>{
    var parts=key.Split(':');
    var assets=painted.GetValueOrDefault((parts[1],int.Parse(parts[2])));
    return assets==null || (parts[1] is Main or Second) && !seasons.All(s=>assets.Contains("Maps/"+s+"_"+parts[1]));
}).ToArray();
// These are contextual uses, not interchangeable four-tile profiles.
static string Context(string key)
{
    int[] ids=key.Split('/').Select(int.Parse).ToArray();
    return ids[^1] switch {
        >=1391 and <=1394 or 523=>"sewer opening and return",
        1708 or 1710=>"cave jamb",
        >=1956 and <=1958=>"shrine",
        365 or 366 or 369 or 370=>"side return",
        442 or 443 or 539 or 540=>"diagonal join",
        _ when ids[0]<0=>"crest outside the run",
        _ when ids[0] is 16 or 259 or 413=>"alternate cap",
        _=>"overlapping courses"
    };
}
var outside=nearby.ToDictionary(p=>p.Key,p=>sampled.Except(p.Value).Order(StringComparer.Ordinal).ToArray());
// A stock surface rule is a candidate until a placed tile is exposed.
// The dark mine matte and the flat desert road have neither rock nor a lip.
var exclusions=new Dictionary<string,string>{
    [CliffVisit.Id("DesertTiles",65)]="flat sand"
};
foreach(int id in new[]{77,78,79,95})exclusions[CliffVisit.Id("mine",id)]="opaque cave backdrop";
var gaps=entries.Where(e=>e.rule!="palette only" && use.ContainsKey((e.family,e.id)))
    .Select(e=>CliffVisit.Id(e.family,e.id)).Except(review).Except(exclusions.Keys).Order(StringComparer.Ordinal).ToArray();
var report=new {
    scope="Stock Maps XNBs. Frames are sheet-relative candidates. A placement is a static Buildings column before live map edits or visibility checks.",
    layouts=maps.Count,textures=sheets.Count,localizedSkipped=localized,layers,frameReferences=frames,
    unresolved=unresolved.Order(StringComparer.Ordinal),reviewIds=review.Count,missingReviewPaint=missingPaint,
    nativeReview=new {pages=checks,failures,outsideStops=outside,
        coveredByOtherArt=candidates.Except(sampled).Order(StringComparer.Ordinal),exclusions,gaps,
        springGuide=closest.GroupBy(kv=>kv.Value.Stop).OrderBy(g=>g.Key.Page,StringComparer.Ordinal)
            .ThenBy(g=>g.Key.Label,StringComparer.Ordinal).Select(g=>new {
                page=g.Key.Page,stop=g.Key.Label,frames=g.Select(kv=>kv.Key).Order(StringComparer.Ordinal)
            })},
    outdoor=new {
        seasons,profileTypes=profiles.Length,typesInReview=profiles.Count(p=>p.inAssembly),
        distinctFrames=stackFrames.Length,framesInReview=stackFrames.Length-absent.Length,
        matchedColumns=profiles.Sum(p=>p.placements),matchedColumnsInReview=profiles.Where(p=>p.inAssembly).Sum(p=>p.placements),
        missingReviewFrames=absent,profiles,vinePlacements,vineVisits,caveMouths,missingMouthStops,
        sewerGrates,missingGrateStops,gratePaint,wetCliffs,missingWetCliffStops,
        coveredCourses=coveredCourses.OrderBy(p=>p.Key.Cover)
            .Select(p=>new {cover=p.Key.Cover,stack=new[]{p.Key.Upper,p.Key.Lower,p.Key.Foot},
                review=p.Value.Review,placements=p.Value.Count,first=p.Value.First,locations=p.Value.Maps,
                fittedColumns=outdoor.Select(s=>Fit(p.Key,s)).ToArray()}),
        mountainStairCliffs=trailBanks,
        nativeCliffTurns=turns,
        shortCourses=shortCourses.OrderBy(p=>p.Key.Foot)
            .Select(p=>new {stack=new[]{p.Key.Upper,p.Key.Lower,p.Key.Foot},review=p.Value.Review,
                placements=p.Value.Count,first=p.Value.First,locations=p.Value.Maps,
                fittedColumns=outdoor.Select(s=>Fit(p.Key,s)).ToArray()}),
        northEdges=northEdges.OrderBy(p=>p.Key.Foot).ThenBy(p=>p.Key.Upper).ThenBy(p=>p.Key.Lower)
            .Select(p=>new {stack=new[]{p.Key.Upper,p.Key.Lower,p.Key.Foot},review=p.Value.Review,
                placements=p.Value.Count,first=p.Value.First,locations=p.Value.Maps,
                fittedColumns=outdoor.Select(s=>Fit(p.Key,s)).ToArray()}),
        paintedReturns=paintedReturns.OrderBy(p=>p.Key.Foot).ThenBy(p=>p.Key.Crest).ThenBy(p=>p.Key.NorthEdge)
            .Select(p=>new {stack=new[]{p.Key.Crest,p.Key.Upper,p.Key.Lower,p.Key.Foot},northEdge=p.Key.NorthEdge,coveredToe=p.Key.Covered,
                review=p.Value.Review,placements=p.Value.Count,first=p.Value.First,locations=p.Value.Maps,
                turfWidths=outdoor.Select(s=>ReturnWidth(s,p.Key.Foot,p.Key.NorthEdge,p.Key.Covered)).ToArray()}),
        otherLayersOrPartialTapers=elsewhere.OrderBy(p=>p.Key,StringComparer.Ordinal)
            .Select(p=>new {stack=p.Key,context=p.Key.Split(' ')[0] switch {
                "Paths"=>"non-rendered path", "Front"=>"foreground return", _=>"partial taper"},
                review=p.Value.Review,placements=p.Value.Count,first=p.Value.First,locations=p.Value.Maps}),
        otherStacks=unknown.OrderBy(p=>p.Key,StringComparer.Ordinal)
            .Select(p=>new {stack=p.Key,context=Context(p.Key),review=p.Value.Review,distance=p.Value.Distance,
                placements=p.Value.Count,first=p.Value.First,locations=p.Value.Maps})
    },
    groups
};
Console.WriteLine(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
return nativeStair && gaps.Length==0 && candidates.SetEquals(sampled) && unresolved.Count==0 && missingPaint.Length==0 && failures.Count==0 && absent.Length==0 &&
    outside.Values.All(ids=>ids.Length==0) && unknown.Values.All(v=>v.Review!=null) &&
    elsewhere.Where(p=>!p.Key.StartsWith("Paths ")).All(p=>p.Value.Review!=null) &&
    vinePlacements>0 && seasons.All(season=>vineVisits.GetValueOrDefault(season)==vinePlacements) &&
    missingMouthStops.Count==0 &&
    sewerShoulderMaps.SetEquals(new[]{"Maps/Forest","Maps/Forest-IceFestival","Maps/Forest-IceFestival2","Maps/Forest-SewerClean"}) &&
    sewerGrates.Count>0 && missingGrateStops.Count==0 && gratePaint.All(p=>p.iron>0 && p.recess>0) &&
    wetCliffs.Count>0 && missingWetCliffStops.Count==0 &&
    coveredCourses.All(p=>p.Value.Review!=null && outdoor.All(s=>Fit(p.Key,s)>0)) &&
    shortCourses.All(p=>p.Value.Review!=null && outdoor.All(s=>Fit(p.Key,s)>0)) &&
    paintedReturns.All(p=>(p.Key.Covered || p.Value.Review!=null) &&
        outdoor.All(s=>ReturnWidth(s,p.Key.Foot,p.Key.NorthEdge,p.Key.Covered)>0)) &&
    northEdges.All(p=>p.Value.Review!=null && outdoor.All(s=>Fit(p.Key,s)>0)) &&
    profiles.All(p=>p.inAssembly) &&
    profiles.All(p=>p.fittedColumns.All(n=>n>0))?0:1;

static IEnumerable<uint> Pixels(Sheet sheet,int id)
{
    int w=sheet.Width/16;
    int start=(id/w*sheet.Width+id%w)*16;
    for(int y=0;y<16;y++)
    for(int x=0;x<16;x++)yield return BitConverter.ToUInt32(sheet.Bytes,4*(start+y*sheet.Width+x));
}

sealed record Uses(string First)
{
    internal int Count;
    internal int Distance=int.MaxValue;
    internal string? Review;
    internal readonly SortedSet<string> Maps=new(StringComparer.Ordinal);
}
sealed class Services:IServiceProvider{public object? GetService(Type t)=>null;}
