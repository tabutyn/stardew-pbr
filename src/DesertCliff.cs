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

    internal static bool WestSite(Func<int,int,int> tile) =>
        CompleteCourse(0,23,tile) && CompleteCourse(1,23,tile) &&
        tile(1,19)==106 && tile(3,8)==104 && tile(6,6)==105 &&
        tile(7,3)==221 && tile(8,3)==222 && tile(9,3)==223;

    internal static bool WestRim(int x,int y)=>
        y>=0 && (x is >=0 and <2 && y<24 || x is >=2 and <=6 && y<10 ||
            x is >=7 and <=9 && y<3);

    internal static bool WestRock(int tile)=>NorthRock(tile) ||
        tile is 10 or 11 or 26 or 27 or 42 or 74 or 90 or 106;

    internal static bool NorthRock(int tile)=>Course(tile) ||
        tile is 40 or 57 or 56 or 73 or 58 or 72 or 88 or 89 or 104 or 105 or
            117 or 118 or 133 or 134 or 149 or 150 or 165 or 166;

    // The flat courses share a toe. Two S-shaped painted runs join
    // the groups without a full-tile wall down every diagonal seam.
    static readonly (int X,int Y)[] northToe={
        (160,108),(285,108),(304,124),(333,124),(365,108),(376,108),(392,92),
        (413,92),(442,76),(651,76),(677,92),(701,104),(715,108),(736,124)
    };

    internal static bool SouthSite(Func<int,int,int> tile) =>
        CompleteCourse(7,59,tile) && CompleteCourse(20,58,tile) &&
        CompleteCourse(27,57,tile) && CompleteCourse(31,52,tile) &&
        CompleteCourse(43,59,tile) && DesertPond.Tile("Maps/DesertTiles",tile(33,57));

    internal static bool SouthRim(int x,int y)=>x is >=4 and <=46 && y is >=45 and <60;

    // The lagoon cuts back into the southern plateau. Its two side
    // returns turn steeply into a shorter inner wall behind the water.
    static readonly (int X,int Y)[] southToe={
        (64,956),(248,956),(264,949),(285,940),(343,940),(366,928),(384,924),(445,924),
        (455,916),(466,844),(558,844),(582,860),(610,876),(623,876),(639,952),(654,956),(752,956)
    };

    // The west shelf runs along the outside of the map then turns
    // into the diagonal above the cavern. The left strip has its own
    // toe and a real side face at the edge of the upper sand.
    static readonly (int X,int Y)[] westToe={
        (32,142),(44,140),(58,133),(75,125),(90,117),(109,108),(160,108)
    };
    internal const int WestLipX=32;
    internal static float NorthToe(float x)=>x<WestLipX?380:x<160?Toe(x,westToe):Toe(x,northToe);
    internal static float SouthToe(float x)=>Toe(x,southToe);

    static float Toe(float x,(int X,int Y)[] path)
    {
        for(int i=1;i<path.Length;i++)
        {
            var (right,end)=path[i];
            if(x>right)continue;
            var (left,start)=path[i-1];
            return start+(end-start)*Math.Clamp((x-left)/(right-left),0,1);
        }
        return path[^1].Y;
    }

    internal const int SouthApproach=45*16,SouthCrest=49*16;
    internal static float SouthHeight(float toe,float row)
    {
        if(row>=SouthCrest)return Math.Clamp(toe-row,0,FossilRise);
        float t=Math.Clamp((row-SouthApproach)/(SouthCrest-SouthApproach),0,1);
        return FossilRise*t*t*(3-2*t);
    }

    internal static bool SouthRock(int index)=>NorthRock(index) ||
        index is 6 or 7 or 10 or 11 or 22 or 23 or 26 or 27 or 38 or 39 or 42 or 43 or 54 or 55 or 59;

    // The rounded freestanding outcrop east of the fossil ridge.
    internal static bool MesaSite(Func<int,int,int> tile) =>
        CompleteCourse(30,42,tile) && CompleteCourse(31,42,tile) &&
        CompleteCourse(39,41,tile) && tile(38,38)==57 && tile(32,32)==65;

    internal const int MesaLeft=30*16,MesaRight=40*16;
    internal static bool MesaTile(int x,int y)=>x is >=30 and <40 && y is >=32 and <44;

    internal static bool MesaRock(int index)=>
        NorthRock(index) || index is 65 or 67 or 68 or 71 or 74 or 87 or 90 or 100 or 103 or 106;

    internal static bool MesaCarving(int x,int y,int atlas)=> (x,y) switch
    {
        (>=34 and <=36,>=39 and <=43)=>atlas==x-34+3*(y-39),
        (32,39)=>atlas==2,
        (32,40)=>atlas==5,
        (32,41) or (33,40) or (37,40)=>atlas==8,
        _=>false
    };

    static readonly (int X,int Y)[] mesaRear={
        (480,554),(494,532),(508,518),(531,516),(590,516),(611,520),(627,531),(640,562)
    };
    static readonly (int X,int Y)[] mesaToe={
        (480,667),(492,682),(507,684),(560,684),(593,681),(610,673),(626,668),(640,661)
    };

    internal static float MesaRear(float x)=>Toe(x,mesaRear);

    internal static float MesaHeight(float x,float row)
    {
        float edge=Math.Clamp(Math.Min(x-MesaLeft,MesaRight-x)/10,0,1);
        float high=FossilRise*edge*(2-edge);
        return Math.Clamp(Toe(x,mesaToe)-row,0,high);
    }

    internal static bool Stone(byte r,byte g,byte b) =>
        (r,g,b) is (181,120,70) or (158,89,66) or (130,55,59) or (102,24,51) or
            (224,146,58) or (244,178,87) or (253,199,91);
}

