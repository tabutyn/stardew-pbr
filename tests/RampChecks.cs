using System.Numerics;

namespace StardewPBR;

internal static class RampChecks
{
    // Two or three walkable tiles, in the same order as the Hill-top
    // Farm Back and Buildings stacks. No game assets are needed.
    const int W=128,H=352,C=W/16,Left=48,Mid=64;
    const int End=160,Start=89,Foot=172;
    static float Z(float y)=>(160-y)*60/71;
    static bool Near(float a,float b)=>Math.Abs(a-b)<.001f;
    static Scene Make(int width=2,bool stacked=false,bool staggered=false,
        Action<TileInfo[]>? change=null,SpriteProfiles? profiles=null,bool foreground=true,int rise=WalkLevels.Rise,Reconstruction reconstruction=default)
    {
        var tiles=new TileInfo[C*H/16];
        void Add(int col,int row,int size,bool offset)
        {
            tiles[(row+1+(offset?1:0))*C+col-1]=new(false,CliffFoot:544);
            tiles[(row+1)*C+col+size]=new(false,CliffFoot:541);
            for(int c=0;c<size;c++)
            {
                int i=row*C+col+c;
                tiles[i]=new(false,Stair:c==0?752:c==size-1?753:768);
                tiles[i-C]=new(false,Stair:338);
                tiles[i-C*2]=new(false,Stair:339);
                tiles[i-C*3]=new(false,Stair:338);
                tiles[i-C*4]=new(false,Stair:c==0?736:c==size-1?737:769);
            }
        }
        Add(3,9,width,staggered);
        if(stacked)Add(2,18,3,false);
        change?.Invoke(tiles);
        int[] owners=new int[W*H];
        if(foreground)owners[103*W+50]=1;
        var sprites=new[]{new Sprite(Kind.Ground,0,0,W,H),new Sprite(Kind.Grass,50,103,1,10)};
        return new Scene(new Frame(W,H,Enumerable.Repeat((byte)90,3*W*H).ToArray(),owners,sprites,Array.Empty<Vector2>(),null,tiles){Profiles=profiles,TerraceRise=rise,Reconstruction=reconstruction});
    }

    static void CalibratedStair(Action<bool,string> check)
    {
        var scene=Make(rise:36);
        var land=scene.Terrain!;
        var ramp=land.Ramps.Single();
        float run=(ramp.Bottom+ramp.Low)-(ramp.Top+ramp.High);
        float rise=ramp.High-ramp.Low;
        check(rise==36 && Math.Abs(rise/run-1)<.04f,
            "the Hill-top terrace calibration gives the painted flight a near 45 degree world incline");
        check(land.Support(64,ramp.Top)==ramp.High && land.Support(64,ramp.Bottom)==ramp.Low &&
            Enumerable.Range(ramp.Top,ramp.Bottom-ramp.Top).All(y=>{
                var p=scene.Pick(64,y).Point;
                return Math.Abs(p.Y-p.Z-y-.5f)<.001f &&
                    Math.Abs(p.Z-ramp.Z(y+.5f))<.001f;
            }),"the calibrated flight meets both landings and retains the game-camera projection");
        var normal=land.RampNormal((ramp.Top+10)*W+64);
        check(Math.Abs(normal.Y-normal.Z)<.03f && normal.Y>0,
            "the calibrated stair lights as a 45 degree surface");
    }

    static void CompetingFlights(Action<bool,string> check)
    {
        foreach(bool landing in new[]{false,true})
        foreach(int order in new[]{123,132,213,231,312,321})
        {
            var report=new List<FlightDecision>();
            var world=new WorldBuilder(1,report.Add);
            foreach(char role in order.ToString())
            {
                world.Stage=role=='3'?SurfaceInput.Sprite:SurfaceInput.Landing;
                if(role=='3')world.Place(0,landing?new(7,7,7,7):new(7,7,6,6),landing?(byte)0:(byte)6,"native");
                else if(role=='2')world.Place(0,new(9,9,8,8),6,"fit",FlightSource.Fitted);
                else world.Place(0,new(12,12,11,11),6,"estimate",FlightSource.Estimated);
            }
            world.Publish();
            check(world.Source(0)==SurfaceInput.Sprite && world.Levels[0]==(landing?7:6) &&
                (landing?world.Forms[0]==0:world.Cell(0).Center==6.5f) &&
                report.Count==2 && report.All(d=>d.Winner>d.Loser) && report.Last().Winner==FlightSource.Sprite,
                $"flight {order} retains the native {(landing?"landing":"step")} in either submission order");
        }
    }

    static void PhysicalStairAndElevation(Action<bool,string> check)
    {
        var calibration=Reconstruction.Game;
        var scene=Make(rise:36,reconstruction:calibration,foreground:false);
        var land=scene.Terrain!;
        var ramp=land.Ramps.Single();
        float rise=calibration.Physical(new(0,0,ramp.High-ramp.Low)).Z;
        float run=ramp.Bottom+ramp.Low-ramp.Top-ramp.High;
        float angle=MathF.Atan2(rise,run)*180/MathF.PI;
        check(calibration.Pitch==30 && Near(64*calibration.ZScale,36.9504f) && Math.Abs(angle-45)<.5f,
            "the 30 degree art calibration gives shorter walls and the front stair follows a 45 degree grade");
        check(land.Support(Mid,ramp.Top)==ramp.High && land.Support(Mid,ramp.Bottom)==ramp.Low &&
            land.Support(Mid,ramp.Top-1)<ramp.High && land.Support(Mid,ramp.Top-49)==36 &&
            land.Support(Mid,ramp.Bottom+1)==ramp.Low,
            "the 45 degree grade stops at each painted end and joins a short upper approach and flat toe");

        // An obstacle at one side of the landing ends the connected
        // shelf at row 64. Neither half may continue into the water.
        var blocked=Make(rise:36,reconstruction:calibration,foreground:false,
            change:tiles=>tiles[3*C+3]=new(true)).Terrain!;
        check(Enumerable.Range(Left,32).All(x=>Near(blocked.Corners(64*W+x).Top,36) &&
            Near(blocked.Support(x,78),blocked.Support(Mid,78)) &&
            Near(blocked.Support(x,Start),ramp.High)) && blocked.Height(62*W+Left)==0 && blocked.Height(62*W+Mid)==36 &&
            blocked.Support(Mid,78)>36 && blocked.Support(Mid,78)<ramp.High,
            "an obstruction above one side stops the whole stair approach on a shared level row");

        var lens=OrbitLens.FromGame(W,H,Vector2.Zero,new(64,128,36));
        var photo=new Survey(W,H,new(0,30),false,new uint[W*H],null,lens,Survey.Prepare(scene),
            calibration:calibration);
        photo.Draw(scene);
        check(Enumerable.Range(ramp.Top,ramp.Bottom-ramp.Top).All(y=>{
            var pick=scene.Pick(Mid,y).Point;
            return photo.SurfaceAt(Mid,y) is Vector3 p && Vector3.Distance(p,pick)<.008f &&
                Near(photo.Project(pick).Y,y+.5f);
        }),"the 30 degree projection and inverse keep all original front stair texels aligned");

        var elevation=new uint[W*H];
        var topLens=new OrbitLens(W,H,Vector3.Zero,Vector2.Zero,1);
        var side=new Survey(W,H,new(90,0),false,new uint[W*H],lens:topLens,calibration:calibration);
        var runOnScreen=side.Project(new(Mid,ramp.Bottom+ramp.Low,ramp.Low))-
                        side.Project(new(Mid,ramp.Top+ramp.High,ramp.High));
        check(MathF.Abs(MathF.Abs(runOnScreen.X)-MathF.Abs(runOnScreen.Y))<.2f,
            "turning the model sideways shows equal rise and run without sprite-camera stretch");
        var top=new Survey(W,H,new(0,90),false,elevation,null,topLens,Survey.Prepare(scene),
            calibration:calibration);
        top.Draw(scene);
        int upper=ramp.Top+(int)ramp.High-1,lower=ramp.Bottom+ramp.Low;
        check(top.SurfaceAt(Mid,upper) is Vector3 high && top.SurfaceAt(Mid,lower) is Vector3 low &&
            Near(high.Y,upper+.5f) && high.Z>low.Z && Near(low.Z,ramp.Low),
            "the overhead camera preserves the ramp endpoints and physical rise");
        var contact=scene.Pick(Mid,ramp.Top+10);
        check(Near(calibration.Physical(contact.Light-contact.Point).Length(),Contact.StandOff) &&
            Near(CameraFocus.Depth(contact.Point,calibration),CameraFocus.SourceDepth(contact.Screen.Y,contact.Point.Z,calibration)),
            "lantern standoff and cursor aperture focus share the calibrated world basis");
    }

