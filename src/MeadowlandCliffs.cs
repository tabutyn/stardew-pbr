namespace StardewPBR;

internal static class MeadowlandCliffs
{
    internal const int Rise=24;
    internal const int East=1521,South=224;
    internal const int CreekLeft=336,CreekTop=112,CreekRight=800,CreekBottom=416;
    internal const int CreekBridgeMiddle=834;

    internal static bool CreekBridge(int x,int y,Func<int,int,int> frame)=>
        x==25 && y==20 && (frame(x,y-1),frame(x,y),frame(x,y+1))==(809,CreekBridgeMiddle,884);

    internal static float BridgeLandingWeight(int x,int row)
    {
        static float Smooth(float t)
        {
            t=Math.Clamp(t,0,1);
            return t*t*(3-2*t);
        }
        float across=1-Smooth((Math.Abs(x-408)-6)/12f);
        float along=row<=304?Smooth((row-286)/15f):1-Smooth((row-354)/15f);
        return across*along;
    }

    internal static bool CreekTile(int x,int y)=>x>=CreekLeft/16 && x<CreekRight/16 &&
        y>=CreekTop/16 && y<CreekBottom/16;
    internal static readonly GroundRamp ShrineSteps=new(1127,1157,111,146,2*Rise,Rise,0,0){High=1.8f*Rise};

    internal static bool Native(Func<int,int,int> floor,Func<int,int,int> wall)=>
        (floor(70,7),floor(71,7),floor(70,8),floor(71,8))==(338,338,339,339) &&
        (wall(70,7),wall(70,8),wall(72,8),wall(72,9),wall(79,4))==(371,387,384,400,386);

    internal static bool NativeWest(Func<int,int,int> wall)=>
        (wall(12,3),wall(38,12),wall(66,2),wall(9,7))==(400,401,400,483);

    internal static bool EastTile(int x,int y)=>x is >=64 and <96 && y*16<South;
    internal static bool WestTile(int x,int y)=>y*16<South &&
        (x is >=0 and <5 || x is >=12 and <44 || x is >=49 and <63);
    internal static bool Rock(int index)=>index is >=368 and <=413 or 438 or 454 or 455;

    readonly record struct Contact(int X,int Crest,int Base);
    // These courses sit on benches. The short stairs split the middle
    // bench down to its lower apron, with the stone continuing on both sides.
    static readonly Contact[] Low={
        new(1042,113,136),new(1058,157,181),new(1078,166,188),new(1094,190,213),
        new(1110,198,220),new(1137,209,222),new(1152,200,212),new(1170,179,205),
        new(1209,177,204),new(1230,166,194),new(1251,161,188),new(1286,161,188),
        new(1308,154,181),new(1333,146,173),new(1352,148,173),new(1386,167,179)
    };
    static readonly Contact[] Middle={
        new(1093,117,143),new(1102,125,151),new(1119,129,155),new(1127,126,153),
        new(1157,128,154),new(1171,130,155),new(1239,129,155),new(1247,107,129),
        new(1264,99,124),new(1320,98,124),new(1340,104,128),new(1360,113,139),
        new(1390,113,140),new(1404,107,134),new(1418,85,110),new(1466,84,110)
    };
    static readonly Contact[] High={
        new(1105,44,69),new(1122,49,76),new(1178,48,77),new(1205,55,83),
        new(1232,64,92),new(1278,65,92),new(1304,55,81),new(1339,49,77),
        new(1351,39,68),new(1363,21,46),new(1420,18,46),new(1456,33,60),
        new(1510,34,60),new(1521,37,63)
    };

