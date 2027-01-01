namespace StardewPBR;

// One registration links the stable design, native paint, shell dimensions,
// template and optional measured mesh. Coordinates belong to map placement.
internal sealed partial class Builder
{
    internal delegate Structure? RoomFit(Sprite sprite,Cutout art,byte[] mask);
    internal readonly record struct RoomLayer(int X,int Y,RoomKey Source,int? Underlay=null);
    internal sealed record RoomProfile(Design Id,int Width,int Height,int Depth,Action<Builder> Template,
        RoomFit? Fit=null,Func<int,bool,bool>? Tile=null,bool Raised=false,bool Appliance=false,
        RoomKey? Origin=null,int Lift=0,int Surface=0,bool Tabletop=false,
        int[]? Pattern=null,BookcaseLayout? Shelf=null,bool Freestanding=false,bool Mounted=false,
        int SurfaceRow=0,int SurfaceRows=1,RoomMotif? Motif=null,
        Func<int,int,int,bool>? Overlay=null,Func<int,uint,bool>? FloorMark=null,RoomLayer[]? Layers=null)
    {
        internal Func<RoomFinish.Surface,uint>? Finish {get;init;}
        internal bool Saloon=>Tile!=null;
        internal bool Shared=>Origin!=null;
        internal int Stamp(int x,int y)
        {
            if(Layers!=null)
            {
                foreach(var m in Layers)
                    if(m.X==x && m.Y==y)return m.Source.Tile;
                return -1;
            }
            if(Pattern!=null)return Pattern[y*(Width/16)+x];
            var key=Origin!.Value;
            return key.Tile+x+key.Columns*y;
        }
        // Most assemblies have one source per cell. A complete layered
        // drawing can require several sources in the same cell and mix sheets.
        internal IEnumerable<RoomLayer> Parts()
        {
            if(Layers!=null)return Layers;
            return Rectangle();
        }
        IEnumerable<RoomLayer> Rectangle()
        {
            for(int y=0;y<Height/16;y++)
            for(int x=0;x<Width/16;x++)yield return new(x,y,Origin!.Value with {Tile=Stamp(x,y)});
        }
        internal bool Owns(int u,int v)
        {
            if(Motif==null || Origin is not { } key)return true;
            int tile=Motif.Stamp(u/16+v/16*key.Columns);
            int i=Pattern==null?(tile/key.Columns-key.Tile/key.Columns)*(Width/16)+
                tile%key.Columns-key.Tile%key.Columns:Array.IndexOf(Pattern,tile);
            return i>=0 && Motif.Owns(i%(Width/16)*16+u%16,i/(Width/16)*16+v%16);
        }
        internal Structure? FitPaint(Sprite sprite,Cutout art,byte[] mask)=>
            sprite.Width==Width && sprite.Height==Height?Fit?.Invoke(sprite,art,mask):null;
    }

    static RoomFit Measure(Func<byte[],Func<int,int,uint>,Structure> fit)=>
        (s,art,mask)=>fit(mask,(x,y)=>art.Pixel(s.X+x,s.Y+y));

    static RoomProfile Manor(Design id,int width,int height,int depth)=>
        new(id,width,height,depth,b=>b.ManorFixtureTemplate(id),
            (s,art,mask)=>FitManorFixture(s,mask,(x,y)=>art.Pixel(s.X+x,s.Y+y)));

    static RoomProfile Town(Design design,int first,int width,int rows,int depth,Action<Builder> build,int lift=0,int surface=0,bool tabletop=false)=>
        new(design,width*16,rows*16,depth,build,Raised:true,Origin:new("towninterior",32,first),Lift:lift,Surface:surface,Tabletop:tabletop);

    // Repeat the centre plank rows between the rear edge and
    // the front apron. Only whole rows of the top hold settings.
    static RoomProfile Dining(Design id,int leaves)
    {
        int depth=11+16*leaves;
        var pattern=Enumerable.Range(0,3*(leaves+2)).Select(i=>
            (i<3?472:i/3==leaves+1?536:504)+i%3).ToArray();
        return Town(id,472,3,leaves+2,depth,b=>b.DiningTable(depth),surface:10) with
            {Freestanding=true,Pattern=pattern,SurfaceRow=1,SurfaceRows=leaves};
    }

    // The crown, spine openings and feet repeat horizontally. The
    // actual number of shelves comes from the courses between the ends.
    internal static BookcaseLayout LibraryLayout(int width,int height,int depth)
    {
        var bays=new List<int>();
        if(depth==8)bays.AddRange(new[]{11,16});
        for(int y=16;y<height-16;y+=16)
        {
            bays.AddRange(new[]{y+2,y+9,y+11,y+16==height-16?y+18:y+16});
        }
        bays.AddRange(new[]{height-12,height-6});
        return new(width,height,depth,3,width-3,bays.ToArray(),Library:true);
    }

