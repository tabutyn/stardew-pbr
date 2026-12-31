using System.Numerics;
using Microsoft.Xna.Framework.Content;
using StardewPBR;
using xTile.Tiles;

// No game launch, saves or graphics device. Enumerate the installed base
// maps, including variants with no recognized cliff sprite family.
if(args.Length==0 || !Directory.Exists(Path.Combine(args[0],"Maps")))
{
    Console.Error.WriteLine("Supply the Stardew Content folder, optionally followed by map names.");
    return 2;
}
bool fingerprint=args.Contains("--fingerprint");
args=args.Where(a=>a!="--fingerprint").ToArray();
var root=Path.GetFullPath(args[0]);
using var content=new ContentManager(new Services(),root);
var sheets=new Dictionary<string,Sheet>(StringComparer.OrdinalIgnoreCase);
var maps=new SortedSet<string>(StringComparer.Ordinal);
foreach(var file in Directory.EnumerateFiles(Path.Combine(root,"Maps"),"*.xnb",SearchOption.AllDirectories))
{
    if(Path.GetFileNameWithoutExtension(file).Contains('.'))continue;
    string key=Path.GetRelativePath(root,file)[..^4].Replace('\\','/');
    if(Sheet.Inspect(file) is { } sheet)sheets[key]=sheet;
    else if(args.Length==1 || args.Contains(key[5..]))maps.Add(key);
}
int failed=0;
Console.WriteLine("Map\tInputs\tPixels\tFaces\tFlights\tWater\tSources"+(fingerprint?"\tGeometry":""));
foreach(string path in maps)
{
    try { Audit(path,content.Load<xTile.Map>(path)); }
    catch(Exception ex){failed++;Console.Error.WriteLine($"{path} {ex}");}
}
Console.Error.WriteLine($"Checked {maps.Count} layouts, {failed} failures");
return failed==0 && maps.Count>0?0:1;