    // The two stream cuts break the land into independent shelves.
    // Stop the short courses at their dry abutments and leave the wet cells open.
    static readonly Contact[] WestBankHigh={
        new(0,20,42),new(20,17,44),new(40,15,38),new(60,5,29),new(77,0,26)
    };
    static readonly Contact[] WestOverlook={
        new(192,16,44),new(207,32,58),new(226,34,61),new(249,27,52),
        new(270,18,46),new(301,16,42),new(325,8,33),new(349,1,29),new(367,2,29)
    };
    static readonly Contact[] CaveReturn={
        new(272,97,161),new(280,108,164),new(288,119,165),new(300,128,166),
        new(315,130,166),new(328,126,164),new(335,113,153)
    };
    static readonly Contact[] CenterFront={
        new(335,103,126),new(360,96,125),new(461,96,124),new(481,105,132),
        new(524,115,144),new(540,139,165),new(580,148,175),new(600,172,196),
        new(622,179,204),new(676,179,205),new(697,176,203),new(703,162,191)
    };
    static readonly Contact[] CenterRear={
        new(368,46,70),new(400,53,78),new(439,64,92),new(518,65,93),
        new(539,68,95),new(573,80,107),new(673,82,108),new(697,80,102)
    };
    static readonly Contact[] CenterKnoll={
        new(496,19,41),new(506,17,45),new(538,15,42),new(550,0,26)
    };
    static readonly Contact[] EastBankFront={
        new(784,140,171),new(820,122,149),new(859,113,141),new(921,114,140),
        new(942,106,137),new(960,81,109),new(983,81,110),new(1000,68,100)
    };
    static readonly Contact[] EastBankRear={
        new(790,38,61),new(827,35,62),new(841,28,54),new(856,2,29),
        new(904,3,29),new(948,0,25)
    };

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var pen=new TerrainLineBuilder(survey);
        Wall(Low,1042,1137);
        Wall(Low,1152,1386);
        Wall(Middle,1093,ShrineSteps.Left);
        Wall(Middle,ShrineSteps.Right,1466);
        Wall(High,1105,1521);
        Whole(WestBankHigh);
        Whole(WestOverlook);
        Whole(CaveReturn);
        Whole(CenterFront);
        Whole(CenterRear);
        Whole(CenterKnoll);
        Whole(EastBankFront);
        Whole(EastBankRear);
        var guides=survey.AddSurvey(pen.Finish(survey:true));
        return guides with {Stairs=guides.Stairs.Concat(new StairGuide[]{
            new(true,ShrineSteps.Left,ShrineSteps.Top,ShrineSteps.Right,ShrineSteps.Top),
            new(false,ShrineSteps.Left,ShrineSteps.Bottom,ShrineSteps.Right,ShrineSteps.Bottom)
        }).Distinct().ToArray()};

        void Whole(Contact[] course)=>Wall(course,course[0].X,course[^1].X);
        void Wall(Contact[] course,int left,int right)
        {
            var line=course.Where(p=>p.X>=left && p.X<=right).ToArray();
            pen.SurveyWall(line.Select(p=>(p.X,p.Crest)).ToArray(),line.Select(p=>(p.X,p.Base)).ToArray());
        }
    }

    internal readonly record struct Course(float Crest,float Base,float Amount)
    {
        internal bool Face(float row)=>Amount>0 && row>=Crest && row<Base;
        internal float Height(float row)=>Amount==0?0:Amount*Math.Clamp((Base-row)/(Base-Crest),0,1);
    }

    internal readonly record struct Column(Course Low,Course Middle,Course High)
    {
        internal bool Rock(float row)=>Low.Face(row) || Middle.Face(row) || High.Face(row);
        internal float Height(float row)=>Low.Height(row)+Middle.Height(row)+High.Height(row);
    }

    internal static Column Sample(float x)=>x switch
    {
        <80=>new(Profile(WestBankHigh,x,openWest:true),default,default),
        >=192 and <272=>new(Profile(WestOverlook,x),default,default),
        >=272 and <335=>new(Profile(CaveReturn,x,openWest:true,height:54,followPaint:true),Profile(WestOverlook,x),default),
        >=335 and <368=>new(Profile(CenterFront,x),Profile(WestOverlook,x),default),
        >=368 and <=704=>new(Profile(CenterFront,x),Profile(CenterRear,x),Profile(CenterKnoll,x)),
        >=784 and <=1000=>new(Profile(EastBankFront,x),Profile(EastBankRear,x),default),
        >=1042=>new(Profile(Low,x),Profile(Middle,x),Profile(High,x)),
        _=>default
    };

    static Course Profile(Contact[] course,float x,bool openWest=false,float height=Rise,bool followPaint=false)
    {
        // At the ends the stone thins into grass on the return to the
        // lower field. Keep the interior of each bench a single level.
        int left=course[0].X,right=course[^1].X;
        float run=openWest?right-x:MathF.Min(x-left,right-x);
        if(run<=0)return default;
        for(int j=1;j<course.Length;j++)
        {
            var a=course[j-1];
            var b=course[j];
            if(x>b.X)continue;
            float t=(x-a.X)/(b.X-a.X);
            float lip=a.Crest+(b.Crest-a.Crest)*t;
            float toe=a.Base+(b.Base-a.Base)*t;
            float edge=Math.Clamp(run/14,0,1);
            float rise=(followPaint?Math.Min(height,toe-lip):height)*edge*edge*(3-2*edge);
            return new(Math.Min(lip,toe-rise),toe,rise);
        }
        return default;
    }
}

