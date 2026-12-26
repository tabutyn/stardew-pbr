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
    }
}
