using System.Numerics;

namespace StardewPBR;

internal static class DungeonChecks
{
    internal static void Run(Action<bool,string> check)
    {
        CaveCourseChecks.Run(check);
        var caveSky=Sky.Cave(900);
        check(caveSky.Underground && caveSky.Ambient==Sky.Interior.Ambient*.20f &&
            caveSky.Beam==Vector3.Zero && caveSky.WindowBeam==Vector3.Zero && !Sky.Interior.Underground,
            "cave base is one fifth of a room and admits no direct sunlight");
        check(InteriorLight.CaveExposure(.22f)==1 && InteriorLight.CaveExposure(.72f) is >.21f and <.23f,
            "ice floors retain highlight headroom without dimming dark ore rooms");
        const string room="UndergroundMine31";
        check(InteriorLight.CavePin(room,room,room+"_MapLight_6_4_Glow",true,false)==InteriorLightKind.CaveGlow &&
            InteriorLight.CavePin(room,room,"Mines_31_4_2_4",false,false)==InteriorLightKind.Ladder &&
            InteriorLight.CavePin(room,room,"Mines_31_4_2_5",false,false)==null &&
            InteriorLight.CavePin(room,"Mine","Mines_31_4_2_4",false,false)==null &&
            InteriorLight.CavePin(room,room,"Mines_31_4_2_4",false,true)==null,
            "one light per mine socket, omitting duplicate glow stamps, players and other floors");
        check(InteriorLight.CavePin(room,room,"Mine_31_Elevator",false,false)==InteriorLightKind.Elevator &&
              InteriorLight.CavePin(room,room,"Mine_5_Elevator",false,false)==null &&
              InteriorLight.CavePin(room,room,"Mine_31_Elevator",false,true)==null,
              "the active elevator supplies one independent light on its own floor only");
        var fixture=new Emitter(Vector3.One,Vector3.One,149);
        check(InteriorLight.Modulate(fixture,Vector3.Zero,1,1,true)?.Reach==149 &&
            InteriorLight.Modulate(fixture,Vector3.Zero,1,1)?.Reach==114,
            "cave fixture falloff extends beyond the house lamp radius without changing houses");
        check(new[]{"mine","mine_dark","mine_frost","mine_lava","mine_lava_dark","mine_desert","mine_desert_dark"}
                .All(name=>DungeonArt.Sheet("Maps\\Mines\\"+name)) &&
              !DungeonArt.Sheet("Mods/Custom/mine_frost") && !DungeonArt.Sheet("Maps/Mines/mine_extra"),
            "the native mine palettes include dark Skull Cavern's matching stone tile layout");
        check(new[]{"mine_slime","mine_slime_dangerous","mine_quarryshaft","mine_frost_dark",
              "mine_frost_dark_dangerous","mine_dino","mine_desert_dark_dangerous"}
              .All(name=>DungeonArt.TerrainSheet("Maps\\Mines\\"+name) && !DungeonArt.Sheet("Maps/Mines/"+name)) &&
              !DungeonArt.TerrainSheet("Mods/Maps/Mines/mine_quarryshaft"),
            "alternate native mine palettes trace terrain without borrowing the base fixture atlas");
        check(DungeonArt.Matte(DungeonArt.Backdrop("maps/mines/mine_slime_dangerous"),0,0,0) &&
              DungeonArt.Matte(DungeonArt.Backdrop("maps/mines/mine_desert_dark_dangerous"),1,0,1) &&
              DungeonArt.Matte(DungeonArt.Backdrop("maps/mines/mine_quarryshaft"),29,14,29) &&
              !DungeonArt.Matte(DungeonBackdrop.Quarry,50,42,42) &&
              !DungeonArt.Matte(DungeonBackdrop.Desert,107,39,45),
            "the alternate mine backdrops clear depth while retaining the native dark masonry");
        check(new[]{"FarmCave","Island_FarmCave","IslandSouthEastCave","SkullCave","WitchWarpCave"}
                .All(name=>DungeonArt.FixedCave("Maps\\"+name)) &&
              !DungeonArt.FixedCave("Maps/MasteryCave") && !DungeonArt.FixedCave("Mods/Cave/Maps/FarmCave"),
            "fixed cave stone fitting is scoped to native rooms that use the mine atlas");
        check(DungeonArt.CompactCave("Maps/IslandNorthCave1") && DungeonArt.CompactCave("Maps/IslandWestCave1") &&
              DungeonArt.CompactSheet("Maps\\Cave") && !DungeonArt.CompactSheet("Maps/Mines/mine") &&
              DungeonArt.CompactSurface(8)==Kind.Ridge && DungeonArt.CompactSurface(34)==Kind.Ground &&
              DungeonArt.CompactMatte(6,1,7) && !DungeonArt.CompactMatte(30,32,44),
            "small island caves use their own backdrop and keep puzzle stones out of the wall course");
        check(MasteryCaveArt.Native("Maps\\MasteryCave") && MasteryCaveArt.Sheet("Maps/MasteryCaveTilesheet") &&
              !MasteryCaveArt.Native("Mods/Caves/Maps/MasteryCave") &&
              MasteryCaveArt.Surface(120,78,58,40)==MineLobbyArt.Rock &&
              MasteryCaveArt.Surface(120,97,58,40)==MineLobbyArt.Floor &&
              MasteryCaveArt.Surface(120,189,33,20)==MineLobbyArt.Floor &&
              MasteryCaveArt.Surface(100,189,33,20)==MineLobbyArt.Rock &&
              MasteryCaveArt.Surface(43,44,19,64)==MineLobbyArt.Void &&
              MasteryCaveArt.Surface(120,13,5,3)==MineLobbyArt.Void,
            "Mastery Cave fits the altar wall and the entrance between painted foliage and rock");
        check(DungeonArt.Lair("Maps/BugLand") && DungeonArt.LairSheet("Maps\\BugLandTiles") &&
              !DungeonArt.Lair("Maps/BugLandTiles") && DungeonArt.LairSurface(41)==Kind.Ridge &&
              DungeonArt.LairSurface(50)==Kind.Ridge && DungeonArt.LairSurface(32)==Kind.Ground &&
              DungeonArt.LairSurface(40)==Kind.Ground && DungeonArt.LairSurface(76)==Kind.Ground,
            "Bug Lair ledges use their native ridge rows and leave floor shadows and props separate");
        byte[] rim={MineLobbyArt.Void,MineLobbyArt.Rock,MineLobbyArt.Rock,MineLobbyArt.Void,
            MineLobbyArt.Void,MineLobbyArt.Floor,MineLobbyArt.Rock,MineLobbyArt.Void,
            MineLobbyArt.Rock,MineLobbyArt.Void,MineLobbyArt.Void,MineLobbyArt.Rock};
        DungeonArt.CutDetachedStone(rim,4,3);
        check(rim[1]==MineLobbyArt.Rock && rim[2]==MineLobbyArt.Rock && rim[5]==MineLobbyArt.Floor &&
              rim[6]==MineLobbyArt.Rock && rim[8]==MineLobbyArt.Void && rim[11]==MineLobbyArt.Void,
            "Mastery Cave retains the connected stone shell without isolated flecks in orbit");
        var chamber=new byte[8*6];
        for(int y=0;y<6;y++)
        {
            chamber[y*8]=MineLobbyArt.Floor;
            chamber[y*8+7]=MineLobbyArt.Floor;
            chamber[y*8+4]=MineLobbyArt.Floor;
        }
        DungeonArt.CutDetachedBorderFloor(chamber,8,6,i=>i==23);
        check(Enumerable.Range(0,6).All(y=>chamber[y*8]==MineLobbyArt.Void &&
              chamber[y*8+4]==MineLobbyArt.Floor && chamber[y*8+7]==MineLobbyArt.Floor),
            "the cave cutaway removes detached border paint and keeps the inner floor and wet strip");
        chamber[0]=chamber[1]=chamber[2]=chamber[3]=MineLobbyArt.Floor;
        for(int y=1;y<6;y++)chamber[y*8]=MineLobbyArt.Floor;
        DungeonArt.CutDetachedBorderFloor(chamber,8,6,i=>i==23);
        check(Enumerable.Range(0,6).All(y=>chamber[y*8]==MineLobbyArt.Floor),
            "an edge connected to the playable chamber remains physical ground");
        check(DungeonArt.Surface(69)==Kind.Ridge && DungeonArt.Surface(77)==Kind.Ridge &&
              DungeonArt.Surface(115)==Kind.Ridge && DungeonArt.Surface(226)==Kind.Paving &&
              DungeonArt.Surface(138)==Kind.Ground && MineLobbyArt.VoidInk(5,3,4) &&
              !MineLobbyArt.VoidInk(16,17,15),
            "mine darkness, stone courses, rail beds and painted floor are distinct");

        check(DungeonArt.Tile(Design.MapDungeonLadder,2,99) &&
              !DungeonArt.Tile(Design.MapDungeonLadder,2,115) &&
              DungeonArt.Ink(Design.MapDungeonLadder,3*16+8,4*16+7) &&
              !DungeonArt.Ink(Design.MapDungeonLadder,3*16+8,4*16+10),
            "the four native ladder courses retain both rails and leave exposed stone between rungs");
        check(new[]{4,5,6}.All(cap=>Enumerable.Range(0,4).All(row=>DungeonArt.Timber(cap,row,cap+16*row))) &&
              DungeonArt.Timber(5,2,50) && DungeonArt.Timber(6,1,51) &&
              !DungeonArt.Timber(4,2,50) && !DungeonArt.Timber(6,1,20) && !DungeonArt.Timber(3,0,3),
            "variable-width mine shoring accepts the native hardware but rejects mismatched posts");
        check(DungeonArt.Ink(Design.MapDungeonTimber,6*16+8,16+14) &&
              !DungeonArt.Ink(Design.MapDungeonTimber,6*16+1,16+14) &&
              DungeonArt.Ink(Design.MapDungeonTimber,4*16+12,2*16+5),
            "the timber in tile 22 and its crosspiece leave stone visible beside the post");
        var shoring=Builder.Make(Design.MapDungeonTimber,16,64,8);
        check(shoring.Column(7,8)>=44 && shoring.Column(2,8)==0 && shoring.Underside(2,11)>0 &&
              !shoring.BlocksColumn(2,11,31,40) && shoring.BlocksColumn(2,11,47,50),
            "timber posts stand clear of the backing rock and light passes between the raised headers");
        var bell=Builder.Make(Design.MapDungeonBell,16,64,8);
        check(bell.Hit(7,25,out float lip,out _) && lip>45 && shoring.Hit(7,25,out float wood,out _) &&
            lip>wood+4 && bell.ForwardDepth>=9 && DungeonArt.Ink(Design.MapDungeonBell,3*16+8,3*16+9),
            "the bell sits ahead of its timber and has its own forward clearance");
        var ladder=Builder.Make(Design.MapDungeonLadder,16,64,6);
        check(ladder.Column(2,2)>42 && ladder.Column(8,0)==0 && ladder.Underside(8,3)>0,
            "the ladder has load-bearing rails and raised rungs with space below");

        check(VolcanoArt.Sheet("Maps/Mines/volcano_dungeon") &&
              !VolcanoArt.Sheet("Maps/Mines/volcano_caldera") &&
              new[]{69,91,148,164,180,196,208,211,224,227,241,244,267,317}.All(VolcanoArt.Wall) &&
              !new[]{32,76,258,274,320,405,544}.Any(VolcanoArt.Wall),
            "the volcano cliff courses keep loose stone, cutaway, lava lips and ruins separate");
        check(VolcanoArt.LavaFloor("Maps\\Mines\\volcano_dungeon",4) &&
              !VolcanoArt.LavaFloor("Maps/Mines/volcano_dungeon",142) &&
              !VolcanoArt.LavaFloor("Maps/Mines/mine_lava",4) &&
              VolcanoArt.Matte(76,0,0,0) && !VolcanoArt.Matte(164,50,49,79),
            "native molten tiles and open space differ from the refill pool and basalt");
        check(VolcanoArt.TerrainInstance("99","VolcanoDungeon1",1,220)!=
              VolcanoArt.TerrainInstance("99","VolcanoDungeon1",1,221) &&
              VolcanoArt.TerrainInstance("99","VolcanoDungeon0",0,220)==
              VolcanoArt.TerrainInstance("99","VolcanoDungeon0",0,221) &&
              VolcanoArt.TerrainInstance("99","VolcanoDungeon5",5,220)==
              VolcanoArt.TerrainInstance("99","VolcanoDungeon5",5,221),
            "moving volcano layouts keep different drafts and fixed chambers share their draft across visits");

        var viewArea=new MapRegion(0,0,54,50);
        bool Wall(int x,int y)=>x is >=20 and <32 && y is >=10 and <38 ||
            x is >=42 and <44 && y is >=12 and <14;
        bool Floor(int x,int y)=>!Wall(x,y);
        var sides=CliffTracing.CaveSides(ElevationEdits.Empty,viewArea,Wall,Floor,(_,_)=>0);
        check(sides.Stencils.Count(stroke=>stroke.AX==20 && stroke.BX==20)==28 &&
              sides.Stencils.Count(stroke=>stroke.AX==32 && stroke.BX==32)==28 &&
              sides.Stencils.Count(stroke=>stroke.AY==10 && stroke.BY==10)==12 &&
              sides.Stencils.All(stroke=>stroke.Line==CliffLine.Single && stroke.AX<42) &&
              !sides.Authored().HasEdits && CliffTracing.CaveSides(sides,viewArea,Wall,Floor,(_,_)=>0).SameGeometry(sides),
            "a level cave plan keeps exact side and rear stone contacts but ignores tiny isolated flecks");
        check(DungeonArt.SkullEntry("Maps/SkullCave") && DungeonArt.WitchEntry("Maps/WitchWarpCave") &&
              !DungeonArt.EntryRoom(true,16,10,(_,_)=>-1) &&
              DungeonArt.EntryRoom(true,16,10,(x,y)=>(x,y) switch {(6,0)=>93,(4,1)=>65,(9,4)=>133,_=>-1}) &&
              DungeonArt.EntryWall(299) && DungeonArt.EntryWall(351) &&
              !DungeonArt.EntryWall(345) && !DungeonArt.EntryWall(287),
            "the native Skull Cavern entry joins the carved shrine and inset door to the stone course");

        var caveView=new MapRegion(0,0,48,50);
        int Cap(int x)=>12+x/9-(x%6==2?1:0);
        int Base(int x)=>36+x/13;
        bool CaveStone(int x,int y)=>caveView.Contains(x,y) && y>=Cap(x) && y<Base(x);
        var traced=CliffTracing.Survey(ElevationEdits.Empty,caveView,CaveStone,(_,_)=>0,(_,_)=>0,detail:true);
        var caps=traced.Stencils.Where(line=>line.Line==CliffLine.Crest).OrderBy(line=>line.AX).ToArray();
        var bases=traced.Stencils.Where(line=>line.Line==CliffLine.Toe).OrderBy(line=>line.AX).ToArray();
        bool Joined(GuideStencil[] lines)=>lines.Zip(lines.Skip(1)).All(pair=>
            (pair.First.BX,pair.First.BY)==(pair.Second.AX,pair.Second.AY));
        check(caps.Any(line=>line.AX%4!=0 && line.AY==Cap(line.AX)) &&
              bases.Any(line=>line.AX%4!=0 && line.AY==Base(line.AX)) &&
              Joined(caps) && Joined(bases) && !traced.Authored().HasEdits &&
              CliffTracing.Survey(traced,caveView,CaveStone,(_,_)=>0,(_,_)=>0,detail:true).SameGeometry(traced),
            "native cave guides join across cell boundaries and follow details inside each cell");

        const int width=32,height=32;
        var paint=new byte[width*height];
        var owners=new int[paint.Length];
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int i=y*width+x;
            paint[i]=y<6?MineLobbyArt.Void:y<19?MineLobbyArt.Rock:MineLobbyArt.Floor;
            if(paint[i]==MineLobbyArt.Rock)owners[i]=1;
        }
        var frame=new Frame(width,height,new byte[paint.Length*3],owners,
            new[]{new Sprite(Kind.Ground,0,19,width,13),new Sprite(Kind.Ridge,0,6,width,13)},
            Array.Empty<Vector2>(),Tiles:new TileInfo[4]);
        frame.World.MineWallPaint=paint;
        var scene=new Scene(frame);
        var view=new Survey(width,height,new Orbit(0,45),false,new uint[paint.Length],null,
            OrbitLens.FromGame(width,height,default,default));
        view.Draw(scene);
        var lit=new byte[paint.Length*3];
        for(int v=7;v<12;v++)for(int u=8;u<14;u++)Array.Fill(lit,(byte)185,(v*width+u)*3,3);
        var stone=new Scene(frame with {Rgb=lit});
        check(stone.Pick(11,8).Point.Z>stone.Pick(5,8).Point.Z+.4f &&
            stone.Pick(11,19).Point.Z==0 && Enumerable.Range(6,13).All(y=>
                stone.Pick(11,y).Point.Y<stone.Pick(11,y+1).Point.Y),
            "mine rock follows lit facets with a continuous slope to the original cave floor");
        var backing=Survey.Prepare(scene).Ground.Where(q=>q.Unpainted && q.RockSide && q.C.Z==MineLobbyArt.WallTop).ToArray();
        check(backing.Length==width && backing.All(q=>q.C.Z==44 && q.D.Z==44 &&
            Math.Abs(q.A.X-q.D.X)<.0001f && Math.Abs(q.A.Y-q.D.Y)<.0001f &&
            Math.Abs(q.B.X-q.C.X)<.0001f && Math.Abs(q.B.Y-q.C.Y)<.0001f && q.Unpainted && !q.Liquid),
            "short painted cave faces rise vertically to the common shadow-casting ceiling");
        var wall=scene.Pick(12,8);
        check(wall.Point.Z>8 && wall.Normal.Y>.9f && scene.Pick(12,19).Point.Z==0 &&
              view.SurfaceAt(12,8) is Vector3 surface && Vector3.Distance(surface,wall.Point)<.003f,
            "an unlit mine wall keeps its native projection and meets the authored floor at its foot");
        check(view.SurfaceAt(12,3)==null && view.SurfaceAt(12,22) is {Z:0},
            "the camera removes matte darkness and retains even a pitch-black physical cave floor");

