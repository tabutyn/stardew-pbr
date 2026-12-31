using System.Numerics;

namespace StardewPBR;

internal static class TheaterArt
{
    internal const int Width=192;
    internal const int Height=160;
    internal const int Depth=79;

    internal static bool Model(Design design)=>design is
        Design.MapTheater or Design.MapTheaterSign or Design.MapLimousine or Design.MapTrafficCone;

    internal static bool Fit(Sprite sprite)=>sprite is {Design:Design.MapTheater,Width:Width,Height:Height}
        or {Design:Design.MapLimousine,Width:64,Height:112};

    internal static float Relief(Design design,int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(design==Design.MapLimousine)
        {
            // The broad front windshield and the slim blue side
            // windows are inset within their own native frame.
            bool windshield=x is >=12 and <=51 && y is >=57 and <=72;
            bool sideWindows=(x is >=8 and <=12 or >=52 and <=56) && y is >=26 and <=60;
            return (windshield || sideWindows) && g>r+15 && b>r+35?-.85f:0;
        }
        // The curved blue lens sits inside the brown bands. Each of the
        // purple reels has its own short axle and row of illuminated studs.
        if(x is >=13 and <=65 && y is >=1 and <=66 && b>r+25 && b>g+14)return -.72f;
        if((x is >=98 and <=133 or >=138 and <=173) && y is >=13 and <=47 &&
            r>205 && g>136 && b<190)return .7f;
        // The panes are recessed, while the trim and ticket board stay in
        // front of the building. These bounds follow the native frames.
        bool entry=x is >=79 and <=111 && y is >=112 and <=142;
        bool ticketWindow=x is >=121 and <=153 && y is >=133 and <=148;
        bool posters=(x is >=23 and <=36 or >=54 and <=67) && y is >=113 and <=131;
        return (entry || ticketWindow || posters) && b>r+20 && g>r+14?-1.0f:0;
    }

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

        // The large left lens occupies columns 12–67. The rim meets
        // the row-69 plinth, and the two separate purple reels start
        // at row 12. Their short spindles are seated in the timber.
        Turn(40,31,28,13,20,(62,.32f),(69,.76f),(78,.96f),(90,1),
            (102,.92f),(119,.62f),(126,.23f));
        Box(24,56,13,44,64,72);
        Box(110,121,29,38,87,104);
        Box(150,161,29,38,87,104);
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
        // Ground the bumper at native row 106, narrow the boot at
        // rows 1–10, then widen at the two painted wheel shoulders.
        LimousineSection(4.5f,13.5f,(.6f,20.5f,44.5f),(4.5f,8,57),(12,5,60),
            (24,4,61),(43,6,59),(58,5,60),(73,4,61),(83,7,58),(88,14,51));
        LimousineSection(12,19,(9,10,55),(15,7,58),(24,7,58),(27,9,56));
        LimousineSection(12,32,(25,13,51),(29,11,54),(35,9,56),(59,9,56),(65,10,55),(69,13,52));
        LimousineSection(12,28,(65,8,57),(71,7,58),(82,10,55),(88,14,51));
        // The small silver mirrors span the native 62–66 rows on both
        // sides and sit ahead of the windshield's bottom corners.
        Box(.8f,7,29,34,14,16.5f);
        Box(58,63.8f,29,34,14,16.5f);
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
