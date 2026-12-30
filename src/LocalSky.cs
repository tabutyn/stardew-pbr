using StardewValley;

namespace StardewPBR;

internal static class LocalSky
{
    internal static double Seconds=>Game1.currentGameTime?.TotalGameTime.TotalSeconds??0;
    internal static int? PreviewTime=>RenderSettings.Current.TimeAt(Seconds);

    public static Sky Read(GameLocation here)
    {
        var preview=PreviewTime;
        if(!here.IsOutdoors)
        {
            bool study=ReviewYard.Study(here,out bool closed);
            Sky light=ReviewWeather.Active(here)?Sky.Outdoor(Sky.Minutes(Sky.ReviewTime),1140,1200,0,0,preview)
                :Outside(Game1.getFarm(),preview);
            return light.Inside(study,closed);
        }
        return Outside(here,preview);
    }
    static Sky Outside(GameLocation here,int? preview)
    {
        if(ReviewWeather.Active(here))return preview.HasValue?
            Sky.Outdoor(Sky.Minutes(Sky.ReviewTime),Sky.Minutes(1900),Sky.Minutes(2000),0,0,preview):Sky.Review;
        float cloud=here.IsLightningHere()?1:here.IsRainingHere()||here.IsGreenRainingHere()?.9f:
            here.IsSnowingHere()?.78f:here.IsDebrisWeatherHere()?.35f:0;
        float minutes=Sky.Minutes(Game1.timeOfDay)+Math.Clamp(Game1.gameTimeInterval/700f,0f,10f);
        return Sky.Outdoor(minutes,Sky.Minutes(Game1.getStartingToGetDarkTime(here)),
            Sky.Minutes(Game1.getTrulyDarkTime(here)),cloud,here.IsRainingHere()||here.IsGreenRainingHere()?1:0,preview);
    }
}
