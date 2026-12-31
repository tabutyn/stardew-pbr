using System.Numerics;

namespace StardewPBR;

internal static class MarketArt
{
    internal const int MapTop=25;
    internal const int TextureColumns=72;
    internal const string Atlas="Maps/night_market_tilesheet_objects";

    internal readonly record struct Part(Design Model,int Left,int Top,int Right,int Bottom,int Anchor,int Foot)
    {
        internal bool Match(int x,int y,int index)=>
            index==Left/16+x+TextureColumns*(Top/16+y);

        internal bool Contains(int x,int y)=>
            x>=Left && x<Right && y>=Top && y<Bottom;
    }

    // The night market pieces share a single atlas aligned to the map.
    // Outlines below follow the hulls, leaving the walkway and lanterns
    // available to their own map layers.
    internal static readonly Part[] Parts=
    {
        new(Design.MarketSubmarine,3,73,168,173,363,653),
        new(Design.MarketPlantBoat,240,8,371,161,90,666),
        new(Design.MarketCoffeeBoat,584,29,692,103,109,400),
        new(Design.MarketMermaidShip,879,23,1150,139,136,490),
        new(Design.MarketRedBoat,739,104,882,195,479,777),
        new(Design.MarketPurpleBoat,264,179,480,278,886,1178),
        new(Design.MarketGreenBoat,526,200,759,258,904,1113),
        new(Design.MarketDinghy,858,209,914,283,989,1208)
    };

    internal static bool IsBoat(Design design)=>
        design is >=Design.MarketSubmarine and <=Design.MarketDinghy;

    internal const int LanternTop=853;
    internal static bool LanternTile(int x,int y,int index)
    {
        if((uint)x>=3 || (uint)y>=3)return false;
        int first=LanternTop+x+TextureColumns*y;
        return index==first || y<2 && index==first+3;
    }

    internal static bool LanternInk(int x,int y,byte alpha)=>
        (x is >=993 and <1009 or >=1041 and <1057) && y is >=184 and <203 && alpha>=248;

    internal static bool Ink(Design design,int x,int y,byte r,byte g,byte b,byte a)
    {
        if(a<248)return false;
        var part=Parts[(int)design-(int)Design.MarketSubmarine];
        if(!part.Contains(x,y))return false;
        if(design==Design.MarketPlantBoat && y<73)
        {
            // Mast and its two diagonal stays, with the decorative string
            // of bulbs continuing over the water on a different layer.
            bool mast=x is >=300 and <=326;
            bool stay=(r>g && g>b) && (MathF.Abs(x-(351-y))<=2 ||
                MathF.Abs(x-(326+(y-20)*.72f))<=2);
            return mast || stay;
        }
        if(design==Design.MarketMermaidShip && x is >=927 and <944 && y>=116 &&
            r>g && g>b)return false;
        if(design==Design.MarketPurpleBoat && x>=391 && y<205)
            return x>470 && r>b*1.2f;
        if(design==Design.MarketGreenBoat && y<210 && x<609 && r>g)return false;
        if(design==Design.MarketDinghy && y>=252 && x<866)return false;
        return true;
    }

    // Reuse a representative panel on an occluded side. Copying the
    // projected front onto these faces repeats cabin signs and windows.
    internal static Vector2 HiddenPaint(Proxy proxy,Vector3 point,float level)
    {
        float z=point.Z-level;
        float travel=point.X-proxy.Art.X+proxy.Front+level-point.Y;
        var patch=proxy.Art.Design switch
        {
            Design.MarketSubmarine when z<20=>(.13f,.28f,.69f,.81f),
            Design.MarketSubmarine when z<43=>(.26f,.36f,.52f,.56f),
            Design.MarketSubmarine when z<64=>(.38f,.50f,.18f,.25f),
            Design.MarketMermaidShip when z<17=>(.48f,.60f,.86f,.94f),
            Design.MarketMermaidShip=>(.10f,.17f,.18f,.30f),
            Design.MarketPurpleBoat when z<17=>(.53f,.65f,.83f,.93f),
            Design.MarketPurpleBoat=>(.36f,.46f,.07f,.19f),
            Design.MarketPlantBoat when z>36=>(.51f,.53f,.31f,.39f),
            Design.MarketPlantBoat when z>15=>(.62f,.73f,.67f,.75f),
            Design.MarketPlantBoat=>(.18f,.32f,.91f,.95f),
            Design.MarketCoffeeBoat when z>29=>(.25f,.38f,.10f,.19f),
            Design.MarketCoffeeBoat=>(.46f,.58f,.81f,.90f),
            Design.MarketGreenBoat when z>20=>(.42f,.56f,.18f,.30f),
            Design.MarketGreenBoat=>(.28f,.40f,.88f,.94f),
            Design.MarketRedBoat when z>25=>(.15f,.21f,.19f,.28f),
            Design.MarketRedBoat=>(.52f,.64f,.83f,.94f),
            Design.MarketDinghy=>(.28f,.48f,.60f,.72f),
            _=>default
        };
        if(patch==default)return ArtCamera.Project(point);
        var (left,right,top,bottom)=patch;
        static float Repeat(float a,float length)
        {
            float t=MathF.Abs(a)%(2*length)/length;
            return 1-MathF.Abs(1-t);
        }
        var s=proxy.Art;
        return new(s.X+s.Width*(left+(right-left)*Repeat(travel,11)),
            s.Y+s.Height*(top+(bottom-top)*Repeat(z,7)));
    }
}

