using StardewPBR;
using System.Numerics;

// Compare the emitted triangles with original native layers. A matching
// game/Atlas fingerprint alone cannot catch a shared ownership error.
internal static class RoomChecks
{
    static readonly HashSet<RoomKey> checkedSources=new();
    static readonly HashSet<(RoomKey,string)> isolated=new();
    internal static int TrimJoints,PanelSeats,TexturedTops,TexturedSides,ExtendedFloors,Thresholds;
    internal static int Sources=>checkedSources.Count;
    internal static int Views=>isolated.Count;

    // Include alternate animation frames and decoration choices absent
    // from the stock layouts. Compare each source once against the sheet.
    internal static int Catalog(Dictionary<string,Sheet> sheets)
    {
        var buffers=new HashSet<Facet[]>();
        int count=0;
        foreach(var asset in RoomSprite.All)
        {
            var key=asset.Key;
            if(asset.Faces.Length>0 && !buffers.Add(asset.Faces))
                throw new InvalidDataException($"{key} borrows another sprite's triangles");
            var art=sheets["Maps/"+key.Sheet];
            int u=key.Tile%key.Columns*16,v=key.Tile/key.Columns*16;
            bool painted=false;
            for(int j=0;j<16;j++)
            for(int i=0;i<16;i++)
            {
                byte alpha=art.Bytes[4*((v+j)*art.Width+u+i)+3];
                painted|=alpha!=0;
                if(asset.Upright.Hit(i,j,out _,out _)!=(alpha>=128))
                    throw new InvalidDataException($"{key} coverage mismatch at {i},{j}");
            }
            for(int i=0;i<16;i++)
            {
                int j=0;
                for(;j<16;j++)
                {
                    int k=4*((v+j)*art.Width+u+i);
                    if(art.Bytes[k+3]>=128 && !RoomBorder.Matte(key,art.Bytes[k],art.Bytes[k+1],art.Bytes[k+2]))break;
                }
                if(asset.Crown[i]!=j)throw new InvalidDataException($"{key} wrong painted edge in column {i}");
            }
            if(asset.Overlay!=(painted && asset.Faces.Length==0))
                throw new InvalidDataException($"{key} has inconsistent translucent paint");
            count++;
        }
        return count;
    }

