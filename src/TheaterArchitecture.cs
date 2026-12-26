using System.Numerics;

namespace StardewPBR;

internal static class TheaterArt
{
    internal const int Width=192;
    internal const int Height=160;
    internal const int Depth=79;

    internal static bool Model(Design design)=>design is
        Design.MapTheater or Design.MapTheaterSign or Design.MapLimousine or Design.MapTrafficCone;

    internal static bool ClosedShell(Design design)=>design is Design.MapTheater or Design.MapLimousine;

    internal static bool Entrance(string asset,int columns,int index,string action) =>
        index==2245 && columns==32 && (action is "" or "Theater_Entrance") &&
        asset.Replace((char)92,'/').EndsWith("_town",StringComparison.OrdinalIgnoreCase);

    // Both routes use the same facade. The reel lights and Halloween
    // poster change the atlas tiles in place. Paired collision-only art
    // can appear below the Front or AlwaysFront version on the same cell.
    internal static bool Tile(int x,int y,int tile)
    {
        if((uint)x>=12)return false;
        return y switch
        {
            0=>tile==1984+x,
            1=>tile==2016+x || x is >=6 and <=10 && tile==2118+x,
            2=>tile==2048+x || x is >=6 and <=10 && tile==2150+x,
            3=>tile==2080+x && x<=5 || tile==1760+x && x is >=1 and <=10 ||
               tile==2182+x && x is >=6 and <=10 || x==0 && tile==2048 || x==11 && tile==2091,
            4=>x switch
            {
                0=>tile is 2080 or 2092,
                11=>tile==2123,
                _=>tile==2112+x || x<=4 && tile==2092+x
            },
            5=>x<=5?tile==2144+x:x==11?tile==2155:tile==2214+x,
            6=>tile==2176+x,
            7=>tile==2208+x || x==8 && tile==2252,
            8=>tile==2240+x,
            9=>x is 0 or 7 or 8 or 9 or 11 && tile==2272+x,
            _=>false
        };
    }

    internal static bool SignTile(int x,int y,int tile)=>(uint)x<4 && (y switch
    {
        0=>tile==1996+x || tile==1840+x,
        1=>tile==2028+x || tile==1872+x,
        2=>tile==2060+x,
        3=>x is 0 or 3 && tile==1936,
        4=>tile==(x is 0 or 3?1968:1971),
        _=>false
    });

    internal static bool CarTile(int x,int y,int tile)=>
        (uint)x<4 && (uint)y<7 && tile==2107+x+32*y;

    internal static bool ConeTile(int x,int y,int tile)=>
        x==0 && (y==0 && tile==2111 || y==1 && tile==2143);

}

internal sealed partial class Builder
{
    void MapTheater()
    {
        // The roof runs back from the projecting eave. Brick piers extend
        // beside the timber facade and seat into the forecourt.
        Box(12,181,16,78,0,75);
        Box(0,15,0,75,0,77);
        Box(178,192,0,75,0,77);
        Box(1,191,10,79,75,77);
        Box(1,191,8,77,67,73);
        // The lettering faces the street, with a slim housing behind it.
        Box(91,181,5,10,64,103);
        TheaterArrow(4,10);

        // The two reels stand above the roof. Their faces are circular
        // in the game view and their rims have a much shallower depth.
        Turn(40,33,29,17,20,(75,.31f),(81,.70f),(89,.93f),(97,1),
            (104,.90f),(111,.62f),(119,.12f));
        Box(29,52,17,48,72,83);
        TheaterReel(115.5f,101,27,32);
        TheaterReel(155.5f,101,27,32);

        // There is air beneath the separate ticket canopy.
        Box(115,157,2,16,0,22);
        Box(116,121,2,12,20,42);
        Box(150,155,2,12,20,42);
        Roof(0,14,37,(112,44),(122,51),(143,51),(159,44));
    }

    void MapTheaterSign()
    {
        Box(0,64,0,12,0,4);
        Box(4,10,4,9,3,29);
        Box(52,58,4,9,3,29);
        Box(0,64,3,10,26,74);
    }