    static RoomProfile Library(Design design,int first,bool tall=false)
    {
        int height=tall?64:48,depth=first==577?8:14;
        var layout=LibraryLayout(32,height,depth);
        return new(design,32,height,depth+1,b=>b.LibraryCase(layout),Raised:true,
            Origin:new("towninterior",32,first),Shelf:layout,Surface:height-depth-1,
            Pattern:tall?new[]{first,first+1,first+32,first+33,first+32,first+33,first+64,first+65}:null);
    }

    // A continuous cabinet can have additional bays. Validate both
    // end pieces, every interior drawing and the complete plinth. Only
    // the measured column count affects its shape. Keep all the actual
    // shelf stamps for native paint and member selection.
    internal static RoomProfile? Shelving(RoomProfile source,Func<int,int,int,bool> has)
    {
        if(!has(0,0,579))return null;
        int w=1;
        while(has(w,0,640))w++;
        if(!has(w,0,580))return null;
        w++;
        var pattern=new List<int>{579};
        for(int i=1;i<w-1;i++)pattern.Add(640);
        pattern.Add(580);
        int rows=1;
        while(has(0,rows,611))
        {
            pattern.Add(611);
            for(int x=1;x<w-1;x++)
            {
                int tile=has(x,rows,672)?672:has(x,rows,673)?673:has(x,rows,770)?770:
                    has(x,rows,612)?612:-1;
                if(tile<0)return null;
                pattern.Add(tile);
            }
            if(!has(w-1,rows,612))return null;
            pattern.Add(612);
            rows++;
        }
        // A short case can consist of just the top and the foot course.
        for(int x=0;x<w;x++)
        {
            int tile=x==0?643:x==w-1?644:704;
            if(!has(x,rows,tile))return null;
            pattern.Add(tile);
        }
        int height=16*(rows+1);
        return source with {Width=w*16,Height=height,Surface=height-source.Depth,Pattern=pattern.ToArray()};
    }

