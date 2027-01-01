using System.Numerics;

namespace StardewPBR;

internal static class MuseumArt
{
    internal const int Columns=32;
    internal const int TableTop=14;
    internal readonly record struct Site(Design Shape,int X,int Y,int Width,int Height);
    internal static readonly Site[] Displays=
    {
        new(Design.MapMuseumLongCase,26,4,1,9),
        new(Design.MapMuseumCase,28,4,10,4),
        new(Design.MapMuseumCase,28,8,9,4),
        new(Design.MapMuseumCornerCase,28,12,9,6),
        new(Design.MapMuseumCase,39,5,8,4),
        new(Design.MapMuseumEndCase,48,4,1,5),
        new(Design.MapMuseumCase,42,14,6,4)
    };
    internal static readonly Site[] Walls=
    {
        new(Design.MapMuseumBackWall,1,3,7,4),
        new(Design.MapMuseumBackWall,8,0,16,4),
        new(Design.MapMuseumBackWall,26,0,13,4),
        new(Design.MapMuseumBackWall,39,0,10,4),
        new(Design.MapMuseumDivider,24,3,2,7),
        new(Design.MapMuseumDivider,0,4,1,10),
        new(Design.MapMuseumDivider,49,1,1,17),
        new(Design.MapMuseumDivider,38,9,1,5),
        new(Design.MapMuseumDivider,41,10,2,4),
        new(Design.MapMuseumDivider,47,10,2,4)
    };
    // The upper three courses sit behind the walkable floor. Small
    // window and sconce overlays must not turn that space into a floor.
    internal static void KeepBackdrop(bool[] matte,int width,int height,int originX,int originY)
    {
        foreach(var site in Walls)
        {
            if(site.Shape!=Design.MapMuseumBackWall)continue;
            int x=Math.Max(0,site.X*16-originX);
            int right=Math.Min(width,(site.X+site.Width)*16-originX);
            if(right<=x)continue;
            int y=Math.Max(0,site.Y*16-originY);
            int bottom=Math.Min(height,site.Y*16+48-originY);
            for(;y<bottom;y++)Array.Fill(matte,true,y*width+x,right-x);
        }
    }

    internal static bool Wall(Design shape)=>shape is Design.MapMuseumBackWall or Design.MapMuseumDivider;

    internal static bool WallTile(Design shape,bool secondary,int tile)
    {
        if(shape==Design.MapMuseumDivider)return !secondary &&
            tile is 32 or 36 or 64 or 68 or 74 or 86 or 87 or 106 or 118 or 119 or 160 or 161 or
                162 or 163 or 165 or 166 or 167 or 193 or 194;
        return secondary
            ?tile is 28 or 29 or 60 or 61 or 540 or 572 or 603 or 604 or 867 or 899 or 931 or 963 or 995 or
                >=949 and <=950 or >=978 and <=982 or 1010 or 1011 or 1012 or 1013 or 1042 or 1044
            :tile is 1 or 2 or 3 or 10 or 32 or 34 or 35 or 41 or 43 or 64 or 66 or 67 or 68 or
                >=79 and <=81 or 98 or 99 or >=111 and <=113 or 143 or 145 or 190 or 256 or 288 or 331;
    }

