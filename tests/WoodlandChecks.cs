namespace StardewPBR;

internal static class WoodlandChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(WoodlandArt.Sheet(@"Maps\winter_outdoorsTileSheet2") &&
            !WoodlandArt.Sheet("Maps/spring_outdoorsTileSheet") &&
            WoodlandArt.Tile(Design.MapRaccoonStump,3,4,307) &&
            WoodlandArt.Tile(Design.MapRaccoonHouse,3,4,314) &&
            !WoodlandArt.Tile(Design.MapRaccoonStump,3,4,314),
            "fallen and restored raccoon sites match different seasonal atlas blocks");
        check(WoodlandArt.Tile(Design.MapLeoTreehouse,3,6,213) &&
            WoodlandArt.Tile(Design.MapLeoTreehouse,1,5,193) &&
            !WoodlandArt.Tile(Design.MapLeoTreehouse,0,5,192) &&
            !WoodlandArt.Tile(Design.MapLeoTreehouse,3,7,229),
            "Leo's treehouse claims its doorway and branches without neighboring rock or ground");
        var stump=Builder.Make(Design.MapRaccoonStump,112,96,52);
        var house=Builder.Make(Design.MapRaccoonHouse,112,96,52);
        check(stump.Column(55,23)>stump.Column(9,35)+20 &&
            house.Column(76,14)>stump.Column(76,14)+10 &&
            house.Column(56,49)>0 && stump.Column(56,49)==0,
            "the restored stump keeps rounded heartwood and gains a chimney and two short steps");
        check(stump.Column(93,stump.Depth-11)>6 &&
            stump.Column(106,stump.Depth-5)<5 && stump.Column(93,stump.Depth-24)==0,
            "roots taper toward their ends and leave the wedge between their paths open");
        var tree=Builder.Make(Design.MapLeoTreehouse,112,112,59);
        check(tree.Column(54,31)>tree.Column(5,31)+15 &&
            tree.Column(54,53)>4 && tree.Underside(14,29)>15,
            "Leo's high canopy clears the ground outside the central trunk and roots");
    }
}
