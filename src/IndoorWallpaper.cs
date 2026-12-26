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

    static string Key(string s)
    {
        s=s.Replace('\\','/').ToLowerInvariant();
        return s.EndsWith(".xnb")?s[..^4]:s;
    }

    internal IndoorWallpaper(GameLocation location)
    {
        if(location is not DecoratableLocation room ||
            Tiles?.GetValue(room) is not Dictionary<string,List<Vector3>> groups)return;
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
                list.Add(new(Key(sheet.ImageSource),t.TileIndex,sheet.SheetWidth,span));
            }
        }
        var back=location.Map.GetLayer("Back");
        var front=location.Map.GetLayer("Front");
        var buildings=location.Map.GetLayer("Buildings");
        if(back==null || front==null || wallSpans.Length==0)return;
        for(int y=0;y<back.LayerHeight;y++)
        for(int x=0;x<back.LayerWidth;x++)
        {
            if(back.Tiles[x,y] is { } tile && (tile.TileIndex!=0 || tile.TileSheet.Id!="untitled tile sheet"))
                floor.Add((x,y));
            if((uint)x>=front.LayerWidth || (uint)y>=front.LayerHeight ||
                front.Tiles[x,y] is not { } cap || cap.TileSheet.Id!="indoor" || !IndoorWall.TrimTile(cap.TileIndex))
                continue;
            // The cutaway can draw a lip below the doorway. The native
            // warp and matching open tile above it stay clear.
            if(location.warps.Any(w=>w.X==x && Math.Abs(w.Y-y)<=1))continue;
            int left=x*16,top=y*16;
            var nearest=wallSpans.MinBy(w=>Math.Abs(w.Top-top)+2*Math.Max(0,Math.Max(w.Left-left,left-w.Right)));
            bool rear=top+16==nearest.Top && cap.TileIndex is 9 or 10 or 11;
            bool cutaway=cap.TileIndex is 64 or 68 && top<nearest.Bottom-16;
            borders[(x,y)]=new(nearest.Bottom-nearest.Top,rear,cutaway);
            var sources=borderTiles[(x,y)]=new();
            foreach(var layer in new[]{front,buildings,back})
            {
                if(layer==null || (uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                    layer.Tiles[x,y] is not { } edge)continue;
                sources.Add(new(Key(edge.TileSheet.ImageSource),edge.TileIndex,edge.TileSheet.SheetWidth,
                    default,ReferenceEquals(layer,front)));
            }
        }
    }

    internal bool IsVoid(int x,int y)=>wallSpans.Length!=0 && !floor.Contains((x,y));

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
        string key=Key(sheet);
        foreach(var cell in list)
            if(cell.Sheet==key && (int)MathF.Round(u/16)+cell.Columns*(int)MathF.Round(v/16)==cell.Tile)
                return cell;
        return null;
    }
}
