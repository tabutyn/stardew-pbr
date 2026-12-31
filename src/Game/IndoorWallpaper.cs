using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

// Read the same tile list used by DecoratableLocation.UpdateWallpaper.
// It includes custom wallpaper areas and the original WallID tile regions.
internal sealed class IndoorWallpaper
{
    readonly record struct Cell(string Sheet,int Tile,int Columns,IndoorWall.Span Span,bool Cap=false);
    readonly Dictionary<(int X,int Y),List<Cell>> cells=new();
    readonly Dictionary<(int X,int Y),List<Cell>> borderTiles=new();
    readonly Dictionary<(int X,int Y),IndoorWall.Trim> borders=new();
    readonly HashSet<(int X,int Y)> floor=new();
    internal RoomPerimeter? Perimeter {get;}
    // Measure across the whole map before the capture rectangle can crop
    // an upper course or hide an adjacent room.
    internal int WallRise=>Math.Max(borders.Values.Select(t=>t.Height).DefaultIfEmpty().Max(),
        wallSpans.Select(w=>w.Bottom-w.Top).DefaultIfEmpty().Max());
    readonly IndoorWall.Span[] wallSpans=Array.Empty<IndoorWall.Span>();
    readonly Dictionary<(int X,int Y),IndoorWall.Span> mounts=new();

    internal IndoorWallpaper(GameLocation location,bool greenhouse=false)
    {
        var groups=(location as DecoratableLocation)?.wallpaperTiles??new();
        var sheets=location.Map.TileSheets;
        // A shed has a dummy and a live reference to the same atlas.
        // Match every reference by its source and cell grid.
        var animal=sheets.Where(s=>s.SheetWidth==AnimalRoomArt.Columns && AnimalRoomArt.Sheet(s.ImageSource)).ToHashSet();
        var town=sheets.Where(s=>s.SheetWidth==32 && IndoorWall.TrimSheet(s.ImageSource)).ToHashSet();
        if(groups.Count==0 && town.Count==0 && animal.Count==0)return;
        var back=location.Map.GetLayer("Back");
        var front=location.Map.GetLayer("Front");
        var buildings=location.Map.GetLayer("Buildings");
        if(back==null || front==null)return;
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
        if(!greenhouse && (animal.Count>0 || paperSheets.Count>0 || Index(front,0,0)==2131))
        {
            var family=animal.Count>0?RoomPerimeter.Family.Animal:Index(front,0,0)==2131
                ?RoomPerimeter.Family.Stone:RoomPerimeter.Family.Timber;
            Perimeter=RoomPerimeter.Read(family,width,height,(x,y)=>Index(front,x,y),Lower,Paper);
        }
        var columns=new List<IndoorWall.Column>();
        foreach(var (name,tiles) in groups)
        {
            foreach(var col in tiles.GroupBy(t=>(X:(int)t.X,Top:(int)(t.Y-t.Z))))
            {
                int bottom=col.Max(t=>(int)t.Y)+1;
                if(col.Key.X<0 || col.Key.Top<0 || bottom<=col.Key.Top)continue;
                columns.Add(new(name,col.Key.X,col.Key.Top,bottom));
            }
        }
        var spans=IndoorWall.Join(columns);
        wallSpans=spans.Values.Distinct().ToArray();
        if(Perimeter!=null)
            foreach(var ((x,y),span) in Perimeter.Faces)
            {
                Register(x,y,span);
                // Moulding directly over wallpaper belongs to its face.
                if(Index(front,x,y)==1426 && cells.TryGetValue((x,y),out var row))
                    row.Add(new("towninterior",1426,32,span));
            }
        foreach(var (name,tiles) in groups)
        foreach(var tile in tiles)
        {
            int x=(int)tile.X,y=(int)tile.Y;
            if(!spans.TryGetValue((name,x,(int)(tile.Y-tile.Z)),out var span) || y*16<span.Top || y*16>=span.Bottom)continue;
            if(!cells.ContainsKey((x,y)))Register(x,y,span);
        }
        void Register(int x,int y,IndoorWall.Span span)
        {
            // A mounting tile belongs to its native wallpaper group even
            // when the furnishing covers every pixel painted behind it.
            mounts.TryAdd((x,y),span);
            foreach(var layer in layers)
            {
                if(layer==null || (uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                    layer.Tiles[x,y] is not { } t)continue;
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
            if((uint)x>=front.LayerWidth || (uint)y>=front.LayerHeight)continue;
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

    internal IEnumerable<System.Numerics.Vector2> Centers(GameLocation location)
    {
        if(location is DecoratableLocation home && home.floorTiles.Count>0)
            return home.floorTiles.OrderBy(entry=>entry.Key,StringComparer.Ordinal)
                .SelectMany(entry=>CeilingPanel.Centers(entry.Value.Select(t=>((int)t.X,(int)t.Y)),true));
        var back=location.Map.GetLayer("Back");
        if(back==null)return Array.Empty<System.Numerics.Vector2>();
        var buildings=location.Map.GetLayer("Buildings");
        IEnumerable<(int,int)> Floor()
        {
            for(int y=0;y<back.LayerHeight;y++)
            for(int x=0;x<back.LayerWidth;x++)
            {
                if(back.Tiles[x,y]==null || IsVoid(x,y) || Perimeter?.Caps.ContainsKey((x,y))==true)continue;
                if(buildings!=null && x<buildings.LayerWidth && y<buildings.LayerHeight &&
                   buildings.Tiles[x,y]!=null)continue;
                yield return (x,y);
            }
        }
        return CeilingPanel.Centers(Floor(),false);
    }

    internal bool HasWalls=>wallSpans.Length!=0 || Perimeter?.Faces.Count>0;
    internal bool IsVoid(int x,int y)=>HasWalls && (!floor.Contains((x,y)) || cells.ContainsKey((x,y)) || Perimeter?.Behind.Contains((x,y))==true);

    internal IndoorWall.Span? Mount(StardewValley.Objects.Furniture item)
    {
        if(item.isGroundFurniture())return null;
        var tile=item.TileLocation.ToPoint();
        return mounts.TryGetValue((tile.X,tile.Y),out var span)?span:null;
    }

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
