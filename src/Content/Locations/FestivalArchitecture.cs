using System.Numerics;

namespace StardewPBR;

internal static class FestivalArt
{
    internal const int Width=112;

    internal static bool Sheet(string name)=>
        name.Replace((char)92,'/').Equals("Maps/desert_festival_tilesheet",StringComparison.OrdinalIgnoreCase);

    internal static bool Temporary(string location,bool festival)=>festival && location=="Temp";

    internal static bool TownLayout(string location,bool festival,string? map)
    {
        if(!Temporary(location,festival) || string.IsNullOrWhiteSpace(map))return false;
        return Terrain.MapAsset(map).ToUpperInvariant() is
            "TOWN-EGGFESTIVAL" or "TOWN-EGGFESTIVAL2" or "TOWN-FAIR" or "TOWN-FAIR2" or
            "TOWN-HALLOWEEN" or "TOWN-HALLOWEEN2" or "TOWN-CHRISTMAS" or "TOWN-CHRISTMAS2";
    }

    internal static bool EventSheet(string name)=>
        name.Replace((char)92,'/').Equals("Maps/Festivals",StringComparison.OrdinalIgnoreCase);

    internal static bool Model(Design design)=>design is
        Design.MapFestivalStall or Design.MapFestivalEggTent or Design.MapFestivalKitchen || FestivalStreetArt.Model(design) || IceFestivalArt.Model(design) || FlowerFestivalArt.Model(design) || TownFestivalArt.Model(design);

    internal static bool Tile(Design design,int x,int y,int index)
    {
        if((uint)x>=7 || y<0)return false;
        return design switch
        {
            Design.MapFestivalStall when y<8=>index==360+x+32*y ||
                y==0 && (x==0 && index==332 || x==6 && index==331),
            Design.MapFestivalEggTent when y<9=>y switch
            {
                0=>x==3 && index==259,
                1 or 2=>x is >=2 and <=4 && index==256+x+32*y,
                3=>x is >=1 and <=5 && index==256+x+32*y,
                _=>index==256+x+32*y
            },
            Design.MapFestivalKitchen when y<8=>y switch
            {
                0=>x==2 && index==783,
                1 or 2=>x is >=1 and <=5 && index==781+x+32*y,
                _=>index==781+x+32*y
            },
            _=>false
        };
    }
    internal static Vector2 OrbitPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float x=point.X-proxy.Art.X,d=proxy.Front+level-point.Y,z=point.Z-level;
        Vector2 At(float u,float v)=>new(proxy.Art.X+u,proxy.Art.Y+v);
        if(proxy.Art.Design==Design.MapFestivalStall && normal.Y<.18f)
        {
            if(z>50)return At(20+MathF.Abs(x)%70,21+MathF.Abs(d)%13);
            if(z>5 && d>43)return At(24+MathF.Abs(x)%62,99+MathF.Abs(z)%13);
        }
        if(proxy.Art.Design==Design.MapFestivalEggTent && z>33 && normal.Y<.2f)
            return At(46+MathF.Abs(x)%18,21+MathF.Abs(z-d)%34);
        if(proxy.Art.Design==Design.MapFestivalKitchen && z>46 && normal.Y<.2f)
            return At(42+MathF.Abs(x)%28,26+MathF.Abs(d)%19);
        if(FestivalStreetArt.Model(proxy.Art.Design))return FestivalStreetArt.OrbitPaint(proxy,point,normal,level,uv);
        return IceFestivalArt.OrbitPaint(proxy,point,normal,level,uv);
    }
}

internal sealed partial class Builder
{
    void MapFestivalStall()
    {
        Box(4,108,4,10,0,6);
        foreach(float x in new[]{6f,106f})
        {
            Box(x-4,x+4,2,9,0,68);
            Box(x-3,x+3,48,55,4,68);
        }
        Box(8,104,10,18,4,31);
        Box(6,106,8,20,28,33);
        Box(8,104,48,54,6,43);
        // The textile sags toward the middle of the long opening.
        Eaves(0,55,2,(0,68),(18,63),(42,60),(70,60),(94,63),(112,68));
    }

    void MapFestivalEggTent()
    {
        Box(6,106,4,54,0,5);
        Turn(56,31,51,26,18,(4,.94f),(7,1),(28,1),(33,.94f));
        // The tie and stitches are the fabric texture. The canopy itself
        // rises from a broad scalloped hem to a small single point.
        Turn(56,33,56,28,24,(33,.88f),(37,1),(51,.71f),(68,.49f),
            (86,.32f),(109,.14f),(115,.025f));
        Box(50,62,8,16,6,18);
    }

    void MapFestivalKitchen()
    {
        Box(3,109,6,12,0,4);
        Box(5,107,47,62,4,43);
        Box(4,12,5,14,3,63);
        Box(100,108,5,14,3,63);
        Box(9,102,15,22,4,30);
        Box(8,103,13,23,28,32);
        // Fabric pitches steeply from the small ridge, then flares out
        // over the two timber supports and the shaded serving counter.
        Eaves(0,62,3,(0,49),(13,52),(28,61),(46,78),(66,78),
            (82,61),(99,52),(112,49));
    }

}
