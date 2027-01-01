namespace StardewPBR;

// Drawing families, independent of translated display names. Unknown
// placeables still receive a volume based on their measured proportions.
internal enum Design
{
    None, House, Cottage, Manor, Cabin, Lodge, Trailer, Barn, LargeBarn, DeluxeBarn,
    Coop, BigCoop, DeluxeCoop, Shed, BigShed, Greenhouse, RuinedGreenhouse, Stable, Silo, Mill, Hutch,
    Clock, Hut, Pond, Well, Obelisk, Bowl, Bin, Mailbox,
    Chest, Drum, Kiln, Jar, Pot, Hive, Press, Loom, Trough, Bench, Arcade,
    Post, Lamp, Sign, Scarecrow, Brazier, Hopper, Furnace, Smoker, Solar,
    Machine, Box, Vase, Plant, Log, Figure, Rod, Pedestal, Anvil, Flat, Sprinkler, Fence, Tapper, Cane, HookRight, Canes, RedCanes,
    MixedCanes, Spears, CheesePress, Textile, FancyTable, Chair, Door, DarkSign, Spout, Stool, Torch, TextSign, TripodBrazier, FarmComputer, Keg,
    MapSaloon, MapMarket, MapFishShop, MapClinicShops, MapCommunityHall, MapOasis,
    FurnitureSeat, FurnitureSofa, FurnitureTable, FurnitureCabinet, FurnitureBed, FurnitureTank, FurnitureHearth, FurniturePlant, FurniturePanel,
    Bus, IslandBoat, TunnelBoat, EastGangway, SouthGangway, ParrotStation, TicketMachine,
    TrainEngine, TrainPassenger, TrainFreight,
    MapSamHouse, MapHaleyHouse, MapAlexHouse, MapMayorHouse, MapMuseum, MapBlacksmith, MapTrailer, MapBeachCabin,
    MapWizardTower, MapLeahCabin, MapCarpenter, MapAdventureGuild, MapSpa,
    IslandSuspension,
    MapRanchSilo, MapRanchWing, MapRanchStable, MapLeahAnnex, MapMinePortal, MapWreck, MapIslandRuins, MapIslandCabin, MapIslandTent,
    MapCactusLow, MapCactusTall, MapDesertPillar, MapDesertRibHigh, MapDesertRibLow, MapDesertSkull,
    MapDesertBench, MapDesertStop, MapCactusFlower, MapDesertPalm, MapCalderaForge, MapIslandTreehouse, MapDesertCavern,
    MarketSubmarine, MarketPlantBoat, MarketCoffeeBoat, MarketMermaidShip,
    MarketRedBoat, MarketPurpleBoat, MarketGreenBoat, MarketDinghy, MarketFloatLantern,
    MapResortBar, MapResortCabana, MapResortUmbrella, MapResortSeat, MapResortStool, MapResortTable,
    MapTownFountain, MapWoodsShrine, MapWoodsColumn, MapWoodsBrokenColumn, MapWoodsFallenColumn,
    MapGorgeWest, MapGorgeEast, MapTheater, MapTheaterSign, MapLimousine, MapTrafficCone,
    MapSwampHut, MapSwampTree, MapSwampSapling,
    MapWitchShrineLeft, MapWitchShrineCenter, MapWitchShrineRight, MapWitchCauldron,
    MapFestivalStall, MapFestivalEggTent, MapFestivalKitchen,
    MapFestivalArena, MapFestivalAidTent, MapFestivalWagon, MapFestivalPig, MapFestivalCotSide, MapFestivalCotFront,
    MapPamHouse, MapPamPlanter, MapPamChair,
    MapRuinedMarket, MapMarketBin, MapMarketClosedSign, MapDogHouse, MapDogPen, MapDogBowl, MapMarketVan,
    MapRaccoonStump, MapRaccoonHouse, MapLeoTreehouse,
    MapMineElevator, MapMineHoist, MapMineBoarded, MapMineCart, MapMineHatch, MapMineSupply, MapMineCrate, MapMineCoal,
    MapPierLeft, MapPierRight, MapPierPiling, MapPierFascia, MapPierBench, MapPierLamp, MapPierBarrel,
    MapSewerGrate, MapSewerIdol, MapSewerArch, MapSewerLadder, MapSewerSconce, MapSewerCap,
    RoomStoneHearth, MapGuildCounter, MapGuildCabinet, MapGuildShelf, RoomCask, RoomKeg, MapGuildTable, RoomWoodStool,
    MapGuildLeftWall, MapGuildRightWall,
    MapSummitSeat, MapSummitStump, MapSummitLimbLeft, MapSummitLimbRight, MapSummitBoulder,
    MapDungeonLadder, MapDungeonElevator,
    MapTunnelLamp, MapTunnelPanel, MapTunnelOutlet,
    MapFieldTable, MapFieldDesk, MapFieldCabinet, MapFieldPot, MapFieldFoliage, MapFieldSurvey, MapFieldPlaque,
    MapFieldSkeleton, MapFieldSnake, MapFieldSpecimen, MapFieldRestoredPlant, MapFieldCanvas,
    // Leave retired IDs unassigned to preserve stored model references.
    MapStationCanopy, MapStationBench, MapStationDropBox=MapStationBench+3,
    MapMuseumCase, MapMuseumCornerCase, MapMuseumEndCase, MapMuseumLongCase,
    // Leave retired cabinet and hearth IDs unassigned.
    RoomReadingDesk=MapMuseumLongCase+3, RoomLibraryDesk,
    MapMuseumGem, MapMuseumBone, MapMuseumRelic, MapMuseumRelicFlat, MapMuseumEgg, MapMuseumBackWall, MapMuseumDivider,
    MapSaloonWall=MapMuseumDivider+2, MapSaloonCounter, MapSaloonShelves, RoomBrickHearth, MapSaloonCooler, MapSaloonJukebox,
    MapSaloonArcade, MapSaloonVendor, MapSaloonPool, MapSaloonStool, MapSaloonBear,
    MapShopRear, MapShopCheckout, MapShopShelf, RoomShortAisle, MapShopProduce, MapShopProduceStand, MapShopShrine,
    MapClinicRear, MapClinicDesk, MapClinicBed, MapClinicCurtain, MapClinicCurtainSide, MapClinicCabinet,
    MapClinicLab, MapClinicSeat,
    MapCenterRear, MapCenterHearth, MapCenterBoiler, MapCenterPipe, MapCenterFloorPipe, MapCenterTank,
    MapCenterVault, MapCenterNotice, MapCenterCrate, MapCenterPallet,
    // Preserve the IDs following the four retired animal wall designs.
    MapAnimalTrough=MapCenterPallet+4, MapAnimalBeam, MapAnimalBarrel,
    MapAnimalBasin, MapAnimalBucket, MapAnimalWood, MapAnimalTools, MapAnimalHopper, MapAnimalFeed,
    MapAnimalPen,
    MapScienceWalls=MapAnimalPen+2, MapScienceCounter, MapScienceLab, MapScienceLabSide, MapScienceBench,
    RoomJadeBed, RoomPhoneHutch, MapScienceTall, MapScienceTable, MapScienceSeat,
    MapGlassRear, MapGlassLeft, MapGlassRight, MapGlassPlanter, MapGlassShelf, MapGlassHose,
    MapTradeWall, MapTradeForge, MapTradeAnvil, MapTradeCounter, RoomBureau, RoomCarvedBed,
    MapTradeTable, MapTradeTank, MapTradeRodRack, MapTradeLeftRack, MapTradeRightRack,
    MapIceDome, MapIceMerchant, MapIceMermaid, MapIceWizard, MapIceCastle, MapIceSnowman, MapIceSnowPile, MapIceStand,
    MapFlowerStall, MapFlowerBanquet, MapFlowerPicnic, MapFlowerBarrel, MapFlowerTub, MapFlowerBunch,
    MapMazeAcross, MapMazeAlong, MapMazeWitchHut, MapMazeSpider,
    RoomWall, StoneCabin, DesertObelisk, EarthObelisk, GoldClock, ShippingBin, Heater, Incubator,
    QualitySprinkler, IridiumSprinkler, FarmScarecrow, StoneFireplace,
    StandardFurnace, PreservesJar, MayonnaiseMachine, OilMaker, FarmTapper, SeedMaker, RecyclingMachine, Dehydrator, Cask, CrabPot, BigChest,
    BoneMill, WoodChipper, Deconstructor, FeedHopper, ItemHopper, BaitMaker, WormBin,
    HeavyFurnace, MiniForge, SlimePress, GeodeCrusher, SlimeIncubator, OstrichIncubator,
    StoneFireBowl, GoldFireBowl, Campfire, StumpFireBowl, CarvedFireBowl, SkullFireBowl, BarrelFireBowl, MarbleFireBowl,
    FurniturePlankTable, FurnitureEndTable, FurnitureCoffeeTable, FurnitureDiningTable, FurnitureSteelDiningTable,
    TimberLantern, IronLantern,
    StoneFrog, ClawedOwl, PlinthOwl, WickedSculpture, SingingCrystal, MiniObelisk,
    FortuneCat, HeartEffigy, BlessingFigure, DwarfFigure,
    FurniturePubTable, FurnitureLuxuryTable, FurnitureTeaTable, FurnitureMahoganyTeaTable, FurnitureSlatChair, FurnitureSlatBench,
    FurnitureMahoganyChair, FurnitureMahoganyBench,
    GardenPlanter, FlowerTub, EmptyFlowerTub, DriedSunflowers, ObsidianVase, DecorativePitcher, Bongo, StorageBarrel,
    Workbench, HeavyTapper, SolarCollector, MiniJukebox, PanelHeater, SewingStation,
    TopHatScarecrow, WitchScarecrow, AlienScarecrow, SnowScarecrow, HoodedScarecrow,
    CritterScarecrow, MaskScarecrow, DeluxeScarecrow,
    StoneSign, LightningRod, AutoGrabber, AutoPetter, MushroomLog, RipeMushroomLog,
    StoneChest, BigStoneChest, JunimoChest, MiniFridge,
    WaterObelisk, IslandObelisk,
    Crystalarium, CoffeeMaker, Telephone, SodaCabinet, MushroomTray,
    StoneBowl, HayBowl, WetBowl, WetStoneBowl, WetHayBowl,
    MiniShippingBin, StrangeCapsule, BrokenCapsule,
    ChickenFigure, StoneParrot, StoneJunimo, YardFlamingo, StoneCairn, GraveMarker, StardewTrophy, GoldLewis, ArmorDisplay,
    PottedFlowerSprigs, PottedRosette, PottedVine, PottedSapling, PottedBroadleaf, PottedSucculent, PottedForkCactus, PottedRushes,
    SeasonBasket, SeasonBlossoms, SeasonFern, SeasonEmptyPot, SeasonDaisy, SeasonSunflower, SeasonBouquet, SeasonBranches,
    BoxedCactus, BoxedCactusBloom, BoxedEmpty, SeasonHedge, BoxedFlowers, BoxedMushrooms, BoxedConifer,
    SkeletonReplica, SlothHead, SlothRibs, SlothTail, StandingGeode, RitualMask, TripodCamera,
    VesselEmblem, HayBale, TeddyTimer, DeadTreeOrnament, DecorativeSpears, PlushBunny,
    MineCrate, IceCrate, SandCrate, MineBarrel, IceBarrel, SandBarrel, CavernBarrel, UprightTimber, SawnLog, StoneHeap,
    DrumBlock, FluteBlock, EnrichedSprinkler, NozzleSprinkler, EnrichedQualitySprinkler, NozzleQualitySprinkler,
    EnrichedIridiumSprinkler, NozzleIridiumSprinkler, TallTorch, PrairieCabinet, JunimoCabinet, CursedCabinet, FiringKiln,
    PortalFigure, SlimeBall, MechanicalFigure, PinkFigure, GreenFigure, LeverCrate,
    SpringFlowerBarrel, SummerDecorPot, FallSunflowerPot, WinterSnowFigure, Bonfire,
    FurnitureOfficeChair, FurnitureOfficeStool, FurnitureWoodStool, FurnitureMetalStool,
    FurnitureJojaStool, FurnitureJunimoStool, FurnitureRetroStool, FurnitureWizardStool,
    FurnitureDinerChair, FurnitureMetalChair, FurnitureLawnChair, FurnitureModernBench,
    FurnitureCountryChair, FurnitureBreakfastChair, FurnitureDiningChair, FurniturePlushSeat,
    FurnitureWinterChair, FurnitureGroovyChair, FurnitureRetroChair, FurnitureDesertChair, FurnitureJojaChair,
    FurnitureDarkThrone, FurnitureKingChair, FurnitureCrystalChair, FurnitureWizardChair,
    FurnitureTropicalChair, FurnitureStumpSeat, FurnitureJunimoChair,
    MapWizardRoomShelf, MapWizardRoomBottles, MapWizardRoomRack, MapWizardRoomCauldron,
    MapWizardRoomTable=MapWizardRoomCauldron+2, MapWizardRoomChair, MapWizardRoomStool,
    MapWizardRoomLogs, MapWizardRoomPedestal, MapWizardRoomRune, MapWizardRoomLadder,
    MapWizardRoomLamp, MapWizardRoomBarrel, MapWizardRoomPlanks, MapWizardRoomShrine, MapWizardRoomPlanter, MapWizardRoomFern,
    MapWizardRoomLeftTrim, MapWizardRoomRightTrim, MapWizardRoomBasementRightTrim,
    MapWizardRoomBasementWall, MapWizardRoomBasementFront,
    FurnitureStoneSlab, FurnitureModernTeaTable, FurnitureClothTable, FurnitureFeastTable,
    FurnitureSquareTable, FurnitureShortTable, FurnitureLowEndTable, FurnitureJunimoTable, FurnitureJunimoEndTable,
    MapAnimalAutoTrough, MapAnimalRoll, MapAnimalBale,
    RoomPalmPot, MapGlassFlower, MapGlassPot, MapGlassSprout, MapGlassEdging,
    MapHutchBowl, MapHutchTap, MapHutchBars, MapHutchLamp, FurnitureTubeTV,
    MapFarmStatue,
    MapTownLamp, MapTownFence, MapTownBin, MapTownSwings, MapTownSlide,
    TownPlanter=MapTownSlide+2, TownBench, TownSideBench, TownSewer, TownGrave,
    TownGraveSide, TownKennel, TownTire, TownPickup, TownPot,
    TownBridge, TownStump, TownBoiler, TownParcel, TownPair,
    TownJoin, TownBillboard, TownPebble, TownBloom, TownTimber,
    TownTimberPost, TownTimberBox, TownRail, TownPost, TownLeft,
    TownRight, TownEnd, TownPanel, TownShort,
    TownParcelBin,
    MapFarmFlowers,
    TownMail,
    TownRightBench,
    TownMarker,
    TownPots,
    TownChair,
    TownTable,
    TownPicnic,
    TownCoping,
    TownSpade,
    TownBoard,
    TownDesk,
    TownBarrel,
    TownChest,
    TownCart,
    TownTuft,
    TownBird,
    TownRound, TownPicnicPot, CookoutFire,
    TownTrough, TownPlantedBox, TownCap, TownSeed, TownLeaves, TownRailStart, TownRailEnd,
    TownRailFoot, TownParapet, TownFlowerCluster, TownHallSteps, TownBridgeRail, TownBrokenFence, TownClayPot, TownFeedBowl,
    MapEggSaladBuffet, MapEggPunchBuffet, MapFairTent, MapFairCabinet,
    MapWinterFeastRoast, MapWinterFeastPudding, MapWinterTree,
    MapWinterGiftBlue, MapWinterGiftRed, MapWinterGiftGreen, MapWinterSweets,
    TownDogSign, TownYardPot, TownParcelTier,
    MapFairPicnic, MapFairBanner, MapFairProduce, MapFairGrange, MapFairDairy, MapFairFish,
    MapSpiritFeastCarved, MapSpiritFeastHarvest, MapFestivalChairLeft, MapFestivalChairRight, MapMazePen, TownWinterDisplay,
    RoomLongTable, RoomChairLeft, RoomChairRight, RoomChairFront, RoomCushionStool,
    MapManorPrize, MapManorLost, RoomLedger, RoomNotice, MapManorHearth, RoomDoubleBed, RoomRedSettee,
    KitchenBack, KitchenSide,
    MapTrailBox,
    MapCarpenterGarage,
    MapCampTent, MapTrailPost, MapPorchTable, MapFareMeter=MapPorchTable+2,
    CoastCrate, CoastRope, CoastPail, CoastFireRing, CoastStack, CoastTimber, CoastTrunk,
    CoastTotem, CoastLeaves, CoastDrift, CoastBollard, CoastStone, ValleyPlanter, ValleyHay, StarterParcel=ValleyHay+2, DecorativeBowl,
    MapDungeonTimber,
    MapRailWestArch, MapRailEastArch, MapRailSeal,
    MapDungeonBell,
    KitchenHutch,
    RoomCupboard, RoomDrawers, RoomRange, RoomSink, RoomFridge, RoomDishRack,
    RoomCanisters, RoomPlate, RoomMug, RoomNightstand, RoomRadio, RoomSprout, RoomLamp, RoomWasteBin,
    RoomPineBookcase, RoomTallPineBookcase, RoomOakBookcase, RoomAmberBooks, RoomRedBooks, RoomGreenVolume,
    RoomArcaneBooks, RoomElixirs, RoomBlueBottles, RoomFlask, RoomRedPlanter, RoomLetter, RoomSteelKeg,
    RoomWallBooks, RoomWallVials, RoomBoundLogs, RoomSplitLogs, RoomDiningTable,
    RoomBlueSetting, RoomRoseSetting, RoomBlueRoll, RoomRoseRoll, RoomServingBowl,
    RoomWovenJar, RoomClayJar, RoomPerch, RoomReedJar, RoomOchreJar, RoomWindowLadder, RoomDockKeg, RoomTicketMachine,
    RoomPierCleat, RoomPierBollard, RoomPrintBaths, RoomEnlarger, RoomAuditoriumSeat,
    RoomProjector, RoomFilmReel, RoomCharcoalSettee, RoomChairBack, RoomParlorPalm,
    RoomBroadleaf, RoomSpearleaf, RoomRubberPlant, RoomBirdNest, RoomTuftedSofa, RoomLongTuftedSofa, RoomLongAisle, RoomLowAisle, RoomSingleAisle,
    RoomColdCase, RoomLongColdCase,
    RoomRedSale, RoomGreenSale, RoomOrangeSale, RoomPurpleSale, RoomFruitRack, RoomPrizeMachine, RoomLounge, RoomConsoleDesk,
    RoomStoneLectern, RoomParchment, RoomWritingDesk, RoomDeskPlant, RoomSideDesk, RoomLongSideDesk, RoomIvy,
    RoomGoldBed, RoomRedBed, RoomGreenBed, RoomShortBed, RoomShortRedBed, RoomWideBed,
    RoomDamagedDisplay, RoomEnamelBin,
    RoomWreckLeft, RoomWreckRight, RoomWreckFront, RoomWreckLong,
    RoomSwitchboard, RoomWalnutBed, RoomUprightPiano, RoomLetterDesk, RoomPottedDesk,
    RoomPlantStand, RoomOakSeat, RoomTerraceFern, RoomInkFlowers,
    RoomMiniPalm, RoomWritingBasket, RoomBoundBook,
    RoomSpiceShelf, RoomProduceShelf, RoomPantryShelf, RoomGroceryTill,
    RoomBathDoor, RoomBathStool, RoomBasin, RoomLitBasin, RoomMirrorLeft, RoomMirrorRight, RoomMirrorJoin, RoomVanity,
    RoomChangingBooth, RoomShowerBench, RoomPress, RoomWeights, RoomGymBank, RoomPoolBank,
    RoomReels, RoomCherryReels, RoomCardSeat, RoomCardTable, RoomTokenMachine,
    RoomSnakePot, RoomAmberPot, RoomBluePot, RoomRoyalPot, RoomAmberJar, RoomSaguaro, RoomArcadeDesk, RoomPrizePalm, RoomReadingTable, RoomLibraryLamp, RoomLily, RoomCompactKitchen,
    RoomBlossom, RoomIris, RoomBerry, RoomCitrus, RoomTeaTree, RoomWallFountain,
}

