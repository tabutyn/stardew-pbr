using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;

namespace StardewPBR;

internal sealed partial class MapBuildings
{
    internal MapBuildings(GameLocation location):this(location.Map,
        FestivalArt.TownLayout(location.Name,Game1.CurrentEvent?.isFestival==true,location.mapPath.Value)?"Town":location.Name,
        house:location is FarmHouse,slime:location is SlimeHutch,
        library:location is LibraryMuseum,dungeon:location is MineShaft,standardFarm:location is Farm && Game1.whichFarm==0,
        festivalMap:FestivalArt.Temporary(location.Name,Game1.CurrentEvent?.isFestival==true)){}
}

internal sealed partial class InteriorBuilder
{
    internal InteriorBuilder(GameLocation location,MapBuildings sites,WorldGeometry world):this(location.Map,sites,
        (location as DecoratableLocation)?.wallpaperTiles.ToDictionary(p=>p.Key,
            p=>p.Value.Select(t=>new PaperCell((int)t.X,(int)t.Y,(int)t.Z)).ToArray()),infer:!LocalSky.Cave(location),choices:Capture.Assignments.Choices,authoring:world){}

    internal IndoorWall.Span? Mount(StardewValley.Objects.Furniture item)
    {
        if(item.isGroundFurniture())return null;
        var tile=item.TileLocation.ToPoint();
        return mounts.TryGetValue((tile.X,tile.Y),out var span)?span:null;
    }

}