        var pocket=new byte[width*height];
        for(int y=3;y<height-3;y++)
        for(int x=3;x<width-3;x++)pocket[y*width+x]=
            x==3 || y<8 || x>=width-6?MineLobbyArt.Rock:MineLobbyArt.Floor;
        pocket[12*width+12]=0;
        DungeonArt.Outside(pocket,width,height);
        check(pocket[12*width+12]==0 && pocket[0]==MineLobbyArt.Void &&
            pocket[width*height-1]==MineLobbyArt.Void,"unpainted mine margins stay empty without cutting an enclosed fixture");
        var roomFrame=new Frame(width,height,new byte[paint.Length*3],new int[paint.Length],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),Tiles:new TileInfo[4]);
        roomFrame.World.MineWallPaint=pocket;
        var caveRim=new Scene(roomFrame).Terrain!.CaveWalls().ToArray();
        check(caveRim.Length==2*(width+height-12) && caveRim.All(q=>q.C.Z==44 && q.D.Z==44 &&
              q.A.Z>=0 && q.B.Z>=0 && Math.Abs(q.N.Length()-1)<.001f) &&
              caveRim.SelectMany(q=>new[]{q.C,q.D}).GroupBy(v=>v).All(g=>g.Count()==2),
            "one-, three- and five-pixel rock strips and a hidden south lip share a continuous level ceiling");
        var crop=new byte[16*16];
        for(int y=0;y<16;y++)
            Array.Copy(paint,y*width+16,crop,y*16,16);
        var croppedFrame=new Frame(16,16,new byte[crop.Length*3],new int[crop.Length],
            frame.Sprites,Array.Empty<Vector2>(),Tiles:new TileInfo[1],Area:new MapWindow(16,0,16,16));
        croppedFrame.World.MineWallPaint=crop;
        croppedFrame.World.EntryRoom=(width,height,paint,true);
        var cropped=new Scene(croppedFrame);
        check(cropped.Pick(8,9).Point.Z==scene.Pick(24,9).Point.Z &&
              cropped.Pick(8,9).Normal==scene.Pick(24,9).Normal,
            "the small native entry keeps its grade when the whole cave floor is below the capture");
    }
}