internal static class Designs
{
    internal static bool FootprintMatches(float center,float width,float height,float delta,
        int tileX,int tilesWide,int tilesHigh) =>
        tilesWide>0 && tilesHigh>0 && delta<=.51f &&
        Math.Abs(center-tileX-tilesWide*.5f)<=.51f &&
        Math.Abs(width-tilesWide*16)<=16 && height>=tilesHigh*16;

    internal static Design Building(string asset,int frame=0,Design fallback=Design.Shed) => asset switch
    {
        "houses" or "farmhouse" => frame>=288?Design.Manor:frame>=144?Design.Cottage:Design.House,
        "big barn"=>Design.LargeBarn, "deluxe barn"=>Design.DeluxeBarn, "barn"=>Design.Barn,
        "coop"=>Design.Coop, "big coop"=>Design.BigCoop, "deluxe coop"=>Design.DeluxeCoop,
        "stable"=>Design.Stable, "greenhouse"=>frame>=160?Design.Greenhouse:Design.RuinedGreenhouse,
        "shed"=>Design.Shed, "big shed"=>Design.BigShed, "silo"=>Design.Silo,
        "junimo hut"=>Design.Hut, "mill"=>Design.Mill, "gold clock"=>Design.GoldClock,
        "well"=>Design.Well, "shipping bin"=>Design.ShippingBin, "fish pond"=>Design.Pond,
        "slime hutch"=>Design.Hutch, "mailbox"=>Design.Mailbox,
        "log cabin" or "neighbor cabin"=>Design.Lodge, "trailer cabin"=>Design.Trailer,
        "cabin" or "stone cabin"=>Design.StoneCabin, "desert obelisk"=>Design.DesertObelisk,
        "earth obelisk"=>Design.EarthObelisk, "island obelisk"=>Design.IslandObelisk,
        "water obelisk"=>Design.WaterObelisk,
        "stone pet bowl"=>Design.StoneBowl, "hay pet bowl"=>Design.HayBowl,
        _ when asset.EndsWith("pet bowl",StringComparison.Ordinal)=>Design.Bowl,
        _ when asset.EndsWith("obelisk",StringComparison.Ordinal)=>Design.Obelisk,
        _ when asset.EndsWith("cabin",StringComparison.Ordinal)=>Design.Cabin,
        _=>fallback
    };

