using MapLayer=xTile.Layers.Layer;
using xTile.Tiles;

namespace StardewPBR;

internal static class CliffMouthMap
{
    internal static TileSheet? Match(MapLayer buildings,MapLayer? front,MapLayer? always,int x,int y)
    {
        if(x<1 || x+1>=buildings.LayerWidth || y<3 || y>=buildings.LayerHeight ||
            buildings.Tiles[x-1,y] is not StaticTile {TileIndex:1708} baseTile ||
            baseTile.TileSheet is not {SheetWidth:25} sheet ||
            !ShoreCatalog.Family(sheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))return null;
        static bool Has(MapLayer? layer,int u,int v,int id,TileSheet sheet)=>
            layer!=null && (uint)u<layer.LayerWidth && (uint)v<layer.LayerHeight &&
            layer.Tiles[u,v] is StaticTile tile && tile.TileIndex==id && tile.TileSheet==sheet;
        if(!Has(front,x,y-2,1659,sheet) && !Has(always,x,y-2,1659,sheet))return null;
        for(int row=0;row<3;row++)
            if(!Has(buildings,x-1,y-2+row,1658+25*row,sheet) ||
               !Has(buildings,x+1,y-2+row,1660+25*row,sheet))return null;
        return sheet;
    }
}