    static void HilltopCliff(Action<bool,string> check)
    {
        const int offsetX=960,offsetY=256;
        var ink=new SpriteProfiles(W,H);
        for(int x=80;x<W;x++)
        {
            int rim=108+(x%3),toe=x<112?170+x%2:168-(x-112)/2;
            for(int y=88;y<toe;y++)
                ink.Stone(x,y,90,grass:y<rim || y>=rim+3 && y<rim+7);
        }
        var tiles=new TileInfo[C*H/16];
        tiles[10*C+2]=new(false,CliffFoot:544);
        tiles[10*C+1]=new(false,CliffFoot:543);
        tiles[10*C+5]=new(false,CliffFoot:541);
        tiles[10*C+6]=new(false,CliffFoot:542);
        tiles[10*C+7]=new(false,CliffFoot:442);
        for(int x=3;x<=4;x++)
        {
            tiles[5*C+x]=new(false,Stair:x==3?736:737);
            for(int y=6;y<=8;y++)tiles[y*C+x]=new(false,Stair:338);
            tiles[9*C+x]=new(false,Stair:x==3?752:753);
        }
        var scene=new Scene(new Frame(W,H,new byte[3*W*H],new int[W*H],
            new[]{new Sprite(Kind.Ground,0,0,W,H)},Array.Empty<Vector2>(),Tiles:tiles,
            Area:new(offsetX,offsetY,W,H)){TerraceRise=WalkLevels.HilltopRise,Profiles=ink});
        var land=scene.Terrain!;
        check(Enumerable.Range(80,32).All(x=>{
            int rim=108+x%3,toe=170+x%2;
            return Enumerable.Range(rim,toe-rim).All(y=>{
                var p=scene.Pick(x,y);
                return land.IsFace(y*W+x) && Near(p.Point.Y,toe) && p.Normal==Vector3.UnitY;
            }) && Near(land.Support(x,rim),toe-rim) &&
                Enumerable.Range(toe,7).All(y=>land.Support(x,y)==0 && land.FloorAt(y*W+x)==0);
        }),"the painted Hill-top wall drops vertically from its jagged crest to level ground");
        check(Enumerable.Range(112,16).All(x=>{
            int rim=108+x%3,toe=168-(x-112)/2;
            return Near(scene.Pick(x,rim+3).Point.Y,toe) &&
                Near(scene.Pick(x,toe-2).Point.Y,toe) && scene.Pick(x,toe).Point.Z==0;
        }),"the Hill-top crest and toe stencil continue around the diagonal beyond the stair cheeks");
        var ramp=land.Ramps.Single();
        check(ramp.High==36 && ramp.Low==0 && Near(land.Support(64,115),ramp.Z(115)) &&
              land.IsRamp(100*W+91) && land.Height(100*W+91)>36,
            "the upper ground grades to the cliff while the stair retains its own 45 degree incline");
        var lens=OrbitLens.FromGame(W,H,Vector2.Zero,new(90,152,38));
        var view=new Survey(W,H,new Orbit(0,45),false,new uint[W*H],null,lens);
        view.Draw(scene);
        check(Enumerable.Range(82,28).All(x=>Enumerable.Range(112,54).All(y=>
            view.SurfaceAt(x,y) is Vector3 hit && Vector3.Distance(hit,scene.Pick(x,y).Point)<.008f)),
            "the rotated terrain mesh and live cliff picks share the painted wall depth");

        var joinedInk=new SpriteProfiles(W,H);
        for(int x=80;x<W;x++)
        {
            int rim=x<96?108:96+x%2;
            int toe=x>=112?168-(x-112)/2:170+x%2;
            for(int y=rim;y<toe;y++)joinedInk.Stone(x,y,110,grass:y<rim+4);
            if(x>=82 && x<96)
                for(int y=70;y<96;y++)joinedInk.Stone(x,y,130,grass:y<74);
        }
        var joinedTiles=(TileInfo[])tiles.Clone();
        joinedTiles[4*C+5]=new(false,HilltopShoulder:true);
        var connected=new Scene(scene.Frame with {Tiles=joinedTiles,Profiles=joinedInk});
        var course=connected.Terrain!;
        check(Enumerable.Range(96,31).All(x=>Enumerable.Range(105,52).All(y=>{
            int i=y*W+x;
            var a=course.Corners(i);
            var b=course.Corners(i+1);
            return course.IsFace(i) && course.IsFace(i+1) &&
                a.B==b.A && a.C==b.D && Near(a.A-a.D,1) && Near(a.B-a.C,1);
        })),"neighboring Hill-top columns share their world edges through the vertical cliff");
        check(Enumerable.Range(96,32).All(x=>course.IsFace((96+x%2)*W+x)) &&
              Enumerable.Range(96,32).All(x=>course.Height(180*W+x)==0),
            "the Hill-top cliff starts at the painted edge and meets flat lower ground");
        check(course.IsFace(73*W+87) && !course.IsFace(68*W+87) &&
              course.Height(66*W+100)>course.Height(66*W+84) &&
              Near(course.Support(64,115),ramp.Z(115)),
            "the stair-side lip drops at the painted edge beside a slope that rises east");
        var connectedView=new Survey(W,H,new Orbit(0,45),false,new uint[W*H],null,lens);
        connectedView.Draw(connected);
        check(Enumerable.Range(96,30).All(x=>Enumerable.Range(98,60).All(y=>
            connectedView.SurfaceAt(x,y) is Vector3 hit && Vector3.Distance(hit,connected.Pick(x,y).Point)<.008f)),
            "the continuous orbit surface preserves the game camera's cliff contacts");
    }

