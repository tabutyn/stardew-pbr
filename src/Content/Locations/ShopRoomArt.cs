namespace StardewPBR;

internal static class ShopRoomArt
{
    internal const int Columns=32;
    internal readonly record struct Site(Design Shape,int X,int Y,int W,int H);
    internal static readonly Site[] GeneralStore=
    {
        new(Design.MapShopRear,1,0,15,4),
        new(Design.MapShopRear,18,0,11,4),
        new(Design.MapShopRear,31,0,10,4),
        new(Design.MapShopRear,11,8,2,4),
        new(Design.MapShopRear,14,8,6,4),
        new(Design.MapShopRear,21,9,10,4),
        new(Design.MapShopRear,1,13,13,4),
        new(Design.MapShopRear,15,13,2,4),
        new(Design.MapShopRear,17,24,5,4),
        new(Design.MapShopShrine,36,15,3,3),
        new(Design.MapShopCheckout,3,17,6,2),
        new(Design.MapShopShelf,10,17,6,3),
        new(Design.MapShopShelf,10,20,6,3),
        new(Design.MapShopGondola,10,23,2,7),
        new(Design.MapShopGondola,14,23,2,7),
        new(Design.MapShopProduce,3,20,2,3),
        new(Design.MapShopProduceStand,1,19,1,5)
    };
    internal static readonly Site[] Clinic=
    {
        new(Design.MapClinicRear,1,0,5,4),
        new(Design.MapClinicRear,13,0,9,4),
        new(Design.MapClinicRear,1,10,4,4),
        new(Design.MapClinicRear,6,10,3,4),
        new(Design.MapClinicRear,10,10,6,4),
        new(Design.MapClinicDesk,1,15,8,2),
        new(Design.MapClinicBed,14,3,2,3),
        new(Design.MapClinicBed,20,3,2,3),
        new(Design.MapClinicBed,18,11,2,3),
        new(Design.MapClinicCurtainSide,17,4,1,4),
        new(Design.MapClinicCurtain,18,5,2,3),
        new(Design.MapClinicCurtain,21,5,2,3),
        new(Design.MapClinicCurtain,18,8,4,3),
        new(Design.MapClinicCabinet,4,2,1,3),
        new(Design.MapClinicLab,1,3,2,2),
        new(Design.MapClinicLab,2,13,2,2),
        new(Design.MapClinicLab,20,13,2,2)
    };

    internal static bool StoreNative(Func<int,int,int> wall,Func<int,int,int> front)=>
        wall(4,18)==1012 && wall(10,19)==1018 && wall(15,22)==1023 &&
        wall(10,29)==2022 && front(3,17)==979 && front(14,23)==1862;

    internal static bool ClinicNative(Func<int,int,int> wall,Func<int,int,int> front)=>
        wall(14,3)==1035 && wall(21,5)==1100 && wall(18,13)==1099 &&
        wall(3,16)==1005 && wall(19,10)==1198 && front(19,8)==1134;

    internal static bool Rear(Design model)=>model is Design.MapShopRear or Design.MapClinicRear;

    internal static bool Model(Design model)=>Rear(model) || model is
        Design.MapShopCheckout or Design.MapShopShelf or Design.MapShopGondola or Design.MapShopProduce or
        Design.MapShopProduceStand or Design.MapShopShrine or Design.MapClinicDesk or Design.MapClinicBed or Design.MapClinicCurtain or
        Design.MapClinicCurtainSide or Design.MapClinicCabinet or Design.MapClinicLab or Design.MapClinicSeat;

    internal static bool Fixture(Design model)=>model is Design.MapShopCheckout or Design.MapShopShelf or
        Design.MapShopGondola or Design.MapShopProduce or Design.MapShopProduceStand or Design.MapShopShrine;

    internal static bool ClinicFixture(Design model)=>model is Design.MapClinicBed or Design.MapClinicCurtain or
        Design.MapClinicCurtainSide or Design.MapClinicCabinet or Design.MapClinicLab or Design.MapClinicSeat or Design.MapClinicDesk;

    // SeedShop draws the upgrade display after the native checkout tiles.
    internal static bool CheckoutPack(int x,int y,int u,int v)=>
        x==114 && y==272 && u is 255 or 267 && v==1436;

    internal static bool CheckoutLabel(int x,int y,int u,int v)=>
        x==113 && y==296 && u==258 && v==1449;

    internal static int CheckoutState(int capacity)=>capacity<24?1:capacity<36?2:3;

    internal static bool Secondary(string sheet)=>
        sheet.Replace((char)92,'/').Equals("Maps/townInterior_2",StringComparison.OrdinalIgnoreCase);

