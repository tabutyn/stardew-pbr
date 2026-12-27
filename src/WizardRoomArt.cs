namespace StardewPBR;

internal static class WizardRoomArt
{
    internal readonly record struct Fixture(Design Model,int X,int Y,int Width,int Height,int[] Main,int[] Extra);

    internal static bool Model(Design design)=>design is >=Design.MapWizardRoomShelf and <=Design.MapWizardRoomFern;

    internal static bool Fern(uint ink)
    {
        int r=(byte)ink,g=(byte)(ink>>8),b=(byte)(ink>>16);
        return ink>>24!=0 && g>r && g>b;
    }

    internal static bool Native(bool basement,Func<int,int,int> wall,Func<int,int,int> front)=>
        basement
            ?wall(4,1)==1289 && wall(6,4)==1367 && wall(12,4)==1266 && front(12,2)==1202
            :wall(7,1)==579 && wall(2,20)==1242 && front(2,19)==1210 && front(11,9)==701;

    internal static readonly Fixture[] Tower=
    {
        new(Design.MapWizardRoomShelf,2,1,2,2,new[]{532,533,564,565},Array.Empty<int>()),
        new(Design.MapWizardRoomBottles,4,1,2,1,new[]{1423,1424},Array.Empty<int>()),
        new(Design.MapWizardRoomShelf,2,3,2,2,new[]{579,580,643,644,833},new[]{23}),
        new(Design.MapWizardRoomShelf,5,2,2,3,new[]{579,580,611,612,643,644,707},Array.Empty<int>()),
        new(Design.MapWizardRoomShelf,7,1,5,4,new[]{579,580,611,612,640,643,644,672,673,704,770,833},new[]{55,87}),
        new(Design.MapWizardRoomRack,1,2,1,6,new[]{431,433,674,736,768,800,834,864},Array.Empty<int>()),
        new(Design.MapWizardRoomRack,12,2,1,6,new[]{334,675,736,768,800,832,864},Array.Empty<int>()),
        new(Design.MapWizardRoomCauldron,2,19,3,3,new[]{1210,1211,1212,1213,1242,1243,1244,1245,1274,1275,1276,1277},Array.Empty<int>()),
        new(Design.MapWizardRoomHearth,10,8,2,5,new[]{668,669,700,701,732,733,764,765,796,797},Array.Empty<int>()),
        new(Design.MapWizardRoomTable,9,20,3,3,new[]{472,473,474,503,504,505,506,536,537,538,651,1178},Array.Empty<int>()),
        new(Design.MapWizardRoomChair,10,19,1,2,new[]{489,521},Array.Empty<int>()),
        new(Design.MapWizardRoomStool,10,5,1,1,new[]{1179},Array.Empty<int>()),
        new(Design.MapWizardRoomStool,5,21,1,1,new[]{1179},Array.Empty<int>()),
        new(Design.MapWizardRoomLogs,9,12,1,1,new[]{896},Array.Empty<int>()),
        new(Design.MapWizardRoomLogs,12,13,1,1,new[]{897},Array.Empty<int>()),
        new(Design.MapWizardRoomPedestal,2,12,1,2,new[]{2142,2174},Array.Empty<int>()),
        new(Design.MapWizardRoomRune,9,16,3,3,new[]{1175,1176,1177,1207,1208,1209,1239,1240,1241},Array.Empty<int>())
    };

    internal static readonly Fixture[] Basement=
    {
        new(Design.MapWizardRoomLadder,4,1,1,3,new[]{1289,1321,1353},Array.Empty<int>()),
        new(Design.MapWizardRoomLamp,3,1,1,1,new[]{1269},Array.Empty<int>()),
        new(Design.MapWizardRoomBarrel,6,3,1,2,new[]{1335,1367},Array.Empty<int>()),
        new(Design.MapWizardRoomBarrel,7,3,1,2,new[]{1335,1367},Array.Empty<int>()),
        new(Design.MapWizardRoomPlanks,8,4,2,1,new[]{1796,1797},Array.Empty<int>()),
        new(Design.MapWizardRoomShrine,11,2,3,3,new[]{1201,1202,1203,1233,1234,1235,1265,1266,1267},Array.Empty<int>()),
        new(Design.MapWizardRoomPlanter,16,3,2,2,Array.Empty<int>(),new[]{18,19,50,51})
    };
}