    internal static Vector2 HiddenPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 fallback)
    {
        if(MathF.Abs(normal.X)<.92f && normal.Y>-.92f)return fallback;
        if(proxy.Art.Design==Design.MapMuseumBackWall)
        {
            float x=Math.Clamp(point.X,proxy.Art.X+2,proxy.Art.X+proxy.Width-3);
            float y=proxy.Art.Y+38+MathF.Abs(point.Y-proxy.Front+point.Z)%8;
            return new(x,y);
        }
        return fallback;
    }

    internal static bool Sheet(string name)=>name.Replace((char)92,'/').Equals("Maps/TownInterior",
        StringComparison.OrdinalIgnoreCase);
    internal static bool Interior(string name)=>Sheet(name) ||
        name.Equals("maps/towninterior_2",StringComparison.OrdinalIgnoreCase);
    internal static bool Native(Func<int,int,int> wall,Func<int,int,int> front)=>
        wall(28,7)==1104 && wall(36,11)==1106 && wall(43,4)==796 &&
        wall(42,17)==1104 && front(28,8)==1040 && front(10,5)==579;
    internal static bool Matte(int r,int g,int b)=>(r|g|b)==0;
    internal static bool Case(Design design)=>design is Design.MapMuseumCase or Design.MapMuseumCornerCase or
        Design.MapMuseumEndCase or Design.MapMuseumLongCase;
    internal static bool Exhibit(Design design)=>design is Design.MapMuseumGem or Design.MapMuseumBone or
        Design.MapMuseumRelic or Design.MapMuseumRelicFlat or Design.MapMuseumEgg;
    internal static bool Model(Design design)=>Case(design) || Exhibit(design) || Wall(design);

    internal static bool DisplayArt(int tile)=>
        tile is >=1040 and <=1042 or >=1072 and <=1074 or >=1104 and <=1106 or 1237 or 1238;
    internal static bool Slot(int x,int y)=>Displays.Any(s=>
        (uint)(x-s.X)<s.Width && (uint)(y-s.Y)<s.Height);

    internal static Design Family(string? kind,string name)
    {
        if(string.Equals(kind,"Minerals",StringComparison.OrdinalIgnoreCase) ||
           string.Equals(kind,"Gem",StringComparison.OrdinalIgnoreCase))return Design.MapMuseumGem;
        if(name.Contains("egg",StringComparison.OrdinalIgnoreCase))return Design.MapMuseumEgg;
        if(name.Contains("bone",StringComparison.OrdinalIgnoreCase) ||
           name.Contains("prehistoric",StringComparison.OrdinalIgnoreCase) ||
           name.Contains("skeleton",StringComparison.OrdinalIgnoreCase) ||
           name.Contains("fossil",StringComparison.OrdinalIgnoreCase))return Design.MapMuseumBone;
        if(name.Contains("scroll",StringComparison.OrdinalIgnoreCase) ||
           name.Contains("disc",StringComparison.OrdinalIgnoreCase) ||
           name.Contains("fan",StringComparison.OrdinalIgnoreCase))return Design.MapMuseumRelicFlat;
        return Design.MapMuseumRelic;
    }
}

internal sealed partial class Builder
{
    void MapMuseumCase(Design shape)
    {
        var span=Shell(shape);
        int w=span.Width,d=span.Depth-(shape==Design.MapMuseumCornerCase?23:0);
        Box(1,w-1,1,d-1,0,3);
        Box(0,w,0,d,3,MuseumArt.TableTop);
        if(shape!=Design.MapMuseumCornerCase)return;
        Box(w*.24f,w*.76f,d,d+22,0,3);
        Box(w*.23f,w*.77f,d,d+23,3,MuseumArt.TableTop);
    }

    void MapMuseumExhibit(Design shape)
    {
        const int top=MuseumArt.TableTop;
        if(shape is Design.MapMuseumRelicFlat or Design.MapMuseumBone)
        {
            Eaves(1,11,top,(1,top+3),(7,top+4),(15,top+3));
            return;
        }
        if(shape==Design.MapMuseumGem)
        {
            Turn(8,5,6.5f,5,5,(top,.72f),(top+3,1),(top+7,.80f),(top+10,.38f));
            return;
        }
        if(shape==Design.MapMuseumEgg)
        {
            Turn(8,6,6.5f,5,12,(top,.56f),(top+2,.85f),(top+5,1),(top+9,.85f),(top+12,.35f));
            return;
        }
        Turn(8,5,7,5,8,(top,.62f),(top+2,.86f),(top+5,1),(top+8,.71f),(top+9,.52f));
    }
}
