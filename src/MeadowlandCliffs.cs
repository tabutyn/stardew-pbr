namespace StardewPBR;

internal static class MeadowlandCliffs
{
    internal const int Rise=24;
    internal const int West=1036,East=1521,South=224;
    internal static readonly GroundRamp ShrineSteps=new(1127,1157,111,146,2*Rise,Rise,0,0){High=1.8f*Rise};

    internal static bool Native(Func<int,int,int> floor,Func<int,int,int> wall)=>
        (floor(70,7),floor(71,7),floor(70,8),floor(71,8))==(338,338,339,339) &&
        (wall(70,7),wall(70,8),wall(72,8),wall(72,9),wall(79,4))==(371,387,384,400,386);

    internal static bool Tile(int x,int y)=>x*16<East && (x+1)*16>West && y*16<South;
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

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var pen=new TerrainLineBuilder(survey);
        Wall(Low,1042,1137);
        Wall(Low,1152,1386);
        Wall(Middle,1093,ShrineSteps.Left);
        Wall(Middle,ShrineSteps.Right,1466);
        Wall(High,1105,1521);
        var guides=survey.AddSurvey(pen.Finish(survey:true));
        return guides with {Stairs=guides.Stairs.Concat(new StairGuide[]{
            new(true,ShrineSteps.Left,ShrineSteps.Top,ShrineSteps.Right,ShrineSteps.Top),
            new(false,ShrineSteps.Left,ShrineSteps.Bottom,ShrineSteps.Right,ShrineSteps.Bottom)
        }).Distinct().ToArray()};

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

    internal static Column Sample(float x)=>new(Profile(Low,x),Profile(Middle,x),Profile(High,x));

    static Course Profile(Contact[] course,float x)
    {
        // At the ends the stone thins into grass on the return to the
        // lower field. Keep the interior of each bench a single level.
        int left=course[0].X,right=course[^1].X;
        float run=MathF.Min(x-left,right-x);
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
            float rise=Rise*edge*edge*(3-2*edge);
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
        int first=Math.Max(0,MeadowlandCliffs.West-area.X);
        int last=Math.Min(w,MeadowlandCliffs.East-area.X);
        int bottom=Math.Min(h,MeadowlandCliffs.South-area.Y);
        var bowl=new StairBowl(ramp.Shelf,ramp.High,23);
        float mid=(ramp.Left+ramp.Right)*.5f;
        for(int x=first;x<last;x++)
        {
            var left=MeadowlandCliffs.Sample(area.X+x);
            var right=MeadowlandCliffs.Sample(area.X+x+1);
            var center=MeadowlandCliffs.Sample(area.X+x+.5f);
            bool path=x>=ramp.Left && x<ramp.Right;
            for(int y=0;y<bottom;y++)
            {
                int i=y*w+x,row=y+area.Y;
                if(!Tile(x,y).MeadowCliff || !HilltopDry(Tile(x,y)) || Bank(i) || CoastAt(x,y)!=null)continue;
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
                SetHilltopCell(x,y,cell,center.Rock(row+.5f));
            }
        }
        if(ramp.Left>=0 && ramp.Right<=w && ramp.Top>=0 && ramp.Bottom<h)Ramps.Add(ramp);
    }
}