using xTile.Tiles;
namespace StardewPBR;

internal static class MapAnchors
{
    internal static bool VineWall(xTile.Layers.Layer layer,int x,int y)
    {
        if(y<3 || (uint)y>=layer.LayerHeight || (uint)x>=layer.LayerWidth ||
            layer.Tiles[x,y] is not {TileIndex:542 or 543} foot || foot.TileSheet.SheetWidth!=25 ||
            !ShoreCatalog.Family(foot.TileSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) ||
            layer.Tiles[x,y-3] is not { } cap || cap.TileSheet!=foot.TileSheet ||
            layer.Tiles[x,y-2] is not { } upper || layer.Tiles[x,y-1] is not { } lower ||
            upper.TileSheet!=lower.TileSheet || upper.TileSheet.SheetWidth!=32 ||
            !IslandArt.IsSheet(upper.TileSheet.ImageSource))return false;
        return CliffArt.VineCourse(cap.TileIndex,upper.TileIndex,lower.TileIndex,foot.TileIndex);
    }

    internal static string Anchor(Tile tile)=>tile.Properties.TryGetValue("Action",out var value) ||
        tile.TileIndexProperties.TryGetValue("Action",out value)?value?.ToString()??"":"";
}
