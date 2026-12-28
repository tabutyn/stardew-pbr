using System.Numerics;

namespace StardewPBR;

// The native stream arch interrupts the west end of the mine cliff. To
// the east the same rock course bends into the longer diagonal return.
internal sealed class MountainMineCliff
{
    internal const int Left=656,Right=1104,Bottom=160;
    internal const int ArchLeft=736,ArchRight=800,ArchTop=32,ArchBottom=96;
    internal const int ArchDepth=12;
    const int Shelf=WalkLevels.Rise,Stride=Right-Left+1;
    readonly float[] heights=new float[Stride*(Bottom+1)];
    readonly CliffReliefField relief;

    internal static bool Native(Func<int,int,int> wall,Func<int,int,int> ground)
    {
        if((wall(42,2),wall(45,5),wall(46,5),wall(49,5),wall(50,5),
            wall(60,5),wall(61,5),wall(62,6),wall(66,8),wall(68,8))!=
            (467,543,1817,1820,543,543,539,540,540,543) ||
            (ground(47,3),ground(48,3),ground(47,6),ground(48,6))!=(1818,1819,1246,1246))return false;
        for(int y=0;y<3;y++)
        for(int x=0;x<4;x++)
            if(wall(46+x,2+y)!=1742+25*y+x)return false;
        return true;
    }

    internal MountainMineCliff(CliffReliefField relief)
    {
        this.relief=relief;
        for(int x=Left;x<=Right;x++)
        {
            int col=x-Left;
            float toe=92+.5f*Math.Clamp(x-974,0,96);
            float west=Unit((x-661)/12f);
            west*=west*(3-2*west);
            for(int y=Bottom;y>=0;y--)
            {
                float z=Shelf*Unit((toe-y)/(Shelf+6))*west;
                float detail=relief.Depth(col,y)*Unit(Math.Min(z,Shelf-z)/5);
                int i=y*Stride+col;
                float fitted=Math.Clamp(z+detail,0,Shelf);
                heights[i]=y==Bottom?fitted:Math.Min(fitted,heights[i+Stride]+1);
            }
        }
    }

    static float Unit(float value)=>Math.Clamp(value,0,1);
    internal static bool InArch(int x,int y)=>x is >=ArchLeft and <ArchRight && y is >=ArchTop and <ArchBottom;
    internal bool ArchRock(int x,int y)=>InArch(x,y) && relief.Painted(x-Left,y);
    internal float Height(int x,int y)=>heights[y*Stride+x-Left];

    internal (int Row,float Height) OpeningAt(int x)
    {
        if(!ArchRock(x,ArchTop))return default;
        int row=ArchTop+1;
        while(row<ArchBottom && ArchRock(x,row))row++;
        return row==ArchBottom?default:(row,(Height(x,row)+Height(x+1,row))*.5f);
    }
}

internal sealed partial class Terrain
{
    void FitMountainMineCliff(Frame frame)
    {
        if(!frame.Reconstruction.Calibrated || frame.Profiles?.MountainMineCourse is not { } cliff)return;
        var area=frame.Area;
        int left=Math.Max(area.X,MountainMineCliff.Left),right=Math.Min(area.X+w,MountainMineCliff.Right);
        int top=Math.Max(0,area.Y),bottom=Math.Min(area.Y+h,MountainMineCliff.Bottom);
        if(left>=right || top>=bottom)return;

        for(int row=top;row<bottom;row++)
        for(int col=left;col<right;col++)
        {
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            var tile=Tile(x,y);
            if(tile.Deck || tile.Material.HasValue || tile.SurfaceZ.HasValue || tile.WaterZ.HasValue ||
                tile.NativeGrade.HasValue || tile.CliffOpening || IsRamp(i))continue;
            bool stone=cliff.ArchRock(col,row);
            if(!stone && (MountainMineCliff.InArch(col,row) || tile.Water || Bank(i) ||
                CoastAt(x,y)!=null || row>=144))continue;
            float Z(int u,int v)=>cliff.Height(col+u,row+v);
            var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
            bool wall=stone || cell.Top-cell.Bottom>.6f ||
                Math.Max(Math.Abs(cell.A-cell.B),Math.Abs(cell.D-cell.C))>1.2f;
            if(stone)
            {
                // The authored bank still supplies the bed beneath the
                // opaque stone. Only the face covers its projection.
                banks.Remove(i);
                distance[i]=0;
            }
            SetHilltopCell(x,y,cell,wall);
            if(stone && (tile.Water || CoastAt(x,y)!=null))
            {
                // The separate rock pass also needs corners for a
                // flat toe covering an otherwise fitted shore tile.
                wetCliffRock.Add(i);
                gradedCourses[i]=cell;
                face[i]=16;
            }
        }
        WaterPixels.RemoveAll(i=>wetCliffRock.Contains(i));

        for(int col=Math.Max(left,MountainMineCliff.ArchLeft);col<Math.Min(right,MountainMineCliff.ArchRight);col++)
        {
            var (opening,ceiling)=cliff.OpeningAt(col);
            if(ceiling<12)continue;
            int front=(int)MathF.Floor(opening+ceiling)-area.Y;
            caveTunnels.Add((col-area.X,front-MountainMineCliff.ArchDepth,front,DefaultWater,ceiling,WalkLevels.Rise));
        }
    }
}

internal sealed partial class Survey
{
    void DrawMountainMineArch(Scene scene,Terrain land,MapWindow area)
    {
        if(scene.Frame.Profiles?.MountainMineCourse is not { } cliff)return;
        int first=Math.Max(MountainMineCliff.ArchLeft,area.X),last=Math.Min(MountainMineCliff.ArchRight-1,area.X+w);
        for(int col=first;col<last;col++)
        {
            var (left,a)=cliff.OpeningAt(col);
            var (right,b)=cliff.OpeningAt(col+1);
            if(a<12 || b<12 || left<area.Y || right<area.Y || left>=area.Y+h || right>=area.Y+h)continue;
            int x=col-area.X;
            if(land.Edited((left-area.Y)*w+x))continue;
            var west=new Vector3(x,left+a-area.Y,a);
            var east=new Vector3(x+1,right+b-area.Y,b);
            var recess=new Vector3(0,-MountainMineCliff.ArchDepth,0);
            var normal=Vector3.Normalize(new Vector3(b-a,0,-1));
            Quad(west,east,east+recess,west+recess,normal,unpainted:true,rockSide:true);
        }
    }
}