    void MapLimousine()
    {
        // The long axis points along the parking bay. Hood and trunk sit
        // below the passenger cabin and share the same axle track.
        LimousineSection(5,17,(1,9,55),(8,5,59),(77,5,59),(87,10,54));
        LimousineSection(16,27,(17,12,52),(28,9,55),(66,9,55),(77,12,52));
        LimousineSection(14,19,(0,13,51),(5,7,57),(22,7,57));
        foreach(float x in new[]{6f,58f})
        foreach(float y in new[]{20f,72f})
        {
            const float radius=6;
            var center=P(x,y,radius);
            var across=new Vector3(x<32?4:-4,0,0);
            for(int i=0;i<12;i++)
            {
                Vector3 Rim(int n)
                {
                    float angle=n*MathF.Tau/12;
                    return new(0,radius*MathF.Cos(angle),radius*MathF.Sin(angle));
                }
                var a=Rim(i);var b=Rim(i+1);
                Tri(center,center+a,center+b,-across);
                Tri(center+across,center+b+across,center+a+across,across);
                Quad(center+a,center+b,center+b+across,center+a+across,a+b);
            }
        }
    }

    void LimousineSection(float bottom,float top,params (float Depth,float Left,float Right)[] bands)
    {
        for(int i=1;i<bands.Length;i++)
        {
            var a=bands[i-1];var b=bands[i];
            var l0=P(a.Left,a.Depth,bottom);var l1=P(b.Left,b.Depth,bottom);
            var r0=P(a.Right,a.Depth,bottom);var r1=P(b.Right,b.Depth,bottom);
            var raise=new Vector3(0,0,top-bottom);
            var taper=new Vector3(0,0,(top-bottom)*.55f);
            var u0=l0+raise;var u1=l1+raise;var v0=r0+raise;var v1=r1+raise;
            if(i==1){u0=l0+taper;v0=r0+taper;}
            if(i==bands.Length-1){u1=l1+taper;v1=r1+taper;}
            Quad(u0,v0,v1,u1,Vector3.UnitZ);
            Quad(l0,l1,r1,r0,-Vector3.UnitZ);
            Quad(l0,u0,u1,l1,-Vector3.UnitX);
            Quad(r0,r1,v1,v0,Vector3.UnitX);
            if(i==1)Quad(l0,r0,v0,u0,Vector3.UnitY);
            if(i==bands.Length-1)Quad(l1,u1,v1,r1,-Vector3.UnitY);
        }
    }

    void MapTrafficCone()
    {
        Box(1,15,0,11,0,2);
        Turn(8,5.5f,6,4.5f,12,(2,1),(6,.78f),(20,.32f),(23,.22f));
    }

    void TheaterArrow(float front,float back)
    {
        var a=P(77,front,101);var b=P(91,front,86);var c=P(77,front,69);
        var offset=new Vector3(0,front-back,0);
        Tri(a,b,c,Vector3.UnitY);
        Tri(a+offset,c+offset,b+offset,-Vector3.UnitY);
        Quad(a,b,b+offset,a+offset,new(1,0,1));
        Quad(b,c,c+offset,b+offset,new(1,0,-1));
        Quad(c,a,a+offset,c+offset,-Vector3.UnitX);
    }

    void TheaterReel(float x,float z,float front,float back)
    {
        const int sides=18;
        const float radius=17;
        var a=P(x,front,z);
        var b=P(x,back,z);
        for(int i=0;i<sides;i++)
        {
            Vector3 Rim(int spoke)
            {
                float angle=spoke*2*MathF.PI/sides;
                return new(radius*MathF.Cos(angle),0,radius*MathF.Sin(angle));
            }
            var u=Rim(i);var v=Rim(i+1);
            Tri(a,a+u,a+v,Vector3.UnitY);
            Tri(b,b+v,b+u,-Vector3.UnitY);
            Quad(a+u,b+u,b+v,a+v,u+v);
        }
    }
}
