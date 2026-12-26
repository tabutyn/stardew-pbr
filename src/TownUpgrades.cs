using System.Numerics;

namespace StardewPBR;

internal static class TownUpgradeArt
{
    internal static bool Sheet(string name)=>name.Replace((char)92,'/')
        .EndsWith("_town",StringComparison.OrdinalIgnoreCase);

    internal static bool Model(Design design)=>design is Design.MapPamHouse or Design.MapPamPlanter or Design.MapPamChair or
        Design.MapRuinedMarket or Design.MapMarketBin or Design.MapMarketClosedSign or Design.MapMarketVan or
        Design.MapDogHouse or Design.MapDogPen or Design.MapDogBowl;

    internal static bool ClosedShell(Design design)=>design is Design.MapPamHouse or Design.MapRuinedMarket or
        Design.MapDogHouse or Design.MapDogPen or Design.MapMarketVan;

    internal static bool Tile(Design design,int x,int y,int index)
    {
        if(x<0 || y<0)return false;
        return design switch
        {
            Design.MapPamHouse=>x<8 && y<9 && index==1336+x+y*32,
            Design.MapPamPlanter=>x==0 && (y==0 && index==1142 || y==1 && index==1174),
            Design.MapPamChair=>x==0 && (y==0 && index==1141 || y==1 && index==1173),
            Design.MapRuinedMarket=>MarketTile(x,y,index),
            Design.MapMarketBin=>x==0 && (y==0 && index==1938 || y==1 && index==1970),
            Design.MapMarketClosedSign=>x<2 && y==0 && index==1979+x,
            Design.MapMarketVan=>x<4 && y<8 && index==1740+x+32*y,
            Design.MapDogHouse=>x<3 && y<3 && index==2004+x+y*32,
            Design.MapDogPen=>PenTile(x,y,index),
            Design.MapDogBowl=>x==0 && y==0 && index is 2007 or 2009,
            _=>false
        };
    }

    static bool MarketTile(int x,int y,int index)
    {
        if(x>=12 || y>=10)return false;
        return y switch
        {
            7 when x is 5 or 6=>index==1995+x || index==1684+x+32*y,
            8 when x is 0 or 11=>index==1920+x,
            8 when x is 5 or 6=>index==2027+x || index==1684+x+32*y,
            9=>x==0 && index==1952 || x==11 && index==1983,
            _=>index==1684+x+32*y
        };
    }

    static bool PenTile(int x,int y,int index)
    {
        if(x>=5)return false;
        int end=x==0?0:x==4?2:1;
        return y switch
        {
            0=>index==800+end,
            1=>index==832+end,
            2 or 3=>x is 0 or 4 && index==864+end,
            4=>index==896+end,
            5=>index==928+end,
            _=>false
        };
    }

    internal static Vector2 OrbitPaint(Proxy p,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float x=point.X-p.Art.X,z=point.Z-level,d=p.Front+level-point.Y;
        Vector2 At(float u,float v)=>new(p.Art.X+u,p.Art.Y+v);
        return p.Art.Design switch
        {
            Design.MapPamHouse when normal.Y<-.10f && z>=43=>
                At(x<60?32+MathF.Abs(x+d)%14:80+MathF.Abs(x-d)%14,34+MathF.Abs(z-d)%19),
            Design.MapPamHouse when normal.Y<.15f && z<45=>
                At(33+MathF.Abs(x+d)%4,z<5?139:100+MathF.Abs(43-z)%14),
            Design.MapMarketVan when normal.Y<.22f && normal.Z<.55f && d>33 && z>17=>
                At(16+MathF.Abs(x+d)%28,z>35?18:27+MathF.Abs(z)%17),
            Design.MapRuinedMarket when normal.Z>.88f && z is >=50 and <=58=>
                At(50+MathF.Abs(x)%24,42+MathF.Abs(d)%16),
            Design.MapDogHouse when normal.Y<-.10f && z>18=>
                At(5+MathF.Abs(x+d)%9,10+MathF.Abs(d)%18),
            _=>uv
        };
    }
}

