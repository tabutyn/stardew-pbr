using System.Numerics;

namespace StardewPBR;

internal static class RanchChecks
{
    static Structure Build(Design design,int width,int height) =>
        Builder.Make(design,width,height,Designs.Depth(design,width,height,0));

    internal static void Run(Action<bool,string> check)
    {
        check(RanchArt.Matches(Design.MapRanchSilo,-8,-8,23) &&
            RanchArt.Matches(Design.MapRanchWing,0,-1,124) &&
            RanchArt.Matches(Design.MapRanchStable,8,-2,121) &&
            !RanchArt.Matches(Design.MapRanchStable,8,-2,125) &&
            !RanchArt.Matches(Design.MapRanchWing,0,1,149),
            "ranch tile groups keep the actual roof, doors and arch art and leave outside terrain alone");
        var silo=Build(Design.MapRanchSilo,48,128);
        check(silo.Hit(24,2,out _,out _) && !silo.Hit(0,3,out _,out _) &&
            silo.Hit(24,125,out var foot,out _) && foot<=4 &&
            silo.Faces.Any(f=>f.Normal.Y<-.8f) && silo.Faces.Any(f=>f.Normal.Y>.8f),
            "the ranch silo has a curved dome, round brickwork and a grounded sill");
        var barn=Build(Design.MapRanchStable,160,143);
        check(barn.Hit(64,96,out var wall,out _) && wall>35 &&
            barn.Hit(64,116,out var rear,out _) && rear<wall &&
            barn.Hit(80,139,out var pier,out _) && pier<=4 &&
            !barn.Hit(64,135,out _,out _) && !barn.Hit(95,135,out _,out _),
            "two open ranch bays retain their rear walls beyond the thick central pier");
        check(RanchArt.BayFloor(64,18) && RanchArt.BayFloor(95,20) &&
            !RanchArt.BayFloor(80,18) && !RanchArt.BayFloor(64,30),
            "painted dirt belongs to the ranch bay floors without weakening either side of the pier");

        const int width=190,height=180;
        var blockers=new byte[width*height];var owners=new int[blockers.Length];
        var raised=new Dictionary<int,(int Owner,float Bottom)>();
        barn.Stamp(1,10,150,0,width,height,blockers,owners,raised);
        int Front(int x,int y)=>(150-y)*width+10+x;
        check(raised[Front(64,6)].Bottom>30 && raised[Front(95,6)].Bottom>30 &&
            !raised.ContainsKey(Front(80,6)) && blockers[Front(64,25)]>30 &&
            !raised.ContainsKey(Front(64,25)),
            "ranch roofs admit low light through the front bays and stop it at the recessed back wall");

        check(LeahAnnexArt.Match(0,0,1170) && LeahAnnexArt.Match(1,5,1193) &&
            !LeahAnnexArt.Match(3,2,1301) && !LeahAnnexArt.Match(1,2,1193),
            "the cabin annex uses its own roof and walls while a nearby post stays separate");
        var annex=Build(Design.MapLeahAnnex,48,104);
        check(annex.Hit(22,3,out var roof,out _) && roof>40 &&
            annex.Hit(22,100,out var baseZ,out _) && baseZ<5 &&
            annex.Faces.Any(f=>f.Normal.X>.25f && f.Normal.Z>.25f),
            "the cabin annex keeps its forward base and returns to the shared pitched roof");
    }
}
