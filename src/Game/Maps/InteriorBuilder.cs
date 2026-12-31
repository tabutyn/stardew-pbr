using Microsoft.Xna.Framework;
using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

// Assemble a room from the complete post-renovation layout before clipping.
// The game also supplies its current DecoratableLocation wallpaper areas.
internal sealed partial class InteriorBuilder
{
    readonly record struct Cell(string Sheet,int Tile,int Columns,IndoorWall.Span Span,bool Cap=false);
    readonly Dictionary<(int X,int Y),List<Cell>> cells=new();
    readonly Dictionary<(int X,int Y),List<Cell>> borderTiles=new();
    readonly Dictionary<(int X,int Y),IndoorWall.Trim> borders=new();
    readonly HashSet<(int X,int Y)> floor=new();
    internal RoomPerimeter? Perimeter {get;}
    readonly IndoorWall.Span[] wallSpans=Array.Empty<IndoorWall.Span>();
    readonly Dictionary<(int X,int Y),IndoorWall.Span> mounts=new();

    internal readonly record struct PaperCell(int X,int Y,int Z);
    internal InteriorBuilder(xTile.Map map,MapBuildings sites,
        Dictionary<string,PaperCell[]>? wallpaper=null,bool infer=true)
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
        int Index(MapLayer? layer,int x,int y)
        {
            if(layer==null || (uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                layer.Tiles[x,y] is not { } t)return -1;
            if(atlas.Contains(t.TileSheet))return t.TileIndex;
            // Spouse rooms and the island kitchen replace the connecting
            // cap with a farmhouse-sheet joint between the timber runs.
            if(atlas==town && homeSheets.Contains(t.TileSheet))
                return t.TileIndex switch {87=>2,229=>193,231=>194,_=>-1};
            return -1;
        }
        int Lower(int x,int y)
        {
            int id=Index(buildings,x,y);
            // The island farmhouse includes one header on Back alone.
            return id<0 && atlas==town && Index(back,x,y)==2?2:id;
        }
        var layers=new[]{buildings,back};
        bool Paper(int x,int y)
        {
            foreach(var layer in layers)
                if(layer!=null && x<layer.LayerWidth && y<layer.LayerHeight && layer.Tiles[x,y] is { } tile &&
                    tile.TileIndex<336 && paperSheets.Contains(tile.TileSheet))return true;
            return false;
        }
        // Timber interiors use repeated headers above three rows of
        // wallpaper. Confirm the run from the stacked artwork. A registered
        // complete wall (e.g. a shop rear) already has an owner.
        bool timber=paperSheets.Count==0 && town.Count>0 && !sites.Cutaway &&
            !sites.Guild && !sites.Museum && !sites.FieldOffice;
        bool Header(int x,int y)=>Index(front,x,y) is 2 or 10 || Lower(x,y) is 2 or 10;
        bool Course(int x,int y)
        {
            if(!Header(x,y) || y+3>=height)return false;
            int mid=Lower(x,y+2),foot=Lower(x,y+3),top=Index(back,x,y+1);
            return mid>0 && foot==mid+32 || top>0 && Index(back,x,y+2)==top+32 && foot>0;
        }
        bool conventional=timber && Enumerable.Range(0,height).Any(y=>
            Enumerable.Range(0,width).Any(x=>Course(x,y) && (Course(x+1,y) || Course(x-1,y))));
        if(!greenhouse && (animal.Count>0 || paperSheets.Count>0 || Index(front,0,0)==2131 || conventional))
        {
            var family=animal.Count>0?RoomPerimeter.Family.Animal:Index(front,0,0)==2131
                ?RoomPerimeter.Family.Stone:RoomPerimeter.Family.Timber;
            Perimeter=RoomPerimeter.Read(family,width,height,(x,y)=>Index(front,x,y),Lower,Paper,conventional);
        }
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
        static bool Has(Tile? t,string key)=>t!=null &&
            (t.Properties.ContainsKey(key) || t.TileIndexProperties.ContainsKey(key));
        if(infer && buildings!=null && paperSheets.Count==0 && columns.Count==0 &&
            Perimeter?.Faces.Count is not >0 && !sites.HasFixtures && !greenhouse)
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
                layout[x,y]=Has(block,"Passable") || Has(block,"Action") || Has(floorTile,"TouchAction")?IndoorWall.Stamp.Opening:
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
            if(!cells.ContainsKey((tile.X,tile.Y)) && spans.TryGetValue((name,tile.X,tile.Y-tile.Z),out var wall))
                Register(tile.X,tile.Y,wall);
        if(groups.Count==0)
            foreach(var column in columns)
                for(int y=column.Top;y<column.Bottom;y++)
                    Register(column.X,y,spans[(column.Room,column.X,column.Top)]);
        void Register(int x,int y,IndoorWall.Span span)
        {
            // A mounting tile belongs to its native wallpaper group even
            // when the furnishing covers every pixel painted behind it.
            mounts.TryAdd((x,y),span);
            foreach(var layer in map.Layers)
            {
                if(!layer.Id.StartsWith("Back") &&
                    !layer.Id.StartsWith("Buildings") && !TerrainSpriteMap.Foreground(layer.Id))continue;
                if((uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight || layer.Tiles[x,y] is not { } t)continue;
                if(layer==front && (Perimeter?.Caps.ContainsKey((x,y))==true || IndoorWall.TrimTile(Index(front,x,y))))continue;
                var sheet=t.TileSheet;
                if(!cells.TryGetValue((x,y),out var list))cells[(x,y)]=list=new();
                list.Add(new(IndoorWall.AtlasKey(sheet.ImageSource),t.TileIndex,sheet.SheetWidth,span));
            }
        }
        var rimLayers=new[]{front,buildings};
        for(int y=0;y<back.LayerHeight;y++)
        for(int x=0;x<back.LayerWidth;x++)
        {
            if(back.Tiles[x,y] is { } tile && (tile.TileIndex!=0 || tile.TileSheet.Id!="untitled tile sheet"))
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
                        rim.TileIndex,32,default,true));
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
                foreach(var layer in new[]{front,buildings,back})
                {
                    if(layer==null || x>=layer.LayerWidth || y>=layer.LayerHeight ||
                        layer.Tiles[x,y] is not { } tileSource)continue;
                    // Ignore fixtures layered over a rim. The coincident
                    // Buildings and Front sprite remains a single owner.
                    bool capLayer=Index(layer,x,y)==band.Tile &&
                        (layer!=back || band.Tile==2 && atlas==town);
                    if(!capLayer && layer==front)continue;
                    paints.Add(new(IndoorWall.AtlasKey(tileSource.TileSheet.ImageSource),
                        tileSource.TileIndex,tileSource.TileSheet.SheetWidth,default,capLayer));
                }
                continue;
            }
            if(cells.ContainsKey((x,y)) && !IndoorWall.TrimTile(Index(front,x,y)))continue;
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
                    default,ReferenceEquals(layer,front)));
            }
        }
    }

    internal static void Prepare(WorldGeometry world,MapBuildings sites,MapWindow region,InteriorBuilder? room,bool decoratable)
    {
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

    // A cap may be cropped off the top of the capture even when its
    // physical wall is in frame. Give the map geometry owners first.
    // A later tile draw supplies the material to that same owner.
    internal void Register(MapWindow region,Func<int,int,IndoorWall.Trim,int> capOwner,Func<IndoorWall.Span,int> panelOwner)
    {
        foreach(var ((x,y),cap) in borders)
        {
            int left=x*16-region.X,top=y*16-region.Y;
            if(left>=region.Width || left+16<=0 || top>=region.Height || top+16+(cap.Rear?cap.Height:0)<=0)continue;
            capOwner(left,top,cap);
        }
        foreach(var wall in mounts.Values.Distinct())
            if(wall.Right>region.X && wall.Left<region.X+region.Width && wall.Bottom>region.Y && wall.Top<region.Y+region.Height)
                panelOwner(wall);
    }

    bool[] Matte(MapWindow area)
    {
        var mask=new bool[area.Width*area.Height];
        for(int y=0;y<area.Height;y++)
        for(int x=0;x<area.Width;x++)
            mask[y*area.Width+x]=IsVoid((x+area.X)/16,(y+area.Y)/16);
        return mask;
    }

    internal static Rectangle Cap(WorldGeometry world,int id,int left,int top,IndoorWall.Trim trim)
    {
        world.RoomTrim[id]=trim;
        world.Paint[id]=new Cutout(left+8,top+16,16,16);
        return new(left,top,16,16);
    }

    internal static Rectangle Panel(WorldGeometry world,int id,MapWindow area,IndoorWall.Span wall)
    {
        var bounds=new Rectangle(wall.Left-area.X,wall.Top-area.Y,wall.Right-wall.Left,wall.Bottom-wall.Top);
        world.Paint[id]=new Cutout(bounds.Center.X,bounds.Bottom,bounds.Width,bounds.Height);
        return bounds;
    }

    internal bool HasWalls=>wallSpans.Length!=0 || Perimeter?.Faces.Count>0;
    internal bool IsVoid(int x,int y)=>HasWalls && (!floor.Contains((x,y)) || cells.ContainsKey((x,y)) || Perimeter?.Behind.Contains((x,y))==true);

    internal (IndoorWall.Trim? Trim,bool Underlay) Border(string sheet,int x,int y,float u,float v)
    {
        if(!borderTiles.TryGetValue((x,y),out var list))return default;
        var cell=Find(list,sheet,u,v);
        return cell is { } match?(match.Cap?borders[(x,y)]:null,true):default;
    }

    internal IndoorWall.Span? Match(string sheet,int x,int y,float u,float v)
    {
        return cells.TryGetValue((x,y),out var list)?Find(list,sheet,u,v)?.Span:null;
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
    internal bool Behind(Design model,int y)=>FieldOffice && FieldOfficeArt.BehindCanvas(y) ||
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
