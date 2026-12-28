using StardewPBR;

internal static class TownFormChecks
{
    static Structure Build(Design design,int w,int h)=>
        Builder.Make(design,w,h,Designs.Depth(design,w,h,0));

    internal static void Run(Action<bool,string> check)
    {
        var sam=Build(Design.MapSamHouse,128,164);
        check(sam.Hit(52,3,out _,out _) && !sam.Hit(12,14,out _,out _) &&
              sam.Hit(35,159,out _,out _) && sam.Hit(35,163,out _,out var sill) && sill.Y>.99f,"Sam's steep roof narrows at the ridge and the facade meets its sill");
        var haley=Build(Design.MapHaleyHouse,127,159);
        check(haley.Hit(22,11,out _,out _) && haley.Hit(83,6,out _,out _) && !haley.Hit(47,10,out _,out _)
            && haley.Hit(87,156,out _,out _) && !haley.Hit(49,155,out _,out _),
            "Haley's two roofs meet in a valley, with a separate raised planter");
        var alex=Build(Design.MapAlexHouse,142,159);
        check(alex.Hit(55,3,out _,out _) && !alex.Hit(130,26,out _,out _) && alex.Hit(130,83,out _,out _),
            "Alex's right-hand wing sits below the main roof");
        var mayor=Build(Design.MapMayorHouse,144,223);
        check(mayor.Column(23,65)>50 && mayor.Column(72,65)>50 &&
              mayor.Column(45,62)>45 && mayor.Column(4,80)==0,
            "the Mayor's porch has an independent projection above the entry");
        var blacksmith=Build(Design.MapBlacksmith,80,127);
        check(blacksmith.Hit(38,9,out _,out _) && !blacksmith.Hit(77,28,out _,out _) &&
              blacksmith.Hit(33,116,out _,out _) && blacksmith.Hit(66,16,out _,out var flue) && flue.Z>.99f,
            "forge keeps its own five tile gable and the chimney cap, separate from the pipe");
        var beach=Build(Design.MapBeachCabin,80,112);
        check(beach.Hit(39,7,out _,out _) && !beach.Hit(5,15,out _,out _) &&
              beach.Hit(39,107,out _,out _),
            "Elliott's cabin has tapered rear eaves and a grounded timber front");
    }
}