    // Compare native ink at a joint to the occupied cells of the
    // published top triangles, including bends and short side returns.
    static void CheckTrim(Scene scene,Dictionary<string,Sheet> sheets)
    {
        var world=scene.Frame.World;
        var caps=new Dictionary<(int,int),(RoomKey Key,int Base,HashSet<(int X,int Y,int Z)> Top)>();
        var owners=new Dictionary<(int,int),RoomKey>();
        foreach(var (owner,part) in world.RoomParts)
        {
            if(part.Trim is not {Cutaway:false,GlassTile:<0} trim)continue;
            var key=part.Asset.Key;
            if(!owners.TryAdd((part.X,part.Y),key))
                throw new InvalidDataException($"Two trim owners at ({part.X},{part.Y}) {owners[(part.X,part.Y)]} and {key}");
            var draw=RoomDraw.Select(scene,part);
            var top=new HashSet<(int X,int Y,int Z)>();
            int level=(int)draw.Offset.Z;
            foreach(var f in draw.Faces)
            {
                if(f.Normal.Z<.9f)
                {
                    var p=draw.Offset+(f.A+f.B+f.C)/3;
                    if(scene.RoomPaint!.Sample(owner,p,f.Normal,level) is 0 or OrbitArt.UnpaintedBuilding)
                        throw new InvalidDataException($"Missing return material {key} ({part.X},{part.Y})");
                    TexturedSides++;
                    continue;
                }
                var a=f.A+draw.Offset;var b=f.B+draw.Offset;var c=f.C+draw.Offset;
                if(a.Z!=trim.Height+level || b.Z!=a.Z || c.Z!=a.Z)throw new InvalidDataException($"Unlevel trim {key}");
                var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
                for(int y=(int)lo.Y;y<hi.Y;y++)
                for(int x=(int)lo.X;x<hi.X;x++)
                {
                    var p=new Vector3(x+.5f,y+.5f,a.Z);
                    if(Vector3.Cross(b-a,p-a).Z>=0 && Vector3.Cross(c-b,p-b).Z>=0 &&
                       Vector3.Cross(a-c,p-c).Z>=0)top.Add((x,y,(int)a.Z));
                }
            }
            if(top.Count==0)throw new InvalidDataException($"No trim top {key}");
            foreach(var (x,y,z) in top)
            {
                var paint=scene.RoomPaint!.Top(owner,trim,x,y-z+trim.PaintShift,true);
                if(paint>>24<128 || paint==OrbitArt.UnpaintedBuilding)
                    throw new InvalidDataException($"Missing cap material {key} ({part.X},{part.Y}) at ({x},{y},{z})");
                TexturedTops++;
            }
            if(trim.Timber is not { } board)continue;
            caps[(part.X,part.Y)]=(key,level,top);
            // Validate every occupied and empty source cell against the
            // baked top, rather than checking only a shared bounding box.
            for(int y=board.Start;y<16;y++)
            for(int x=0;x<16;x++)
                if(top.Contains((16*part.X+x,16*part.Y+y+board.Offset+level,trim.Height+level))!=Ink(key,x,Math.Max(0,y)))
                    throw new InvalidDataException($"Timber footprint disagrees with {key} at ({x},{y})");
            if(!board.Panel)continue;
            foreach(var layer in new[]{"Back","Buildings"})
            {
                if(!world.RoomTiles.TryGetValue((part.X,part.Y+1,layer),out var panel) || !panel.Asset.Key.Paper)continue;
                if(!panel.Standing || panel.Course is not { } bearing || bearing.Bottom+level!=top.Max(t=>t.Y)+1 ||
                    bearing.Bottom-(part.Y+1)*16!=trim.PanelHeight)
                    throw new InvalidDataException($"Wall misses trim {key} ({part.X},{part.Y})");
                PanelSeats++;
            }
        }
        bool Ink(RoomKey k,int x,int y)
        {
            int bend=RoomPerimeter.Bevel(k.Tile);
            if(k.Sheet=="towninterior" && bend!=0 &&
                y+(bend<0?x:15-x)>=15)return false;
            var art=sheets["Maps/"+k.Sheet];
            int p=((16*(k.Tile/k.Columns)+y)*art.Width+16*(k.Tile%k.Columns)+x)*4;
            return art.Bytes[p+3]>=128 && RoomBorder.TimberInk(k,x,y,art.Bytes[p],art.Bytes[p+1],art.Bytes[p+2]);
        }
        var cutaways=world.RoomTiles.Values.Where(p=>p.Trim is {Cutaway:true}).Select(p=>(p.X,p.Y)).ToHashSet();
        foreach(var ((x,y),a) in caps)
        {
            void Check(int dx,int dy)
            {
                int row=y+dy;
                // A cutaway represents art behind the rear wall. The
                // first real side piece must touch the rear elbow itself.
                while(dy==1 && cutaways.Contains((x,row)))row++;
                if(!caps.TryGetValue((x+dx,row),out var b))return;
                if(!Enumerable.Range(0,16).Any(i=>Ink(a.Key,dx==1?15:i,dy==1?15:i) &&
                    Ink(b.Key,dx==1?0:i,dy==1?0:i)))return;
                // On a stair the two top planes change level at the
                // same edge. Require a shared footprint and solid
                // vertical overlap at that join.
                int step=b.Base-a.Base;
                bool landing=step==-RoomLanding.Rise && dy==1 &&
                    RoomBorder.Find(a.Key)?.Joint is RoomBorder.Joint.ExitLeft or RoomBorder.Joint.ExitRight;
                if(step!=0 && !landing || !a.Top.Any(p=>p.Z>b.Base && p.Z+step>a.Base &&
                    b.Top.Contains((p.X+dx,p.Y+dy,p.Z+step))))
                    throw new InvalidDataException($"Broken trim at ({x},{y}) {a.Key} level {a.Base} to {b.Key} level {b.Base}");
                TrimJoints++;
            }
            Check(1,0);Check(0,1);
        }
    }

