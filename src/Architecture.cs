namespace StardewPBR;

// Sections through the building, in source pixels. From the 45° art
// camera a ridge at height Z and setback D appears Z+D rows above the
// foundation. The distance between the two painted peaks is roof depth.
// Leave flush doors, windows, masonry, planks and braces to the texture.
internal sealed partial class Builder
{
    // A tile footprint bounds placement. Several roofs only run partway
    // through that footprint. Keep the front anchored at the drawn base.
    internal static (int Width,int Depth) Shell(Design shape)=>shape switch
    {
        Design.House=>(144,81),
        Design.Cottage=>(144,72),
        Design.Manor=>(145,54),
        Design.Cabin or Design.Lodge or Design.StoneCabin=>(80,40),
        _ when FarmObeliskModel(shape)=>(ObeliskWidth,ObeliskDepth), Design.GoldClock=>(48,32), Design.Pond=>(80,72),
        _ when PetBowlModel(shape)=>(PetBowlSize,PetBowlDepth),
        Design.Mailbox=>(12,8),
        Design.Hut=>(HutWidth,HutDepth), Design.ShippingBin=>(32,16),
        Design.Trailer=>(80,48),
        Design.Barn=>(112,52),
        Design.LargeBarn or Design.DeluxeBarn=>(112,48),
        Design.Coop or Design.BigCoop or Design.DeluxeCoop=>(96,48),
        Design.Shed or Design.BigShed=>(112,48),
        Design.Greenhouse or Design.RuinedGreenhouse=>(112,96),
        Design.Stable or Design.Mill=>(64,32),
        Design.Hutch=>(112,64),
        Design.Silo=>(48,25),
        Design.Sprinkler=>(14,7),
        Design.QualitySprinkler or Design.IridiumSprinkler=>(16,11),
        _ when IrrigationArt.Model(shape)=>(16,11),
        Design.FarmScarecrow=>(16,8),
        Design.Well=>(48,34),
        Design.Sign=>(16,4),
        Design.StoneSign or Design.DarkSign=>(16,5),
        Design.TextSign=>(14,4),
        Design.Torch=>(3,3),
        Design.BigChest or Design.BigStoneChest or Design.MiniFridge or Design.MiniShippingBin=>(16,12),
        Design.StrangeCapsule or Design.BrokenCapsule=>(16,11),
        Design.StoneChest or Design.JunimoChest=>(16,11),
        Design.FarmComputer=>(16,10),
        Design.Incubator=>(16,13), Design.Kiln or Design.FiringKiln or Design.Anvil=>(16,10),
        Design.CrabPot=>(16,10),
        _ when CurioFigures.Model(shape)=>(16,10),
        Design.DrumBlock or Design.FluteBlock=>(16,9),
        Design.MapSaloon=>(112,64),
        Design.MapMarket=>(192,79),
        Design.MapFishShop=>(160,62),
        Design.MapClinicShops=>(240,68),
        Design.MapCommunityHall=>(192,68),
        Design.MapOasis=>(128,66),
        Design.MapSamHouse=>(128,72), Design.MapHaleyHouse=>(128,80),
        Design.MapAlexHouse=>(142,71), Design.MapMayorHouse=>(144,103),
        Design.MapMuseum=>(144,52), Design.MapBlacksmith=>(80,52),
        Design.MapTrailer=>(128,25), Design.MapBeachCabin=>(80,34),
        Design.MapWizardTower=>(64,44), Design.MapLeahCabin=>(80,41), Design.MapCarpenter=>(160,106),
        Design.MapAdventureGuild=>(112,66), Design.MapSpa=>(256,90),
        Design.MapRanchSilo=>(48,48), Design.MapRanchWing=>(128,60), Design.MapRanchStable=>(160,76),
        Design.MapLeahAnnex=>(48,55),
        Design.MapCarpenterGarage=>(96,42),
        Design.MapMinePortal=>(48,7),
        Design.MapCactusLow or Design.MapCactusTall=>(16,10), Design.MapCactusFlower=>(16,12),
        Design.MapDesertPalm=>(48,36),
        Design.MapDesertRibHigh or Design.MapDesertRibLow=>(16,14),
        Design.MapDesertPillar=>(16,16), Design.MapDesertSkull=>(32,19),
        Design.MapDesertBench=>(32,13), Design.MapDesertStop=>(16,6),
        Design.MapIslandRuins=>(112,60), Design.MapIslandCabin=>(112,75), Design.MapIslandTent=>(96,TentDepth),
        Design.MapCalderaForge=>(128,57),
        Design.MapIslandTreehouse=>(128,70),
        Design.MapDesertCavern=>(48,29),
        Design.MapFestivalStall=>(FestivalArt.Width,55), Design.MapFestivalEggTent=>(FestivalArt.Width,61),
        Design.MapFestivalKitchen=>(FestivalArt.Width,62), Design.MapFestivalArena=>(112,57),
        Design.MapFestivalAidTent=>(80,39), Design.MapFestivalWagon=>(96,34), Design.MapFestivalPig=>(32,14),
        Design.MapFestivalCotSide=>(48,19), Design.MapFestivalCotFront=>(32,44),
        Design.MapMarketVan=>(64,94), Design.MapPamHouse=>(128,61), Design.MapPamPlanter or Design.MapPamChair=>(16,13),
        Design.MapRuinedMarket=>(192,79), Design.MapMarketBin=>(16,13), Design.MapMarketClosedSign=>(32,6),
        Design.MapDogHouse=>(48,30), Design.MapDogPen=>(80,72), Design.MapDogBowl=>(16,10),
        Design.MapRaccoonStump or Design.MapRaccoonHouse=>(112,52), Design.MapLeoTreehouse=>(112,59),
        Design.MarketSubmarine=>(165,64), Design.MarketPlantBoat=>(131,52), Design.MarketCoffeeBoat=>(108,43),
        Design.MarketMermaidShip=>(271,62), Design.MarketRedBoat=>(143,45), Design.MarketPurpleBoat=>(216,56),
        Design.MarketGreenBoat=>(233,44), Design.MarketDinghy=>(56,57),
        Design.MarketFloatLantern=>(16,10),
        Design.MapResortBar=>(96,45), Design.MapResortCabana=>(112,49), Design.MapResortUmbrella=>(48,32),
        Design.MapResortSeat=>(16,14), Design.MapResortStool or Design.MapResortTable=>(16,10),
        Design.MapTrailBox=>(16,11),
        Design.MapCampTent=>(48,52), Design.MapTrailPost=>(16,6), Design.MapPorchTable=>(16,14),
        Design.MapRailCart=>(16,14), Design.MapFareMeter=>(16,8),
        Design.MapFarmFlowers=>(16,9),
        Design.MapFarmStump=>(16,14),
        Design.MapFarmStatue=>(16,12),
        Design.TownPlanter=>(64,35),
        Design.TownBench=>(32,14),
        Design.TownSideBench=>(16,30),
        Design.TownMail=>(16,8),
        Design.TownRightBench=>(16,30),
        Design.TownMarker=>(16,6),
        Design.TownPots=>(48,28),
        Design.TownChair=>(16,11),
        Design.TownTable=>(16,13),
        Design.TownPicnic=>(48,34),
        Design.TownTrough or Design.TownPlantedBox=>(16,10),
        Design.TownCap or Design.TownSeed or Design.TownLeaves=>(16,12),
        Design.TownRailStart or Design.TownRailEnd or Design.TownRailFoot=>(16,7),
        Design.TownParapet=>(16,72),
        Design.TownHallSteps=>(32,12),
        Design.TownFlowerCluster=>(16,22),
        Design.TownCoping=>(48,12),
        Design.TownSpade=>(16,12),
        Design.TownBoard=>(16,11),
        Design.TownDesk=>(64,38),
        Design.TownBarrel=>(16,12),
        Design.TownChest=>(16,11),
        Design.TownCart=>(16,19),
        Design.TownTuft=>(16,10),
        Design.TownBird=>(32,9),
        Design.TownRound=>(16,13),
        Design.TownPicnicPot=>(16,19),
        Design.TownSewer=>(32,31),
        Design.TownGrave=>(16,6),
        Design.TownGraveSide=>(16,10),
        Design.TownKennel=>(16,16),
        Design.TownTire=>(16,12),
        Design.TownPickup=>(64,82),
        Design.TownPot=>(16,12),
        Design.TownBridge=>(128,12),
        Design.TownBridgeRail=>(128,10),
        Design.MapEggSaladBuffet or Design.MapEggPunchBuffet=>(32,66),
        Design.MapSpiritFeastCarved or Design.MapSpiritFeastHarvest=>(64,52),
        Design.MapFestivalChairLeft or Design.MapFestivalChairRight=>(16,15),
        Design.MapFairTent=>(96,42), Design.MapFairCabinet=>(32,16),
        Design.MapFairBanner=>(96,7), Design.MapFairPicnic=>(48,34),
        var display when FairDisplayArt.Display(display)=>(48,51),
        Design.MapWinterFeastRoast or Design.MapWinterFeastPudding=>(48,66),
        Design.MapWinterTree or Design.TownWinterDisplay=>(64,36),
        var winterGift when TownFestivalArt.Gift(winterGift)=>(16,11),
        Design.TownBrokenFence=>(48,15), Design.TownClayPot=>(16,10), Design.TownFeedBowl=>(16,9),
        Design.TownDogSign=>(16,3), Design.TownYardPot=>(16,12), Design.TownParcelTier=>(16,40),
        Design.TownStump=>(16,14),
        Design.TownBoiler=>(96,21),
        Design.TownParcel=>(16,11),
        Design.TownPair=>(16,21),
        Design.TownJoin=>(32,4),
        Design.TownBillboard=>(64,10),
        Design.TownPebble=>(16,14),
        Design.TownBloom=>(16,9),
        Design.TownTimber=>(64,44),
        Design.TownTimberPost=>(16,11),
        Design.TownTimberBox=>(48,19),
        Design.TownRail=>(16,7),
        Design.TownPost=>(16,14),
        Design.TownLeft=>(16,14),
        Design.TownRight=>(16,14),
        Design.TownEnd=>(16,4),
        Design.TownPanel=>(16,4),
        Design.TownShort=>(16,4),
        Design.TownParcelBin=>(16,9),
        Design.MapTownLamp or Design.MapTownBin=>(16,14), Design.MapTownFence=>(16,4),
        Design.MapTownSwings=>(80,12), Design.MapTownSlide=>(80,27),
        Design.MapTownFountain=>(76,61), Design.MapWoodsShrine=>(32,18),
        Design.MapWoodsColumn or Design.MapWoodsBrokenColumn=>(16,12), Design.MapWoodsFallenColumn=>(48,14),
        Design.MapTheater=>(TheaterArt.Width,TheaterArt.Depth),
        Design.MapTheaterSign=>(64,12), Design.MapLimousine=>(64,88), Design.MapTrafficCone=>(16,11),
        Design.MapSwampHut=>(112,69), Design.MapSwampTree=>(32,25), Design.MapSwampSapling=>(16,10),
        Design.MapWitchShrineLeft or Design.MapWitchShrineRight=>(32,20),
        Design.MapSummitGateRock=>(32,17),
        Design.MapSummitSeat=>(48,13),
        Design.MapSummitStump or Design.MapSummitBoulder or Design.MapSummitLimbLeft or Design.MapSummitLimbRight=>(16,14),
        Design.MapTunnelLamp or Design.MapTunnelPanel=>(16,6), Design.MapTunnelOutlet=>(16,11),
        Design.MapSewerGrate or Design.MapSewerIdol=>(32,17),
        Design.MapSewerArch=>(48,18), Design.MapSewerLadder or Design.MapSewerSconce=>(16,10), Design.MapSewerCap=>(16,12),
        Design.MapDungeonTimber or Design.MapDungeonBell=>(16,8), Design.MapDungeonLadder=>(16,6), Design.MapDungeonElevator=>(16,14),
        Design.MapMineElevator=>(32,21), Design.MapMineHoist=>(64,19), Design.MapMineBoarded=>(32,15),
        Design.MapMineCart=>(32,18), Design.MapMineHatch=>(16,16),
        Design.MapMineSupply or Design.MapMineCrate or Design.MapMineCoal=>(16,15),
        Design.MapPierLeft or Design.MapPierRight or Design.MapPierPiling or Design.MapPierFascia=>(16,14),
        Design.CoastCrate=>(16,6), Design.CoastPail or Design.CoastRope=>(16,12),
        Design.StarterParcel=>(16,11), Design.DecorativeBowl=>(16,12),
        Design.CoastStack=>(48,28), Design.CoastFireRing=>(32,28),
        Design.CoastBollard=>(16,9), Design.CoastStone=>(16,10),
        Design.CoastTimber=>(80,43), Design.CoastDrift=>(16,14),
        Design.CoastTrunk=>(32,11), Design.CoastLeaves=>(16,7),
        Design.CoastTotem or Design.ValleyPlanter or Design.ValleyCases=>(16,10),
        Design.ValleyHay=>(32,17),
        Design.MapPierBench=>(48,15), Design.MapPierLamp=>(16,12), Design.MapPierBarrel=>(16,14),
        Design.MapGuildHearth=>(32,26), Design.MapGuildCounter=>(80,26), Design.MapGuildCabinet=>(32,17),
        Design.MapGuildShelf=>(48,20), Design.MapGuildBarrel or Design.MapGuildTable=>(32,22),
        Design.MapGuildKeg or Design.MapGuildStool=>(16,14),
        Design.MapGuildLeftWall or Design.MapGuildRightWall=>(16,1),
        Design.MapGlassPalm or Design.MapGlassFlower or Design.MapGlassPot=>(16,14),
        Design.MapGlassSprout=>(16,10), Design.MapGlassEdging=>(16,16),
        Design.MapHutchBowl=>(16,13), Design.MapHutchTap=>(16,12),
        Design.MapHutchBars=>(16,2), Design.MapHutchLamp=>(16,5),
        Design.FurnitureTubeTV=>(30,12),
        Design.MapGlassRear=>(256,5), Design.MapGlassLeft or Design.MapGlassRight=>(16,69),
        Design.MapGlassPlanter=>(32,15), Design.MapGlassShelf=>(32,13), Design.MapGlassHose=>(16,9),
        Design.KitchenSide=>(16,76), Design.KitchenBack=>(80,16),
        Design.MapTradeWall=>(128,6), Design.MapTradeForge=>(64,27), Design.MapTradeAnvil=>(32,13),
        Design.MapTradeCounter=>(80,23), Design.MapTradeCupboard=>(32,17), Design.MapTradeBed=>(32,30),
        Design.MapTradeTable=>(48,23), Design.MapTradeTank=>(32,14), Design.MapTradeRodRack=>(16,10),
        Design.MapTradeLeftRack or Design.MapTradeRightRack=>(16,28),
        Design.MapIceDome or Design.MapIceMerchant=>(64,53),
        Design.MapIceMermaid or Design.MapIceWizard or Design.MapIceCastle=>(32,20),
        Design.MapIceSnowman or Design.MapIceSnowPile=>(16,12), Design.MapIceStand=>(32,13),
        Design.MapFlowerStall=>(64,36), Design.MapFlowerBanquet=>(80,35), Design.MapFlowerPicnic=>(48,16),
        Design.MapFlowerBarrel or Design.MapFlowerBunch=>(16,11), Design.MapFlowerTub=>(32,20),
        Design.MapMazeAcross=>(100,14), Design.MapMazeAlong=>(16,100), Design.MapMazePen=>(144,68),
        Design.MapMazeWitchHut=>(64,47), Design.MapMazeSpider=>(32,32),
        Design.MapAnimalTrough or Design.MapAnimalAutoTrough=>(100,16),
        Design.MapAnimalBeam=>(16,16), Design.MapAnimalBarrel=>(16,13),
        Design.MapAnimalBasin=>(32,15), Design.MapAnimalBucket=>(16,10),
        Design.MapAnimalWood=>(16,13),
        Design.MapAnimalHopper or Design.MapAnimalFeed or Design.MapAnimalRoll or Design.MapAnimalBale=>(16,12),
        Design.MapAnimalTools=>(16,8), Design.MapAnimalPen=>(32,16),
        Design.MapScienceWalls=>(100,5), Design.MapScienceCounter=>(64,23), Design.MapScienceLab=>(96,23),
        Design.MapScienceLabSide=>(16,63), Design.MapScienceBench=>(64,14), Design.MapScienceBed=>(32,30),
        Design.MapScienceShelf or Design.MapScienceTall=>(32,15), Design.MapScienceTable=>(48,34), Design.MapScienceSeat=>(16,14),
        Design.MapShopRear or Design.MapClinicRear=>(128,6),
        Design.MapShopCheckout or Design.MapClinicDesk=>(128,22), Design.MapShopShelf=>(96,17),
        Design.MapShopGondola=>(32,86), Design.MapShopProduce=>(32,24), Design.MapShopProduceStand=>(16,54), Design.MapShopShrine=>(48,25),
        Design.MapClinicBed=>(32,32), Design.MapClinicCurtain=>(64,20), Design.MapClinicCurtainSide=>(16,39),
        Design.MapClinicCabinet or Design.MapClinicSeat=>(16,14), Design.MapClinicLab=>(32,20),
        Design.MapCenterRear=>(128,7), Design.MapCenterHearth=>(64,27),
        Design.MapCenterBoiler=>(32,25), Design.MapCenterPipe=>(32,16), Design.MapCenterFloorPipe=>(16,80),
        Design.MapCenterTank=>(96,28), Design.MapCenterNotice=>(64,7),
        Design.MapCenterVault=>(64,26), Design.MapCenterCrate=>(32,18), Design.MapCenterPallet=>(64,18),
        Design.MapMuseumBackWall=>(256,13), Design.MapMuseumDivider=>(32,256),
        Design.MapMuseumCase=>(160,53), Design.MapMuseumCornerCase=>(160,83),
        Design.MapMuseumEndCase=>(16,69), Design.MapMuseumLongCase=>(16,133),
        Design.MapMuseumBookcase=>(112,16), Design.MapMuseumFireplace=>(32,22),
        Design.MapMuseumReadingTable=>(48,14), Design.MapMuseumStudyDesk=>(32,14),
        Design.MapMuseumGem or Design.MapMuseumBone or Design.MapMuseumRelic or
            Design.MapMuseumRelicFlat or Design.MapMuseumEgg=>(16,11),
        Design.MapSaloonWall=>(128,7), Design.MapSaloonCounter=>(192,24), Design.MapSaloonShelves=>(128,16),
        Design.MapSaloonHearth=>(32,26), Design.MapSaloonCooler or Design.MapSaloonVendor or Design.MapSaloonJukebox=>(32,18),
        Design.MapSaloonArcade=>(16,14), Design.MapSaloonPool=>(80,36),
        Design.MapSaloonStool=>(16,16), Design.MapSaloonBear=>(32,24), Design.MapManorDining=>(48,43),
        Design.MapManorLedger=>(32,23), Design.MapManorNotice=>(32,4),
        Design.MapManorPrize or Design.MapManorLost=>(16,16), Design.MapManorHearth=>(32,20),
        Design.MapManorBed=>(32,34), Design.MapManorSettee=>(32,24),
        var manorSeat when ManorRoomArt.Model(manorSeat)=>(16,12),
        Design.MapFieldTable=>(48,23), Design.MapFieldDesk=>(48,26), Design.MapFieldCabinet=>(16,35),
        Design.MapFieldPot=>(16,16), Design.MapFieldFoliage=>(32,20), Design.MapFieldSurvey or Design.MapFieldPlaque=>(32,6),
        Design.MapFieldSkeleton=>(46,20), Design.MapFieldSnake=>(14,32),
        Design.MapFieldSpecimen=>(16,4), Design.MapFieldRestoredPlant=>(32,8),
        Design.MapFieldCanvas=>(160,19),
        Design.MapRailWestArch or Design.MapRailEastArch=>(64,60),
        Design.MapRailSeal=>(16,10),
        Design.MapStationCanopy=>(288,61),
        Design.MapStationBench=>(48,8), Design.MapStationChair=>(16,12),
        Design.MapStationSignal=>(16,7), Design.MapStationDropBox=>(32,13),
        Design.MapWitchShrineCenter=>(48,20), Design.MapWitchCauldron=>(32,19),
        _ when AuthoredFireFixture(shape)=>FireFixtureShell(shape),
        _ when AuthoredSculpture(shape)=>SculptureShell(shape),
        _ when YardSculptureModel(shape)=>YardSculptureShell(shape),
        _ when AuthoredContainer(shape)=>ContainerShell(shape),
        _ when ScarecrowShell(shape).Width>0=>ScarecrowShell(shape),
        _ when AuthoredUtility(shape)=>UtilityShell(shape),
        _ when AuthoredHardware(shape)=>HardwareShell(shape),
        _ when WorkshopModel(shape)=>WorkshopShell(shape),
        _ when MinePropArt.Model(shape)=>MinePropArt.Shell(shape),
        _ when SeasonalFieldArt.Model(shape)=>SeasonalFieldArt.Shell(shape),
        _ when PortableArcades.Model(shape)=>(16,14),
        _ when PlanterArt.Model(shape)=>PlanterShell(shape),
        _ when DisplayArt.Model(shape)=>DisplayShell(shape),
        _ when OrnamentArt.Model(shape)=>OrnamentShell(shape),
        _ when MushroomLog(shape)=>(16,12),
        _=>MachineShell(shape)
    };

