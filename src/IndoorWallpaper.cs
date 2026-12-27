using System.Reflection;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;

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
    readonly IndoorWall.Span[] wallSpans=Array.Empty<IndoorWall.Span>();
    static readonly FieldInfo? Tiles=typeof(DecoratableLocation).GetField("wallpaperTiles",
        BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);

    internal IndoorWallpaper(GameLocation location,bool greenhouse=false)
    {
        var groups=location is DecoratableLocation room && Tiles?.GetValue(room) is Dictionary<string,List<Vector3>> areas
            ?areas:new Dictionary<string,List<Vector3>>();
        if(groups.Count==0 && !location.Map.TileSheets.Any(sheet=>
            sheet.SheetWidth==32 && IndoorWall.TrimSheet(sheet.ImageSource)))return;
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
        var layers=new[]{location.Map.GetLayer("Buildings"),location.Map.GetLayer("Back")};
        foreach(var (name,tiles) in groups)
        foreach(var tile in tiles)
        {
            int x=(int)tile.X,y=(int)tile.Y;
            if(!spans.TryGetValue((name,x,(int)(tile.Y-tile.Z)),out var span) || y*16<span.Top || y*16>=span.Bottom)continue;
            foreach(var layer in layers)
            {
                if(layer==null || (uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                    layer.Tiles[x,y] is not { } t)continue;
                var sheet=t.TileSheet;
                if(!cells.TryGetValue((x,y),out var list))cells[(x,y)]=list=new();
                list.Add(new(IndoorWall.AtlasKey(sheet.ImageSource),t.TileIndex,sheet.SheetWidth,span));
            }
        }
        var back=location.Map.GetLayer("Back");
        var front=location.Map.GetLayer("Front");
        var buildings=location.Map.GetLayer("Buildings");
        if(back==null || front==null)return;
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

    internal bool HasWalls=>wallSpans.Length!=0;
    internal bool IsVoid(int x,int y)=>HasWalls && (!floor.Contains((x,y)) || cells.ContainsKey((x,y)));

    internal IndoorWall.Span? Mount(int x,int y)
    {
        foreach(var wall in wallSpans)
            if(x>=wall.Left && x<wall.Right && y>=wall.Top-16 && y<=wall.Bottom+8)return wall;
        return null;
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
