using System.Numerics;

namespace StardewPBR;

internal static class IceFestivalChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(FestivalArt.Temporary("Temp",true) && !FestivalArt.Temporary("Temp",false) &&
            !FestivalArt.Temporary("Farm",true) && FestivalArt.EventSheet(@"Maps\Festivals") &&
            !FestivalArt.EventSheet("Maps/Festivals_backup"),
            "native temporary festivals use their event sheet and unrelated temporary scenes stay unclaimed");
        check(IceFestivalArt.Native(true,877,1006) && !IceFestivalArt.Native(false,877,1006) &&
            IceFestivalArt.Tile(Design.MapIceDome,3,3,803) &&
            IceFestivalArt.Tile(Design.MapIceStand,1,0,980) &&
            !IceFestivalArt.Tile(Design.MapIceDome,3,3,841),
            "the seasonal shop authenticates ice architecture without claiming frozen ground tiles");
        check(FlowerFestivalArt.Native(true,12,140) && !FlowerFestivalArt.Native(true,877,1006) &&
            FlowerFestivalArt.Tile(Design.MapFlowerBanquet,1,0,138) &&
            FlowerFestivalArt.Tile(Design.MapFlowerPicnic,1,1,3),
            "flower dance geometry recognizes the buffet and extra second-year café tables");
        var dome=Builder.Make(Design.MapIceDome,64,64,53);
        var merchant=Builder.Make(Design.MapIceMerchant,64,80,53);
        var center=dome.Column(32,27);
        check(center>24 && dome.Column(2,27)<center &&
            dome.Underside(32,27)>17 && dome.SeparateShadowParts,
            "the ice dome curves up over a hollow rather than forming a wall or solid mound");
        var lit=dome.WorldFaces.Where(f=>f.A.Y>-12 && f.B.Y>-12 && f.C.Y>-12 &&
            MathF.Abs(f.A.X-32)<7 && MathF.Abs(f.B.X-32)<7 && MathF.Abs(f.C.X-32)<7).ToArray();
        check(lit.Length>0 && lit.All(f=>MathF.Min(f.A.Z,MathF.Min(f.B.Z,f.C.Z))>15) &&
            merchant.Column(32,51)>12,
            "the doorway remains open to the ice floor while the merchant has a separate serving counter");
        var snowman=Builder.Make(Design.MapIceSnowman,16,32,12);
        var snow=Builder.Make(Design.MapIceSnowPile,16,32,12);
        check(snow.Column(8,6)<snowman.Column(8,6) && !IceFestivalArt.Tile(Design.MapIceSnowman,0,0,806),
            "the bare snow figure does not inherit the hat of the taller sculpture");
        var statue=Builder.Make(Design.MapIceCastle,32,48,20);
        check(statue.Center.Z>14 && statue.Column(15,7)>statue.Column(15,18) &&
            IceFestivalArt.FishingSurface(905) && IceFestivalArt.FishingSurface(938) &&
            !IceFestivalArt.FishingSurface(904) && !IceFestivalArt.FishingSurface(939),
            "castle turrets have distinct heights and fishing hole overlays supply no upright geometry");
    }
}
