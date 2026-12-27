namespace StardewPBR;

internal static class ResortArt
{
    internal static int CoveredCliffFoot(int x,int y,int tile)=>(x,y,tile) switch
    {
        (30,20,1359)=>541,
        (31,20,1360)=>539,
        (32,21,1393)=>540,
        (33,21,1394)=>365,
        _=>0
    };

    internal readonly record struct Part(Design Model,int X,int Y,int Columns,int Rows,int First,int Foot,int FootColumn=0)
    {
        internal bool Match(int x,int y,int index)
        {
            if((uint)x>=Columns || (uint)y>=Rows)return false;
            if(Model!=Design.MapResortUmbrella || y<2)
                return index==First+x+y*32;
            return x==1 && index==1357+(y-2)*32;
        }
    }

    internal static readonly Part[] Parts=
    {
        new(Design.MapResortBar,12,16,6,7,1280,1472),
        new(Design.MapResortCabana,20,16,7,7,1299,1494,3),
        new(Design.MapResortUmbrella,9,23,3,4,1292,1389,1),
        new(Design.MapResortUmbrella,25,22,3,4,1292,1389,1),
        new(Design.MapResortUmbrella,27,25,3,4,1289,1389,1),
        new(Design.MapResortSeat,11,25,1,3,1286,1350),
        new(Design.MapResortSeat,20,22,1,2,1286,1318),
        new(Design.MapResortSeat,30,27,1,2,1286,1318),
        new(Design.MapResortStool,13,23,1,1,1350,1350),
        new(Design.MapResortTable,15,21,1,2,1319,1351),
        new(Design.MapResortTable,31,27,1,2,1319,1351)
    };

    internal static bool IsModel(Design design) =>
        design is Design.MapResortBar or Design.MapResortCabana or Design.MapResortUmbrella or
            Design.MapResortSeat or Design.MapResortStool or Design.MapResortTable;

    // Sand and contact-shadow colors are opaque in this atlas. Keep them
    // on the floor beneath the raised furniture and umbrella pedestals.
    internal static bool PaintOnly(Design design,byte r,byte g,byte b)=>design switch
    {
        Design.MapResortUmbrella=>(r,g,b) is (216,166,95) or (196,138,83) or (238,186,106) or (255,220,140),
        Design.MapResortSeat or Design.MapResortStool or Design.MapResortTable=>
            (r,g,b) is (127,95,77) or (105,82,69) or (196,138,83),
        _=>false
    };
}

internal sealed partial class Builder
{
    void ResortCabana(bool enclosed)
    {
        // Both roofs extend past their structural supports. The bar opens
        // to the sand on three sides; the rear cabana has a continuous wall.
        if(enclosed)
        {
            Box(7,106,9,46,0,5);
            Box(12,100,13,43,5,46);
            Roof(9,49,42,(0,45),(46,65),(66,65),(112,44));
            Box(50,55,6,12,0,23);
            Box(73,78,6,12,0,23);
        }
        else
        {
            Roof(2,45,39,(0,40),(45,65),(53,65),(96,39));
            foreach(int x in new[]{8,84})
            {
                Box(x,x+5,2,8,0,43);
                Box(x,x+5,38,44,0,42);
            }
            Box(7,57,5,20,0,14);
            Box(5,59,4,22,13,17);
        }
    }

    void ResortFurniture(Design model)
    {
        bool tall=model==Design.MapResortSeat;
        float rear=tall?13:10;
        float seat=tall?15:8;
        Box(1,15,1,rear,seat,seat+2);
        foreach(int x in new[]{2,12})
        {
            Box(x,x+2,2,4,0,seat);
            Box(x,x+2,rear-2,rear,0,tall?27:seat);
        }
        if(tall)
        {
            // Wicker is a texture on the back, with a bent top rail.
            Box(2,14,11,14,seat+2,27);
            Roof(11,14,26,(2,25),(4,29),(12,29),(14,25));
        }
        else if(model==Design.MapResortTable)
            Turn(8,6,3,3,12,(seat+2,.76f),(seat+7,1),(seat+8,1));
    }

    void ResortUmbrella()
    {
        Turn(24,17,7,5,16,(0,.82f),(2,1),(4,.63f),(5,.42f));
        Turn(24,17,1.65f,1.65f,12,(2,1),(38,1));
        Turn(24,17,24,15,20,(32,1),(35,.99f),(39,.75f),(44,.2f),(45,.08f));
    }
}