internal sealed partial class Builder
{
    void MapPamHouse()
    {
        // The native ridge has a short flat cap above the two long
        // pitches. The chimney only occupies the right rear shoulder.
        Gable(6,59,0,2,0,61,2,(0,45),(50,83),(73,83),(128,45));
        Box(101,114,38,48,57,79);
        Box(100,115,36,49,78,82);
        Box(46,68,0,14,0,4);
    }

    void MapPamPlanter()
    {
        Box(1,15,2,11,0,12);
        Turn(8,7,6,4,12,(11,.55f),(15,.92f),(19,1),(24,.72f),(27,.15f));
    }

    void MapPamChair()
    {
        foreach(float x in new[]{2f,12f})
        foreach(float d in new[]{2f,10f})
            Box(x,x+2,d,d+2,0,10);
        Box(1,15,1,12,9,12);
        Box(2,14,10,13,10,23);
    }

    void MapRuinedMarket()
    {
        Box(10,80,17,75,0,6);
        Box(112,182,17,75,0,6);
        Box(80,112,28,75,0,6);
        Box(14,80,17,75,6,53);
        Box(112,178,17,75,6,53);
        Box(80,112,28,75,6,53);
        Box(80,112,17,28,32,53);
        Box(2,190,5,79,53,56);
        Box(2,15,0,18,0,54);
        Box(177,190,0,18,0,54);
        Eaves(2,12,3,(2,59),(20,61),(35,57),(45,61),(142,61),
            (153,54),(164,61),(188,61));
        Eaves(73,79,4,(2,60),(23,60),(32,54),(42,61),(77,61),
            (83,57),(97,61),(132,61),(138,56),(157,61),(190,61));
        Box(2,8,12,73,56,61);
        Box(183,190,12,73,56,61);
        // Broken coping and the vent rise only a few pixels over the deck.
        Roof(41,53,56,(17,59),(34,63),(45,63),(49,58));
        Turn(83,45,11,9,9,(56,.84f),(60,1),(64,.74f));
        Turn(100,51,4,5,9,(56,1),(60,.63f));
    }

    void MapMarketVan()
    {
        // The square cargo box sits behind the lower windscreen and hood.
        // Leave daylight beneath the chassis and between its four tires.
        LimousineSection(6,17,(0,9,55),(7,3,61),(79,3,61),(89,6,58));
        LimousineSection(14,32,(7,9,55),(20,5,59),(33,5,59),(45,5,59));
        Box(4,60,41,88,15,43);
        Box(9,55,0,8,5,11);
        foreach(float x in new[]{7f,57f})
        foreach(float d in new[]{21f,71f})
            Turn(x,d,5,6,12,(0,.54f),(2,.89f),(6,1),(10,.84f),(12,.47f));
    }

    void MapMarketBin()
    {
        Box(0,16,3,12,0,16);
        Box(0,16,2,13,15,19);
    }

    void MapDogHouse()
    {
        Box(2,10,2,28,0,20);
        Box(38,46,2,28,0,20);
        Box(10,38,25,28,0,27);
        Eaves(0,30,2,(0,18),(16,33),(27,33),(48,18));
    }

    void MapDogPen()
    {
        foreach(float x in new[]{0f,76f})
        {
            Box(x,x+3,0,72,10,12);
            Box(x,x+3,0,72,21,23);
            for(int d=0;d<=69;d+=7)Box(x,x+3,d,Math.Min(d+3,72),0,27);
        }
        foreach(float d in new[]{0f,69f})
        {
            Box(0,80,d,d+3,10,12);
            Box(0,80,d,d+3,21,23);
            for(int x=1;x<80;x+=6)Box(x,Math.Min(x+3,80),d,d+3,0,27);
        }
    }

    void MapDogBowl()
    {
        Turn(8,5,7,4.5f,14,(0,.78f),(1,1),(4,.83f),(4,.67f),(2,.62f));
    }
}
