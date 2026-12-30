namespace StardewPBR;

// The native stream arch interrupts the west end of the mine cliff. To
// the east the same rock course bends into the longer diagonal return.
internal sealed class MountainMineCliff
{
    internal const int Left=656,Right=1104,Bottom=160;
    internal const int ArchLeft=736,ArchRight=800,ArchTop=32,ArchBottom=96;
    static readonly int Shelf=SpriteTile.Rise;
    const int Stride=Right-Left+1;
    readonly float[] heights=new float[Stride*(Bottom+1)];
    readonly CliffReliefField relief;
    readonly StreamArch arch;

    internal static bool Native(Func<int,int,int> wall,Func<int,int,int> ground)
    {
        if((wall(42,2),wall(45,5),wall(46,5),wall(49,5),wall(50,5),
            wall(60,5),wall(61,5),wall(62,6),wall(66,8),wall(68,8))!=
            (467,543,1817,1820,543,543,539,540,540,543) ||
            (ground(47,3),ground(48,3),ground(47,6),ground(48,6))!=(1818,1819,1246,1246))return false;
        return StreamArch.Matches(wall,46,2);
    }

    internal MountainMineCliff(CliffReliefField relief)
    {
        this.relief=relief;
        arch=new(ArchLeft,ArchTop,ArchRock);
        for(int x=Left;x<=Right;x++)
        {
            int col=x-Left;
            // Match the adjoining four-row stone course. The stream
            // interrupts the art, but has the same mounting sockets.
            float toe=ArchTop+56+.5f*Math.Clamp(x-61*16,0,6*16);
            for(int y=Bottom;y>=0;y--)
            {
                float z=SpriteTile.ProfileHeight(toe-y)*Shelf/54f;
                float border=Unit(Math.Min(Math.Abs(x-ArchLeft),Math.Abs(x-ArchRight))/5f);
                float detail=relief.Depth(col,y)*Unit(Math.Min(z,Shelf-z)/5)*border;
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
        int row=arch.RoofRow(x);
        return row==0?default:(row,(Height(x,row)+Height(x+1,row))*.5f);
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
            if(ceiling<=0)continue;
            int front=(int)MathF.Floor(opening+ceiling)-area.Y;
            caveTunnels.Add((col-area.X,front-StreamArch.Depth,front,DefaultWater,ceiling,(short)SpriteTile.Rise));
        }
    }
}

internal sealed partial class Survey
{
    void DrawMountainMineArch(Scene scene,Terrain land,MapWindow area)
    {
        if(scene.Frame.Profiles?.MountainMineCourse is not { } cliff)return;
        DrawStreamArchRoof(land,area,MountainMineCliff.ArchLeft,MountainMineCliff.ArchRight,cliff.OpeningAt);
    }
}
