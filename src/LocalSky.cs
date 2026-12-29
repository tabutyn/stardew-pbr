using StardewValley;

namespace StardewPBR;

internal static class LocalSky
{
    public static Sky Read(GameLocation here)
    {
        if(!here.IsOutdoors)return Sky.Interior;
        if(ReviewWeather.Active(here))return Sky.Review;
        float cloud=here.IsLightningHere()?1:here.IsRainingHere()||here.IsGreenRainingHere()?.9f:
            here.IsSnowingHere()?.78f:here.IsDebrisWeatherHere()?.35f:0;
        float minutes=Sky.Minutes(Game1.timeOfDay)+Math.Clamp(Game1.gameTimeInterval/700f,0f,10f);
        return Sky.At(minutes,Sky.Minutes(Game1.getStartingToGetDarkTime(here)),
            Sky.Minutes(Game1.getTrulyDarkTime(here)),cloud,here.IsRainingHere()||here.IsGreenRainingHere()?1:0);
    }
}