    internal static int Panels,Backings,LayeredPixels,Ledges;
    // Test whichever triangle wins depth, including rooms without a
    // registered rim. Compare against native draw order independently.
    static void CheckPaint(Scene scene)
    {
        var world=scene.Frame.World;
        int Order(string layer)=>layer.StartsWith("AlwaysFront")?3:layer.StartsWith("Front")?2:
            layer.StartsWith("Buildings")?1:0;
        var walls=world.RoomParts.Where(p=>p.Value.Standing && p.Value.Course!=null && !p.Value.Asset.Glazed);
        foreach(var stack in walls.GroupBy(p=>(p.Value.X,p.Value.Y,p.Value.Course!.Value.Bottom)))
        {
            if(stack.Count()<2)continue;
            var ids=stack.OrderBy(p=>p.Value.Backing==null).ThenBy(p=>Order(p.Value.Layer))
                .ThenBy(p=>p.Value.Layer,StringComparer.Ordinal).Select(p=>p.Key).ToArray();
            var tile=world.Paint[ids[0]];
            for(int y=tile.Y-16;y<tile.Y;y++)
            for(int x=tile.Left;x<tile.Left+16;x++)
            {
                uint expected=0;
                foreach(int id in ids)
                    if(world.Paint[id].Pixel(x,y) is uint ink && ink!=0)expected=ink;
                if(expected==0)continue;
                foreach(int id in ids)
                    if(OrbitArt.Sample(scene,id,null,x,y)!=expected)
                        throw new InvalidDataException($"Incorrect layered wall color at ({x},{y}) on {world.RoomParts[id].Asset.Key}");
                LayeredPixels++;
            }
        }
    }

    // Inspect the published instances independently of the solver. A
    // trim joint can be perfect while a single cabinet stamp cut a
    // full tile out of the wall behind it.
    internal static void CheckPanels(Scene scene,bool fragment)
    {
        var world=scene.Frame.World;
        var walls=world.RoomParts.Where(e=>e.Value.Standing).ToLookup(e=>(e.Value.X,e.Value.Y));
        foreach(var (owner,part) in world.RoomParts)
        {
            if(part.Trim is not {Timber:{Panel:true}} trim)continue;
            float level=scene.Support(scene.Proxies[owner]);
            int seat=(part.Y+1)*16+trim.PanelHeight;
            if(trim.CapDepth<16)
            {
                var draw=RoomDraw.Select(scene,part);
                var face=draw.Faces.Where(f=>f.Normal.Y>.95f && f.A.Y+draw.Offset.Y==seat+level &&
                    f.B.Y+draw.Offset.Y==seat+level && f.C.Y+draw.Offset.Y==seat+level).ToArray();
                float area=face.Sum(f=>Vector3.Cross(f.B-f.A,f.C-f.A).Length()*.5f);
                if(area!=16*(16-trim.CapDepth) || face.Any(f=>Math.Min(f.A.Z,Math.Min(f.B.Z,f.C.Z))<trim.PanelHeight))
                    throw new InvalidDataException($"Split header {part.Asset.Key} misses its upright at {seat}");
            }
            for(int y=part.Y+1;y*16<seat;y++)
            {
                if(fragment && !world.RoomTiles.Keys.Any(k=>k.X==part.X && k.Y==y))continue;
                int rows=Math.Min(16,seat-y*16);
                var covered=new bool[rows*16];
                foreach(var (id,panel) in walls[(part.X,y)])
                {
                    var p=scene.Proxies[id];
                    var offset=WorldPrimitives.Placement(p,p.Lift+scene.Support(p));
                    var mesh=p.Mesh!;
                    if(mesh.WorldFaces!=panel.Asset.Upright.WorldFaces ||
                        mesh.WorldFaces.Any(f=>f.A.Y+offset.Y!=seat+level || f.B.Y+offset.Y!=seat+level || f.C.Y+offset.Y!=seat+level))continue;
                    if(panel.Backing!=null)Backings++;
                    var ink=world.Paint[id];
                    for(int j=0;j<rows;j++)
                    for(int x=0;x<16;x++)
                        if(mesh.Hit(x,j,out _,out _) && ink.Pixel(ink.Left+x,ink.Y-16+j)>>24>=128)
                            covered[16*j+x]=true;
                }
                if(covered.Contains(false))
                    throw new InvalidDataException($"Opening of {covered.Count(c=>!c)} px behind ({part.X},{y}) under {part.Asset.Key} at {seat}");
                Panels++;
            }
        }
    }

