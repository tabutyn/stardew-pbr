using StardewPBR;
using System.Text.Json;
using xTile.Tiles;
using Microsoft.Xna.Framework.Content;
using System.IO.Compression;
internal partial class Survey {
static SortedDictionary<string,Sheet> sheets=new(StringComparer.OrdinalIgnoreCase);
static SortedDictionary<string,xTile.Map> maps=new(StringComparer.Ordinal);
static Dictionary<string,Dictionary<string,int[]>> index=null!;
static (TerrainLayout layout,TerrainSpriteMap? sprites,TileInfo[]? flags) Landscape(xTile.Map map,string path,Preview? preview=null){
    string name=path[5..];
    int width=map.DisplayWidth/64,height=map.DisplayHeight/64;
    var back=map.GetLayer("Back");
    var objects=map.GetLayer("Buildings");
    bool farm=name=="Farm" || name.StartsWith("Farm_");
    bool outdoor=map.TileSheets.Any(t=>ShoreCatalog.Family(t.ImageSource)=="outdoorsTileSheet");
    bool forest=name=="Forest" && objects!=null && objects.LayerWidth*16==ForestLines.Size &&
        objects.LayerHeight*16==ForestLines.Size && ForestLines.Matches((x,y)=>MapTerrain.Stone(objects.Tiles[x,y]));
    var layout=MapTerrain.LayoutFor(map,name=="Town",forest,outdoor);
    var source=new TerrainSpriteMap.Builder(width,height,layout,preview?.Assignments,preview?.Models);
    bool layered=layout!=TerrainLayout.Legacy || MapTerrain.HasReviewedSheet(map,preview?.Assignments);
    var ids=new Dictionary<TileSheet,int>();
    foreach(var layer in map.Layers)
    {
        string id=layer.Id;
        if(!id.StartsWith("Back") && !id.StartsWith("Buildings") && !TerrainSpriteMap.Foreground(id))continue;
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
        {
            var draw=layer.Tiles[x,y];
            if(MapTerrain.FirstFrame(draw) is not { } tile || tile.TileIndex<0)continue;
            var atlas=tile.TileSheet;
            int n=tile.TileIndex,cols=atlas.SheetWidth;
            string image=Sheet.Key(atlas.ImageSource);
            string family=TerrainSprite.SheetFamily(image,cols);
            var role=TerrainSprite.Classify(name,family,cols,id,x,y,n,layout);
            if(!ids.ContainsKey(atlas))ids[atlas]=ids.Count;
            int u=n%cols*16,v=n/cols*16;
            sheets.TryGetValue(image,out var reference);
            var art=preview?.Seasonal(image)??reference;
            uint Profile(int a,int b)=>BitConverter.ToUInt32(reference!.Bytes,4*((v+b)*reference.Width+u+a));
            uint Pixel(int a,int b)=>BitConverter.ToUInt32(art!.Bytes,4*((v+b)*art.Width+u+a));
            bool stamp=layered && TerrainSpriteMap.NeedsInk(id,draw is AnimatedTile,
                    back!=null && x<back.LayerWidth && y<back.LayerHeight && back.Tiles[x,y]!=null) ||
                preview?.Assignments.ContainsKey(new(family,n))==true || role!=TerrainRole.Ground || TidalArt.NeedsInk(name,false,family,n);
            bool visible=art!=null && u+16<=art.Width && v+16<=art.Height;
            if(visible && preview!=null)preview.Paint(x,y,id,image,n,Pixel);
            source.Add(x,y,new(family,id,n,role),ids[atlas],draw is AnimatedTile,
                stamp && visible?Pixel:null,stamp && art!=reference && reference!=null &&
                u+16<=reference.Width && v+16<=reference.Height?Profile:null);
        }
    }
    var sprites=source.Finish();
    layout=sprites.Layout;
    bool Has(Tile? tile,string property)=>tile!=null &&
        (tile.Properties.ContainsKey(property) || tile.TileIndexProperties.ContainsKey(property));
    bool Water(int x,int y)=>back!=null && (uint)x<back.LayerWidth && (uint)y<back.LayerHeight && Has(back.Tiles[x,y],"Water");
    bool Clear(Microsoft.Xna.Framework.Vector2 p)=>objects==null || (uint)p.X>=objects.LayerWidth ||
        (uint)p.Y>=objects.LayerHeight || objects.Tiles[(int)p.X,(int)p.Y] is not { } tile || Has(tile,"Passable");
    string site=name switch {"Island_N"=>"IslandNorth","Island_S"=>"IslandSouth","Island_W"=>"IslandWest",_=>farm?"Farm":name};
    var input=new MapTerrain.Source(map,site,site,path,Water,Clear,farm,name=="Farm_Mining",
        name=="Island_N",name=="Island_S",name=="Island_W",name.StartsWith("Mines/Volcano"));
    if(layout!=TerrainLayout.Outdoor && preview==null)return (layout,sprites,null);
    var flags=MapTerrain.ReadSprites(input,width*16,height*16,0,0,null,out bool fixedTerraces,name=="Mountain",sprites);
    if(preview!=null)preview.Assemble(sprites,flags,fixedTerraces,forest,name);
    return (layout,sprites,flags);
}
static bool Underground(string asset)=>asset is "Maps/Mines/VolcanoTemplate" or "Maps/Mine" ||
    DungeonArt.FixedCave(asset) || asset.StartsWith("Maps/Mines/")&&int.TryParse(Path.GetFileName(asset),out _);
static CaveCourses Caves(string asset,xTile.Map map,bool basalt){
        var stamps=new Dictionary<(string,int),CaveCourses.Stamp>();
        CaveCourses.Stamp? Read(Tile? t)
        {
            if(t==null || t.TileSheet.SheetWidth!=16)return null;
            string sheet=t.TileSheet.ImageSource.Replace((char)92,'/');
            if(!DungeonArt.TerrainSheet(sheet) && !VolcanoArt.Sheet(sheet))return null;
            return Sample(sheet,t.TileIndex);
        }
        CaveCourses.Stamp Sample(string sheet,int id)
        {
            if(stamps.TryGetValue((sheet,id),out var stamp))return stamp;
            var src=sheets[sheet];
            if(src.Width!=256 || (id/16+1)*16>src.Height)throw new InvalidDataException($"{sheet} tile {id}");
            var b=src.Bytes;
            return stamps[(sheet,id)]=CaveCourses.Sample(sheet,id,i=>
                (b[i*4],b[i*4+1],b[i*4+2],b[i*4+3]),VolcanoArt.Sheet(sheet));
        }

            if(map.GetLayer("Buildings") is not { } walls)throw new InvalidDataException(asset);
            var front=map.GetLayer("Front");
            var c=new CaveCourses(walls.LayerWidth,walls.LayerHeight,(x,y)=>{
                var t=walls.Tiles[x,y];
                if(t==null && front?.Tiles[x,y] is {TileIndex:69 or 70 or 93 or 94} lip)t=lip;
                return Read(t);
            },basalt);

foreach(string layerId in new[]{"Buildings","Front","AlwaysFront","Back"}){
if(map.GetLayer(layerId) is not {} layer)continue;
for(int y=0;y<layer.LayerHeight;y++)
for(int x=0;x<layer.LayerWidth;x++)
if(Read(layer.Tiles[x,y]) is {} tile && CaveCourses.Profile(tile.Index,basalt)!=null && tile.Tone is {} tone && Array.Exists(tone,t=>t!=0)) c.Place(x,y,tile,basalt);}
c.JoinFragments();return c;
}

record FrameRef(string a,int i,string f,string r,string t,string kind);
static List<FrameRef?> frames=new(){null};
static Dictionary<(string,int),int> lookup=new();
static List<string> meshes=new(){""};
static Dictionary<string,int> dedup=new();
static List<object> records=new();
static int Save(Func<int,int,float> vertex){
byte[] data=new byte[578];
for(int j=0;j<289;j++)BitConverter.TryWriteBytes(data.AsSpan(2*j),checked((short)Math.Round(vertex(j%17,j/17)*128)));
string s=Convert.ToBase64String(data);if(dedup.TryGetValue(s,out int id))return id;id=meshes.Count;meshes.Add(s);return dedup[s]=id;
}
static int FromCells(Func<int,int,Terrain.BankCell> read,float offset=0)=>Save((x,y)=>{
var p=read(Math.Min(x,15),Math.Min(y,15));return (x<16?y<16?p.A:p.D:y<16?p.B:p.C)+offset;});
static Dictionary<int,int> cols=new(); static HashSet<string> absent=new();static Dictionary<int,string[]> seasons=new();
static int FrameId(Tile t){
string path=t.TileSheet.ImageSource.Replace('\\','/');
if(!path.StartsWith("Maps/") && !sheets.ContainsKey(path))path="Maps/"+path;
int id=t.TileIndex;
if(lookup.TryGetValue((path,id),out int old))return old;
string fam=TerrainSprite.SheetFamily(path,t.TileSheet.SheetWidth);
bool mine=DungeonArt.TerrainSheet(path),basalt=VolcanoArt.Sheet(path);
if(fam=="mine" && !mine)fam=Terrain.MapAsset(path);
var sprite=SpriteTile.Get(new(fam,id));
var spec=mine||basalt?CaveCourses.Profile(id,basalt):null;
string role=spec!=null?"Mine":sprite.Barrier?sprite.Role.ToString():sprite.Kind==ReliefKind.Flight?"Stairs":
 index.Values.Any(row=>row.TryGetValue(fam,out var ids)&&ids.Contains(id))?"Cliff":
 fam=="walls_and_floors"&&id<336?"Paper":"Other";
var art=new byte[1024];
if(sheets.TryGetValue(path,out var sheet) && t.TileSheet.SheetWidth>0){
int u=id%t.TileSheet.SheetWidth*16,v=id/t.TileSheet.SheetWidth*16;
if(u+16<=sheet.Width && v+16<=sheet.Height)for(int j=0;j<16;j++)
Buffer.BlockCopy(sheet.Bytes,4*((v+j)*sheet.Width+u),art,64*j,64);
else absent.Add(path+"#"+id);
}else absent.Add(path);
var stem=Path.GetFileName(path).Split('_')[0];
if(stem is "spring" or "summer" or "fall" or "winter"){
string alt(string name){
 if(sheets.TryGetValue(path.Replace(stem+"_",name+"_"),out var tex) && t.TileSheet.SheetWidth>0){
 int u=id%t.TileSheet.SheetWidth*16,v=id/t.TileSheet.SheetWidth*16;
 if(u+16<=tex.Width && v+16<=tex.Height){
 var bytes=new byte[1024];
 for(int j=0;j<16;j++)Buffer.BlockCopy(tex.Bytes,4*((v+j)*tex.Width+u),bytes,64*j,64);
 return Convert.ToBase64String(bytes);
 }}
 return "";
}
seasons[frames.Count]=new[]{"spring","summer","fall","winter"}.Select(alt).ToArray();
}
cols[frames.Count]=t.TileSheet.SheetWidth;lookup[(path,id)]=frames.Count;
frames.Add(new(path[5..],id,fam,role,Convert.ToBase64String(art),sprite.Kind.ToString()));
return frames.Count-1;
}
static void Site(string asset,xTile.Map map){
string n=asset[5..];
var regular=map.Layers.ToArray();
if(regular.Length==0)return;
int w=regular.Max(l=>l.LayerWidth),h=regular.Max(l=>l.LayerHeight);
var layers=new List<int[]>();var names=new List<string>();var anim=new List<int[]>();
foreach(var l in regular){
int[] grid=new int[w*h];names.Add(l.Id);layers.Add(grid);
for(int y=0;y<l.LayerHeight;y++)for(int x=0;x<l.LayerWidth;x++)
if(MapTerrain.FirstFrame(l.Tiles[x,y]) is {} t && t.TileIndex>=0){
grid[y*w+x]=FrameId(t);
if(l.Tiles[x,y] is AnimatedTile ani)anim.Add(new[]{layers.Count-1,y*w+x}.Concat(ani.TileFrames.Where(z=>z.TileIndex>=0).Select(z=>FrameId(z))).ToArray());
}
}
bool basalt=asset=="Maps/Mines/VolcanoTemplate";
bool underground=Underground(asset);
var (layout,built,flags)=Landscape(map,asset);
var roles=names.Select(_=>new byte[w*h]).ToArray();
if(built!=null)foreach(var (xx,yy,s) in built.Stamps()){int li=names.IndexOf(s.Layer);if(li>=0&&xx<w&&yy<h)roles[li][yy*w+xx]=(byte)s.Role;}
string route=underground?"Mine":layout==TerrainLayout.Legacy?"Separate":layout==TerrainLayout.Outdoor?"Mixed":"Core";
var c=underground?Caves(asset,map,basalt):null;

var area=built?.Landscape;
var datum=new int[w*h];
var floorLayer=new Dictionary<int,int>();

var surveyed=new List<int>();
var outTiles=new List<object>();
int reserved=0;
for(int p=0;p<w*h;p++){
int x=p%w,y=p/w;
var cell=area?.At(x,y)??default;
var src=area?.Source(x,y);
datum[p]=cell.Z;
if(src is { } floor && cell.Asset==null && floor.Source.Layer!="Back" && area!.Surface(x,y)!=null)
    floorLayer[p]=names.IndexOf(floor.Source.Layer);
int active=-1,nom=0,fit=0;
float offset=0;
string variant="";
int[]? mask=null;
bool special=flags!=null && Terrain.SiteOwned(flags[p]);
if(special){reserved++;surveyed.Add(p);}
if(c?.Mesh(x*16,y*16) is {} stone){
int which=-1;
foreach(string s in new[]{"Buildings","Front","AlwaysFront","Back"}){
int l=names.IndexOf(s);
if(l>=0 && frames[layers[l][p]] is {} f && f.i==stone.Index && f.r=="Mine"){which=l;break;}
}
if(which>=0){
active=which;fit=FromCells(stone.Cell);
var plain=stone.Stamp with {Tone=null};
var baseStone=new CaveSpriteMesh(plain,stone.Shape,stone.Course,false);
if(Enumerable.Range(0,16).Any(i=>baseStone.Cell(i,15)!=stone.Cell(i,15) && (baseStone.Cell(i,15).C!=stone.Cell(i,15).C || baseStone.Cell(i,15).D!=stone.Cell(i,15).D)))baseStone=new CaveSpriteMesh(plain,stone.Shape,stone.Course,true);
nom=FromCells(baseStone.Cell);variant=stone.Shape+" "+stone.Course;
}
}
if(c!=null)
{
    // CaveCourses can carry several overpainted fragments in a single
    // course. Export the matching layer's mounted grid, too.
    for(int l=0;l<names.Count;l++)
    {
        if(l==active || frames[layers[l][p]] is not {r:"Mine"} f ||
            c.Mesh(x*16,y*16,f.i) is not { } fragment || fragment.Index!=f.i)continue;
        int grid=FromCells(fragment.Cell);
        outTiles.Add(new object?[]{p,l,grid,grid,0,"Cave fragment",null,null});
    }
}
if(src is {} body && cell.Asset is {Barrier:true} tile){
int l=names.IndexOf(body.Source.Layer);
if(l>=0 && frames[layers[l][p]] is {} f && f.i==body.Source.Id && f.f==body.Source.Family){
active=l;offset=cell.Mount;
var cover=built!.BorderCover(p,body.Source);
if((cover.North|cover.East|cover.South|cover.West)!=0)mask=new int[]{cover.North,cover.East,cover.South,cover.West};
variant=area!.Layers(x,y)!=null?"Layers":!tile.Front?"Side":"Face";
if(variant is "Face" or "Return" or "Side"){
nom=FromCells(SpriteTile.Get(new(f.f,f.i)).Cell);fit=FromCells(cell.Cell);
}
}
}
if(active>=0)outTiles.Add(new object?[]{p,active,nom,fit,MathF.Round(offset*128)/128,variant,mask,cell.Asset==null?null:cell.Asset.Key.Family+"#"+cell.Asset.Key.Id});
}
bool interior=!underground && InteriorFrame.Applies(map,n);
Dictionary<string,List<int>>? roomRoles=null;
object[]? roomGroups=null;
if(interior)
{
    roomRoles=new();
    var (_,room)=InteriorFrame.Layout(map,n);
    int Placement(RoomPiece part)=>(names.IndexOf(part.Layer)*h+part.Y)*w+part.X;
    roomGroups=room.Pieces.Where(p=>p.Role=="Fixture" && p.Fixture!=null).GroupBy(p=>p.Fixture!.Value)
        .Select(g=>new {model=g.Key.Model.ToString(),x=g.Key.Left,y=g.Key.Top,
            keys=g.Select(Placement).Distinct().Order().ToArray()}).ToArray();
    foreach(var part in room.Pieces)
    {
        if(!roomRoles.TryGetValue(part.Role,out var cells))roomRoles[part.Role]=cells=new();
        cells.Add(Placement(part));
    }
}
records.Add(new{n,w,h,interior,roomRoles,roomGroups,names,anim,layers,roles,route,reserved,outTiles,surveyed,datum,floorLayer});
Console.WriteLine($"{n}\t{route}\t{w}x{h}\t{reserved}\t{outTiles.Count}");
}
static void Main(string[] args){
#if !IOS
if(args.Length==1 && args[0]=="--export-roles"){
    if(!File.Exists("atlas-roles.json") || !File.Exists("src/WorldResources.targets"))
        throw new InvalidOperationException("Run --export-roles from the Stardew PBR checkout root.");
    var sync=DesktopSync(Console.WriteLine,()=>{})??throw new InvalidOperationException("Pair the desktop Atlas first.");
    sync.ExportRoles("atlas-roles.json").GetAwaiter().GetResult();
    return;
}
#endif
bool serve=args.Length>1 && args[1]=="--serve";
index=JsonSerializer.Deserialize<Dictionary<string,Dictionary<string,int[]>>>(!serve && args.Length>1?File.ReadAllText(args[1]):"{}")!;
LoadMaps(Path.GetFullPath(args[0]));
if(serve){Serve(args.Length>2?int.Parse(args[2]):47831);return;}
foreach(var pair in maps)Site(pair.Key,pair.Value);
Console.WriteLine($"Maps: {maps.Count}, frames: {frames.Count}, grids: {meshes.Count}, unknown: {absent.Count}");
Console.WriteLine(string.Join(",",absent.Take(50)));
using var fileOut=File.Create("study.json");
JsonSerializer.Serialize(fileOut,new {records,frames,cols,seasons,meshes,assets=maps.Count,absent,version="connected-rocks",rise=SpriteTile.Rise});
}
internal static void LoadMaps(string root){
using var content=new ContentManager(new Services(),root);
foreach(var file in Directory.EnumerateFiles(Path.Combine(root,"Maps"),"*.xnb",SearchOption.AllDirectories)){
string name=Path.GetRelativePath(root,file)[..^4].Replace('\\','/');
if(Path.GetFileName(name).Contains('.'))continue;
if(Sheet.Inspect(file) is {} sheet)sheets.Add(name,sheet);
else maps.Add(name,content.Load<xTile.Map>(name));
}
}
sealed class Services:IServiceProvider{public object? GetService(Type t)=>null;}
}