    static void ShortTimberStair(Action<bool,string> check)
    {
        Scene Build(bool matchTreads=true,bool cheek=true)
        {
            var tiles=Enumerable.Repeat(new TileInfo(false,Walkable:true),C*H/16).ToArray();
            tiles[8*C+2]=new(false,CliffFoot:544);
            if(cheek)tiles[9*C+5]=new(false,HiddenStairCheek:true);
            for(int row=4;row<8;row++)
            {
                tiles[row*C+3]=new(false,Stair:338,Walkable:true);
                tiles[row*C+4]=new(false,Stair:matchTreads || row!=5?312:337,Walkable:true);
            }
            return new Scene(new Frame(W,H,new byte[3*W*H],new int[W*H],
                new[]{new Sprite(Kind.Ground,0,0,W,H)},Array.Empty<Vector2>(),Tiles:tiles));
        }

        var scene=Build();
        var land=scene.Terrain!;
        check(land.Ramps.Count==1 && land.Ramps[0]==new GroundRamp(48,80,64,128,60,0,140,0) &&
            Enumerable.Range(48,32).All(x=>land.Support(x,63)==60 && land.Support(x,64)==60 &&
                Near(land.Support(x,127),60/64f) && land.Support(x,128)==0) &&
            Enumerable.Range(64,96).All(y=>!land.IsFace(y*W+80)),
            "Island timber stairs slope only inside the four painted treads");
        var lens=OrbitLens.FromGame(W,H,Vector2.Zero,new(64,128,0));
        var survey=new Survey(W,H,new(0,45),false,new uint[W*H],null,lens,Survey.Prepare(scene));
        survey.Draw(scene);
        check(Enumerable.Range(64,64).All(y=>Enumerable.Range(48,32).All(x=>
            survey.SurfaceAt(x,y) is Vector3 hit && Vector3.Distance(hit,scene.Pick(x,y).Point)<.008f)),
            "Island timber stair depths agree with the game camera on every tread");
        check(Build(matchTreads:false).Terrain!.Ramps.Count==0 && Build(cheek:false).Terrain!.Ramps.Count==0,
            "a damaged tread or missing supporting cliff cannot create a timber incline");
    }

    static void MainFarmBasin(Action<bool,string> check)
    {
        int Floor(int x,int y)=>(x,y) switch {(42,29)=>1246,(49,29)=>1277,_=>-1};
        int Rock(int x,int y)=>(x,y) switch {(10,5)=>493,(16,8)=>518,(49,5)=>545,_=>-1};
        bool Dry(int x,int y)=>(x,y) is (37,34) or (38,34) or (38,33) or (40,34) or (39,32);
        var level=FarmWalkBasins.Measure("Maps/Farm_Combat",80,65,Floor,Rock,Dry);
        check(level!=null && level.Count(z=>z==0)==3 && level[33*80+38]==0 &&
            level[34*80+40]==-1 && level[32*80+39]==-1,
            "a guarded native farm basin levels the connected floor without crossing water or diagonal cliff corners");
        check(FarmWalkBasins.Measure("Maps/Farm_Combat",80,65,Floor,(x,y)=>-1,Dry)==null &&
            FarmWalkBasins.Measure("Maps/Farm_Combat",80,65,Floor,Rock,(x,y)=>false)==null,
            "moved native landmarks or a blocked main field leave the inferred farm elevations intact");
        check(Enumerable.Range(1184,96).All(x=>
            FarmWalkBasins.EastHeight(x,304,54)==54 && FarmWalkBasins.EastHeight(x,384,54)==0 &&
            Enumerable.Range(304,80).All(y=>y+1+FarmWalkBasins.EastHeight(x,y+1,54)>=
                y+FarmWalkBasins.EastHeight(x,y,54)-.001f)),
            "the calibrated Wilderness rim connects the two levels without folding the painted stone");
    }

    static void MeadowlandStair(Action<bool,string> check)
    {
        var stair=MeadowlandCliffs.ShrineSteps;
        check(stair.High<stair.Shelf && Near(stair.Z(stair.Top),stair.High) &&
            Near(stair.Z(stair.Bottom),stair.Low) &&
            Near(MeadowlandCliffs.Sample(1140).Height(94),stair.Shelf) &&
            Near(MeadowlandCliffs.Sample(1140).Height(160),stair.Low) &&
            Near(MeadowlandCliffs.Sample(1115).Height(105),stair.Shelf) &&
            Near(MeadowlandCliffs.Sample(1163).Height(105),stair.Shelf),
            "the short Meadowlands flight joins flat benches below the height of its outer stone cheeks");
        check(Near(MeadowlandCliffs.Sample(437).Height(40),2*MeadowlandCliffs.Rise) &&
            Near(MeadowlandCliffs.Sample(437).Height(94),MeadowlandCliffs.Rise) &&
            Near(MeadowlandCliffs.Sample(437).Height(150),0) &&
            Near(MeadowlandCliffs.Sample(740).Height(50),0) &&
            Near(MeadowlandCliffs.Sample(880).Height(45),MeadowlandCliffs.Rise),
            "the western Meadowlands benches stay level and stop at both sides of the river");
        check(Enumerable.Range(0,1521).Select(x=>MeadowlandCliffs.Sample(x+.5f)).All(column=>
            Enumerable.Range(0,MeadowlandCliffs.South-1).All(y=>y+1+column.Height(y+1)>=
                y+column.Height(y)-.001f)),
            "the layered Meadowlands faces do not fold back through the camera rays");
        var pen=new TerrainLineBuilder();
        pen.SurveyWall(new[]{(10,7),(14,16),(16,31)},new[]{(10,32),(14,41),(16,56)});
        var crest=pen.Finish().Stencils.Where(s=>s.Line==CliffLine.Crest).ToArray();
        check(crest.Length>6 && crest[0].AX==10 && crest[0].AY==7 && crest[^1].BX==16 && crest[^1].BY==31 &&
            crest.Zip(crest.Skip(1)).All(join=>join.First.BX==join.Second.AX && join.First.BY==join.Second.AY),
            "steep painted guide courses remain continuous between their measured endpoints");
    }

    static void SurveyEdges(Action<bool,string> check)
    {
        var b=new TerrainSpriteMap.Builder(80,65);
        void Wall(int x,int y,int id)=>b.Add(x,y,new("outdoorsTileSheet","Buildings",id,TerrainRole.Wall));
        void Front(int x,int y,int id)=>b.Add(x,y,new("outdoorsTileSheet","Front",id,TerrainRole.Crest),
            sample:(u,v)=>v<6?0u:0xff009000u);
        Wall(56,5,441);Wall(33,20,439);Wall(76,51,365);
        Front(52,61,414);
        Front(34,32,359);Wall(34,33,384);Front(34,33,413);
        Wall(77,54,411);Wall(77,55,436);Front(77,55,414);
        Wall(32,1,386);Wall(33,0,466);Wall(33,3,541);
        var map=b.Finish();
        check(FenceCell.FloorRow(map,77,54,0)==878,"the last upright behind a foreground cliff stays on the lower farm path");
        check(FenceCell.FloorRow(map,34,32,0)==526 && FenceCell.FloorRow(map,32,1,0)==65 &&
              FenceCell.FloorRow(map,35,32,0)==null,"painted posts use the road behind the grass or the lower beach landing");
        check(Terrain.CliffStack(365,517,492,290) && !Terrain.CliffStack(365,517,492,467) &&
            new CliffArt(290,492,517,365).Known,"the east bend keeps its mixed straight and corner stack");
        var f=new Frame(16,32,new byte[16*32*3],new int[16*32],new[]{new Sprite(Kind.Ground,0,0,16,32)},
            Array.Empty<Vector2>(),Tiles:new TileInfo[2],Area:new(52*16,61*16,16,32))
            {TerrainSprites=map,TerraceRise=WalkLevels.HilltopRise};
        var land=new Terrain(f,f.Tiles!);
        check(land.Level(8,5)==0 && land.Level(8,6)==WalkLevels.HilltopRise &&
            land.Level(8,25)==WalkLevels.HilltopRise && land.FarmBack(6*16+8),
            "a cropped reverse cliff follows the first opaque Front pixel and carries the upper floor");
        var dry=new Terrain(f with {Tiles=new[]{new TileInfo(false,SurfaceZ:7),default}},
            new[]{new TileInfo(false,SurfaceZ:7),default});
        check(dry.Level(8,9)==7,"an explicit map height has priority over a reverse cliff");
    }

