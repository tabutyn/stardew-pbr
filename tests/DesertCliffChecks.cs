using System.Numerics;

namespace StardewPBR;

internal static class DesertCliffChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var atlas=new Dictionary<(int,int),int>{{(9,36),19},{(10,36),20}};
        for(int x=DesertCliff.FossilLeft;x<=DesertCliff.FossilRight;x++)
        {
            int column=x==DesertCliff.FossilRight?3:1+x%2;
            for(int row=0;row<4;row++)
                atlas[(x,DesertCliff.FossilToe-3+row)]=119+row*16+column;
        }
        atlas[(10,43)]=41;
        int Cell(int x,int y)=>atlas.GetValueOrDefault((x,y),-1);
        check(DesertCliff.FossilSite(Cell),"four native courses identify a single fossil terrace");
        atlas[(7,42)]=15;
        check(!DesertCliff.FossilSite(Cell) && !DesertCliff.Foot(41,153,130,120),
            "mismatched desert rock never elevates a replacement map");

        check(DesertCliff.FossilRim(11,33,74) && !DesertCliff.FossilRim(10,33,74) &&
            !DesertCliff.FossilRim(11,33,148) && !DesertCliff.FossilRim(11,44,74),
            "only the authored fossil rim becomes part of the sidewall");
        var broad=View(new(32,432,192,288));
        var upper=View(new(48,464,144,208));
        var lower=View(new(48,672,144,48));
        Vector3 World(Scene scene,int x,int y)
        {
            var area=scene.Frame.Area;
            return scene.Pick(x-area.X,y-area.Y).Point+new Vector3(area.X,area.Y,0);
        }
        check(World(broad,80,464).Z>0 && World(broad,80,464).Z<.1f &&
            MathF.Abs(World(broad,80,496).Z-30)<1 && World(broad,80,536).Z==60 &&
            World(broad,40,536).Z==0 && World(broad,80,713).Z==0,
            "the fossil approach connects the road and cap without lifting adjacent sand");
        check(Enumerable.Range(464,208).All(y=>Vector3.Distance(World(broad,80,y),World(upper,80,y))<.0002f) &&
            Enumerable.Range(672,48).All(y=>Vector3.Distance(World(broad,80,y),World(lower,80,y))<.0002f),
            "cliff depth and grade stay fixed in both overlapping crops");
        var wall=World(broad,80,668);
        var survey=new Survey(broad.W,broad.H,new(0,45),false,new uint[broad.W*broad.H],null,
            OrbitLens.FromGame(broad.W,broad.H,Vector2.Zero,new(48,264,32)),Survey.Prepare(broad));
        survey.Draw(broad);
        var hit=survey.SurfaceAt(80-broad.Frame.Area.X,668-broad.Frame.Area.Y);
        check(hit is Vector3 point && Vector3.Distance(point+new Vector3(32,432,0),wall)<.002f &&
            wall.Z>25 && wall.Z<40 && broad.Blockers.Any(v=>v>=59),
            "fossil face agrees in pick, original-angle survey and light blockers");
    }

    static Scene View(MapWindow area)
    {
        int w=area.Width,h=area.Height,columns=w/16;
        var tiles=new TileInfo[columns*h/16];
        for(int i=0;i<tiles.Length;i++)
        {
            int x=area.X/16+i%columns,y=area.Y/16+i/columns;
            tiles[i]=new(false,
                SurfaceZ:DesertCliff.FossilShelf(x,y)?DesertCliff.FossilRise:null,
                DesertToe:DesertCliff.FossilWall(x,y)?DesertCliff.FossilFoot:0,
                DesertGrade:DesertCliff.FossilGrade(x,y));
        }
        return new(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:area));
    }
}
