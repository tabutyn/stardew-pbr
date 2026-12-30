using StardewValley;

namespace StardewPBR;

internal static class LocalSky
{
    internal static double Seconds=>Game1.currentGameTime?.TotalGameTime.TotalSeconds??0;
    internal static int? PreviewTime=>RenderSettings.Current.TimeAt(Seconds);

    public static Sky Read(GameLocation here)
    {
        if(!here.IsOutdoors)return Sky.Interior;
        var preview=PreviewTime;
        if(ReviewWeather.Active(here))return preview.HasValue?
            Sky.Outdoor(Sky.Minutes(Sky.ReviewTime),Sky.Minutes(1900),Sky.Minutes(2000),0,0,preview):Sky.Review;
        float cloud=here.IsLightningHere()?1:here.IsRainingHere()||here.IsGreenRainingHere()?.9f:
            here.IsSnowingHere()?.78f:here.IsDebrisWeatherHere()?.35f:0;
        float minutes=Sky.Minutes(Game1.timeOfDay)+Math.Clamp(Game1.gameTimeInterval/700f,0f,10f);
        return Sky.Outdoor(minutes,Sky.Minutes(Game1.getStartingToGetDarkTime(here)),
            Sky.Minutes(Game1.getTrulyDarkTime(here)),cloud,here.IsRainingHere()||here.IsGreenRainingHere()?1:0,preview);
    }
}
