using System.Numerics;

namespace StardewPBR;

internal static class CaveCourseChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const byte stone=MineLobbyArt.Rock,floor=MineLobbyArt.Floor,empty=MineLobbyArt.Void;
        static CaveCourses Layout(int[] tiles,int split=-1)
        {
            var foot=Enumerable.Repeat((byte)12,16).ToArray();
            return new(3,tiles.Length,(x,y)=>x==1?new CaveCourses.Stamp(
                y==split?"mine_dark":"mine",tiles[y],foot):null);
        }

        static Scene Room(CaveCourses? courses,int origin,int height,Func<int,int,byte> surface)
        {
            int n=48*height;
            var ink=new byte[n];
            var owner=new int[n];
            for(int i=0;i<n;i++)
            {
                ink[i]=surface(i%48,i/48+origin);
                owner[i]=ink[i]==stone?1:0;
            }
            var f=new Frame(48,height,new byte[3*n],owner,new[]{
                new Sprite(Kind.Ground,0,0,48,height),new Sprite(Kind.Ridge,16,0,16,height)},
                Array.Empty<Vector2>(),Tiles:new TileInfo[3*height/16],Area:new MapWindow(0,origin,48,height));
            f.World.MineWallPaint=ink;
            f.World.CaveCourses=courses;
            return new Scene(f);
        }

        foreach(bool mirror in new[]{false,true})
        {
            int side=mirror?71:72;
            int turn=mirror?68:111;
            var stack=Layout(new[]{turn,turn+16,turn+32,turn+48,side,side+16,side+32,side+48});
            byte Paint(int x,int y)
            {
                int u=mirror?47-x:x;
                if(y>=124 || u<16 || u==17 && y is >=76 and <80)return floor;
                return u<32?stone:empty;
            }
            var room=Room(stack,0,144,Paint);
            int x=mirror?29:18;
            check(stack.Count==2 && room.Pick(x,67).Point.Z==44 &&
                room.Pick(x,92).Point.Z is >26 and <30 && room.Pick(x,123).Point.Z<1 &&
                room.Pick(x,124).Point.Z==0 && room.Pick(mirror?32:15,67).Point.Z==0,
                $"visible {side} turn rises from its own foot to the adjoining cap despite floor alongside it");
            check(Enumerable.Range(64,60).All(y=>room.Pick(x,y).Point.Y<room.Pick(x,y+1).Point.Y) &&
                room.Blocks(92*48+x,15,-1,false),
                $"the {side} strip projects in order and stops a ray through its visible face");
            var cut=Room(stack,64,48,Paint);
            check(Enumerable.Range(0,48).All(y=>cut.Pick(x,y).Point.Z==room.Pick(x,y+64).Point.Z),
                $"the {side} wall retains its floor socket outside the camera");
        }
        // A narrow open side (236) joins the wider wall top. The
        // exposed floor alongside ends one row above the full stamp.
        var sideCap=Room(Layout(new[]{236,72,88,104,120}),0,96,
            (x,y)=>y<16?x<16?floor:x<21?stone:empty:
                y<76 && x is >=16 and <32?stone:floor);
        check(Enumerable.Range(16,16).All(x=>sideCap.Pick(x,17).Point.Z==44) &&
            sideCap.Pick(15,15).Point.Z==0 && sideCap.Pick(16,76).Point.Z==0,
            "a foreshortened side strip meets the entire cap without lowering a channel through its first rows");
        check(Layout(new[]{71,87,104,119}).Count==0 && Layout(new[]{72,88,104,120},2).Count==0 &&
            Layout(new[]{71,87,103}).Count==0,
            "an unmatched or mixed-sheet stack defers to the exposed material");
        check(Layout(new[]{73,48,96,112}).Count==1 && Layout(new[]{76,92,64,124}).Count==1 &&
            Layout(new[]{67,83,99,115}).Count==1 && DungeonArt.Tile(Design.MapDungeonElevator,0,48) &&
            DungeonArt.Surface(64)==Kind.Ridge && DungeonArt.Surface(48)==Kind.Ridge &&
            !DungeonArt.Ink(Design.MapDungeonElevator,2,48),
            "both elevator states, the call plate backing and ladder share the enclosing course");
        check(Layout(new[]{4,20,36,52}).Count==1 && Layout(new[]{5,21,50,53}).Count==1 &&
            Layout(new[]{6,22,38,54}).Count==1 && Layout(new[]{4,22,38,54}).Count==0,
            "a complete timber stack carries one uninterrupted rock course behind the posts");
        check(Layout(new[]{7,23,39,55}).Count==1 && Layout(new[]{8,24,40,56}).Count==1 &&
            Layout(new[]{69,85,98,114,133}).Count==1 && Layout(new[]{76,98,114,124}).Count==1 &&
            Layout(new[]{93,109,97,141,157}).Count==1,
            "moss, roots and either handed sconce occupy their own native wall rows");
        check(DungeonArt.Surface(140)==Kind.Ground && DungeonArt.Surface(188)==Kind.Ground &&
            Enumerable.Range(0,352).All(n=>DungeonArt.Surface(n)!=Kind.Ridge && !DungeonArt.EntryWall(n) ||
                CaveCourses.Profile(n,false)!=null) &&
            Enumerable.Range(0,320).All(n=>!VolcanoArt.Wall(n) || CaveCourses.Profile(n,true)!=null),
            "every native mine and basalt wall has a sprite recipe and the dirt stamps stay on the floor");
        CaveCourses.Stamp Rock(int n)=>new("Maps/Mines/mine",n,Enumerable.Repeat((byte)12,16).ToArray(),
            Enumerable.Repeat((byte)52,256).ToArray());
        foreach(int[] run in new[]{new[]{111,127,143,159,175,191,207,223,72,88,104,120},
            new[]{68,84,100,116,132,148,164,180,71,87,103,119}})
        {
            var course=new CaveCourses(1,run.Length,(x,y)=>Rock(run[y]));
            for(int y=0;y<run.Length;y++)course.Place(0,y,Rock(run[y]));
            course.JoinFragments();
            check(Enumerable.Range(0,128).All(y=>course.Mesh(7,y)!.Cell(7,y).Center>43) &&
                course.Mesh(7,162)!.Cell(7,162).Center is >20 and <24 &&
                course.Mesh(7,191)!.Cell(7,191).Center<1,
                $"long {run[0]} return continues as ceiling until the single descending face");
        }
        var loose=new CaveCourses(2,4,(_,_)=>null);
        int[] broken={72,159,104,120};
        for(int y=0;y<4;y++)
        for(int x=0;x<2;x++)loose.Place(x,y,Rock(broken[y]));
        loose.Place(0,2,Rock(132));
        loose.JoinFragments();
        check(loose.Mesh(0,32,132) is {Index:132} patch && patch.Cell(7,8)==loose.Mesh(0,32,104)!.Cell(7,8) &&
            ReferenceEquals(loose.Mesh(0,16),loose.Mesh(16,16)) && loose.Mesh(0,16)!.Index==159 &&
            Enumerable.Range(0,63).All(y=>loose.Mesh(0,y)!.Cell(2,y).Bottom==loose.Mesh(0,y+1)!.Cell(2,y+1).Top),
            "an interrupted column reuses the socket with its original art and a partial second layer cannot tear it");
        // Change only the base silhouette under repeated wall tiles.
        // Compare every quad, including the horizontal socket itself.
        var tone=Enumerable.Range(0,256).Select(i=>(byte)(
            (i%16-8)*(i%16-8)+(i/16-7)*(i/16-7)<12?120:38)).ToArray();
        CaveCourses Pair(int toe)=>new(2,4,(x,y)=>new CaveCourses.Stamp("mine",
            73+16*y,Enumerable.Repeat((byte)(y==3?toe:16),16).ToArray(),tone));
        var deep=Pair(16);
        var shortFoot=Pair(10);
        var cells=Enumerable.Range(0,16*48);
        check(ReferenceEquals(deep.Mesh(2,18),deep.Mesh(18,18)) &&
            cells.All(i=>deep.Mesh(i%16,i/16)!.Cell(i%16,i/16)==shortFoot.Mesh(i%16,i/16)!.Cell(i%16,i/16)) &&
            deep.Mesh(4,54)!.Cell(4,54).Center>shortFoot.Mesh(4,54)!.Cell(4,54).Center,
            "one cached mesh per native row, with no toe displacement above the base");
        var fitted=Room(shortFoot,0,80,(x,y)=>x<32 && y<58?stone:floor);
        check(cells.All(i=>Math.Abs(fitted.Pick(i%16,i/16).Point.Z-
            shortFoot.Mesh(i%16,i/16)!.Cell(i%16,i/16).Center)<.001f) &&
            fitted.Pick(8,23).Point.Z>fitted.Pick(0,23).Point.Z+.2f,
            "world picks use the actual sprite vertices and the painted boulder stands proud of its row");
        check(Enumerable.Range(0,16).All(x=>Enumerable.Range(0,3).All(r=>
            deep.Mesh(x,r*16)!.Cell(x,15).Bottom==deep.Mesh(x,r*16+16)!.Cell(x,0).Top)),
            "all four independent rows meet on the same joint");
        int[] clipped={-1,86,97,118,134};
        var partial=new CaveCourses(1,5,(x,y)=>y==0?null:new CaveCourses.Stamp(
            "mine",clipped[y],Enumerable.Repeat((byte)10,16).ToArray()));
        check(partial.Mesh(0,0)==null && partial.Mesh(1,16)!=null &&
            partial.Mesh(1,32)!.Cell(1,32)==Layout(new[]{70,86,97,118,134}).Mesh(17,32)!.Cell(1,32),
            "a diagonal beginning at the neck keeps its normal lamp row without creating a cap in the void");
        var bend=Layout(new[]{68,84,100,116,132,71,87,103,119});
        check(Enumerable.Range(0,80).All(v=>bend.Mesh(25,v)!.Cell(25,v).Center==44) &&
            bend.Mesh(25,107)!.Cell(25,107).Center is >26 and <30,
            "an extended returning stack keeps the whole side at ceiling height until its front turns down");
        int[][] lightRows={new[]{94,110,65,81,158},new[]{-1,74,66,82,122}};
        var lamps=new CaveCourses(3,5,(x,y)=>x==0 || lightRows[x-1][y]<0?null:
            new CaveCourses.Stamp("Maps/Mines/mine",lightRows[x-1][y],
                Enumerable.Repeat((byte)12,16).ToArray(),Enumerable.Repeat((byte)220,256).ToArray()));
        var lit=Room(lamps,0,80,(x,y)=>x<16 || y<16?empty:y<76?stone:floor);
        var bulb=new LampFace(32,49,4);
        check(lamps.Count==2 && lamps.Lamps.Single()==bulb &&
            Enumerable.Range(16,48).All(y=>Math.Abs(lit.Terrain!.Height(y*48+31)-lit.Terrain.Height(y*48+32))<.001f) &&
            lit.Terrain!.CaveBulbs.Count==1 &&
            Survey.Prepare(lit).Ground.Count(p=>p.Transmits)==CaveLantern.Panels.Count(p=>p.Glass) &&
            new InteriorLight(InteriorLightKind.Map,new(32,49)).CaveLamp(lit,bulb) is { FittedBulb:true } emitter &&
            lit.World.Landscape.Value.Single(m=>m.Owner==emitter.Exclude) is var model &&
            model.Model==CaveLantern.Metal && model.Offset==emitter.Point &&
            lit.Pick(32,48).Point.Z>emitter.Point.Z,
            "a paired lantern spanning a five-row turn and a straight run joins at one always-lit socket with two solid rims");
        var packet=new GpuFrame {World=lit};
        new OrbitLight(lit,Sky.Interior,default).Emitters(packet,1);
        lit.LiveEmitters=Array.Empty<Emitter>();
        packet.ResolveLights();
        check(packet.Fixtures.Single()==lit.WallLights.Single() && !lit.WallLights[0].ReplacedLive,
            "the review and game scene retain one physical lamp when the entire live light set disappears");
        var partials=new CaveCourses(3,3,(_,_)=>null);
        partials.Place(0,0,Rock(65) with {Sheet="Maps/Mines/mine_frost_dark"});
        partials.Place(2,0,Rock(98));
        partials.Place(2,1,Rock(114));
        partials.JoinFragments();
        var fragment=partials.Fixtures(new(0,0,48,48)).Single();
        var cropped=partials.Fixtures(new(17,18,31,30)).Single();
        check(fragment.Face==new LampFace(16,17,4) && cropped.Center+new Vector3(17,18,0)==fragment.Center &&
            partials.Mesh(0,0)!.Lantern!=null && partials.Mesh(32,16)!.Lantern==null,
            "a lone upper lamp quarter owns its fitting across a crop, with roots excluded");
        var range=Enumerable.Range(0,81).Select(i=>CaveLantern.Energy(400,new(0,10+i*.1f,-20))).ToArray();
        check(range.Min()>range.Max()*.65f && range.Zip(range.Skip(1),(a,b)=>Math.Abs(a-b)).Max()<.01f &&
            CaveLantern.Energy(400,new(0,1,20))==0,
            "the retaining ring casts a soft partial shadow below and the cap blocks the upward cone");
        foreach(int id in new[]{97,113})
        {
            var one=new CaveCourses(1,1,(_,_)=>null);
            one.Place(0,0,Rock(id) with {Tone=Enumerable.Repeat((byte)220,256).ToArray()});
            var light=Room(one,0,32,(x,y)=>x<16 && y<16?stone:floor).Terrain!;
            var center=light.CaveBulbs.Values.Single().Center;
            var glass=CaveLantern.Panels.Where(p=>p.Glass).ToArray();
            check(center.X==(id==97?8.5f:7.5f) && Math.Abs(center.Y-center.Z-9)<.001f &&
                glass.Count(p=>p.N==-Vector3.UnitZ)==12 &&
                glass.Where(p=>p.N.Z==0).All(p=>Math.Abs(new Vector2(p.A.X,p.A.Y).Length()-1.8f)<.001f),
                $"the {id} wick projects onto its painted core, with centred glass and an open lower aperture");
        }
        var twoFeet=new CaveCourses(3,8,(x,y)=>{
            int id=x switch {1 when y>=4=>71+16*(y-4),2 when y<4=>73+16*y,_=>-1};
            return id<0?null:new CaveCourses.Stamp("mine",id,Enumerable.Repeat((byte)12,16).ToArray());
        });
        check(twoFeet.Seams(Enumerable.Repeat(stone,48*128).ToArray(),48,128,0,0)==null,
            "wall stacks separated by an actual landing have no overlapping side joint");
        var turns=new CaveCourses(3,8,(x,y)=>{
            int id=x switch {1 when y>=4=>71+16*(y-4),2 when y<=4=>69+16*y,_=>-1};
            return id<0?null:new CaveCourses.Stamp("mine",id,Enumerable.Repeat((byte)12,16).ToArray());
        });
        var step=Room(turns,0,128,(x,y)=>x<16?floor:x<32?
            y<64?empty:x==31 && y is >=70 and <80 || y>=124?floor:stone:y<76?stone:floor);
        check(step.Pick(31,65).Point.Z==44 && step.Pick(32,65).Point.Z is >7 and <11 &&
            step.Pick(31,72).Point.Z==0 && step.Pick(32,76).Point.Z==0 &&
            Survey.Prepare(step).Walls.Any(wall=>wall.Count>1 && wall.Contact is { RockSide:true } p &&
                p.A.X==32 && p.C.X==32 && Math.Abs(p.A.Z-p.C.Z)>30),
            "a cap alongside another course's toe keeps both heights and closes their physical side");
        // A two-pixel notch in the toe of a diagonal wall used to strike
        // a vertical gutter through every stone up to the cap.
        static float[] Face(bool notch,bool rockInk,out float[] mass)
        {
            const int w=48,h=80;
            var paint=new byte[w*h];
            for(int i=0;i<w*h;i++)paint[i]=i/w<66-(notch && i%w is 23 or 24?3:0)?stone:floor;
            var relief=new CliffReliefField(w,h,(x,y)=>paint[y*w+x]!=stone?(0u,false):
                (rockInk && (x-23)*(x-23)+(y-35)*(y-35)<10?0xff858585u:0xff242424u,false),new());
            var bed=CavePerimeter.Build(paint,w,h,null,0,0);
            return CaveBoulders.Shape(bed,paint,relief,w,h,null,out mass);
        }
        var notched=Face(true,false,out _);
        var plain=Face(false,false,out _);
        var rounded=Face(false,true,out var bulge);
        int mid=36*49+24;
        check(Math.Abs(notched[mid]-plain[mid])<.4f && notched[63*49+24]==0 &&
            notched[66*49+30]==0 && notched[24]==44,
            "a notched foot does not project a matching gutter up the chamber");
        check(rounded[mid]>plain[mid]+.25f && bulge[mid]>.9f && bulge[mid+17]==0 &&
            CaveBoulders.Detail(bulge,49,mid-3,Vector3.UnitY).X<-.15f &&
            CaveBoulders.Detail(bulge,49,mid+2,Vector3.UnitY).X>.15f,
            $"each painted boulder has a raised centre and two differently lit rounded shoulders ({rounded[mid]-plain[mid]:F2} rise, {bulge[mid]:F2} relief)");
        check(Enumerable.Range(0,66).All(y=>rounded[y*49+24]-rounded[(y+1)*49+24]<1) &&
            Math.Abs(rounded[mid+49*16]-plain[mid+49*16])<.001f,
            $"rounding stays local to a boulder and keeps every front-to-back contact ordered ({rounded[mid+49*16]-plain[mid+49*16]:F4} residual)");
        var cavities=Enumerable.Repeat(stone,12*12).ToArray();
        cavities[13]=empty;
        cavities[0]=empty;
        for(int y=4;y<7;y++)
        for(int x=4;x<7;x++)cavities[y*12+x]=empty;
        var outside=CavePerimeter.OpenSpace(cavities,12,12);
        check(!outside[13] && outside[0] && outside.Count(v=>v)==10,
            "matte freckles do not extrude through the boulders, while real holes and map edges retain returns");
        var roomSides=Room(null,0,80,(x,y)=>y<4?empty:y>=64 || x is <19 or >23?floor:stone);
        check(roomSides.Pick(19,7).Point.Z==44 && roomSides.Pick(23,7).Point.Z==44 &&
            roomSides.Pick(21,63).Point.Z<1 && roomSides.Pick(18,7).Point.Z==0,
            "unrecognized cave palettes use the directed foot even when the entire wall is only five pixels wide");
        var corner=Room(Layout(new[]{72,88,104,120}),0,80,
            (x,y)=>x is <16 or >=32 || y>=60 || x==17 && y is >=20 and <26?floor:stone);
        var joints=Survey.Prepare(corner).Ground.Where(p=>p.Unpainted && p.RockSide &&
            p.A.X==17 && p.B.X==18 && Math.Abs(p.A.Y-p.A.Z-20)<.001f).ToArray();
        check(joints.Any(p=>p.A.Z>30 && p.D.Z==0 && p.C.Z==0) && corner.Pick(17,22).Point.Z==0,
            "a visible floor notch closes on its camera ray while remaining flat and open");
        var channel=Room(null,0,80,(x,y)=>x is <12 or >36?empty:x==24?floor:stone);
        check(channel.Pick(24,42).Point.Z==0 && channel.Pick(12,42).Point.Z>40 &&
            channel.Pick(36,42).Point.Z>40 && channel.Pick(22,42).Point.Z==channel.Pick(26,42).Point.Z,
            "opposite cave returns rise independently on both sides of a one-pixel passage");
    }
}
