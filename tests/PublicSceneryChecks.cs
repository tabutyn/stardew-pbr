using System.Numerics;

namespace StardewPBR;

internal static class PublicSceneryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(PublicScenery.FountainTile(2,0,1071) &&
            PublicScenery.FountainTile(4,5,1172) &&
            PublicScenery.FountainTile(1,2,1073) && PublicScenery.FountainTile(2,3,1106) &&
            !PublicScenery.FountainTile(3,2,1073) &&
            Enumerable.Range(1201,6).All(i=>PublicScenery.FountainTile(2,1,i)) &&
            Enumerable.Range(1265,6).All(i=>PublicScenery.FountainTile(2,3,i)) &&
            Enumerable.Range(1233,6).All(i=>PublicScenery.FountainTile(2,2,i)) &&
            new[]{1043,1070,1101,1102}.All(i=>PublicScenery.FountainTile(3,1,i)) &&
            !PublicScenery.FountainTile(1,0,1071) && !PublicScenery.FountainTile(3,5,1172),
            "town fountain anchors match the basin and its native splash cells only");
        var fountain=Builder.Make(Design.MapTownFountain,75,86,52);
        check(fountain.Faces.Any(f=>f.Normal.Z>.95f && f.A.Z is >10 and <20) &&
            fountain.Faces.Any(f=>f.A.X<10 && f.Normal.X<-.7f && f.A.Z>12) &&
            fountain.Faces.Any(f=>f.A.Z>31 && f.Normal.Z>.55f),
            "the fountain has an inset pool below its stone rim and high water jets");
        var nativeBasin=Builder.Make(Design.MapTownFountain,76,87,61);
        check(nativeBasin.Hit(38,86,out float toe,out var wall) && toe<1 && wall.Y>.9f &&
            nativeBasin.Hit(38,69,out float rim,out var top) && rim>17 && top.Z>.99f &&
            nativeBasin.Hit(20,50,out float water,out var pool) && water<rim && pool.Z>.99f &&
            nativeBasin.WorldFaces.Any(f=>!f.CastsShadow && f.A.Z>30) &&
            nativeBasin.WorldFaces.Any(f=>f.CastsShadow && f.A.Z>30),
            "the round stone toe reaches the native base row, with a lower pool and jets that do not block light");
        check(PublicScenery.Ruins.Count(r=>r.Design==Design.MapWoodsColumn)==3 &&
            PublicScenery.Ruins[0].Match(1,2,1141) &&
            !PublicScenery.Ruins[0].Match(0,2,1141) &&
            PublicScenery.Ruins[^1].Match(2,0,1073),
            "the woodland shrine groups the two carved halves and independent relics");
        var upright=Builder.Make(Design.MapWoodsColumn,14,30,12);
        var fallen=Builder.Make(Design.MapWoodsFallenColumn,46,15,12);
        check(upright.Radius.Z>8 && fallen.Radius.Z<6 && fallen.Radius.X>19 &&
            fallen.Faces.Any(f=>Vector3.Dot(f.Normal,Vector3.UnitY)>.6f),
            "upright and fallen woodland pillars keep distinct stone footprints");
    }
}
