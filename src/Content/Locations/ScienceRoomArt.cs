namespace StardewPBR;

internal static class ScienceRoomArt
{
    internal readonly record struct Site(Design Model,int X,int Y,int Width,int Height,int[] Native,int[] Extra);
    internal static readonly Site[] Sites=
    {
        new(Design.MapScienceWalls,1,0,10,4,
            new[]{1,2,3,41,43,79,80,81,111,112,113,256,288,826,992,2121},new[]{540,541,572,573,1158,1161,1190,1193}),
        new(Design.MapScienceWalls,13,0,11,4,
            new[]{1,2,3,41,43,73,74,75,105,106,107,176,181,207,213,256,288,2121},new[]{380,412,1084,1116}),
        new(Design.MapScienceWalls,26,4,6,4,
            new[]{1,2,11,41,73,74,105,106,256,288,1344,2121},new[]{244,499,531}),
        new(Design.MapScienceWalls,8,8,5,4,
            new[]{2,54,55,74,86,87,106,118,119,193,194,1115,1116,1147,1148,2121},Array.Empty<int>()),
        new(Design.MapScienceWalls,14,8,12,4,
            new[]{2,54,55,74,86,87,106,118,119,175,177,182,193,194,209,213,215,246,756,2121},Array.Empty<int>()),
        new(Design.MapScienceWalls,1,13,9,5,
            new[]{1,2,3,33,34,35,41,43,65,66,67,97,98,99,129,131,213,225,257,900,901,902,929,961,2121,2125,2126,2156,2157,2158},
            new[]{1144,1176}),
        new(Design.MapScienceWalls,16,13,8,3,
            new[]{1,2,3,41,43,256,288,1076,1077,2121},new[]{1181,1182,1183,1213,1214,1215}),
        new(Design.MapScienceBed,2,2,2,4,new[]{324,325,356,357,422,423,320,321},new[]{1191,1192}),
        new(Design.MapScienceBed,19,2,3,4,new[]{739,740,741,771,772,773,352,353,384,385,804,836,320,321,868},Array.Empty<int>()),
        new(Design.MapScienceShelf,16,2,2,3,new[]{579,580,611,612,643,644,834},Array.Empty<int>()),
        new(Design.MapScienceBench,8,3,2,3,new[]{677,678,709,710,875,876,553},new[]{283,286,315,318,347,350}),
        new(Design.MapScienceTall,6,1,2,4,new[]{154,186,218},new[]{1157,1189,1132,1163,1195}),
        new(Design.MapScienceTall,27,6,3,3,new[]{569,570,600,601,602,632,633,634},Array.Empty<int>()),
        new(Design.MapScienceTall,30,8,1,3,new[]{399,1030,1072,1104},Array.Empty<int>()),
        new(Design.MapScienceTable,27,11,3,3,new[]{393,394,395,425,426,427,457,458,459},Array.Empty<int>()),
        new(Design.MapScienceCounter,6,18,4,2,new[]{917,918,919,949,951,480,886},Array.Empty<int>()),
        new(Design.MapScienceShelf,10,17,2,3,Array.Empty<int>(),new[]{16,17,48,49,80,81}),
        new(Design.MapScienceShelf,14,17,2,3,new[]{154,155,186,187,218,219},new[]{262,263,294,295}),
        new(Design.MapScienceLab,16,16,6,2,new[]{972,973,1003,1004,1005,1006,1044,1045},Array.Empty<int>()),
        new(Design.MapScienceLabSide,23,16,1,6,new[]{975,1004,1038,1039,1046,707},new[]{464}),
        new(Design.MapScienceBench,16,23,4,1,new[]{1003,1004,1044,1045,1046},new[]{23})
    };

    internal static bool Native(Func<int,int,int> walls,Func<int,int,int> front,Func<int,int,int> secondary)=>
        walls(6,19)==949 && front(7,18)==918 && walls(18,17)==1005 && walls(23,18)==975 &&
        walls(28,8)==632 && walls(20,3)==772 && secondary(18,14)==1181;