    void BarnShell(int width,int depth,int height,int doorLeft)
    {
        // The rows describe the upper and lower painted edges of the
        // fascia. Upgraded barns share the roof frame; their visible
        // foundation rows differ by eight pixels below the animal door.
        (float X,int Top,int Bottom)[] trim=width==96
            ?new[]{(0f,73,77),(2f,71,74),(6f,67,70),(12f,61,64),(15f,58,62),(20f,56,62),(34f,51,62),
                (48f,51,62),(62f,51,62),(76f,56,62),(81f,59,63),(95f,73,76),(96f,74,77)}
            :new[]{(0f,71,73),(15f,56,58),(38f,50,57),(76f,50,57),(96f,56,58),(112f,71,73)};
        var roof=trim.Select(p=>(p.X,Z:height-(float)p.Top)).ToArray();
        var underside=trim.Select(p=>(p.X,Z:height-(float)p.Bottom)).ToArray();
        // The front fascia runs straight across the building in plan.
        // The arch at the back reaches the first painted shingle pixels.
        float Back(float x)=>depth-Math.Max(0,3-.25f*Math.Min(x,width-x));
        float Rise(float x)=>Math.Clamp((Math.Min(x,width-x)-23)/8,0,2);
        if(width==96)
        {
            // The fascia-to-crown distance varies across the painted
            // rear edge. Fit that in plan so each roof pitch stays level
            // along the length of the building.
            int[] rearRows={28,26,22,16,13,11,6,0,7,11,14,28,29};
            var back=trim.Select((p,i)=>(p.X,D:(float)(p.Top-rearRows[i]))).ToDictionary(p=>p.X,p=>p.D);
            Extrude(0,depth,0,0,roof,backAt:x=>back[x],underside:underside);
            Extrude(0,depth,0,0,underside.Select(p=>(p.X,p.Z-.25f)).ToArray(),
                x=>back[x]-2,x=>back[x]-1);
        }
        else Extrude(0,depth,0,0,roof,backAt:Back,underside:underside,rearRise:Rise);
        Roof(1,3,22,underside);
        Box(1,doorLeft,1,3,0,22);
        Box(doorLeft+32,width-1,1,3,0,22);
        Box(1,3,3,depth-3,0,height-trim[0].Bottom);
        Box(width-3,width-1,3,depth-3,0,height-trim[^1].Bottom);
        if(width!=96)Extrude(depth-3,depth-1,0,0,
            underside.Select(p=>(p.X,p.Z+Rise(p.X))).ToArray(),x=>Back(x)-3,x=>Back(x)-1);
    }

