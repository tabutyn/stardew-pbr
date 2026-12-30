using StardewPBR;

internal static class RegionalFormChecks
{
    static Structure Build(Design design,int w,int h)=>
        Builder.Make(design,w,h,Designs.Depth(design,w,h,0));

    internal static void Run(Action<bool,string> check)
    {
        var tower=Build(Design.MapWizardTower,64,190);
        check(tower.Hit(32,27,out _,out _) && !tower.Hit(10,40,out _,out _) &&
              tower.Faces.Any(f=>f.Normal.X>.60f && f.Normal.Y>.3f) &&
              tower.Faces.Any(f=>f.Normal.X<-.60f && f.Normal.Y>.3f),
            "the wizard roof narrows above a genuinely round tower");
        var cabin=Build(Design.MapLeahCabin,80,80);
        check(cabin.Hit(42,2,out _,out _) && cabin.Hit(56,78,out _,out _) &&
              cabin.Faces.Any(f=>f.Normal.X>.2f && f.Normal.Z>.2f),
            "Leah's cabin roofs the full siding and keeps its rightward slope");
        var shop=Build(Design.MapCarpenter,156,185);
        var garage=Build(Design.MapCarpenterGarage,96,96);
        check(garage.Hit(48,15,out float roof,out _) && garage.Hit(48,81,out float door,out _) &&
            roof>door+25 && garage.Faces.Any(f=>f.Normal.Z>.8f && f.Normal.Y>.1f),
            "the garage roof slopes behind the shutter on a separate, shallow foundation");
        check(shop.Hit(43,27,out _,out _) && shop.Hit(110,120,out _,out _) &&
              !shop.Hit(144,30,out _,out _),
            "the carpenter's projecting lower gable has an independent rear annex");
        var guild=Build(Design.MapAdventureGuild,112,153);
        check(guild.Hit(13,149,out _,out _) && guild.Hit(95,149,out _,out _) &&
              !guild.Hit(57,151,out _,out _),"guild posts follow the two short bases around the entry");
        var spa=Build(Design.MapSpa,252,181);
        check(spa.Hit(126,15,out var ridge,out var top) && ridge>60 && top.Z>.7f &&
              !spa.Hit(0,6,out _,out _) && spa.Hit(222,170,out _,out _),
            "the spa has a roof above the courtyard and a separate low front wing");
    }
}
