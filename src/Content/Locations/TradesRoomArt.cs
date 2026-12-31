namespace StardewPBR;

internal static class TradesRoomArt
{
    internal readonly record struct Site(Design Model,int X,int Y,int Width,int Height,int[] Native,int[] Extra);

    internal static readonly Site[] Smith=
    {
        new(Design.MapTradeWall,1,0,11,4,
            new[]{1,3,10,41,43,79,80,81,111,112,113,214,256,288,932,1344},new[]{238,239,270,271,444,476,540,541,572,573}),
        new(Design.MapTradeWall,5,7,4,4,
            new[]{10,80,112,154,186,193,218,219,962,963,964,996},Array.Empty<int>()),
        new(Design.MapTradeWall,11,7,3,5,
            new[]{2,3,43,81,113,145,155,1591,1623},Array.Empty<int>()),
        new(Design.MapTradeForge,8,7,4,6,
            new[]{668,669,700,701,903,904,905,906,935,938,967,968,969,970,1000,1001},Array.Empty<int>()),
        new(Design.MapTradeAnvil,12,12,2,2,new[]{933,934,965,966},Array.Empty<int>()),
        new(Design.MapTradeCounter,2,12,3,3,new[]{489,829,893,918,919,480,950},new[]{1047}),
        new(Design.MapTradeCupboard,2,3,2,2,new[]{482,483,512,514,515},Array.Empty<int>()),
        new(Design.MapTradeCupboard,5,3,2,2,new[]{613,614,645,646},Array.Empty<int>()),
        new(Design.MapTradeBed,9,2,2,4,new[]{324,325,356,357,358,359,390,391,320,321},Array.Empty<int>()),
        new(Design.MapTradeTable,9,15,3,3,new[]{472,473,474,504,505,506,536,537,538,366,490},Array.Empty<int>()),
        new(Design.MapTradeCupboard,13,15,1,2,new[]{649},new[]{529,561})
    };
    internal static readonly Site[] Fish=
    {
        new(Design.MapTradeWall,1,0,10,4,
            new[]{1,2,3,10,41,43,79,80,111,112,1256,1255,1224,1257,1206,1129,1130,2121},new[]{1081,1113,1227,1259,291,323}),
        new(Design.MapTradeWall,3,1,3,3,new[]{186,187,218,219},new[]{10,11,12,42,74,1295}),
        new(Design.MapTradeCounter,3,4,5,2,
            new[]{973,974,1005,1287,1288,1290},Array.Empty<int>()),
        new(Design.MapTradeTank,4,4,2,2,new[]{1317,1318,1349,1350},Array.Empty<int>()),
        new(Design.MapTradeLeftRack,3,6,1,2,new[]{1319,1351},Array.Empty<int>()),
        new(Design.MapTradeRightRack,7,6,1,2,new[]{1320,1352},Array.Empty<int>()),
        new(Design.MapTradeTable,7,3,3,2,new[]{480,1223,608,907,908,939,940,1004},Array.Empty<int>()),
        new(Design.MapTradeRodRack,10,2,1,3,Array.Empty<int>(),new[]{1218,1250,1282}),
        new(Design.MapTradeCupboard,1,6,1,3,new[]{360,392},new[]{336,368})
    };

    internal static bool MatchesSite(Site[] sites,Sprite sprite,MapWindow area)=>Array.Exists(sites,
        site=>site.Model==sprite.Design && site.X*16==sprite.X+area.X && site.Y*16==sprite.Y+area.Y &&
            site.Width*16==sprite.Width && site.Height*16==sprite.Height);

    internal static bool Native(bool fish,Func<int,int,int> walls,Func<int,int,int> front,
        Func<int,int,int> secondary)=>fish?
        walls(4,5)==1349 && walls(7,7)==1352 && front(7,2)==1129 && secondary(10,3)==1250:
        walls(8,9)==903 && walls(11,9)==906 && walls(12,13)==965 && front(9,7)==668;

    internal static bool ForgeFlame(int col,int row,int index)=>row==3 &&
        (col==1 && index is 1864 or 1866 or 1868 || col==2 && index is 1865 or 1867 or 1869);

    internal static bool Model(Design shape)=>shape is Design.MapTradeWall or Design.MapTradeForge or
        Design.MapTradeAnvil or Design.MapTradeCounter or Design.MapTradeCupboard or Design.MapTradeBed or
        Design.MapTradeTable or Design.MapTradeTank or Design.MapTradeRodRack or Design.MapTradeLeftRack or Design.MapTradeRightRack;

    internal static void KeepBackdrop(bool[] matte,int width,int height,int originX,int originY,bool fish)
    {
        foreach(var site in fish?Fish:Smith)
        {
            if(site.Model!=Design.MapTradeWall)continue;
            int left=Math.Max(0,site.X*16-originX),right=Math.Min(width,(site.X+site.Width)*16-originX);
            int top=Math.Max(0,site.Y*16-originY),bottom=Math.Min(height,(site.Y+3)*16-originY);
            if(right>left)
                for(int y=top;y<bottom;y++)Array.Fill(matte,true,y*width+left,right-left);
        }
    }
}

internal sealed partial class Builder
{
    void MapTradeFurnace()
    {
        Box(1,63,1,27,0,5);
        Box(1,14,2,27,5,43);
        Box(50,63,2,27,5,43);
        Box(14,50,22,27,5,41);
        Box(1,63,2,27,36,45);
        Box(22,42,14,25,45,75);
        Box(20,44,12,27,73,78);
    }

    void MapTradeAnvil()
    {
        Box(5,27,3,13,0,4);
        Box(10,23,5,12,4,12);
        Box(6,26,3,13,12,17);
        Roof(4,12,13,(1,14),(8,17),(24,17),(31,14));
    }

    void MapTradeCounter()
    {
        Box(2,78,1,22,0,4);
        Box(3,77,2,21,4,16);
        Box(1,79,1,23,16,21);
    }

    void MapTradeBed()
    {
        foreach(int x in new[]{2,26})
        {
            Box(x,x+4,1,6,0,8);
            Box(x,x+4,25,29,0,8);
        }
        Box(2,30,1,29,7,13);
        Box(3,29,2,28,13,17);
        Box(2,30,27,30,10,21);
        Box(1,31,0,4,7,25);
        Box(6,26,20,26,16,20);
    }

    void MapTradeDisplay(Design shape)
    {
        if(shape is Design.MapTradeLeftRack or Design.MapTradeRightRack)
        {
            int lip=shape==Design.MapTradeLeftRack?1:12;
            Box(lip,lip+3,1,28,0,17);
            Box(1,15,2,26,1,5);
            Box(1,15,1,27,8,11);
            Box(1,15,1,28,15,19);
            return;
        }
        if(shape==Design.MapTradeTank)
        {
            Box(1,31,1,14,0,5);
            Box(1,31,1,14,14,16);
            Box(1,4,1,14,5,14);
            Box(28,31,1,14,5,14);
            Box(4,28,11,14,5,14);
            return;
        }
        if(shape==Design.MapTradeRodRack)
        {
            Box(1,15,1,10,0,4);
            Box(2,14,6,10,4,12);
            foreach(int x in new[]{3,8,12})Box(x,x+1,6,8,8,39);
            return;
        }
        Box(1,31,1,16,0,4);
        Box(2,30,2,16,4,32);
        Box(1,31,1,17,30,34);
    }
}