    // Some native maps stop Back at the foot of the wall, leaving
    // only the lower panel in Buildings. Check the emitted geometry
    // against the native gap rather than trusting its assigned role.
    static void CheckLedges(Scene scene)
    {
        var tiles=scene.Frame.World.RoomTiles;
        foreach(var ((x,y,layer),toe) in tiles)
        {
            if(layer!="Buildings" || !toe.Asset.Full || toe.Fixture!=null || toe.Trim!=null ||
                tiles.ContainsKey((x,y,"Back")) ||
                !tiles.TryGetValue((x,y-1,"Back"),out var wall) || wall.Course?.Bottom!=16*y ||
                !tiles.TryGetValue((x,y-1,layer),out var lip) || lip.Fixture!=null || lip.Trim!=null)continue;
            var a=lip.Asset;
            if(a.Full || a.Glazed || a.Inset!=0 || toe.Asset.Key!=(a.Key with {Tile=a.Key.Tile+a.Key.Columns}))continue;
            int rows=0;
            for(int v=15;v>=0 && a.Upright.Hit(0,v,out _,out _);v--)rows++;
            if(rows==0 || rows==16 || Enumerable.Range(0,256).Any(i=>
                a.Upright.Hit(i%16,i/16,out _,out _)!=(i/16>=16-rows)))continue;
            bool Meets(RoomPiece p,int at,int z)
            {
                var draw=RoomDraw.Select(scene,p);
                var vertices=draw.Faces.SelectMany(f=>new[]{f.A,f.B,f.C}).Select(v=>v+draw.Offset);
                return vertices.Any(v=>v.Y==16*y+at && v.Z==z);
            }
            if(lip.Fold==null || toe.Fold==null ||
                !Meets(lip,0,rows) || !Meets(lip,rows,rows) ||
                !Meets(toe,rows,rows) || !Meets(toe,16,0))
                throw new InvalidDataException($"Lower panel does not reach floor at ({x},{y})");
            Ledges++;
        }
    }

    internal static int Fitted,FixturePixels;
    internal static int LayeredObjects,LayeredInk;

    // A wrong sheet can have exactly the right alpha. Composite each
    // named member directly from the installed art, including pixels
    // later hidden by another object in the gameplay camera.
    static void CheckLayers(Scene scene,Dictionary<string,Sheet> sheets)
    {
        var world=scene.Frame.World;
        foreach(var (site,id) in world.RoomFixtures)
        {
            if(Builder.Room(site.Model)?.Layers is not { } layers)continue;
            var art=world.Paint[id];
            var expected=new uint[art.Width*art.Height];
            foreach(var member in layers)
            {
                var key=member.Source;
                var source=sheets["Maps/"+key.Sheet];
                if(!world.RoomTiles.Values.Any(p=>p.Fixture==site && p.Asset.Key==key &&
                    p.X==site.Left/16+member.X && p.Y==site.Top/16+member.Y))
                    throw new InvalidDataException($"{site} missing layer {key}");
                for(int y=0;y<16;y++)
                for(int x=0;x<16;x++)
                {
                    int u=16*(key.Tile%key.Columns)+x,v=16*(key.Tile/key.Columns)+y;
                    uint ink=BitConverter.ToUInt32(source.Bytes,4*(v*source.Width+u));
                    bool floorInk=Builder.Room(site.Model)?.FloorMark?.Invoke(v,ink)==true;
                    if(member.Underlay is int floor)
                    {
                        int ground=4*((16*(floor/key.Columns)+y)*source.Width+16*(floor%key.Columns)+x);
                        int n=(site.Top+member.Y*16+y)*scene.W+site.Left+member.X*16+x;
                        if(scene.Frame.Underlay?[n]!=(floorInk?ink:BitConverter.ToUInt32(source.Bytes,ground)))
                            throw new InvalidDataException($"{site} missing floor beneath {key} at {x},{y}");
                    }
                    if(!floorInk && ink>>24>=128)expected[(member.Y*16+y)*art.Width+member.X*16+x]=ink;
                }
            }
            for(int i=0;i<expected.Length;i++)
            {
                int x=i%art.Width,y=i/art.Width;
                if(art.Pixel(art.Left+x,art.Y-art.Height+y)!=expected[i])
                    throw new InvalidDataException($"{site} wrong source ink at {x},{y}");
                if(expected[i]!=0)LayeredInk++;
            }
            LayeredObjects++;
        }
    }

