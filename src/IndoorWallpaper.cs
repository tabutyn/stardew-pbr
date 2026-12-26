using System.Reflection;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;

namespace StardewPBR;

// Read the same tile list used by DecoratableLocation.UpdateWallpaper.
// It includes custom wallpaper areas and the original WallID tile regions.
internal sealed class IndoorWallpaper
{
    readonly record struct Cell(string Sheet,int Tile,int Columns,IndoorWall.Span Span);
    readonly Dictionary<(int X,int Y),List<Cell>> cells=new();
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
    }

    internal IndoorWall.Span? Match(string sheet,int x,int y,float u,float v)
    {
        if(!cells.TryGetValue((x,y),out var list) || u<0 || v<0 ||
            MathF.Abs(u/16-MathF.Round(u/16))>.001f ||
            MathF.Abs(v/16-MathF.Round(v/16))>.001f)return null;
        string key=Key(sheet);
        foreach(var cell in list)
            if(cell.Sheet==key && (int)MathF.Round(u/16)+cell.Columns*(int)MathF.Round(v/16)==cell.Tile)
                return cell.Span;
        return null;
    }
}
