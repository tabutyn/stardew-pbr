namespace StardewPBR;

internal static class DesertCliff
{
    internal static bool Sheet(string asset) =>
        asset.Replace((char)92,'/').Equals("Maps/DesertTiles",StringComparison.OrdinalIgnoreCase);

    internal const int FossilLeft=3,FossilRight=11,FossilTop=33,FossilToe=43,FossilRise=60;
    internal const int ApproachStart=29*16;

    internal static bool FossilSite(Func<int,int,int> tile) =>
        tile(9,36)==19 && tile(10,36)==20 &&
        Enumerable.Range(FossilLeft,FossilRight-FossilLeft+1)
            .All(x=>CompleteCourse(x,FossilToe,tile)) &&
        tile(FossilRight,FossilToe)==170;

    internal static bool CompleteCourse(int x,int y,Func<int,int,int> tile) =>
        Foot(tile(x,y),tile(x,y-1),tile(x,y-2),tile(x,y-3));

    internal static bool FossilGrade(int x,int y) =>
        x>=FossilLeft && x<FossilRight && y>=ApproachStart/16 && y<FossilTop;

    internal static bool FossilWall(int x,int y) =>
        x>=FossilLeft && x<=FossilRight && y>FossilToe-4 && y<=FossilToe;

    internal const int FossilFoot=(FossilToe+1)*16-4;

    internal static bool FossilShelf(int x,int y) =>
        x>=FossilLeft && x<FossilRight && y>=FossilTop && y<FossilToe-3;

    // The front wall is painted in four courses. Middle tiles alternate
    // without changing height. Separate sloped edge tiles are not courses.
    internal static bool Foot(int foot,int lower,int upper,int crown) =>
        (foot,lower,upper,crown) switch
        {
            (167,151,135,119)=>true,
            (168 or 169,152 or 153,136 or 137,120 or 121)=>true,
            (170,154,138,122)=>true,
            (41,152 or 153,136 or 137,120 or 121)=>true,
            _=>false
        };

    internal static bool Course(int tile)=> tile is >=119 and <=122 or >=135 and <=138 or
        >=151 and <=154 or >=167 and <=170 or 41;

    internal static bool FossilRim(int x,int y,int tile) =>
        x==FossilRight && y is >=31 and <40 && tile is 74 or 90 or 100 or 106;

    internal static bool NorthSite(Func<int,int,int> tile) =>
        CompleteCourse(10,6,tile) && CompleteCourse(20,7,tile) &&
        CompleteCourse(25,5,tile) && CompleteCourse(36,4,tile) &&
        tile(27,4)==105 && tile(42,5)==165 && tile(45,7)==166;

    internal static bool NorthRim(int x,int y)=>x is >=10 and <=45 && y is >=0 and <9;

    internal static bool WestSite(Func<int,int,int> tile) =>
        CompleteCourse(0,23,tile) && CompleteCourse(1,23,tile) &&
        tile(1,19)==106 && tile(3,8)==104 && tile(6,6)==105 &&
        tile(7,3)==221 && tile(8,3)==222 && tile(9,3)==223;

    internal static bool WestRim(int x,int y)=>
        y>=0 && (x is >=0 and <2 && y<24 || x is >=2 and <=6 && y<10 ||
            x is >=7 and <=9 && y<3);

    internal static bool WestRock(int tile)=>NorthRock(tile) ||
        tile is 10 or 11 or 26 or 27 or 42 or 74 or 90 or 106;

    internal static bool NorthRock(int tile)=>Course(tile) ||
        tile is 40 or 57 or 56 or 73 or 58 or 72 or 88 or 89 or 104 or 105 or
            117 or 118 or 133 or 134 or 149 or 150 or 165 or 166;

    internal static bool SouthSite(Func<int,int,int> tile) =>
        CompleteCourse(7,59,tile) && CompleteCourse(20,58,tile) &&
        CompleteCourse(27,57,tile) && CompleteCourse(31,52,tile) &&
        CompleteCourse(43,59,tile) && DesertPond.Tile("Maps/DesertTiles",tile(33,57));

    internal static bool SouthRim(int x,int y)=>x is >=4 and <=46 && y is >=45 and <60;

    internal static bool SouthRock(int index)=>NorthRock(index) ||
        index is 6 or 7 or 10 or 11 or 22 or 23 or 26 or 27 or 38 or 39 or 42 or 43 or 54 or 55 or 59;

    // The rounded freestanding outcrop east of the fossil ridge.
    internal static bool MesaSite(Func<int,int,int> tile) =>
        CompleteCourse(30,42,tile) && CompleteCourse(31,42,tile) &&
        CompleteCourse(39,41,tile) && tile(38,38)==57 && tile(32,32)==65;

    internal static bool MesaTile(int x,int y)=>x is >=30 and <40 && y is >=32 and <44;

    internal static bool MesaRock(int index)=>
        NorthRock(index) || index is 65 or 67 or 68 or 71 or 74 or 87 or 90 or 100 or 103 or 106;

    internal static bool MesaCarving(int x,int y,int atlas)=> (x,y) switch
    {
        (>=34 and <=36,>=39 and <=43)=>atlas==x-34+3*(y-39),
        (32,39)=>atlas==2,
        (32,40)=>atlas==5,
        (32,41) or (33,40) or (37,40)=>atlas==8,
        _=>false
    };

    internal static bool Stone(byte r,byte g,byte b) =>
        (r,g,b) is (181,120,70) or (158,89,66) or (130,55,59) or (102,24,51) or
            (224,146,58) or (244,178,87) or (253,199,91);
}