void Audit(string path,xTile.Map map)
{
    string name=path[5..];
    int width=map.DisplayWidth/64,height=map.DisplayHeight/64;
    var back=map.GetLayer("Back");
    var objects=map.GetLayer("Buildings");
    bool farm=name=="Farm" || name.StartsWith("Farm_");
    bool outdoor=map.TileSheets.Any(t=>ShoreCatalog.Family(t.ImageSource)=="outdoorsTileSheet");
    bool forest=name=="Forest" && objects!=null && objects.LayerWidth*16==ForestLines.Size &&
        objects.LayerHeight*16==ForestLines.Size && ForestLines.Matches((x,y)=>MapTerrain.Stone(objects.Tiles[x,y]));
    var layout=Capture.LayoutFor(map,name=="Town",forest,name=="Farm",name=="Backwoods",outdoor,out bool standard);
    var source=new TerrainSpriteMap.Builder(width,height,layout);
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
            string family=ShoreCatalog.Family(atlas.ImageSource);
            if(family=="outdoorsTileSheet" && cols!=25 || family=="outdoorsTileSheet2" && cols!=16)family=atlas.ImageSource;
            var role=TerrainSprite.Classify(name,family,cols,id,x,y,n);
            if(!ids.ContainsKey(atlas))ids[atlas]=ids.Count;
            int u=n%cols*16,v=n/cols*16;
            sheets.TryGetValue(atlas.ImageSource,out var art);
            uint Pixel(int a,int b)=>BitConverter.ToUInt32(art!.Bytes,4*((v+b)*art.Width+u+a));
            bool stamp=layout!=TerrainLayout.Legacy && (id=="Back" || draw is not AnimatedTile && TerrainSpriteMap.Foreground(id)) ||
                role!=TerrainRole.Ground || TidalArt.NeedsInk(name,false,family,n);
            source.Add(x,y,new(family,id,n,role),ids[atlas],draw is AnimatedTile,
                stamp && art!=null && u+16<=art.Width && v+16<=art.Height?Pixel:null);
        }
    }
    var sprites=source.Finish();
    bool Has(Tile? tile,string property)=>tile!=null &&
        (tile.Properties.ContainsKey(property) || tile.TileIndexProperties.ContainsKey(property));
    bool Water(int x,int y)=>back!=null && (uint)x<back.LayerWidth && (uint)y<back.LayerHeight && Has(back.Tiles[x,y],"Water");
    bool Clear(Microsoft.Xna.Framework.Vector2 p)=>objects==null || (uint)p.X>=objects.LayerWidth ||
        (uint)p.Y>=objects.LayerHeight || objects.Tiles[(int)p.X,(int)p.Y] is not { } tile || Has(tile,"Passable");
    string site=name switch {"Island_N"=>"IslandNorth","Island_S"=>"IslandSouth","Island_W"=>"IslandWest",_=>farm?"Farm":name};
    var input=new MapTerrain.Source(map,site,site,path,Water,Clear,null,false,farm,name=="Farm_Mining",
        name=="Island_N",name=="Island_S",name=="Island_W",name.StartsWith("Mines/Volcano"));
    int w=width*16,h=height*16;
    var tiles=MapTerrain.ReadSprites(input,w,h,0,0,null,out bool fixedTerraces,name=="Mountain",sprites);
    var owners=new int[w*h];
    for(int i=0;i<owners.Length;i++)if(tiles[i/w/16*width+i%w/16].Water)owners[i]=1;
    var frame=new Frame(w,h,new byte[w*h*3],owners,new[]{new Sprite(Kind.Ground,0,0,w,h),
        new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:new(0,0,w,h))
    {
        TerrainSprites=sprites,FixedTerraces=fixedTerraces,Reconstruction=Reconstruction.Game,
        NativeFarmCourses=standard,Profiles=new SpriteProfiles(w,h),
        TerraceRise=name=="Farm_Mining"?WalkLevels.HilltopRise:WalkLevels.Rise
    };
    frame.World.ForestBluffs=forest;
    var terrain=new Terrain(frame,tiles);
    if(!terrain.Published)throw new InvalidDataException("Skipped world construction");
    if(name=="Railroad")
    {
        // Use the native layers, including assignments from earlier and later
        // passes. A mathematically correct section alone does not prove it won.
        int mark=581*w+233;
        if(!terrain.GradedCourse(mark) || terrain.SourceAt(mark)!=SurfaceInput.Landmark ||
            terrain.ContributorAt(mark)!=nameof(RailBluff.SurveyRailroad))
            throw new InvalidDataException("A different surface owns the Railroad review point.");
        for(int x=202;x<=314;x++)
        for(int y=522;y<=581;y++)
        {
            int i=y*w+x;
            float slope=terrain.Height(i)-terrain.Height(i+w);
            if(Math.Abs(slope-1/1.09f)>.0001f)
                throw new InvalidDataException($"Nonplanar Railroad face at {x},{y} (drop {slope})");
        }
        for(int y=688;y<720;y++)
        for(int x=96;x<w;x++)
            if(terrain.Height(y*w+x)!=0)
                throw new InvalidDataException($"Raised rail at {x},{y}");
    }
    // Stable, ordered bitwise fingerprint of the published terrain. Exclude
    // contributor names so moving a rule cannot hide an actual shape change.
    ulong digest=14695981039346656037UL;
    void Mix(float value)=>digest=unchecked((digest^BitConverter.SingleToUInt32Bits(value))*1099511628211UL);
    var sources=new HashSet<SurfaceInput>();
    int faces=0,stairs=0;
    for(int i=0;i<owners.Length;i++)
    {
        if(!float.IsFinite(terrain.Height(i)))throw new InvalidDataException($"Height at {i%w},{i/w}");
        if((terrain.HasCorners(i) || terrain.Traced(i) || terrain.IsRamp(i)) &&
            string.IsNullOrEmpty(terrain.ContributorAt(i)))
            throw new InvalidDataException($"Unattributed surface at {i%w},{i/w}");
        sources.Add(terrain.SourceAt(i));
        if(fingerprint)
        {
            Mix(terrain.Height(i));Mix(terrain.Bed(i));Mix((int)terrain.SourceAt(i));
            Mix((terrain.IsFace(i)?1:0)|(terrain.IsRamp(i)?2:0)|(terrain.OpenWater(i)?4:0)|
                (terrain.Traced(i)?8:0)|(terrain.HasCorners(i)?16:0));
            if(terrain.HasCorners(i))
            {
                var cell=terrain.Corners(i);
                Mix(cell.A);Mix(cell.B);Mix(cell.C);Mix(cell.D);
            }
            if(terrain.IsFace(i))
            {
                var normal=terrain.FaceNormal(i);
                Mix(normal.X);Mix(normal.Y);Mix(normal.Z);
            }
        }
        if(terrain.IsRamp(i))stairs++;
        if(!terrain.IsFace(i))continue;
        faces++;
        if(!float.IsFinite(terrain.FaceNormal(i).LengthSquared()))throw new InvalidDataException($"Normal at {i%w},{i/w}");
    }
    Console.WriteLine($"{path}\t{layout}\t{owners.Length}\t{faces}\t{stairs}\t{terrain.WaterPixels.Count}\t{string.Join(',',sources.OrderBy(x=>x))}"+(fingerprint?$"\t{digest:x16}":""));
}
sealed class Services:IServiceProvider {public object? GetService(Type t)=>null;}
