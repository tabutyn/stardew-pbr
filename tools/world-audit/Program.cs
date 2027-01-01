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
// Test role transitions without reading or modifying the player's choices.
const string rolePrefix="--role=";
var choices=new Dictionary<string,string>();
foreach(string arg in args.Skip(1).Where(a=>a.StartsWith(rolePrefix,StringComparison.Ordinal)))
{
    int split=arg.LastIndexOf('=');
    if(split<=rolePrefix.Length || !choices.TryAdd(arg[rolePrefix.Length..split],arg[(split+1)..]))
    {
        Console.Error.WriteLine("Use --role=family#id=Wall once per ID.");
        return 2;
    }
}
Dictionary<SpriteKey,TerrainRole> assignments;
try { assignments=SpriteAssignments.Bind(choices); }
catch(InvalidDataException error){ Console.Error.WriteLine(error.Message);return 2; }
args=args.Where(a=>!a.StartsWith(rolePrefix,StringComparison.Ordinal)).ToArray();
bool surfaces=args.Contains("--surfaces");
bool identity=args.Contains("--identity");
bool architecture=args.Contains("--architecture");
bool bake=args.Length==3 && args[1]=="--bake-interiors";
bool fit=args.Contains("--room-fit");
bool interiors=fit || args.Contains("--interiors");
int rooms=0;
bool fingerprint=args.Contains("--fingerprint");
bool contacts=args.Contains("--contacts");
bool joins=args.Contains("--joins");
bool claims=args.Contains("--claims");
bool overlap=args.Contains("--overlap");
bool crossings=args.Contains("--crossings");
args=args.Where(a=>a is not ("--room-fit" or "--surfaces" or "--joins" or "--interiors" or "--fingerprint" or "--claims" or "--overlap" or "--contacts" or "--architecture" or "--identity" or "--crossings")).ToArray();
var root=Path.GetFullPath(args[0]);
using var content=new ContentManager(new Services(),root);
var sheets=new Dictionary<string,Sheet>(StringComparer.OrdinalIgnoreCase);
var maps=new SortedSet<string>(StringComparer.Ordinal);
foreach(var file in Directory.EnumerateFiles(Path.Combine(root,"Maps"),"*.xnb",SearchOption.AllDirectories))
{
    if(Path.GetFileNameWithoutExtension(file).Contains('.'))continue;
    string key=Sheet.Key(Path.GetRelativePath(root,file)[..^4]);
    if(Sheet.Inspect(file) is { } sheet)sheets[key]=sheet;
    else if(bake || args.Length==1 || args.Contains(key[5..]))maps.Add(key);
}
if(bake)
{
    RoomBake.Write(args[2],maps.Select(path=>(path,room:content.Load<xTile.Map>(path)))
        .Where(p=>InteriorFrame.Applies(p.room,p.path[5..])).Select(p=>p.room),sheets);
    return 0;
}
if(interiors)Console.Error.WriteLine($"Validated {RoomChecks.Catalog(sheets)} baked room sprites against source alpha");
int failed=0;
Console.WriteLine(interiors?Interiors.Header:"Map\tInputs\tPixels\tFaces\tFlights\tWater\tSources"+(fingerprint?"\tGeometry":""));
foreach(string path in maps)
{
    try { Audit(path,content.Load<xTile.Map>(path)); }
    catch(Exception ex){failed++;Console.Error.WriteLine($"{path} {ex}");}
}
if(interiors)Console.Error.WriteLine($"Checked {RoomChecks.TrimJoints} timber joints, {RoomChecks.PanelSeats} panel seats, {RoomChecks.LayeredPixels} layered wall pixels, {RoomChecks.TexturedTops} textured cap pixels, {RoomChecks.TexturedSides} textured return triangles, {RoomChecks.ExtendedFloors} partition floor tiles, {RoomChecks.Thresholds} exposed floor strips");
if(interiors)Console.Error.WriteLine($"Checked {RoomChecks.Panels} wall tiles including {RoomChecks.Backings} backing instances and {RoomChecks.Ledges} lower ledges");
if(interiors)Console.Error.WriteLine($"Checked {FixtureChecks.Rigid} rigid silhouettes including {FixtureChecks.Shifted} shifted for clearance");
if(interiors)Console.Error.WriteLine($"Checked {FixtureChecks.Inspected} fixture placements, {FixtureChecks.Pixels} source pixels including {FixtureChecks.Underpaint} floor pixels, {FixtureChecks.WallHits} wall intersections and {FixtureChecks.FixtureHits} fixture intersections");
if(interiors)Console.Error.WriteLine($"Checked {RoomChecks.Fitted} connected fixtures and {RoomChecks.FixturePixels} painted contacts");
if(interiors)Console.Error.WriteLine($"Checked {RoomChecks.LayeredInk} source colors on {RoomChecks.LayeredObjects} layered fixtures");
if(interiors)Console.Error.WriteLine($"Checked {RoomChecks.Sources} distinct source sprites and {RoomChecks.Views} isolated views");
failed+=FixtureChecks.WallHits+FixtureChecks.FixtureHits;
Console.Error.WriteLine($"Checked {maps.Count} layouts, "+(interiors?$"{rooms} interior inputs, ":"")+$"{failed} failures");
return failed==0 && maps.Count>0 && (!interiors || rooms>0)?0:1;

