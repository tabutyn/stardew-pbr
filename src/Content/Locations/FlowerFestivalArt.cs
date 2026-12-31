namespace StardewPBR;

internal static class FlowerFestivalArt
{
    internal const string Merchant="Shop Festival_FlowerDance_Pierre";

    internal static bool Native(bool shop,int canopy,int counter)=>shop && canopy==12 && counter==140;
    internal static bool Model(Design design)=>design is Design.MapFlowerStall or Design.MapFlowerBanquet or
        Design.MapFlowerPicnic or Design.MapFlowerBarrel or Design.MapFlowerTub or Design.MapFlowerBunch;

    internal static bool Tile(Design model,int x,int y,int index)=>model switch
    {
        Design.MapFlowerStall=>y switch
        {
            0=>index==11+x || x is 0 or 3 && index==16,
            1 or 2 or 3 or 4=>index==11+32*y+x,
            _=>false
        },
        Design.MapFlowerBanquet=>y==0 && x==1?index==138:index==170+x+32*y,
        Design.MapFlowerPicnic=>y==0?index==8+x:index==40+x || x==1 && index is 2 or 3,
        Design.MapFlowerBarrel=>index==167+32*y,
        Design.MapFlowerTub=>index==702+x+32*y,
        Design.MapFlowerBunch=>index==106,
        _=>false
    };
}

internal sealed partial class Builder
{
    void MapFlowerStall()
    {
        Box(2,62,2,11,0,9);
        Box(3,61,2,10,9,22);
        Box(1,63,1,12,21,24);
        foreach(int x in new[]{3,57})
        {
            Box(x,x+4,3,7,0,52);
            Box(x,x+4,31,35,0,50);
        }
        Eaves(1,36,3,(0,51),(14,55),(50,55),(64,51));
    }

    void MapFlowerBanquet()
    {
        foreach(int x in new[]{6,69})
        foreach(int d in new[]{4,29})Box(x,x+4,d,d+4,0,14);
        Box(2,78,2,34,13,17);
        Box(1,79,1,35,16,21);
        Box(1,4,1,35,11,16);
        Box(76,79,1,35,11,16);
    }

    void MapFlowerPicnic()
    {
        Turn(24,9,8,7,12,(13,.92f),(16,1),(17,.93f));
        Turn(24,9,2.3f,2.3f,10,(0,1),(14,1));
        foreach(int x in new[]{2,37})
        {
            Box(x,x+9,3,12,6,9);
            Box(x,x+2,3,6,0,16);
            Box(x+7,x+9,3,6,0,16);
            Box(x,x+2,10,12,0,7);
            Box(x+7,x+9,10,12,0,7);
            Box(x,x+9,3,5,12,15);
        }
    }

    void MapFlowerPlant(Design shape)
    {
        bool small=shape!=Design.MapFlowerTub;
        int center=small?8:16,depth=small?6:10;
        if(shape!=Design.MapFlowerBunch)
            Turn(center,depth,center-1,depth-1,14,(0,.75f),(3,.89f),(8,1),(10,.92f));
        int root=shape==Design.MapFlowerBunch?0:8;
        foreach(int sign in new[]{-1,1})
        {
            Turn(center+sign*(small?3:6),depth+sign,small?4:8,small?4:6,10,
                 (root,.72f),(root+4,1),(root+8,.48f));
        }
        if(!small)Turn(16,10,8,6,10,(root,.75f),(root+9,1),(root+19,.30f));
    }
}
