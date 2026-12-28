namespace StardewPBR;

// Native 32-column seasonal Town sheet. Coordinates here are source tiles,
// independent of viewport origin and of the map layer carrying the paint.
internal static class TownStreet
{
    internal const string Page="cliffs-map-Town-streets";
    internal static readonly (Design Model,int X,int Y,int Frame,string Name)[] Doors={
        (Design.MapClinicShops,36,55,579,"Harvey's Clinic and Pierre's"),
        (Design.MapSaloon,45,70,596,"Stardrop Saloon"),
        (Design.MapAlexHouse,57,63,339,"George and Evelyn's house"),
        (Design.MapTrailer,72,68,753,"Trailer"),
        (Design.MapBlacksmith,94,81,252,"Blacksmith"),
        (Design.MapMuseum,101,89,871,"Museum and Library"),
        (Design.MapMayorHouse,58,85,728,"Mayor's Manor"),
        (Design.MapHaleyHouse,20,88,257,"Emily and Haley's house"),
        (Design.MapSamHouse,10,85,331,"Sam and Jodi's house"),
        (Design.MapCommunityHall,52,19,1541,"Community Center"),
        (Design.MapMarket,95,50,1925,"JojaMart")
    };
    internal static readonly (string Id,string Label,int X,int Y)[] Stops=Doors
        .Select(d=>("town:"+d.Model,d.Name,d.X,d.Y+3)).Concat(new[]{
            ("town:MapTownFountain","Fountain",26,31),
            ("town:Tree","Town street tree",31,58),
            ("town:Shrub","Large Town shrub",94,75),
            ("town:Bush","Small Town shrub",91,102),
            ("town:MapTownLamp","Streetlamp",24,55),
            ("town:MapTownFence","Picket fence",52,58),
            ("town:MapTownBin","Town trash can",48,72),
            ("town:MapTownSwings","Playground swings",16,16),
            ("town:MapTownSlide","Playground slide",20,16),
            ("town:TownPlanter","Town flower bed",17,63),
            ("town:TownBench","Park bench",18,65),
            ("town:TownSideBench","Side-facing bench",17,59),
            ("town:TownSewer","Sewer cover",35,97),
            ("town:TownGrave","Headstone",42,86),
            ("town:TownGraveSide","Side-facing headstone",42,91),
            ("town:TownKennel","Kennel",53,68),
            ("town:TownDogSign","Kennel fence sign",53,71),
            ("town:TownTire","Loose tire",74,72),
            ("town:TownPickup","Mayor’s truck",66,86),
            ("town:TownPot","Potted flowers",66,91),
            ("town:TownYardPot","Yard planter",11,88),
            ("town:TownBridge","Stone bridge front",74,53),
            ("town:TownStump","Cut tree stump",88,100),
            ("town:TownBoiler","Forge boiler and duct",100,81),
            ("town:TownParcel","Joja crate",108,52),
            ("town:TownPair","Stacked Joja crates",107,51),
            ("town:TownJoin","Joja recruitment board",98,53),
            ("town:TownBillboard","Joja billboard",87,48),
            ("town:TownPebble","Small stones",116,43),
            ("town:TownBloom","Roadside flowers",117,43),
            ("town:TownTimber","Timber enclosure",110,28),
            ("town:TownTimberPost","Log bollard",107,28),
            ("town:TownTimberBox","Wooden trough",114,28),
            ("town:TownRail","Timber rails",94,104),
            ("town:TownParcelBin","Blue parcel bin",110,49),
            ("town:TownMail","Mailbox",8,89),
            ("town:TownRightBench","East-facing bench",46,80),
            ("town:TownMarker","Short headstone",51,87),
            ("town:TownPots","Seasonal Town display",34,79),
            ("town:TownChair","Patio chair",75,70),
            ("town:TownTable","Patio table and green bottle",74,70),
            ("town:TownPicnic","Picnic table",34,39),
            ("town:TownCoping","Garden curb",63,16),
            ("town:TownSpade","Garden spade",67,21),
            ("town:TownBoard","Loose timber",66,21),
            ("town:TownDesk","Display counter",88,93),
            ("town:TownBarrel","Forge barrel",90,82),
            ("town:TownChest","Supply chest",102,81),
            ("town:TownCart","Ore cart",105,80),
            ("town:TownTuft","Grass clump",38,98),
            ("town:TownBird","Spring rider",24,12),
            ("town:TownTrough","Window box",34,58),
            ("town:TownPlantedBox","Planted window box",35,58),
            ("town:TownCap","Brown mushroom",69,7),
            ("town:TownSeed","Tree seed",67,7),
            ("town:TownLeaves","Leaf rosette",53,6),
            ("town:TownParapet","Bridge side walls",55,105),
            ("town:TownRound","Discarded metal and red scraps",57,72),
            ("town:MapMarketVan","Joja delivery van",103,54)
        }).ToArray();

