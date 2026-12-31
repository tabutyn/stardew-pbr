namespace StardewPBR;

// The north cliff joins a tall course on the main sheet to the short
// paired courses on the second outdoor sheet. Both heights lead to the
// same upper field. The strip of ground beside the asphalt stays level.
internal sealed class BusStopNorthCliff
{
    internal const int Left=416,Right=1040,Bottom=112;
    const int Rise=54,Width=Right-Left,Stride=Width+1;
    readonly float[] heights=new float[Stride*(Bottom+1)];

    static readonly (int X,int Toe)[] Front=
    {
        (Left,0),(432,8),(456,24),(480,36),(488,42),(504,58),(520,68),(536,84),(544,90),
        (704,90),(716,90),(724,78),(736,74),(840,75),(864,76),(888,88),(Right,91)
    };

    static readonly (int X,int Toe)[] Rear=
    {
        (792,0),(808,10),(824,13),(844,24),(862,27),(894,27),(920,29),
        (944,29),(960,34),(1016,33),(Right,29)
    };

    internal static bool Native(Func<int,int,int> wall,Func<int,int,int> shortWall)=>
        (wall(27,0),wall(30,2),wall(32,3),wall(33,1),wall(33,5),wall(44,5),wall(45,4),wall(49,4))==
        (539,540,540,441,541,442,443,543) &&
        (shortWall(50,0),shortWall(50,4),shortWall(55,5),shortWall(64,5))==(402,452,409,411);

    internal BusStopNorthCliff(CliffReliefField relief)
    {
        for(int x=Left;x<=Right;x++)
        {
            int col=x-Left;
            float upperRise=30*Smooth((x-796)/58f),frontRise=Rise-upperRise;
            float toe=Toe(Front,x),rear=Toe(Rear,x);
            for(int row=Bottom;row>=0;row--)
            {
                float a=Face(toe,frontRise,row),b=Face(rear,upperRise,row);
                float inside=Math.Max(Interior(a,frontRise),Interior(b,upperRise));
                float detail=relief.RoundedDepth(col,row)*inside;
                float limit=Math.Min(Rise,Limit(toe,frontRise,row)+Limit(rear,upperRise,row));
                int i=row*Stride+col;
                float z=Math.Clamp(a+b+detail,limit,Rise);
                // Preserve the forward order of the painted rows at a
                // tight return, even where the relief is at its deepest.
                heights[i]=row==Bottom?z:Math.Min(z,heights[i+Stride]+1);
            }
        }
    }

    static float Unit(float t)=>Math.Clamp(t,0,1);
    static float Smooth(float t)
    {
        t=Unit(t);
        return t*t*(3-2*t);
    }

    static float Face(float toe,float rise,int row)=>new RockSection(toe-rise-6,toe,rise).Height(row);
    static float Limit(float toe,float rise,int row)=>Math.Clamp(toe-row-6,0,rise);
    static float Interior(float z,float rise)=>Smooth(Math.Min(z,rise-z)/10);

    static float Toe((int X,int Toe)[] run,int x)
    {
        for(int i=1;i<run.Length;i++)
        {
            var a=run[i-1];var b=run[i];
            if(x>b.X)continue;
            float t=Unit((x-a.X)/(float)(b.X-a.X));
            return a.Toe+(b.Toe-a.Toe)*t;
        }
        return run[^1].Toe;
    }

    internal float Height(int x,int y)=>heights[y*Stride+x-Left];
}

internal sealed partial class Terrain
{
    void FitBusStopNorthCliff(Frame frame)
    {
        if(!frame.Reconstruction.Calibrated || frame.Profiles?.BusStopNorthCourse is not { } cliff)return;
        var area=frame.Area;
        int first=Math.Max(area.X,BusStopNorthCliff.Left),last=Math.Min(area.X+w,BusStopNorthCliff.Right);
        int top=Math.Max(0,area.Y),bottom=Math.Min(area.Y+h,BusStopNorthCliff.Bottom);
        for(int row=top;row<bottom;row++)
        for(int col=first;col<last;col++)
        {
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            var tile=Tile(x,y);
            if(!HilltopDry(tile) || tile.NativeFlat || tile.NativeGrade.HasValue || tile.CliffOpening ||
                IsRamp(i) || Bank(i) || CoastAt(x,y)!=null)continue;
            float Z(int u,int v)=>cliff.Height(col+u,row+v);
            var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
            bool wall=cell.Top-cell.Bottom>.62f ||
                Math.Max(Math.Abs(cell.A-cell.B),Math.Abs(cell.D-cell.C))>1.2f;
            SurveyCell(x,y,cell,wall);
            // The short and tall sheets form one continuous measured
            // face. Do not project a distant shelf back over its toe.
            if(Landscape!=null)ReserveSurface(x,y);
        }
    }
}
