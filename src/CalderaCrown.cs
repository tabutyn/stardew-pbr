namespace StardewPBR;

// The north rim is cut from the same continuous face as its carving.
// The basin and the cooling stones keep their existing levels.
internal static class CalderaCrown
{
    internal const int Left=240,Top=160,Right=480,Bottom=288;
    internal const int Width=Right-Left,Height=Bottom-Top;

    internal static bool Native(Func<int,int,int> wall)=>
        (wall(22,11),wall(23,11),wall(19,14),wall(26,14),wall(23,15))==(111,112,135,142,22);

    internal static bool Tile(int x,int y,int frame)=>
        x>=Left/16 && x<Right/16 && y>=Top/16 && y<Bottom/16 &&
        frame is >=4 and <=23 or 111 or 112 or >=119 and <=122 or >=127 and <=132 or >=135 and <=142;

    internal static float Rise(int x,int y)
    {
        // The two returns tip forward at the ends of the carved band.
        float returnRun=MathF.Max(0,MathF.Max(256-x,x-464));
        return Math.Clamp((256+returnRun-y)*.84f,0,66);
    }
}

internal sealed partial class Terrain
{
    void FitCalderaCrown(Frame frame)
    {
        if(!frame.Reconstruction.Calibrated || frame.Profiles?.CalderaCrownInk is not { } ink)return;
        var area=frame.Area;
        int left=Math.Max(area.X,CalderaCrown.Left),right=Math.Min(area.X+w,CalderaCrown.Right);
        int top=Math.Max(area.Y,CalderaCrown.Top),bottom=Math.Min(area.Y+h,CalderaCrown.Bottom);
        for(int row=top;row<bottom;row++)
        for(int col=left;col<right;col++)
        {
            if(ink.Sample(col-CalderaCrown.Left,row-CalderaCrown.Top)==0)continue;
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            var tile=Tile(x,y);
            if(tile.CalderaLava || tile.Water || tile.SurfaceZ.HasValue || IsRamp(i))continue;
            float Z(int u,int v)=>CalderaCrown.Rise(col+u,row+v);
            SetHilltopCell(x,y,new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1)),true);
        }
    }
}
