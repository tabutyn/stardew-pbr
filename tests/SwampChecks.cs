using System.Numerics;

namespace StardewPBR;

internal static class SwampChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(SwampArt.Sheet(@"Maps\witchSwampTiles") && !SwampArt.Sheet("Maps/WitchHutTiles") &&
            SwampArt.ShoreTile(19) && !SwampArt.ShoreTile(14) && !SwampArt.ShoreTile(22) &&
            !SwampArt.PlantInk(38,63,112) && SwampArt.PlantInk(31,80,45) && SwampArt.PlantInk(84,79,67),
            "blue swamp backdrop and shore pieces stay off plant shadows");
        check(SwampArt.HutTile(0,0,80) && SwampArt.HutTile(3,6,111) &&
            !SwampArt.HutTile(2,6,87) && SwampArt.TreeTile(1,4,71) &&
            !SwampArt.TreeTile(1,4,70) && SwampArt.SaplingTile(0,1,22),
            "hut steps and wet tree roots own only their aligned atlas pieces");
        var house=Builder.Make(Design.MapSwampHut,112,112,69);
        check(house.Column(56,32)>56 && house.Column(56,65)<15 &&
            house.Column(56,65)>0 && house.Column(0,1)==0 &&
            house.Faces.Any(f=>MathF.Abs(f.Normal.X)>.25f && MathF.Abs(f.Normal.Y)>.35f &&
                MathF.Abs(f.Normal.Z)<.01f),
            "moss roof overhangs a rounded stone wall and short grounded steps");
        var tree=Builder.Make(Design.MapSwampTree,32,80,25);
        check(tree.Column(16,12)>50 && tree.Column(6,12)>15 &&
            tree.Faces.Any(f=>f.A.Z<11 && f.B.Z<11 && f.Normal.Z>.2f && f.A.X<8) &&
            Enumerable.Range(0,tree.Depth).Any(y=>tree.Underside(6,y)>24),
            "the swamp crown, narrow trunk and spreading roots have different volumes");
        check(SwampArt.ShrineTile(Design.MapWitchShrineCenter,0,1,115) &&
            SwampArt.ShrineTile(Design.MapWitchShrineLeft,0,0,74) &&
            SwampArt.ShrineTile(Design.MapWitchShrineRight,1,3,97) &&
            !SwampArt.ShrineTile(Design.MapWitchShrineCenter,0,0,114),
            "three shrine props omit surrounding wall lamps and floor art");
        var shrine=Builder.Make(Design.MapWitchShrineCenter,48,48,20);
        var pot=Builder.Make(Design.MapWitchCauldron,32,32,19);
        check(shrine.Column(24,8)>shrine.Column(6,8) && shrine.Column(24,3)>0 &&
            pot.Column(16,9)<pot.Column(5,9) && pot.Column(16,9)>0,
            "shrine has a grounded plinth and the cauldron has a recessed bowl");
    }
}