    internal static bool MeasuredBuilding(Design design)=>FarmObeliskModel(design) || PetBowlModel(design) || design is Design.House or Design.Barn or
        Design.LargeBarn or Design.DeluxeBarn or Design.Coop or Design.BigCoop or Design.DeluxeCoop or Design.Shed or Design.BigShed or
        Design.StoneCabin or Design.Mailbox or Design.Greenhouse or Design.GoldClock or Design.Hut or Design.Pond or Design.Silo or Design.Well or Design.Mill or Design.Stable or Design.Hutch or Design.ShippingBin;

    internal static bool AuthoredCraftablePaint(Design design)=>AuthoredMachine(design) || AuthoredFireFixture(design) ||
        AuthoredSculpture(design) || AuthoredContainer(design) || AuthoredUtility(design) || NativeUtilityFixtures.Model(design) ||
        IsScarecrow(design) || StandingSign.Model(design) || AuthoredHardware(design) || WorkshopModel(design) ||
        MushroomLog(design) || NativeStorage.Model(design) || CapsuleArt.Model(design) ||
        MinePropArt.Model(design) || FieldBlockArt.Model(design) || IrrigationArt.Model(design) || design==Design.CrabPot || OpaqueCraftable(design);

    internal static bool OpaqueCraftable(Design design)=>YardSculptureModel(design) || PlanterArt.Model(design) ||
        DisplayArt.Model(design) || OrnamentArt.Model(design) || SeasonalFieldArt.Model(design) || PortableArcades.Model(design) || CurioFigures.Model(design) || design is Design.Anvil or Design.Bonfire;

    internal static float CraftableContactMinimum(Design design)=>
        AuthoredHardware(design) || WorkshopModel(design) || NativeStorage.Model(design) ||
        CapsuleArt.Model(design) || MinePropArt.Model(design) || FieldBlockArt.Model(design) ||
        IrrigationArt.Model(design) || IrrigationArt.BaseModel(design) || NativeUtilityFixtures.Model(design) || design==Design.CrabPot || OpaqueCraftable(design)?.125f:0;

    internal static bool MeasuredCraftable(Design design)=>AuthoredCraftablePaint(design) || design is
        Design.BigChest or Design.Sprinkler or Design.QualitySprinkler or Design.IridiumSprinkler;

    internal static (int Left,int Width,int Height) AnimalDoor(Design design)=>design switch
    {
        Design.Barn=>(48,32,22),
        Design.LargeBarn or Design.DeluxeBarn=>(64,32,22),
        Design.Coop=>(32,16,16),
        Design.DeluxeCoop=>(25,16,16),
        _=>default
    };

    // The two side tips and two end tips surround the colored union.
    void BasicSprinkler()
    {
        // Native cropped frame: a two-column stem, transverse
        // nozzles out to x0 and x13 and a fore-aft head at x5–8.
        Box(6,8,0,6,0,2);
        Box(5,9,1,5,.4f,4);
        Box(4,10,2,4,2.5f,4);
        Box(0,14,2.5f,3.5f,4.5f,5.5f);
        Box(1,13,2,4,4,6);
        // One through pipe with equal ends, flush with the cross arm.
        Box(5,9,-1,7,4.5f,6);
    }

    // The measured silver heads are centered at x1.5/14.5 and x8.
    void SprinklerHead(int height,bool iridium)
    {
        float phase=height-(iridium?15:14),side=iridium?1.16f:1.48f;
        float railTop=3.75f+phase,railBase=2+phase;
        Box(7,9,.1f,2.8f,0,railTop);
        Box(6,10,.5f,2.8f,.75f,railBase+1);
        Box(side,16-side,4.25f,iridium?6.9f:6,railBase,railTop);
        Box(6.4f,9.6f,1.8f,8.75f,railBase,railTop);
        Turn(8,4.9f,iridium?3.6f:2.75f,2.5f,20,
            (railBase,.86f),(railTop,1),(railTop+.65f,.78f));
        foreach(float x in new[]{side,16-side})
            Turn(x,5.1f,side,side,20,(railBase-.25f,1),(5.25f+phase,1),(5.7f+phase,.8f));
        float front=iridium?2.65f:2.1f,rear=iridium?2.9f:1.96f;
        Turn(8,iridium?2.7f:2.15f,front,front,20,(railBase,1),(railTop+.15f,1),(railTop+.55f,.85f));
        Turn(8,iridium?8.1f:8.65f,rear,rear,20,
            (railBase+.8f,.70f),(railTop,1),(railTop+.15f,.74f));
    }

