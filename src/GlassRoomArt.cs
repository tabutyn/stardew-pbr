using System.Numerics;

namespace StardewPBR;

internal static class GlassRoomArt
{
    internal static bool Native(int width,int height,Func<int,int,int> wall,Func<int,int,int> front)=>
        width==20 && height==24 && wall(2,1)==1979 && wall(16,4)==1979 &&
        (wall(9,7) is 2009 or 2046) && (wall(10,7) is 1977 or 2047) && front(9,6)==2014 && front(18,4)==2077;

    internal static bool Basin(int index)=>index is 2014 or 2015 or 2009 or 1977 or 2046 or 2047;
    internal static bool Pane(int index)=>index is >=1978 and <=1981 or >=2010 and <=2013 or
        >=2042 and <=2045 or 2074 or 2077;
    internal static bool Frame(Design shape)=>shape is Design.MapGlassRear or Design.MapGlassLeft or Design.MapGlassRight;
    internal static bool Model(Design shape)=>Frame(shape) || shape is Design.MapGlassPlanter or Design.MapGlassShelf or Design.MapGlassHose;

    internal static bool Backdrop(int r,int g,int b)=>r<8 && g<8 && b<8;
    internal static bool Glazing(int r,int g,int b)=>g>=r+14 && b+8>=g;

    internal static uint Glaze(Cutout art,Sprite sprite,Vector3 local)
    {
        int x=Math.Clamp((int)local.X,0,sprite.Width-1);
        int y=Math.Clamp((int)MathF.Floor(sprite.Height+local.Y-local.Z),0,sprite.Height-1);
        uint ink=art.Pixel(sprite.X+x,sprite.Y+y);
        if(!Glazing((int)(ink&255),(int)(ink>>8&255),(int)(ink>>16&255)))return 0;
        const uint alpha=106;
        uint Channel(int shift)=>((ink>>shift&255)*alpha+127)/255;
        return alpha<<24 | Channel(16)<<16 | Channel(8)<<8 | Channel(0);
    }

    // The native images behind the glazed wall have no floor behind the
    // walkable boundary. The original angle composites the painted panes.
    internal static void KeepBackdrop(bool[] matte,int width,int height,int originX,int originY)
    {
        int left=Math.Max(0,16-originX),right=Math.Min(width,304-originX);
        if(right<=left)return;
        int top=Math.Max(0,-originY),bottom=Math.Min(height,112-originY);
        for(int y=top;y<bottom;y++)Array.Fill(matte,true,y*width+left,right-left);
    }
}

internal sealed partial class Builder
{
    void MapGlassFrame(Design shape)
    {
        if(shape==Design.MapGlassRear)
        {
            foreach(int x in new[]{1,23,55,87,119,151,183,215,247,254})
                Box(x,x+2,1,5,0,96);
            // Keep the sill and roof rail as physical casters. The
            // narrow glazing strips stay in the fitted camera artwork.
            Box(1,256,1,5,0,2);
            Box(1,256,1,5,94,96);
            return;
        }
        float inset=shape==Design.MapGlassLeft?7:5;
        foreach(int d in new[]{1,23,46,66})Box(inset,inset+3,d,d+3,0,58);
        Box(inset,inset+3,1,69,0,2);
        Box(inset,inset+3,1,69,56,58);
    }

    void MapGlassFixture(Design shape)
    {
        if(shape==Design.MapGlassPlanter)
        {
            Box(2,30,2,14,0,5);
            Box(1,31,1,15,4,8);
            Turn(8,7,6.7f,5,10,(6,1),(10,.94f),(15,.5f));
            Turn(16,8,6.8f,5.8f,10,(6,.91f),(11,1),(18,.51f));
            Turn(24,7,6.5f,5,10,(6,1),(11,.94f),(15,.42f));
        }
        if(shape==Design.MapGlassShelf)
        {
            Box(2,30,3,12,0,6);
            Box(2,30,3,12,8,11);
            foreach(int x in new[]{2,25})Box(x,x+5,2,13,0,9);
            Box(2,5,9,13,8,24);
        }
        if(shape==Design.MapGlassHose)
            Turn(8,5,4.8f,4,10,(0,.6f),(1,1),(3,1),(4,.65f));
    }
}