    internal static bool HasBuildingProxy(string building)=>
        Builder.Shell(Building(building.ToLowerInvariant(),fallback:Design.None)).Width>0;

    // Sprite indices are also available during a draw with no object lookup
    // (lids, animation frames, or the map renderer drawing tile fragments).
    internal static bool StencilCraft(int index)=>index is 0 or 1 or 106 or 107 or 110 or 111 or 112 or 113;

    internal static Design Craft(int index,string? name=null,bool chest=false,string? itemId=null)
    {
        // Both native frames have the same display name.
        if(index==278 || itemId=="(BC)278")return Design.CookoutFire;
        var storage=NativeStorage.DesignFor(itemId,name);
        if(storage!=Design.None)return storage;
        if(chest || itemId=="(BC)BigChest")return itemId=="(BC)BigChest" || name=="Big Chest"?Design.BigChest:Design.Chest;
        var planter=PlanterArt.Frame(index);
        var mine=MinePropArt.Frame(index);
        var cabinet=PortableArcades.Frame(index);
        var curio=CurioFigures.Frame(index);
        return name switch
        {
            "Heater"=>Design.PanelHeater, "Incubator"=>Design.Incubator,
            "House Plant" or "Seasonal Plant"=>planter==Design.None?Design.Plant:planter,
            "Seasonal Decor" when planter!=Design.None=>planter,
            "Bee House"=>Design.Hive, "Keg"=>Design.Keg, "Cask"=>Design.Cask,
            "Farm Computer"=>Design.FarmComputer, "Wooden Brazier"=>Design.TripodBrazier,
            "Stone Brazier"=>Design.StoneFireBowl, "Gold Brazier"=>Design.GoldFireBowl,
            "Campfire"=>Design.Campfire, "Stump Brazier"=>Design.StumpFireBowl,
            "Carved Brazier"=>Design.CarvedFireBowl, "Skull Brazier"=>Design.SkullFireBowl,
            "Barrel Brazier"=>Design.BarrelFireBowl, "Marble Brazier"=>Design.MarbleFireBowl,
            "Wood Lamp-post"=>Design.TimberLantern, "Iron Lamp-post"=>Design.IronLantern,
            "Furnace"=>Design.StandardFurnace, "Heavy Furnace"=>Design.HeavyFurnace, "Mini-Forge"=>Design.MiniForge,
            "Charcoal Kiln"=>index==115?Design.FiringKiln:Design.Kiln, "Fish Smoker"=>Design.Smoker,
            "Preserves Jar"=>Design.PreservesJar, "Mayonnaise Machine"=>Design.MayonnaiseMachine,
            "Oil Maker"=>Design.OilMaker, "Tapper"=>Design.FarmTapper, "Heavy Tapper"=>Design.HeavyTapper,
            "Cheese Press"=>Design.CheesePress, "Slime Egg-Press"=>Design.SlimePress, "Geode Crusher"=>Design.GeodeCrusher,
            "Slime Incubator"=>Design.SlimeIncubator, "Ostrich Incubator"=>Design.OstrichIncubator,
            "Loom"=>Design.Textile, "Sewing Machine"=>Design.SewingStation, "Auto-Petter"=>Design.AutoPetter, "Auto-Grabber"=>Design.AutoGrabber,
            "Lightning Rod"=>Design.LightningRod, "Solar Panel"=>Design.SolarCollector,
            "Scarecrow"=>Design.FarmScarecrow, "Rarecrow"=>Rarecrow(index), "Deluxe Scarecrow"=>Design.DeluxeScarecrow,
            "Mushroom Log"=>index==284?Design.RipeMushroomLog:Design.MushroomLog,
            "Garden Pot"=>Design.GardenPlanter, "Tub o' Flowers"=>index==109?Design.EmptyFlowerTub:Design.FlowerTub,
            "Dried Sunflowers"=>Design.DriedSunflowers, "Obsidian Vase"=>Design.ObsidianVase,
            "Decorative Pitcher"=>Design.DecorativePitcher, "Bongo"=>Design.Bongo,
            "Barrel"=>mine==Design.None?Design.StorageBarrel:mine,
            "Crate" or "Basic Log" or "Log Section" or "Boulder" when mine!=Design.None=>mine,
            "Workbench"=>Design.Workbench, "Mini-Jukebox"=>Design.MiniJukebox,
            "Dark Sign"=>Design.DarkSign, "Wood Sign"=>Design.Sign, "Stone Sign"=>Design.StoneSign, "Text Sign"=>Design.TextSign,
            "Strange Capsule"=>index==98?Design.BrokenCapsule:Design.StrangeCapsule,
            "Empty Capsule"=>Design.BrokenCapsule, "Bait Maker"=>Design.BaitMaker,
            "Worm Bin" or "Deluxe Worm Bin"=>Design.WormBin,
            "Dehydrator"=>Design.Dehydrator, "Recycling Machine"=>Design.RecyclingMachine,
            "Seed Maker"=>Design.SeedMaker, "Crystalarium"=>Design.Crystalarium,
            "Coffee Maker"=>Design.CoffeeMaker, "Telephone"=>Design.Telephone,
            "Soda Machine"=>Design.SodaCabinet, "Mushroom Box"=>Design.MushroomTray,
            "Wood Chipper"=>Design.WoodChipper, "Hopper"=>Design.ItemHopper, "Feed Hopper"=>Design.FeedHopper,
            "Bone Mill"=>Design.BoneMill, "Deconstructor"=>Design.Deconstructor,
            "Stone Frog"=>Design.StoneFrog, "Stone Owl"=>index==54?Design.ClawedOwl:Design.PlinthOwl,
            "Chicken Statue"=>Design.ChickenFigure, "Stone Parrot"=>Design.StoneParrot, "Stone Junimo"=>Design.StoneJunimo,
            "Lawn Flamingo"=>Design.YardFlamingo, "Stone Cairn"=>Design.StoneCairn, "Grave Stone"=>Design.GraveMarker,
            "Stardew Hero Trophy"=>Design.StardewTrophy, "Solid Gold Lewis"=>Design.GoldLewis, "Suit Of Armor"=>Design.ArmorDisplay,
            "Skeleton Model"=>Design.SkeletonReplica, "Sloth Skeleton L"=>Design.SlothHead,
            "Sloth Skeleton M"=>Design.SlothRibs, "Sloth Skeleton R"=>Design.SlothTail,
            "Standing Geode"=>Design.StandingGeode, "Ritual Mask"=>Design.RitualMask, "Camera"=>Design.TripodCamera,
            "Sign Of The Vessel"=>Design.VesselEmblem, "Ornamental Hay Bale"=>Design.HayBale,
            "Teddy Timer"=>Design.TeddyTimer, "Dead Tree"=>Design.DeadTreeOrnament,
            "Decorative Spears"=>Design.DecorativeSpears, "Plush Bunny"=>Design.PlushBunny, "Item Pedestal"=>Design.Pedestal,
            "Wicked Statue"=>Design.WickedSculpture, "Singing Stone"=>Design.SingingCrystal,
            "Mini-Obelisk"=>Design.MiniObelisk,
            "Statue Of Endless Fortune" or "Statue Of Perfection"=>Design.FortuneCat,
            "Statue Of True Perfection"=>Design.HeartEffigy,
            "Statue Of Blessings"=>Design.BlessingFigure, "Statue Of The Dwarf King"=>Design.DwarfFigure,
            "Quality Sprinkler"=>Design.QualitySprinkler, "Iridium Sprinkler"=>Design.IridiumSprinkler,
            "Sprinkler"=>Design.Sprinkler,
            "Torch"=>Design.Torch, "Tall Torch"=>Design.TallTorch, "Anvil"=>Design.Anvil,
            "Prairie King Arcade System"=>Design.PrairieCabinet, "Junimo Kart Arcade System"=>Design.JunimoCabinet,
            "Cursed P.K. Arcade System"=>Design.CursedCabinet,
            _ when mine!=Design.None=>mine,
            _ when cabinet!=Design.None=>cabinet,
            _ when curio!=Design.None=>curio,
            _=>index switch
            {
                >=0 and <=7 or >=48 and <=50 or >=184 and <=207=>planter,
                108=>Design.FlowerTub, 109=>Design.EmptyFlowerTub, 112=>Design.DriedSunflowers,
                8=>Design.FarmScarecrow,
                110 or 113 or 126 or >=136 and <=140=>Rarecrow(index), 167=>Design.DeluxeScarecrow,
                40=>Design.Cane, 44=>Design.HookRight, 41=>Design.Canes, 42=>Design.MixedCanes,
                43=>Design.RedCanes, 76=>Design.DecorativeSpears, 82=>Design.Door, 105=>Design.FarmTapper, 264=>Design.HeavyTapper,
                72=>Design.TallTorch, 10 or 11=>Design.Hive,
                12=>Design.Keg, 163=>Design.Cask, 174=>Design.Spout,
                13 or 14=>Design.StandardFurnace, 288 or 289=>Design.HeavyFurnace, 294=>Design.MiniForge, 295=>Design.Furnace,
                15=>Design.PreservesJar, 19=>Design.OilMaker, 24=>Design.MayonnaiseMachine,
                96 or 97=>Design.StrangeCapsule, 98=>Design.BrokenCapsule, 156 or 157=>Design.SlimeIncubator, 254 or 255=>Design.OstrichIncubator,
                16=>Design.CheesePress, 158=>Design.SlimePress, 182=>Design.GeodeCrusher, 17 or 18=>Design.Textile, 247=>Design.SewingStation,
                20=>Design.RecyclingMachine, 25=>Design.SeedMaker, 286=>Design.Dehydrator,
                21=>Design.Crystalarium, 246=>Design.CoffeeMaker, 214 or 215=>Design.Telephone,
                117=>Design.SodaCabinet, 128=>Design.MushroomTray, 209=>Design.MiniJukebox,
                239=>Design.FarmComputer, 22 or 23 or 26 or 66=>Design.Bench, 208=>Design.Workbench, 67=>Design.Stool, 27=>Design.Chair, 65=>Design.FancyTable,
                238=>Design.MiniObelisk,
                283=>Design.MushroomLog, 284=>Design.RipeMushroomLog,
                28=>Design.SkeletonReplica, 31=>Design.ChickenFigure, 32=>Design.StoneCairn,
                33=>Design.ArmorDisplay, 34=>Design.VesselEmblem, 36=>Design.YardFlamingo,
                47=>Design.GraveMarker, 52=>Design.StoneFrog, 53=>Design.StoneParrot, 54=>Design.ClawedOwl,
                55=>Design.StoneJunimo, 73=>Design.RitualMask, 83 or 84=>Design.WickedSculpture,
                85=>Design.SlothHead, 86=>Design.SlothRibs, 87=>Design.SlothTail, 88=>Design.StandingGeode,
                106=>Design.TripodCamera, 107=>Design.PlushBunny, 116=>Design.StardewTrophy, 164=>Design.GoldLewis,
                94=>Design.SingingCrystal, 95=>Design.PlinthOwl,
                127 or 160=>Design.FortuneCat, 280=>Design.HeartEffigy,
                290=>Design.BlessingFigure, 292=>Design.DwarfFigure,
                9=>Design.LightningRod, 165 or 166=>Design.AutoGrabber, 272 or 273=>Design.AutoPetter,
                37=>Design.Sign, 38=>Design.StoneSign, 281=>Design.TextSign, 39=>Design.DarkSign, 62=>Design.GardenPlanter,
                45=>Design.HayBale, 68=>Design.Clock, 69=>Design.TeddyTimer, 70=>Design.DeadTreeOrnament, 71=>Design.Flat,
                143=>Design.TripodBrazier, 144=>Design.StoneFireBowl, 145=>Design.GoldFireBowl, 146=>Design.Campfire,
                147=>Design.StumpFireBowl, 148=>Design.CarvedFireBowl, 149=>Design.SkullFireBowl,
                150=>Design.BarrelFireBowl, 151=>Design.MarbleFireBowl,
                74=>Design.Bonfire, 75=>Design.Bongo, 89=>Design.ObsidianVase, 111=>Design.DecorativePitcher,
                90=>Design.BoneMill, 211 or 212=>Design.WoodChipper, 213=>Design.Hopper,
                265=>Design.Deconstructor, 275=>Design.ItemHopper, 99=>Design.FeedHopper,
                154 or 298=>Design.WormBin, 285=>Design.BaitMaker, 114=>Design.Kiln,115=>Design.FiringKiln,
                216 or 217 or 218=>Design.MiniFridge,
                >=232 and <=235=>Design.StoneChest,
                >=256 and <=259=>Design.JunimoChest,
                >=304 and <=309=>Design.BigChest,
                >=328 and <=331=>Design.BigStoneChest,
                >=130 and <=135 or >=232 and <=237 or >=256 and <=261 or >=310 and <=351=>Design.Chest,
                152=>Design.TimberLantern, 153=>Design.IronLantern,
                101 or 102=>Design.Incubator, 104=>Design.PanelHeater,
                221=>Design.Pedestal, 231=>Design.SolarCollector, >=248 and <=252=>Design.MiniShippingBin, 272 or 273 or 274=>Design.Rod,
                293=>Design.Anvil, 296 or 297=>Design.Smoker,
                64 or 79 or 80 or 81 or 216=>Design.Box,
                _=>Design.Figure
            }
        };
    }