internal sealed partial class Builder
{
    void MarketFloatLantern()
    {
        Turn(8,5,8,5,16,(0,.68f),(2,1),(5,.88f),(7,.56f));
        Turn(8,5,4.6f,3.6f,12,(6,.96f),(8,1),(12,.72f),(14,.24f));
    }

    void MarketBoat(Design design)
    {
        switch(design)
        {
            case Design.MarketSubmarine:
                Turn(82,32,82,32,28,(.5f,.64f),(8,.86f),(16,1),(31,.99f),(42,.74f),(45,.36f));
                Turn(82,30,19,16,16,(33,.92f),(58,1),(61,1),(64,.45f));
                Turn(83,28,2,2,10,(63,1),(71,1));
                Across(18,24,33,(5,34),(6,51),(11,55),(16,55),(17,52));
                Box(117,120,23,25,37,53);
                break;
            case Design.MarketPlantBoat:
                Hull(true,(0,32,43),(15,18,49),(37,6,52),(103,6,52),(124,10,49),(131,17,44));
                Turn(71,33,4,3.6f,14,(13,1),(95,.93f),(114,.80f));
                Box(77,88,26,38,13,42);
                Box(91,123,12,36,13,39);
                for(int x=25;x<=55;x+=10)
                    Turn(x,26,7,7,12,(15,.65f),(18,1),(29,.75f));
                break;
            case Design.MarketCoffeeBoat:
                Hull(true,(0,13,37),(8,6,41),(29,3,43),(83,3,43),(101,8,38),(108,19,29));
                Eaves(11,40,2,(2,41),(7,48),(98,48),(103,42));
                foreach(int x in new[]{7,97})
                {
                    Box(x,x+3,10,14,13,43);
                    Box(x,x+3,37,40,13,43);
                }
                Box(11,97,10,20,13,26);
                break;
            case Design.MarketMermaidShip:
                Hull(true,(0,19,38),(12,10,50),(47,4,62),(127,3,62),(183,4,54),
                    (225,10,47),(250,18,43),(271,29,36));
                Box(6,44,9,44,14,36);
                Box(32,132,12,47,14,49);
                Eaves(9,53,3,(28,52),(35,59),(126,59),(135,51));
                Box(75,116,6,15,29,61);
                Turn(42,49,8,7,14,(39,.72f),(41,1),(66,1),(70,.68f));
                Turn(185,28,2,2,10,(13,1),(38,1));
                break;
            case Design.MarketRedBoat:
                Hull(true,(0,20,33),(8,10,39),(31,3,45),(100,4,44),(124,8,39),(143,22,28));
                Gable(12,36,13,3,9,39,2,(1,33),(27,54),(56,33));
                Box(61,95,19,35,15,27);
                Turn(104,19,7,6,10,(13,1),(24,.9f));
                break;
            case Design.MarketPurpleBoat:
                Hull(true,(0,26,35),(26,19,40),(45,10,49),(81,3,56),(173,3,56),(205,8,52),(216,15,43));
                Box(75,132,12,44,14,49);
                Across(74,135,45,(7,45),(10,52),(42,52),(46,47));
                Box(136,169,15,36,14,32);
                Turn(185,32,8,7,14,(14,1),(32,.91f));
                Turn(201,23,8,7,14,(14,1),(32,.91f));
                break;
            case Design.MarketGreenBoat:
                Hull(true,(0,29,38),(14,12,40),(40,5,44),(190,5,44),(220,16,41),(233,34,38));
                Across(83,150,16,(8,29),(13,38),(24,43),(34,40),(42,31));
                foreach(int x in new[]{30,48,172,198})
                    Turn(x,25,4,4,12,(13,1),(19,1),(24,.32f),(27,.36f));
                break;
            case Design.MarketDinghy:
                Hull(false,(1,16,41),(7,7,47),(16,2,52),(34,2,52),(48,6,47),(57,19,38));
                Box(5,49,22,25,15,17);
                Box(9,45,45,48,15,17);
                break;
        }
    }
}