    internal static bool Tile(Design model,int tile,bool secondary)
    {
        if(secondary)return model switch
        {
            Design.MapShopRear=>tile is 6 or 13 or 38 or 43 or 44 or 45 or 70 or 727,
            Design.MapClinicCabinet=>tile is 743 or 775 or 807,
            Design.MapClinicRear=>tile is >=824 and <=831 or >=856 and <=860 or 888 or 892 or 926 or 927,
            _=>false
        };
        return model switch
        {
            Design.MapShopRear=>tile is >=1 and <=3 or 7 or 12 or 13 or 38 or 39 or 40 or 41 or 43 or 44 or
                45 or 46 or 54 or 55 or 71 or 72 or >=73 and <=81 or 86 or 87 or >=102 and <=113 or
                118 or 119 or 120 or 137 or 139 or 152 or 153 or 175 or 176 or 177 or 178 or 179 or 182 or
                184 or 185 or 193 or 194 or 207 or 209 or 210 or 211 or 213 or 215 or 225 or 241 or 242 or
                245 or 246 or 254 or 256 or 273 or 274 or 279 or 286 or 288 or 309 or 318 or 402 or 488 or 551 or
                577 or 578 or 609 or 610 or 920 or 924 or 952 or 984 or 1344 or 2121,
            Design.MapClinicRear=>tile is 11 or 42 or 207 or 256 or 288 or 707 or 708 or 734 or 735 or
                766 or 767 or 774 or 806 or 838 or 872 or 873,
            Design.MapShopCheckout=>tile is >=979 and <=983 or >=1011 and <=1016 or 334,
            Design.MapShopShelf=>tile is >=954 and <=959 or >=986 and <=991 or >=1018 and <=1023,
            Design.MapShopGondola=>tile is 1862 or 1863 or 1894 or 1895 or 1896 or 1898 or 1899 or
                1926 or 1927 or 1928 or 1930 or 1931 or 1958 or 1959 or 1961 or 1962 or 1963 or
                >=1990 and <=1993 or >=2022 and <=2025,
            Design.MapShopProduce=>tile is 858 or 859 or 890 or 891 or 922 or 923,
            Design.MapShopProduceStand=>tile is 889 or 921 or 953 or 985 or 1017 or 1335,
            Design.MapShopShrine=>tile is >=752 and <=754 or >=784 and <=786 or >=816 and <=818,
            Design.MapClinicDesk=>tile is 972 or 973 or 1003 or 1005 or 1006 or 971,
            Design.MapClinicBed=>tile is 1035 or 1036 or 1067 or 1068 or 1099 or 1100,
            Design.MapClinicCurtain=>tile is >=1132 and <=1135 or >=1165 and <=1167 or >=1197 and <=1199,
            Design.MapClinicCurtainSide=>tile is 1101 or 1133 or 1165 or 1197,
            Design.MapClinicLab=>tile is 432 or 675 or 707 or 833 or 875 or 876 or 907 or 908 or 939 or 940 or 1007,
            Design.MapClinicSeat=>tile is 842 or 843 or 874 or 810 or 811 or 812,
            _=>false
        };
    }
}

internal sealed partial class Builder
{
    void MapShopBackWall()
    {
        Box(0,128,1,6,0,46);
    }

    void MapShopCounter(bool clinic)
    {
        Box(2,126,3,20,0,4);
        Box(2,126,3,19,4,16);
        Box(0,128,0,22,16,20);
        if(!clinic)return;
        Box(13,22,9,18,20,23);
        Box(11,25,13,20,22,32);
    }

    void MapShopShelf(bool produceStand)
    {
        float width=produceStand?16:96,depth=produceStand?54:17;
        Box(1,width-1,depth-4,depth,0,36);
        Box(0,3,2,depth,0,34);
        Box(width-3,width,2,depth,0,34);
        Box(1,width-1,1,depth,0,5);
        Box(1,width-1,1,depth,13,16);
        Box(1,width-1,2,depth,24,27);
        Box(0,width,1,depth,34,37);
    }

    void MapShopGondola()
    {
        Box(12,20,4,82,0,25);
        Box(3,29,3,13,0,5);
        Box(3,29,71,83,0,5);
        Box(1,31,1,85,4,8);
        Box(2,30,2,84,14,17);
        Box(3,29,3,83,22,25);
        Box(11,21,0,86,25,31);
    }

    void MapShopProduce()
    {
        Box(1,31,2,24,0,4);
        Box(2,6,3,23,4,15);
        Box(26,30,3,23,4,15);
        Box(2,30,2,5,4,11);
        Box(2,30,20,24,4,19);
        Quad(P(5,5,8),P(27,5,8),P(27,21,16),P(5,21,16),System.Numerics.Vector3.UnitZ);
    }

    void MapShopShrine()
    {
        Box(0,48,1,25,0,4);
        Box(4,44,3,24,4,10);
        Box(7,41,6,23,10,24);
        Box(4,44,5,24,24,28);
        Box(18,30,10,21,28,35);
        Turn(9,11,4,4,10,(28,.90f),(35,.82f),(39,.38f));
        Turn(39,11,4,4,10,(28,.90f),(35,.82f),(39,.38f));
    }

    void MapClinicBed()
    {
        foreach(int x in new[]{2,26})
        {
            Box(x,x+4,2,7,0,8);
            Box(x,x+4,26,31,0,8);
        }
        Box(2,30,2,31,7,12);
        Box(3,29,3,30,12,17);
        Box(2,30,28,32,7,27);
        Box(1,31,0,3,8,19);
        Box(7,25,20,28,16,20);
    }

    void MapClinicCurtain(bool side)
    {
        if(side)
        {
            Box(5,7,2,36,8,29);
            Box(3,9,1,6,0,32);
            Box(3,9,32,37,0,32);
            Box(1,11,0,8,0,4);
            Box(1,11,30,39,0,4);
            return;
        }
        Box(2,62,9,11,8,37);
        foreach(int x in new[]{2,58})
        {
            Box(x,x+4,8,12,0,39);
            Box(x,x+4,1,19,0,4);
        }
    }

    void MapClinicSeat()
    {
        MapGuildStool();
        Box(3,13,10,13,8,18);
    }

    void MapClinicStorage(bool cabinet)
    {
        if(cabinet)
        {
            Box(1,15,2,13,0,7);
            Box(2,14,3,13,7,30);
            Box(1,15,1,14,30,33);
            return;
        }
        Box(1,31,2,20,0,4);
        Box(2,30,2,18,4,16);
        Box(0,32,0,20,16,19);
    }
}
