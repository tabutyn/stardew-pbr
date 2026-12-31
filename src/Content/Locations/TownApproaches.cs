namespace StardewPBR;

// These parts of Town turn a corner or end at a map boundary. A scan
// down a single column cannot distinguish the low road from the top
// of the next wall. Match the intact tile sequence on the full map,
// then evaluate the same cross sections in every capture.
internal static class TownApproaches
{
    internal static readonly TownCliffCourses.Band Road=new(0,768,688,848,0,52);
    internal static readonly TownCliffCourses.Band West=new(0,96,848,1440,0,88);
    internal static readonly TownCliffCourses.Band Southeast=new(1920,2080,1536,1760,0,109);
    internal static readonly TownCliffCourses.Band Steps=new(1056,1344,432,848,0,38);
    internal static readonly TownCliffCourses.Band Passage=new(1392,1472,0,96,0,4);
    internal static readonly TownCliffCourses.Band WestReturn=new(64,80,240,432,TownTerraces.Terrace,15);
    internal static readonly TownCliffCourses.Band RiverRun=new(1328,1408,0,432,0,18);
    internal static readonly TownCliffCourses.Band RiverBend=new(1328,1376,224,432,0,18);

    // The north border cuts through an entire three-tile wall.
    // Its toe rests on the plaza, one terrace above the river.
    internal static readonly TownCliffCourses.Band NorthSpur=new(1616,1712,0,160,TownTerraces.Terrace,2);
    internal static bool SpurSite(Func<int,int,int> wall)=>
        (wall(101,0),wall(101,1),wall(101,2),wall(102,0),wall(102,1),wall(102,2))==
        (491,516,541,492,517,542) &&
        (wall(103,0),wall(103,1),wall(103,2),wall(104,2),wall(104,3),wall(104,8),wall(105,8),wall(106,9))==
        (315,340,365,366,416,541,539,540);

    // The three east-facing ledges along the west bank turn south
    // through the same corner unit. The northernmost cap is at row zero.
    internal static bool RiverSite(Func<int,int,int> wall)
    {
        bool End(int x,int y)=>(wall(x,y-4),wall(x,y-3),wall(x,y-2),wall(x,y-1),wall(x,y))==
            (444,469,494,519,544);
        bool Turn(int x,int y)=>(wall(x,y-3),wall(x,y-2),wall(x,y-1),wall(x,y))==(294,319,344,369);
        return BendSite(wall) && End(87,4) && End(86,10) && End(85,18) &&
            Turn(86,4) && Turn(85,10) && Turn(83,18) &&
            (wall(86,5),wall(85,11),wall(85,12),wall(85,13))==(394,419,394,419) &&
            (wall(84,16),wall(84,17))==(447,518);
    }

    internal static bool BendSite(Func<int,int,int> wall)=>
        (wall(83,18),wall(83,19),wall(83,20),wall(83,26),wall(84,15),wall(84,18),wall(85,14),wall(85,18))==
        (369,369,419,419,295,543,444,544);

    internal static bool RoadSite(Func<int,int,int> wall)=>
        (wall(0,49),wall(0,52),wall(4,52),wall(9,52),wall(10,52),wall(11,51),wall(19,48))==
        (468,543,543,399,371,371,544) &&
        (wall(22,47),wall(34,47),wall(35,48),wall(42,48),wall(47,47))==(541,539,540,442,544);

    internal static bool StairEnd(TownCliffCourses.Band site,int x)=>site==Steps?
        x is 1168 or 1216:site==Road && x is 304 or 352 or 752;

    internal static bool WestSite(Func<int,int,int> wall)=>
        (wall(0,52),wall(3,52),wall(0,58),wall(1,58),wall(1,59),wall(1,67),wall(4,67))==
        (543,542,413,438,394,412,438) &&
        (wall(4,74),wall(4,78),wall(3,79),wall(3,84),wall(0,88),wall(3,88))==
        (444,544,419,444,542,544);

    // Front owns the horizontal turf. Buildings owns the vertical
    // 391/416 strips and the two 415 turns tucked under that turf.
    internal static bool SoutheastSite(Func<int,int,int> wall,Func<int,int,int> front)=>
        (front(124,97),front(125,97),front(129,97),front(123,98),front(122,99),front(121,105))==
        (439,413,413,439,439,439) &&
        (wall(124,98),wall(123,99),wall(122,100),wall(122,104),wall(122,105),wall(121,106),wall(121,109))==
        (415,415,391,391,415,391,416);

    internal static bool StepSite(Func<int,int,int> wall)=>
        (wall(66,38),wall(67,38),wall(68,38),wall(69,38),wall(72,32),wall(73,31),wall(73,35))==
        (369,370,543,544,296,444,544) &&
        (wall(76,31),wall(76,35),wall(77,31),wall(83,32),wall(66,48),wall(66,52))==
        (441,541,342,544,444,544);

    internal static bool Registered(TownCliffCourses.Band band)=>
        band==Road || band==West || band==Southeast || band==Steps || band==Passage ||
        band==RiverRun || band==WestReturn || band==RiverBend || band==NorthSpur;
}
