using System.Numerics;

namespace StardewPBR;

internal static class RailStationArt
{
    internal static bool Sheet(string name,int columns)=>columns is 25 or 16 &&
        name.Replace((char)92,'/').EndsWith(columns==25?"_outdoorstilesheet":"_outdoorstilesheet2",
            StringComparison.OrdinalIgnoreCase);

    internal static bool Native(Func<int,int,int> roof,Func<int,int,int> wall)=>
        roof(33,37)==1105 && roof(50,37)==1107 && roof(33,39)==1155 && roof(50,39)==1157 &&
        wall(33,42)==1175 && wall(50,42)==1178;

    internal static bool Model(Design design)=>design is Design.MapStationCanopy or Design.MapStationBench or Design.MapStationChair or Design.MapStationSignal or
        Design.MapStationDropBox;

    internal static int Footing(Design shape)=>shape switch
    {
        Design.MapStationBench=>4,
        Design.MapStationChair or Design.MapStationSignal=>6,
        _=>0
    };

    internal static Vector2 Paint(Proxy platform,Vector3 point,Vector3 normal,float floor,Vector2 current)
    {
        float x=point.X-platform.Art.X,z=point.Z-floor,d=platform.Front+floor-point.Y;
        Vector2 At(float u,float v)=>new(platform.Art.X+u,platform.Art.Y+v);
        // Continue native slab, roof and edge paint on surfaces the
        // original camera cannot see. Never wrap roof color onto the deck.
        if(z<3.1f)
            return At(7+MathF.Abs(x)%13,MathF.Abs(normal.Z)<.7f?85+z:73+MathF.Abs(d)%10);
        if(z>=39 && (normal.Z<0 || MathF.Abs(normal.Z)<.01f || normal.Y<0))
            return At(8+MathF.Abs(x)%13,normal.Z<=.01f?37+z%3:3+MathF.Abs(d)%27);
        return current;
    }

    internal static bool Ink(Design shape,int u,int v,int r,int g,int b)
    {
        int tile=u/16+25*(v/16);
        return shape switch
        {
            Design.MapStationBench or Design.MapStationChair or Design.MapStationSignal=>(r,g,b) is
                (89,54,28) or (105,64,33) or (143,87,45) or (176,108,56) or (74,44,23),
            Design.MapStationCanopy when tile==1204=>(r,g,b) is not ((171,120,76) or (177,138,84) or (121,85,48)),
            Design.MapStationCanopy when tile is >=1175 and <=1178=>!(r>=180 && g>=120 && b<=45),
            _=>true
        };
    }

    internal static bool Tile(Design shape,int x,int y,int tile)=>shape switch
    {
        Design.MapStationCanopy=>y is >=0 and <3 && tile switch
        {
            1105 or 1130 or 1155=>x==0,
            1107 or 1132 or 1157=>x==17,
            1106 or 1131 or 1154 or 1156=>x is >0 and <17,
            _=>false
        } || (x is 3 or 9 or 14) && (y,tile) is (3,1179) or (4,1204) ||
            Deck(x,y,tile),
        Design.MapStationBench=>y==0 && x is >=0 and <3 && tile==1200+x,
        Design.MapStationChair=>x==0 && (y,tile) is (0,1180) or (1,1205),
        Design.MapStationSignal=>x==0 && (y,tile) is (0,1181) or (1,1205),
        Design.MapStationDropBox=>x is >=0 and <2 && (y==0?tile==9+x:y==1 && tile==25+x),
        _=>false
    };

    static bool Deck(int x,int y,int tile)=>y switch
    {
        2=>tile is >=1100 and <=1103,
        3=>tile is >=1125 and <=1129 or 1203,
        4=>tile is >=1150 and <=1153 or 1104 or 1126 or 1129 or 1206,
        5=>tile==(x==0?1175:x==17?1178:1176),
        _=>false
    };
}

internal sealed partial class Builder
{
    void MapStationRoof()
    {
        Box(0,288,0,61,0,3);
        // The lengthwise ridge leaves the platform edges and both ends open.
        // Posts meet the roof and the low deck at the authored three bays.
        const float left=0,right=288,near=14,ridge=32,far=51;
        const float eave=45,peak=51;
        void Course(float front,float back,float a,float b)
        {
            Quad(P(left,front,a),P(right,front,a),P(right,back,b),P(left,back,b),Vector3.UnitZ);
            Quad(P(left,back,b-3),P(right,back,b-3),P(right,front,a-3),P(left,front,a-3),-Vector3.UnitZ);
            Quad(P(left,front,a-3),P(left,back,b-3),P(left,back,b),P(left,front,a),-Vector3.UnitX);
            Quad(P(right,front,a),P(right,back,b),P(right,back,b-3),P(right,front,a-3),Vector3.UnitX);
        }
        Course(near,ridge,eave,peak);
        Course(ridge,far,peak,eave);
        Quad(P(left,near,eave-3),P(right,near,eave-3),P(right,near,eave),P(left,near,eave),Vector3.UnitY);
        Quad(P(left,far,eave),P(right,far,eave),P(right,far,eave-3),P(left,far,eave-3),-Vector3.UnitY);
        foreach(int x in new[]{57,153,233})
        {
            Box(x-4,x+4,11,18,3,6);
            Box(x-2,x+2,13,17,6,46);
            Box(x-3,x+3,12,18,43,47);
            Box(x-2,x+2,45,49,3,43);
        }
    }

    void MapStationBench()
    {
        Box(0,48,1,8,9,12);
        Box(1,5,2,8,3,9);
        Box(43,47,2,8,3,9);
    }

    void MapStationChair()
    {
        Box(2,14,2,12,9,11);
        Box(3,5,2,4,3,9);
        Box(11,13,2,4,3,9);
        Box(3,5,10,12,3,21);
        Box(11,13,10,12,3,21);
        Box(3,13,10,12,15,20);
    }

    void MapStationSignal()
    {
        Box(3,13,1,7,0,3);
        Box(6,10,2,6,3,19);
        Box(2,14,2,7,19,25);
    }

    void MapStationDropBox()
    {
        Box(2,30,2,12,0,19);
        Roof(1,13,18,(1,21),(5,25),(27,25),(31,21));
    }
}
