namespace StardewPBR;

internal static class TunnelArt
{
    internal const int Columns=25,NorthFoot=7*16,SouthTop=12*16,SouthFoot=15*16;
    internal const byte North=1,South=2;

    internal static bool Sheet(string name)=>name.Replace((char)92,'/').EndsWith("_outdoorstilesheet",
        StringComparison.OrdinalIgnoreCase);

    internal static bool NativeBusStop(Func<int,int,int> back,Func<int,int,int> wall)=>
        back(18,7)==1054 && back(18,8)==1056 && back(18,10)==1053 && back(55,9)==1054 && wall(10,5)==546;

    internal static bool NativeTunnel(Func<int,int,int> back,Func<int,int,int> wall,Func<int,int,int> front)=>
        back(13,7)==1680 && back(24,8)==1054 && wall(0,0)==1681 &&
        wall(39,6)==1705 && front(25,12)==1681 && front(10,4)==1655;

    internal static bool BusRoad(int row,int tile)=>row is >=6 and <=10 &&
        tile is 1027 or 1028 or 1030 or 1031 or 1053 or 1054 or 1056 or 1078;

    internal static bool Road(int row,int tile)=>row is >=7 and <=11 &&
        tile is 1680 or 1054 or 1056 or 1082 or 1628;

    internal static byte Wall(int row,int building,int front)=>
        row is >=0 and <=6 && building is 1681 or 1705 or 1706?North:
        row is >=12 and <=14 && (building==1681 || front==1681)?South:(byte)0;

    // Brick meets the back of the two-unit electrical housing. Keep
    // the foreground fixture and the exposed wall on separate planes.
    internal static float Height(byte side,float row)=>side==North?
        Math.Clamp(NorthFoot-2-row,0,65):Math.Clamp(SouthFoot-row,0,45);

    internal static bool Model(Design design)=>design is Design.MapTunnelLamp or Design.MapTunnelPanel or Design.MapTunnelOutlet;

    internal static bool Ink(Design design,int u,int v,int r,int g,int b,byte alpha)
    {
        if(alpha<200)return false;
        int x=u&15,y=v&15;
        return design switch
        {
            Design.MapTunnelPanel => x is >=2 and <=14 && y is >=1 and <=14 &&
                (r,g,b) is not (50,38,23),
            Design.MapTunnelOutlet => v/16==1682/Columns?y>=6:true,
            _=>true
        };
    }
}

internal sealed partial class Builder
{
    void MapTunnelLamp()
    {
        Box(3,13,2,5,32,43);
        Turn(8,3,4.8f,2.8f,10,(32,.65f),(34,.98f),(39,1),(41,.78f));
        Box(3,13,1,5,41,44);
    }

    void MapTunnelPanel()
    {
        Box(2,14,0,2,16,31);
        Box(3,13,0,1,17,30);
    }

    void MapTunnelOutlet()
    {
        Box(1,13,2,10,0,10);
        Box(1,14,1,11,8,12);
        Box(6,10,6,9,12,18);
    }
}
