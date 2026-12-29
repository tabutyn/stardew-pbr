using System.Numerics;
namespace StardewPBR;

internal static class SkyTests
{
    public static void Run(Action<bool,string> check)
    {
        Sky Day(float m,float c=0)=>Sky.At(m,1140,1200,c,c);
        check(Sky.Review==Day(Sky.Minutes(900)) && Sky.Review.Rain==0 && Sky.Review.Night==0 &&
            Sky.Review.Beam.X>.35f && Sky.Review.Direction.X>.45f,
            "outdoor object review has a fixed clear morning sun with angled cast shadows");
        var morning=Day(400);var noon=Day(765);var late=Day(1100);
        var midnight=Day(Sky.Minutes(2400));
        check(Sky.Review.OutdoorExposure==1 && noon.OutdoorExposure==1 &&
            Day(765,1).OutdoorExposure is >0 and <1 && Sky.Interior.OutdoorExposure==0 &&
            midnight.OutdoorExposure==0 && Day(1170).OutdoorExposure==.5f &&
            Day(1169).OutdoorExposure>Day(1171).OutdoorExposure,
            "daylight gain follows cover and local dusk and leaves interiors and night alone");
        check(Sky.Minutes(2510)==1510 && Sky.Minutes(1259)==779,"after-midnight times remain monotonic");
        check(morning.Direction.X>0 && late.Direction.X<0 && noon.Direction.Z>late.Direction.Z,
            "shadows reverse and lengthen after noon");
        var dawn=Day(360);
        check(dawn.Direction.Z<morning.Direction.Z && dawn.Beam.Y*dawn.Direction.Z>.115f &&
            Day(360,1).Beam.Y*Day(360,1).Direction.Z<.02f && Sky.Interior.Beam==Vector3.Zero,
            "opening daylight gives the ground a visible cast shadow while clouds and roofs suppress it");
        check(midnight.Ambient.X<noon.Ambient.X && midnight.Beam.Z>midnight.Beam.X &&
            midnight.Direction.Z>0,"moonlight is cooler and dimmer");
        check(Day(765,1).Beam.Length()<noon.Beam.Length()*.15f && Day(765,1).Rain==1,
            "storm dims directional light");
        check(Day(1170).Beam.Length()<.001f && Vector3.Distance(Day(1169).Horizon,Day(1171).Horizon)<12,
            "horizon and shadow fade at handover");
        check(Sky.At(1100,1010,1080,0,0).Ambient.X<late.Ambient.X,"local seasonal dusk moves the transition");
    }
}
