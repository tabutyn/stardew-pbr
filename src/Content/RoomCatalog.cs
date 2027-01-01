namespace StardewPBR;

// One registration links the stable design, native paint, shell dimensions,
// template and optional measured mesh. Coordinates belong to map placement.
internal sealed partial class Builder
{
    internal delegate Structure? RoomFit(Sprite sprite,Cutout art,byte[] mask);
    internal sealed record RoomProfile(Design Id,int Width,int Height,int Depth,Action<Builder> Template,
        RoomFit? Fit=null,Func<int,bool,bool>? Tile=null,bool Raised=false,bool Appliance=false,
        int TownTile=-1,int Lift=0,int Surface=0,bool Tabletop=false)
    {
        internal bool Saloon=>Tile!=null;
        internal bool Shared=>TownTile>=0;
        internal int Stamp(int x,int y)=>TownTile+x+32*y;
        internal Structure? FitPaint(Sprite sprite,Cutout art,byte[] mask)=>
            sprite.Width==Width && sprite.Height==Height?Fit?.Invoke(sprite,art,mask):null;
    }

    static RoomFit Measure(Func<byte[],Func<int,int,uint>,Structure> fit)=>
        (s,art,mask)=>fit(mask,(x,y)=>art.Pixel(s.X+x,s.Y+y));

    static RoomProfile Manor(Design id,int width,int height,int depth)=>
        new(id,width,height,depth,b=>b.ManorFixtureTemplate(id),
            (s,art,mask)=>FitManorFixture(s,mask,(x,y)=>art.Pixel(s.X+x,s.Y+y)));

    static RoomProfile Town(Design design,int first,int width,int rows,int depth,Action<Builder> build,int lift=0,int surface=0,bool tabletop=false)=>
        new(design,width*16,rows*16,depth,build,Raised:true,TownTile:first,Lift:lift,Surface:surface,Tabletop:tabletop);

    // ToDictionary rejects a second registration for a design at startup.
    internal static readonly IReadOnlyDictionary<Design,RoomProfile> Rooms=new RoomProfile[]
    {
        new(Design.MapSaloonHearth,32,80,26,b=>b.MapSaloonHearth(),Measure(FitSaloonHearth),
            (n,alt)=>!alt && n is 666 or 667 or 698 or 699 or 730 or 731 or 762 or 763 or 794 or 795,Raised:true),
        new(Design.MapSaloonCounter,192,64,24,b=>b.MapSaloonCounter(),Measure(FitSaloonCounter),
            (n,alt)=>alt?n==1047:n is 829 or 861 or 885 or 893 or 917 or 918 or 919 or 949 or 950),
        new(Design.MapSaloonShelves,128,64,16,b=>b.MapSaloonShelves(),Raised:true,
            Tile:(n,alt)=>!alt && n is >=845 and <=852 or >=877 and <=884 or >=909 and <=916 or >=941 and <=948),
        new(Design.MapSaloonCooler,32,48,18,b=>b.MapSaloonCabinet(false),Measure(FitSaloonCooler),
            (n,alt)=>alt && n is 14 or 15 or 46),
        new(Design.MapSaloonJukebox,32,48,18,b=>b.MapSaloonJukebox(),FitSaloonFixture,
            (n,alt)=>!alt && n is 664 or 665 or 696 or 697 or 728 or 729,Appliance:true),
        new(Design.MapSaloonArcade,16,32,14,b=>b.MapSaloonCabinet(true),FitSaloonFixture,
            (n,alt)=>!alt && n is 1410 or 1411 or 1442 or 1443 or 1474 or 1475,Appliance:true),
        new(Design.MapSaloonVendor,32,48,18,b=>b.MapSaloonCabinet(false),FitSaloonFixture,
            (n,alt)=>!alt && n is 1412 or 1413 or 1444 or 1445 or 1476 or 1477,Appliance:true),
        new(Design.MapSaloonPool,80,48,36,b=>b.MapSaloonPool(),FitSaloonFixture,
            (n,alt)=>!alt && n is >=1415 and <=1419 or >=1447 and <=1451 or >=1479 and <=1483,Raised:true,Appliance:true),
        new(Design.MapSaloonStool,16,32,16,b=>b.MapSaloonStool(),(_,_,mask)=>FitSaloonStool(mask),
            (n,alt)=>!alt && n is 854 or 886,Raised:true),
        new(Design.MapSaloonBear,32,64,24,b=>b.MapSaloonBear(),Measure(FitSaloonBear),
            (n,alt)=>!alt && n is 1376 or 1377 or 1408 or 1409 or 1440 or 1441 or 1472 or 1473),
        Manor(Design.MapManorHearth,32,80,20),
        Manor(Design.MapManorDining,48,64,43),
        Manor(Design.MapManorLedger,32,32,23),
        Manor(Design.MapManorNotice,32,32,4),
        Manor(Design.MapManorPrize,16,48,16),
        Manor(Design.MapManorLost,16,48,16),
        Manor(Design.MapManorBed,32,64,34),
        Manor(Design.MapManorSettee,32,48,24),
        Manor(Design.MapManorSeatNorth,16,32,12),
        Manor(Design.MapManorSeatSouth,16,16,12),
        Manor(Design.MapManorSeatLeft,16,32,12),
        Manor(Design.MapManorSeatRight,16,32,12),
        Town(Design.RoomCupboard,598,1,2,16,b=>b.Cooktop(Design.RoomCupboard),surface:14),
        Town(Design.RoomDrawers,599,1,2,16,b=>b.Cooktop(Design.RoomDrawers),surface:14),
        Town(Design.RoomRange,600,1,2,16,b=>b.Cooktop(Design.RoomRange)),
        Town(Design.RoomSink,569,1,3,16,b=>b.Cooktop(Design.RoomSink)),
        Town(Design.RoomFridge,570,1,3,16,b=>b.EnamelFridge()),
        Town(Design.RoomDishRack,530,2,2,8,b=>b.DishRack(),24),
        Town(Design.RoomCanisters,399,1,1,12,b=>b.CounterTins(),tabletop:true),
        Town(Design.RoomPlate,367,1,1,12,b=>b.SupperPlate(),tabletop:true),
        Town(Design.RoomMug,651,1,1,9,b=>b.CoffeeCup(),tabletop:true),
        Town(Design.RoomNightstand,585,1,2,12,b=>b.Nightstand(),surface:12),
        Town(Design.RoomRadio,512,1,1,8,b=>b.Tuner(),tabletop:true),
        Town(Design.RoomLamp,480,1,1,9,b=>b.TableLamp(),tabletop:true),
        Town(Design.RoomSprout,513,1,1,9,b=>b.SaplingPot(),tabletop:true),
        Town(Design.RoomWasteBin,463,1,2,14,b=>b.WasteBin())
    }.ToDictionary(profile=>profile.Id);

    internal static readonly IReadOnlyDictionary<int,RoomProfile> TownStamps=Rooms.Values
        .Where(p=>p.Shared).ToDictionary(p=>p.TownTile);

    internal static bool SharedFitting(Design design)=>Room(design)?.Shared==true;
    internal static RoomProfile? Room(Design id)=>Rooms.GetValueOrDefault(id);
}
