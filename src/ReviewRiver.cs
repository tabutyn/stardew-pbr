namespace StardewPBR;

// Straight shoreline courses from the Riverland farm's outdoor atlas.
internal static class ReviewRiver
{
    internal const int WaterLevel=-16;
    internal const int Left=3;
    internal const int NorthFace=184;
    internal const int AtlasColumns=25;
    internal const int ArtSize=16;

    internal readonly record struct Tile(int Back,int Bank,int Wave=-1);

    internal static bool Wet(int x,int y,int width,int top,int bottom)=>
        x>=Left && x<width-Left && y>=top && y<bottom;

    internal static Tile Art(int x,int y,int width,int top,int bottom)
    {
        bool west=x==Left,east=x==width-Left-1;
        if(!Wet(x,y,width,top,bottom))
        {
            // Riverland's dry dirt carries the sand color up to the lip.
            bool approach=x>=Left-1 && x<=width-Left &&
                (y==top-1 || y==bottom);
            return new(approach?587:175,-1);
        }
        if(y==top)
        {
            if(west)return new(1243,183,1182);
            if(east)return new(1245,185,1184);
            return x%4<2?new(1244,NorthFace,1183):new(1244,211,1210);
        }
        if(y==bottom-1)return new(1246,west?212:east?213:259);
        if(west)return new(1246,233,1232);
        if(east)return new(1246,235,1290);
        return new(1246,-1);
    }

    // Count the horizontal sand rows from the top of the authored tile.
    // The alternate frames change the water foam underneath this edge.
    static readonly byte[] westCap={16,16,15,14,12,11,10,9,8,7,6,5,4,4,3,3};
    internal static bool NorthBank(int tile)=>tile is 183 or NorthFace or 185 or 211;
    internal static int CapRows(int tile,int column)=>tile switch
    {
        183=>westCap[column],
        185=>westCap[ArtSize-1-column],
        NorthFace or 211=>3,
        _=>0
    };
    internal static bool NorthCap(int tile,int x,int y)=>y%ArtSize<CapRows(tile,x%ArtSize);

    // The south lip sits in front of water in the art view, but the
    // opaque sand is dry ground and must occlude reflections.
    internal static bool NearLip(int bank)=>bank is 212 or 213 or 259;
}