    void FarmScarecrow(int height)
    {
        // The four ink columns at the boot are the wooden peg. The sleeves
        // and the overalls begin above it, where the sprite widens.
        float foot=height-31;
        Box(6,10,0,2.75f,0,13+foot);
        Box(4,12,1,6,7.5f+foot,18+foot);
        Box(.5f,4.75f,1.25f,4.5f,9+foot,18+foot);
        Box(11.25f,15.5f,1.25f,4.5f,9+foot,18+foot);
        Turn(8,3.25f,5.25f,2.75f,20,(18+foot,.90f),(23+foot,1),(25+foot,.88f));
        Turn(8,4,8,4,24,(22+foot,.80f),(25+foot,1),(26+foot,.74f),
            (28+foot,.71f),(28.5f+foot,.59f));
    }

    // The map sprites use the same tilted projection as farm buildings.
    // Roof forms follow the visible ridge and front eaves. Paint carries
    // signs, trim and brick joints without turning them into raised blocks.
    void MapSaloon()
    {
        // The ridge carries shingles through row 54. The two diagonals
        // end at rows 92 and 93. Keep those last dark rows on the pitch,
        // with only the narrow trim vertical above the orange brick.
        Extrude(0,54.5f,0,.65f,new (float X,float Z)[]{
            (0,44.5f),(8,52.5f),(45,89.5f),(66,89.5f),(104,51.5f),(112,43.5f)},
            x=>Math.Max(0,Math.Max(8-x,x-104)),x=>x<=45?53.5f:54.5f);
        Roof(.35f,54,0,(4,47.85f),(8,51.85f),(45,88.85f),(66,88.85f),(80,74.85f));
        Roof(7.5f,54,0,(80,74.85f),(97,57.85f));
        Roof(.35f,7.5f,47.65f,(80,74.85f),(97,57.85f));
        Roof(.35f,54,0,(97,57.85f),(104,50.85f),(110,44.85f));
        Box(80,97,0,7.5f,0,3);Box(80,97,3,7.5f,3,6);Box(80,97,6.75f,7.5f,6,8.5f);
    }

    void MapMarket()
    {
        // The bay fronts turn through 45 degrees on each side of the
        // recessed panels. A second shallow notch separates the ribs.
        Box(16,112,23,75,0,74);
        Box(112,144,24,75,0,74);
        Box(144,176,23,75,0,74);
        foreach(int x in new[]{16,144})
        {
            Extrude(14,25,6,0,new (float,float)[]{(x,74),(x+5,74),(x+14,74),
                (x+16,74),(x+18,74),(x+27,74),(x+32,74)},
                u=>14+MathF.Max(MathF.Max(0,5-MathF.Min(u-x,x+32-u)),2-MathF.Abs(u-x-16)));
        }
        Extrude(16,25,6.1f,0,new (float,float)[]{(48,74),(51,74),(54,74),(74,74)},
            u=>16+MathF.Max(0,3-MathF.Abs(u-51)));
        Box(112,144,16,25,8.1f,74);
        // The narrow blue returns surround the curved upper corners
        // of the separately painted recruitment board.
        Box(112,115,16,24,0,8.1f);
        Box(115,116,16,24,6.6f,8.1f);Box(116,117,16,24,7.5f,8.1f);
        Box(142,143,16,24,7.5f,8.1f);Box(143,144,16,24,6.6f,8.1f);
        Box(74,112,16,25,0,74);
        // Trace the lower bevels independently. The shorter inner
        // wall has its footing behind the separate recruitment board.
        MarketFoot((16,21.9f),(17.5f,19.4f),(18.5f,18.4f),(19.5f,17.35f),
            (20.5f,17.35f),(21.5f,16.4f),(43.5f,16.4f),(46.5f,19.4f),(50.5f,19.4f),
            (51.5f,18.4f),(52.5f,17.35f),(53.5f,16.4f),(74,16.4f));
        MarketFoot((144,19.4f),(146.5f,19.4f),(149.5f,16.4f),(170.5f,16.4f),
            (171.5f,17.35f),(172.5f,17.35f),(174.5f,19.4f),(176,21.9f));
        // The long horizontal fold on either side of the entry follows
        // the same turns as the two blue housings below it.
        foreach(int x in new[]{16,144})
            Extrude(12,19,20,0,new (float,float)[]{(x,24),(x+5,24),(x+27,24),(x+32,24)},
                u=>12+MathF.Max(0,5-MathF.Min(u-x,x+32-u)));
        Box(48,74,13,18,20,24);Box(116,144,13,18,20,24);
        Box(0,192,4,79,73.05f,77);
        Box(1,191,4,9,77,81);
        Box(1,191,74,79,77,80.35f);
        for(int tile=0;tile<12;tile++)
            Box(tile==0?2:tile*16+1,tile==11?190:(tile+1)*16,74,79,80.35f,81);
        Box(0,1,77.2f,79,77,79);
        Box(191,192,77.2f,79,77,79);
        Box(1,6,9,74,77,81);Box(186,191,9,74,77,81);
        // The native roof vent starts at row 30. Its seven dark
        // slots are openings with metal ribs seated on the roof.
        Box(15,47,37.85f,40.4f,77,80.65f);
        Box(15,47,47.35f,49.25f,77,80.65f);
        Box(15,18,40.4f,47.35f,77,80.65f);
        Box(44,47,40.4f,47.35f,77,80.65f);
        for(int x=20;x<=40;x+=4)Box(x,x+2,40.4f,47.35f,77,80.65f);
        foreach(int x in new[]{8,184})
        {
            Box(x-8,x+8,0,9.2f,0,3);
            Turn(x,4.75f,5,4.35f,18,(2.8f,1),(73.25f,1));
        }
        Box(67,134,2,6,69,80);

        void MarketFoot(params (float X,float Depth)[] edge)
        {
            var front=edge.ToDictionary(point=>point.X,point=>point.Depth);
            Extrude(16,25,0,0,edge.Select(point=>(point.X,6.2f)).ToArray(),x=>front[x]);
        }
    }

    void MapFishShop()
    {
        // Native 10 x 10 stamp. At the game camera each painted row
        // equals 160 minus setback minus height. The ridge spans rows
        // 2..58, the wall ends at 144 and the footings end at 153.
        Gable(16,60,0,11,6,62,5,(7,35),(64,96),(95,96),(154,35));
        // Window and its projecting hood. Keep the small gable in
        // front of the siding, with the lower ends on the same lintel.
        Gable(12,18,29,3,8,19,4,(77,45),(99,71),(107,71),(127,45));
        foreach(float x in new[]{24f,136f})
        {
            Turn(x,12,5.5f,5,18,(0,1),(12,.9f),(17,.86f),(20,1),(52,1));
            Turn(x,12,7.5f,7,18,(16,.86f),(18,1),(21,1),(23,.85f));
        }
        Turn(126,41,3,3,14,(60,1),(85,1));
        Turn(126,41,5,4,14,(84,1),(88,1));
        Box(44,68,6,17,0,3);
        // Counter, narrow legs and the two vessels on its top.
        Box(95,126,6,16,10,12);
        foreach(float x in new[]{98f,120f})Box(x,x+3,7,11,0,10);
        Turn(111,12,2,2,12,(12,1),(15,1));
        Turn(118,12,1.5f,1.5f,12,(12,1),(14,1));
    }

