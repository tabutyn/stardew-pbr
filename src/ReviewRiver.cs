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

    // The south lip sits in front of water in the art view, but the
    // opaque sand is dry ground and must occlude reflections.
    internal static bool NearLip(int bank)=>bank is 212 or 213 or 259;
}
