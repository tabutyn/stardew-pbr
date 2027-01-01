using System.Numerics;

namespace StardewPBR;

internal static class GlassRoomArt
{
    internal static bool Native(int width,int height,Func<int,int,int> wall,Func<int,int,int> front)=>
        width==20 && height==24 && wall(2,1)==1979 && wall(16,4)==1979 &&
        (wall(9,7) is 2009 or 2046) && (wall(10,7) is 1977 or 2047) && front(9,6)==2014 && front(18,4)==2077;

    internal static bool Basin(int index)=>index is 2014 or 2015 or 2009 or 1977 or 2046 or 2047;
    // Native townInterior sprites. The roof turns are layered over the
    // outer pane, so both 3 and 11 belong to the right bay.
    internal static bool Pane(int index)=>index is >=1978 and <=1981 or >=2010 and <=2013 or
        >=2042 and <=2045 or 2074 or 2077;
    internal static bool Rear(int id)=>id is 10 or 1979 or 1980 or 2011 or 2012 or 2043 or 2044;
    internal static bool LeftBay(int id)=>id is 1 or 1978 or 2010 or 2042 or 2074;
    internal static bool RightBay(int id)=>id is 3 or 11 or 1981 or 2013 or 2045 or 2077;

    // First rim pixel is at row 8, rear sill at row 112. The cutaway
    // paint above the side bays projects into their existing walls.
    // At the south entrance the last 165 is a threshold, never a dam.
    internal const int RailHeight=112-8;
    internal static IndoorWall.Trim? Border(int x,int y,int id)
    {
        bool matches=(x,y,id) switch
        {
            (0,1,32) or (19,1,11 or 36)=>true,
            (0,>=2 and <=21,64) or (19,>=2 and <=21,68)=>true,
            (0,22,160) or (1,22,161) or (9,22,162) or (11,22,163) or
            (18,22,166) or (19,22,167)=>true,
            (>=2 and <=8 or >=12 and <=17,22,165)=>true,
            (9,23,96) or (10,23,165) or (11,23,130)=>true,
            _=>false
        };
        if(!matches)return null;
        var side=id switch
        {
            32 or 64 or 96=>IndoorWall.Side.Left,
            36 or 68 or 130=>IndoorWall.Side.Right,
            _=>IndoorWall.Side.Front
        };
        return new(RailHeight,false,y<8 || y==23 && id==165,side,id);
    }

    // The orange band is eight texels wide. Sweep it around the two
    // chamfered corners and turn the jambs south at the open door.
    // Native-view caps keep the painted top at its original projection.
    internal static int Setback(int id)=>id is >=160 and <=167?16:0;
    // Use the captured rail grain on the previously hidden faces.
    // The light/dark edges at each panel joint come from the same tile.
    internal static uint WallInk(Cutout art,IndoorWall.Trim trim,Vector3 point,float level)
    {
        int strip=9+((int)Math.Max(0,point.Z-level)%32)/5;
        int u=((int)MathF.Floor(point.X)-art.Left)&15;
        int v=((int)MathF.Floor(point.Y-level)-art.Y-Setback(trim.GlassTile))&15;
        if(trim.Side==IndoorWall.Side.Left)u=strip;
        else if(trim.Side==IndoorWall.Side.Right)u=15-strip;
        else v=strip;
        uint sample=art.Pixel(art.Left+u,art.Y-16+v);
        return sample==0?0xff284c82u:sample;
    }

    internal static bool Frame(Design shape)=>shape is Design.MapGlassRear or Design.MapGlassLeft or Design.MapGlassRight;
    internal static bool Model(Design shape)=>Frame(shape) || shape is Design.MapGlassPlanter or Design.MapGlassShelf or Design.MapGlassHose
        or Design.MapGlassPalm or Design.MapGlassFlower or Design.MapGlassPot or Design.MapGlassSprout or Design.MapGlassEdging;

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