internal sealed partial class Terrain
{
    void BuildDesertCliffs(Frame frame)
    {
        if(!tiles.Any(tile=>tile.DesertToe!=0 || tile.DesertGrade || tile.DesertNorth || tile.DesertSouth || tile.DesertMesa))return;
        // The course's world-space toe is recorded in each tile. A
        // viewport containing only the upper portion still gets the
        // same depth as a viewport containing the whole cliff.
        for(int i=0;i<tiles.Length;i++)
        {
            var tile=tiles[i];
            if(tile.DesertToe==0 && !tile.DesertGrade && !tile.DesertNorth && !tile.DesertSouth && !tile.DesertMesa)continue;
            int top=i/columns*16,left=i%columns*16;
            if(tile.DesertMesa)
            {
                MesaCourse(left,top,frame.Area);
                continue;
            }
            if(tile.DesertNorth || tile.DesertSouth)
            {
                DesertRockCourse(left,top,frame.Area,tile.DesertSouth);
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

    void DesertRockCourse(int x,int y,MapWindow area,bool south)
    {
        for(int u=x;u<Math.Min(x+16,w);u++)
        {
            int worldX=u+area.X;
            float left=south?DesertCliff.SouthToe(worldX):DesertCliff.NorthToe(worldX);
            // Let the edge join the two independent shelf heights
            // vertically. Interpolating across this boundary would smear
            // the sand texture across the entire east-facing rock wall.
            float right=south?DesertCliff.SouthToe(worldX+1):
                worldX+1==DesertCliff.WestLipX?left:DesertCliff.NorthToe(worldX+1);
            float Z(float end,int row)=>south?DesertCliff.SouthHeight(end,row):
                Math.Clamp(end-row,0,DesertCliff.FossilRise);
            for(int v=y;v<Math.Min(y+16,h);v++)
            {
                int row=v+area.Y;
                var cell=new BankCell(Z(left,row),Z(right,row),Z(right,row+1),Z(left,row+1));
                if(cell.Center<=0)continue;
                int i=v*w+u;
                elevation[i]=(short)MathF.Floor(cell.Center);
                if(south && row<DesertCliff.SouthCrest)
                {
                    crossGrades[i]=cell;
                    face[i]=15;
                }
                else if(cell.Center<DesertCliff.FossilRise)
                {
                    gradedCourses[i]=cell;
                    face[i]=16;
                }
            }
        }
    }
    void MesaCourse(int left,int top,MapWindow area)
    {
        for(int x=left;x<Math.Min(left+16,w);x++)
        for(int y=top;y<Math.Min(top+16,h);y++)
        {
            int worldX=x+area.X,worldY=y+area.Y;
            float rear=DesertCliff.MesaRear(worldX+.5f);
            if(worldY+.5f<rear)continue;
            float Z(int dx,int dy)=>DesertCliff.MesaHeight(worldX+dx,worldY+dy);
            var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
            if(cell.Center<=0)continue;
            int i=y*w+x;
            elevation[i]=(short)MathF.Floor(cell.Center);
            if(cell.A==cell.B && cell.A==cell.C && cell.C==cell.D)
            {
                // The rear riser is hidden at game yaw. The inspector
                // closes the height jump free of a stretched sand ramp.
                if(worldY-.5f<rear)face[i]=13;
                continue;
            }
            if(cell.Top>cell.Bottom)
            {
                gradedCourses[i]=cell;
                face[i]=16;
            }
            else
            {
                crossGrades[i]=cell;
                face[i]=15;
            }
        }
    }

}
