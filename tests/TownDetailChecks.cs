using StardewPBR;

internal static class TownDetailChecks
{
    static Structure Build(Design d,int w,int h)=>Builder.Make(d,w,h,Designs.Depth(d,w,h,0));

    internal static void Run(Action<bool,string> check)
    {
        var bed=Build(Design.TownPlanter,64,48);
        check(Enumerable.Range(3,42).All(x=>bed.Hit(x,21,out var z,out var n) && z==11 && n.Z>.99f)
            && bed.Column(56,31)==0 && bed.Column(38,31)>0,
            "the Town flower bed keeps one continuous contact until the shorter east end");
        var bench=Build(Design.TownBench,32,32);
        var side=Build(Design.TownSideBench,16,48);
        check(bench.Underside(16,7)>6 && bench.Underside(2,7)==0 &&
            side.Column(3,10)==18 && side.Column(10,10)==12 && side.Underside(10,10)>7,
            "both orientations of park bench keep air below seats and legs on the path");
        var rail=Build(Design.TownPost,16,96);
        check(rail.Column(8,1)>18 && rail.Column(8,8)==15 && rail.ColumnGap(8,8).Contains(9) &&
            rail.Column(8,75)>18 && TownDetails.ReviewKey(Design.TownPost)==Design.TownRail,
            "both cemetery rails cross the side run with shadow gaps between rooted posts");
        var pickets=Build(Design.TownPanel,16,32);
        check(pickets.Column(4,2)>25 && pickets.Column(12,2)>25 && pickets.Column(8,2)<24 &&
            Build(Design.TownShort,16,32).Column(1,2)==0 && Build(Design.TownEnd,16,32).Column(15,2)==0,
            "wooden fence corners end on their actual side of the tile");
        check(Build(Design.TownSewer,32,32).Column(15,15)==1 &&
            Build(Design.TownGrave,16,32).Column(8,3)>22 && Build(Design.TownGraveSide,16,32).Column(8,4)>18,
            "the sewer lid lies flat while headstones stand on their narrow feet");
        var tire=Build(Design.TownTire,16,16);
        check(tire.Column(8,6)==0 && tire.Column(2,6)==4 && tire.Column(13,6)==4,
            "the tire's horizontal ring casts no shadow in the center");
        var span=Build(Design.TownBridge,128,32);
        check(TownDetails.BridgeTile(0,0,972) && TownDetails.BridgeTile(7,1,1013) &&
            !TownDetails.BridgeTile(3,0,975) && span.Underside(32,8)>11 &&
            span.Underside(96,8)>11 && span.Underside(64,8)==0,
            "both bridge fronts share open spans and a solid central foot");
        var duct=Build(Design.TownBoiler,80,48);
        check(duct.Underside(28,13)>20 && duct.Column(28,13)>30 &&
            duct.Faces.Any(f=>f.Normal.Z>.4f && f.Normal.Y>.4f && f.A.X<40),
            "the smith's duct is round and passes light below its collars");
        var van=Build(Design.MapMarketVan,64,128);
        check(van.Hit(9,80,out _,out _) && van.Hit(55,80,out _,out _) &&
            van.Hit(28,98,out float hood,out var flat) && hood==21 && flat.Z>.99f &&
            van.Hit(30,55,out _,out var roof) && roof.Z>.99f && !van.Hit(4,40,out _,out _) &&
            van.Hit(26,64,out _,out var front) && front.Y>.99f,
            "the narrow Joja cargo roof, paired mirrors and level hood match their native pixels");
        var market=Build(Design.MapMarket,192,156);
        check(market.Hit(19,105,out _,out var left) && left.X<-.65f && left.Y>.65f &&
            market.Hit(48,107,out _,out var v) && v.X>.65f && v.Y>.65f &&
            !TownDetails.MarketInk(14,935) && !TownDetails.MarketInk(177,935) &&
            TownDetails.MarketInk(8,935) && TownDetails.MarketInk(184,935),
            "diagonal shopfront panels and triangular notch retain the paving on both sides");
        check(ModelLights.Emits(Design.MapMarket) && ModelLights.Lamps(Design.MapMarket).Count()==2 &&
            TownDetails.JoinBoard(116,969) && !TownDetails.JoinBoard(116,967) &&
            Build(Design.MapTownBin,16,32).Hit(11,13,out _,out var lid) && lid.Z>.99f,
            "two Joja lights, a separate recruitment board, and a flat town bin lid");
        var sam=Build(Design.MapSamHouse,128,164);
        var haley=Build(Design.MapHaleyHouse,127,159);
        check(sam.Hit(40,35,out _,out var slope) && slope.Z>.6f && sam.Hit(40,13,out _,out var stack) &&
            MathF.Abs(stack.Z)<.01f && sam.Hit(77,153,out _,out var wall) && wall.Y>.99f,
            "Sam's vertical chimney ends in the pitched roof above a flush wall");
        check(haley.Hit(116,13,out _,out var cap) && cap.Z>.99f &&
            MachinePaint.MetalTexel(Design.MapHaleyHouse,127,24,59) &&
            !MachinePaint.MetalTexel(Design.MapHaleyHouse,127,36,59) &&
            !MachinePaint.MetalTexel(Design.MapHaleyHouse,127,27,67) &&
            MachinePaint.MetalTexel(Design.MapHaleyHouse,127,29,67),
            "the sun has a limited brass finish and the wide chimney has a top face");
        var saloon=Build(Design.MapSaloon,112,144);
        check(saloon.Hit(89,131,out float stair,out var step) && MathF.Abs(stair-6)<.001f && step.Z>.99f &&
            saloon.Hit(50,116,out var near,out _) && saloon.Hit(76,116,out var far,out _) && MathF.Abs(near-far)<.001f &&
            saloon.Hit(86,116,out var door,out _) && door<near,
            "the Stardrop Saloon has a level stair at the inset door and a single front plane");
        check(TownStreet.Stops.Length>=45 &&
            Enum.GetValues<Design>().Where(TownDetails.Model).All(d=>
                TownStreet.Stops.Any(stop=>stop.Id=="town:"+TownDetails.ReviewKey(d))),
            "every new Town model has a reachable review key");
    }
}
