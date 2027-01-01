using Microsoft.Xna.Framework;
using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

// Assemble a room from the complete post-renovation layout before clipping.
// The game also supplies its current DecoratableLocation wallpaper areas.
internal sealed partial class InteriorBuilder
{
    readonly record struct Cell(string Sheet,int Tile,int Columns,bool Cap=false);
    readonly Dictionary<(int X,int Y),List<RoomPiece>> pieces=new();
    readonly Dictionary<(int X,int Y),int> feet=new();
    readonly Dictionary<(int X,int Y),List<Cell>> borderTiles=new();
    readonly Dictionary<(int X,int Y),IndoorWall.Trim> borders=new();
    readonly HashSet<(int X,int Y)> floor=new();
    readonly Dictionary<(int X,int Y),bool[]> exterior=new();
    internal IEnumerable<RoomPiece> Pieces=>pieces.Values.SelectMany(list=>list);
    internal RoomPerimeter? Perimeter {get;}
    // Measure across the whole map before a capture can crop an upper course.
    internal int WallRise=>Math.Max(borders.Values.Select(t=>t.Height).DefaultIfEmpty().Max(),
        wallSpans.Select(w=>w.Bottom-w.Top).DefaultIfEmpty().Max());
    readonly IndoorWall.Span[] wallSpans=Array.Empty<IndoorWall.Span>();
    readonly Dictionary<(int X,int Y),IndoorWall.Span> mounts=new();