    internal static void Run(Action<bool,string> check)
    {
        SurveyEdges(check);
        MainFarmBasin(check);
        MeadowlandStair(check);
        IslandRuns(check);
        FarmPassages(check);
        BeachFarmLandings(check);
        RearStair(check);
        RearApproach(check);
        FlushStair(check);
        ShortTimberStair(check);
        CalibratedStair(check);
        CompetingFlights(check);
        PhysicalStairAndElevation(check);
        HilltopCliff(check);
        var scene=Make();
        var t=scene.Terrain!;
        check(t.Ramps.Count==1 && t.Ramps[0]==new GroundRamp(48,80,Start,End,60,0,Foot,Foot),
              "stair art and paired rocks connect the landings");
        check(Enumerable.Range(Left,32).All(x=>t.Height(88*W+x)==60 && t.Height(160*W+x)==0 &&
              t.Height(30*W+x)==t.Height(30*W+47) && t.Height(30*W+x)==t.Height(30*W+80)),
              "no low strip behind either half of the stairway");
        var normal=Vector3.Normalize(new Vector3(0,60,11));
        check(Enumerable.Range(Start,71).All(y=>{
            var hit=scene.Pick(Mid,y);
            return Near(hit.Point.Z,Z(y+.5f)) && Near(hit.Point.Y,y+.5f+Z(y+.5f)) &&
                Near(hit.Screen.Y,y+.5f) && hit.Form==Form.Plane && Vector3.Distance(hit.Normal,normal)<.0001f &&
                Vector3.Distance(hit.Light,hit.Point+normal*Contact.StandOff)<.001f && scene.Ground[y*W+Mid];
        }),"the exact 71 painted rows have a continuous world grade, normal, lamp and inverse projection");
        check(t.Support(Mid,Start)==60 && t.Support(Mid,End)==0 &&
              Near(t.Support(Mid,End-1),Z(159)) && Near(t.Support(Mid,End-2),Z(158)),
              "feet meet each landing exactly without a half-step pop");
        check(scene.Pick(50,103).Form==Form.Cutout && Near(scene.Pick(50,103).Point.Z,10-.5f+Z(113)) &&
              t.IsRamp(103*W+50),"a foreground tuft stands on the ramp without cutting its floor");
        var actor=new Cutout(Mid,112,16,32);
        actor.Paint(Mid,111);actor.Paint(Mid,100);
        var hit=scene.Pick(Mid,111,new[]{actor});
        check(hit.Owner<0 && Near(hit.Point.Z,Z(112)+.5f) && Near(hit.Point.Y,112+Z(112)) &&
              Near(scene.Pick(Mid,100,new[]{actor}).Point.Y,112+Z(112)),"actor and boots rise with the ground");
        check(Enumerable.Range(149,11).All(y=>t.FloorAt(y*W+Mid)==(int)((159.5f-y)*60/11)) &&
              t.FloorAt(148*W+Mid)==60 && t.FloorAt(160*W+Mid)==0,
              "shadow rays encounter a continuous floor in world space");
        var sun=new Sunlight(scene);
        var sky=Sky.At(765,1140,1200,0,0);
        check(sun.Visibility(162*W+Mid,sky with {Direction=Vector3.Normalize(new Vector3(0,-1,.25f))})==0 &&
              sun.Visibility(162*W+Mid,sky with {Direction=Vector3.Normalize(new Vector3(0,1,.25f))})==1,
              "ramp blocks low uphill light and admits downhill light");
        check(scene.Review(111*W+Mid,DisplayMode.Geometry)!=scene.Review(180*W+Mid,DisplayMode.Geometry) &&
              Vector3.Distance(scene.Review(111*W+Mid,DisplayMode.SurfaceNormals),Scene.EncodeNormal(normal))<.01f,
              "F6 distinguishes inclined ground from a level path");
        var player=new Cutout(Mid+1,113,16,32){IsFarmer=true,AnchorX=Mid};
        for(int y=81;y<113;y++)player.Paint(Mid,y,0xff76d0fb);
        var actors=new[]{player};
        var view=FocusView.AtCursor(scene,actors,0,0,Mid*4,99*4);
        check(FocusView.AtCursor(scene,Array.Empty<Cutout>(),0,0,Mid*4,110*4).Subject==scene.Pick(Mid,110).Point,
              "a cursor on the stair focuses on the fractional tread height without a farmer");
        check(view.Subject==scene.Pick(Mid,99,actors).Point && Near(view.Subject.Y,113+Z(113)),
              "the cursor focuses on a visible actor standing on an incline");
        check(Enumerable.Range(81,32).All(y=>{
            var hit=scene.Pick(Mid,y,actors);
            return hit.Owner<0 && Near(hit.Point.Y,view.Subject.Y) && hit.Point.Z>scene.Height[y*W+Mid];
        }),"the farmer stands above the sloped ground from head to boots");
        var lens=new ApertureMap(512,880);
        lens.Update(scene,actors,view);
        float At(int x,int y)=>ApertureTests.Front(lens,x*4+2,y*4+2);
        check(Near(At(Mid,99),0) && At(Mid,81)>0 && At(Mid,112)<0 && At(Mid,3)<0 && At(Mid,170)<0 && At(Mid,212)>0,
              "only the cursor depth stays registered across the farmer and ramp");
        check(!lens.Update(scene,actors,view),"stationary focus reuses the projection mesh");
        Vector3 shift=new(0,120,120);
        var point = new Vector3(64,141,55);
        float Delta(Vector3 offset)=>CameraFocus.Depth(point+offset)-CameraFocus.Depth(view.Subject+offset);
        check(Near(Delta(shift),Delta(Vector3.Zero)),
              "climbing to an upper terrace preserves relative parallax");
        check(Enumerable.Range(185,35).Select(y=>scene.Review(y*W+Mid,DisplayMode.Geometry)).Distinct().Count()==1,
              "flat geometry stays free of repeating grid bars");
        check(scene.Review(105*W+Mid,DisplayMode.Geometry,actors)==OrbitArt.Tint(0xff76d0fb,Vector3.UnitY) &&
              scene.Review(105*W+Mid,DisplayMode.Geometry).X<180,
              "F6 separates the farmer from the ramp");
        // Vary the opening independently on the two sides. Include a
        // grass cap, an interior transparent fleck and a recessed toe.
        var art=new SpriteProfiles(W,H);
        int Width(int y)=>y<100?2:y<130?5:y<150?3:1;
        for(int y=80;y<End;y++)
        for(int d=0;d<16;d++)
        {
            if(d>=Width(y) && !(d==9 && y==128) && !(d==8 && y>=158))
                art.Stone(47-d,y,110,y<104+d/2);
            if(d>=2 && y<End-d%4)art.Stone(80+d,y,100,y<109);
        }
        art.Stone(38,120,132,true);
        art.Stone(84,119,132,true);
        var cut=Make(profiles:art);
        var land=cut.Terrain!;
        check(Enumerable.Range(Start,End-Start).All(y=>land.IsRamp(y*W+48-Width(y)) &&
              !land.IsRamp(y*W+47-Width(y)) && land.IsRamp(y*W+81)),
              "both sides of the stair opening follow each row of end-cap alpha");
        check(land.IsFace(111*W+38) && land.IsFace(111*W+84),
            "isolated plants on either stair cheek cannot become an extension of the landing");
        check(land.IsFace(128*W+38) && !land.IsFace(107*W+39) && land.IsFace(108*W+39),
              "an interior fleck stays solid and the grass contour sets the shoulder");
        check(land.IsFace(157*W+39) && land.IsRamp(158*W+39) && Near(land.Support(39,158),Z(158)),
              "a recessed rock toe exposes the incline below the front");
        check(cut.Pick(44,111).Point.Z==cut.Pick(Mid,111).Point.Z &&
              Vector3.Distance(cut.Pick(44,111).Normal,normal)<.001f && land.FloorAt(153*W+44)==35,
              "extended treads share picking and world-space shadow height");
        var cache=Survey.Prepare(cut);
        var returns=cache.Ground.Where(q=>q.A.X>=32 && q.A.X<96 && q.A.Y>=Start+60 &&
            q.A.Y<=Foot && q.A.X!=q.B.X && Math.Abs(q.A.Z-q.D.Z)>1 && q.A.Y!=q.D.Y);
        check(!returns.Any(q=>Math.Abs(q.A.Y-q.D.Y-(q.A.Z-q.D.Z))<.001f),
            "no stair notch closes along the camera ray");
        check(!cache.Ground.Any(q=>q.N==-Vector3.UnitZ && q.A.X>=32 && q.A.X<48 &&
            q.A.Z==q.B.Z && q.B.Z==q.C.Z && q.C.Z==q.D.Z && Math.Abs(q.A.Y-q.D.Y)>2),
            "the recess has no synthetic horizontal cap");
        check(cut.Pick(44,96).Point.Y<=100+Z(100)+3.001f && land.IsFace(96*W+44),
            "a stair notch cuts back the upper shelf to within three pixels of the open tread");
        var camera=OrbitLens.FromGame(W,H,Vector2.Zero,new(64,142,30));
        var orbit=new Survey(W,H,new(0,45),false,new uint[W*H],null,camera,cache);
        orbit.Draw(cut);
        check(Enumerable.Range(90,82).All(y=>Enumerable.Range(32,64).All(x=>
            orbit.SurfaceAt(x,y) is Vector3 pos && Vector3.Distance(pos,cut.Pick(x,y).Point)<.003f)),
            "front face, stair cut and treads match live contact at every art pixel");
        foreach(int pitch in new[]{16,80})
        foreach(int yaw in new[]{-30,30})
        {
            var surveyView=new Survey(W,H,new(yaw,pitch),false,new uint[W*H],null,camera,cache);
            surveyView.Draw(cut);
            check(Enumerable.Range(127,26).All(y=>Enumerable.Range(52,24).All(x=>
                surveyView.SurfaceAt(x,y)!=null)), $"no holes beside the traced stairs at {yaw}/{pitch}");
        }
        var connected=Make(change:grid=>{
            for(int row=0;row<22;row++)
            for(int col=0;col<C;col++)
            {
                int j=row*C+col;
                if(row<5 || row>9 || col is 3 or 4)grid[j]=grid[j] with {Walkable=true};
            }
            grid[3*C+1]=new(false,SurfaceZ:19,Walkable:true);
            grid[6*C+1]=new(false,CliffFoot:366);
            grid[6*C+2]=new(false,Walkable:true);
        }).Terrain!;
        check(Enumerable.Range(0,W).All(x=>connected.Level(x,38)==60) &&
              Enumerable.Range(0,W).All(x=>connected.Level(x,200)==0),
              "walkable terrain remains level across columns with and without rock stacks");
        check(connected.Level(19,49)==19,"a connected plateau preserves an authored exception");
        var wide=Make(3).Terrain!;
        check(wide.Ramps.Single().Right==96 && Near(wide.Support(84,112),Z(112)),
              "wider staircase includes its middle strip and right lane");
        var stacked=Make(stacked:true).Terrain!;
        check(stacked.Ramps.Count==2 && stacked.Support(Mid,Start)==120 &&
              Near(stacked.Support(Mid,112),60+Z(112)) && stacked.Support(Mid,End)==60 &&
              stacked.Support(Mid,196)==60,"lower ramp's plateau supports a second ramp");
        check(Make(staggered:true).Terrain!.Ramps.Single().LeftFoot==188,
              "staggered cliff ends retain different lengths");
        foreach(var (name,tile) in new (string,TileInfo)[]{
            ("water",new(true,Stair:338)),("bridge",new(false,Deck:true,Stair:338)),
            ("height hint",new(false,SurfaceZ:9,Stair:338)),("missing tread",new(false))})
            check(Make(change:grid=>grid[8*C+3]=tile).Terrain!.Ramps.Count==0,
                  $"stair inference respects {name}");
        check(Make(change:grid=>grid[10*C+2]=default).Terrain!.Ramps.Count==0,
              "one isolated cliff cannot lift a neighboring path");
        var raised=Make(change:grid=>{
            // The stair connects the upper meadows to an enclosed lower
            // landing. A diagonal wall farther away ends on the meadows.
            for(int row=0;row<10;row++)
            for(int col=0;col<C;col++)
            {
                int i=row*C+col;
                grid[i]=grid[i] with {Walkable=true};
            }
            grid[10*C+3]=grid[10*C+4]=new(false,Walkable:true);
            grid[4*C+6]=new(false,CliffFoot:539);
        });
        var toe=raised.Terrain!;
        var gameView=new Survey(W,H,new(0,45),false,new uint[W*H],null,
            OrbitLens.FromGame(W,H,Vector2.Zero,new(100,130,70)),Survey.Prepare(raised));
        gameView.Draw(raised);
        check(toe.Ramps.Count==1 && toe.IsFace(76*W+100) && toe.Level(100,76)==61 &&
              toe.Level(100,79)==60 && toe.Level(100,80)==60 &&
              gameView.SurfaceAt(100,79) is Vector3 onLanding &&
              Vector3.Distance(onLanding,raised.Pick(100,79).Point)<.002f,
            "the dirt below a diagonal joins the raised landing without an open seam");
        check(Terrain.CliffStack(365,340,315) && Terrain.CliffStack(370,345,320) &&
              !Terrain.CliffStack(365,339,315),"outdoor rock variants keep the adjoining plateau intact");
        // A ground strip with high terraces on both sides and flat
        // land in front exposes open side and rear edges when rotated.
        var ledge=Make(change:grid=>{
            for(int row=0;row<5;row++)
            for(int col=2;col<6;col++)grid[row*C+col]=new(false,SurfaceZ:42);
        });
        foreach(int yaw in new[]{-70,-35,35,70})
        {
            var survey=new Survey(W,H,new Orbit(yaw,42),false,new uint[W*H]);
            survey.Draw(ledge);
            bool closed=true;
            for(int y=42;y<150;y++)
            for(int x=24;x<W-24;x++)
            {
                var p=survey.Project(new Vector3(x,y,0));
                if(survey.SurfaceAt((int)p.X,(int)p.Y)==null)closed=false;
            }
            check(!closed && !Survey.Prepare(ledge).Ground.Any(p=>p.Unpainted && p.RockSide),
                $"the unsupported terrace boundary stays open at yaw {yaw}");
        }
        foreach(int yaw in new[]{-12,0,12})
        {
            var survey=new Survey(W,H,new Orbit(yaw,42),true,new uint[W*H]);
            survey.Draw(scene);
            var center=survey.Project(new Vector3(Mid,154.5f,30));
            var pick=survey.SurfaceAt((int)center.X,(int)center.Y);
            check(pick is Vector3 p && Near(p.Z,Z(p.Y-p.Z)) && Math.Abs(p.Z-30)<4,
                  $"inspector depth intersects sloped floor at yaw {yaw}");
        }
    }
    static void FlushStair(Action<bool,string> check)
    {
        const int top=96,bottom=160;
        Scene Build(Action<TileInfo[]>? change=null)=>Make(change:grid=>{
            for(int row=0;row<H/16;row++)
            for(int x=0;x<C;x++)
            {
                int i=row*C+x;
                grid[i]=grid[i] with {Walkable=row<6 || row>9 || x is 3 or 4};
            }
            grid[10*C+2]=grid[10*C+5]=new(false,Walkable:true);
            grid[9*C+2]=new(false,CliffFoot:544);
            grid[9*C+5]=new(false,CliffFoot:541);
            grid[5*C+3]=grid[5*C+4]=new(false,Walkable:true);
            change?.Invoke(grid);
        },foreground:false);
        var scene=Build();
        var land=scene.Terrain!;
        check(land.Ramps.Count==1 && land.Ramps[0]==new GroundRamp(48,80,top,bottom,60,0,156,156) &&
            land.Support(Mid,top-1)==60 && land.Support(Mid,top)==60 && land.Support(Mid,bottom)==0,
            "an uncapped flight starts at its first painted tread and ends at the floor");
        check(Enumerable.Range(0,W).All(x=>land.Level(x,80)==60 && land.Level(x,176)==0),
            "the rock cheeks and both connected walkable landings share their stair levels");
        var lens=OrbitLens.FromGame(W,H,Vector2.Zero,new(Mid,(top+bottom)/2,30));
        var camera=new Survey(W,H,new(0,45),false,new uint[W*H],null,lens,Survey.Prepare(scene));
        camera.Draw(scene);
        check(Enumerable.Range(top,bottom-top).All(y=>Enumerable.Range(Left,32).All(x=>{
            var point=scene.Pick(x,y).Point;
            return Near(point.Z,(bottom-y-.5f)*60/64) && camera.SurfaceAt(x,y) is Vector3 q &&
                Vector3.Distance(q,point)<.003f;
        })),"every stair pixel projects onto the same continuous ramp in gameplay and orbit");
        check(Build(grid=>grid[9*C+5]=default).Terrain!.Ramps.Count==0 &&
              Build(grid=>grid[7*C+3]=new(false,Stair:338)).Terrain!.Ramps.Count==0 &&
              Build(grid=>grid[10*C+3]=new(true,Walkable:true)).Terrain!.Ramps.Count==0,
            "an uncapped flight needs both rock cheeks and a dry, passable route to each landing");
    }

