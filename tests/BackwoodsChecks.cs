using System.Numerics;

namespace StardewPBR;

internal static class BackwoodsChecks
{
    internal static void Run(Action<bool,string> check)
    {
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
}