    // Native window and framed art can be layered after the wallpaper.
    // Keep the wall footprint out of the rotated floor underneath them.
    internal static void KeepBackdrop(bool[] matte,int width,int height,int originX,int originY)
    {
        foreach(var wall in Sites)
        {
            if(wall.Model!=Design.MapScienceWalls)continue;
            int left=Math.Max(0,wall.X*16-originX);
            int right=Math.Min(width,(wall.X+wall.Width)*16-originX);
            if(right<=left)continue;
            int top=Math.Max(0,wall.Y*16-originY);
            int bottom=Math.Min(height,(wall.Y+3)*16-originY);
            for(int y=top;y<bottom;y++)Array.Fill(matte,true,y*width+left,right-left);
        }
    }

    // The shop's compound counter tile includes exactly the exposed
    // crimson cushion of the stool behind it. Keep the actual draw color
    // and give its contact back to the same stool used for the shadows.
    internal static void SeatCounterPaint(int[] owners,int width,int height,
        int counter,Cutout counterPaint,int seat,Cutout seatPaint)
    {
        int left=Math.Max(0,seatPaint.Left),right=Math.Min(width,seatPaint.Left+seatPaint.Width);
        int top=Math.Max(0,seatPaint.Y-16),bottom=Math.Min(height,seatPaint.Y-10);
        for(int y=top;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            int i=y*width+x;
            uint ink=seatPaint.Pixel(x,y);
            if(owners[i]==counter && ink>>24==255 && counterPaint.Pixel(x,y)==ink)
                owners[i]=seat;
        }
    }

    internal static bool FlatExtra(int index)=>index is 201 or 202 or 233 or 234 or 265 or 266 or
        656 or 657 or 1122 or 1123 or >=1063 and <=1067 or >=1095 and <=1099 or >=1127 and <=1131;

    internal static bool Model(Design model)=>model is Design.MapScienceWalls or Design.MapScienceCounter or
        Design.MapScienceLab or Design.MapScienceLabSide or Design.MapScienceBench or Design.MapScienceBed or
        Design.MapScienceShelf or Design.MapScienceTall or Design.MapScienceTable or Design.MapScienceSeat;
}

internal sealed partial class Builder
{
    void MapScienceWall()
    {
        Box(0,100,0,5,0,43);
    }

    void MapScienceCounter(Design shape)
    {
        float width=shape switch{Design.MapScienceCounter=>64,Design.MapScienceLab=>96,Design.MapScienceLabSide=>16,_=>64};
        float depth=shape switch{Design.MapScienceLabSide=>63,Design.MapScienceBench=>14,_=>23};
        float height=shape==Design.MapScienceBench?15:19;
        Box(2,width-2,1,depth-1,0,4);
        Box(2,width-2,2,depth-2,4,height-4);
        Box(1,width-1,1,depth, height-4,height);
        if(shape!=Design.MapScienceLab)return;
        Turn(24,10,3,3,8,(19,.92f),(22,1),(27,.28f));
        Box(47,63,8,19,19,23);
        Box(50,59,10,17,23,26);
    }

    void MapScienceBed()
    {
        foreach(int x in new[]{2,26})
        {
            Box(x,x+4,1,6,0,8);
            Box(x,x+4,25,29,0,8);
        }
        Box(2,30,1,29,7,12);
        Box(3,29,2,28,12,17);
        Box(2,30,27,30,7,28);
        Box(1,31,0,4,5,20);
        Box(6,26,20,26,16,20);
    }

    void MapScienceStore(bool solid)
    {
        Box(1,31,2,15,0,4);
        Box(1,4,2,15,4,39);
        Box(28,31,2,15,4,39);
        Box(3,29,12,15,4,39);
        if(solid)Box(4,28,3,13,4,37);
        foreach(int z in new[]{12,23,36})
            Box(1,31,1,15,z,z+3);
    }

    void MapScienceTable()
    {
        foreach(int x in new[]{5,40})
        foreach(int d in new[]{4,28})Box(x,x+3,d,d+3,0,14);
        Box(2,46,1,33,13,17);
        Box(1,47,0,34,16,20);
    }
}
