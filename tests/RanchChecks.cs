using System.Numerics;

namespace StardewPBR;

internal static class RanchChecks
{
    static Structure Build(Design design,int width,int height) =>
        Builder.Make(design,width,height,Designs.Depth(design,width,height,0));

    internal static void Run(Action<bool,string> check)
    {
        CliffBehindRoof(check);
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
        FitStableOutline(check);

        check(LeahAnnexArt.Match(0,0,1170) && LeahAnnexArt.Match(1,5,1193) &&
            !LeahAnnexArt.Match(3,2,1301) && !LeahAnnexArt.Match(1,2,1193),
            "the cabin annex uses its own roof and walls while a nearby post stays separate");
        var annex=Build(Design.MapLeahAnnex,48,104);
        check(annex.Hit(22,3,out var roof,out _) && roof>40 &&
            annex.Hit(22,100,out var baseZ,out _) && baseZ<5 &&
            annex.Faces.Any(f=>f.Normal.X>.25f && f.Normal.Z>.25f),
            "the cabin annex keeps its forward base and returns to the shared pitched roof");
    }

    static void FitStableOutline(Action<bool,string> check)
    {
        const int w=160,h=143;
        var art=new Cutout(w/2,h,w,h);
        var owners=new int[w*h];
        var stable=new Sprite(Kind.Barn,0,0,w,h,Design:Design.MapRanchStable);
        var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),stable};
        var proxies=Proxy.Build(sprites);
        var untrimmed=proxies[1].Mesh!;
        const int x=80,y=90;
        for(int row=0;row<h;row++)
        for(int col=0;col<w;col++)
        {
            if(!untrimmed.Hit(col,row,out _,out _))continue;
            art.Paint(col,row,0xff604030);
            if(col!=x || row!=y)owners[row*w+col]=1;
        }
        var frame=new Frame(w,h,new byte[3*w*h],owners,sprites,Array.Empty<Vector2>());
        frame.World.Paint[1]=art;
        SpriteSkin.Fit(frame,proxies);
        var fitted=proxies[1].Mesh!;
        check(untrimmed.Hit(x,y,out _,out _) && !fitted.Hit(x,y,out _,out _) &&
            fitted.Hit(x+1,y,out _,out _) && fitted.WorldFaces.SequenceEqual(untrimmed.WorldFaces),
            "the stable silhouette leaves visible ground open without thinning the rotated model");
    }

    static void CliffBehindRoof(Action<bool,string> check)
    {
        const int x=RanchArt.CliffFootX,y=RanchArt.CliffFootY;
        int[] rockCourse={467,492,517,542};
        int[] roofCourse={1910,1935,1960,198};
        int Ground(int u,int v)=>u==x && (v==y || v==y+1)?1229:-1;
        int Rock(int u,int v)=>u==x && v>=y-3 && v<=y?rockCourse[v-y+3]:
            v==y && Math.Abs(u-x)==1?543:-1;
        int Roof(int u,int v)=>u==x && v>=y-3 && v<=y?roofCourse[v-y+3]:-1;

        bool covered=RanchArt.CoveredCliffFoot(Ground,Rock,Roof);
        check(covered &&
            !RanchArt.CoveredCliffFoot((_,_)=>-1,Rock,Roof) &&
            !RanchArt.CoveredCliffFoot(Ground,(u,v)=>u==x+1?-1:Rock(u,v),Roof) &&
            !RanchArt.CoveredCliffFoot(Ground,Rock,(u,v)=>v==y-3?-1:Roof(u,v)),
            "the Forest ranch course requires the buried water tile, intact roof and both stone flanks");

        const int w=48,h=144,foot=5;
        var tiles=new TileInfo[w*h/256];
        tiles[foot*3]=tiles[foot*3+2]=new(false,CliffFoot:543);
        tiles[foot*3+1]=new(!covered,CliffFoot:covered?542:0);
        tiles[(foot+1)*3+1]=new(true,WaterZ:-8);
        var owners=new int[w*h];
        for(int row=96;row<112;row++)Array.Fill(owners,1,row*w+16,16);
        var frame=new Frame(w,h,new byte[3*w*h],owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,16,96,16,16)},
            Array.Empty<Vector2>(),Tiles:tiles);
        var terrain=new Scene(frame).Terrain!;
        check(Enumerable.Range(0,w).All(u=>terrain.Level(u,24)==60) &&
            terrain.IsFace(44*w+24) && !terrain.WaterPixels.Contains(95*w+24) &&
            terrain.WaterPixels.Contains(100*w+24),
            "the restored cliff keeps the crest continuous and the next tile available for water");
    }
}
