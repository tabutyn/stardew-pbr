namespace StardewPBR;

internal static class BusStopBluffs
{
    internal const int WestRight=206,EastLeft=752,Width=1040;
    const int Rise=24;
    readonly record struct Contact(int X,int Crest,int Toe);

    // Four native stone faces south of the road. Long rocks share a
    // plane between measured contacts, leaving the small relief to art.
    static readonly Contact[] WestFront={
        new(0,284,314),new(16,285,315),new(34,287,318),new(52,295,324),
        new(70,302,331),new(88,304,333),new(115,304,333),new(132,298,331),
        new(145,284,326),new(160,275,325),new(188,272,325),new(WestRight,270,327)
    };
    static readonly Contact[] WestBench={
        new(0,233,264),new(24,238,268),new(49,244,275),new(67,253,281),
        new(90,256,284),new(103,249,285),new(109,237,278),new(113,225,260),
        new(123,229,254),new(135,239,257),new(145,245,248)
    };
    static readonly Contact[] EastFront={
        new(EastLeft,255,283),new(790,255,282),new(835,255,281),new(854,254,283),
        new(864,257,285),new(871,299,329),new(891,306,333),new(929,304,334),
        new(951,298,331),new(974,286,325),new(1004,282,323),new(Width,284,323)
    };
    static readonly Contact[] EastBench={
        new(976,177,184),new(983,189,204),new(992,196,219),new(1004,205,232),
        new(1010,228,255),new(1023,238,269),new(Width,238,273)
    };

    internal static bool Native(Func<int,int,int> wall,Func<int,int,int> shortWall)=>
        (shortWall(6,15),wall(11,20),wall(12,20),shortWall(48,17),wall(54,19),shortWall(57,20))==
        (401,543,544,402,445,401);

    // The western pasture overlaps the asphalt on AlwaysFront. Its back
    // edge follows the notch in the painted turf around the roadside tree.
    internal static bool Foreground(Func<int,int,int> always)=>
        (always(7,9),always(10,9),always(12,9),always(12,10))==(439,413,438,394);

    internal const int Pasture=2*Rise;
    internal static bool Shelf(int x,int row)=>x>=0 && x<WestRight &&
        row>=(x<34?144:x<78?150:x<114?166:150) && row<218;

    internal static bool Covers(int col,int row)=>
        row is >=8 and <=21 && (col is >=0 and <13 or >=47 and <65);

    // The half-height western bench ends where the full outdoor course
    // starts. Keep its cap, front, toe and the narrow outside return together.
    internal const int Join=160,Top=256,Bottom=336;
    internal static bool SharedFront(int x,int y)=>x>=Join/16 && x<=WestRight/16 && y>=Top/16 && y<Bottom/16;
    internal static bool Connected(SpriteLandscape? world)
    {
        if(world==null || world.At(WestRight/16,Top/16).Asset?.Kind!=ReliefKind.Cap)return false;
        for(int x=Join/16;x<=WestRight/16;x++)
        {
            for(int y=Top/16+1;y<Bottom/16;y++)
                if(world.At(x,y).Asset is not {Front:true})return false;
            if(world.At(x,Bottom/16-1).Asset?.Toe!=true)return false;
        }
        return true;
    }

    internal readonly record struct Course(float Lip,float Toe,float Rise)
    {
        internal float Height(float row)=>Rise>0?Rise*Math.Clamp((Toe-row)/(Toe-Lip),0,1):0;
        internal bool Rock(float row)=>Rise>0 && row>=Lip && row<Toe;
    }

    internal readonly record struct Column(Course Front,Course Upper)
    {
        internal float Height(float row)
        {
            // The grass next to the asphalt has no painted riser.
            // Start beyond the pavement tiles and reach the level crest
            // before the exposed stone starts on the south-facing side.
            float bank=Math.Clamp((row-176)/42,0,1);
            return (Front.Height(row)+Upper.Height(row))*bank*bank*(3-2*bank);
        }
        internal bool Rock(float row)=>Front.Rock(row)||Upper.Rock(row);
    }

    internal static Column At(bool west,float x,float pasture=Pasture)
    {
        float bench=(west?pasture-Rise:Rise)*Taper(west?WestBench[^1].X-x:x-EastBench[0].X);
        // The two western steps merge into one taller cliff at their
        // eastern return. Both routes reach the same high pasture.
        return west?new(Measure(WestFront,x,pasture-bench),Measure(WestBench,x,bench)):
            new(Measure(EastFront,x,Rise),Measure(EastBench,x,bench));
    }

    static float Taper(float distance)
    {
        float t=Math.Clamp(distance/26,0,1);
        return t*t*(3-2*t);
    }

