namespace StardewPBR;

internal static class FourCornersCenter
{
    internal const int Left=592,Right=720,BoardLeft=640,BoardRight=672;
    internal const int Foot=736,Head=800,Outlet=896;
    const int Shelf=WalkLevels.Rise;
    const float Board=48;
    static readonly Terrain.StairBowl Approach=new(Shelf,Board,32);

    // The middle rear-facing flight has a three-row repeated course,
    // with the lower entry and the painted outlet on different sides.
    internal static bool Native(Func<int,int,int> floor,Func<int,int,int> wall)
    {
        if((wall(39,46),wall(42,46),wall(36,52),wall(44,53),wall(45,56))!=(419,391,391,294,544))
            return false;
        for(int x=40;x<42;x++)
            if((floor(x,46),floor(x,47),floor(x,48),floor(x,49))!=(322,347,347,397))
                return false;
        return true;
    }

    internal static bool Covers(int x,int y)=>
        x>=Left/16 && x<Right/16 && y>=Foot/16 && y<Outlet/16;

    internal static ElevationEdits Guides(ElevationEdits drawing)=>
        WalkLevels.MarkStairs(drawing,(176,208,608,688),(1120,1152,608,688),
            (BoardLeft,BoardRight,Head,Foot));

    internal static float Height(float x,float row,bool calibrated)
    {
        float board=calibrated?Board:Shelf;
        float side=Math.Clamp(Math.Min(x-Left,Right-x)/12,0,1);
        float outside=Math.Clamp(Math.Max(BoardLeft-x,x-BoardRight)/8,0,1);
        if(row<=Head)
        {
            float z=board*Math.Clamp((row-Foot)/(Head-Foot),0,1);
            float shoulder=Math.Clamp((row-(Head-16))/16,0,1);
            return (z+(Shelf-board)*shoulder*outside)*side;
        }
        // The upper landing is south of the boards. Use the stored world
        // position when measuring the extent of the landing's depression.
        const int landing=Head+24;
        float high=GroundRamp.Grade(row-landing,Outlet-landing,Shelf,8);
        if(!calibrated || row>=landing)return high*side;
        float z0=Approach.RearHeight(x-(BoardLeft+BoardRight)*.5f,row-Head);
        return (z0+(Shelf-z0)*outside)*side;
    }
}

internal sealed partial class Terrain
{
    void FitFourCornersPond()
    {
        for(int j=0;j<tiles.Length;j++)
        {
            if(!tiles[j].FourCornersPond || tiles[j].Deck)continue;
            int left=j%columns*16,top=j/columns*16;
            shoreLevels??=new short[tiles.Length];
            shoreLevels[j]=WalkLevels.Rise;
            for(int y=top;y<Math.Min(h,top+16);y++)
            for(int x=left;x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                if(Bank(i) || CoastAt(x,y)!=null || tiles[j].Water && distance[i]!=0)
                    elevation[i]+=WalkLevels.Rise;
                else if(face[i]==0)
                    elevation[i]=WalkLevels.Rise;
            }
        }
    }

    void FitFourCornersCenter(Frame frame)
    {
        if(!tiles.Any(tile=>tile.FourCornersCenter))return;
        var area=frame.Area;
        for(int y=Math.Max(0,FourCornersCenter.Foot-area.Y);y<Math.Min(h,FourCornersCenter.Outlet-area.Y);y++)
        for(int x=Math.Max(0,FourCornersCenter.Left-area.X);x<Math.Min(w,FourCornersCenter.Right-area.X);x++)
        {
            var tile=Tile(x,y);
            int i=y*w+x;
            if(!tile.FourCornersCenter || !HilltopDry(tile) || IsFace(i) || CoastAt(x,y)!=null)continue;
            float Z(int u,int v)=>FourCornersCenter.Height(area.X+x+u,area.Y+y+v,frame.Reconstruction.Calibrated);
            SetHilltopCell(x,y,new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1)),false);
        }
    }
}