    static void CheckFixtures(Scene scene)
    {
        var world=scene.Frame.World;
        for(int owner=2;owner<scene.Proxies.Length;owner++)
        {
            var p=scene.Proxies[owner];
            var s=p.Art;
            if(!FarmKitchen.Model(s.Design) && !Builder.SharedFitting(s.Design))continue;
            var mesh=p.Mesh!;
            var paint=world.Paint[owner];
            int extra=0,missing=0;
            for(int j=0;j<s.Height;j++)
            for(int i=0;i<s.Width;i++)
            {
                bool ink=paint.Pixel(s.X+i,s.Y+j)!=0;
                bool hit=mesh.Hit(i,j,out _,out _);
                if(hit && !ink)extra++;
                if(!hit && ink)missing++;
                if(ink)FixturePixels++;
            }
            float wall=world.RoomParts.Where(e=>e.Value.Course!=null &&
                e.Value.X*16>=s.X && e.Value.X*16<s.X+s.Width && e.Value.Y*16==s.Y)
                .Select(e=>e.Value.Course!.Value.Bottom+scene.TerrainSupport(scene.Proxies[e.Key])).DefaultIfEmpty(0).Max();
            float back=p.Front+scene.Support(p)+p.Lift+mesh.WorldFaces.Min(f=>Math.Min(f.A.Y,Math.Min(f.B.Y,f.C.Y)));
            if(extra!=0 || missing!=0)
                throw new InvalidDataException($"{s.Design} at {s.X},{s.Y} has {extra} stray and {missing} missing source contacts");
            if(Builder.Room(s.Design)?.Mounted==true && wall==0)
                throw new InvalidDataException($"{s.Design} at {s.X},{s.Y} has no bearing");
            if(wall!=0 && (back<wall || (s.Depth>0 && s.Depth==p.Depth || Builder.Room(s.Design)?.Mounted==true) && back!=wall))
                throw new InvalidDataException($"{s.Design} at {s.X},{s.Y} has back {back}, expected wall {wall}");
            Fitted++;
        }
    }

