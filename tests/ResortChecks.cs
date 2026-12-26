using System.Numerics;

namespace StardewPBR;

internal static class ResortChecks
{
    static Structure Make(Design design,int width,int height)=>
        Builder.Make(design,width,height,Designs.Depth(design,width,height,0));

    internal static void Run(Action<bool,string> check)
    {
        var red=ResortArt.Parts[2];
        var teal=ResortArt.Parts[4];
        check(red.Match(1,0,1293) && teal.Match(1,0,1290) && red.Match(1,3,1389) &&
            !red.Match(0,3,1389) && !teal.Match(1,0,1293),
            "resort parasols take their own canvas and only the matching footing");
        check(ResortArt.PaintOnly(Design.MapResortUmbrella,216,166,95) &&
            ResortArt.PaintOnly(Design.MapResortSeat,105,82,69) &&
            !ResortArt.PaintOnly(Design.MapResortUmbrella,80,55,29) &&
            !ResortArt.PaintOnly(Design.MapResortBar,216,166,95),
            "opaque resort contact paint stays at ground height without flattening the timber");
        var parasol=Make(Design.MapResortUmbrella,44,62);
        check(Enumerable.Range(0,parasol.Depth).Any(y=>parasol.Underside(8,y)>20) &&
            !Enumerable.Range(0,parasol.Depth).Any(y=>parasol.Underside(22,y)>0 &&
                parasol.Column(22,y)<=8) && parasol.Faces.Any(f=>f.Normal.Z>.65f && f.A.Z>28),
            "the parasol casts from the curved raised fabric while the pole is rooted");
        var bar=Make(Design.MapResortBar,96,112);
        var cabana=Make(Design.MapResortCabana,112,112);
        check(Enumerable.Range(0,bar.Depth).Any(y=>bar.Underside(74,y)>22) &&
            Enumerable.Range(12,23).All(y=>cabana.Column(80,y)>20) &&
            bar.Faces.Any(f=>f.Normal.Z>.55f && MathF.Abs(f.Normal.X)>.22f),
            "the open resort bar and enclosed cabana share pitched roofs with different supports");
        var seat=Make(Design.MapResortSeat,15,43);
        check(Enumerable.Range(0,seat.Depth).Any(y=>seat.Underside(8,y)>4) &&
            seat.Faces.Any(f=>f.A.Z>25 && Vector3.Dot(f.Normal,Vector3.UnitY)>.5f),
            "the resort wicker chair has an open seat and upright back");
    }
}
