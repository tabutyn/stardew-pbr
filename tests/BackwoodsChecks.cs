using System.Numerics;

namespace StardewPBR;

internal static class BackwoodsChecks
{
    internal static void Run(Action<bool,string> check)
    {
        Terraces(check);
        check(MapTree.Island(788,45,5,false)==MapTree.Island(983,48,11,false) &&
              MapTree.Island(855,48,7,false) is { X:45,Y:5,Width:6,Rows:7 } &&
              MapTree.Island(369,36,11,false)==MapTree.Island(402,37,12,false) &&
              MapTree.Island(980,20,11,false)==null,
            "island tree crowns, trunks and understory share one origin each without absorbing driftwood");
        check(MapTree.Island(433,9,13,true)==MapTree.Island(561,9,17,true) &&
              MapTree.Island(437,30,19,true)==MapTree.Island(568,33,23,true) &&
              MapTree.Island(180,21,1,true)==MapTree.Island(339,21,5,true) &&
              MapTree.Island(180,23,1,true)!=MapTree.Island(180,21,1,true),
            "Island Southeast retains two leaning palms and distinct canopy and trunk pairs");
        var pine=new MapTree(9,27,3,6,10,0);
        check(Enumerable.Range(0,4).All(row=>Enumerable.Range(0,3).All(col=>
            MapTree.FromTile(10+25*row+col,9+col,27+row)==pine)) &&
            MapTree.FromTile(111,10,31)==pine && MapTree.FromTile(136,10,32)==pine &&
            MapTree.FromTile(88,12,30)==MapTree.FromTile(114,13,31) &&
            MapTree.FromTile(125,10,31)==null,
            "Backwoods pines share one root from tip through trunk and keep adjacent ferns separate");
        int Back(int x,int y)=>(x,y) switch
        {
            (13,31)=>736,(14,31)=>769,(15,31)=>737,
            (13,36)=>752,(14,36)=>768,(15,36)=>753,
            (14,37)=>512,
            (>=13 and <=15,>=32 and <=35)=>338,
            _=>-1
        };
        int Wall(int x,int y)=>(x,y) switch
        {
            (12,31)=>419,(16,31)=>416,(12,36)=>394,(16,36)=>391,_=>-1
        };
        check(BackwoodsTrail.Native(Back,Wall) &&
            !BackwoodsTrail.Native((x,y)=>x==14 && y==34?175:Back(x,y),Wall) &&
            !BackwoodsTrail.Native(Back,(x,y)=>x==16?-1:Wall(x,y)),
            "the backwoods stair requires both caps, the full board run and both slope edges");
        var upper=BackwoodsTrail.Measure(50,(x,y)=>(y==27 && x>=14) || (x==14 && y>=27) ||
            (x==24 && y>=27) || (x==5));
        check(upper.Contains((14,30)) && upper.Contains((40,27)) &&
            !upper.Contains((24,28)) && !upper.Contains((5,20)) &&
            BackwoodsTrail.Band(14,36,upper)==BackwoodsTrail.Step &&
            BackwoodsTrail.Band(14,37,upper)==BackwoodsTrail.Foot,
            "the upper trail reaches its connected terrace with the separate road and lower landing excluded");
        check(BackwoodsTrail.Height(505)==60 && BackwoodsTrail.Height(592)==0 &&
            Enumerable.Range(505,87).All(y=>BackwoodsTrail.Height(y)>BackwoodsTrail.Height(y+1) &&
                BackwoodsTrail.Height(y)-BackwoodsTrail.Height(y+1)<1),
            "the wooden flight projects continuously from the upper shore to the lower trail");
        int ShortcutBack(int x,int y)=>(x,y) switch
        {
            (38,18)=>288,(39,18)=>289,(38,22)=>338,(39,22)=>339,
            (38,>=19 and <=21)=>337,(39,>=19 and <=21)=>339,_=>-1
        };
        int ShortcutWall(int x,int y)=>(x,y) switch
        {
            (37,18)=>444,(40,18)=>441,(37,22)=>544,(40,22)=>541,_=>-1
        };
        check(BackwoodsTrail.NativeShortcut(ShortcutBack,ShortcutWall) &&
              !BackwoodsTrail.NativeShortcut(ShortcutBack,(x,y)=>x==40?-1:ShortcutWall(x,y)) &&
              BackwoodsTrail.Band(38,20,upper,shortcut:true)==BackwoodsTrail.Shortcut &&
              BackwoodsTrail.Band(38,23,upper,shortcut:true)==BackwoodsTrail.Foot,
            "the restored Backwoods flight needs both rock cheeks and does not continue beyond its landing");
        check(BackwoodsTrail.ShortcutHeight(296)==60 && BackwoodsTrail.ShortcutHeight(368)==0 &&
              Enumerable.Range(296,72).All(y=>BackwoodsTrail.ShortcutHeight(y)>BackwoodsTrail.ShortcutHeight(y+1) &&
                  BackwoodsTrail.ShortcutHeight(y)-BackwoodsTrail.ShortcutHeight(y+1)<1),
            "the restored short stair keeps the native upper and lower datums and does not fold");

        const int ox=192,oy=480,w=80,h=144,cols=w/16,rows=h/16;
        var tiles=new TileInfo[cols*rows];
        for(int y=0;y<rows;y++)
        for(int x=0;x<cols;x++)
            tiles[y*cols+x]=new(false,BackwoodsBand:BackwoodsTrail.Band(ox/16+x,oy/16+y,upper));
        var native=new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),
            Tiles:tiles,Area:new MapWindow(ox,oy,w,h));
        var scene=new Scene(native);
        bool Match(int x,int y,float z)=>Math.Abs(scene.Pick(x-ox,y-oy).Point.Z-z)<.01f;
        check(Match(228,501,60) && Match(228,601,0) && Match(204,540,BackwoodsTrail.Height(540)+
            (BackwoodsTrail.Height(541)-BackwoodsTrail.Height(540))*.5f) &&
            Match(203,540,BackwoodsTrail.Height(540)+
            (BackwoodsTrail.Height(541)-BackwoodsTrail.Height(540))*.5f),
            "a cropped backwoods mesh keeps the upper landing, lower landing and graded grass cheek");
        check(BackwoodsTrail.GrassHeight(192,540)==BackwoodsTrail.Height(540) &&
            BackwoodsTrail.GrassHeight(176,540)==0 && BackwoodsTrail.GrassHeight(288,540)==0 &&
            Math.Abs(BackwoodsTrail.GrassHeight(280,540)*2-BackwoodsTrail.Height(540))<.001f,
            "grass banks meet the stair grade before tapering out to the low floor");
        check(BackwoodsTrail.TerraceInk(383) && BackwoodsTrail.TerraceInk(125) &&
            !BackwoodsTrail.TerraceInk(543) && !BackwoodsTrail.TerraceInk(419),
            "the terrace continues under fences and grass collision without filling rock courses");
    }

    static void Terraces(Action<bool,string> check)
    {
        var map=TerrainMapKey.From("Maps/Backwoods","Backwoods");
        var seed=ElevationFiles.Seed(map,"fall");
        var upper=new StairGuide(true,202,503,267,503);
        var lower=new StairGuide(false,210,591,255,591);
        var edited=seed.MarkStair(upper).MarkStair(lower);
        check(edited.Stairs.Length==2 && edited.Stairs.Contains(new(true,204,503,260,503)) &&
            edited.Stairs.Contains(new(false,204,591,260,591)) && edited.SameCliffs(seed),
            "short and overshot Backwoods landings trim to the sides even between junction dots");
        var free=StairGuide.Across(true,upper.A,upper.B,false)!.Value;
        check(free.Latch(seed.Stencils)==free && upper.Latch(seed.Stencils).Latch(seed.Stencils)==upper.Latch(seed.Stencils),
            "free landing marks stay free and automatic contacts are stable on repeated reads");

        Frame Window(int x,int y,int w,int h,ElevationEdits data,bool restored=false)
        {
            var tiles=new TileInfo[w*h/256];
            var landing=new HashSet<(int,int)>();
            for(int i=0;i<tiles.Length;i++)
                tiles[i]=new(false,BackwoodsBand:BackwoodsTrail.Band(
                    x/16+i%(w/16),y/16+i/(w/16),landing,restored));
            return new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new(x,y,w,h)){ElevationEdits=data};
        }

        var calibrated=Window(0,0,800,640,seed) with {Reconstruction=Reconstruction.Game,FixedTerraces=true};
        var calibratedLand=new Terrain(calibrated,calibrated.Tiles!);
        int rise=calibrated.Reconstruction.CliffRise;
        check(calibratedLand.Height(40*800+400)==2*rise && calibratedLand.Height(280*800+400)==rise &&
            calibratedLand.Height(490*800+600)==0 && calibratedLand.AuthoredRise(550,100)==rise &&
            calibratedLand.AuthoredRise(550,334)==rise,
            "the north trail infills two matching rock courses even when the painted faces differ in length");
        var portal=Window(320,368,128,192,seed) with {Reconstruction=Reconstruction.Game,
            World=new(){PortalStone=new uint[256]}};
        var stone=new Terrain(portal,portal.Tiles!);
        int At(int x,int y)=>(y-368)*128+x-320;
        check(BackwoodsPortal.Keystone(23,30,1677) && !BackwoodsPortal.Keystone(23,29,1677) &&
            stone.Height(At(371,470))==rise && stone.Height(At(371,520)) is >7 and <8 &&
            stone.Height(At(390,470))==0 && stone.FloorAt(At(371,488))==rise,
            "the Backwoods road arch has a raised stone cap, vertical front and clear approach in a shifted crop");
        check(Enumerable.Range(328,56).All(x=>!stone.BlocksFloor(At(x,488),40) &&
            stone.BlocksFloor(At(x,488),46) && stone.BlocksFloor(At(x,460),28)) &&
            !stone.UnderCliffLip(At(371,518),1),
            "the road tunnel clears the center of the arch while blocking rays through its rim and piers");

        var bark=new Cutout(48,72,32,48,57){TerrainRoot=true,ProxyOwner=1};
        var patch=Window(352,208,96,96,seed) with {Reconstruction=Reconstruction.Game,
            Sprites=new[]{new Sprite(Kind.Ground,0,0,96,96),new Sprite(Kind.Canopy,32,24,32,48,129)},
            Trees=new[]{bark}};
        var seated=new Scene(patch);
        check(seated.SheetSupport(bark)==rise && seated.Support(seated.Proxies[1])==rise &&
            seated.Proxies[1].Front==72 && seated.SheetSupport(new Cutout(48,72,16,16,8))==rise+8,
            "a surveyed shelf replaces the inferred tree seat exactly once without cancelling intentional actor lift");
        int head=BackwoodsTrail.Top*800+232;
        check(Math.Abs(calibratedLand.Edges(head).Top-.8f*rise)<.001f &&
            Math.Abs(calibratedLand.Corners(head-800).Bottom-calibratedLand.Edges(head).Top)<.001f &&
            calibratedLand.Height(head-10*800)>calibratedLand.Height(head-800) &&
            Enumerable.Range(-16,33).All(d=>calibratedLand.Height(head-10*800)==calibratedLand.Height(head-10*800+d)) &&
            Enumerable.Range(1,63).All(d=>calibratedLand.Height(head-d*800)<=calibratedLand.Height(head-(d+1)*800)) &&
            calibratedLand.Height(head-60*800)==rise &&
            calibratedLand.Edges((BackwoodsTrail.Bottom-1)*800+228).Bottom==0,
            "Backwoods follows the labelled boards into one 80 percent hollow with a level meadow beyond");
        var frame=Window(0,0,800,640,edited);
        var land=new Terrain(frame,frame.Tiles!);
        float Z(int x,int y)=>land.Height(y*800+x);
        check(Enumerable.Range(0,800).All(x=>Z(x,40)==120) &&
            Enumerable.Range(0,400).All(y=>Z(60,y)==120) &&
            Enumerable.Range(200,600).All(x=>Z(x,280)==60) &&
            Enumerable.Range(480,320).All(x=>Z(x,490)==0) && Z(775,610)==0,
            "the Backwoods northwest, central trail and southeast road are continuous 120, 60 and 0 shelves");
        check(Enumerable.Range(0,640).All(y=>Z(315,y)>=60) &&
            Z(555,100)>60 && Z(555,100)<120 && Z(555,334)>0 && Z(555,334)<60 &&
            Z(208,220)>60 && Z(208,220)<120 && Z(111,450)>60 && Z(111,450)<120 &&
            Z(415,398)>0 && Z(415,398)<60,
            "all five traced faces descend exactly one course with no false low spots under the upper wall");
        check(Enumerable.Range(503,137).All(y=>Z(203,y)==60 && Z(260,y)==60) &&
            Enumerable.Range(204,56).All(x=>Z(x,502)==60 && Z(x,591)==0 && Z(x,639)==0) &&
            Enumerable.Range(503,88).All(y=>land.IsRamp(y*800+224) &&
                Math.Abs(Z(224,y)-60*(590.5f-y)/88)<.001f),
            "only the southern stair opening descends from the actual marks and remains low to the exit");
        var crop=Window(176,464,112,176,ElevationEdits.Empty);
        var stock=new Terrain(crop,crop.Tiles!);
        var preview=stock.WithEdits(crop with {ElevationEdits=edited});
        var moved=stock.WithEdits(crop with {ElevationEdits=seed});
        check(Enumerable.Range(0,112*176).All(i=>preview.Height(i)==Z(i%112+176,i/112+464)) &&
            moved.Height((503-464)*112+48)==60 && preview.Height((503-464)*112+48)<60,
            "live stair relabeling and a saved full-map rebuild agree across every southern crop pixel");
        var corner=Window(0,0,96,80,edited);
        var far=new Terrain(corner,corner.Tiles!);
        check(Enumerable.Range(0,96*80).All(i=>far.Height(i)==120),
            "a northwest window without any visible stair tiles still shares the upper level");

        var narrow=edited with {Stencils=edited.Stencils.Select(s=>
        {
            int Right(int x,int y)=>x==260 && y is >=500 and <=603?x-(y<540?3:5):x;
            return s with {AX=Right(s.AX,s.AY),BX=Right(s.BX,s.BY)};
        }).ToArray()};
        var fitted=stock.WithEdits(crop with {ElevationEdits=narrow});
        float Step(int x,int y)=>fitted.Height((y-464)*112+x-176);
        check(upper.Latch(narrow.Stencils).BX==257 && lower.Latch(narrow.Stencils).BX==255 &&
            Step(256,530)<60 && Step(257,530)==60 && Step(255,565)==60 && Step(254,565)<60 &&
            Step(254,600)==0 && Step(255,600)==60 && Step(259,621)==0 && Step(260,621)==60,
            "landing dots and all three parts of a bending side share the same sharp stair boundary");

        var flight=Window(592,272,64,128,seed,true);
        var restored=new Terrain(flight,flight.Tiles!);
        check(Enumerable.Range(296,72).All(y=>restored.IsRamp((y-272)*64+32)) &&
            restored.Height((290-272)*64+32)==60 && restored.Height((372-272)*64+32)==0,
            "the unlocked eastern shortcut remains a stepped opening through the fitted lower wall");
    }
}