    static Design Rarecrow(int index)=>index switch {
        110=>Design.TopHatScarecrow, 113=>Design.WitchScarecrow, 126=>Design.AlienScarecrow,
        136=>Design.SnowScarecrow, 137=>Design.FarmScarecrow, 138=>Design.HoodedScarecrow,
        139=>Design.CritterScarecrow, 140=>Design.MaskScarecrow, _=>Design.Scarecrow
    };

    internal static Design Small(string? name) => name switch
    {
        "Quality Sprinkler"=>Design.QualitySprinkler, "Iridium Sprinkler"=>Design.IridiumSprinkler,
        "Sprinkler"=>Design.Sprinkler,
        "Drum Block"=>Design.DrumBlock, "Flute Block"=>Design.FluteBlock, "Crab Pot"=>Design.CrabPot,
        "Torch"=>Design.Torch, _=>Design.None
    };

    internal static int Depth(Design design,int w,int h,int footprint)
    {
        // Exact room stamps already measure the depth of their own
        // drawing. A shallow mat can occupy nearly its full height.
        if(Builder.Room(design) is {Shared:true} room && w==room.Width && h==room.Height)
            return room.Depth;
        if(TownDetails.Return(design))return Math.Max(1,h-TownDetails.Rise(design,h));
        if(design==Design.TownSewer)return h-1;
        if(design==Design.TownParapet)return Math.Max(1,h-8);
        if(design==Design.RoomWall)return 1;
        if(design==Design.MapMineHatch)return 16;
        if(design==Design.MapGlassEdging)return 16;
        if(Builder.PetBowlModel(design))return Math.Min(footprint>0?footprint:Builder.PetBowlDepth,Builder.PetBowlDepth);
        if(design==Design.Pond)return Math.Clamp(footprint>0?footprint:72,1,Math.Max(1,Math.Min(72,h-9)));
        if(design==Design.MapMazeAlong)return Math.Max(1,h-15);
        if(MuseumArt.Case(design))return Math.Min(Builder.Shell(design).Depth,Math.Max(1,h-MuseumArt.TableTop));
        if(design==Design.MapMuseumDivider)return Math.Max(1,h-24);
        if(design==Design.MapMuseumBackWall)return Math.Min(13,Math.Max(1,h-4));
        if(GuildArt.Side(design))return GuildArt.WallDepth(h);
        if((Builder.TableModel(design) || Builder.WoodSeatModel(design) || Builder.StoolModel(design) || Builder.FixedChairModel(design) || Builder.OutdoorSeatModel(design) || Builder.PaddedChairModel(design) || Builder.OrnateChairModel(design) || Builder.GardenChairModel(design)) && footprint>0)return Math.Clamp(footprint,1,h);
        if(design==Design.FurniturePanel)return 1;
        if(Builder.FurnitureModel(design))
        {
            float share=design switch {
                Design.FurnitureSeat=>.60f, Design.FurnitureCabinet=>.55f,
                Design.FurnitureBed=>.82f, _=>.72f
            };
            return Math.Clamp(footprint,1,Math.Max(1,(int)(h*share)));
        }
        var shell=Builder.Shell(design);
        if(FarmKitchen.Model(design))
        {
            int nominal=design==Design.KitchenSide?FarmKitchen.Depth(h):shell.Depth;
            // A shorter counter must not expand to the far wall of the next room.
            int minimum=design==Design.KitchenSide?nominal-7:nominal;
            if(footprint>=minimum && footprint<=minimum+8 && footprint<h)return footprint;
            shell.Depth=nominal;
        }
        // The starter porch projects one pixel past the five-tile
        // footprint. Preserve its rear trim without stretching the house.
        if(design==Design.House && w==144 && h==144 && footprint==80)return shell.Depth;
        if(shell.Depth>0)
        {
            int limit=footprint>0?Math.Min(footprint,shell.Depth):shell.Depth;
            return Math.Clamp(limit,1,Math.Max(1,(int)(h*.84f)));
        }
        float size=design switch
        {
            Design.Bin=>h*.56f,
            Design.Post or Design.Lamp or Design.Rod=>Math.Min(w*.46f,h*.22f),
            Design.Figure or Design.Tapper or Design.Plant or Design.Brazier or Design.Sprinkler=>h*.27f,
            Design.Jar or Design.Vase=>h*.32f,
            Design.Sign or Design.Scarecrow or Design.Solar=>h*.22f,
            Design.Pot or Design.Stool=>h*.28f,
            Design.Fence or Design.DarkSign=>w*.26f,
            Design.Spears or Design.Door=>w*.21f,
            Design.CheesePress or Design.Textile or Design.FancyTable=>h*.32f,
            Design.Heater=>w*.37f,
            Design.Flat=>h*.65f,
            _=>footprint>0?footprint:Math.Min(w,h*.48f)
        };
        return Math.Clamp((int)MathF.Round(size),1,Math.Max(1,(int)(h*.84f)));
    }
}