    static void RearStair(Action<bool,string> check)
    {
        const int width=80,height=128,columns=width/16;
        var tiles=new TileInfo[columns*height/16];
        for(int v=1;v<=6;v++)
            for(int u=1;u<=3;u++)
                if(u==2 || v==1 || v==6)
                    tiles[v*columns+u]=new(false,Walkable:true);
        foreach(var (row,tile) in new[]{(2,322),(3,347),(4,347),(5,397)})
            tiles[row*columns+2]=new(false,Stair:tile,Walkable:true);
        Scene Build()=>new(new Frame(width,height,new byte[width*height*3],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),Tiles:tiles));
        var scene=Build();
        var land=scene.Terrain!;
        int x=40;
        check(land.Height(31*width+x)==0 && land.Height(96*width+x)==60 &&
            Enumerable.Range(32,64).All(y=>land.IsRamp(y*width+x) &&
                Near(land.Height(y*width+x),(y-31.5f)*60/64)),
            "a rear-only flight climbs all painted treads between its two flat landings");
        var camera=new Survey(width,height,new Orbit(0,45),false,new uint[width*height],null,
            OrbitLens.FromGame(width,height,Vector2.Zero,new Vector3(x,64,30)));
        camera.Draw(scene);
        check(Enumerable.Range(31,66).All(y=>camera.SurfaceAt(x,y) is Vector3 p &&
            Vector3.Distance(p,scene.Pick(x,y).Point)<.001f),
            "the rear flight registers to its original camera coordinates at both ends");
        for(int v=1;v<=6;v++)tiles[v*columns+1]=new(false,Walkable:true);
        check(!Build().Terrain!.IsRamp(56*width+x),
            "rear stair boards across one connected floor do not lift an entire terrace");
    }
    static void RearApproach(Action<bool,string> check)
    {
        const int width=176,height=256,columns=width/16;
        var tiles=Enumerable.Repeat(new TileInfo(false,Walkable:true),columns*height/16).ToArray();
        void At(int x,int y,TileInfo tile)=>tiles[y*columns+x]=tile;
        for(int x=4;x<=5;x++)
        {
            At(x,3,new(false,Stair:322,Walkable:true));
            At(x,4,new(false,Stair:347,Walkable:true));
            At(x,5,new(false,Stair:347,Walkable:true));
            At(x,6,new(false,Stair:397,Walkable:true));
        }
        for(int y=3;y<=6;y++)
        {
            At(3,y,new(false,Side:-1));
            At(6,y,new(false,Side:1));
        }
        for(int y=9;y<=12;y++)
        {
            At(1,y,new(false,Side:1));
            At(8,y,new(false,Side:-1));
        }
        Scene Build()=>new(new Frame(width,height,new byte[width*height*3],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),Tiles:tiles));
        var scene=Build();
        var land=scene.Terrain!;
        int index(int x,int y)=>width*y+x;
        check(land.CrossGrade(index(72,60)) && land.Height(index(72,47))==0 &&
            Near(land.Height(index(72,48)),60/128f) && land.Height(index(72,112))==60 &&
            Near(land.Height(index(72,207)),.375f) && land.Height(index(72,208))==0,
            "connected rear steps climb to a flat landing and the grass runs down to the same ground");
        check(land.Corners(index(32,118)).A==0 && land.Height(index(44,118))==60 &&
            land.Corners(index(127,118)).B==0,
            "the lateral shoulders reach the surrounding floor at both painted edges");
        var lens=OrbitLens.FromGame(width,height,Vector2.Zero,new(80,145,24));
        var original=new Survey(width,height,new Orbit(0,45),false,new uint[width*height],null,lens);
        original.Draw(scene);
        check(Enumerable.Range(39,176).All(y=>Enumerable.Range(27,106).All(x=>
                original.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,scene.Pick(x,y).Point)<.004f)),
            "the approach and both of its shoulders retain their original game-camera coordinates");
        foreach(int yaw in new[]{-36,36})
        {
            var orbit=new Survey(width,height,new Orbit(yaw,50),false,new uint[width*height],null,lens);
            orbit.Draw(scene);
            check(Enumerable.Range(75,85).All(y=>Enumerable.Range(67,35).All(x=>
                    orbit.SurfaceAt(x,y)!=null)),
                $"the joined approach leaves no open seams at yaw {yaw}");
        }
        At(8,9,new(false));
        check(!Build().Terrain!.CrossGrade(index(72,60)),
            "plain stairs and a single nearby side marking do not invent a connected hill");
    }

    static void IslandRuns(Action<bool,string> check)
    {
        int Back(int x,int y)=>y is >=3 and <=6 && x is >=4 and <=6?(x==6?312:338+(y+x)%2):102;
        int Rock(int x,int y)=>y!=7?-1:x==3?544:x==7?541:-1;
        bool Ground(int x,int y)=>y<3 || y>6 || x is >=4 and <=6;
        var plan=IslandTimber.Measure(12,11,Back,Rock,Ground);
        check(plan is not null && plan.Levels[0]==60 && plan.Levels[8*12+10]==0 && plan.Grades.Count==12 &&
            plan.Grades[3*12+4]==new WalkLevels.Grade(60,45) &&
            plan.Grades[6*12+6]==new WalkLevels.Grade(15,0),
            "native timber treads give both connected Island shelves a stable floor and continuous flight");
        check(IslandTimber.Measure(12,11,(x,y)=>x==5 && y==6?102:Back(x,y),Rock,Ground)==null &&
            IslandTimber.Measure(12,11,Back,Rock,(x,y)=>Ground(x,y) || x==0)==null,
            "missing treads or a route that joins both landings reject a false Island rise");

        int StackedBack(int x,int y)=>Back(x,y-8);
        int StackedRock(int x,int y)=>Rock(x,y-8);
        bool StackedGround(int x,int y)=>y<=3 || y>=8 && Ground(x,y-8);
        int ShelfFoot(int x,int y)=>y==7 && x is >=3 and <=8?542:0;
        var shelves=IslandTimber.Measure(12,19,StackedBack,StackedRock,StackedGround,ShelfFoot);
        check(shelves!=null && shelves.Levels[2*12+5]==120 && shelves.Levels[9*12+5]==60 &&
            shelves.Levels[16*12+5]==0,
            "successive genuine cliff feet carry the staircase datum onto an isolated upper Island terrace");

        int Sand(int x,int y)=>y==4?(x==17?72:x==18?99:39):(x==19?75:74);
        int Stone(int x,int y)=>(x,y) switch {(16,0)=>394,(20,0)=>391,(20,6)=>541,_=>-1};
        check(IslandSouthSteps.Native(Sand,Stone) &&
            !IslandSouthSteps.Native(Sand,(x,y)=>(x,y)==(20,6)?542:Stone(x,y)) &&
            IslandSouthSteps.At(18,0)==new WalkLevels.Grade(60,45,WalkLevels.GradeShape.IslandSouth) &&
            IslandSouthSteps.At(19,3)==new WalkLevels.Grade(15,0,WalkLevels.GradeShape.IslandSouth) &&
            IslandSouthSteps.At(21,2)==null && IslandSouthSteps.At(18,4)==null &&
            IslandSouthSteps.Covers(270,0) && !IslandSouthSteps.Covers(269,0) &&
            IslandSouthSteps.Covers(324,56) && !IslandSouthSteps.Covers(325,56),
            "the native south entry stair joins the plateau and sand without changing the side walls or landing");
        var island=IslandSouthSteps.Flight(Reconstruction.Game);
        var guides=ElevationFiles.Seed(new("maps/island_s"),"fall").Stairs;
        check(island.Shelf==60 && island.Z(0)==48 && island.Z(64)==0 &&
            Enumerable.Range(0,64).All(y=>island.Z(y)>island.Z(y+1) &&
                island.Z(y)-island.Z(y+1)<1) &&
            guides.Contains(new StairGuide(true,270,0,322,0){Free=true}) &&
            guides.Contains(new StairGuide(false,270,64,325,64){Free=true}),
            "the calibrated Island South stair sits below the stone shelf and exposes both native landing guides");
    }

    static void FarmPassages(Action<bool,string> check)
    {
        int Back(int x,int y)=>y==43?562:y==38?745:537;
        int Wall(int x,int y)=>(x,y) switch {
            (10,42) or (69,42) or (68,9)=>544,(13,42) or (72,42)=>541,_=>-1
        };
        check(FourCornersPassages.Native(Back,Wall) &&
            !FourCornersPassages.Native((x,y)=>x==11 && y==41?226:Back(x,y),Wall) &&
            FourCornersPassages.Field(11,20)==60 && FourCornersPassages.Field(74,20)==60 &&
            FourCornersPassages.Field(74,38)==null,
            "the Four Corners connected planting fields use the adjoining shelf datum only at the native passages");
        check(FourCornersPassages.Grade(11,38)==new WalkLevels.Grade(60,48) &&
            FourCornersPassages.Grade(71,42)==new WalkLevels.Grade(12,0) &&
            FourCornersPassages.Grade(13,40)==new WalkLevels.Grade(36,24,WalkLevels.GradeShape.FarmPassageCheek) &&
            FourCornersPassages.Cheek(174) && FourCornersPassages.Cheek(210) &&
            !FourCornersPassages.Cheek(168) && !FourCornersPassages.Cheek(180) &&
            FourCornersPassages.Grade(11,43)==null,
            "both native dirt passages grade onto the lower field without lifting the side walls");
        check(FourCornersPassages.Stair(11,37) is {Ramp.High:48,Ramp.Shelf:60} &&
            FourCornersPassages.Stair(70,37) is {Ramp.High:48,Ramp.Shelf:60} &&
            FourCornersPassages.Stair(12,43)==null && FourCornersPassages.Stair(69,37)==null,
            "both dirt passages meet a depressed head inside their own shelf lanes");
        check(FourCornersCenter.Height(656,736,true)==0 && FourCornersCenter.Height(656,800,true)==48 &&
            FourCornersCenter.Height(632,800,true)==60 && FourCornersCenter.Height(656,824,true)==60 &&
            FourCornersCenter.Height(656,896,true)==0 &&
            Enumerable.Range(736,160).All(y=>y+FourCornersCenter.Height(656,y,true)<
                y+1+FourCornersCenter.Height(656,y+1,true)),
            "the rear stairs meet one lower floor and a seated approach, and return to ground without a fold");
        int PondBack(int x,int y)=>(x,y) switch {(72,31)=>1243,(75,31)=>1244,(73,32) or (74,32)=>1269,_=>-1};
        int PondWall(int x,int y)=>(x,y) switch {(72,31)=>183,(75,31)=>185,_=>-1};
        check(FourCornersPassages.EastPond.Native(PondBack,PondWall) &&
            !FourCornersPassages.EastPond.Native((x,y)=>y==31?PondBack(x,y):-1,PondWall) &&
            FourCornersPassages.EastPond.Covers(73,32) && !FourCornersPassages.EastPond.Covers(74,61),
            "the Four Corners upper pasture ponds and the separate south pool retain their own shelf datums");
        check(FourCornersWestTerrace.Height(420,64)==120 &&
            FourCornersWestTerrace.Height(420,126)==60 &&
            FourCornersWestTerrace.Height(575,300)==60 &&
            FourCornersWestTerrace.Height(528,460)==60 &&
            FourCornersWestTerrace.Height(576,460)==0 &&
            FourCornersWestTerrace.Height(560,560)==0 &&
            Enumerable.Range(352,208).All(y=>y+FourCornersWestTerrace.Height(575,y)<
                y+1+FourCornersWestTerrace.Height(575,y+1)),
            "the Four Corners west pasture traces a continuous upper shelf and slopes into the lower junction");

        Terrain RaisedPond(int height)
        {
            const int width=16;
            var tiles=new TileInfo[height/16];
            tiles[0]=new(true,FourCornersPond:true);
            var shore=new ShoreTile?[tiles.Length];
            shore[0]=new((Dry)0,Terrain.DefaultWater,null);
            var owner=new int[width*height];
            Array.Fill(owner,1,0,width*16);
            var frame=new Frame(width,height,new byte[3*width*height],owner,
                new[]{new Sprite(Kind.Ground,0,0,width,height),new Sprite(Kind.Water,0,0,width,16)},
                Array.Empty<Vector2>(),Tiles:tiles)
                {World=new(){Coast=shore}};
            return new Terrain(frame,tiles);
        }
        var tall=RaisedPond(96);
        var crop=RaisedPond(64);
        check(crop.FloorAt(52*16+8)==52 &&
              Enumerable.Range(0,16*64).All(i=>crop.FloorAt(i)==tall.FloorAt(i)),
              "the raised pond keeps its in-bounds shadow floor when the camera clips its end");
    }

    static void BeachFarmLandings(Action<bool,string> check)
    {
        const int width=47,height=24;
        int Board(int x,int y)=>y==11?736+x-40:y==14?768:-1;
        int Dirt(int x,int y)=>(y,x) switch {(12,40) or (13,41)=>338,(12,41) or (13,40)=>339,_=>-1};
        int Sand(int x,int y)=>y==15?76:y==16?39:-1;
        int Rock(int x,int y)=>y==16?x==39?544:x==42?541:-1:-1;
        bool Dry(int x,int y)=>y<=10 || y>=16 || x is 40 or 41;
        var plan=BeachFarmWalk.Measure(width,height,Board,Dirt,Sand,Rock,Dry);
        check(plan is not null && plan.Levels[1]==60 && plan.Levels[22*width+18]==0 &&
            plan.Grades.Count==10 && plan.Grades[11*width+40]==new WalkLevels.Grade(60,48) &&
            plan.Grades[15*width+41]==new WalkLevels.Grade(12,0),
            "the mixed Beach Farm staircase separates two connected floor levels across the full map");
        check(BeachFarmWalk.Measure(width,height,Board,Dirt,Sand,(x,y)=>-1,Dry)==null &&
            BeachFarmWalk.Measure(width,height,Board,Dirt,Sand,Rock,(x,y)=>Dry(x,y) || x==0)==null,
            "missing rock cheeks or a walkable flat bypass reject an artificial Beach Farm terrace");

        var site=plan?.Stairs?.SingleOrDefault();
        check(site is {Ramp:{Left:640,Right:672,Top:185,Bottom:256,Shelf:60,High:48,Low:0}} &&
            site.CoversTile(40,10) && !site.CoversTile(39,10),
            "the Beach Farm stair site uses the first painted board and includes its upper dirt approach");
        if(plan==null || site==null)return;
        Terrain Capture(MapWindow area)
        {
            int columns=area.Width/16;
            var tiles=new TileInfo[columns*(area.Height/16)];
            for(int i=0;i<tiles.Length;i++)
            {
                int x=area.X/16+i%columns,y=area.Y/16+i/columns;
                int global=y*width+x;
                tiles[i]=new(false,Walkable:Dry(x,y),
                    NativeWalk:plan.Levels[global]<0?null:plan.Levels[global],
                    NativeGrade:plan.Grades.TryGetValue(global,out var grade)?grade:null,
                    NativeStair:site.CoversTile(x,y)?site:null);
            }
            int size=area.Width*area.Height;
            var frame=new Frame(area.Width,area.Height,new byte[size*3],new int[size],
                new[]{new Sprite(Kind.Ground,0,0,area.Width,area.Height)},Array.Empty<Vector2>(),Tiles:tiles,Area:area)
                {Reconstruction=Reconstruction.Game,FixedTerraces=true};
            return new Terrain(frame,tiles);
        }

        var wide=new MapWindow(608,128,96,160);
        var close=new MapWindow(624,160,64,128);
        var open=Capture(wide);
        var crop=Capture(close);
        int Pixel(MapWindow area,int x,int y)=>(y-area.Y)*area.Width+x-area.X;
        check(Near(open.Height(Pixel(wide,632,172)),60) &&
            open.Height(Pixel(wide,655,178)) is >48 and <60 &&
            Near(open.Edges(Pixel(wide,655,185)).Top,48) && Near(open.Height(Pixel(wide,655,256)),0) &&
            Enumerable.Range(160,98).All(y=>Near(open.Height(Pixel(wide,655,y)),crop.Height(Pixel(close,655,y)))),
            "the measured timber approach dips to its first board, retains the outer shelf and meets the same low floor in a crop");

        Terrain Return(int origin)
        {
            const int viewWidth=48,viewHeight=64;
            var tiles=new TileInfo[12];
            for(int y=0;y<4;y++)tiles[y*3+1]=new(false,BeachEastReturn:origin+y*16<192);
            var frame=new Frame(viewWidth,viewHeight,new byte[viewWidth*viewHeight*3],new int[viewWidth*viewHeight],
                new[]{new Sprite(Kind.Ground,0,0,viewWidth,viewHeight)},Array.Empty<Vector2>(),Tiles:tiles,
                Area:new(768,origin,viewWidth,viewHeight)){Reconstruction=Reconstruction.Game,FixedTerraces=true};
            return new Terrain(frame,tiles);
        }
        var fullReturn=Return(144);
        var clippedReturn=Return(160);
        int covered=26;
        check(fullReturn.IsFace(16*48+covered) && clippedReturn.IsFace(covered) &&
            Near(fullReturn.Height(16*48+covered),clippedReturn.Height(covered)) &&
            Near(clippedReturn.Height(covered),57.77778f) && Near(clippedReturn.Height(20),60),
            "the Beach Farm approach return keeps its bevel and shelf height when the previous crest is outside the camera");
    }
}
