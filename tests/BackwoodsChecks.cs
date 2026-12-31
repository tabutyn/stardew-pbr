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
        Frame Window(int x,int y,int w,int h,bool restored=false)
        {
            var tiles=new TileInfo[w*h/256];
            var landing=new HashSet<(int,int)>();
            for(int i=0;i<tiles.Length;i++)
                tiles[i]=new(false,BackwoodsBand:BackwoodsTrail.Band(
                    x/16+i%(w/16),y/16+i/(w/16),landing,restored));
            return new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new(x,y,w,h));
        }

        int rise=Reconstruction.Game.CliffRise;
        var portal=Window(320,368,128,192) with {Reconstruction=Reconstruction.Game,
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

        var map=new TerrainSpriteMap.Builder(30,24,TerrainLayout.Backwoods);
        var course=new CliffArt(467,492,517,542);
        for(int x=0;x<30;x++)
        for(int y=0;y<24;y++)
        {
            map.Add(x,y,new("outdoorsTileSheet","Back",175,TerrainRole.Ground));
            if(course.At(22-y) is int id && id>=0)
                map.Add(x,y,new("outdoorsTileSheet","Buildings",id,TerrainRole.Wall));
        }
        var bark=new Cutout(48,72,32,48,57){TerrainRoot=true,ProxyOwner=1};
        var patch=Window(352,208,96,96) with {Reconstruction=Reconstruction.Game,TerrainSprites=map.Finish(),
            Sprites=new[]{new Sprite(Kind.Ground,0,0,96,96),new Sprite(Kind.Canopy,32,24,32,48,129)},
            Trees=new[]{bark}};
        var seated=new Scene(patch);
        check(seated.SheetSupport(bark)==rise && seated.Support(seated.Proxies[1])==rise &&
            seated.Proxies[1].Front==72 && seated.SheetSupport(new Cutout(48,72,16,16,8))==rise+8,
            "a native shelf replaces the inferred tree seat exactly once without cancelling intentional actor lift");
        var flight=Window(592,272,64,128,true);
        var restored=new Terrain(flight,flight.Tiles!);
        check(Enumerable.Range(296,72).All(y=>restored.IsRamp((y-272)*64+32)) &&
            restored.Height((290-272)*64+32)==60 && restored.Height((372-272)*64+32)==0,
            "the unlocked eastern shortcut remains a stepped opening through the fitted lower wall");
    }
}
