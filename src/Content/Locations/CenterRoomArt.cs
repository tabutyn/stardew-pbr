using System.Numerics;

namespace StardewPBR;

internal static class CenterRoomArt
{
    internal const int Columns=32;
    internal enum Layout { Unrecognized, Ruins, Restored, Warehouse }
    internal readonly record struct Site(Design Model,int X,int Y,int W,int H);

    internal static readonly Site[] Common=
    {
        new(Design.MapCenterHearth,31,4,4,5),
        new(Design.MapCenterBoiler,62,10,2,4),
        new(Design.MapCenterPipe,60,11,2,4),
        new(Design.MapCenterFloorPipe,59,13,1,6),
        new(Design.MapCenterFloorPipe,65,15,2,5),
        new(Design.MapCenterRear,2,0,8,4),
        new(Design.MapCenterRear,13,0,6,4),
        new(Design.MapCenterRear,23,4,8,4),
        new(Design.MapCenterRear,35,4,9,4),
        new(Design.MapCenterRear,47,0,14,4),
        new(Design.MapCenterRear,60,9,6,4)
    };
    internal static readonly Site[] HallFurniture=
    {
        new(Design.MapCenterTank,38,7,6,3),
        new(Design.MapCenterVault,54,1,4,5),
        new(Design.MapCenterNotice,45,10,4,3)
    };

    internal static Layout Resolve(Func<int,int,int> walls,Func<int,int,int> front)
    {
        if(front(31,4)!=1398 || walls(34,8)!=1529 || walls(62,12) is not (1647 or 1809))
            return Layout.Unrecognized;
        if(front(38,7)==1651 && walls(54,5)==1632)return Layout.Restored;
        if(front(38,7)==1747 && walls(54,5)==1792)return Layout.Ruins;
        if(front(39,7)==2066 && walls(39,9)==2098 && walls(54,5)==2008 && walls(53,5)==2007)return Layout.Warehouse;
        return Layout.Unrecognized;
    }

    internal static bool Model(Design model)=>model is Design.MapCenterHearth or Design.MapCenterBoiler or
        Design.MapCenterPipe or Design.MapCenterFloorPipe or Design.MapCenterRear or Design.MapCenterTank or Design.MapCenterVault or
        Design.MapCenterNotice or Design.MapCenterCrate or Design.MapCenterPallet;

    internal static bool Tile(Design model,int tile,Layout layout)=>model switch
    {
        Design.MapCenterHearth=>tile is >=1398 and <=1401 or >=1430 and <=1433 or >=1462 and <=1465 or
            >=1494 and <=1497 or >=1526 and <=1529,
        Design.MapCenterBoiler=>layout==Layout.Restored?
            tile is 1583 or 1584 or 1615 or 1616 or 1647 or 1648 or 1679 or 1680:
            tile is 1745 or 1746 or 1777 or 1778 or 1809 or 1810 or 1841 or 1842,
        Design.MapCenterPipe=>tile is 1520 or 1521 or 1552 or 1553 or 1710 or 1519 or 1551 or 1712 or 1744,
        Design.MapCenterFloorPipe=>tile is 1518 or 1550 or 1522 or 1523 or 1582 or 1585 or 1587 or
            1614 or 1617 or 1618 or 1646 or 1649 or 1650 or 1678 or 1681 or 1682 or 1711 or
            1713 or 1714 or 1743,
        Design.MapCenterRear=>tile is 1 or 2 or 3 or 6 or 41 or 43 or 80 or 112 or 256 or 288 or
            826 or 1264 or 1344 or >=1402 and <=1407 or >=1425 and <=1429 or >=1434 and <=1439 or
            >=1466 and <=1471 or 1485 or >=1498 and <=1503 or 1517 or 1590 or 1591 or
            1622 or 1623 or 1823 or 1855,
        Design.MapCenterTank=>layout==Layout.Restored?
            tile is >=1651 and <=1656 or >=1683 and <=1688 or >=1715 and <=1720:
            tile is >=1747 and <=1752 or >=1779 and <=1784 or >=1811 and <=1816,
        Design.MapCenterVault=>tile is >=1504 and <=1507 or >=1536 and <=1539 || (layout==Layout.Restored?
            tile is >=1568 and <=1571 or >=1600 and <=1603 or >=1632 and <=1635:
            tile is >=1728 and <=1731 or >=1760 and <=1763 or >=1792 and <=1795),
        Design.MapCenterNotice=>layout==Layout.Restored?
            tile is >=1638 and <=1641 or >=1670 and <=1673 or >=1702 and <=1705:
            tile is >=1734 and <=1737 or >=1766 and <=1769 or >=1798 and <=1801,
        _=>false
    };