    static Course Measure(Contact[] rock,float x,float rise)
    {
        if(rise<=0)return default;
        for(int i=1;i<rock.Length;i++)
        {
            var a=rock[i-1];var b=rock[i];
            if(x>b.X && i+1<rock.Length)continue;
            float t=Math.Clamp((x-a.X)/(b.X-a.X),0,1);
            float lip=a.Crest+(b.Crest-a.Crest)*t;
            float toe=a.Toe+(b.Toe-a.Toe)*t;
            return new(Math.Min(lip,toe-rise/.92f),toe,rise);
        }
        return default;
    }

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var stale=survey.Stencils.Where(p=>Math.Min(p.AY,p.BY)>=127 && Math.Max(p.AY,p.BY)<=340 &&
            (Math.Max(p.AX,p.BX)<=WestRight+6 || Math.Min(p.AX,p.BX)>=EastLeft-6))
            .Select(p=>p.Edge).ToHashSet();
        var native=survey.NativeGuides.ToHashSet();
        var kept=survey.Keep(survey.Pins,Enumerable.Range(0,survey.Edges.Length)
            .Where(i=>!native.Contains(survey.Edges[i]) || !stale.Contains(survey.Edges[i])).ToArray());
        var pen=new TerrainLineBuilder(kept);
        foreach(var course in new[]{WestFront,WestBench,EastFront,EastBench})
            pen.SurveyWall(course.Select(p=>(p.X,p.Crest)).ToArray(),course.Select(p=>(p.X,p.Toe)).ToArray());
        pen.Rim((WestRight,218),(WestRight,270));
        pen.Rim((EastLeft,218),(EastLeft,255));
        return kept.AddSurvey(pen.Finish(survey:true));
    }
}

internal sealed partial class Terrain
{
    void FitBusStopBluffs(Frame frame)
    {
        if(!tiles.Any(t=>t.BusStopBluff))return;
        var area=frame.Area;
        bool joined=BusStopBluffs.Connected(Landscape);
        const int join=BusStopBluffs.Join,top=BusStopBluffs.Top,bottom=BusStopBluffs.Bottom;
        float high=joined?Landscape!.Socket(join,top).A:BusStopBluffs.Pasture;
        // Carry the exposed mesh edge through the last partial course.
        // Use the actual shared vertices (including the foot), not the
        // centers of each pixel or an independent straight wall.
        float Contact(int col,int row,BusStopBluffs.Column column)
        {
            float z=column.Height(row);
            if(!joined || col<join-16 || col>join || row<top || row>bottom)return z;
            var socket=Landscape!.Socket(join,Math.Min(row,bottom-1));
            float t=(col-join+16)/16f;
            return z+((row==bottom?socket.D:socket.A)-z)*t*t*(3-2*t);
        }
        int first=Math.Max(0,128-area.Y),end=Math.Min(h,352-area.Y);
        for(int x=0;x<w;x++)
        {
            int col=area.X+x;
            bool west=col<13*16;
            if(!west && col<BusStopBluffs.EastLeft)continue;
            var left=BusStopBluffs.At(west,col,high);
            var right=BusStopBluffs.At(west,col+1,high);
            for(int y=first;y<end;y++)
            {
                int i=y*w+x,row=area.Y+y;
                var tile=Tile(x,y);
                if(!tile.BusStopBluff || !HilltopDry(tile) || Bank(i) || IsRamp(i))continue;
                if(west && col>=BusStopBluffs.WestRight)
                {
                    // The measured edge ends inside the tile. Do not leave
                    // two pixels of the old generic wall above the path.
                    SetHilltopFlat(x,y,0);
                    continue;
                }
                if(joined && col>=join && col<BusStopBluffs.WestRight && row>=top-16 && row<top)
                {
                    var cap=Landscape!.Socket(col,top);
                    SetHilltopCell(x,y,new(cap.A,cap.B,cap.B,cap.A),cap.A!=cap.B);
                    continue;
                }
                if(tile.BusStopRim && BusStopBluffs.Shelf(col,row))
                {
                    SetHilltopFlat(x,y,(int)high);
                    if(!BusStopBluffs.Shelf(col,row-1))stairShoulderBacks[i]=(int)high;
                    continue;
                }
                var cell=new BankCell(Contact(col,row,left),Contact(col+1,row,right),
                    Contact(col+1,row+1,right),Contact(col,row+1,left));
                bool rock=left.Rock(row+.5f) || right.Rock(row+.5f);
                SetHilltopCell(x,y,cell,rock);
            }
        }
    }
}