    internal static string? Target(Frame frame,int worldX,int worldY)
    {
        int x=worldX-frame.Area.X,y=worldY-frame.Area.Y;
        if((uint)x>=frame.Width || (uint)y>=frame.Height)return null;
        int id=frame.Owner[x+y*frame.Width];
        if((uint)id>=frame.Sprites.Length)return null;
        var design=frame.Sprites[id].Design;
        if(design==Design.MapMarketVan)return "town:MapMarketVan";
        if(TownDetails.Model(design))return "town:"+TownDetails.ReviewKey(design);
        if(design==Design.MapTownFountain || Fixture(design) || Building(design))
            return "town:"+design;
        return frame.World.TownPlants?.GetValueOrDefault(id);
    }

    internal static bool Fixture(Design model)=>TownDetails.Model(model) || model is Design.MapTownLamp or Design.MapTownFence or
        Design.MapTownBin or Design.MapTownSwings or Design.MapTownSlide;

    internal static bool QuestIndicator(float x,float y,float u,float v,float w,float h,float drawWidth,float drawHeight)
    {
        static bool Near(float actual,float expected)=>Math.Abs(actual-expected)<.02f;
        bool Bubble(float left,float top,float sourceX,float sourceY,int width,int height)=>
            Near(x,left) && Math.Abs(y-top)<=3 && Near(u,sourceX) && Near(v,sourceY) &&
            Near(w,width) && Near(h,height) && Near(drawWidth,width) && Near(drawHeight,height);
        return Bubble(654,868,141,465,20,24) || Bubble(658,872,175,425,12,12);
    }

    // Match both ends before adopting a repeated lamp, bin or picket
    // column. A single matching tile can be a reused decoration.
    internal static (Design Model,int Rows) Column(int first)=>first switch
    {
        907=>(Design.MapTownLamp,4),
        46=>(Design.MapTownBin,2),
        800 or 801 or 802 or 896 or 897 or 898=>(Design.MapTownFence,2),
        _=>default
    };

    internal static bool Playground(int x,int y,int index)=>
        (uint)x<10 && (uint)y<5 && index==1127+x+y*32;

    internal static bool Building(Design model)
    {
        foreach(var door in Doors)if(door.Model==model)return true;
        return false;
    }

    // The review copy has no executable door actions. Reuse the shell
    // finder only on the stock door stamp, still requiring a connected facade.
    internal static Design Door(int x,int y,int index)
    {
        foreach(var door in Doors)
            if(x==door.X && y==door.Y && index==door.Frame)return door.Model;
        return Design.None;
    }

    internal static bool Gable(int x,int y,int index)=>y switch
    {
        -2=>x is >=2 and <=4 && index==279+x,
        -1=>x is >=2 and <=4 && index==311+x || x is >=5 and <=11 && index==340+x,
        _=>false
    };

    // The outside columns next to the thin trunk belong to the stone
    // plaza. Do not pull paving or the hedge next door into its stencil.
    internal static MapTree? Plant(int x,int y,int index)
    {
        int col=index%32,row=index/32;
        if(row is >=24 and <=27 && col is >=14 and <=17 ||
           row is >=28 and <=30 && col is 15 or 16)
            return new(x-col+14,y-row+24,4,7,14,24);
        if(row is >=24 and <=26 && col is >=18 and <=20)
            return new(x-col+18,y-row+24,3,3,18,24);
        if(row is 27 or 28 && col is 18 or 19)
            return new(x-col+18,y-row+27,2,2,18,27);
        return null;
    }
}