    internal static void KeepBackdrop(bool[] matte,int width,int height,int originX,int originY)
    {
        foreach(var site in Common)
        {
            if(site.Model!=Design.MapCenterRear)continue;
            int left=Math.Max(0,site.X*16-originX);
            int right=Math.Min(width,(site.X+site.W)*16-originX);
            if(right<=left)continue;
            int top=Math.Max(0,site.Y*16-originY);
            int bottom=Math.Min(height,(site.Y+3)*16-originY);
            for(int y=top;y<bottom;y++)Array.Fill(matte,true,y*width+left,right-left);
        }
    }

    internal static bool PipeBackdrop(uint ink)=>(ink&0xffffff) is
        0x393e4a or 0x444d5d or 0x566677 or 0x576684 or 0x6b7e8d or 0x658290;

    internal static uint Glaze(Cutout art,Sprite sprite,Vector3 local,Vector3 normal)
    {
        int x=Math.Clamp((int)local.X,8,81);
        int row=Math.Clamp((int)MathF.Floor(sprite.Height+local.Y-local.Z),0,sprite.Height-1);
        uint ink=normal.Y>.6f || normal.Z>.6f?art.Pixel(sprite.X+x,sprite.Y+row):0;
        bool clear=ink>>24==0;
        if(clear)ink=art.Pixel(sprite.X+6,sprite.Y+1);
        uint alpha=clear?35u:normal.Z>.6f?121u:158u;
        uint Channel(int shift)=>((ink>>shift&255)*alpha+127)/255;
        return alpha<<24 | Channel(16)<<16 | Channel(8)<<8 | Channel(0);
    }

    internal static bool Box(Design model)=>model is Design.MapCenterCrate or Design.MapCenterPallet;
    internal static bool CrateTop(int tile)=>tile is 1975 or 1976 or 2054 or 2055 or 2066 or 2067;
    internal static bool Paired(int a,int b)=>(a,b) is (1975,1976) or (2054,2055) or (2066,2067);
}

internal sealed partial class Builder
{
    void MapCenterRear()
    {
        Box(0,128,2,7,0,47);
    }

    void MapCenterHearth()
    {
        Box(0,64,0,27,0,5);
        Box(2,10,1,27,5,28);
        Box(54,62,1,27,5,28);
        Box(9,55,16,27,5,26);
        Box(0,64,1,27,24,36);
        Box(7,57,7,24,35,62);
        Box(1,63,3,26,62,68);
    }

    void MapCenterBoiler()
    {
        Box(6,11,5,18,0,7);
        Box(21,26,5,18,0,7);
        Turn(16,13,13,11.5f,16,(5,.74f),(10,.94f),(31,1),(38,.85f),(42,.60f));
        Box(9,23,0,6,14,29);
        Turn(17,14,3.4f,3.4f,12,(40,1),(49,1),(53,.88f));
        Box(14,25,14,20,51,57);
    }

    void MapCenterPipe()
    {
        Box(3,9,3,13,0,4);
        Turn(6,8,3,3,12,(4,1),(39,1),(43,.78f));
        Box(5,24,5,11,39,45);
        Turn(23,8,3,3,12,(42,1),(52,1),(54,.82f));
    }

    void MapCenterFloorPipe()
    {
        Box(4,12,4,76,6,12);
        Box(5,11,1,5,0,13);
        Box(5,11,75,80,0,16);
        Box(2,14,1,7,9,15);
        Box(2,14,73,80,10,16);
    }

    void MapCenterTank()
    {
        const int width=96,depth=28;
        Box(1,width-1,1,depth-1,0,5);
        Box(1,width-1,1,depth-1,27,30);
        foreach(int x in new[]{1,width-5})
        {
            Box(x,x+4,1,5,4,28);
            Box(x,x+4,depth-5,depth-1,4,28);
        }
        // The pane is painted into the original view. The frame, ledge
        // and corner posts are opaque but rays can pass through the glass.
        Box(5,width-5,depth-5,depth-1,5,9);
    }

    void MapCenterVault()
    {
        Box(1,63,1,25,0,7);
        Box(3,61,3,26,6,45);
        Box(0,64,0,26,45,50);
        Box(5,59,1,5,10,42);
        Box(50,60,0,3,14,18);
        Box(50,60,0,3,32,36);
    }

    void MapCenterNotice()
    {
        Box(0,64,2,6,5,36);
        Box(0,64,0,7,3,7);
        Box(0,64,0,7,35,39);
    }

    void MapCenterBox(bool pallet)
    {
        if(pallet)
        {
            Box(1,63,2,17,0,3);
            Box(1,63,2,17,3,17);
            Box(0,64,1,18,17,20);
            return;
        }
        Box(1,31,2,17,0,3);
        Box(1,31,2,16,3,19);
        Box(0,32,0,18,19,22);
    }
}