internal sealed partial class Terrain
{
    void FitMeadowlandCliffs(Frame frame)
    {
        if(!tiles.Any(tile=>tile.MeadowCliff))return;
        var area=frame.Area;
        var stairs=MeadowlandCliffs.ShrineSteps;
        var ramp=stairs with {
            Left=stairs.Left-area.X,Right=stairs.Right-area.X,
            Top=stairs.Top-area.Y,Bottom=stairs.Bottom-area.Y,
            Ease=GroundRamp.ApproachEase(stairs.Bottom-stairs.Top,stairs.High-stairs.Low,frame.Reconstruction)
        };
        int last=Math.Min(w,MeadowlandCliffs.East-area.X);
        int bottom=Math.Min(h,MeadowlandCliffs.South-area.Y);
        var bowl=new StairBowl(ramp.Shelf,ramp.High,23);
        float mid=(ramp.Left+ramp.Right)*.5f;
        for(int x=0;x<last;x++)
        {
            int col=area.X+x;
            var left=MeadowlandCliffs.Sample(col);
            var right=MeadowlandCliffs.Sample(col+1);
            if(left==default && right==default)continue;
            var center=MeadowlandCliffs.Sample(col+.5f);
            bool path=x>=ramp.Left && x<ramp.Right;
            int foundation=col<80 || col is >=192 and <272?terraceRise:0;
            for(int y=0;y<bottom;y++)
            {
                int i=y*w+x,row=y+area.Y;
                var tile=Tile(x,y);
                if(!tile.MeadowCliff || !HilltopDry(tile) || tile.CliffOpening ||
                    Bank(i) || CoastAt(x,y)!=null || CaveCourse(i))continue;
                if(path && y>=ramp.Top-29 && y<ramp.Bottom+16)
                {
                    if(y>=ramp.Bottom)
                        SetHilltopFlat(x,y,ramp.Low);
                    else if(y>=ramp.Top)
                    {
                        ClearHilltopJoin(i);
                        traced.Remove(i);
                        SetIncline(i,ramp.Z(y),ramp.Z(y+1));
                    }
                    else
                    {
                        float Z(int u,int v)=>bowl.Height(x+u-mid,y+v-ramp.Top);
                        SetHilltopCell(x,y,new(Z(0,0),Z(1,0),Z(1,1),Z(0,1)),false);
                    }
                    continue;
                }
                var cell=new BankCell(left.Height(row),right.Height(row),right.Height(row+1),left.Height(row+1));
                if(cell.Center<=0)continue;
                if(foundation!=0)
                    cell=new(cell.A+foundation,cell.B+foundation,cell.C+foundation,cell.D+foundation);
                SetHilltopCell(x,y,cell,center.Rock(row+.5f));
            }
        }
        if(ramp.Left>=0 && ramp.Right<=w && ramp.Top>=0 && ramp.Bottom<h)Ramps.Add(ramp);
    }
}