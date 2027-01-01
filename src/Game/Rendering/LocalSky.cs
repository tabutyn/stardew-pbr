using StardewValley;

namespace StardewPBR;

internal static class LocalSky
{
    internal static double Seconds=>Game1.currentGameTime?.TotalGameTime.TotalSeconds??0;
    internal static int? PreviewTime=>RenderSettings.Current.TimeAt(Seconds);
    internal static bool Animating=>RenderSettings.Current.Sweeping ||
        RenderSettings.Current.Transition is {} t && Seconds<=t.Start+t.Duration+.08;
    internal static float GameMinutes=>Sky.Minutes(Game1.timeOfDay)+
        Math.Clamp(10f*Game1.gameTimeInterval/Math.Max(1,Game1.realMilliSecondsPerGameTenMinutes),0,10);

    internal static bool Cave(GameLocation here)
    {
        if(here is StardewValley.Locations.MineShaft or StardewValley.Locations.VolcanoDungeon)return true;
        string path=here.mapPath.Value;
        return here.Name=="Mine" ||
            DungeonArt.FixedCave(path) || DungeonArt.CompactCave(path) || DungeonArt.Lair(path) ||
            string.Equals(path?.Replace('\\','/'),"Maps/MasteryCave",StringComparison.OrdinalIgnoreCase);
    }
    public static Sky Read(GameLocation here)
    {
        var preview=PreviewTime;
        if(Cave(here))return Sky.Cave(preview);
        if(!here.IsOutdoors)
        {
            return Outside(Game1.getFarm(),preview).Inside();
        }
        return Outside(here,preview);
    }
    static Sky Outside(GameLocation here,int? preview)
    {
        float cloud=here.IsLightningHere()?1:here.IsRainingHere()||here.IsGreenRainingHere()?.9f:
            here.IsSnowingHere()?.78f:here.IsDebrisWeatherHere()?.35f:0;
        if(RenderSettings.Current.SolarTime(Seconds) is double time)
            return Sky.At((float)time,Sky.Minutes(Game1.getStartingToGetDarkTime(here)),
                Sky.Minutes(Game1.getTrulyDarkTime(here)),0,0) with {PreviewMinutes=preview};
        return Sky.Outdoor(GameMinutes,Sky.Minutes(Game1.getStartingToGetDarkTime(here)),
            Sky.Minutes(Game1.getTrulyDarkTime(here)),cloud,here.IsRainingHere()||here.IsGreenRainingHere()?1:0,preview);
    }
}
