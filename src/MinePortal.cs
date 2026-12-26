namespace StardewPBR;

internal static class MinePortal
{
    internal const int Left=53*16,Top=50,Width=48,Height=43;

    // The six facade tiles and the three lintel tiles share one atlas
    // offset. Match the location, world cell and source together.
    internal static bool Tile(string location,string asset,int x,int y,int u,int v)
    {
        int col=x-53,row=y-3;
        return location=="Mountain" && asset.StartsWith("maps/",StringComparison.Ordinal) &&
            asset.EndsWith("_outdoorstilesheet",StringComparison.Ordinal) &&
            (uint)col<3 && (uint)row<3 && u==(8+col)*16 && v==(19+row)*16;
    }

    internal static bool Ink(int x,int y,int r,int g,int b)
    {
        if((uint)x>=Width || (uint)y>=Height)return false;
        // Timber is painted within the rock atlas tile. Dark cave and
        // dirt pixels in the opening remain part of the floor and wall.
        bool timber=r>=45 && (b>=g && r>=b+10 || g>=40 && r>=g+26);
        if(y<7)return x is >=1 and <=47 && timber;
        if(x is >=11 and <=15 or >=32 and <=36)return timber;
        if(y<15 && (x is >=3 and <=12 or >=16 and <=24 or >=25 and <=32 or >=36 and <=45))
            if(timber && (b>=g || r>=105))return true;
        return x is >=38 and <=46 && y is >=8 and <=29 &&
            (timber || r>=28 && g>=24 && Math.Abs(r-g)<20 && b>=g-12);
    }
}

internal sealed partial class Builder
{
    void MapMinePortal()
    {
        Roof(0,3,36.2f,(1,38.5f),(4,40),(45,40),(47.5f,38.5f));
        Box(11,16,.8f,4,0,37);Box(32,37,.8f,4,0,37);
        Eaves(.7f,3.3f,2.8f,(4,36),(12,28));
        Eaves(1,3,3,(15,29),(24,37));
        Eaves(1,3,3,(24,37),(33,29));
        Eaves(.5f,3,2.6f,(36,29),(45,36));
        Box(42.5f,44,1,3,24,36);
        Turn(42.5f,2.5f,4.7f,2.5f,12,(11.5f,.62f),(14,1),(16,1),(17.5f,.7f));
        Turn(42.5f,2.5f,4,2,12,(16,1),(21,.65f),(23,1),(25,.64f));
    }
}