internal sealed partial class Builder
{
    void Build(Design shape)
    {
        switch(shape)
        {
            case Design.Obelisk:
                Turn(50,50,50,50,12,(0,1),(9,1),(12,.96f),(75,.96f),(77,1),(95,1),(100,.65f));
                break;
            case Design.Clock:
                Box(0,100,0,100,0,13);Box(1,99,1,72,13,51);
                Box(0,100,2,45,45,55);Box(13,87,14,86,55,96);
                Roof(10,89,91,(12,93),(30,100),(70,100),(88,93));break;
            default: BuildItem(shape);break;
        }
    }
}

internal sealed partial class Builder
{
    void BuildItem(Design shape)
    {
        void RoundBody(params (float Z,float R)[] rings)=>Turn(50,50,50,50,12,rings);
        void Legs(float z)
        {
            foreach(int x in new[]{4,80})foreach(int d in new[]{2,77})Box(x,x+16,d,d+19,0,z);
        }
        switch(shape)
        {
            case Design.Fence:
                Box(39,61,0,100,0,100);
                Box(0,100,22,78,62,83);Box(0,100,22,78,23,42);break;
            case Design.Chest:
                Box(3,97,1,99,0,60);
                Across(0,100,56,(0,63),(5,79),(15,90),(31,98),(50,100),
                    (69,98),(85,90),(95,79),(100,63));
                Box(40,60,0,6,37,71);break;
            case Design.Drum:
                RoundBody((0,.80f),(5,.94f),(13,.94f),(15,.88f),(44,1),(61,1),(85,.88f),(87,.94f),(96,.94f),(100,.77f));break;
            case Design.Tapper:
                Turn(50,44,43,39,20,(0,.72f),(8,.86f),(42,1),(49,.94f));
                Turn(56,44,18,18,16,(43,1),(78,1));
                Across(2,98,72,(6,79),(48,96),(89,85));
                break;
            case Design.Jar: case Design.Vase:
                RoundBody((0,.8f),(12,.94f),(31,1),(67,1),(79,.75f),(86,.67f),(87,.85f),(100,.85f));break;
            case Design.Furnace:
                RoundBody((0,1),(48,1),(74,.81f),(83,.47f),(100,.47f));
                Box(21,79,0,25,0,35);break;
            case Design.Heater:
                Box(4,96,2,94,0,10);
                Box(8,92,0,98,10,86);
                Box(5,95,0,96,86,95);
                break;
            case Design.Pot:case Design.Brazier:
                RoundBody((0,.74f),(12,.84f),(67,.95f),(68,1),(96,1),(100,.89f));break;
            case Design.Stool:
                Legs(58);RoundBody((6,.81f),(61,1),(94,1),(100,.83f));break;
            case Design.Spout:
                RoundBody((0,.9f),(48,1),(56,.91f));Box(26,55,28,65,53,85);
                Box(45,94,37,63,75,87);Box(73,96,34,64,82,100);break;
            case Design.FancyTable:
                Turn(50,50,50,50,12,(0,.77f),(10,.93f),(17,.55f),(25,.23f),
                    (58,.23f),(63,.84f),(72,1),(93,1),(100,.87f));break;
            case Design.Chair:
                Legs(25);Box(0,100,0,100,21,40);
                Box(0,26,0,100,30,100);break;
            case Design.Door:
                Box(25,75,1,98,0,100);Box(0,100,0,100,30,68);break;
            case Design.Spears:
                foreach(int x in new[]{23,76})
                {
                    Box(x-10,x+10,29,76,0,75);
                    Turn(x,50,23,49,8,(61,.89f),(72,1),(82,.68f),(100,.24f));
                }
                break;
            case Design.Press:case Design.Loom:
                Box(0,100,0,100,0,18);
                Box(3,17,16,82,15,94);Box(83,97,16,82,15,94);
                Box(0,100,10,90,84,96);
                if(shape==Design.Press){
                    Turn(50,50,31,41,10,(13,1),(50,1));
                    Box(42,58,44,56,48,100);
                }else Box(16,84,33,65,24,76);
                break;
            case Design.Post:case Design.Lamp:case Design.Rod:
                RoundBody((0,.68f),(14,.71f),(19,.32f),(80,.28f),(83,1),(96,.86f),(100,.35f));break;
            case Design.Scarecrow:
                Box(41,59,37,63,0,59);Box(0,100,26,74,50,60);
                Box(24,76,20,80,33,72);
                Turn(50,50,33,46,10,(66,.8f),(81,.86f),(88,1),(100,.55f));break;
            case Design.Bench:
                Legs(64);Box(0,100,0,100,54,88);Box(0,100,84,100,86,100);break;
            case Design.Arcade:
                Box(4,96,0,90,0,45);Box(9,91,23,100,45,86);
                Box(0,100,0,100,40,48);Box(0,100,0,100,83,100);break;
            case Design.Solar:
                Box(6,94,4,96,0,7);Box(37,63,35,65,0,57);
                // Two sloped planes enclose a thin photovoltaic panel.
                int plate=faces.Count;
                Box(0,100,0,100,9,19);
                static System.Numerics.Vector3 Tilt(System.Numerics.Vector3 v)=>new(v.X,v.Y,v.Z-.81f*v.Y);
                for(int i=plate;i<faces.Count;i++)
                {
                    var (a,b,c,n)=faces[i];faces[i]=(Tilt(a),Tilt(b),Tilt(c),n);
                }
                break;
            case Design.Hopper:
                Box(4,96,8,92,0,59);RoundBody((51,.47f),(89,1),(100,1));break;
            case Design.Bin: case Design.Trough:
                Box(2,98,3,97,0,64);Box(0,100,0,100,62,74);
                Box(0,100,79,100,72,100);break;
            case Design.Machine:
                Box(1,99,0,100,0,69);Box(8,92,14,94,68,92);
                Box(19,67,19,70,91,100);break;
            case Design.Box:case Design.Flat:
                Box(0,100,0,100,0,100);break;
            case Design.Pedestal:
                Box(4,96,6,94,0,21);Box(26,74,19,81,21,75);Box(0,100,0,100,74,100);break;
            case Design.Log: RoundBody((0,1),(100,.94f));break;
            case Design.Sprinkler:
                RoundBody((0,.71f),(43,1),(56,.94f),(72,.4f),(100,.38f));break;
            case Design.Plant:
                RoundBody((0,.51f),(25,.66f),(31,.71f),(36,.41f),(72,1),(91,.79f),(100,.3f));break;
            case Design.Figure:
                RoundBody((0,.72f),(17,.88f),(33,.71f),(60,1),(86,.78f),(100,.43f));break;
            default: throw new ArgumentOutOfRangeException(nameof(shape));
        }
    }
}
