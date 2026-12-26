namespace StardewPBR;

internal static class DesertCliff
{
    internal static bool Sheet(string asset) =>
        asset.Replace((char)92,'/').Equals("Maps/DesertTiles",StringComparison.OrdinalIgnoreCase);

    internal const int FossilLeft=3,FossilRight=11,FossilTop=33,FossilToe=43,FossilRise=60;
    internal const int ApproachStart=29*16;

    internal static bool FossilSite(Func<int,int,int> tile) =>
        tile(9,36)==19 && tile(10,36)==20 &&
        Enumerable.Range(FossilLeft,FossilRight-FossilLeft+1)
            .All(x=>CompleteCourse(x,FossilToe,tile)) &&
        tile(FossilRight,FossilToe)==170;

    internal static bool CompleteCourse(int x,int y,Func<int,int,int> tile) =>
        Foot(tile(x,y),tile(x,y-1),tile(x,y-2),tile(x,y-3));

    internal static bool FossilGrade(int x,int y) =>
        x>=FossilLeft && x<FossilRight && y>=ApproachStart/16 && y<FossilTop;

    internal static bool FossilWall(int x,int y) =>
        x>=FossilLeft && x<=FossilRight && y>FossilToe-4 && y<=FossilToe;

    internal const int FossilFoot=(FossilToe+1)*16-4;

    internal static bool FossilShelf(int x,int y) =>
        x>=FossilLeft && x<FossilRight && y>=FossilTop && y<FossilToe-3;

    internal static float FossilApproach(float worldY)
    {
        float t=Math.Clamp((worldY-ApproachStart)/(FossilTop*16-ApproachStart),0,1);
        return FossilRise*t*t*(3-2*t);
    }

    // The front wall is painted in four courses. Middle tiles alternate
    // without changing height. Separate sloped edge tiles are not courses.
    internal static bool Foot(int foot,int lower,int upper,int crown) =>
        (foot,lower,upper,crown) switch
        {
            (167,151,135,119)=>true,
            (168 or 169,152 or 153,136 or 137,120 or 121)=>true,
            (170,154,138,122)=>true,
            (41,152 or 153,136 or 137,120 or 121)=>true,
            _=>false
        };

    internal static bool Course(int tile)=> tile is >=119 and <=122 or >=135 and <=138 or
        >=151 and <=154 or >=167 and <=170 or 41;

    internal static bool FossilRim(int x,int y,int tile) =>
        x==FossilRight && y is >=31 and <40 && tile is 74 or 90 or 100 or 106;

    internal static bool NorthSite(Func<int,int,int> tile) =>
        CompleteCourse(10,6,tile) && CompleteCourse(20,7,tile) &&
        CompleteCourse(25,5,tile) && CompleteCourse(36,4,tile) &&
        tile(27,4)==105 && tile(42,5)==165 && tile(45,7)==166;

    internal static bool NorthRim(int x,int y)=>x is >=10 and <=45 && y is >=0 and <9;

    internal static bool NorthRock(int tile)=>Course(tile) ||
        tile is 40 or 57 or 56 or 73 or 58 or 72 or 88 or 89 or 104 or 105 or
            117 or 118 or 133 or 134 or 149 or 150 or 165 or 166;

    // The flat courses share a toe. Two S-shaped painted runs join
    // the groups without a full-tile wall down every diagonal seam.
    static readonly (int X,int Y)[] northToe={
        (160,108),(285,108),(304,124),(333,124),(365,108),(376,108),(392,92),
        (413,92),(442,76),(651,76),(677,92),(701,104),(715,108),(736,124)
    };

    internal static float NorthToe(float x)
    {
        for(int i=1;i<northToe.Length;i++)
        {
            var (right,end)=northToe[i];
            if(x>right)continue;
            var (left,start)=northToe[i-1];
            return start+(end-start)*Math.Clamp((x-left)/(right-left),0,1);
        }
        return northToe[^1].Y;
    }

    internal static bool Stone(byte r,byte g,byte b) =>
        (r,g,b) is (181,120,70) or (158,89,66) or (130,55,59) or (102,24,51) or
            (224,146,58) or (244,178,87) or (253,199,91);
}

internal sealed partial class Terrain
{
    void BuildDesertCliffs(Frame frame)
    {
        if(!tiles.Any(tile=>tile.DesertToe!=0 || tile.DesertGrade || tile.DesertNorth))return;
        // The course's world-space toe is recorded in each tile. A
        // viewport containing only the upper portion still gets the
        // same depth as a viewport containing the whole cliff.
        for(int i=0;i<tiles.Length;i++)
        {
            var tile=tiles[i];
            if(tile.DesertToe==0 && !tile.DesertGrade && !tile.DesertNorth)continue;
            int top=i/columns*16,left=i%columns*16;
            if(tile.DesertNorth)
            {
                NorthRockCourse(left,top,frame.Area);
                continue;
            }
            int end=tile.DesertToe-frame.Area.Y;
            int lip=end-DesertCliff.FossilRise;
            var rock=new Rock(lip,end,DesertCliff.FossilRise,0,end);
            for(int y=top;y<Math.Min(top+16,h);y++)
            {
                int worldY=y+frame.Area.Y;
                float topZ=DesertCliff.FossilApproach(worldY);
                float bottomZ=DesertCliff.FossilApproach(worldY+1);
                for(int x=left;x<Math.Min(left+16,w);x++)
                {
                    int j=y*w+x;
                    if(tile.DesertGrade)SetIncline(j,topZ,bottomZ);
                    else if(y<lip)elevation[j]=DesertCliff.FossilRise;
                    else if(y<end)StoneRow(j,rock,y);
                }
            }
        }
    }

    void NorthRockCourse(int x,int y,MapWindow area)
    {
        for(int u=x;u<Math.Min(x+16,w);u++)
        {
            float left=DesertCliff.NorthToe(u+area.X)-area.Y;
            float right=DesertCliff.NorthToe(u+area.X+1)-area.Y;
            for(int v=y;v<Math.Min(y+16,h);v++)
            {
                static float Z(float end,int row)=>Math.Clamp(end-row,0,DesertCliff.FossilRise);
                var cell=new BankCell(Z(left,v),Z(right,v),Z(right,v+1),Z(left,v+1));
                if(cell.Center<=0)continue;
                int i=v*w+u;
                elevation[i]=(short)MathF.Floor(cell.Center);
                if(cell.Center>=DesertCliff.FossilRise)continue;
                gradedCourses[i]=cell;
                face[i]=16;
            }
        }
    }
}
