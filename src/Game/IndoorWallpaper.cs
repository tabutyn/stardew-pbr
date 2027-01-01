using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;

namespace StardewPBR;

internal sealed partial class MapBuildings
{
    internal MapBuildings(GameLocation location):this(location.Map,
        FestivalArt.TownLayout(location.Name,Game1.CurrentEvent?.isFestival==true,location.mapPath.Value)?"Town":location.Name,
        house:location is FarmHouse,animalHouse:location is AnimalHouse,slime:location is SlimeHutch,
        library:location is LibraryMuseum,dungeon:location is MineShaft,standardFarm:location is Farm && Game1.whichFarm==0,
        festivalMap:FestivalArt.Temporary(location.Name,Game1.CurrentEvent?.isFestival==true)){}
}

internal sealed partial class InteriorBuilder
{
    internal InteriorBuilder(GameLocation location,MapBuildings sites):this(location.Map,sites,
        (location as DecoratableLocation)?.wallpaperTiles.ToDictionary(p=>p.Key,
            p=>p.Value.Select(t=>new PaperCell((int)t.X,(int)t.Y,(int)t.Z)).ToArray()),infer:!LocalSky.Cave(location),choices:Capture.Assignments.Choices){}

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

    internal IndoorWall.Span? Mount(StardewValley.Objects.Furniture item)
    {
        if(item.isGroundFurniture())return null;
        var tile=item.TileLocation.ToPoint();
        return mounts.TryGetValue((tile.X,tile.Y),out var span)?span:null;
    }

}
