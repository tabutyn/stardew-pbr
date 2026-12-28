namespace StardewPBR;

// The cliff east of the trail runs behind the tree and campsite. The
// same wall turns north behind the tent. Its far end sits on a second
// course with a narrow grass landing between the two faces.
internal sealed class MountainEastCliff
{
    internal const int Left=224,Right=672,Bottom=160;
    const int Shelf=WalkLevels.Rise;
    const int Width=Right-Left,Stride=Width+1;
    readonly float[] heights=new float[Stride*(Bottom+1)];

    internal static bool Native(Func<int,int,int> wall,Func<int,int,int> mixed)=>
        (wall(14,3),wall(14,4),wall(18,3),wall(22,4),wall(27,3),wall(28,1),wall(28,2),
         wall(33,3),wall(33,4),wall(37,6),wall(37,9),wall(40,9),wall(41,5))==
        (518,543,518,543,519,518,543,516,541,295,543,544,396) &&
        (mixed(17,6),mixed(19,0),mixed(21,1))==(196,7,7);

    internal MountainEastCliff(CliffReliefField relief)
    {
        float[] upperToe=FindToes(MainToe),lowerToe=FindToes(TongueToe);
        for(int x=Left;x<=Right;x++)
        {
            int col=x-Left;
            for(int y=Bottom;y>=0;y--)
            {
                float upper=Face(upperToe[col],y,8)*MainCourse(x);
                float lower=Face(lowerToe[col],y,5)*Tongue(x,y);
                float z=upper+lower;
                float margin=Math.Max(Interior(upper),Interior(lower));
                z+=relief.Depth(col,y)*margin*Unit(col/6f);
                z=Math.Clamp(z,0,2*Shelf);
                int i=y*Stride+col;
                // Widen the rearmost part of the wall before it would
                // fold over a native projected row. Keep the toe fixed.
                heights[i]=y==Bottom?z:Math.Min(z,heights[i+Stride]+1);
            }
        }

        float[] FindToes(Func<int,float> shape)
        {
            var measured=new float[Width];
            for(int col=0;col<Width;col++)
            {
                float nominal=shape(Left+col);
                int middle=(int)nominal,end=middle+3;
                int toe=middle-7;
                for(int row=middle-7;row<=end;row++)
                {
                    if(relief.Stone(col,row))toe=row+1;
                    // A clear strip isolates a loose chip from the wall.
                    if(row>=middle-3 && row-toe>=2)break;
                }
                float deviation=toe-(middle-7)>2?Math.Clamp(toe-nominal,-3,3):0;
                measured[col]=deviation*.65f;
            }
            var edge=new float[Stride];
            for(int col=0;col<=Width;col++)
            {
                float At(int d)=>measured[Math.Clamp(col+d,0,Width-1)];
                edge[col]=shape(Left+col)+(At(-2)+2*At(-1)+2*At(0)+At(1))/6f;
            }
            return edge;
        }
    }

    static float Unit(float x)=>Math.Clamp(x,0,1);
    static float Smooth(float x)
    {
        x=Unit(x);
        return x*x*(3-2*x);
    }

    static float Interior(float z)=>Unit(Math.Min(z,Shelf-z)/6);
    static float Face(float toe,float row,float run)=>Shelf*Unit((toe-row)/(Shelf+run));
    static float MainCourse(int x)=>1-Smooth((x-642)/16f);
    static float MainToe(int x)
    {
        float corner=Smooth((x-428)/20f)*Smooth((534-x)/15f);
        return 77+(44-77)*corner;
    }

    static float TongueToe(int x)=>157f-3*Smooth((x-640)/16f);
    static float Tongue(int x,int y)
    {
        float left=592+4*Smooth((112-y)/36f),right=660-4*Smooth((y-74)/48f);
        return Smooth((x-left+2)/7)*Smooth((right-x)/7);
    }

    internal float Height(int x,int row)=>heights[row*Stride+x-Left];

    // Use the adjacent stair cheek's actual terminal samples. The first
    // few columns continue its rock face without introducing a seam.
    internal float Join(int x,int row,float? cheek)
    {
        float height=Height(x,row);
        return cheek is { } side?side+(height-side)*Smooth((x-Left)/10f):height;
    }
}

internal sealed partial class Terrain
{
    void FitMountainEastCliff(Frame frame)
    {
        if(!frame.Reconstruction.Calibrated || frame.Profiles?.MountainEastCourse is not { } cliff)return;
        var area=frame.Area;
        var cheek=frame.Profiles.MountainTrailCliffs.FirstOrDefault(bank=>!bank.West);
        var ramp=MountainTrailSteps.Stair.Ramp;
        ramp=ramp with {Ease=GroundRamp.ApproachEase(ramp.Bottom-ramp.Top,ramp.High-ramp.Low,frame.Reconstruction)};
        int firstX=Math.Max(area.X,MountainEastCliff.Left),lastX=Math.Min(area.X+w,MountainEastCliff.Right);
        int firstY=Math.Max(area.Y,0),lastY=Math.Min(area.Y+h,MountainEastCliff.Bottom);
        for(int row=firstY;row<lastY;row++)
        for(int col=firstX;col<lastX;col++)
        {
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            var tile=Tile(x,y);
            if(!HilltopDry(tile) || Bank(i) || CoastAt(x,y)!=null || tile.NativeGrade.HasValue ||
                tile.CliffOpening || IsRamp(i))continue;
            float Z(int u,int v)
            {
                int r=row+v,s=col+u;
                float? edge=s<MountainEastCliff.Left+10 && r<=StairCliffBank.Height
                    ?cheek?.At(StairCliffBank.Width,r,ramp):null;
                return cliff.Join(s,r,edge);
            }
            var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
            bool wall=cell.Top-cell.Bottom>.62f ||
                Math.Max(Math.Abs(cell.A-cell.B),Math.Abs(cell.D-cell.C))>1.2f;
            SetHilltopCell(x,y,cell,wall);
        }
    }
}