    // ToDictionary rejects a second registration for a design at startup.
    internal static readonly IReadOnlyDictionary<Design,RoomProfile> Rooms=new RoomProfile[]
    {
        Town(Design.RoomBrickHearth,666,2,5,16,b=>b.RoomChimney(true)) with {Freestanding=true,Finish=static s=>s.BrickHearth()},
        Town(Design.RoomStoneHearth,668,2,5,16,b=>b.RoomChimney(false)) with {Freestanding=true,Finish=static s=>s.BrickHearth()},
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
        Dining(Design.RoomLongTable,2) with {Finish=static s=>s.LongTable()},
        Town(Design.RoomRedSale,1996,2,2,23,b=>b.SaleStand(Design.RoomRedSale)) with {Freestanding=true,Finish=static s=>s.RedSale()},
        Town(Design.RoomGreenSale,2058,2,2,23,b=>b.SaleStand(Design.RoomGreenSale)) with {Freestanding=true,Finish=static s=>s.RedSale()},
        Town(Design.RoomOrangeSale,2060,2,2,23,b=>b.SaleStand(Design.RoomOrangeSale)) with {Freestanding=true,Finish=static s=>s.RedSale()},
        Town(Design.RoomPurpleSale,2062,2,2,23,b=>b.SaleStand(Design.RoomPurpleSale)) with {Freestanding=true,Finish=static s=>s.RedSale()},
        Town(Design.RoomFruitRack,1870,5,3,24,b=>b.FruitRack()) with {Freestanding=true,Finish=static s=>s.FruitRack()},
        Town(Design.MapShopShelf,954,6,3,17,b=>b.MapShopShelf(false)) with {Freestanding=true,Fit=FitShopFixture,Finish=RoomFinish.Projected},
        Town(Design.RoomPalmPot,1136,1,3,13,b=>b.PalmPot()) with {Freestanding=true,Finish=RoomFinish.Projected},
        MarketShelf(Design.RoomSpiceShelf,1019) with {Finish=static s=>s.SpiceShelf()},
        MarketShelf(Design.RoomProduceShelf,1307) with {Finish=static s=>s.SpiceShelf()},
        MarketShelf(Design.RoomPantryShelf,1304) with {Finish=static s=>s.SpiceShelf()},
        Town(Design.RoomGroceryTill,1162,3,2,16,b=>b.GroceryTill()) with {Freestanding=true,Finish=static s=>s.GroceryTill()},
        Chiller(Design.RoomColdCase,3) with {Finish=static s=>s.ColdCase()},
        Chiller(Design.RoomLongColdCase,6) with {Finish=static s=>s.ColdCase()},
        Aisle(Design.RoomShortAisle,2,1) with {Finish=static s=>s.SingleAisle()},
        Aisle(Design.RoomLongAisle,6,2) with {Finish=static s=>s.SingleAisle()},
        Aisle(Design.RoomLowAisle,1,1) with {Finish=static s=>s.SingleAisle()},
        Aisle(Design.RoomSingleAisle,6,2,1) with {Finish=static s=>s.SingleAisle()},
        Dining(Design.RoomDiningTable,1) with {Finish=static s=>s.LongTable()},
        new(Design.RoomWallFountain,48,80,32,b=>b.WallFountain(),Raised:true,Origin:new("carolinegreenhousetiles",8,88),
            Pattern:new[]{-1,88,-1,-1,96,-1,-1,104,127,28,112,124,122,120,121},Freestanding:true,Motif:RoomMotif.Spring) {Finish=static s=>s.WallFountain()},
        Planter(Design.RoomCitrus,64,3,4,16,b=>b.OrnamentalTree(true)) with
            {Pattern=new[]{64,65,66,72,73,74,-1,81,-1,-1,89,-1},Finish=static s=>s.Citrus()},
        Planter(Design.RoomTeaTree,5,3,3,16,b=>b.OrnamentalTree(false)) with
            {Pattern=new[]{5,6,7,13,14,15,-1,22,-1},Finish=static s=>s.TeaTree()},
        Planter(Design.RoomBlossom,67,1,4,40,b=>b.FlowerBox(false)) with {Finish=static s=>s.Blossom()},
        Planter(Design.RoomIris,68,1,4,40,b=>b.FlowerBox(true)) with {Finish=static s=>s.Blossom()},
        Planter(Design.RoomBerry,16,3,2,16,b=>b.BerryBox()) with {Finish=static s=>s.Berry()},
        new(Design.RoomCompactKitchen,48,48,19,b=>b.CompactKitchen(),Raised:true,Origin:new("farmhouse_tiles",12,232),Freestanding:true) {Finish=static s=>s.CompactKitchen()},
        new(Design.RoomPhoneHutch,32,48,15,b=>b.PhoneHutch(),Raised:true,Origin:new("towninterior_2",32,16),Freestanding:true) {Finish=static s=>s.PhoneHutch()},
        new(Design.RoomLily,32,32,10,b=>b.HangingLily(),Raised:true,Origin:new("towninterior_2",32,262),Mounted:true) {Finish=RoomFinish.Projected},
        Town(Design.RoomReadingDesk,623,2,3,26,b=>b.ReadingDesk(32),surface:11) with
            {Pattern=new[]{623,625,655,657,687,689},SurfaceRow=1,Freestanding=true,Finish=static s=>s.ReadingDesk()},
        Town(Design.RoomReadingTable,623,3,3,26,b=>b.ReadingDesk(48),surface:11) with
            {SurfaceRow=1,Freestanding=true,Finish=static s=>s.ReadingDesk()},
        Town(Design.RoomLibraryDesk,679,2,2,12,b=>b.LibraryDesk(false)) with
            {Pattern=new[]{679,680,775,776},Freestanding=true,Finish=static s=>s.LibraryDesk()},
        Town(Design.RoomLibraryLamp,679,2,2,12,b=>b.LibraryDesk(true)) with
            {Pattern=new[]{679,777,775,776},Freestanding=true,Finish=static s=>s.LibraryDesk()},
        new(Design.RoomSideDesk,16,48,25,b=>b.SideDesk(25),Raised:true,Origin:new("towninterior_2",32,497),
            Surface:12,SurfaceRow:1,Freestanding:true) {Finish=static s=>s.SideDesk()},
        new(Design.RoomLongSideDesk,16,64,41,b=>b.SideDesk(41),Raised:true,Origin:new("towninterior_2",32,497),
            Surface:12,SurfaceRow:1,SurfaceRows:2,Pattern:new[]{497,529,529,561},Freestanding:true) {Finish=static s=>s.SideDesk()},
        new(Design.RoomIvy,16,32,8,b=>b.Ivy(),Raised:true,Origin:new("towninterior_2",32,336),Freestanding:true) {Finish=static s=>s.Ivy()},
        Town(Design.RoomBureau,613,2,2,10,b=>b.Casework(true)) with {Freestanding=true,Finish=static s=>s.Bureau()},
        Town(Design.RoomWritingDesk,482,2,2,10,b=>b.Casework(false),surface:13) with {Freestanding=true,Finish=static s=>s.Bureau()},
        Town(Design.RoomLedger,414,2,1,13,b=>b.Ledger(),tabletop:true) with {Pattern=new[]{414,759},Finish=static s=>s.Ledger()},
        Town(Design.RoomDeskPlant,433,1,1,9,b=>b.DeskPlant(),tabletop:true) with {Finish=static s=>s.DeskPlant()},
        Town(Design.RoomNotice,720,2,1,2,b=>b.Notice()) with {Mounted=true,Finish=static s=>s.Notice()},
        Manor(Design.MapManorPrize,16,48,16),
        Manor(Design.MapManorLost,16,48,16),
        Bedding(Design.RoomCarvedBed,358) with {Finish=static s=>s.CarvedBed()},
        Bedding(Design.RoomGoldBed,354) with {Finish=static s=>s.CarvedBed()},
        Bedding(Design.RoomRedBed,352) with {Finish=static s=>s.CarvedBed()},
        Bedding(Design.RoomGreenBed,418) with {Finish=static s=>s.CarvedBed()},
        Bedding(Design.RoomJadeBed,422) with {Finish=static s=>s.CarvedBed()},
        Bedding(Design.RoomShortBed,358,wideFeet:true) with {Finish=static s=>s.CarvedBed()},
        Bedding(Design.RoomShortRedBed,352,wideFeet:true) with {Finish=static s=>s.CarvedBed()},
        Bedding(Design.RoomDoubleBed,803,wideFeet:true,wide:true) with {Finish=static s=>s.CarvedBed()},
        Bedding(Design.RoomWideBed,352,wide:true) with {Finish=static s=>s.CarvedBed()},
        Town(Design.RoomRedSettee,554,2,3,24,b=>b.RolledSettee(false)) with {Freestanding=true,Finish=static s=>s.RedSettee()},
        Town(Design.RoomTuftedSofa,556,3,2,16,b=>b.TuftedSofa(48)) with {Freestanding=true,Finish=static s=>s.LongTuftedSofa()},
        Town(Design.RoomLongTuftedSofa,556,4,2,16,b=>b.TuftedSofa(64)) with
            {Pattern=new[]{556,557,557,558,588,589,589,590},Freestanding=true,Finish=static s=>s.LongTuftedSofa()},
        Town(Design.RoomCharcoalSettee,718,2,3,24,b=>b.RolledSettee(true)) with {Freestanding=true,Finish=static s=>s.RedSettee()},
        Town(Design.RoomBroadleaf,331,1,2,14,b=>b.Broadleaf()) with {Freestanding=true,Finish=static s=>s.Broadleaf()},
        Town(Design.RoomSpearleaf,369,1,2,14,b=>b.Spearleaf()) with {Freestanding=true,Finish=static s=>s.Broadleaf()},
        Town(Design.RoomRubberPlant,502,1,2,14,b=>b.RubberPlant()) with {Freestanding=true,Finish=static s=>s.RubberPlant()},
        Town(Design.RoomBirdNest,503,1,2,14,b=>b.BirdNest()) with {Freestanding=true,Finish=static s=>s.RubberPlant()},
        Town(Design.RoomParlorPalm,335,3,3,16,b=>b.ParlorPalm()) with
            {Pattern=new[]{335,336,337,-1,368,-1,-1,400,-1},Freestanding=true,Finish=static s=>s.ParlorPalm()},
        Town(Design.RoomChairBack,490,1,2,12,b=>b.NorthChair()) with {Freestanding=true,Finish=static s=>s.ChairBack()},
        Town(Design.RoomChairLeft,360,1,2,12,b=>b.DiningChair(Design.RoomChairLeft)) with {Freestanding=true,Finish=static s=>s.ChairLeft()},
        Town(Design.RoomChairRight,424,1,2,12,b=>b.DiningChair(Design.RoomChairRight)) with {Freestanding=true,Finish=static s=>s.ChairLeft()},
        Town(Design.RoomChairFront,489,1,2,12,b=>b.DiningChair(Design.RoomChairFront)) with {Freestanding=true,Finish=static s=>s.ChairLeft()},
        Town(Design.RoomCushionStool,553,1,1,9,b=>b.DiningChair(Design.RoomCushionStool)) with {Freestanding=true,Finish=static s=>s.ChairLeft()},
        Town(Design.RoomWoodStool,1179,1,1,10,b=>b.WoodStool()) with {Freestanding=true,Finish=static s=>s.WoodStool()},
        Town(Design.RoomCupboard,598,1,2,16,b=>b.Cooktop(Design.RoomCupboard),surface:Worktop) with {Finish=static s=>s.Cupboard()},
        Town(Design.RoomDrawers,599,1,2,16,b=>b.Cooktop(Design.RoomDrawers),surface:Worktop) with {Finish=static s=>s.Cupboard()},
        Town(Design.RoomRange,600,1,2,16,b=>b.Cooktop(Design.RoomRange)) with {Finish=static s=>s.Range()},
        Town(Design.RoomSink,569,1,3,16,b=>b.Cooktop(Design.RoomSink)) with {Finish=static s=>s.Sink()},
        Town(Design.RoomFridge,570,1,3,16,b=>b.EnamelFridge()) with {Finish=static s=>s.Fridge()},
        Town(Design.RoomDishRack,530,2,2,8,b=>b.DishRack(),24) with {Finish=static s=>s.DishRack()},
        Town(Design.RoomBlueSetting,365,1,1,15,b=>b.PlaceSetting(false,false),tabletop:true) with {Finish=static s=>s.BlueSetting()},
        Town(Design.RoomRoseSetting,364,1,1,15,b=>b.PlaceSetting(true,false),tabletop:true) with {Finish=static s=>s.BlueSetting()},
        Town(Design.RoomBlueRoll,332,1,1,15,b=>b.PlaceSetting(false,true),tabletop:true) with {Finish=static s=>s.BlueSetting()},
        Town(Design.RoomRoseRoll,333,1,1,15,b=>b.PlaceSetting(true,true),tabletop:true) with {Finish=static s=>s.BlueSetting()},
        Town(Design.RoomServingBowl,366,1,1,14,b=>b.ServingBowl(),tabletop:true) with {Finish=static s=>s.ServingBowl()},
        Town(Design.RoomCanisters,399,1,1,12,b=>b.CounterTins(),tabletop:true) with {Finish=static s=>s.Canisters()},
        Town(Design.RoomPlate,367,1,1,12,b=>b.SupperPlate(),tabletop:true) with {Finish=static s=>s.Plate()},
        Town(Design.RoomMug,651,1,1,9,b=>b.CoffeeCup(),tabletop:true) with {Finish=static s=>s.Mug()},
        Town(Design.RoomNightstand,585,1,2,12,b=>b.Nightstand(),surface:12) with {Finish=static s=>s.Nightstand()},
        Town(Design.RoomRadio,512,1,1,8,b=>b.Tuner(),tabletop:true) with {Finish=static s=>s.Radio()},
        Town(Design.RoomLamp,480,1,1,9,b=>b.TableLamp(),tabletop:true) with {Finish=static s=>s.Lamp()},
        Town(Design.RoomSprout,513,1,1,9,b=>b.SaplingPot(),tabletop:true) with {Finish=static s=>s.Sprout()},
        Town(Design.RoomBoundLogs,865,1,2,8,b=>b.Firewood(true)) with {Pattern=new[]{865,896},Freestanding=true,Finish=static s=>s.BoundLogs()},
        Town(Design.RoomSplitLogs,865,1,2,8,b=>b.Firewood(false)) with {Freestanding=true,Finish=static s=>s.BoundLogs()},
        Town(Design.RoomWasteBin,463,1,2,12,b=>b.WasteBin()) with {Freestanding=true,Finish=static s=>s.WasteBin()},
        Town(Design.RoomSteelKeg,1322,1,2,12,b=>b.SteelKeg()) with {Freestanding=true,Finish=static s=>s.SteelKeg()},
        new(Design.MapAnimalTools,16,32,9,b=>b.CrossedTimbers(),Raised:true,
            Origin:new("cooptiles",4,59),Freestanding:true,FloorMark:(row,ink)=>row>=63/4*16+8 && StrawShadow(ink)) {Finish=static s=>s.MapAnimalTools()},
        new(Design.MapAnimalBeam,16,48,16,b=>b.LivestockPost(),Raised:true,
            Origin:new("cooptiles",4,64),Freestanding:true,FloorMark:(_,ink)=>StrawShadow(ink)) {Finish=static s=>s.MapAnimalBeam()},
        new(Design.MapAnimalWood,16,32,13,b=>b.SplitLogs(),Raised:true,
            Origin:new("cooptiles",4,58),Freestanding:true,FloorMark:(_,ink)=>StrawShadow(ink)) {Finish=static s=>s.MapAnimalWood()},
        new(Design.MapAnimalBarrel,16,32,13,b=>b.FarmBarrel(),Raised:true,
            Origin:new("cooptiles",4,71),Freestanding:true,FloorMark:(_,ink)=>StrawShadow(ink)) {Finish=static s=>s.MapAnimalBarrel()},
        new(Design.MapAnimalBucket,16,16,10,b=>b.WaterPail(),Raised:true,
            Origin:new("cooptiles",4,57),Freestanding:true,FloorMark:(_,ink)=>StrawShadow(ink)) {Finish=static s=>s.MapAnimalBucket()},
        VanityProfile() with {Finish=static s=>s.Vanity()},
        GameCabinet() with {Finish=RoomFinish.Projected},
        Arcade(Design.RoomPrizePalm,285,9,b=>b.PrizePalm()) with {FloorMark=CarpetShadow,Finish=RoomFinish.Projected},
        Glazed(Design.RoomSnakePot,232,11,b=>b.SnakePot()) with {Finish=RoomFinish.Projected},
        Glazed(Design.RoomAmberPot,233,12,b=>b.AmberPot()) with {Finish=RoomFinish.Projected},
        Glazed(Design.RoomBluePot,234,12,b=>b.BluePot()) with {Finish=RoomFinish.Projected},
        Glazed(Design.RoomRoyalPot,235,12,b=>b.RoyalPot()) with {Finish=RoomFinish.Projected},
        Glazed(Design.RoomAmberJar,236,14,b=>b.AmberJar()) with {Finish=RoomFinish.Projected},
        Glazed(Design.RoomSaguaro,299,12,b=>b.PottedCactus()) with {Finish=RoomFinish.Projected},
        Arcade(Design.RoomReels,201,12,b=>b.ReelMachine(),217) with {Finish=static s=>s.Reels()},
        Arcade(Design.RoomCherryReels,202,12,b=>b.ReelMachine(),217) with {Finish=static s=>s.Reels()},
        Arcade(Design.RoomTokenMachine,200,13,b=>b.CoinKiosk(),216) with {Finish=static s=>s.TokenMachine()},
        Arcade(Design.RoomCardSeat,264,9,b=>b.CardStool()) with {Finish=static s=>s.CardSeat()},
        new(Design.RoomCardTable,48,48,37,b=>b.CardTable(),Raised:true,Origin:new("deserttiles",16,280),
            Freestanding:true,FloorMark:CarpetShadow) {Finish=static s=>s.CardTable()},
        LockerBank(Design.RoomGymBank,3) with {Finish=static s=>s.GymBank()},
        LockerBank(Design.RoomPoolBank,8) with {Finish=static s=>s.GymBank()},
        BathSet(Design.RoomPress,28,b=>b.WeightBench(),142,143,144,157,158,159,-1,173,-1) with {Finish=static s=>s.Press()},
        Bath(Design.RoomWeights,10,b=>b.HandWeight(9,0,8),false,174) with {Finish=RoomFinish.Projected},
        Bath(Design.RoomShowerBench,17,b=>b.SlattedBench(),false,223,238) with {Finish=static s=>s.ShowerBench()},
        BathSet(Design.RoomChangingBooth,48,b=>b.ChangingBooth(),
            130,131,132,145,146,147,160,161,162,175,-1,177,190,-1,192) with
            {Overlay=(x,y,id)=>y<3 && x!=1 && id is 175 or 177 or 192,Finish=static s=>s.ChangingBooth()},
        Bath(Design.RoomBathDoor,16,b=>b.Locker(),false,207,222,237) with {Finish=static s=>s.BathDoor()},
        Bath(Design.RoomBathStool,11,b=>b.BathStool(),false,187,202) with {Finish=static s=>s.BathStool()},
        Bath(Design.RoomBasin,10,b=>b.Washstand(false),true,228,212,201) with {Finish=static s=>s.Basin()},
        Bath(Design.RoomLitBasin,10,b=>b.Washstand(true),true,197,212,201) with {Finish=static s=>s.Basin()},
        Bath(Design.RoomMirrorLeft,2,b=>b.MirrorFrame(true,false),true,196,211) with {Finish=RoomFinish.Projected},
        Bath(Design.RoomMirrorRight,2,b=>b.MirrorFrame(false,true),true,198,213) with {Finish=RoomFinish.Projected},
        Bath(Design.RoomMirrorJoin,2,b=>b.MirrorFrame(true,true),true,195,210) with {Finish=RoomFinish.Projected},
        WalnutProfile() with {Finish=static s=>s.WalnutBed()},
        new(Design.RoomMiniPalm,16,16,9,b=>b.MiniPalm(),Raised:true,
            Origin:new("elliotthousetiles",4,28),Tabletop:true) {Finish=RoomFinish.Projected},
        new(Design.RoomWritingBasket,16,16,10,b=>b.WritingBasket(),Raised:true,
            Origin:new("elliotthousetiles",4,53),Freestanding:true) {Finish=RoomFinish.Projected},
        new(Design.RoomBoundBook,16,16,12,b=>b.BoundBook(),Raised:true,
            Origin:new("elliotthousetiles",4,31),Freestanding:true) {Finish=RoomFinish.Projected},
        new(Design.RoomUprightPiano,64,48,16,b=>b.UprightPiano(),Raised:true,
            Origin:new("elliotthousetiles",4,40),Freestanding:true,Motif:RoomMotif.Piano) {Finish=static s=>s.UprightPiano()},
        new(Design.RoomLetterDesk,32,32,16,b=>b.Stationery(32,true),Raised:true,
            Origin:new("elliotthousetiles",4,14),Freestanding:true,Surface:12) {Finish=static s=>s.LetterDesk()},
        new(Design.RoomPottedDesk,32,32,17,b=>b.Stationery(32,false),Raised:true,
            Origin:new("elliotthousetiles",4,23),Freestanding:true,Pattern:new[]{23,15,18,19},Surface:12) {Finish=static s=>s.LetterDesk()},
        new(Design.RoomPlantStand,16,32,16,b=>b.Stationery(16,false),Raised:true,
            Origin:new("elliotthousetiles",4,23),Freestanding:true,Surface:13) {Finish=static s=>s.LetterDesk()},
        new(Design.RoomOakSeat,16,32,12,b=>b.OakSeat(),Raised:true,
            Origin:new("elliotthousetiles",4,22),Freestanding:true) {Finish=static s=>s.OakSeat()},
        new(Design.RoomTerraceFern,16,16,11,b=>b.TerraceFern(),Raised:true,
            Origin:new("elliotthousetiles",4,11),Tabletop:true) {Finish=RoomFinish.Projected},
        new(Design.RoomInkFlowers,16,16,10,b=>b.InkFlowers(),Raised:true,
            Origin:new("elliotthousetiles",4,29),Tabletop:true) {Finish=RoomFinish.Projected},
        SwitchboardProfile() with {Finish=static s=>s.Switchboard()},
        DamagedDisplayProfile() with {Finish=static s=>s.DamagedDisplay()},
        DamagedRack(Design.RoomWreckLeft,38,96,97,112,113,128,129,144,145) with {Finish=static s=>s.WreckLeft()},
        DamagedRack(Design.RoomWreckRight,77,98,99,128,129,128,129,128,129,144,145,160,161) with {Finish=static s=>s.WreckLeft()},
        DamagedCounter(Design.RoomWreckFront,3) with {Finish=static s=>s.WreckFront()},
        DamagedCounter(Design.RoomWreckLong,6) with {Finish=static s=>s.WreckFront()},
        new(Design.RoomEnamelBin,32,32,22,b=>b.EnamelBin(),Raised:true,
            Origin:new("jojaruins_tilesheet",16,92),Freestanding:true) {Finish=static s=>s.EnamelBin()},
        new(Design.RoomStoneLectern,16,32,13,b=>b.StoneLectern(),Raised:true,
            Origin:new("masterycavetilesheet",15,112),Freestanding:true,Motif:RoomMotif.Lectern) {Finish=static s=>s.StoneLectern()},
        new(Design.RoomParchment,16,16,16,b=>b.Parchment(),Raised:true,
            Origin:new("masterycavetilesheet",15,145),Freestanding:true,Motif:RoomMotif.Note) {Finish=static s=>s.Parchment()},
        new(Design.RoomConsoleDesk,80,32,11,b=>b.ConsoleDesk(),Raised:true,
            Origin:new("qinutroom_tilesheet",14,33),Freestanding:true,Motif:RoomMotif.ConsoleDesk) {Finish=static s=>s.ConsoleDesk()},
        new(Design.RoomLounge,32,80,53,b=>b.Lounge(),Raised:true,
            Origin:new("movietheater_tilesheet",16,56),Freestanding:true,Motif:RoomMotif.Lounge) {Finish=static s=>s.Lounge()},
        new(Design.RoomPrizeMachine,32,64,16,b=>b.PrizeMachine(),Raised:true,
            Origin:new("movietheater_tilesheet",16,194),Freestanding:true,Motif:RoomMotif.PrizeMachine) {Finish=static s=>s.PrizeMachine()},
        new(Design.RoomProjector,32,64,32,b=>b.Projector(),Raised:true,
            Origin:new("movietheaterscreen_tilesheet",20,206),Freestanding:true,Motif:RoomMotif.Projector) {Finish=static s=>s.Projector()},
        new(Design.RoomFilmReel,16,32,24,b=>b.FilmReel(),Raised:true,
            Origin:new("movietheaterscreen_tilesheet",20,245),Freestanding:true,Motif:RoomMotif.Reel) {Finish=static s=>s.FilmReel()},
        new(Design.RoomAuditoriumSeat,16,32,16,b=>b.AuditoriumSeat(),Raised:true,
            Origin:new("movietheaterscreen_tilesheet",20,176),Freestanding:true) {Finish=static s=>s.AuditoriumSeat()},
        new(Design.RoomPrintBaths,48,32,13,b=>b.PrintBaths(),Raised:true,Origin:new("darkroom_tiles",7,31),
            Freestanding:true,Motif:RoomMotif.Baths) {Finish=static s=>s.PrintBaths()},
        new(Design.RoomEnlarger,16,48,16,b=>b.Enlarger(),Raised:true,Origin:new("darkroom_tiles",7,15),
            Freestanding:true,Motif:RoomMotif.Enlarger) {Finish=static s=>s.Enlarger()},
        new(Design.RoomPierCleat,32,16,4,b=>b.PierEdge(true),Raised:true,Origin:new("boattunneltiles",10,51),
            Freestanding:true) {Finish=static s=>s.PierCleat()},
        new(Design.RoomPierBollard,64,16,4,b=>b.PierEdge(false),Raised:true,Origin:new("boattunneltiles",10,57),
            Pattern:new[]{57,84,85,86},Freestanding:true) {Finish=static s=>s.PierCleat()},
        new(Design.RoomTicketMachine,48,32,7,b=>b.TicketMachine(),Raised:true,Origin:new("boattunneltiles",10,44),
            Pattern:new[]{-1,44,-1,53,54,55},Freestanding:true) {Finish=static s=>s.TicketMachine()},
        new(Design.RoomDockKeg,16,32,16,b=>b.DockKeg(),Raised:true,Origin:new("boattunneltiles",10,91),
            Freestanding:true) {Finish=static s=>s.DockKeg()},
        new(Design.RoomWindowLadder,16,48,3,b=>b.WindowLadder(),Raised:true,Origin:new("island_hut_tilesheet",16,53),
            Freestanding:true,Motif:RoomMotif.Ladder) {Finish=static s=>s.WindowLadder()},
        new(Design.RoomReedJar,16,32,14,b=>b.ReedJar(),Raised:true,Origin:new("island_hut_tilesheet",16,100),
            Freestanding:true,Motif:RoomMotif.Reed) {Finish=static s=>s.ReedJar()},
        new(Design.RoomOchreJar,16,16,11,b=>b.OchreJar(),Raised:true,Origin:new("island_hut_tilesheet",16,120),
            Freestanding:true,Motif:RoomMotif.Ochre) {Finish=static s=>s.OchreJar()},
        new(Design.RoomPerch,16,32,15,b=>b.Perch(),Raised:true,Origin:new("leotreehouse_tilesheet",7,29),
            Freestanding:true,Motif:RoomMotif.Perch) {Finish=static s=>s.Perch()},
        new(Design.RoomWovenJar,16,32,14,b=>b.WovenJar(),Raised:true,Origin:new("leotreehouse_tilesheet",7,8),
            Freestanding:true,Motif:RoomMotif.Tall) {Finish=static s=>s.ReedJar()},
        new(Design.RoomClayJar,16,16,10,b=>b.ClayJar(),Raised:true,Origin:new("leotreehouse_tilesheet",7,19),
            Freestanding:true,Motif:RoomMotif.Low) {Finish=static s=>s.ClayJar()},
        Town(Design.RoomKeg,1335,1,2,16,b=>b.Cooperage(false)) with {Freestanding=true,Finish=static s=>s.DockKeg()},
        Town(Design.RoomCask,1327,2,2,16,b=>b.Cooperage(true)) with {Freestanding=true,Finish=static s=>s.DockKeg()},
        Town(Design.RoomWallBooks,532,2,2,6,b=>b.WallBooks()) with {Mounted=true,Finish=static s=>s.WallBooks()},
        Town(Design.RoomWallVials,1423,2,1,6,b=>b.WallVials()) with {Mounted=true,Finish=static s=>s.WallVials()},
        Library(Design.RoomPineBookcase,577) with {Finish=RoomFinish.Projected},
        Library(Design.RoomTallPineBookcase,577,true) with {Finish=RoomFinish.Projected},
        Library(Design.RoomOakBookcase,579) with {Finish=RoomFinish.Projected},
        Town(Design.RoomAmberBooks,833,1,1,11,b=>b.BookStack(Design.RoomAmberBooks),tabletop:true) with {Finish=static s=>s.RedBooks()},
        Town(Design.RoomRedBooks,834,1,1,11,b=>b.BookStack(Design.RoomRedBooks),tabletop:true) with {Finish=static s=>s.RedBooks()},
        new(Design.RoomGreenVolume,16,16,11,b=>b.OpenVolume(),Raised:true,Origin:new("towninterior_2",32,118),Tabletop:true) {Finish=static s=>s.GreenVolume()},
        new(Design.RoomArcaneBooks,16,16,9,b=>b.BookStack(Design.RoomArcaneBooks),Raised:true,Origin:new("towninterior_2",32,55),Tabletop:true) {Finish=static s=>s.ArcaneBooks()},
        new(Design.RoomElixirs,16,16,9,b=>b.CorkBottles(Design.RoomElixirs),Raised:true,Origin:new("towninterior_2",32,87),Tabletop:true) {Finish=static s=>s.Elixirs()},
        new(Design.RoomBlueBottles,16,16,12,b=>b.CorkBottles(Design.RoomBlueBottles),Raised:true,Origin:new("towninterior_2",32,23),Tabletop:true) {Finish=static s=>s.BlueBottles()},
        Town(Design.RoomFlask,707,1,1,10,b=>b.CorkBottles(Design.RoomFlask),tabletop:true) with {Finish=static s=>s.Flask()},
        Town(Design.RoomRedPlanter,334,1,1,13,b=>b.LibraryPalm(),tabletop:true) with {Finish=static s=>s.RedPlanter()},
        Town(Design.RoomLetter,649,1,1,14,b=>b.Letter(),tabletop:true) with {Finish=static s=>s.Letter()}
    }.ToDictionary(profile=>profile.Id);

    // A drawing with unowned cells needs its first occupied tile
    // as the anchor. Route those through RoomDrawing.Complete, never
    // the rectangular lookup that assumes the upper left is present.
    internal static readonly ILookup<RoomKey,RoomProfile> Stamps=Rooms.Values.Where(p=>p.Shared &&
        p.Pattern?.Contains(-1)!=true)
        .OrderByDescending(p=>p.Width*p.Height).ToLookup(p=>p.Origin!.Value);

    internal static bool SharedFitting(Design design)=>Room(design)?.Shared==true;
    internal static RoomProfile? Room(Design id)=>Rooms.GetValueOrDefault(id);
}