void Audit(string path,xTile.Map map)
{
    string name=path[5..];
    if(interiors && !InteriorFrame.Applies(map,name))return;
    int width=map.DisplayWidth/64,height=map.DisplayHeight/64;
    var back=map.GetLayer("Back");
    var objects=map.GetLayer("Buildings");
    bool farm=name=="Farm" || name.StartsWith("Farm_");
    bool outdoor=map.TileSheets.Any(t=>ShoreCatalog.Family(t.ImageSource)=="outdoorsTileSheet");
    bool forest=name=="Forest" && objects!=null && objects.LayerWidth*16==ForestLines.Size &&
        objects.LayerHeight*16==ForestLines.Size && ForestLines.Matches((x,y)=>MapTerrain.Stone(objects.Tiles[x,y]));
    var layout=MapTerrain.LayoutFor(map,name=="Town",forest,outdoor);
    var source=new TerrainSpriteMap.Builder(width,height,layout,assignments);
    bool layered=layout!=TerrainLayout.Legacy || MapTerrain.HasReviewedSheet(map,assignments);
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
            sheets.TryGetValue(image,out var art);
            uint Pixel(int a,int b)=>BitConverter.ToUInt32(art!.Bytes,4*((v+b)*art.Width+u+a));
            bool hasBack=back!=null && x<back.LayerWidth && y<back.LayerHeight && back.Tiles[x,y]!=null;
            bool stamp=layered && TerrainSpriteMap.NeedsInk(id,draw is AnimatedTile,hasBack) ||
                SurfaceArt.Ink(family,n) || role!=TerrainRole.Ground || TidalArt.NeedsInk(name,false,family,n);
            source.Add(x,y,new(family,id,n,role){Water=MapTerrain.WetBack(id,draw)},ids[atlas],draw is AnimatedTile,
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
    var input=new MapTerrain.Source(map,site,site,path,Water,Clear,farm,name=="Farm_Mining",
        name=="Island_N",name=="Island_S",name.StartsWith("Mines/Volcano"));
    int w=width*16,h=height*16;
    if(interiors)
    {
        var tiles=MapTerrain.ReadSprites(input,w,h,0,0,null,out bool terraces,false,sprites);
        var owners=new int[w*h];
        for(int i=0;i<owners.Length;i++)if(tiles[i/w/16*width+i%w/16].Water)owners[i]=1;
        var frame=new Frame(w,h,new byte[w*h*3],owners,new[]{new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:new(0,0,w,h))
        {
            TerrainSprites=sprites,FixedTerraces=terraces,Reconstruction=Reconstruction.Game,Profiles=new SpriteProfiles(w,h)
        };
        rooms++;
        Interiors.Audit(name,map,frame,sheets,fit);
        return;
    }
    Terrain Build(MapWindow area,Action<FlightDecision>? trace,bool anonymous=false)
    {
        int w=area.Width,h=area.Height;
        var siteInput=anonymous?input with {Name="Unknown",NameOrUniqueName="Unknown",Asset="Maps/Unknown",
            FarmType=input.Standard?0:input.Riverland?1:input.BeachFarm?6:null}:input;
        var tiles=MapTerrain.ReadSprites(siteInput,w,h,area.X/16,area.Y/16,null,out bool fixedTerraces,name=="Mountain",sprites);
        var owners=new int[w*h];
        for(int i=0;i<owners.Length;i++)if(tiles[i/w/16*(w/16)+i%w/16].Water)owners[i]=1;
        var frame=new Frame(w,h,new byte[w*h*3],owners,new[]{new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:area)
        {
            TerrainSprites=sprites,PlumbBanks=siteInput.Standard,FixedTerraces=fixedTerraces,Reconstruction=Reconstruction.Game,
            Profiles=new SpriteProfiles(w,h),
            TerraceRise=name=="Farm_Mining"?WalkLevels.HilltopRise:WalkLevels.Rise
        };
        frame.World.ForestBluffs=!anonymous && forest;
        ShoreInput.Read(siteInput,frame,sheets);
        return new Terrain(frame,tiles,trace);
    }
    // Keep the comparable geometry TSV on stdout. Decisions go to stderr.
    var disputed=overlap?new HashSet<int>():null;
    void Report(FlightDecision d)
    {
        disputed?.Add(d.Index);
        if(claims)Console.Error.WriteLine(
        $"{path}\t{d.Index%w}\t{d.Index/w}\t{d.Kept}\t{d.Winner} outranks {d.Loser}\t{d.Rejected}");
    }
    var terrain=Build(new(0,0,w,h),claims || overlap?Report:null);
    if(disputed is {Count:>0})
    {
        int checkedPixels=0;
        int halfX=w/32*16,halfY=h/32*16;
        foreach(int top in new[]{0,halfY})
        foreach(int left in new[]{0,halfX})
        {
            int right=left==0?halfX:w,bottom=top==0?halfY:h;
            int x0=Math.Max(0,left-128),y0=Math.Max(0,top-128);
            int cw=Math.Min(w,right+128)-x0,ch=Math.Min(h,bottom+128)-y0;
            var crop=Build(new(x0,y0,cw,ch),null);
            foreach(int index in disputed)
            {
                int x=index%w,y=index/w;
                if(x<left || x>=right || y<top || y>=bottom)continue;
                int j=(y-y0)*cw+x-x0;
                if(terrain.Height(index)!=crop.Height(j) || terrain.IsRamp(index)!=crop.IsRamp(j) ||
                    terrain.IsFace(index)!=crop.IsFace(j) || terrain.SourceAt(index)!=crop.SourceAt(j) ||
                    terrain.HasCorners(index)!=crop.HasCorners(j) ||
                    terrain.HasCorners(index) && !terrain.Corners(index).Equals(crop.Corners(j)))
                    throw new InvalidDataException($"Crop disagreement at {x},{y} ({terrain.Height(index)} vs {crop.Height(j)})");
                checkedPixels++;
            }
        }
        if(checkedPixels!=disputed.Count)throw new InvalidDataException("Missed claims in crop comparison");
        Console.Error.WriteLine($"{path} matched {checkedPixels} contested pixels in overlapping windows");
    }
    if(!terrain.Published)throw new InvalidDataException("Skipped world construction");
    InstanceAudit.Check(path,terrain,sprites,w,contacts);
    SourceAudit.Check(path,terrain,sprites,contacts);
    if(surfaces)
    {
        var findings=terrain.Surfaces(sprites).ToArray();
        Console.Error.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{path,
            surfaces=findings.GroupBy(f=>f.issue).ToDictionary(g=>g.Key,g=>g.Count()),findings}));
    }
    if(identity)
    {
        bool unchanged=ArchitectureAudit.Identity(path,w,h,terrain,Build(new(0,0,w,h),null,true));
        if(!unchanged && (name is "Farm_Combat" or "Farm_Foraging" or "Farm_Ranching"))
            throw new InvalidDataException($"Farm ground depends on a named layout in {path}");
    }
    if(joins)ArchitectureAudit.Joins(path,terrain,w);
    if(crossings)ArchitectureAudit.Crossings(path,w,h,terrain,area=>Build(area,null));
    if(architecture)ArchitectureAudit.Check(path,w,h,sprites,terrain,area=>Build(area,null));
    if(name is "Farm_Island" or "Farm_Fishing")
    {
        // The same opaque cap sits over a water tile on two different maps.
        // Check the exposed water directly against the native atlas alpha.
        int left=(name=="Farm_Island"?26:31)*16;
        for(int y=48;y<64;y++)
        for(int x=left;x<left+16;x++)
            if(sprites.Pixel("Front",x,y) is not uint ink || terrain.OpenWater(y*w+x)!=(ink>>24<128))
                throw new InvalidDataException($"Water disagrees with the painted cap at {x},{y}");
    }
    if(name=="Farm")
    {
        if(sprites.Tile(73,63,"Back")!=587 || terrain.Landscape!.At(73,63).Asset!=null)
            throw new InvalidDataException("A covered ground tile acquired an invented cliff at 73,63");
        CheckCrop(new(72*16,62*16,3*16,3*16));
        // The top-left return wraps across Front and Buildings. Back
        // is visible through its mask, even on an otherwise level field.
        var farmLand=terrain.Landscape!;
        var turn=farmLand.At(1,6);
        var corner=terrain.Instances.Where(d=>d.Offset.X==16 && d.Offset.Y-d.Offset.Z==96).ToArray();
        // Flat ground may be coalesced into larger quads.
        static int Coverage(Terrain.TileInstance d)
        {
            int covered=0;
            foreach(var panel in d.Part.Panels)
                covered+=(int)MathF.Round((panel.B.X-panel.A.X)*
                    ((panel.D.Y-panel.D.Z)-(panel.A.Y-panel.A.Z)));
            return covered;
        }
        if(corner.Length!=2 || !corner.Any(d=>d.Source?.Source is {Layer:"Front",Id:438} && d.Part.Panels.Length==141) ||
            !corner.Any(d=>d.Source?.Source is {Layer:"Back",Id:175} && Coverage(d)==115) ||
            SpriteLandscape.HorizontalGap(farmLand.At(0,6),turn)!=0 ||
            Enumerable.Range(6,3).Any(y=>SpriteLandscape.VerticalGap(farmLand.At(1,y),farmLand.At(1,y+1))!=0))
            throw new InvalidDataException("Lost Farm crest, backing or connected edge at 1,6");
        for(int u=0;u<16;u++)
        {
            for(int row=7;row<=9;row++)Join(16+u,row*16);
            int i=(96+u)*w+16;
            if(terrain.GroundEdge(i-1,16,96+u,.5f)!=terrain.GroundEdge(i,16,96+u,-.5f))
                throw new InvalidDataException($"Open west edge of Farm crest at row {u}");
        }
        CheckCrop(new(16,96,16,16));
        // The north exit has two opposing walls with a two-tile lane
        // between them. Test the assembled contacts and final published
        // heights, including the marked grass at source pixel (678,7).
        const int left=38*16,cropWidth=12*16;
        var crop=Build(new(left,0,cropWidth,8*16),null);
        void Expect(int x,int y,int height)
        {
            float socket=terrain.Landscape!.Socket(x,y).Center;
            float full=terrain.Height(y*w+x),local=crop.Height(y*cropWidth+x-left);
            if(socket!=height || full!=height || local!=height)
                throw new InvalidDataException($"North exit at {x},{y} expected {height}, got {socket}/{full}/{local}");
        }
        foreach(int tx in new[]{39,42})
        {
            // The two full-width, mirrored cap sockets must meet before
            // either layer is cut to expose a dirt pixel.
            var land=terrain.Landscape!;
            float gap=SpriteLandscape.VerticalGap(land.At(tx,2),land.At(tx,3));
            if(gap!=0)throw new InvalidDataException($"North return at {tx},2 misses cap by {gap}");
        }
        for(int y=0;y<3*16;y++)
        {
            Expect(632,y,SpriteTile.Rise);
            Expect(678,y,SpriteTile.Rise);
            for(int x=40*16;x<42*16;x++)Expect(x,y,0);
            for(int x=43*16;x<(y<32?49:47)*16;x++)Expect(x,y,SpriteTile.Rise);
        }
    }
    // Exercise the published geometry, including the protected crop, with
    // a neutral location ID. No expected contributor or survey is required.
    void CheckCrop(MapWindow area)
    {
        var crop=Build(area,null,true);
        for(int y=0;y<area.Height;y++)
        for(int x=0;x<area.Width;x++)
        {
            int column=x+area.X,row=y+area.Y;
            int a=row*w+column,b=y*area.Width+x;
            if(terrain.Tile(column,row).TrackSupport==TrackBeds.Track &&
                (crop.FloorAt(b)!=terrain.FloorAt(a) || crop.UnderCliffLip(b,8)!=terrain.UnderCliffLip(a,8)))
                throw new InvalidDataException($"Clipped tunnel support disagrees at {column},{row}");
            if(crop.Height(b)!=terrain.Height(a) || crop.IsFace(b)!=terrain.IsFace(a) ||
                crop.Support(x,y+1)!=terrain.Support(column,row+1))
                throw new InvalidDataException($"Anonymous crop disagrees at {column},{row}");
        }
    }
    void Join(int x,int y)
    {
        int i=y*w+x;
        for(int u=0;u<=1;u++)
        {
            var upper=terrain.GroundEdge(i-w,x+u,y-1,u-.5f).Bottom;
            var lower=terrain.GroundEdge(i,x+u,y,u-.5f).Top;
            if(Vector3.DistanceSquared(upper,lower)>1e-6f)
                throw new InvalidDataException($"Mismatched sockets at {x+u},{y} ({upper.Z} vs {lower.Z})");
        }
    }
    if(name=="Island_N")
    {
        // Between two turns, the end column and the side meet along
        // the full four-tile course. Check the final surface after cuts.
        const int x=65*16;
        for(int y=53*16;y<57*16;y++)
        {
            int i=y*w+x;
            if(terrain.GroundEdge(i-1,x,y,.5f)!=terrain.GroundEdge(i,x,y,-.5f))
                throw new InvalidDataException($"Separated course at {x},{y}");
        }
    }
    if(choices.Count==0 && name is ("Railroad" or "Forest"))
    {
        var land=terrain.Landscape!;
        foreach(var (_,high,low) in land.LandingPorts())
        foreach(var port in new[]{high,low})
            if(port.Gap(land)>.01f || ArchitectureAudit.Gap(terrain,w,port,out _)>.01f)
                throw new InvalidDataException($"Detached landing at {port.X},{port.Y}");
        if(terrain.DrySteps().Any())throw new InvalidDataException("Open dry terrain edge");
        if(name=="Railroad")
        {
            // The side rim and the returning rim border the same level clearing.
            for(int y=47*16;y<58*16;y++)
                if(terrain.Height(y*w+8)!=104 || y<57*16 && terrain.Height(y*w+24)!=0)
                    throw new InvalidDataException($"Broken rim or field at row {y}");
            if(terrain.Height(60*16*w+8*16+8)!=104)
                throw new InvalidDataException("Disconnected return after the bend");
        }
    }
    if(name=="Railroad")
    {
        // Check the original pin against the actual asset, including the
        // colored relief. An arbitrary constant slope cannot pass this test.
        var bodies=terrain.PublishedRocks().Where(p=>p.Layer.Source is
            {Family:"outdoorsTileSheet",Id:518}).ToArray();
        if(bodies.Length==0 || bodies.Any(p=>p.Draw==null))
            throw new InvalidDataException("An exposed #518 was omitted");
        if(bodies.Any(p=>p.Draw!.Value.Asset is not {Front:true} wall || wall.Top<=wall.Bottom))
            throw new InvalidDataException("A #518 placement has no physical wall rise");
        var tile=bodies.Single(p=>p.X==1 && p.Y==42 && p.Layer.Source.Layer=="AlwaysFront");
        var draw=tile.Draw!.Value;
        if(draw.Asset.Key!=new SpriteKey("outdoorsTileSheet",518) || draw.Part.Panels.Length!=256 ||
            draw.Asset.Top-draw.Asset.Bottom!=16f)
            throw new InvalidDataException("The selected wall was replaced or flattened");
        for(int j=0;j<16;j++)
        {
            Join(16+j,672);Join(16+j,688);
            foreach(int x in new[]{16,32})
            {
                int y=672+j,i=y*w+x;
                if(terrain.GroundEdge(i-1,x,y,.5f)!=terrain.GroundEdge(i,x,y,-.5f))
                    throw new InvalidDataException($"Disconnected wall at {x},{y}");
            }
        }
        CheckCrop(new(16,672,16,16));
        int originals=bodies.Count(p=>p.Draw!.Value.Asset.Key==draw.Asset.Key);
        if(contacts)Console.Error.WriteLine($"{path} #518 published {bodies.Length}, {originals} original, west wall verified");
        int pin=581*w+233;
        if(!terrain.IsFace(pin) || !terrain.Instanced(233,581))
            throw new InvalidDataException("No published rock at the west cliff pin");
        if(!sprites.Tracks.Contains(69,43))throw new InvalidDataException("Missing paired rails");
        for(int y=688;y<720;y++)
        for(int x=96;x<w;x++)
            if(terrain.Support(x,y+1)!=0 || (terrain.Landscape!.At(x/16,y/16).Asset?.Barrier!=true && terrain.Height(y*w+x)!=0))
                throw new InvalidDataException($"Raised rail at {x},{y}");
        foreach(int left in new[]{0,69*16})
        {
            for(int x=left;x<left+16;x++)
            for(int row=left==0?32:40;row<=48;row++)Join(x,row*16);
            CheckCrop(new(left,42*16,16,7*16));
        }
        int middle=44*16*w+69*16+8;
        if(terrain.Height(middle)<=0 || terrain.BlocksFloor(middle,8) || !terrain.UnderCliffLip(middle,8))
            throw new InvalidDataException($"Missing rail clearance under the return ({terrain.Height(middle)}, {terrain.FloorAt(middle)})");
    }
    if(name is "Forest" or "Forest-IceFestival" or "Forest-IceFestival2")
    {
        for(int x=27*16;x<36*16;x++)
        {
            float drop=terrain.GroundEdge(1600*w+x,x,1600,-.5f).Top.Z-
                terrain.GroundEdge(1727*w+x,x,1727,-.5f).Bottom.Z;
            if(drop!=DoubleCourse.Drop)throw new InvalidDataException($"Double course lost its landings at {x} ({drop})");
            for(int row=100;row<=108;row++)Join(x,row*16);
        }
        CheckCrop(new(448,1552,64,192));
    }
    // Stable, ordered bitwise fingerprint of the published terrain. Exclude
    // contributor names so moving a rule cannot hide an actual shape change.
    ulong digest=14695981039346656037UL;
    void Mix(float value)=>digest=unchecked((digest^BitConverter.SingleToUInt32Bits(value))*1099511628211UL);
    var sources=new HashSet<SurfaceInput>();
    int faces=0,stairs=0;
    for(int i=0;i<w*h;i++)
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
    Console.WriteLine($"{path}\t{layout}\t{w*h}\t{faces}\t{stairs}\t{terrain.WaterPixels.Count}\t{string.Join(',',sources.OrderBy(x=>x))}"+(fingerprint?$"\t{digest:x16}":""));
}
sealed class Services:IServiceProvider {public object? GetService(Type t)=>null;}