    void MapClinicShops()
    {
        // The small clinic roof climbs behind the short west eave.
        // Its front pitch stays above the window and the back joins
        // the taller dormer on the original sloping course.
        float ClinicRise(float x)=>x<=10.7f?14.5f+x*(2.6f/10.7f):
            x<=35.5f?17.1f-(x-10.7f)*(.2f/24.8f):
            Math.Max(0,16.9f-(x-35.5f)*(.4f));
        Extrude(13,44,0,4,new (float X,float Z)[]{
            (0,36),(10.7f,47),(35.5f,72.6f),(78,73),(82,70)},rearRise:ClinicRise);
        Extrude(16,44,0,0,new (float X,float Z)[]{
            (3.02f,35),(10.7f,43),(35.5f,68.6f),(78,69),(80,67)},rearRise:ClinicRise);
        // The horizontal west return occupies rows 55..66. Seat its
        // upper surface in the pitch at (28.5,62.5), carrying the short
        // overhang into the slope above the triangular window.
        Extrude(25.8f,34.7f,0,3.55f,new (float X,float Z)[]{
            (0,72.15f),(1.15f,73.25f),(31.5f,73.25f)});
        Box(3,30,29,35,33,69.7f);
        // The eave spans columns 35..75 but the blue window wall below
        // row 47 occupies only 39..71. Expose the two underlying slopes.
        Gable(21,46,95,1,19,43,3,(35.42f,100.65f),(54.73f,119.9f),(56.95f,119.9f),(76,100.65f));
        Box(39.1f,72.3f,21,46,74,95);
        Box(35,79,10,25,71,74);
        Box(36,78,16,45,0,72);
        // Pierre's ridge is continuous between x106 and x175, and
        // the smaller right roof projects to rows 32 through 91.
        Eaves(1,61,3,(76.1f,71.75f),(78.6f,71.75f),(105.9f,99.3f),
            (177.3f,99.3f),(204.5f,71.3f));
        Roof(.35f,55,0,(80.2f,71.8f),(106,98),(135,98));
        Box(135,180,.35f,55,0,51);
        Box(135,180,12,55,51,98);
        Roof(.35f,55,0,(180,93),(204,68.8f));
        Box(203,237,.35f,57,0,70);
        Eaves(1,60,2,(203,72),(238.6f,72),(239.9f,71.2f));
        Box(188,204.8f,18,30,59,109);
        Box(187.6f,204.8f,18,30,109,112);
        // The door opens onto a recessed balcony. The native five
        // pale panes sit between separate posts and between two rails.
        Box(135.5f,181.5f,.35f,12,50.35f,53.55f);
        Box(137.9f,179,7.6f,12.3f,53.55f,57.5f);
        Box(135.9f,138.5f,.55f,2.8f,53.55f,76);
        Box(179,181.8f,.55f,2.8f,53.55f,76);
        foreach(var (left,right) in new (float,float)[]{
            (143.6f,146.5f),(152.6f,155.5f),(160.7f,163.6f),(169.7f,172.7f)})
            Box(left,right,.55f,2.15f,53.55f,62.3f);
        Box(136,181.6f,.55f,2.45f,62.25f,64.35f);
        int panes=faces.Count;
        foreach(var (left,right) in new (float,float)[]{
            (138.5f,143.6f),(146.5f,152.6f),(155.5f,160.7f),(163.6f,169.7f),(172.7f,179)})
            Quad(P(left,1.18f,53.55f),P(right,1.18f,53.55f),
                P(right,1.18f,62.25f),P(left,1.18f,62.25f),System.Numerics.Vector3.UnitY);
        (transparentFaces??=new()).UnionWith(Enumerable.Range(panes,faces.Count-panes));
    }

    void MapCommunityHall()
    {
        // The wings use the original uninterrupted shingles under the
        // tower and keep the two inset banks of glass in the front wall.
        foreach(int x in new[]{3,122})
        {
            int l=x+29,r=l+17;
            Box(x,x+68,21,53,0,77);
            Box(x,l,7,21,0,77);Box(r,x+68,7,21,0,77);
            Box(l,r,7,21,0,22);Box(l,r,7,21,50,77);
            Box(l+7,l+9,7,21,22,50);Box(l,r,7,21,34,36);
            Box(x+10,x+58,2,11,9,10.25f);
        }
        Eaves(2.3f,54,2.65f,(0,68),(9,78),(183,78),(192,68));
        Gable(11,53,5,1,4,53,3,(63,74),(94,107),(100,107),(129,74));
        foreach(int x in new[]{69,112})
        {
            Box(x,x+11,0,10,0,75);
            Box(x-1,x+12,0,11,0,4);
        }
        // The actual steps use separate Back tiles. The tower stops
        // at their upper landing instead of casting a second solid
        // stair over the painted treads.
    }

    // The dry walls carry two recessed terraces, with a smaller octagon
    // above the first. The stepped rim casts a shadow into its own well.
    void MapOasis()
    {
        OctagonalTerrace(2,126,0,63,13,0,53,5);
        OctagonalTerrace(26,102,20,66,10,39,103,4);
    }

    void OctagonalTerrace(float left,float right,float front,float back,float cut,
        float floor,float lip,float rim)
    {
        var up=System.Numerics.Vector3.UnitZ;
        System.Numerics.Vector3[] Loop(float inset,float height)
        {
            float l=left+inset,r=right-inset,f=front+inset,b=back-inset;
            float c=cut-inset*.6f;
            return new[]{P(l+c,f,height),P(r-c,f,height),P(r,f+c,height),P(r,b-c,height),
                P(r-c,b,height),P(l+c,b,height),P(l,b-c,height),P(l,f+c,height)};
        }
        var baseRing=Loop(0,floor);
        var outside=Loop(0,lip);
        var inside=Loop(rim,lip);
        var inset=Loop(rim,lip-5);
        var center=P((left+right)*.5f,(front+back)*.5f,lip-5);
        for(int i=0;i<8;i++)
        {
            int j=(i+1)%8;
            var normal=(outside[i]+outside[j])*.5f-center;
            normal.Z=0;
            Quad(baseRing[i],baseRing[j],outside[j],outside[i],normal);
            Tri(baseRing[i],baseRing[j],center with {Z=floor},-up);
            Quad(outside[i],outside[j],inside[j],inside[i],up);
            Quad(inside[i],inside[j],inset[j],inset[i],-normal);
            Tri(inset[i],inset[j],center,up);
        }
    }