    internal static (int placements,int distinct,int empty,int overlays,int floors,int joins,int seams) Check(
        xTile.Map map,Scene scene,WorldMesh mesh,Dictionary<string,Sheet> sheets,byte[] layers)
    {
        CheckPaint(scene);
        CheckTrim(scene,sheets);
        CheckLedges(scene);
        CheckFixtures(scene);
        CheckLayers(scene,sheets);
        var frame=scene.Frame;
        foreach(var ((x,y),source) in frame.World.RoomFloorExtensions)
        {
            var key=source.Key;
            var sheet=sheets["Maps/"+key.Sheet];
            int u=16*(key.Tile%key.Columns),v=16*(key.Tile/key.Columns);
            bool floor=mesh.Ground.Any(q=>q.N==Vector3.UnitZ && q.A.Z==0 &&
                q.A.X==16*x && q.A.Y==16*y && q.C.X==16*x+16 && q.C.Y==16*y+16);
            if(!floor)throw new InvalidDataException($"Missing floor behind partition ({x},{y})");
            for(int j=0;j<16;j++)
            for(int i=0;i<16;i++)
            {
                int p=(16*y+j)*frame.Width+16*x+i;
                if(frame.World.OrbitMatte?[p]!=false ||
                    frame.Underlay?[p]!=BitConverter.ToUInt32(sheet.Bytes,4*((v+j)*sheet.Width+u+i)))
                    throw new InvalidDataException($"Non-floor paint behind partition ({x},{y})");
            }
            ExtendedFloors++;
        }
        var pieces=frame.World.RoomTiles;
        var folds=pieces.Values.Where(t=>t.Fold!=null).Select(t=>(t.X,t.Y,t.Asset.Key)).Distinct()
            .ToDictionary(t=>(t.X,t.Y,t.Key.Sheet),t=>t.Key);
        int total=0,empty=0,overlays=0,floors=0,joins=0,seams=0;
        var panels=new Dictionary<(int X,int Y),RoomDraw>();
        var floorQuads=mesh.Ground.Where(p=>p.N==Vector3.UnitZ && p.A.Z==0 && p.B.Z==0 &&
            p.C.Z==0 && p.D.Z==0).Select(p=>(p.A,p.B,p.C,p.D)).ToHashSet();
        var keys=new HashSet<RoomKey>();
        for(int l=0;l<map.Layers.Count;l++)
        {
            var layer=map.Layers[l];
            string name=layer.Id;
            if(!name.StartsWith("Back") && !name.StartsWith("Buildings") && !TerrainSpriteMap.Foreground(name))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                if(MapTerrain.FirstFrame(layer.Tiles[x,y]) is not { } tile || tile.TileIndex<0)continue;
                total++;
                var a=tile.TileSheet;
                var key=new RoomKey(IndoorWall.AtlasKey(a.ImageSource),a.SheetWidth,tile.TileIndex);
                void Fail(string error)=>throw new InvalidDataException($"{key} {name} ({x},{y}) {error}");
                if(!pieces.TryGetValue((x,y,name),out var piece) || piece.Asset!=RoomSprite.Get(key))Fail("wrong source");
                keys.Add(key);
                var asset=piece.Asset;
                var art=sheets[Sheet.Key(a.ImageSource)];
                int u=key.Tile%key.Columns*16,v=key.Tile/key.Columns*16;
                int Alpha(int col,int row)=>art.Bytes[4*((v+row)*art.Width+u+col)+3];
                checkedSources.Add(key);
                if(asset.Faces.Length==0)
                {
                    if(asset.Overlay)overlays++;else empty++;
                    if(piece.Standing || piece.Trim!=null)Fail("transparent solid");
                    continue;
                }
                var draw=RoomDraw.Select(scene,piece);
                if(draw.Faces.Length==0)Fail("missing triangles");
                if(piece.Edge is { } threshold)
                {
                    int end=y*16+threshold.Rows;
                    if(draw.Faces!=piece.Floor || draw.Faces.Length!=2 ||
                        !mesh.Ground.Any(q=>q.A==new Vector3(x*16,y*16,0) && q.C==new Vector3(x*16+16,end,0)))
                        Fail("recessed sill lost its floor");
                    for(int j=0;j<threshold.Rows;j++)
                    for(int i=0;i<16;i++)
                    {
                        int p=(16*y+j)*frame.Width+x*16+i;
                        if(frame.World.OrbitMatte?[p]!=false ||
                            frame.Underlay?[p]!=BitConverter.ToUInt32(art.Bytes,4*((v+j)*art.Width+u+i)))
                            Fail("missing floor paint at recessed sill");
                    }
                    Thresholds++;
                }
                if(piece.Role=="Fixture" && (draw.Owner<2 || draw.Faces!=scene.Proxies[draw.Owner].Mesh?.WorldFaces))
                    Fail("detached fixture member");
                var surface=piece.Standing && piece.Fixture!=null?RoomDraw.Select(scene,piece with {Fixture=null}):draw;
                if(piece.Fold is { } fold)
                {
                    if(surface.Faces!=fold.Solid.WorldFaces || surface.Faces.Any(f=>Math.Abs(f.Normal.Y)>.001f &&
                       Math.Abs(f.Normal.Z)>.001f))Fail("sloping wall in a folded drawing");
                    for(int j=0;j<16;j++)
                    for(int i=0;i<16;i++)
                    {
                        int p=4*((v+j)*art.Width+u+i);
                        // A black border can be artwork. Work back to
                        // the first painted row of the assembled panel.
                        int Top(int dx)
                        {
                            int col=x*16+i+dx;
                            if(col<0)return int.MaxValue;
                            int first=int.MaxValue;
                            for(int row=y;row>=0;row--)
                            {
                                if(!folds.TryGetValue((col/16,row,key.Sheet),out var src))
                                {
                                    // A window can span an entire tile. Carry the
                                    // outline across a fully open source only when
                                    // its row and column continue this very drawing.
                                    var next=key with {Tile=key.Tile+(row-y)*key.Columns+col/16-x};
                                    if(pieces.TryGetValue((col/16,row,name),out var pane) &&
                                        pane.Asset.Key==next && pane.Asset.Faces.Length==0)continue;
                                    break;
                                }
                                int ink=RoomSprite.Get(src).Crown[col%16];
                                if(ink<16)first=row*16+ink;
                            }
                            // A dip crossing a 16-pixel seam may
                            // continue for only a few more pixels.
                            if(first==int.MaxValue && folds.TryGetValue((col/16,y+1,key.Sheet),out var below))
                                first=(y+1)*16+RoomSprite.Get(below).Crown[col%16];
                            return first;
                        }
                        int roof=Top(0);
                        if(roof>y*16+j)
                        {
                            int joined=Math.Max(Top(-1),Top(1));
                            if(joined<int.MaxValue && roof-joined>=8)roof=joined;
                        }
                        bool drawn=art.Bytes[p+3]>=128 && roof<=y*16+j;
                        if(drawn && piece.Fixture!=null &&
                            scene.Frame.World.Paint[surface.Owner].Pixel(x*16+i,y*16+j)>>24<128)
                            Fail($"missing backing behind fixture ({i},{j})");
                        if(fold.Solid.Hit(i,j,out _,out _)!=drawn)
                            Fail($"fold contour mismatch ({i},{j}) expected {drawn}");
                    }
                }
                else if(piece.Standing && (surface.Faces!=asset.Upright.WorldFaces ||
                    surface.Faces.Any(f=>f.Normal!=Vector3.UnitY)))Fail("nonvertical wall");
                if(isolated.Add((key,piece.Role)))
                {
                    var (center,diameter)=draw.Bounds();
                    // A one-pixel diagonal tip can belong to a board
                    // several tiles tall. Sample at least twice per texel.
                    int size=Math.Max(48,2*(int)Math.Ceiling(1.4f*diameter));
                    var camera=new Survey(scene.W,scene.H,new(24,35),false,new uint[size*size],
                        lens:new OrbitLens(size,size,center,new(size/2,size/2),size*.75f/diameter),
                        mesh:mesh,paint:false,calibration:Reconstruction.Game)
                        {OnlyRoomSprite=draw,PickOwners=new int[size*size]};
                    camera.Draw(scene);
                    int hits=0;
                    for(int i=0;i<size*size;i++)
                    {
                        if(camera.SurfaceAt(i%size,i/size)==null)continue;
                        hits++;
                        if(camera.PickOwners[i]!=draw.Owner)Fail("foreign geometry in solo view");
                    }
                    if(hits==0)Fail("empty solo view");
                }
                if(key.Planks && name=="Back" && piece.Trim==null)
                {
                    int left=16*x,top=16*y;
                    if(draw.Faces!=asset.Floor || scene.Terrain!.Height(top*scene.W+left)!=0)
                        Fail("inclined decking");
                    if(key.DockEdge && top>0 && scene.Terrain!.Tile(left,top-1).Water)
                    {
                        int level=scene.Terrain.WaterLevel(left,top-1);
                        if(!mesh.Ground.Any(q=>q.N==-Vector3.UnitY && q.A==new Vector3(left+16,top,0) &&
                            q.C==new Vector3(left,top,level)))Fail("open end above water");
                        if(!mesh.Ground.Any(q=>q.UnderDeck && q.A==new Vector3(left,top+level,level) &&
                            q.C==new Vector3(left+16,top,level)))Fail("water misses deck");
                    }
                }
                if(key.PanelFoot && name=="Buildings" && !piece.Standing)Fail("wooden foot is flat");
                if(!(key.Paper || key.PanelFoot) || !piece.Standing)continue;
                // Check physical edge positions after placement, across
                // wallpaper layers and at the common floor contact.
                if(piece.Course is { } course && draw.Offset.Y-asset.Inset!=course.Bottom)
                    Fail("wall moved off its course");
                panels.TryAdd((x,y),draw);
                if(!key.Skirt)continue;
                if(!pieces.TryGetValue((x,y,"Back"),out var floor) || !floor.Asset.Key.Flooring)continue;
                int edge=16;
                while(edge>0 && Enumerable.Range(0,16).All(i=>Alpha(i,edge-1)<128))edge--;
                if(draw.Offset.Y-asset.Inset!=y*16+edge || draw.Offset.Z!=0)Fail("foot misses the floor");
                bool exposed=false;
                for(int j=edge;j<16;j++)
                for(int i=0;i<16;i++)
                {
                    int n=(y*16+j)*scene.W+x*16+i;
                    if(layers[n]==0 || map.Layers[layers[n]-1].Id!="Back")continue;
                    if(!scene.Ground[n] || frame.World.OrbitMatte?[n]==true || scene.Height[n]!=0 ||
                        scene.SurfaceNormal[n]!=Vector3.UnitZ)Fail($"floor wraps up wall at {i},{j}");
                    exposed=true;
                    floors++;
                }
                if(exposed)
                {
                    var below=RoomDraw.Select(scene,floor);
                    var at=below.Offset;
                    for(int i=0;i<below.Faces.Length;i+=2)
                    {
                        var f=below.Faces[i];
                        if(!floorQuads.Contains((at+f.A,at+f.B,at+f.C,at+below.Faces[i+1].B)))
                            Fail($"missing published floor {floor.Asset.Key}");
                    }
                }
                joins++;
            }
        }
        if(total!=pieces.Count)throw new InvalidDataException("Unexpected interior placements");
        // Inspect the final edge vertices. Neighboring stamps on the
        // same course must meet even when they come from different layers.
        foreach(var ((x,y),a) in panels)
        {
            void Join(int dx,int dy)
            {
                if(!panels.TryGetValue((x+dx,y+dy),out var b) ||
                    a.Piece.Course!.Value.Bottom!=b.Piece.Course!.Value.Bottom) return;
                var edge=(dx!=0?x+1:y+1)*16;
                HashSet<Vector3> Ends(RoomDraw d)
                {
                    var hits=new HashSet<Vector3>();
                    void Add(Vector3 v)
                    {
                        v+=d.Offset;
                        if((dx!=0?v.X:v.Y-v.Z)==edge)hits.Add(v);
                    }
                    foreach(var f in d.Faces){Add(f.A);Add(f.B);Add(f.C);}
                    return hits;
                }
                var first=Ends(a);
                if(first.Count<2 || !first.SetEquals(Ends(b)))
                    throw new InvalidDataException($"Open seam {a.Piece.Asset.Key} ({x},{y}) to {b.Piece.Asset.Key} ({x+dx},{y+dy})");
                seams++;
            }
            Join(1,0);Join(0,1);
        }
        return (total,keys.Count,empty,overlays,floors,joins,seams);
    }
}
