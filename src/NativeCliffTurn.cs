namespace StardewPBR;

// These corners have grass on one side and a separate front course on
// the other. Their complete native layout fixes the front and return
// even when either side of the junction is outside the viewport.
internal sealed class NativeCliffTurn
{
    const int Shelf=WalkLevels.Rise;
    internal readonly record struct Site(int Left,int Top,int Width,int Height,bool Mountain);
    internal static readonly Site MountainWest=new(48,0,48,80,true);
    internal static readonly Site FourCornersSouth=new(576,736,16,80,false);
    internal readonly Site Area;
    readonly CliffReliefField relief;
    readonly float[] stoneEdge;

    internal static bool Mountain(Func<int,int,int> wall)=>
        (wall(2,3),wall(3,1),wall(3,2),wall(3,3),wall(3,4),wall(4,0),
            wall(4,1),wall(4,2),wall(4,3),wall(4,4),wall(5,4))==
        (544,344,319,344,369,320,493,320,448,543,542);

    internal static bool FourCorners(Func<int,int,int> wall,Func<int,int,int> floor)=>
        (wall(34,50),wall(35,50),wall(36,47),wall(36,48),wall(36,49),wall(36,50),
            wall(36,51),floor(36,50),floor(37,51),floor(40,49))==
        (541,542,291,316,341,366,416,537,175,397);

    internal NativeCliffTurn(Site area,CliffReliefField relief)
    {
        Area=area;
        this.relief=relief;
        stoneEdge=new float[Area.Height+1];
        if(Area.Mountain)return;
        var widths=new int[Area.Height];
        for(int y=0;y<Area.Height;y++)
        {
            int x=10;
            while(x>3 && !relief.Stone(x,y))x--;
            widths[y]=x+1;
        }
        for(int y=0;y<=Area.Height;y++)
        {
            int At(int d)=>widths[Math.Clamp(y+d,0,Area.Height-1)];
            stoneEdge[y]=(At(-2)+2*At(-1)+2*At(0)+At(1))/6f;
        }
    }

    internal float Height(int col,int row,float? adjoining=null)
    {
        int x=col-Area.Left,y=row-Area.Top;
        float z;
        if(Area.Mountain)
        {
            // Turn from the shorter course at X48 into the main wall.
            float end=Shelf+(Area.Height-4-Shelf)*Smooth(x/16f);
            z=new CliffPlane(end,0,Shelf).Height(row);
        }
        else
        {
            float front=new CliffPlane(Area.Top+Area.Height-4,0,Shelf).Height(row);
            // The 366 art turns into the lower field at its own painted
            // grass edge. Don't carry a flat front across that strip.
            float bend=1-Smooth((x+.5f-stoneEdge[y])/3+1);
            z=front*bend;
        }
        float rim=Math.Clamp(Math.Min(z,Shelf-z)/6,0,1);
        float edge=Math.Clamp(Math.Min(x,Area.Width-x)/4f,0,1);
        z=Math.Clamp(z+relief.Depth(x,y)*rim*edge,0,Shelf);
        if(adjoining.HasValue && Area.Mountain)
        {
            float into=Smooth((x-Area.Width+8)/8f);
            z+=(adjoining.Value-z)*into;
        }
        return z;
    }

    static float Smooth(float t)
    {
        t=Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }
}

internal sealed partial class Terrain
{
    void FitNativeCliffTurns(Frame frame)
    {
        if(frame.Profiles?.NativeCliffTurns is not { Count:>0 } turns)return;
        var area=frame.Area;
        var boards=MountainTrailSteps.Stair.Ramp;
        boards=boards with {Ease=GroundRamp.ApproachEase(boards.Bottom-boards.Top,boards.High,frame.Reconstruction)};
        var next=frame.Profiles.MountainTrailCliffs.FirstOrDefault(bank=>bank.West);
        foreach(var turn in turns)
        {
            var site=turn.Area;
            for(int col=Math.Max(area.X,site.Left);col<Math.Min(area.X+w,site.Left+site.Width);col++)
            {
                int x=col-area.X;
                for(int row=Math.Max(area.Y,site.Top);row<Math.Min(area.Y+h,site.Top+site.Height);row++)
                {
                    int y=row-area.Y,i=y*w+x;
                    var tile=Tile(x,y);
                    if(!HilltopDry(tile) || Bank(i) || CoastAt(x,y)!=null || tile.NativeGrade.HasValue ||
                        tile.CliffOpening || IsRamp(i))continue;
                    float Z(int u,int v)=>turn.Height(col+u,row+v,site.Mountain?next?.At(0,row+v,boards):null);
                    var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
                    SetHilltopCell(x,y,cell,true);
                    if(!GradedCourse(i))continue;
                    returnTiles.Add(y/16*columns+x/16);
                    paintedReturns.Add(i);
                    paintedReturnColumns.Add(x);
                }
            }
        }
    }
}