    void Architecture(Design shape,int frameHeight,bool closedDoor)
    {
        if(TownDetails.Model(shape)){StreetFurniture(shape,frameHeight);return;}
        if(MarketArt.IsBoat(shape)){MarketBoat(shape);return;}
        if(closedDoor)
        {
            var door=AnimalDoor(shape);
            if(door.Width>0)Box(door.Left,door.Left+door.Width,shape==Design.DeluxeCoop?0:1,3,0,door.Height);
        }
        switch(shape)
        {
            case Design.StoneCabin: StoneCabin();break;
            case var obelisk when FarmObeliskModel(obelisk): ObeliskShaft();break;
            case Design.Mailbox: HouseMailbox();break;
            case Design.GoldClock: GoldClock();break;
            case Design.Hut: JunimoHut(closedDoor);break;
            case var bowl when PetBowlModel(bowl): FarmPetBowl(bowl);break;
            case Design.ShippingBin: ShippingBin();break;
            case Design.Pond: PondRim();break;
            case Design.MarketFloatLantern: MarketFloatLantern();break;
            case Design.MapResortBar: ResortCabana(false);break;
            case Design.MapResortCabana: ResortCabana(true);break;
            case Design.MapResortUmbrella: ResortUmbrella();break;
            case Design.MapResortSeat or Design.MapResortStool or Design.MapResortTable: ResortFurniture(shape);break;
            case Design.MapTownLamp:
                // 907,939,971,1003. Housing spans x3..12, the central
                // sleeve x4..11 and the masonry plinth the full tile.
                Box(0,16,0,10,0,5);
                Roof(1,9,5,(0,7),(4,12),(12,12),(16,7));
                Turn(8,5,3,3,16,(10,1),(29,.76f),(31,1));
                Turn(8,5,4,3,16,(27,.8f),(29,1),(40,1),(42,.62f));
                Turn(8,5,2,2,12,(40,1),(47,1));
                Turn(8,5,5,4,16,(46,.72f),(48,.78f),(52,.8f),(54,1),(56,1),(59,.18f));
                break;
            case Design.MapTownFence: TownPickets();break;
            case Design.MapTownBin: TownTrashCan();break;
            case Design.MapTownSwings:
                Box(2,6,4,9,0,66);Box(75,79,4,9,0,66);
                Box(2,79,4,9,63,67);
                foreach(int seat in new[]{24,56})
                {
                    Box(seat-7,seat+7,2,8,18,20);
                    foreach(float x in new[]{seat-6.5f,seat+6.5f})
                        TownRod(P(x,6,19),P(x,6,64),.55f,.55f);
                }
                break;
            case Design.MapTownSlide: TownChute();break;
            case Design.MapTownFountain: TownFountain();break;
            case Design.MapWoodsShrine or Design.MapWoodsColumn or Design.MapWoodsBrokenColumn or
                Design.MapWoodsFallenColumn: WoodsRuins(shape);break;
            case Design.MapSaloon: MapSaloon();break;
            case Design.MapMarket: MapMarket();break;
            case Design.MapFishShop: MapFishShop();break;
            case Design.MapClinicShops: MapClinicShops();break;
            case Design.MapCommunityHall: MapCommunityHall();break;
            case Design.MapOasis: MapOasis();break;
            case Design.MapSamHouse: MapSamHouse();break;
            case Design.MapHaleyHouse: MapHaleyHouse();break;
            case Design.MapAlexHouse: MapAlexHouse();break;
            case Design.MapMayorHouse: MapMayorHouse();break;
            case Design.MapMuseum: MapMuseum();break;
            case Design.MapBlacksmith: MapBlacksmith();break;
            case Design.MapTrailer: MapTrailer();break;
            case Design.MapBeachCabin: MapBeachCabin();break;
            case Design.MapWizardTower: MapWizardTower();break;
            case Design.MapLeahCabin: MapLeahCabin();break;
            case Design.MapLeahAnnex: MapLeahAnnex();break;
            case Design.MapCarpenterGarage: MapCarpenterGarage();break;
            case Design.MapCarpenter: MapCarpenter();break;
            case Design.MapAdventureGuild: MapAdventureGuild();break;
            case Design.MapSpa: MapSpa();break;
            case Design.MapMinePortal: MapMinePortal();break;
            case Design.MapCactusLow: MapDesertCactus(false);break;
            case Design.MapCactusTall: MapDesertCactus(true);break;
            case Design.MapDesertPillar: MapDesertPillar();break;
            case Design.MapDesertPalm: MapDesertPalm();break;
            case Design.MapDesertCavern: MapDesertCavern();break;
            case Design.MapCactusFlower: MapCactusFlower();break;
            case Design.MapDesertRibHigh: MapDesertRib(true);break;
            case Design.MapDesertRibLow: MapDesertRib(false);break;
            case Design.MapDesertSkull: MapDesertSkull();break;
            case Design.MapDesertBench: MapDesertBench();break;
            case Design.MapDesertStop: MapDesertStop();break;
            case Design.MapIslandRuins: MapIslandRuins();break;
            case Design.MapIslandCabin: MapIslandCabin();break;
            case Design.MapCalderaForge: MapCalderaForge();break;
            case Design.MapIslandTreehouse: MapIslandTreehouse();break;
            case Design.MapEggSaladBuffet or Design.MapEggPunchBuffet: PlainBuffet(32);break;
            case Design.MapWinterFeastRoast or Design.MapWinterFeastPudding: PlainBuffet(48);break;
            case Design.MapSpiritFeastCarved or Design.MapSpiritFeastHarvest: PlainBuffet(64);break;
            case Design.MapFestivalChairLeft or Design.MapFestivalChairRight:
                PlainFestivalChair(shape==Design.MapFestivalChairRight);break;
            case Design.MapWinterTree: WinterTree();break;
            case var gift when TownFestivalArt.Gift(gift): WinterGift(gift);break;
            case Design.MapFairTent: TownFairTent();break;
            case Design.MapFairCabinet: TownFairCabinet();break;
            case Design.MapFairBanner: Box(0,96,.35f,1.65f,0,29.8f);break;
            case Design.MapFairPicnic: PicnicTable();break;
            case var display when FairDisplayArt.Display(display): PlainFairDisplay();break;
            case Design.MapTheater: MapTheater();break;
            case Design.MapTheaterSign: MapTheaterSign();break;
            case Design.MapLimousine: MapLimousine();break;
            case Design.MapTrafficCone: MapTrafficCone();break;
            case Design.MapSwampHut: MapSwampHut();break;
            case Design.MapSwampTree: MapSwampTree(false);break;
            case Design.MapSwampSapling: MapSwampTree(true);break;
            case Design.MapWitchShrineLeft: MapWitchShrine(false,false);break;
            case Design.MapWitchShrineCenter: MapWitchShrine(true,false);break;
            case Design.MapWitchShrineRight: MapWitchShrine(false,true);break;
            case Design.MapGuildLeftWall: GuildSide(true);break;
            case Design.MapGuildRightWall: GuildSide(false);break;
            case Design.MapGuildHearth: MapGuildHearth();break;
            case Design.MapGuildCounter: MapGuildCounter();break;
            case Design.MapGuildCabinet: MapGuildCabinet();break;
            case Design.MapGuildShelf: MapGuildShelf();break;
            case Design.MapGuildBarrel: MapGuildBarrel(false);break;
            case Design.MapGuildKeg: MapGuildBarrel(true);break;
            case Design.MapGuildTable: MapGuildTable();break;
            case Design.MapGuildStool: MapGuildStool();break;
            case Design.MapGlassPalm or Design.MapGlassFlower or Design.MapGlassPot or Design.MapGlassSprout
                or Design.MapGlassEdging or Design.MapHutchBowl or Design.MapHutchTap or Design.MapHutchBars
                or Design.MapHutchLamp or Design.FurnitureTubeTV: RoomHardware(shape);break;
            case Design.MapGlassRear or Design.MapGlassLeft or Design.MapGlassRight: MapGlassFrame(shape);break;
            case Design.MapGlassPlanter or Design.MapGlassShelf or Design.MapGlassHose: MapGlassFixture(shape);break;
            case Design.KitchenBack or Design.KitchenSide: KitchenCase(shape);break;
            case Design.MapTradeWall: MapShopBackWall();break;
            case Design.MapTradeForge: MapTradeFurnace();break;
            case Design.MapTradeAnvil: MapTradeAnvil();break;
            case Design.MapTradeCounter: MapTradeCounter();break;
            case Design.MapTradeBed: MapTradeBed();break;
            case Design.MapTradeTable: MapFieldTable();break;
            case Design.MapTradeCupboard or Design.MapTradeTank or Design.MapTradeRodRack or
                 Design.MapTradeLeftRack or Design.MapTradeRightRack: MapTradeDisplay(shape);break;
            case Design.MapIceDome or Design.MapIceMerchant: MapIceDome(shape==Design.MapIceMerchant);break;
            case Design.MapIceMermaid or Design.MapIceWizard or Design.MapIceCastle: MapIceSculpture(shape);break;
            case Design.MapIceSnowman or Design.MapIceSnowPile: MapIceSnowman(shape==Design.MapIceSnowPile);break;
            case Design.MapIceStand: MapIceStand();break;
            case Design.MapFlowerStall: MapFlowerStall();break;
            case Design.MapFlowerBanquet: MapFlowerBanquet();break;
            case Design.MapFlowerPicnic: MapFlowerPicnic();break;
            case Design.MapFlowerBarrel or Design.MapFlowerTub or Design.MapFlowerBunch: MapFlowerPlant(shape);break;
            case Design.MapMazeAcross or Design.MapMazeAlong: MapMazeHedge(shape==Design.MapMazeAcross);break;
            case Design.MapMazeWitchHut: MapMazeWitchHut();break;
            case Design.MapMazeSpider: MapMazeSpider();break;
            case Design.MapMazePen: MapMazePen();break;
            case Design.MapAnimalBeam or Design.MapAnimalBarrel or Design.MapAnimalBasin or Design.MapAnimalBucket or
                 Design.MapAnimalWood or Design.MapAnimalTools or Design.MapAnimalHopper or Design.MapAnimalFeed or
                 Design.MapAnimalRoll or Design.MapAnimalBale or Design.MapAnimalPen:
                MapAnimalFixture(shape);break;
            case Design.MapScienceWalls: MapScienceWall();break;
            case Design.MapScienceCounter or Design.MapScienceLab or Design.MapScienceLabSide or Design.MapScienceBench:
                MapScienceCounter(shape);break;
            case Design.MapScienceBed: MapScienceBed();break;
            case Design.MapScienceShelf or Design.MapScienceTall: MapScienceStore(shape==Design.MapScienceTall);break;
            case Design.MapScienceTable: MapScienceTable();break;
            case Design.MapScienceSeat: MapClinicSeat();break;
            case Design.MapShopRear or Design.MapClinicRear: MapShopBackWall();break;
            case Design.MapShopCheckout or Design.MapClinicDesk: MapShopCounter(shape==Design.MapClinicDesk);break;
            case Design.MapShopShelf or Design.MapShopProduceStand: MapShopShelf(shape==Design.MapShopProduceStand);break;
            case Design.MapShopGondola: MapShopGondola();break;
            case Design.MapShopProduce: MapShopProduce();break;
            case Design.MapShopShrine: MapShopShrine();break;
            case Design.MapClinicBed: MapClinicBed();break;
            case Design.MapClinicCurtain or Design.MapClinicCurtainSide: MapClinicCurtain(shape==Design.MapClinicCurtainSide);break;
            case Design.MapClinicLab or Design.MapClinicCabinet: MapClinicStorage(shape==Design.MapClinicCabinet);break;
            case Design.MapClinicSeat: MapClinicSeat();break;
            case Design.MapCenterRear: MapCenterRear();break;
            case Design.MapCenterHearth: MapCenterHearth();break;
            case Design.MapCenterBoiler: MapCenterBoiler();break;
            case Design.MapCenterPipe: MapCenterPipe();break;
            case Design.MapCenterFloorPipe: MapCenterFloorPipe();break;
            case Design.MapCenterTank: MapCenterTank();break;
            case Design.MapCenterVault: MapCenterVault();break;
            case Design.MapCenterNotice: MapCenterNotice();break;
            case Design.MapCenterCrate or Design.MapCenterPallet: MapCenterBox(shape==Design.MapCenterPallet);break;
            case Design.MapMuseumBackWall or Design.MapMuseumDivider:
                MapMuseumWall(shape==Design.MapMuseumDivider);break;
            case Design.MapMuseumCase or Design.MapMuseumCornerCase or Design.MapMuseumEndCase or Design.MapMuseumLongCase:
                MapMuseumCase(shape);break;
            case Design.MapMuseumBookcase: MapMuseumShelf();break;
            case Design.MapMuseumFireplace: MapMuseumFireplace();break;
            case Design.MapMuseumReadingTable or Design.MapMuseumStudyDesk:
                MapMuseumDesk(shape==Design.MapMuseumReadingTable);break;
            case Design.MapMuseumGem or Design.MapMuseumBone or Design.MapMuseumRelic or Design.MapMuseumRelicFlat or Design.MapMuseumEgg:
                MapMuseumExhibit(shape);break;
            case Design.MapSaloonWall: MapSaloonWall();break;
            case Design.MapSaloonCounter: MapSaloonCounter();break;
            case Design.MapSaloonShelves: MapSaloonShelves();break;
            case Design.MapSaloonHearth: MapSaloonHearth();break;
            case Design.MapSaloonCooler:
            case Design.MapSaloonVendor: MapSaloonCabinet(false);break;
            case Design.MapSaloonArcade: MapSaloonCabinet(true);break;
            case Design.MapSaloonJukebox: MapSaloonJukebox();break;
            case Design.MapSaloonPool: MapSaloonPool();break;
            case Design.MapSaloonStool: MapSaloonStool();break;
            case Design.MapSaloonBear: MapSaloonBear();break;
            case var manor when ManorRoomArt.Model(manor): ManorFixtureTemplate(manor);break;
            case Design.MapFieldTable: MapFieldTable();break;
            case Design.MapFieldDesk: MapFieldDesk();break;
            case Design.MapFieldCabinet: MapFieldCabinet();break;
            case Design.MapFieldPot: MapFieldPot();break;
            case Design.MapFieldFoliage: MapFieldFoliage();break;
            case Design.MapFieldSurvey or Design.MapFieldPlaque: MapFieldSurvey();break;
            case Design.MapFieldSkeleton: MapFieldSkeleton();break;
            case Design.MapFieldSnake: MapFieldSnake();break;
            case Design.MapFieldSpecimen: MapFieldSpecimen();break;
            case Design.MapFieldRestoredPlant: MapFieldRestoredPlant();break;
            case Design.MapFieldCanvas: MapFieldCanvas();break;
            case Design.MapRailWestArch: RailArch(false);break;
            case Design.MapRailEastArch: RailArch(true);break;
            case Design.MapRailSeal: RailSeal();break;
            case Design.MapStationCanopy: MapStationRoof();break;
            case Design.MapStationBench: MapStationBench();break;
            case Design.MapStationChair: MapStationChair();break;
            case Design.MapStationSignal: MapStationSignal();break;
            case Design.MapStationDropBox: MapStationDropBox();break;
            case Design.MapSummitGateRock: MapSummitGateRock();break;
            case Design.MapSummitSeat: MapSummitSeat();break;
            case Design.MapSummitStump: MapSummitStump();break;
            case Design.MapFarmFlowers:
                // The back flower rises above the rosette. Two smaller
                // blooms stand either side, at different depths.
                Turn(8,4,5,3,8,(0,.5f),(2,1),(5,.72f),(7,.2f));
                foreach(int sign in new[]{-1,1})
                    Turn(8+3*sign,5,3,2,6,(0,.25f),(3,1),(6,.3f));
                foreach(var (x,d,h) in new[]{(10,6,8),(4,3,5),(13,2,4)})
                {
                    Turn(x,d,.55f,.55f,5,(0,1),(h,1));
                    Turn(x,d,2.6f,1.9f,8,(h-1,.4f),(h,1),(h+1,.8f),(h+2,.35f));
                }
                break;
            case Design.MapCampTent: MapCampTent();break;
            case Design.MapRailCart:
                foreach(int x in new[]{3,10})
                foreach(int y in new[]{1,10})Box(x,x+3,y,y+3,0,5);
                Box(1,15,0,13,4,7);
                Box(1,15,0,2,7,15);
                Box(1,15,12,14,7,15);
                foreach(int x in new[]{0,14})Box(x,x+2,0,14,7,15);
                foreach(int y in new[]{0,12})Box(0,16,y,y+2,14,16);
                break;
            case Design.MapFareMeter:
                Box(2,14,0,8,0,3);
                Box(0,16,0,7,3,24);
                Box(1,15,0,8,23,25);
                Box(3,13,0,1,6,15);
                foreach(int x in new[]{4,7,10})Box(x,x+1,0,1,19,22);
                break;
            case Design.MapTrailPost:
                Box(6,10,1,5,0,27);
                Box(0,16,0,2,15,21);
                Box(2,15,0,2,23,29);
                break;
            case Design.MapPorchTable:
                foreach(int x in new[]{1,12})
                foreach(int y in new[]{1,10})Box(x,x+2,y,y+2,0,13);
                Box(0,16,0,14,13,16);
                Turn(8,7,6,6,10,(16,.58f),(24,.9f),(25,1),(27,1));
                Turn(8,7,7,6,9,(26,.42f),(32,1),(37,.75f),(41,.1f));
                break;
            case Design.MapTrailBox:
                // Rows 14–22 are the lid, 23–29 the front. The last
                // two rows of the lower frame contain only ground shadow.
                Box(0,16,2,11,0,7);
                break;
            case Design.MapFarmStump:
                // The upper cut spans x5..12, rows 8..15. Keep the
                // bark upright from the root flare to that same centre.
                Turn(9,7,4,4,24,(0,1.4f),(5,1.1f),(7,1),(13,1),(14,.94f));
                foreach(int dx in new[]{-1,1})
                    foreach(int dy in new[]{-1,1})
                        Turn(8+dx*4,7+dy*4,4,3,12,(0,1),(2,.78f),(4,.44f));
                Turn(8,11,2,3,8,(0,1),(4,.8f),(7,.3f));
                break;
            case Design.MapFarmStatue:
                Box(2,14,0,12,0,3);
                Turn(8,6,5,5,12,(3,1),(6,.85f),(16,.85f),(18,.65f));
                Turn(8,6,5,4,12,(15,.8f),(18,1),(24,.85f),(26,.65f));
                Turn(5,6,2,2,8,(22,1),(29,1),(31,.65f));
                Turn(11,6,2,2,8,(22,1),(29,1),(31,.65f));
                break;
            case Design.MapSummitBoulder: MapSummitBoulder();break;
            case Design.MapSummitLimbLeft: MapSummitLimb(true);break;
            case Design.MapSummitLimbRight: MapSummitLimb(false);break;
            case Design.MapTunnelLamp: MapTunnelLamp();break;
            case Design.MapTunnelPanel: MapTunnelPanel();break;
            case Design.MapTunnelOutlet: MapTunnelOutlet();break;
            case Design.MapSewerGrate: MapSewerGrate();break;
            case Design.MapSewerIdol: MapSewerIdol();break;
            case Design.MapSewerArch: MapSewerArch();break;
            case Design.MapSewerLadder: MapSewerLadder();break;
            case Design.MapSewerSconce: MapSewerSconce();break;
            case Design.MapSewerCap: MapSewerCap();break;
            case Design.MapDungeonLadder: MapDungeonLadder();break;
            case Design.MapDungeonTimber: MapDungeonTimber();break;
            case Design.MapDungeonBell: MapDungeonTimber();MapDungeonBell();break;
            case Design.MapDungeonElevator: MapDungeonElevator();break;
            case Design.MapMineElevator: MapMineElevator();break;
            case Design.MapMineHoist: MapMineHoist();break;
            case Design.MapMineBoarded: MapMineBoarded();break;
            case Design.MapMineCart: MapMineCart();break;
            case Design.MapMineHatch: MapMineHatch();break;
            case Design.MapMineSupply: MapMineSupply();break;
            case Design.MapMineCrate: MapMineCrate();break;
            case Design.MapMineCoal: MapMineCoal();break;
            case Design.MapPierLeft: MapPierEdge(true);break;
            case Design.MapPierRight: MapPierEdge(false);break;
            case Design.MapPierPiling: MapPierPiling();break;
            case Design.MapPierFascia: Box(0,16,7,10,3.5f,BeachPierArt.FrontRise);break;
            case Design.StarterParcel:
                Box(0,16,0,11,0,9);
                Box(0,16,0,11,9,11);
                break;
            case Design.DecorativeBowl:
                TurnRings(8,6,8,6,24,true,(0,.54f),(2,.72f),(6,.95f),(8,1),(8,.84f),(2,.45f));
                break;
            case >=Design.CoastCrate and <=Design.ValleyCases: CoastFixture(shape,frameHeight);break;
            case Design.MapPierBench: MapPierBench();break;
            case Design.MapPierLamp: MapPierLamp();break;
            case Design.MapPierBarrel: MapPierBarrel();break;
            case Design.MapWitchCauldron: MapWitchCauldron();break;
            case Design.MapFestivalStall: MapFestivalStall();break;
            case Design.MapFestivalEggTent: MapFestivalEggTent();break;
            case Design.MapFestivalKitchen: MapFestivalKitchen();break;
            case Design.MapFestivalArena: MapFestivalArena();break;
            case Design.MapFestivalAidTent: MapFestivalAidTent();break;
            case Design.MapFestivalWagon: MapFestivalWagon();break;
            case Design.MapFestivalPig: MapFestivalPig();break;
            case Design.MapFestivalCotSide: MapFestivalCot(true);break;
            case Design.MapFestivalCotFront: MapFestivalCot(false);break;
            case Design.MapPamHouse: MapPamHouse();break;
            case Design.MapPamPlanter: MapPamPlanter();break;
            case Design.MapPamChair: MapPamChair();break;
            case Design.MapRuinedMarket: MapRuinedMarket();break;
            case Design.MapMarketVan: MapMarketVan();break;
            case Design.MapMarketBin: MapMarketBin();break;
            case Design.MapMarketClosedSign: SignBoard(32,3,14,5,25);break;
            case Design.MapDogHouse: MapDogHouse();break;
            case Design.MapDogPen: MapDogPen();break;
            case Design.MapDogBowl: MapDogBowl();break;
            case Design.MapRaccoonStump: MapRaccoonStump(false);break;
            case Design.MapRaccoonHouse: MapRaccoonStump(true);break;
            case Design.MapLeoTreehouse: MapLeoTreehouse();break;
            case Design.MapRanchSilo: MapRanchSilo();break;
            case Design.MapRanchWing: MapRanchWing();break;
            case Design.MapRanchStable: MapRanchStable();break;
            case Design.House: case Design.Cottage: case Design.Manor:
            {
                // The starter house has a log stack under a low lean-to.
                // Upgrades extend the main gable over that space.
                bool wide=shape==Design.Manor;
                int left=wide?10:shape==Design.Cottage?26:49;
                int a=wide?51:shape==Design.Cottage?64:86;
                int b=wide?104:shape==Design.Cottage?93:90;
                int right=wide?145:130;
                int front=wide?1:2;
                // The front eave and rear ridge are 32 rows apart.
                // The porch is exposed between the wall and the steps.
                if(shape==Design.House)HousePorch();
                else
                {
                    Box(wide?1:0,wide?144:128,front,52,0,10);
                    Box(1,wide?144:128,7,52,10,12);
                    Box(63,112,0,20,0,12);
                }
                if(!wide)
                {
                    bool starter=shape==Design.House;
                    if(starter)HouseFirewood();
                    else
                    {
                        Box(0,left+3,21,48,10,46);
                        Box(0,left+4,21,48,46,52);
                    }
                    // Leave the slot between the cabin and the right rail open.
                    int landing=shape==Design.House?14:10;
                    Box(128,134,front,31,0,landing);
                    // The upright and the long top rail share one height.
                    // They end together at the far edge of the gold strip.
                    if(starter)
                    {
                        Box(129,133,front,21,landing,26);
                        Box(127,129,17,21,23,26);
                    }
                    else Box(128,134,17,31,landing,17);
                    if(starter)
                    {
                        // The run of outside boards and the short return
                        // under the eave share the porch's level top.
                        Box(130,134,71,81,0,14);
                        Box(134,144,1,81,0,14);
                    }
                    else
                    {
                        Box(130,134,66,71,0,24);
                        Box(134,144,1,71,0,24);
                    }
                }
                else
                {
                    Box(2,10,22,26,12,47);
                    Box(0,14,21,48,47,52);
                }
                // Seat the starter house on its higher deck. Equal
                // vertical and forward shifts retain the original pixels.
                if(shape==Design.House)Gable(19,47,14,2,17,49,5,(left,54),(a,95),(b,95),(right,54));
                else Gable(24,52,8,2,22,54,5,(left,49),(a,90),(b,90),(right,49));
                // The painted brickwork sits directly on the right slope.
                int flue=wide?119:103;
                if(shape==Design.House)HollowFlue(103,116,31,38,79,66,102,2,5);
                else Box(flue,flue+14,34,48,49,92);
                break;
            }
            case Design.Cabin: case Design.Lodge:
                Box(0,80,0,32,0,10);
                Gable(11,38,5,2,10,40,5,(0,32),(40,71),(80,32));
                int stack=shape==Design.Lodge?64:55;
                Box(stack,stack+14,24,39,33,66);
                break;
            case Design.Trailer:
                Box(0,80,0,42,0,11);
                Roof(5,44,9,(0,39),(8,47),(72,47),(80,39));
                break;
            case Design.Barn:
                BarnShell(96,52,frameHeight,48);
                // The two low hay stacks sit beside the barn.
                Box(96,112,1,24,0,10);
                Box(96,112,25,52,0,12);
                break;
            case Design.LargeBarn: case Design.DeluxeBarn:
                BarnShell(112,48,frameHeight,64);
                if(shape==Design.DeluxeBarn)BarnVent();
                break;
            case Design.Coop: case Design.BigCoop: case Design.DeluxeCoop:
            {
                int end=shape==Design.Coop?64:shape==Design.BigCoop?80:96;
                CoopShell(shape,end);
                if(end<96)
                {
                    // The pen is uncovered. Its fence is low enough to
                    // see the straw from above, even beside the large coop.
                    int bed=shape==Design.Coop?5:8;
                    // The last three columns under each eave are straw.
                    int pen=shape==Design.BigCoop?BigCoopPostEnd:CoopPostEnd;
                    Box(pen,96,1,48,0,bed);
                    Box(pen,96,1,3,bed,16);
                    Box(pen,96,45,48,bed,16);
                    Box(93,96,3,45,bed,16);
                    if(shape==Design.Coop)
                    {
                        // Native pail x76..88. The rim centers 46 rows
                        // above the foot and the base rests on the straw.
                        Turn(82.5f,34,6.5f,4.55f,24,(bed,.68f),(11.6f,.94f),
                            (12,1),(13,1),(13,.78f),(11,.78f));
                    }
                }
                if(shape==Design.BigCoop)
                {
                    // The rooster on the far eave is a thin weather vane.
                    Box(9,10,47,48,39,58);
                    Box(1,17,47,48,51,52);
                    Roof(47,48,55,(4,60),(6,63),(10,57),(15,61));
                }
                break;
            }
            case Design.BigShed: BigShed();break;
            case Design.Shed:
                // Set the outer tips back where the shingled corners turn up.
                ShedShell();
                const int corner=20;
                Eaves(corner,48,6,(0,31),(2,33));
                Eaves(corner,48,6,(110,33),(112,31));
                break;
            case Design.Greenhouse:
                // On either slope the front band covers exactly rows
                // 122-u through 127-u, u measured from the nearer edge.
                // One continuous eave stops the glazing crossing the trim.
                // The 96px footprint projects to 89 rows of roof. Join
                // the front crest at Z71 to the rear at Z64, keeping the
                // full sheet on the same plane along each course.
                Extrude(0,96,0,6,new[]{(0f,37.5f),(33.5f,71f),(78.5f,71f),(112f,37.5f)},rearRise:_=>-7);
                Extrude(0,96,7,0,new[]{(2f,33.5f),(33.5f,65f),(78.5f,65f),(110f,33.5f)},rearRise:_=>-7);
                Box(2,110,0,96,0,7);
                // The rear has no doorway. Carry the glazing and its
                // frame all the way to the last row of the footprint.
                Box(2,110,94,96,0,3);
                foreach(int x in new[]{2,17,33,48,63,78,94,108})
                {
                    int height=System.Math.Min(61,28+System.Math.Min(x,110-x));
                    Box(x,x+2,94,96,3,height);
                }
                Box(2,110,94,96,26,29);
                break;
            case Design.RuinedGreenhouse:
                // No glazing yet. Keep the open slab, foundation and
                // remaining posts independent so light crosses the ruin.
                Box(2,110,0,88,0,4);
                Box(2,110,84,87,4,8);
                foreach(int x in new[]{0,109})
                {
                    Box(x,x+3,33,87,0,7);
                    Box(x,x+3,84,87,7,x==0?39:23);
                    Box(x,x+3,33,36,7,32);
                }
                Eaves(84,87,3,(94,33),(109,18));
                Eaves(34,36,3,(3,29),(32,58));
                Box(2,36,0,4,0,9);Box(76,110,0,4,0,9);
                Box(2,5,0,4,9,28);Box(107,110,0,4,9,28);
                Box(36,39,0,4,0,19);Box(73,76,0,4,0,19);
                break;
            case Design.Stable:
                FarmStable();
                break;
            case Design.Mill:
                FarmMill();
                break;
            case Design.Hutch:
                SlimeHutch();
                break;
            case Design.Silo:
                // The masonry-to-shingles seam reaches row 39 at the
                // front. The taper above it follows the actual 48px contour.
                Turn(24,12.5f,24,12.5f,64,(0,1),(89.25f,1),(93,.974f),(95,.95f),
                    (98,.91f),(102,.86f),(105,.79f),(106.5f,.70f),(108,.59f),
                    (109.7f,.47f),(111.5f,.35f),(113,.22f),(115,.10f),(115.5f,.04f));
                break;
            case Design.Sprinkler:
                BasicSprinkler();
                break;
            case Design.QualitySprinkler: case Design.IridiumSprinkler:
                SprinklerHead(frameHeight,shape==Design.IridiumSprinkler);
                break;
            case Design.BigChest:
                BigChestLid();
                break;
            case Design.FarmScarecrow:
                FarmScarecrow(frameHeight);
                break;
            case Design.Well:
                FarmWell();
                break;
            case Design.DrumBlock:case Design.FluteBlock:
                FieldBlock(shape);
                break;
            case Design.Incubator or Design.Kiln or Design.FiringKiln or Design.Anvil or Design.FarmComputer:
                WorkshopFixture(shape);
                break;
            case var curio when CurioFigures.Model(curio):
                CurioFigure(curio);
                break;
            case Design.CrabPot:
                CrabPotBasket();
                break;
            default:
                if(AuthoredMachine(shape))ReviewedMachine(shape);
                else if(WorkshopModel(shape))Workshop(shape);
                else if(CapsuleArt.Model(shape))Capsule(shape==Design.BrokenCapsule);
                else if(PlanterArt.Model(shape))Planter(shape);
                else if(DisplayArt.Model(shape))DisplayFixture(shape);
                else if(OrnamentArt.Model(shape))Ornament(shape);
                else if(MinePropArt.Model(shape))MineProp(shape,frameHeight);
                else if(SeasonalFieldArt.Model(shape))SeasonalField(shape);
                else if(PortableArcades.Model(shape))PortableArcade(shape);
                else if(IrrigationArt.Mounted(shape) is {Native:true} mount)MountedSprinkler(mount);
                else CraftableGeometry(shape);
                break;
        }
    }
}
