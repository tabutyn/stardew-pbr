using System.Numerics;

namespace StardewPBR;

internal static class DesertArchitectureChecks
{
    static Structure Build(Design shape,int width,int height) =>
        Builder.Make(shape,width,height,Designs.Depth(shape,width,height,0));

    internal static void Run(Action<bool,string> check)
    {
        check(DesertArt.FromFoot(148) is {Model:Design.MapCactusTall} cactus &&
            cactus.Match(0,0,116) && !cactus.Match(1,0,117) &&
            DesertArt.FromFoot(19) is {Model:Design.MapDesertSkull} skull &&
            skull.Match(1,0,4) && skull.Match(1,1,20) && !skull.Match(1,1,19) &&
            DesertArt.FromFoot(121)==null,
            "desert prop anchors reject unrelated atlas and cliff tiles");
        check(DesertArt.SolidInk(252,243,236,254) && DesertArt.SolidInk(41,12,25,255) &&
            !DesertArt.SolidInk(41,12,25,105) && !DesertArt.SolidInk(60,20,33,167),
            "translucent desert contact shadows do not become geometry");
        check(DesertArt.CavernTile(1,0,222) && DesertArt.CavernTile(0,3,269) &&
            !DesertArt.CavernTile(1,2,254) && !DesertArt.CavernTile(2,3,270),
            "the desert cavern groups its native arch and leaves the entrance corridor clear");
        var cavern=Build(Design.MapDesertCavern,48,64);
        check(cavern.Hit(8,51,out _,out _) && cavern.Hit(40,51,out _,out _) &&
            !cavern.Hit(24,51,out _,out _) &&
            Enumerable.Range(0,cavern.Depth).Count(y=>cavern.Underside(24,y)>20)>8,
            "the desert cavern has two grounded sides and passes low light below its lintel");
        var palm=Build(Design.MapDesertPalm,48,78);
        check(palm.Hit(24,73,out var root,out _) && root<8 &&
            palm.Faces.Any(p=>p.A.X<7 && p.A.Z>30) &&
            palm.Faces.Any(p=>p.A.X>41 && p.A.Z>30) &&
            palm.Faces.Any(p=>p.Normal.Z<-.55f && p.A.Z>30),
            "desert palm foliage has real fronds and underside above a seated trunk");
        var tall=Build(Design.MapCactusTall,15,40);
        var shortStem=Build(Design.MapCactusLow,15,29);
        check(tall.Faces.Any(p=>p.A.X>11 && p.A.Z>11) &&
            shortStem.Faces.Any(p=>p.A.X<4 && p.A.Z>8) &&
            tall.Faces.Any(p=>p.Normal.Y<-.82f),
            "opposite cactus arms emerge from the sides of a round stem");
        var rib=Build(Design.MapDesertRibHigh,11,39);
        check(rib.Faces.Any(p=>p.Normal.X<-.65f) && rib.Faces.Any(p=>p.Normal.X>.65f) &&
            rib.Faces.Max(p=>p.A.Z)>26 && rib.Radius.Y>2,
            "desert fossil ribs curve in depth instead of shading as flat tiles");

        var bench=Build(Design.MapDesertBench,30,21);
        const int w=48,h=48;
        var blockers=new byte[w*h];var owners=new int[w*h];
        var raised=new Dictionary<int,(int Owner,float Bottom)>();
        bench.Stamp(1,8,32,0,w,h,blockers,owners,raised);
        check(raised.TryGetValue(29*w+23,out var seat) && seat.Bottom>2 &&
            blockers[29*w+23]>seat.Bottom && !raised.ContainsKey(29*w+11),
            "desert benches pass low light under the seat and have grounded legs");
    }
}
