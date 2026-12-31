using StardewValley;

namespace StardewPBR;

internal static partial class MapTerrain
{
    // Read complete cliff stacks directly from the map, including cells
    // hidden behind foreground trees and buildings in the art camera.
    internal static void ReadTiles(this MapGeometry terrain,GameLocation location,MapWindow area)
    {
        foreach(var layer in location.Map.Layers)
        {
            if(layer.Id=="Paths")continue;
            int left=area.X/16,top=area.Y/16;
            for(int y=top;y<Math.Min(layer.LayerHeight,top+area.Height/16);y++)
            for(int x=left;x<Math.Min(layer.LayerWidth,left+area.Width/16);x++)
                if(layer.Tiles[x,y] is { } cell && cell.TileSheet.SheetWidth==25 &&
                   cell.TileSheet.ImageSource.Contains("outdoor",StringComparison.OrdinalIgnoreCase))
                    terrain.Register(cell.TileIndex,x-left,y-top);
        }
    }

    internal static bool ForestBluffs(GameLocation location)
    {
        if(ReviewYard.CliffSource(location.Name)?.Source!="Forest" &&
           (location.Name!="Forest" || TerrainMapKey.From(location.mapPath.Value,location.Name).Value!="maps/forest"))
            return false;
        var layer=location.Map.GetLayer("Buildings");
        return layer!=null && layer.LayerWidth*16==ForestLines.Size && layer.LayerHeight*16==ForestLines.Size &&
            ForestLines.Matches((x,y)=>Stone(Cell(layer,x,y)));
    }

    internal static TileInfo[] Read(GameLocation location,int width,int height,int originX,int originY,Action<string>? warn,out bool fixedTerraces,bool gorge=false)=>
        ReadSprites(location,width,height,originX,originY,warn,out fixedTerraces,gorge,null);

    internal static TileInfo[] ReadSprites(GameLocation location,int width,int height,int originX,int originY,
        Action<string>? warn,out bool fixedTerraces,bool gorge,TerrainSpriteMap? sprites)
    {
        var source=new Source(location.Map,location.Name,location.NameOrUniqueName,location.mapPath.Value,
            location.isWaterTile,p=>location.isTilePassable(p),ReviewYard.CliffSource(location.Name),
            ReviewYard.IsReviewMap(location.Name),location is Farm,location is Farm && Game1.whichFarm==3,
            location is StardewValley.Locations.IslandNorth,location is StardewValley.Locations.IslandSouth,
            location is StardewValley.Locations.IslandWest,location is StardewValley.Locations.VolcanoDungeon);
        return ReadSprites(source,width,height,originX,originY,warn,out fixedTerraces,gorge,sprites);
    }
}
