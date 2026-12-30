using StardewValley;

namespace StardewPBR;

internal static class LocalSky
{
    internal static double Seconds=>Game1.currentGameTime?.TotalGameTime.TotalSeconds??0;
    internal static int? PreviewTime=>RenderSettings.Current.TimeAt(Seconds);
    internal static float GameMinutes=>Sky.Minutes(Game1.timeOfDay)+
        Math.Clamp(10f*Game1.gameTimeInterval/Math.Max(1,Game1.realMilliSecondsPerGameTenMinutes),0,10);

    internal static bool Cave(GameLocation here)
    {
        if(here is StardewValley.Locations.MineShaft or StardewValley.Locations.VolcanoDungeon)return true;
        var visit=ReviewYard.CliffSource(here.Name);
        string path=visit?.Asset??here.mapPath.Value;
        return visit?.Dungeon==true || (visit?.Region??here.Name)=="Mine" ||
            DungeonArt.FixedCave(path) || DungeonArt.CompactCave(path) || DungeonArt.Lair(path) ||
            MasteryCaveArt.Native(path);
    }
    public static Sky Read(GameLocation here)
    {
        var preview=PreviewTime;
        if(Cave(here))return Sky.Cave(preview);
        if(!here.IsOutdoors)
        {
            bool study=ReviewYard.Study(here,out bool closed);
            Sky light=Outside(ReviewWeather.Active(here)?here:Game1.getFarm(),preview);
            return light.Inside(study,closed);
        }
        return Outside(here,preview);
    }
    static Sky Outside(GameLocation here,int? preview)
    {
        // The temporary yard pauses the day for inventory safety. Use
        // the actual time of entry when there is no explicit sun preview.
        if(ReviewWeather.Active(here))return Sky.Outdoor(Sky.Minutes(Game1.timeOfDay),1140,1200,0,0,preview);
        float cloud=here.IsLightningHere()?1:here.IsRainingHere()||here.IsGreenRainingHere()?.9f:
            here.IsSnowingHere()?.78f:here.IsDebrisWeatherHere()?.35f:0;
        return Sky.Outdoor(GameMinutes,Sky.Minutes(Game1.getStartingToGetDarkTime(here)),
            Sky.Minutes(Game1.getTrulyDarkTime(here)),cloud,here.IsRainingHere()||here.IsGreenRainingHere()?1:0,preview);
    }
}
