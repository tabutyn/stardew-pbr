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
        West(check);
        South(check);
        Mesa(check);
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
        for(int i=0;i<tiles.Length;i++)tiles[i]=new(false,Section:Section.Resolve((left+i*16%w)/16,i*16/w,north:true));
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
            // At the mid-height of a vertical face Y is its physical toe.
            int toe=(int)MathF.Floor(scene.Pick(x,63).Point.Y);
            if(scene.Pick(x,63).Point.Z>=60)toe=(int)MathF.Floor(scene.Pick(x,80).Point.Y);
            return scene.Blockers[(toe-1)*w+x]>30 || scene.Blockers[toe*w+x]>30;
        }),
            "the restored bends cast continuous terrain shadows");
    }

    static void West(Action<bool,string> check)
    {
        var atlas=new Dictionary<(int,int),int>{{(1,19),106},{(3,8),104},{(6,6),105},
            {(7,3),221},{(8,3),222},{(9,3),223}};
        for(int x=0;x<2;x++)
        for(int row=0;row<4;row++)
            atlas[(x,20+row)]=121+x+row*16;
        int Tile(int x,int y)=>atlas.GetValueOrDefault((x,y),-1);
        check(DesertCliff.WestSite(Tile) && !DesertCliff.WestRim(8,4) &&
            DesertCliff.WestRock(11) && !DesertCliff.WestRock(17),
            "the desert west shelf recognizes both end courses but leaves the cavern opening independent");
        atlas[(0,22)]=0;
        check(!DesertCliff.WestSite(Tile),"an unrelated sand tile cannot activate the long west shelf");

        const int w=192,h=400,columns=w/16;
        var tiles=new TileInfo[w*h/256];
        for(int i=0;i<tiles.Length;i++)
            tiles[i]=new(false,Section:Section.Resolve(i%columns,i/columns,north:DesertCliff.NorthRim(i%columns,i/columns) ||
                DesertCliff.WestRim(i%columns,i/columns)));
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:new(0,0,w,h)));
        float Z(int x,int y)=>scene.Pick(x,y).Point.Z;
        check(Z(16,230)==60 && Z(48,230)==0 && Z(16,349)>25 && Z(16,392)==0 &&
            Z(123,25)==60 && Z(134,95)==0 && Z(80,75)>30,
            "the left shelf turns into a diagonal above the cave with the tunnel and forecourt still low");
        var geometry=Survey.Prepare(scene);
        check(!geometry.Ground.Any(face=>face.N.X>.98f && MathF.Abs(face.A.Z-face.B.Z)>40) &&
            scene.Blockers.Count(value=>value>40)>100,
            "the exposed plateau casts shadows without a generated side wall");
        var camera=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(80,180,25)),geometry);
        camera.Draw(scene);
        check(Enumerable.Range(0,w*h).Where(i=>scene.Terrain!.IsFace(i) && i%w>=32).All(i=>
            camera.SurfaceAt(i%w,i/w) is Vector3 p &&
            Vector3.Distance(p,scene.Pick(i%w,i/w).Point)<.004f),
            "the game camera and picking agree on the west slanted rock courses");
    }

    static void South(Action<bool,string> check)
    {
        var atlas=new Dictionary<(int,int),int>{{(33,57),124}};
        foreach(var (x,y) in new[]{(7,59),(20,58),(27,57),(31,52),(43,59)})
            for(int row=0;row<4;row++)atlas[(x,y-3+row)]=120+row*16;
        int Cell(int x,int y)=>atlas.GetValueOrDefault((x,y),-1);
        check(DesertCliff.SouthSite(Cell) && !DesertCliff.SouthRim(30,44) &&
            !DesertCliff.SouthRim(47,55),
            "the native lagoon receives a bounded southern course");
        atlas[(33,57)]=120;
        check(!DesertCliff.SouthSite(Cell),"a replacement south map cannot inherit the lagoon terraces");

        const int left=352,top=704,w=320,h=256;
        var tiles=new TileInfo[w*h/256];
        var owners=new int[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int col=(x+left)/16,row=(y+top)/16;
            bool wet=col is >=30 and <=34 && row>=57;
            if(wet)owners[y*w+x]=1;
            tiles[y/16*(w/16)+x/16]=new(wet,Section:Section.Resolve(col,row,south:!wet && DesertCliff.SouthRim(col,row)));
        }
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(left,top,w,h)){Profiles=new SpriteProfiles(w,h)});
        var land=scene.Terrain!;
        int Y(int row)=>row-top;
        check(scene.Pick(160,Y(714)).Point.Z==0 && scene.Pick(160,Y(752)).Point.Z>1 &&
            scene.Pick(160,Y(783)).Point.Z>59 && scene.Pick(160,Y(856)).Point.Z==0 &&
            scene.Pick(36,Y(856)).Point.Z>50,
            "the upper path climbs gradually and both sides turn into the lower lagoon");
        var wetPixels=Enumerable.Range(0,w*h).Where(i=>owners[i]==1);
        check(wetPixels.All(i=>scene.Water?.Receiver(i)==true &&
            scene.Pick(i%w,i/w).Point.Z==-8 && !land.CrossGrade(i) && !land.GradedCourse(i)),
            "the lower lagoon keeps a flat water plane and distinct receivers");
        check(Enumerable.Range(0,w*h).Where(i=>land.CrossGrade(i) || land.GradedCourse(i)).All(i=>
        {
            var q=land.Corners(i);
            return q.A-q.D<=1.001f && q.B-q.C<=1.001f;
        }),"the southern bank and both steep returns preserve nonfolding world depth");
    }

    static void Mesa(Action<bool,string> check)
    {
        var atlas=new Dictionary<(int,int),int>{{(38,38),57},{(32,32),65}};
        foreach(var (x,y,column) in new[]{(30,42,0),(31,42,1),(39,41,3)})
            for(int row=0;row<4;row++)atlas[(x,y-3+row)]=119+row*16+column;
        int Cell(int x,int y)=>atlas.GetValueOrDefault((x,y),-1);
        check(DesertCliff.MesaSite(Cell) && !DesertCliff.MesaTile(29,35) &&
            !DesertCliff.MesaCarving(31,38,8) && DesertCliff.MesaCarving(35,41,7),"the central mesa matches its full native cliff and mixed stone courses");
        atlas[(38,38)]=11;
        check(!DesertCliff.MesaSite(Cell),"an unrelated low rock patch cannot create an isolated plateau");

        const int w=224,h=224,left=448,top=480;
        var tiles=new TileInfo[w*h/256];
        for(int i=0;i<tiles.Length;i++)
            tiles[i]=new(false,Section:Section.Resolve(left/16+i%(w/16),top/16+i/(w/16),mesa:true));
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:new(left,top,w,h)));
        float Z(int x,int y)=>scene.Pick(x-left,y-top).Point.Z;
        check(Z(552,511)==0 && Z(552,528)==60 && Z(552,616)==60 &&
            Z(552,652)>25 && Z(552,692)==0 && Z(478,616)==0 && Z(642,616)==0,
            "palms and cacti stand on one mesa cap with low ground on all sides");
        var geometry=Survey.Prepare(scene);
        var camera=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(100,132,20)),geometry);
        camera.Draw(scene);
        check(Enumerable.Range(0,w*h).Where(i=>scene.Terrain!.IsFace(i) || scene.Terrain.CrossGrade(i)).All(i=>
            camera.SurfaceAt(i%w,i/w) is Vector3 hit && Vector3.Distance(hit,scene.Pick(i%w,i/w).Point)<.004f) &&
            scene.Blockers.Count(z=>z>40)>100,
            "the 45 degree render, picking and terrain shadows use the same closed mesa face");
        check(!geometry.Ground.Any(q=>q.N.Y<-.99f && q.A.Y==q.D.Y && Math.Abs(q.A.Z-q.D.Z)>40),
            "the hidden mesa rear does not invent a rock face");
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
                Section:Section.Resolve(x,y,toe:DesertCliff.FossilWall(x,y)?DesertCliff.FossilFoot:0,
                grade:DesertCliff.FossilGrade(x,y)));
        }
        return new(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:area));
    }
}
