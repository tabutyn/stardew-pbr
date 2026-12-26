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
        North(check);
    }

    internal static void North(Action<bool,string> check)
    {
        var atlas=new Dictionary<(int,int),int>{{(27,4),105},{(42,5),165},{(45,7),166}};
        foreach(var (x,y) in new[]{(10,6),(20,7),(25,5),(36,4)})
            for(int row=0;row<4;row++)atlas[(x,y-3+row)]=120+row*16;
        int Cell(int x,int y)=>atlas.GetValueOrDefault((x,y),-1);
        check(DesertCliff.NorthSite(Cell) && !DesertCliff.NorthRim(7,4) &&
            !DesertCliff.NorthRim(20,9),
            "the native back rim is separate from the cave opening and dry forecourt");
        atlas[(42,5)]=124;
        check(!DesertCliff.NorthSite(Cell) && !DesertCliff.NorthRock(124),
            "a mismatched turn or wet atlas cell cannot raise the desert's back rim");

        const int w=592,h=144,left=160;
        var tiles=new TileInfo[w*h/256];
        Array.Fill(tiles,new(false,DesertNorth:true));
        var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:new(left,0,w,h));
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        var geometry=Survey.Prepare(scene);
        var camera=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(275,100,25)),geometry);
        camera.Draw(scene);
        int Count(Func<int,int,bool> condition)=>
            Enumerable.Range(0,w-16).Sum(x=>Enumerable.Range(0,h).Count(y=>condition(x,y)));
        check(Count((x,y)=>land.IsFace(y*w+x) &&
            (camera.SurfaceAt(x,y) is not Vector3 p ||
             Vector3.Distance(p,scene.Pick(x,y).Point)>.003f))==0,
            "all native-angle contacts match the coherent rim and its bent courses");
        check(Enumerable.Range(1,w-17).All(x=>Enumerable.Range(0,h).All(y=>
            MathF.Abs(land.Height(y*w+x)-land.Height(y*w+x-1))<=1.001f)) &&
            Enumerable.Range(0,w-16).All(x=>scene.Pick(x,4).Point.Z==60 && scene.Pick(x,137).Point.Z==0),
            "diagonal rim joins share both shelf levels and never create tile-step walls");
        check(Enumerable.Range(0,w-16).All(x=>
        {
            int toe=(int)MathF.Floor(DesertCliff.NorthToe(left+x+.5f));
            return scene.Blockers[(toe-1)*w+x]>30 || scene.Blockers[toe*w+x]>30;
        }),
            "the restored bends cast continuous terrain shadows");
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