    internal readonly record struct PaperCell(int X,int Y,int Z);
    internal InteriorBuilder(xTile.Map map,MapBuildings sites,
        Dictionary<string,PaperCell[]>? wallpaper=null,bool infer=true,IReadOnlyDictionary<string,string>? choices=null,WorldGeometry? authoring=null)
    {
        bool greenhouse=sites.GlassRoom;
        var groups=wallpaper??new();
        var sheets=map.TileSheets;
        // A shed has a dummy and a live reference to the same atlas.
        // Match every reference by its source and cell grid.
        var animal=sheets.Where(s=>s.SheetWidth==AnimalRoomArt.Columns && AnimalRoomArt.Sheet(s.ImageSource)).ToHashSet();
        var town=sheets.Where(s=>s.SheetWidth==32 && IndoorWall.TrimSheet(s.ImageSource)).ToHashSet();
        var back=map.GetLayer("Back");
        var front=map.GetLayer("Front");
        var buildings=map.GetLayer("Buildings");
        if(back==null || back.LayerWidth==0 || back.LayerHeight==0)return;
        int width=back.LayerWidth,height=back.LayerHeight;
        var atlas=animal.Count>0?animal:town;
        var paperSheets=sheets.Where(s=>IndoorWall.AtlasKey(s.ImageSource)=="walls_and_floors").ToHashSet();
        var homeSheets=sheets.Where(s=>s.SheetWidth==12 && IndoorWall.AtlasKey(s.ImageSource)=="farmhouse_tiles").ToHashSet();
        var jointSheets=sheets.Where(s=>IndoorWall.AtlasKey(s.ImageSource) is "farmhouse_tiles" or "towninterior_2")
            .ToDictionary(s=>s,s=>IndoorWall.AtlasKey(s.ImageSource));
        int Index(MapLayer? layer,int x,int y)
        {
            if(layer==null || (uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                layer.Tiles[x,y] is not { } t)return -1;
            if(atlas.Contains(t.TileSheet))return t.TileIndex;
            if(atlas==town && jointSheets.TryGetValue(t.TileSheet,out var sheet))
                return RoomPerimeter.TimberJoint(new(sheet,t.TileSheet.SheetWidth,t.TileIndex));
            return -1;
        }
        // Higher Front layers can carry a header or sill over plants
        // and cupboards. Keep the actual source layer for selection.
        var foreground=map.Layers.Where(l=>TerrainSpriteMap.Foreground(l.Id))
            .OrderByDescending(l=>l.Id.StartsWith("AlwaysFront")).ThenByDescending(l=>l.Id,StringComparer.Ordinal).ToArray();
        var rimPaint=foreground.Concat(new[]{buildings,back}).ToArray();
        int Rim(int x,int y)
        {
            if(atlas==town)
                foreach(var layer in foreground)
                {
                    int id=Index(layer,x,y);
                    if(RoomPerimeter.TimberTile(id))return id;
                }
            return Index(front,x,y);
        }
        int Lower(int x,int y)
        {
            int id=Index(buildings,x,y);
            // The island farmhouse includes one header on Back alone.
            return id<0 && atlas==town && Index(back,x,y)==2?2:id;
        }
        var layers=new[]{buildings,back};
        bool Panel(int x,int y)=>buildings!=null && (uint)x<buildings.LayerWidth && (uint)y<buildings.LayerHeight &&
            buildings.Tiles[x,y] is { } t && homeSheets.Contains(t.TileSheet) &&
            new RoomKey("farmhouse_tiles",12,t.TileIndex).PanelFoot;
        bool UnderTimber(int x,int y)=>town.Count>0 && animal.Count==0 &&
            Rim(x,y) is 9 or 10 or 11 or 64 or 68 or 193 or 194 or 2152 or 2153;
        bool Paper(int x,int y)
        {
            if(UnderTimber(x,y))return false;
            if(Panel(x,y))return true;
            foreach(var layer in layers)
                if(layer!=null && (uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight && layer.Tiles[x,y] is { } tile &&
                    tile.TileIndex<336 && paperSheets.Contains(tile.TileSheet))return true;
            return false;
        }
        // Timber interiors use repeated headers above three rows of
        // wallpaper. The stacked art or registered course locates the tiles.
        bool timber=paperSheets.Count==0 && town.Count>0 && !greenhouse;
        bool Header(int x,int y)=>Rim(x,y) is 2 or 10 or 2121 || Lower(x,y) is 2 or 10 or 2121;
        bool Course(int x,int y)
        {
            if(!Header(x,y) || y+3>=height)return false;
            int mid=Lower(x,y+2),foot=Lower(x,y+3),top=Index(back,x,y+1);
            return mid>0 && foot==mid+32 || top>0 && Index(back,x,y+2)==top+32 && foot>0;
        }
        bool conventional=timber && Enumerable.Range(0,height).Any(y=>
            Enumerable.Range(0,width).Any(x=>Course(x,y) && (Course(x+1,y) || Course(x-1,y)) ||
                Rim(x,y) is 1 or 3 && RoomPerimeter.Bevel(Rim(x,y+1))!=0 &&
                Header(x+(Rim(x,y)==1?1:-1),y)));
        bool timberRim=false;
        if(!greenhouse && (animal.Count>0 || paperSheets.Count>0 || Index(front,0,0)==2131 || conventional))
        {
            var family=animal.Count>0?RoomPerimeter.Family.Animal:Index(front,0,0)==2131
                ?RoomPerimeter.Family.Stone:RoomPerimeter.Family.Timber;
            timberRim=family==RoomPerimeter.Family.Timber;
            Perimeter=RoomPerimeter.Read(family,width,height,Rim,Lower,Paper,conventional);
        }
        RoomKey? Source(MapLayer? layer,int x,int y)
        {
            if(layer==null || (uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                layer.Tiles[x,y] is not { } tile)return null;
            return new(IndoorWall.AtlasKey(tile.TileSheet.ImageSource),tile.TileSheet.SheetWidth,tile.TileIndex);
        }
        RoomKey? Edge(int x,int y)
        {
            foreach(var layer in rimPaint)
                if(Source(layer,x,y) is { } key && (layer!=back || RoomBorder.Embedded(key)) &&
                    RoomBorder.Find(key)!=null)return key;
            return null;
        }
        bool shaped=!greenhouse && Perimeter==null;
        if(shaped)Perimeter=RoomBorder.Read(width,height,Edge,MapTerrain.Landing(map));
        // Wallpaper can be split across Back and Buildings. A native set has
        // three successive sheet rows, with the third over the floor.
        // The live decoratable areas take precedence after renovations.
        if(groups.Count==0 && paperSheets.Count!=0)
        {
            var inferred=new List<PaperCell>();
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
                if(Paper(x,y))inferred.Add(new(x,y,0));
            for(int i=0;i<inferred.Count;i++)
            {
                var cell=inferred[i];
                int depth=0;
                while(depth<2 && cell.Y>depth && Paper(cell.X,cell.Y-depth-1))depth++;
                inferred[i]=cell with { Z=depth };
            }
            groups.Add("paper",inferred.ToArray());
        }
        // Renovation metadata can end above a fixed wooden panel because
        // only its upper two courses accept replacement wallpaper.
        if(homeSheets.Count>0)
        {
            var registered=groups.Values.SelectMany(g=>g).Select(t=>(t.X,t.Y)).ToHashSet();
            foreach(var (name,tiles) in groups.ToArray())
            {
                var extra=tiles.Where(t=>t.Z==1 && Panel(t.X,t.Y+1) && registered.Add((t.X,t.Y+1)))
                    .Select(t=>new PaperCell(t.X,t.Y+1,2)).ToArray();
                if(extra.Length>0)groups[name]=tiles.Concat(extra).ToArray();
            }
        }
        // The full course and its rim share the same physical height.
        // Keep the native tile rows intact for identifying the layer stack.
        int inset=0;
        foreach(var group in groups.Values)
        foreach(var t in group)
        foreach(var layer in layers)
        {
            if(layer==null || (uint)t.X>=layer.LayerWidth || (uint)t.Y>=layer.LayerHeight ||
                layer.Tiles[t.X,t.Y] is not { } tile)continue;
            var key=new RoomKey(IndoorWall.AtlasKey(tile.TileSheet.ImageSource),tile.TileSheet.SheetWidth,tile.TileIndex);
            if(key.Skirt)inset=Math.Max(inset,RoomSprite.Find(key)?.Inset??0);
        }
        if(timberRim)
            Perimeter?.SeatTimber(inset,Paper);
        var columns=new List<IndoorWall.Column>();
        foreach(var (name,tiles) in groups)
        {
            foreach(var col in tiles.GroupBy(t=>(t.X,Top:t.Y-t.Z)))
            {
                int bottom=col.Max(t=>t.Y)+1;
                if(col.Key.X<0 || col.Key.Top<0 || bottom<=col.Key.Top)continue;
                columns.Add(new(name,col.Key.X,col.Key.Top,bottom));
            }
        }
        sites.RegisterFurnishings(map,Perimeter);
        if(authoring!=null)sites.ClaimPatterns(authoring);
        MapBuildings.Site? Owner(Tile? tile,int x,int y)
        {
            if(tile==null || tile.TileIndex<0)return null;
            var sheet=tile.TileSheet;
            return sites.Match(sheet.ImageSource,x,y,16*x,16*y,
                16*(tile.TileIndex%sheet.SheetWidth),16*(tile.TileIndex/sheet.SheetWidth),16,16);
        }
        static bool Has(Tile? t,string key)=>t!=null &&
            (t.Properties.ContainsKey(key) || t.TileIndexProperties.ContainsKey(key));
        if(infer && buildings!=null && paperSheets.Count==0 && columns.Count==0 &&
            Perimeter?.Faces.Count is not >0 && !greenhouse)
        {
            var layout=new IndoorWall.Stamp[width,height];
            // A room mural may occupy a subrectangle of a larger atlas.
            // Follow its sheet stride, ending at the first repeated or
            // missing row. Exit padding below the rear is independent.
            var origin=back.Tiles[0,0];
            int muralRows=height;
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                var floorTile=back.Tiles[x,y];
                if(y<muralRows && (origin==null || floorTile?.TileSheet!=origin.TileSheet ||
                    origin.TileIndex%origin.TileSheet.SheetWidth+width>origin.TileSheet.SheetWidth ||
                    floorTile.TileIndex!=origin.TileIndex+y*origin.TileSheet.SheetWidth+x))muralRows=y;
                var block=x<buildings.LayerWidth && y<buildings.LayerHeight?buildings.Tiles[x,y]:null;
                // Only unclaimed collision stamps can establish a course.
                // A registered shelf can sit against a real wall, but the
                // shelf itself supplies no evidence of a wall at its toe.
                bool folded=Source(buildings,x,y) is { } upright && sites.InDrawing(x,y,upright) ||
                    Source(back,x,y) is { } panel && sites.InDrawing(x,y,panel);
                layout[x,y]=folded || Owner(block,x,y)!=null || Owner(floorTile,x,y)!=null ||
                    Has(block,"Passable") || Has(block,"Action") || Has(floorTile,"TouchAction")?IndoorWall.Stamp.Opening:
                    Perimeter?.Caps.ContainsKey((x,y))==true || IndoorWall.TrimTile(Index(front,x,y))?IndoorWall.Stamp.Trim:
                    block!=null?IndoorWall.Stamp.Block:Has(floorTile,"Water")?IndoorWall.Stamp.Water:
                    floorTile!=null?IndoorWall.Stamp.Floor:IndoorWall.Stamp.Empty;
            }
            columns.AddRange(IndoorWall.RearCourses(layout,muralRows));
        }
        var spans=IndoorWall.Join(columns);
        wallSpans=spans.Values.Distinct().ToArray();
        if(Perimeter!=null)
            foreach(var ((x,y),span) in Perimeter.Faces)Register(x,y,span);
        foreach(var (name,tiles) in groups)
        foreach(var tile in tiles)
            if(!UnderTimber(tile.X,tile.Y) && !mounts.ContainsKey((tile.X,tile.Y)) && spans.TryGetValue((name,tile.X,tile.Y-tile.Z),out var wall))
                Register(tile.X,tile.Y,wall);
        if(groups.Count==0)
            foreach(var column in columns)
                for(int y=column.Top;y<column.Bottom;y++)
                    Register(column.X,y,spans[(column.Room,column.X,column.Top)]);
        void Register(int x,int y,IndoorWall.Span span)
        {
            int foot=span.Bottom;
            int bottom=foot/16-1;
            if(Perimeter!=null && Perimeter.Caps.TryGetValue((x,span.Top/16-1),out var support) &&
                support.Trim is {Timber:{Panel:true}} cap && cap.PanelHeight<=span.Bottom-span.Top)
                foot=span.Top+cap.PanelHeight;
            else if((uint)bottom<height && (uint)x<width && Paper(x,bottom))
            {
                foreach(var row in layers)
                {
                    if(row==null || x>=row.LayerWidth || bottom>=row.LayerHeight ||
                        row.Tiles[x,bottom] is not { } toe)continue;
                    var key=new RoomKey(IndoorWall.AtlasKey(toe.TileSheet.ImageSource),toe.TileSheet.SheetWidth,toe.TileIndex);
                    if(key.Skirt)foot=Math.Min(foot,span.Bottom-(RoomSprite.Find(key)?.Inset??0));
                }
            }
            mounts.TryAdd((x,y),span with {Bottom=foot});
            feet[(x,y)]=foot;
        }
        var rimLayers=new[]{front,buildings};
        for(int y=0;y<back.LayerHeight;y++)
        for(int x=0;x<back.LayerWidth;x++)
        {
            if(back.Tiles[x,y] is { } tile && (tile.TileIndex!=0 ||
                tile.TileSheet.Id!="untitled tile sheet" && !town.Contains(tile.TileSheet) && !homeSheets.Contains(tile.TileSheet)))
                floor.Add((x,y));
            if(front==null || (uint)x>=front.LayerWidth || (uint)y>=front.LayerHeight)continue;
            // The filler painted outside a blocked return belongs to
            // the wall, while a walkable threshold still needs its floor.
            if(front.Tiles[x,y] is {TileIndex:0} blank && homeSheets.Contains(blank.TileSheet))
                floor.Remove((x,y));
            if(greenhouse)
            {
                // A return can be drawn on Buildings alone, or painted
                // again on Front. Both draws must share a single owner.
                foreach(var layer in rimLayers)
                {
                    if(layer?.Tiles[x,y] is not { } rim || rim.TileSheet.SheetWidth!=32 ||
                        !IndoorWall.TrimSheet(rim.TileSheet.ImageSource) ||
                        GlassRoomArt.Border(x,y,rim.TileIndex) is not { } part)continue;
                    if(!borderTiles.TryGetValue((x,y),out var layersAtRim))
                    {
                        borderTiles[(x,y)]=layersAtRim=new();
                        borders[(x,y)]=part;
                    }
                    layersAtRim.Add(new(IndoorWall.AtlasKey(rim.TileSheet.ImageSource),
                        rim.TileIndex,32,true));
                }
                continue;
            }
            if(Perimeter!=null && Perimeter.Caps.TryGetValue((x,y),out var band))
            {
                if(band.Trim.Side!=IndoorWall.Side.Front && buildings!=null &&
                    x<buildings.LayerWidth && y<buildings.LayerHeight && buildings.Tiles[x,y] is { } stop &&
                    !Has(stop,"Passable"))floor.Remove((x,y));
                borders[(x,y)]=band.Trim;
                var paints=borderTiles[(x,y)]=new();
                foreach(var layer in rimPaint)
                {
                    if(layer==null || x>=layer.LayerWidth || y>=layer.LayerHeight ||
                        layer.Tiles[x,y] is not { } tileSource)continue;
                    // Ignore fixtures layered over a rim. The coincident
                    // Buildings and Front sprite remains a single owner.
                    bool capLayer=shaped?Source(layer,x,y) is { } ink && ink==Edge(x,y) &&
                        (layer!=back || RoomBorder.Embedded(ink)):Index(layer,x,y)==band.Tile &&
                        (layer!=back || band.Tile==2 && atlas==town);
                    if(!capLayer && layer!=back && layer!=buildings)continue;
                    if(capLayer && layer==back && shaped)floor.Remove((x,y));
                    paints.Add(new(IndoorWall.AtlasKey(tileSource.TileSheet.ImageSource),
                        tileSource.TileIndex,tileSource.TileSheet.SheetWidth,capLayer));
                }
                continue;
            }
            if(mounts.ContainsKey((x,y)) && !IndoorWall.TrimTile(Index(front,x,y)))continue;
            if(front.Tiles[x,y] is not { } cap || !IndoorWall.TrimTile(cap.TileIndex))continue;
            bool native=cap.TileSheet.SheetWidth==32 && IndoorWall.TrimSheet(cap.TileSheet.ImageSource);
            if(!native && (wallSpans.Length==0 || cap.TileSheet.Id!="indoor"))continue;
            // A painted sill below an open exit is still part of the
            // front wall. The opening itself has no Front trim tile.
            int left=x*16,top=y*16;
            var nearest=wallSpans.Length==0?(IndoorWall.Span?)null:
                wallSpans.MinBy(w=>Math.Abs(w.Top-top)+2*Math.Max(0,Math.Max(w.Left-left,left-w.Right)));
            if(nearest==null && cap.TileIndex is 9 or 10 or 11)continue;
            borders[(x,y)]=IndoorWall.ForTile(cap.TileIndex,top,nearest);
            var sources=borderTiles[(x,y)]=new();
            foreach(var layer in new[]{front,buildings,back})
            {
                if(layer==null || (uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                    layer.Tiles[x,y] is not { } edge)continue;
                sources.Add(new(IndoorWall.AtlasKey(edge.TileSheet.ImageSource),edge.TileIndex,edge.TileSheet.SheetWidth,
                    ReferenceEquals(layer,front)));
            }
        }

        // Some atlases repeat the walkable floor under every wall.
        // Keep those drawings horizontal when a solid panel covers them.
        var ground=new HashSet<RoomKey>();
        if(shaped && Perimeter!=null)
            foreach(var (x,y) in floor)
                if(!mounts.ContainsKey((x,y)) && !borders.ContainsKey((x,y)) &&
                    Source(back,x,y) is { } floorKey)ground.Add(floorKey);
        // Finish the whole map before clipping. The layer stack survives even
        // when a higher drawing hides every texel of a lower instance.
        foreach(var layer in map.Layers)
        {
            string name=layer.Id;
            if(!name.StartsWith("Back") && !name.StartsWith("Buildings") && !TerrainSpriteMap.Foreground(name))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                if(MapTerrain.FirstFrame(layer.Tiles[x,y]) is not { } tile || tile.TileIndex<0)continue;
                var a=tile.TileSheet;
                var key=new RoomKey(IndoorWall.AtlasKey(a.ImageSource),a.SheetWidth,tile.TileIndex);
                if(RoomSprite.Find(key) is not { } asset)continue;
                int u=16*(key.Tile%key.Columns),v=16*(key.Tile/key.Columns);
                var site=Owner(tile,x,y);
                if(site?.Design==Design.MapWizardRoomRune)site=null;
                var trim=Border(a.ImageSource,x,y,u,v).Trim;
                IndoorWall.Span? wall=null;
                if(trim==null && !key.Flooring && mounts.TryGetValue((x,y),out var mount) &&
                    (key.Paper || !Paper(x,y) || layer!=back) &&
                    !(layer==back && Source(buildings,x,y) is { } over &&
                        (ground.Contains(key) && RoomSprite.Find(over) is {Full:true} ||
                         shaped && Perimeter!=null && mount.Bottom<16*(y+1) && !key.Paper) &&
                        Owner(buildings!.Tiles[x,y],x,y)==null))wall=mount;
                if(site is { } frame && IndoorWall.Model(frame.Design))
                {
                    // Existing building registrations identify the bearing,
                    // never an owner for an entire wall.
                    // An explicit joint owns this cell. A lower backing
                    // stamp must not get its own rail at screen depth.
                    if(borders.ContainsKey((x,y)) && key.Sheet=="towninterior" && IndoorWall.TrimTile(key.Tile))
                        wall=null;
                    else if(WizardRoomArt.Trim(frame.Design))
                    {
                        var (left,right)=WizardRoomArt.TrimEdges(frame.Design);
                        trim=new(48,false,Side:left>0?IndoorWall.Side.Left:IndoorWall.Side.Right,
                            Strip:new(left,0,right));
                        wall=null;
                    }
                    else if(frame.Design==Design.MapWizardRoomBasementFront)
                    {
                        trim=new(4,false);
                        wall=null;
                    }
                    else if(GuildArt.Side(frame.Design) || frame.Design==Design.MapMuseumDivider)
                    {
                        trim??=IndoorWall.ForTile(GuildArt.Side(frame.Design)?
                            frame.Design==Design.MapGuildLeftWall?64:68:key.Tile,16*y,null);
                        wall=null;
                    }
                    else if(!key.Flooring && trim==null && wall==null &&
                        !(timberRim && Perimeter!.Behind.Contains((x,y))))
                        wall=new(frame.Left,frame.Top,frame.Right,frame.Bottom);
                    site=null;
                }
                if(asset.Faces.Length==0)trim=null;
                if(site!=null && !MapBuildings.SharesPanel(site.Value.Design))wall=null;
                if(sites.InDrawing(x,y,key) && asset.Crown.All(first=>first==16))
                    floor.Remove((x,y));
                var fold=sites.PanelAt(x,y,key);
                if(fold!=null)
                {
                    // A single drawing may turn onto the floor. The
                    // horizontal patch is already part of its mesh.
                    wall=null;
                    feet[(x,y)]=(y+1)*16;
                }
                if(wall!=null && asset.Faces.Length>0)
                    feet[(x,y)]=wall.Value.Bottom;
                if(!pieces.TryGetValue((x,y),out var list))pieces[(x,y)]=list=new();
                list.Add(new(asset,x,y,name,wall,trim,site?.Fixture,Fold:fold));
            }
        }
        JoinLedges();
        if(choices is {Count:>0} || authoring?.Patterns.Count>0)Correct(choices,authoring,sites);
    }

    // A floor marks the support of this cell. A course inferred from the
    // header must not keep other paint at this position upright. Explicit
    // wall assignments, independent trim and authored objects still win.
    void Correct(IReadOnlyDictionary<string,string>? choices,WorldGeometry? authoring,MapBuildings sites)
    {
        var released=new HashSet<RoomFixture>();
        if(choices is {Count:>0})
            foreach(var part in Pieces)
                if(part.Fixture is { } fixture && choices.TryGetValue(part.Asset.Key.Assignment(part.Layer),out var role) &&
                    role!="Fixture" && released.Add(fixture))sites.Release(fixture);
        foreach(var (cell,stack) in pieces)
        {
            bool changed=false;
            for(int i=0;i<stack.Count;i++)
            {
                var part=stack[i];
                var (x,y)=cell;
                if(authoring!=null && authoring.PatternAt.TryGetValue((x,y,part.Layer),out var model) && !model.Stamp.Drawing.Floor)
                {
                    stack[i]=part with {Course=null,Trim=null,Fold=null,Fixture=null,Correction="Surface"};
                    changed=true;
                    continue;
                }
                string? role=choices?.GetValueOrDefault(part.Asset.Key.Assignment(part.Layer));
                bool split=part.Fixture is { } f && released.Contains(f);
                if(role==null && !split)continue;
                role??=part.Role;
                if(role=="Fixture" && part.Fixture!=null && !split)
                {
                    stack[i]=part with {Correction=role};
                    continue;
                }
                IndoorWall.Span? course=null;
                IndoorWall.Trim? trim=null;
                if(role=="Trim" && part.Asset.Faces.Length>0)
                    trim=part.Trim??new IndoorWall.Trim(4,false);
                if(role=="Wall" && part.Asset.Faces.Length>0)
                    course=part.Course??mounts.GetValueOrDefault(cell,
                        new(x*16,y*16,x*16+16,(y+1)*16-part.Asset.Inset));
                stack[i]=part with {Course=course,Trim=trim,Fixture=null,Fold=null,Correction=role};
                changed=true;
            }
            if(!changed)continue;
            if(!stack.Any(p=>p.Trim!=null) && borders.Remove(cell))
            {
                borderTiles.Remove(cell);
                Perimeter?.Caps.Remove(cell);
                Perimeter?.Partitions.Remove(cell);
                Perimeter?.Thresholds.Remove(cell);
            }
            if(stack.Any(p=>p.Correction=="Floor"))
            {
                for(int i=0;i<stack.Count;i++)
                {
                    var part=stack[i];
                    if(part.Course==null || part.Correction=="Wall" || part.Trim!=null || part.Fold!=null)continue;
                    // Keep a fixture's own model. Only its inferred backing
                    // belongs to the old wall. Loose paint follows the floor.
                    string? surface=part.Role=="Wall"?(part.Layer=="Back"?"Floor":"Surface"):null;
                    stack[i]=part with {Course=null,Correction=surface};
                }
                if(!stack.Any(p=>p.Standing))
                {
                    Perimeter?.Faces.Remove(cell);
                    Perimeter?.Behind.Remove(cell);
                }
            }
            var upright=stack.FirstOrDefault(p=>p.Standing);
            if(upright.Course is { } wall)
            {
                feet[cell]=wall.Bottom;
                mounts[cell]=wall;
            }
            else if(!upright.Standing)
            {
                feet.Remove(cell);
                mounts.Remove(cell);
                floor.Add(cell);
            }
        }
    }

    // The last upright course can have a second painted band across
    // its foot. If the next cell has no Back of its own, seat both
    // halves together. A normal panel over a floor stays in its course.
    void JoinLedges()
    {
        foreach(var ((x,y),stack) in pieces)
        {
            if(floor.Contains((x,y)) || mounts.ContainsKey((x,y)) || borders.ContainsKey((x,y)) ||
                !pieces.TryGetValue((x,y-1),out var upper) ||
                !upper.Any(p=>p is {Layer:"Back",Standing:true} && p.Course?.Bottom==16*y))continue;
            int i=stack.FindIndex(p=>p.Layer=="Buildings" && p.Role=="Surface");
            int j=upper.FindIndex(p=>p.Layer=="Buildings" && p.Course?.Bottom==16*y && p.Role=="Wall");
            if(i<0 || j<0)continue;
            var lip=upper[j];
            var toe=stack[i];
            if(RoomFold.Ledge(lip.Asset,toe.Asset) is not { } shape)continue;
            upper[j]=lip with {Course=null,Fold=shape.Find(lip.Asset.Key.Tile)};
            stack[i]=toe with {Fold=shape.Find(toe.Asset.Key.Tile)};
            feet[(x,y)]=(y+1)*16;
        }
    }

    // The baseboard can sit a few pixels north of its tile edge.
    // Measure the common seat on the entire layout, before viewport clipping.
    internal int FixtureDepth(MapBuildings.Site site)
    {
        if(!FarmKitchen.Model(site.Design))return 0;
        int seat=0;
        for(int x=site.Left/16;x<site.Right/16;x++)
            if(feet.TryGetValue((x,site.Top/16),out int foot))
                seat=Math.Max(seat,foot);
        return seat==0?0:site.Bottom-seat;
    }

    RoomClearance? clearance;
    internal static void Prepare(WorldGeometry world,MapBuildings sites,MapWindow region,InteriorBuilder? room,bool decoratable)
    {
        if(room!=null)
            foreach(var ((x,y),list) in room.pieces)
            {
                if(x*16>=region.X+region.Width || y*16>=region.Y+region.Height ||
                    x*16+16<=region.X || y*16+16<=region.Y)continue;
                foreach(var part in list)world.RoomTiles[(x,y,part.Layer)]=part;
            }
        if(room!=null)world.RoomLinings=room.finishes;
        if(room!=null)world.Clearance=room.clearance??=new RoomClearance(room.Pieces.Concat(room.lining),sites.Supports);
        world.CenterLayout=sites.Center;
        world.CenterWarehouse=sites.Center==CenterRoomArt.Layout.Warehouse;
        world.GreenhouseInterior=sites.GlassRoom;
        if(room!=null && (room.HasWalls || decoratable))
            world.OrbitMatte=room.Matte(region);
        if((sites.Guild || sites.FieldOffice || sites.Museum || sites.Cutaway) && room?.HasWalls!=true)
        {
            world.OrbitMatte=new bool[region.Width*region.Height];
            Array.Fill(world.OrbitMatte,true);
        }
    }

    // On a shared sill the far room's floor continues behind the raised
    // panel. Native drawings there belong to the panel. Continue the last
    // full floor course only to its seat and keep the original wall paint.
    readonly Dictionary<(int X,int Y),uint[]> thresholds=new();
    readonly Dictionary<(int X,int Y),(RoomSprite Tile,uint[] Ink)> partitionFloors=new();
    // Resolve each contributing sheet before the camera crop. A shared
    // fixture may contain paint from several sheets at the same address.
    readonly Dictionary<string,Func<int,int,uint>?> sources=new(StringComparer.OrdinalIgnoreCase);
    internal Func<int,int,uint>? SourceInk(string sheet)=>sources.GetValueOrDefault(sheet);

    internal void ReadSurfaces(xTile.Map map,Func<string,Func<int,int,uint>?> read)
    {
        if(map.GetLayer("Back") is not { } back)return;
        foreach(var part in Pieces)
        {
            if(part.Fixture==null)continue;
            var path=map.GetLayer(part.Layer).Tiles[part.X,part.Y].TileSheet.ImageSource;
            if(!sources.ContainsKey(path))sources[path]=read(path);
        }
        uint[]? Pixels(string sheet,RoomKey key)
        {
            if(!sources.TryGetValue(sheet,out var sample))sources[sheet]=sample=read(sheet);
            if(sample==null)return null;
            int left=16*(key.Tile%key.Columns),top=16*(key.Tile/key.Columns);
            var ink=new uint[256];
            for(int i=0;i<256;i++)ink[i]=sample(left+i%16,top+i/16);
            return ink;
        }
        ReadLinings(map,Pixels);
        LineMotifs(map,Pixels);
        if(Perimeter==null && !HasWalls)return;
        // Opaque matte stamps mask the unused part of the original
        // rectangular map. A painted floor below one is still outside.
        var blank=new Dictionary<RoomKey,bool>();
        foreach(var ((x,y),parts) in pieces)
        {
            if(!floor.Contains((x,y)))continue;
            foreach(var part in parts)
            {
                // An opaque Back stamp repeated on the collision layer
                // is the trim itself. No flat copy projects out past it.
                if(part.Layer=="Back" && part.Asset.Full && part.Trim is {Cutaway:false,Timber:not null})
                {
                    floor.Remove((x,y));
                    break;
                }
                if(part.Trim is {Cutaway:false,Timber:not null} && RoomBorder.Draft(part.Asset.Key)>0)
                {
                    var name=map.GetLayer(part.Layer).Tiles[x,y].TileSheet.ImageSource;
                    if(Pixels(name,part.Asset.Key) is { } mask)
                        exterior[(x,y)]=Array.ConvertAll(mask,p=>p>>24==255 &&
                            RoomBorder.Matte(part.Asset.Key,(byte)p,(byte)(p>>8),(byte)(p>>16)));
                }
                if(part.Standing || part.Trim!=null || part.Fixture!=null || !part.Asset.Full ||
                    Perimeter==null && !part.Asset.Key.Mural)continue;
                var key=part.Asset.Key;
                if(!blank.TryGetValue(key,out bool outside))
                {
                    var sheet=map.GetLayer(part.Layer)?.Tiles[x,y]?.TileSheet;
                    outside=sheet!=null && Pixels(sheet.ImageSource,key) is { } ink && ink.All(p=>
                        p>>24==255 && RoomBorder.Matte(key,(byte)p,(byte)(p>>8),(byte)(p>>16)));
                    blank.Add(key,outside);
                }
                if(outside){floor.Remove((x,y));break;}
            }
        }
        if(Perimeter is not { } plan)return;
        LinePanels(map,plan,Pixels);
        foreach(var ((x,y),edge) in plan.Thresholds)
        {
            if(!pieces.TryGetValue((x,y),out var stack) || back.Tiles[x,y] is not { } tile)continue;
            int i=stack.FindIndex(t=>t.Layer=="Back" && t.Asset.Full && !t.Standing && t.Trim==null);
            if(i<0 || Pixels(tile.TileSheet.ImageSource,stack[i].Asset.Key) is not { } ink)continue;
            stack[i]=stack[i] with {Edge=edge};
            thresholds[(x,y)]=ink;
        }
        foreach(var (x,y) in plan.Partitions)
        {
            if(plan.Caps[(x,y)].Tile==160 || back.Tiles[x,y] is not { } tile)continue;
            var sheet=tile.TileSheet;
            var key=new RoomKey(IndoorWall.AtlasKey(sheet.ImageSource),sheet.SheetWidth,tile.TileIndex);
            if(RoomSprite.Find(key) is not {Faces.Length:>0} source || key.Paper)continue;
            if(Pixels(sheet.ImageSource,key) is not { } ink)continue;
            if(ink.All(c=>c>>24==255) && ink.Any(c=>(c&0xffffffu)!=0))partitionFloors[(x,y)]=(source,ink);
        }
    }

    internal void FinishFloor(WorldGeometry world,MapWindow area,uint[] underlay)
    {
        foreach(var ((x,y),ink) in motifFloors)
        {
            int u=x*16-area.X,v=y*16-area.Y;
            for(int i=0;i<256;i++)
            {
                int a=u+i%16,b=v+i/16;
                if((uint)a<area.Width && (uint)b<area.Height && ink[i]>>24!=0)
                    underlay[b*area.Width+a]=ink[i];
            }
        }
        if(Perimeter==null || world.OrbitMatte is not { } matte)return;
        foreach(var ((x,y),ink) in thresholds)
        {
            int u=x*16-area.X,v=y*16-area.Y;
            if(u<0 || v<0 || u+16>area.Width || v+16>area.Height)continue;
            for(int row=0;row<Perimeter.Thresholds[(x,y)].Rows;row++)
            {
                int to=(v+row)*area.Width+u;
                Array.Copy(ink,row*16,underlay,to,16);
                Array.Fill(matte,false,to,16);
            }
        }
        foreach(var ((x,y),(tile,ink)) in partitionFloors)
        {
            int u=x*16-area.X,v=y*16-area.Y;
            if(u<0 || u+16>area.Width)continue;
            var trim=Perimeter.Caps[(x,y)].Trim;
            // A sill raised to a second room's header reveals the
            // original floor up to the inner edge of the whole sill,
            // including the corner past the last header.
            bool raised=!trim.Rear && trim.Timber is { } board && board.Offset==trim.Height;
            int height=trim.Height+(raised?15:0);
            for(int j=0;j<=height/16;j++)
            {
                int top=v+16*j;
                if(top<0 || top+16>area.Height)continue;
                if(j>0)world.RoomFloorExtensions[(x,y+j)]=tile;
                for(int t=0;t<16;t++)
                {
                    int to=(top+t)*area.Width+u;
                    if(j>0 || raised)Array.Copy(ink,t*16,underlay,to,16);
                    Array.Fill(matte,false,to,16);
                }
            }
        }
    }

    // Only the native sprite owns geometry. Repeated paint on two
    // layers at the same position can reference the same instance.
    internal void Register(MapWindow region,Func<RoomPiece,int> place)
    {
        foreach(var part in lining)
            if(Visible(part.X,part.Y,0))place(part);
        bool Visible(int x,int y,int rise)
        {
            int left=x*16-region.X,top=y*16-region.Y;
            return left<region.Width && left+16>0 && top<region.Height && top+16+rise>0;
        }
        foreach(var ((x,y),list) in pieces)
        foreach(var part in list)
        {
            if(!part.Mounted)continue;
            if(Visible(x,y,part.Trim?.Height??0))place(part);
        }
    }

    bool[] Matte(MapWindow area)
    {
        var mask=new bool[area.Width*area.Height];
        for(int y=0;y<area.Height;y++)
        for(int x=0;x<area.Width;x++)
            mask[y*area.Width+x]=Hidden(x+area.X,y+area.Y);
        return mask;
    }

    internal static Sprite Place(WorldGeometry world,int id,MapWindow area,RoomPiece part)
    {
        int left=part.X*16-area.X,top=part.Y*16-area.Y;
        world.RoomParts.Add(id,part);
        if(part.Standing && part.Asset.Glazed)world.FixtureGlazing.Add(id);
        world.Paint[id]=new Cutout(left+8,top+16,16,16);
        if(part.Backing is { } ink)
            for(int i=0;i<ink.Length;i++)
                if(ink[i]>>24>=128)world.Paint[id].Paint(left+i%16,top+i/16,ink[i]);
        if(part.Trim is { } trim)world.RoomTrim[id]=trim;
        return new(Kind.Prop,left,top,16,16,top+16,1,part.Standing?Design.RoomWall:Design.None,Level:part.Level);
    }

    internal bool HasWalls=>feet.Count!=0 || wallSpans.Length!=0 || Perimeter?.Faces.Count>0;
    internal bool IsVoid(int x,int y)=>Hidden(16*x,16*y);
    internal bool Hidden(int u,int v)
    {
        int x=u/16,y=v/16;
        if(!HasWalls)return false;
        if(!floor.Contains((x,y)))return true;
        if(exterior.TryGetValue((x,y),out var mask) && mask[16*(v&15)+(u&15)])return true;
        if(feet.TryGetValue((x,y),out int foot))return v<foot;
        return Perimeter?.Behind.Contains((x,y))==true;
    }

    internal (IndoorWall.Trim? Trim,bool Underlay) Border(string sheet,int x,int y,float u,float v)
    {
        if(!borderTiles.TryGetValue((x,y),out var list))return default;
        var cell=Find(list,sheet,u,v);
        return cell is { } match?(match.Cap?borders[(x,y)]:null,true):default;
    }

    internal RoomPiece? Match(string sheet,int x,int y,float u,float v,string? layer=null)
    {
        if(!pieces.TryGetValue((x,y),out var list) || u<0 || v<0 ||
            MathF.Abs(u/16-MathF.Round(u/16))>.001f || MathF.Abs(v/16-MathF.Round(v/16))>.001f)return null;
        string name=IndoorWall.AtlasKey(sheet);
        RoomPiece? fallback=null;
        foreach(var piece in list)
        {
            var key=piece.Asset.Key;
            if(key.Sheet!=name || key.Tile!=(int)MathF.Round(u/16)+key.Columns*(int)MathF.Round(v/16))continue;
            if(layer!=null && piece.Layer!=layer)continue;
            // Raw sprite draws have no layer name. Prefer the physical
            // owner over an identical background draw at the same cell.
            if(piece.Mounted)return piece;
            fallback??=piece;
        }
        return fallback;
    }

    static Cell? Find(List<Cell> list,string sheet,float u,float v)
    {
        if(u<0 || v<0 ||
            MathF.Abs(u/16-MathF.Round(u/16))>.001f ||
            MathF.Abs(v/16-MathF.Round(v/16))>.001f)return null;
        string key=IndoorWall.AtlasKey(sheet);
        foreach(var cell in list)
            if(cell.Sheet==key && (int)MathF.Round(u/16)+cell.Columns*(int)MathF.Round(v/16)==cell.Tile)
                return cell;
        return null;
    }
}

internal sealed partial class MapBuildings
{
    internal readonly record struct Floor(string Sheet,int Columns,int Tile);
    internal bool Cutaway=>Saloon || ShopRoom || CenterRoom || AnimalRoom || TradeRoom || GlassRoom || ScienceRoom || WizardRoom;
    internal bool Behind(Design model,int y)=>FieldOffice && FieldOfficeArt.BehindCanvas(y-canvas.Top) ||
        MuseumArt.Wall(model) || model==Design.MapSaloonWall || ShopRoomArt.Rear(model) ||
        model==Design.MapCenterRear || model==Design.MapTradeWall || GlassRoomArt.Frame(model) || model==Design.MapScienceWalls;

    internal void FinishBackdrop(bool[] mask,MapWindow area,Floor[] floors,Func<int,bool> bare,Func<int,bool> black,Action<int>? clear=null)
    {
        int w=area.Width,h=area.Height;
        if(Museum)MuseumArt.KeepBackdrop(mask,w,h,area.X,area.Y);
        if(!Cutaway)return;
        if(Saloon)SaloonArt.KeepBackdrop(mask,w,h,area.X,area.Y);
        if(CenterRoom)CenterRoomArt.KeepBackdrop(mask,w,h,area.X,area.Y);
        if(ScienceRoom)ScienceRoomArt.KeepBackdrop(mask,w,h,area.X,area.Y);
        if(GlassRoom)GlassRoomArt.KeepBackdrop(mask,w,h,area.X,area.Y);
        if(TradeRoom)TradesRoomArt.KeepBackdrop(mask,w,h,area.X,area.Y,FishInterior);
        int columns=(w+15)/16;
        // Lit trim over a cutaway or absent Back tile cannot supply floor.
        for(int i=0;i<mask.Length;i++)
        {
            var ground=floors[i/w/16*columns+i%w/16];
            bool missing=Saloon?SaloonArt.MissingFloor(ground.Columns,ground.Tile,ground.Sheet):
                ground.Columns==0 || ground.Tile==0 && GuildArt.Sheet(ground.Sheet) ||
                AnimalRoom && AnimalRoomArt.Sheet(ground.Sheet) && AnimalRoomArt.Cutaway(ground.Tile);
            if(ScienceRoom && missing || WizardBasementWall && WizardRoomArt.BehindBasementWall(i%w+area.X,i/w+area.Y) ||
                bare(i) && (black(i) || missing))mask[i]=true;
            if(mask[i] && black(i))clear?.Invoke(i);
        }
    }
}
