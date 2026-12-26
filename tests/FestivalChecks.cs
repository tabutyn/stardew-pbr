namespace StardewPBR;

internal static class FestivalChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(FestivalArt.Sheet(@"Maps\desert_festival_tilesheet") &&
            !FestivalArt.Sheet("Maps/desert_festival_tilesheet_text") &&
            FestivalArt.Tile(Design.MapFestivalStall,6,0,331) &&
            FestivalArt.Tile(Design.MapFestivalStall,0,0,332) &&
            !FestivalArt.Tile(Design.MapFestivalStall,0,6,256),
            "desert festival booths keep both cloth variants and omit nearby shade and furniture tiles");
        check(FestivalArt.Tile(Design.MapFestivalEggTent,3,0,259) &&
            FestivalArt.Tile(Design.MapFestivalEggTent,3,8,515) &&
            !FestivalArt.Tile(Design.MapFestivalEggTent,2,0,258) &&
            FestivalArt.Tile(Design.MapFestivalKitchen,2,0,783) &&
            FestivalArt.Tile(Design.MapFestivalKitchen,3,7,1008) &&
            !FestivalArt.Tile(Design.MapFestivalKitchen,6,2,851),
            "egg tent and kitchen tie their own apex, slopes and serving windows together");
        var stall=Builder.Make(Design.MapFestivalStall,112,128,55);
        check(stall.Column(7,27)>stall.Column(56,27) &&
            stall.Underside(56,27)>42 && stall.Underside(6,49)==0 &&
            stall.Column(6,49)>40,
            "sagging fabric spans the booth with open interior and grounded posts");
        var tent=Builder.Make(Design.MapFestivalEggTent,112,144,61);
        var kitchen=Builder.Make(Design.MapFestivalKitchen,112,128,62);
        check(tent.Column(56,28)>tent.Column(13,28)+30 &&
            tent.Column(56,5)>0 && kitchen.Column(53,30)>kitchen.Column(5,30)+15 &&
            kitchen.Underside(53,30)>40,
            "festival tent tapers up to a point and the serving counter sits under separate roof cloth");
        check(FestivalStreetArt.Tile(Design.MapFestivalArena,3,5,164) &&
            !FestivalStreetArt.Tile(Design.MapFestivalArena,5,6,675) &&
            FestivalStreetArt.Tile(Design.MapFestivalAidTent,0,4,146) &&
            FestivalStreetArt.Tile(Design.MapFestivalWagon,1,4,795) &&
            !FestivalStreetArt.Tile(Design.MapFestivalWagon,0,2,728) &&
            FestivalStreetArt.Tile(Design.MapFestivalPig,0,0,728),
            "arena, medic tent, parked wagon and pig match independent source footprints");
        check(FestivalStreetArt.Tile(Design.MapFestivalCotSide,0,2,27) &&
            FestivalStreetArt.Tile(Design.MapFestivalCotFront,0,2,94) &&
            !FestivalStreetArt.Tile(Design.MapFestivalCotFront,0,2,88),
            "side and front cots preserve their distinct atlas rows");
        var wagon=Builder.Make(Design.MapFestivalWagon,96,80,34);
        var pig=Builder.Make(Design.MapFestivalPig,32,48,14);
        check(wagon.Column(48,18)>wagon.Column(19,31) &&
            wagon.Underside(12,18)>4 && pig.Column(16,6)>30 && pig.Underside(27,6)>0,
            "merchant wagon rides above the dirt and the pig has a separate parasol");
        var cot=Builder.Make(Design.MapFestivalCotSide,48,48,19);
        check(cot.Column(7,10)>0 && cot.Underside(23,10)>5 &&
            cot.Underside(3,15)==0,
            "the cots keep an open gap under the mattress and grounded legs");

    }
}
