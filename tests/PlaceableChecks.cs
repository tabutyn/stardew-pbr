using System.Numerics;
using StardewPBR;

internal static class PlaceableChecks
{
    // Source-pixel bounds from separately placed 1.6.15 recipes. A negative
    // index denotes a small object. No textures or game install are needed.
    static readonly (string Name,int Index,int Width,int Height,Design Expected)[] Items=
    {
        ("Anvil",293,16,22,Design.Anvil),
        ("Auto-Grabber",165,16,31,Design.AutoGrabber),
        ("Auto-Petter",273,15,20,Design.AutoPetter),
        ("Bait Maker",285,16,28,Design.BaitMaker),
        ("Barrel",118,16,27,Design.MineBarrel),
        ("Bongo",75,11,20,Design.Bongo),
        ("Barrel Brazier",150,16,25,Design.BarrelFireBowl),
        ("Bee House",10,16,31,Design.Hive),
        ("Big Chest",304,16,26,Design.BigChest),
        ("Big Stone Chest",328,16,26,Design.BigStoneChest),
        ("Bone Mill",90,16,29,Design.BoneMill),
        ("Campfire",146,16,17,Design.Campfire),
        ("Carved Brazier",148,14,24,Design.CarvedFireBowl),
        ("Cask",163,16,28,Design.Cask),
        ("Charcoal Kiln",114,16,29,Design.Kiln),
        ("Cheese Press",16,14,29,Design.CheesePress),
        ("Chest",130,16,22,Design.Chest),
        ("Crab Pot",-1,16,15,Design.CrabPot),
        ("Crystalarium",21,16,26,Design.Crystalarium),
        ("Dark Sign",39,16,30,Design.DarkSign),
        ("Deconstructor",265,16,31,Design.Deconstructor),
        ("Dehydrator",286,16,29,Design.Dehydrator),
        ("Deluxe Scarecrow",167,16,31,Design.DeluxeScarecrow),
        ("Deluxe Worm Bin",298,16,27,Design.WormBin),
        ("Decorative Pitcher",111,16,23,Design.DecorativePitcher),
        ("Dried Sunflowers",112,15,31,Design.DriedSunflowers),
        ("Tub o' Flowers",109,16,21,Design.EmptyFlowerTub),
        ("Drum Block",-1,14,15,Design.DrumBlock),
        ("Farm Computer",239,16,30,Design.FarmComputer),
        ("Fish Smoker",296,15,32,Design.Smoker),
        ("Feed Hopper",99,16,32,Design.FeedHopper),
        ("Flute Block",-1,14,15,Design.FluteBlock),
        ("Furnace",13,14,28,Design.StandardFurnace),
        ("Garden Pot",62,16,20,Design.GardenPlanter),
        ("Geode Crusher",182,16,28,Design.GeodeCrusher),
        ("Gold Brazier",145,14,24,Design.GoldFireBowl),
        ("Heavy Furnace",288,14,30,Design.HeavyFurnace),
        ("Heavy Tapper",264,15,26,Design.HeavyTapper),
        ("Hopper",275,16,27,Design.ItemHopper),
        ("Iridium Sprinkler",-1,16,15,Design.IridiumSprinkler),
        ("Iron Lamp-post",153,10,31,Design.IronLantern),
        ("Keg",12,16,29,Design.Keg),
        ("Lightning Rod",9,7,27,Design.LightningRod),
        ("Loom",17,16,24,Design.Textile),
        ("Marble Brazier",151,14,25,Design.MarbleFireBowl),
        ("Mayonnaise Machine",24,14,26,Design.MayonnaiseMachine),
        ("Mini-Forge",294,16,28,Design.MiniForge),
        ("Mini-Jukebox",209,16,32,Design.MiniJukebox),
        ("Mini-Fridge",216,16,32,Design.MiniFridge),
        ("Junimo Chest",256,16,28,Design.JunimoChest),
        ("Mini-Obelisk",238,16,31,Design.MiniObelisk),
        ("Mushroom Log",283,16,22,Design.MushroomLog),
        ("Mushroom Log",284,16,29,Design.RipeMushroomLog),
        ("Oil Maker",19,14,23,Design.OilMaker),
        ("Ostrich Incubator",254,16,32,Design.OstrichIncubator),
        ("Obsidian Vase",89,15,25,Design.ObsidianVase),
        ("Preserves Jar",15,16,26,Design.PreservesJar),
        ("Quality Sprinkler",-1,16,14,Design.QualitySprinkler),
        ("Recycling Machine",20,14,24,Design.RecyclingMachine),
        ("Scarecrow",8,16,31,Design.FarmScarecrow),
        ("Rarecrow",110,16,31,Design.TopHatScarecrow),
        ("Rarecrow",113,15,31,Design.WitchScarecrow),
        ("Rarecrow",126,14,29,Design.AlienScarecrow),
        ("Rarecrow",136,16,31,Design.SnowScarecrow),
        ("Rarecrow",137,16,31,Design.FarmScarecrow),
        ("Rarecrow",138,12,28,Design.HoodedScarecrow),
        ("Rarecrow",139,16,26,Design.CritterScarecrow),
        ("Rarecrow",140,16,31,Design.MaskScarecrow),
        ("Seed Maker",25,14,24,Design.SeedMaker),
        ("Sewing Machine",247,16,24,Design.SewingStation),
        ("Heater",104,16,25,Design.PanelHeater),
        ("Workbench",208,16,27,Design.Workbench),
        ("Skull Brazier",149,14,23,Design.SkullFireBowl),
        ("Slime Egg-Press",158,16,32,Design.SlimePress),
        ("Slime Incubator",156,16,32,Design.SlimeIncubator),
        ("Solar Panel",231,16,26,Design.SolarCollector),
        ("Sprinkler",-1,14,13,Design.Sprinkler),
        ("Staircase",71,16,16,Design.Flat),
        ("Statue Of Blessings",290,16,31,Design.BlessingFigure),
        ("Statue Of Endless Fortune",127,15,29,Design.FortuneCat),
        ("Statue Of Perfection",160,15,29,Design.FortuneCat),
        ("Statue Of True Perfection",280,16,30,Design.HeartEffigy),
        ("Statue Of The Dwarf King",292,16,32,Design.DwarfFigure),
        ("Stone Brazier",144,14,24,Design.StoneFireBowl),
        ("Stone Chest",232,16,22,Design.StoneChest),
        ("Stone Frog",52,16,25,Design.StoneFrog),
        ("Stone Owl",54,14,24,Design.ClawedOwl),
        ("Stone Owl",95,15,28,Design.PlinthOwl),
        ("Singing Stone",94,16,32,Design.SingingCrystal),
        ("Stone Sign",38,16,30,Design.StoneSign),
        ("Stump Brazier",147,14,24,Design.StumpFireBowl),
        ("Tapper",105,11,25,Design.FarmTapper),
        ("Text Sign",281,14,21,Design.TextSign),
        ("Torch",-1,3,5,Design.Torch),
        ("Tub o' Flowers",108,16,30,Design.FlowerTub),
        ("Wicked Statue",83,16,31,Design.WickedSculpture),
        ("Wood Lamp-post",152,10,31,Design.TimberLantern),
        ("Wood Sign",37,16,30,Design.Sign),
        ("Wooden Brazier",143,16,24,Design.TripodBrazier),
        ("Wood Chipper",211,16,30,Design.WoodChipper),
        ("Worm Bin",154,16,25,Design.WormBin),
    };

    public static void Run(Action<bool,string> check)
    {
        CheckOverhangs(check);
        ReviewedMachineSurfaces(check);
        MachinePaintOwnership(check);
        FeedAndCollectionProfiles(check);
        HeatAndPressProfiles(check);
        FireFixtureProfiles(check);
        LanternProfiles(check);
        ContainerProfiles(check);
        UtilityProfiles(check);
        SculptureProfiles(check);
        PlacardProfiles(check);
        HardwareProfiles(check);
        CollectorProfiles(check);
        StorageProfiles(check);
        WorkshopProfiles(check);
        NativeUtilityProfiles(check);
        CurioProfiles(check);
        CapsuleAndShippingProfiles(check);
        YardSculptureProfiles(check);
        SeasonalPlanters(check);
        DisplayFixtures(check);
        SmallOrnamentProfiles(check);
        const int w=32,h=48;
        foreach(var (name,index,width,height,expected) in Items)
        {
            var design=index<0?Designs.Small(name):Designs.Craft(index,name);
            var item=new Sprite(Kind.Prop,8,38-height,width,height,38,0,design);
            // Exercise the fallback geometry without access to a live silhouette.
            var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),item};
            var mesh=Proxy.Build(sprites)[1].Mesh;
            if(design!=expected || mesh==null)throw new Exception($"Missing {expected} geometry for {name}");
            var owners=new int[w*h];
            int covered=0;
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
                if(mesh.Hit(x,y,out _,out _))
                {
                    owners[(y+item.Y)*w+x+item.X]=1;
                    covered++;
                }
            var scene=new Scene(new Frame(w,h,new byte[w*h*3],owners,sprites,Array.Empty<Vector2>()));
            var camera=new Survey(w,h,new Orbit(0,45),false,new uint[w*h],null,
                OrbitLens.FromGame(w,h,Vector2.Zero,new Vector3(w/2,h/2,0)));
            camera.Draw(scene);
            int aligned=0,shadow=0;
            for(int i=0;i<w*h;i++)
            {
                int x=i%w,y=i/w;
                if(owners[i]==1 && camera.SurfaceAt(x,y) is { } p &&
                    Vector3.Distance(scene.Pick(x,y).Point,p)<.01f)aligned++;
                if(scene.BlockerOwner[i]!=1)continue;
                if(x<item.X || x>=item.X+width || y<38-mesh.RearDepth || y>=38+mesh.ForwardDepth)
                    throw new Exception($"Shadow outside {name} footprint");
                if(scene.Blockers[i]>0)shadow++;
            }
            if(aligned!=covered || shadow==0)Console.WriteLine($"{name} matched {aligned} of {covered} with {shadow} shadow pixels");
            check(covered>0 && aligned==covered && shadow>0,
                $"{name} selects {design}, aligns with 45-degree picking and casts a bounded shadow");
        }
    }

    static void StorageProfiles(Action<bool,string> check)
    {
        check(NativeStorage.SolidColor(0xfd13223fu) && !NativeStorage.SolidColor(0xd120112bu),
            "near-opaque Junimo boards retain their depth while chest contact tint stays flat");
        var closed=Builder.Make(Design.StoneChest,16,32,11);
        var open=Builder.Make(Design.StoneChest,16,32,11,turn:2);
        check(closed.BlocksColumn(8,6,10,11) && !open.BlocksColumn(8,6,10,11) &&
            open.BlocksColumn(8,6,0,2) && open.Center.Z+open.Radius.Z>closed.Center.Z+closed.Radius.Z,
            "an open stone chest raises its lid above a real cavity while the foot stays on the ground");
        var fridge=Builder.Make(Design.MiniFridge,16,32,12,turn:1);
        check(fridge.ForwardDepth>0 && fridge.WorldFaces.Any(f=>f.A.Y>1 && f.A.Z<10) &&
            fridge.WorldFaces.Where(f=>f.A.Z>=15).All(f=>f.A.Y<=0) &&
            fridge.WorldFaces.Any(f=>f.A.Z>=14 && f.A.Y>1) &&
            fridge.Hit(7,14,out var freezer,out var freezerFace) && freezer>17 && freezerFace.Y>.99f &&
            NativeStorage.Opening(Design.MiniFridge,217,217)==0 &&
            NativeStorage.Opening(Design.MiniFridge,217,218)==1,
            "only the mini fridge's lower door opens forward, with the upper cabinet fixed");
    }

    static void WorkshopProfiles(Action<bool,string> check)
    {
        var coffee=Builder.Make(Design.CoffeeMaker,16,28,10);
        int spoutRow=coffee.RearDepth-4;
        check(!coffee.BlocksColumn(8,spoutRow,7.75f,9.25f) && coffee.BlocksColumn(8,spoutRow,11.75f,12.25f) &&
              coffee.BlocksColumn(2,spoutRow,7.75f,9.25f) && coffee.BlocksColumn(8,spoutRow,14.75f,16.75f),
            "the coffee maker has clearance under its solid spout, housing and side support");

        var crystal=Builder.Make(Design.Crystalarium,16,26,10);
        check(crystal.WorldFaces.Any(f=>!f.CastsShadow) && !crystal.BlocksColumn(8,crystal.RearDepth-2,6.75f,8.75f) &&
              crystal.BlocksColumn(8,crystal.RearDepth-5,6.75f,8.75f) &&
              crystal.BlocksColumn(8,crystal.RearDepth-9,6.75f,8.75f),
            "the crystalarium pane passes light into the chamber and the crystal and rear case cast shadows");

        var tray=Builder.Make(Design.MushroomTray,16,22,13);
        check(!tray.BlocksColumn(8,8,5.55f,6.55f) && tray.BlocksColumn(8,8,3.75f,4.05f) &&
              tray.BlocksColumn(1,8,5.55f,6.55f),
            "the mushroom tray soil is recessed below the physical rim");
    }

    static void NativeUtilityProfiles(Action<bool,string> check)
    {
        var kiln=Builder.Make(Design.Kiln,16,32,10);
        var firing=Builder.Make(Design.FiringKiln,16,32,10);
        check(Designs.Craft(114,"Charcoal Kiln")==Design.Kiln &&
              Designs.Craft(115,"Charcoal Kiln")==Design.FiringKiln &&
              NativeUtilityFixtures.KilnFrame(8,32,448)==Design.Kiln &&
              NativeUtilityFixtures.KilnFrame(8,48,448)==Design.FiringKiln &&
              NativeUtilityFixtures.KilnFrame(8,64,448)==Design.None &&
              !kiln.BlocksColumn(8,8,6.75f,7.25f) && firing.BlocksColumn(8,8,6.75f,7.25f) &&
              kiln.BlocksColumn(8,0,6.75f,7.25f) && firing.BlocksColumn(8,0,6.75f,7.25f),
            "the native charcoal kiln closes its front without removing the back of the chamber");

        var incubator=Builder.Make(Design.Incubator,16,32,13);
        check(Designs.Craft(101)==Design.Incubator && Designs.Craft(102)==Design.Incubator &&
              !incubator.BlocksColumn(7,6,17.65f,19.55f) && incubator.BlocksColumn(7,6,16.5f,17.25f) &&
              incubator.BlocksColumn(12,6,17.65f,19.55f) && incubator.Hit(7,0,out _,out _) &&
              incubator.Hit(7,11,out float lip,out _) && lip>19,
            "both native egg poses use a recessed bed and a raised incubator rim");

        var computer=Builder.Make(Design.FarmComputer,16,32,10);
        check(!computer.BlocksColumn(8,5,2,4) && computer.BlocksColumn(8,5,5,6) &&
              computer.BlocksColumn(2,1,2,4),
            "the computer desk casts its own shadow and admits light between its feet");

        var anvil=Builder.Make(Design.Anvil,16,32,10);
        check(!anvil.BlocksColumn(3,5,6,8) && anvil.BlocksColumn(3,5,11.1f,12.3f) &&
              anvil.BlocksColumn(8,5,6,8),
            "the anvil horn overhangs a solid narrow pedestal");
    }

    static void CurioProfiles(Action<bool,string> check)
    {
        var slime=Builder.Make(Design.SlimeBall,16,32,10);
        check(slime.WorldFaces.Any(f=>!f.CastsShadow && f.A.Z>17) &&
              slime.WorldFaces.Where(f=>f.CastsShadow).Max(f=>Math.Max(f.A.Z,Math.Max(f.B.Z,f.C.Z)))<11 &&
              slime.BlocksColumn(8,5,4,6),
            "the slime ball's detached drops keep their silhouette without extending the dome shadow");

        var portal=Builder.Make(Design.PortalFigure,16,32,10);
        check(portal.WorldFaces.Any(f=>!f.CastsShadow && Math.Abs(f.A.Z-16)<.001f) &&
              !portal.BlocksColumn(8,5,14,17) && portal.BlocksColumn(8,5,2,3),
            "light passes through the center of the portal and stops at the solid stand");

        var green=Builder.Make(Design.GreenFigure,16,32,10);
        check(!green.BlocksColumn(10,4,4,7) && green.BlocksColumn(7,4,4,7) &&
              green.BlocksColumn(12,4,4,7) &&
              new[]{29,56,155,161,162,175}.All(slot=>Builder.MeasuredCraftable(Designs.Craft(slot))),
            "the rare figures keep separate supports and all six native curio frames use authored profiles");
    }

    static void CapsuleAndShippingProfiles(Action<bool,string> check)
    {
        var bin=Builder.Make(Design.MiniShippingBin,16,32,12);
        var open=Builder.Make(Design.MiniShippingBin,16,32,12,turn:3);
        int mouth=bin.RearDepth-6;
        check(NativeStorage.Opening(Design.MiniShippingBin,249,252)==3 &&
              bin.BlocksColumn(8,mouth,9.5f,10.5f) && !open.BlocksColumn(8,mouth,9.5f,10.5f) &&
              open.BlocksColumn(8,mouth,.8f,1.65f),
            "the mini shipping bin opens its own hinged lid and keeps the cavity floor");

        var sealedTube=Builder.Make(Design.StrangeCapsule,16,32,11);
        var fractured=Builder.Make(Design.BrokenCapsule,16,32,11);
        bool CoversFracture(Structure mesh)=>mesh.WorldFaces.Any(f=>!f.CastsShadow && f.Normal.Y>.45f &&
            MathF.Max(f.A.Y,MathF.Max(f.B.Y,f.C.Y))>-2.15f &&
            MathF.Min(f.A.X,MathF.Min(f.B.X,f.C.X))<8.1f && MathF.Max(f.A.X,MathF.Max(f.B.X,f.C.X))>7.9f &&
            MathF.Min(f.A.Z,MathF.Min(f.B.Z,f.C.Z))<8 && MathF.Max(f.A.Z,MathF.Max(f.B.Z,f.C.Z))>8);
        check(CoversFracture(sealedTube) && !CoversFracture(fractured) &&
              sealedTube.WorldFaces.Where(f=>f.CastsShadow).SequenceEqual(fractured.WorldFaces.Where(f=>f.CastsShadow)),
            "breaking the capsule opens its transparent front and retains the same cast shadows from the base and rim");
        check(CapsuleArt.Solid(0x78444444u) && !CapsuleArt.Solid(0xab281218u) &&
              CapsuleArt.Frame(96)==Design.StrangeCapsule && CapsuleArt.Frame(98)==Design.BrokenCapsule,
            "the pale fracture is visible while the painted floor shadow stays out of the capsule");
    }

    static void YardSculptureProfiles(Action<bool,string> check)
    {
        var bonfire=Builder.Make(Design.Bonfire,16,32,12);
        check(Builder.MeasuredCraftable(Designs.Craft(74,"Bonfire")) &&
              !bonfire.BlocksColumn(8,5,6,8) && bonfire.BlocksColumn(8,5,.1f,1.0f) &&
              bonfire.WorldFaces.Any(f=>f.A.Z>15),
            "the bonfire's peaked logs leave an open cavity above the seated ember bed");

        var flamingo=Builder.Make(Design.YardFlamingo,16,27,8);
        int Cells(Structure mesh,float low,float high)=>Enumerable.Range(0,mesh.Width*mesh.Depth).Count(i=>
            mesh.BlocksColumn(i%mesh.Width,i/mesh.Width,low,high));
        check(Cells(flamingo,4,6) is >0 and <9 && Cells(flamingo,12,14)>Cells(flamingo,4,6)*3,
            "the flamingo uses a single narrow upright beneath the rounded bird");

        var trophy=Builder.Make(Design.StardewTrophy,16,29,11);
        int handle=trophy.RearDepth-6;
        check(!trophy.BlocksColumn(2,handle,17.0f,17.8f) &&
              trophy.BlocksColumn(2,handle,16.0f,16.4f) && trophy.BlocksColumn(2,handle,18.55f,19.0f),
            "a side ray can pass through the center of the trophy handle");

        // The lowest paint can meet a measured solid at exactly Z=0.
        // Keep its shallow fitted depth so it is picked over the ground.
        var flat=new Structure(new[]{new Facet(new(0,-1,0),new(1,-1,0),new(1,0,0),Vector3.UnitZ),
            new Facet(new(0,-1,0),new(1,0,0),new(0,0,0),Vector3.UnitZ)},1,1,1);
        var fitted=SpriteSkin.Shape(flat,new byte[]{1},false,preserveSolid:true,minimumHeight:.125f,measuredContacts:true);
        check(fitted.Hit(0,0,out float depth,out _) && depth>0 && fitted.WorldFaces.All(f=>f.A.Z==0),
            "a painted plinth touching the floor keeps its contact while physical geometry remains grounded");
    }

    static void SeasonalPlanters(Action<bool,string> check)
    {
        check(new[]{Design.SpringFlowerBarrel,Design.SummerDecorPot,Design.FallSunflowerPot,Design.WinterSnowFigure}
              .SequenceEqual(Enumerable.Range(48,4).Select(slot=>Designs.Craft(slot,"Seasonal Decor"))) &&
              Enumerable.Range(48,4).All(slot=>Builder.OpaqueCraftable(Designs.Craft(slot))),
            "all four original seasonal decoration frames retain their individual shape and floor shadow mask");
        check(Enumerable.Range(0,8).Concat(Enumerable.Range(184,24)).All(i=>PlanterArt.Model(Designs.Craft(i))) &&
              PlanterArt.Frame(183)==Design.None && PlanterArt.Frame(208)==Design.None,
            "all 32 stock house and seasonal planter frames select their own supported plant profile");

        var empty=Builder.Make(Design.BoxedEmpty,16,32,13);
        var cactus=Builder.Make(Design.BoxedCactusBloom,16,32,13);
        check(empty.WorldFaces.SequenceEqual(cactus.WorldFaces.Take(empty.WorldFaces.Length)) &&
              cactus.Center.Z+cactus.Radius.Z>empty.Center.Z+empty.Radius.Z+12,
            "summer cactus flowers and the winter empty planter keep the same vessel and soil");

        var pot=Builder.Make(Design.SeasonEmptyPot,16,32,10);
        var fern=Builder.Make(Design.SeasonFern,16,32,10);
        check(pot.WorldFaces.SequenceEqual(fern.WorldFaces.Take(pot.WorldFaces.Length)) &&
              !pot.BlocksColumn(8,5,6.5f,7.15f) && pot.BlocksColumn(3,5,6.5f,7.15f),
            "the fern and dormant pot share a hollow rim with recessed soil and stable depth");
    }

    static void DisplayFixtures(Action<bool,string> check)
    {
        var camera=Builder.Make(Design.TripodCamera,16,28,12);
        int center=camera.RearDepth-6,front=camera.RearDepth-2;
        check(!camera.BlocksColumn(8,center,2.1f,5.1f) && camera.BlocksColumn(8,center,15.25f,17f) &&
              camera.BlocksColumn(1,front,.15f,.55f),
            "the camera stands on individual tripod feet and passes light below its body");

        var head=Builder.Make(Design.SlothHead,16,32,11);
        var ribs=Builder.Make(Design.SlothRibs,16,32,11);
        var tail=Builder.Make(Design.SlothTail,16,32,11);
        bool Has(Structure mesh,Vector3 p)=>mesh.WorldFaces.Any(f=>
            Vector3.Distance(f.A,p)<.01f || Vector3.Distance(f.B,p)<.01f || Vector3.Distance(f.C,p)<.01f);
        check(Has(head,new(16,-6.85f,21.1f)) && Has(ribs,new(0,-6.85f,21.1f)) &&
              Has(ribs,new(16,-6.85f,18.5f)) && Has(tail,new(0,-6.85f,18.5f)),
            "both sloth skeleton joins share the neighboring display's physical spine endpoint");
    }

    static void SmallOrnamentProfiles(Action<bool,string> check)
    {
        var spears=Builder.Make(Design.DecorativeSpears,16,31,9);
        int shaft=spears.RearDepth-5;
        check(Designs.Craft(76)==Design.DecorativeSpears &&
              spears.BlocksColumn(4,shaft,4.35f,8.4f) && spears.BlocksColumn(12,shaft,4.35f,8.4f) &&
              !spears.BlocksColumn(8,shaft,4.35f,8.4f),
            "the two decorative spears cast independent shadows with an open space between them");
        var bear=Builder.Make(Design.TeddyTimer,16,32,9);
        check(!bear.BlocksColumn(8,bear.RearDepth-4,9.1f,11.15f) &&
              bear.BlocksColumn(8,bear.RearDepth-8,9.1f,11.15f) &&
              bear.BlocksColumn(8,bear.RearDepth-5,6.0f,6.8f),
            "the bear timer has a recessed cabinet and a separate pendulum bob");
        var pedestal=Builder.Make(Design.Pedestal,16,32,11);
        check(pedestal.WorldFaces.Any(f=>f.Normal.Z>.995f && f.A.Z==f.B.Z && f.B.Z==f.C.Z &&
              Math.Abs(f.A.Z-13.83f)<.001f),
            "the decorative pedestal has a level inset seat inside its round rim");
    }

    static void CollectorProfiles(Action<bool,string> check)
    {
        const int w=64,h=72,left=20,foot=54;
        var vessel=new Sprite(Kind.Prop,left,foot-25,11,25,foot,Design:Design.FarmTapper);
        var gray=new Sprite(Kind.Tree,left-1,foot-32,13,32,foot);
        var bark=new Cutout(left+5,foot,16,32){ProxyOwner=1};
        for(int y=foot-32;y<foot;y++)
        for(int x=left+2;x<left+9;x++)bark.Paint(x,y,0xff59412f);
        var owners=new int[w*h];
        owners[(foot-15)*w+left+5]=2;
        var paint=new WorldGeometry();
        paint.TreeMounts[2]=(bark.AnchorX,bark.AnchorY);
        var frame=new Frame(w,h,new byte[3*w*h],owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),gray,vessel},Array.Empty<Vector2>(),new[]{bark});
        var grounded=new Scene(frame);
        var mounted=new Scene(frame with {World=paint});
        var atGround=grounded.Pick(left+5,foot-15);
        var onTrunk=mounted.Pick(left+5,foot-15);
        check(onTrunk.Point.Z>atGround.Point.Z && Vector2.Distance(atGround.Screen,onTrunk.Screen)<.001f &&
              Math.Abs((onTrunk.Point.Y-atGround.Point.Y)-(onTrunk.Point.Z-atGround.Point.Z))<.001f &&
              mounted.Proxies[2].Art.Level>0,
            "a tree-mounted tapper rises into the bark and picks at the same painted pixel");

        var bare=Builder.Make(Design.MushroomLog,16,22,12);
        var ripe=Builder.Make(Design.RipeMushroomLog,16,29,12);
        check(bare.WorldFaces.Length<ripe.WorldFaces.Length &&
            bare.WorldFaces.Any(f=>f.Normal.Z==1 && f.A.Z>9 && f.A.Z==f.B.Z && f.B.Z==f.C.Z) &&
            bare.WorldFaces.Any(f=>f.A.Z==0 && f.B.Z==0 && f.C.Z==0),
            "the mushroom log keeps grounded roots and a flat cut, and ripe caps add separate solid surfaces");
    }

    static void HardwareProfiles(Action<bool,string> check)
    {
        var bin=Builder.Make(Design.AutoGrabber,16,31,11);
        check(!bin.BlocksColumn(8,5,21,23) && bin.BlocksColumn(8,5,8,12) &&
            bin.BlocksColumn(8,1,5,6),
            "the grabber has an open upper throat with a solid bin and separate chute sill");
        var hands=new uint[16*32];
        for(int y=5;y<26;y++)
        for(int x=6;x<9;x++)hands[y*16+x]=0xff2090d0u;
        var vertical=PetterMotion.Fit(hands,0)!;
        var horizontal=PetterMotion.Fit(hands,PetterMotion.Phases/4)!;
        var up=vertical.Place(32,42);
        var across=horizontal.Place(32,42);
        check(up.Covers(40,38) && across.Covers(40,38) &&
              up.Top>across.Top && !up.Covers(46,38) && across.Covers(46,38) &&
              vertical.At(up).Mesh!.WorldFaces.Min(f=>f.A.Z)<horizontal.At(across).Mesh!.WorldFaces.Min(f=>f.A.Z),
            "both brushes turn around the same fitted axle and their shadow geometry rotates with their paint");
    }

    static void PlacardProfiles(Action<bool,string> check)
    {
        check(StandingSign.DisplayPlacement(2.25f,-8,12,12,false) &&
            StandingSign.DisplayPlacement(2.25f,-7.25f,12,12,false) &&
            StandingSign.DisplayPlacement(5,-8,6,12,true) &&
            !StandingSign.DisplayPlacement(3.25f,-8,12,12,false) &&
            !StandingSign.DisplayPlacement(5,-8,12,12,true),
            "a sign accepts only its native item and offset paint rectangles");
        var plate=new Cutout(16,42,16,30);
        var paint=new Cutout(16,42,16,30);
        const uint wood=0xff4979a1,emboss=0xff143fef;
        for(int y=12;y<42;y++)
        for(int x=8;x<24;x++)
        {
            plate.Paint(x,y,wood);
            paint.Paint(x,y,emboss);
        }
        var uv=new MachinePaint.FaceDecal(paint,8,42);
        var surface=MachinePaint.From(plate,Design.Sign,decal:uv);
        var point=new Vector3(6.5f,-1.2f,19);
        check(surface.Sample(point,Vector3.UnitY,out _)==emboss &&
            surface.Sample(point,-Vector3.UnitY,out _)==wood &&
            surface.Sample(point,Vector3.UnitX,out _)==wood &&
            StandingSign.FootPaint(30,0x8f11001e) && !StandingSign.FootPaint(29,wood),
            "the painted item belongs to the sign front while the post shadow stays flat");
    }

    static void CheckOverhangs(Action<bool,string> check)
    {
        const int width=40,height=64,front=38;
        var floor=new Sprite(Kind.Ground,0,0,width,height);
        var sign=new Sprite(Kind.Prop,12,front-31,16,31,front,0,Design.Sign);
        var brazier=new Sprite(Kind.Prop,12,front-24,16,24,front,0,Design.TripodBrazier);
        Scene With(params Sprite[] items)=>new(new Frame(width,height,new byte[3*width*height],
            new int[width*height],new[]{floor}.Concat(items).ToArray(),Array.Empty<Vector2>()));
        var signScene=With(sign);
        int left=(front-2)*width+14,post=(front-2)*width+19;
        check(!signScene.Blocks(left,2,-1) && signScene.Blocks(left,14,-1) &&
            signScene.Blocks(post,2,-1),"shadow rays pass below a sign board and stop at its wooden post");

        var sky=new Sky(Vector3.UnitZ,Vector3.Zero,Vector3.Zero,Vector3.Zero,0);
        var rays=new OrbitLight(signScene,sky,Vector3.Zero);
        check(!rays.Blocked(new Vector3(8.5f,front-1.5f,2),new Vector3(7,0,0),-1) &&
            rays.Blocked(new Vector3(8.5f,front-1.5f,14),new Vector3(7,0,0),-1),
            "rotated lighting reaches the ground behind the lower edge of the board");

        var onShelf=With(sign with{Level=12});
        int elevated=(front+10)*width+14;
        check(!onShelf.Blocks(elevated,14,-1) && onShelf.Blocks(elevated,26,-1),
            "the gap below a raised sign moves with the terrain support");
        var stump=new Sprite(Kind.Prop,14,front-9,4,8,front-1,0,Design.Box);
        check(With(sign,stump).Blocks(left,2,-1) && With(stump,sign).Blocks(left,2,-1),
            "a separate prop under a board blocks light independently of draw order");

        var cup=With(brazier);
        int gap=(front-4)*width+20;
        check(cup.Blockers[gap]>10 && !cup.Blocks(gap,2,-1) && cup.Blocks(gap,11,-1),
            "the brazier bowl casts above the open space between the legs");

        foreach(var (design,rows) in new[]{(Design.QualitySprinkler,14),(Design.IridiumSprinkler,15)})
        {
            var mesh=Builder.Make(design,16,rows,11);
            check(mesh.Column(1,7)>5 && mesh.Column(14,7)>5 &&
                mesh.Column(8,11)>5 && mesh.Column(8,4)>5 &&
                mesh.Column(1,4)==0 && mesh.Column(14,10)==0 &&
                mesh.WorldFaces.All(f=>Math.Min(f.A.Z,Math.Min(f.B.Z,f.C.Z))>=2) &&
                !mesh.BlocksColumn(8,11,0,1.99f),
                $"{design} has four short nozzles in a cross with open diagonal corners");
        }
        var sprinkler=Builder.Make(Design.Sprinkler,14,13,6);
        check(sprinkler.Column(7,3)==6 && sprinkler.BlocksColumn(7,3,.5f,1) &&
            sprinkler.BlocksColumn(0,3,5.25f,5.4f) && sprinkler.BlocksColumn(13,3,5.25f,5.4f) &&
            sprinkler.BlocksColumn(7,0,5.5f,6) && sprinkler.BlocksColumn(7,5,5.5f,6) &&
            !sprinkler.BlocksColumn(0,3,1,2) && sprinkler.Column(0,0)==0,
            "the basic sprinkler nozzles form a suspended cross centered on the narrow post");
        var torch=Builder.Make(Design.Torch,3,5,3);
        check(torch.Hit(1,4,out _,out _) && torch.Hit(0,1,out _,out _) &&
            !torch.Hit(0,4,out _,out _) && !torch.Hit(1,0,out _,out _) &&
            Lighting.TorchEnergy(0)<2.5f && Lighting.TorchEnergy(80*80)>0 &&
            Lighting.TorchEnergy(Lighting.TorchReach*Lighting.TorchReach)==0,
            "the torch cup sits over its stem and the light peaks lower while reaching farther");
        var scarecrow=With(new Sprite(Kind.Prop,12,front-31,16,31,front,0,Design.FarmScarecrow));
        check(!scarecrow.Blocks((front-2)*width+15,2,-1) &&
            scarecrow.Blocks((front-2)*width+15,11,-1) &&
            scarecrow.Blocks((front-2)*width+19,2,-1),
            "the scarecrow casts a narrow peg shadow below its overhanging sleeve");
        var keg=Builder.Make(Design.Keg,16,29,12);
        check(keg.Faces.Any(face=>face.Normal.Y>.999f && face.A.Z>6 && face.B.Z>6 && face.C.Z>6) &&
            keg.Faces.Any(face=>face.Normal.Z>.4f && Math.Abs(face.Normal.Y)<.001f),
            "a keg has a forward-facing barrel end and a curved horizontal body");

        var bigChest=Builder.Make(Design.BigChest,16,26,12);
        check(Designs.Craft(-1,chest:true,itemId:"(BC)BigChest")==Design.BigChest &&
            Designs.Craft(-1,chest:true,itemId:"(BC)BigStoneChest")==Design.BigStoneChest &&
            bigChest.Column(8,5)>bigChest.Column(8,1) &&
            bigChest.Column(8,5)-bigChest.Column(8,1)<2 &&
            !bigChest.Hit(3,0,out _,out _) && bigChest.Hit(4,0,out _,out _) &&
            !bigChest.Hit(0,2,out _,out _) && bigChest.Hit(1,2,out _,out _) &&
            !bigChest.Hit(0,25,out _,out _) && bigChest.Hit(1,25,out _,out _),
            "the Big Chest has a shallow lid arch and inset rear corners in the shadow mesh");
        DynamicMachine(check);
        MovingChest(check);
    }


    static void MovingChest(Action<bool,string> check)
    {
        const int w=80,h=72,rise=8;
        var pixels=new uint[512];
        for(int y=10;y<32;y++)
        for(int x=1;x<15;x++)
            if(y>12 || x is >2 and <13)pixels[y*16+x]=0xff384451;
        var shape=PlacedShape.Fit(Kind.Chest,Design.Chest,0,0,16,32,false,pixels)!;
        var ground=shape.Place(24,20);
        int center=16*25+8;
        pixels[center]=0xffcc44aa;
        var dyed=shape.Repaint(pixels,16,32)!;
        var colored=dyed.Place(24,20);
        check(ReferenceEquals(shape.At(ground).Mesh,dyed.At(colored).Mesh) &&
            colored.Pixel(32,45)==pixels[center] && ground.Pixel(32,45)==0xff384451,
            "changing a chest dye keeps the mesh and leaves existing color snapshots intact");
        var back=new Vector3(.5f,-10,14);
        check(shape.MachineTexture?.Sample(back,-Vector3.UnitY,out _)==0xff384451 &&
              dyed.MachineTexture?.Sample(back,-Vector3.UnitY,out _)==0xff384451,
            "a chest lid outside the source silhouette carries its own paint through a dye change");
        pixels[center]=0;
        check(shape.Repaint(pixels,16,32)==null,"a new hole in the lid requires a new solid");
        pixels[center]=0xffcc44aa;
        pixels[0]=0xffff00ff;
        check(shape.Repaint(pixels,16,32)==null,"a raised lid outside the old silhouette invalidates the mesh");
        var lifted=shape.Place(24,20-rise,ground,rise);
        var landed=shape.Place(24,20-rise,lifted);
        check(lifted.Y==ground.Y-rise && lifted.AnchorY==ground.Y && landed.Y==lifted.Y &&
            landed.AnchorY==landed.Y && lifted.AnchorY!=landed.AnchorY && shape.Place(24,20-rise,lifted,rise)==lifted,
            "an airborne chest and a settled one may project onto the same row without sharing an anchor");
        check(Math.Abs(lifted.LocalHeight(32,37)-ground.LocalHeight(32,37+rise)-rise)<.001f &&
            lifted.Pixel(32,37)==ground.Pixel(32,37+rise) && ground.AnchorY==ground.Y,
            "the projected lid keeps its ink while moving above a stable footprint");
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()));
        var camera=new Survey(w,h,new Orbit(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new Vector3(w/2,h/2,0)));
        camera.Draw(scene,new[]{lifted});
        check(camera.SurfaceAt(32,37) is { } p && Math.Abs(p.Z-lifted.LocalHeight(32,37))<.01f,
            "a hopping chest keeps the same height in the inspector and live view");
        var sky=new Sky(Vector3.UnitZ,Vector3.Zero,Vector3.Zero,Vector3.Zero,0);
        var light=new OrbitLight(scene,sky,Vector3.Zero,new[]{lifted});
        var ray=new Vector3(32,0,0);
        var origin=new Vector3(16,ground.Y-shape.Depth/2f,3);
        check(!light.Blocked(origin,ray,-1) && light.Blocked(origin+Vector3.UnitZ*rise,ray,-1),
            "orbit rays pass below a moving chest but stop inside the lifted box");
        var mask=new float[w*h];
        ground.Project(mask,w,h,-10000,ground.Y,10000,20000,0);
        int start=Array.FindIndex(mask,v=>v>0);
        Array.Clear(mask);
        lifted.Project(mask,w,h,-10000,lifted.AnchorY,10000,20000,0);
        check(start>0 && Array.FindIndex(mask,v=>v>0)==start+rise,
            "directional shadows start at the projected height of the airborne chest");
    }

    static void ReviewedMachineSurfaces(Action<bool,string> check)
    {
        static Structure Model(Design design,int width,int height,int depth)=>Builder.Make(design,width,height,depth);
        static bool Front(Structure mesh,int x,int y,float depth)=>
            mesh.Hit(x,y,out var z,out var normal) && normal.Y>.999f &&
            Math.Abs(mesh.Height-y-.5f-z-depth)<.01f;

        var furnace=Model(Design.StandardFurnace,14,28,12);
        check(furnace.Column(7,5)>furnace.Column(2,5)+1.5f &&
              Math.Abs(furnace.Column(7,4)-furnace.Column(7,8))<.01f &&
              furnace.WorldFaces.Any(f=>f.Normal.X>.25f && f.Normal.Z>.25f),
            "the furnace has a transverse arch with an even ridge along its depth");

        var jar=Model(Design.PreservesJar,16,26,15);
        var cask=Model(Design.Cask,16,28,13);
        check(Math.Abs(jar.Column(4,7)-12.5f)<.01f && jar.Column(7,6)>13 &&
              cask.Column(7,5)>cask.Column(3,5)+.65f &&
              jar.WorldFaces.Any(f=>f.A.Z>13 && f.Normal.X>.25f) &&
              cask.Hit(7,4,out _,out var pullNormal) && pullNormal.Y>.1f && Math.Abs(pullNormal.Z)>.1f,
            "the jar and cask keep flat lids with raised handles that cast their own shadows");

        var keg=Model(Design.Keg,16,29,12);
        check(Front(keg,5,14,.6f) && Front(keg,10,14,.6f) && Front(keg,8,16,.6f) &&
              keg.Hit(8,12,out _,out var nearHoop) && nearHoop.Z>.15f &&
              keg.Hit(8,11,out _,out var farHoop) && farHoop.Z>.15f,
            "the keg has a flat wooden face below two shaded rows of the curved hoop");

        var mayo=Model(Design.MayonnaiseMachine,14,26,11);
        var cheese=Model(Design.CheesePress,14,29,10);
        check(mayo.Column(6,6)>15 && mayo.Column(1,6)<14.1f &&
              cheese.Column(7,5)>22 && cheese.Column(4,5)>17 && cheese.Column(1,5)<14,
            "the mayo machine has two cylinders and the cheese press has a base, drum and thin spindle");

        var hive=Model(Design.Hive,16,31,10);
        var tapper=Model(Design.FarmTapper,11,25,7);
        check(Front(hive,7,12,.25f) && hive.Hit(6,5,out _,out var roof) && roof.Z>.5f &&
              tapper.Column(5,3)>17 && tapper.Underside(1,3)>0.5f &&
              tapper.Column(1,0)==0 && tapper.Column(1,6)==0 &&
              tapper.Column(5,3)>tapper.Column(5,4) &&
              tapper.WorldFaces.Any(f=>Math.Abs(f.A.Z-11.4f)<.01f && f.Normal.Z>.98f),
            "the tapper has a shallow open bucket under its hood and the hive keeps its vertical gable");

        var seed=Model(Design.SeedMaker,14,24,8);
        var oil=Model(Design.OilMaker,14,23,8);
        check(seed.Column(7,4)<15 && seed.Column(4,4)>16 &&
              Math.Abs(seed.Column(3,6)-12.55f)<.01f && seed.Column(1,1)==0 &&
              oil.BlocksColumn(4,4,16,16) && oil.BlocksColumn(9,4,16,16) &&
              !oil.BlocksColumn(7,4,16,16) && oil.BlocksColumn(7,4,18,18),
            "the seed cylinder has a recessed opening and the oil pipes have a real gap below the crosspiece");

        var recycling=Model(Design.RecyclingMachine,14,24,8);
        var dehydrator=Model(Design.Dehydrator,16,29,10);
        var smoker=Model(Design.Smoker,15,32,12);
        check(Front(recycling,6,14,.5f) && recycling.WorldFaces.Any(f=>f.Normal.X>.2f && f.Normal.Y>.2f),
            "the recycling machine has rounded corners around its flat front");
        check(Front(dehydrator,7,17,.55f) && Front(dehydrator,7,9,.6f) &&
              dehydrator.Column(3,5)>dehydrator.Column(7,5)+1 &&
              Front(smoker,7,19,0) && Front(smoker,7,10,.23f) &&
              Front(smoker,3,19,.35f) && Front(smoker,6,22,0) && !Front(smoker,10,19,0) && smoker.ColumnGap(10,6).Exists,
            "the smoker has a left door, proud latch and divider, and the dehydrator retains its uneven crown");

        var loom=Model(Design.Textile,16,24,8);
        check(loom.BlocksColumn(8,4,12.75f,12.75f) &&
              !loom.BlocksColumn(11,4,9.5f,9.5f) &&
              loom.BlocksColumn(14,4,12.75f,12.75f) &&
              loom.WorldFaces.Any(f=>f.A.Z<5.4f && f.Normal.X>.2f && f.Normal.Y>.2f),
            "the loom has a broad eight-sided foot, a solid wheel and space between spokes");
        check(loom.WorldFaces.Where(f=>Math.Max(f.A.Z,Math.Max(f.B.Z,f.C.Z))<=6.25f &&
                  Math.Min(f.A.Z,Math.Min(f.B.Z,f.C.Z))==0 &&
                  Math.Max(f.A.Z,Math.Max(f.B.Z,f.C.Z))>1).All(f=>f.Normal.Z==0) &&
              loom.Column(3,3)>=6f,
            "the loom foot carries straight vertical walls up to the stand");
        var crabPot=Model(Design.CrabPot,16,15,10);
        check(crabPot.Column(7,5)<crabPot.Column(2,5) && crabPot.Column(0,0)==0 &&
              crabPot.WorldFaces.Any(f=>f.Normal.X>.4f && f.Normal.Y>.2f),
            "the crab pot has an inset opening and a rounded barrel instead of square corners");
        check(Enumerable.Range(710,5).All(i=>CrabBasket.Frame(24,new(i%24*16,i/24*16),new(16,16))) &&
              !CrabBasket.Frame(24,new(715%24*16,715/24*16),new(16,16)) &&
              !CrabBasket.Frame(8,new(710%24*16,710/24*16),new(16,16)) &&
              CrabBasket.Position(new(16,16),new(16.75f,20.5f)) && !CrabBasket.Position(new(16,16),new(16,22)),
            "only native basket frames near a placed crab pot match its bob and shoreline pose");
        var betweenStaves=Enumerable.Range(0,crabPot.Width)
            .Count(x=>Enumerable.Range(0,crabPot.Depth).All(y=>!crabPot.BlocksColumn(x,y,2.5f,2.5f)) &&
                Enumerable.Range(0,crabPot.Depth).Any(y=>crabPot.BlocksColumn(x,y,4.5f,4.5f)));
        check(betweenStaves>=2 && crabPot.SeparateShadowParts &&
              crabPot.Column(8,5)<2f && crabPot.Column(13,5)>5,
            "the crab-pot throat reaches the basket floor and shadows pass between staves");
        const int marshWidth=32;
        var bedTiles=Enumerable.Repeat(new TileInfo(true,WaterZ:-11),4).ToArray();
        var marshOwners=new int[marshWidth*marshWidth];
        const int slat=12*marshWidth+16;
        marshOwners[slat]=1;
        var marsh=new Scene(new Frame(marshWidth,marshWidth,new byte[3*marshOwners.Length],marshOwners,
            new[]{new Sprite(Kind.Water,0,0,marshWidth,marshWidth),new Sprite(Kind.Prop,8,5,16,16,Design:Design.CrabPot)},
            Array.Empty<Vector2>(),Tiles:bedTiles));
        check(marsh.Support(marsh.Proxies[1])==-11 && marsh.Terrain!.Height(slat)==-11 &&
              !marsh.Terrain.WaterPixels.Contains(slat) && marsh.Terrain.WaterPixels.Contains(slat+1),
            "a basket occludes just its water samples while the underlying water remains at its native level");
        var trapInk=new uint[16*16];
        for(int y=2;y<15;y++)for(int x=1;x<15;x++)trapInk[y*16+x]=0xff724934;
        var trap=PlacedShape.Fit(Kind.Prop,Design.CrabPot,0,0,16,16,false,trapInk)!;
        var moved=trap.Place(CrabBasket.ScreenOrigin(8.25f),CrabBasket.ScreenOrigin(7.75f),support:(16,16));
        var initial=trap.Place(8,5,support:(16,13));
        check(moved.Left==8 && moved.Y==24 && moved.Covers(16,15) && !initial.Covers(16,5) &&
              marsh.ActorSupport(moved)==-11 && marsh.ActorSupport(initial)==-11 &&
              trap.At(moved).Mesh!.WorldFaces.SequenceEqual(trap.At(initial).Mesh!.WorldFaces),
            "the moving basket follows the native bob while its shape and seated water height stay stable");

    }

    static void FeedAndCollectionProfiles(Action<bool,string> check)
    {
        var wood=Builder.Make(Design.WoodChipper,16,31,11);
        check(wood.BlocksColumn(2,7,3,3) && wood.BlocksColumn(13,7,3,3) &&
              !wood.BlocksColumn(8,7,3,3) && wood.BlocksColumn(8,7,11,11) &&
              wood.Column(1,4)>wood.Column(8,4)+4,
            "the chipper has open leg space and a feed trough between two sloped cheeks");

        var hopper=Builder.Make(Design.ItemHopper,16,27,11);
        check(!hopper.BlocksColumn(8,10,2,2) && hopper.BlocksColumn(8,6,2,2) &&
              hopper.BlocksColumn(2,10,2,2) && hopper.BlocksColumn(13,10,2,2) &&
              hopper.WorldFaces.Any(face=>face.Normal.Y>.25f && face.Normal.Z>.25f),
            "the item hopper has a recessed outlet and a sloped, solid hood");

        var feed=Builder.Make(Design.FeedHopper,16,32,10);
        check(!feed.BlocksColumn(8,7,10,10) && feed.BlocksColumn(8,7,5,5) &&
              feed.BlocksColumn(1,7,10,10) && feed.BlocksColumn(8,1,10,10),
            "the feed hopper leaves the front bay clear under the chute");

        var mill=Builder.Make(Design.BoneMill,16,29,12);
        var deconstructor=Builder.Make(Design.Deconstructor,16,32,11);
        check(!deconstructor.BlocksColumn(8,8,2,2) && deconstructor.BlocksColumn(3,8,2,2) &&
              mill.BlocksColumn(8,8,2,2) &&
              mill.WorldFaces.Any(face=>face.Normal.Y>.55f && face.Normal.Z>.3f && face.A.Z>18),
            "the mill has a raised tilted inlet and the deconstructor stands on two feet");

        var bait=Builder.Make(Design.BaitMaker,16,28,12);
        var worm=Builder.Make(Design.WormBin,16,26,12);
        check(bait.Column(4,6)>bait.Column(8,6)+.8f && bait.Column(11,6)>bait.Column(8,6)+.8f &&
              worm.Column(3,5)>worm.Column(8,5)+1 &&
              worm.WorldFaces.Any(face=>face.Normal.X>.4f && face.Normal.Y>.4f),
            "the bait maker has two raised fittings and the worm bin an inset lid within curved sides");
    }

    static void HeatAndPressProfiles(Action<bool,string> check)
    {
        var furnace=Builder.Make(Design.HeavyFurnace,14,30,13);
        check(!furnace.BlocksColumn(7,11,11,11) && furnace.BlocksColumn(7,2,11,11) &&
              furnace.BlocksColumn(2,11,11,11) && furnace.BlocksColumn(7,11,5,5) &&
              furnace.BlocksColumn(7,11,15,15),
            "the furnace mouth is open with solid jambs, a floor, an arch and an inside back");

        var forge=Builder.Make(Design.MiniForge,16,28,12);
        check(forge.Column(1,4)>forge.Column(8,4)+.8f && forge.Column(1,3)>forge.Column(1,8)+1 &&
              !forge.BlocksColumn(8,7,.5f,.5f) && forge.BlocksColumn(2,7,.5f,.5f),
            "the forge has a recessed pitched tray above a raised heater between its feet");

        var geodes=Builder.Make(Design.GeodeCrusher,16,28,10);
        check(geodes.BlocksColumn(7,8,9,9) && geodes.BlocksColumn(7,8,12,12) &&
              geodes.BlocksColumn(7,8,14,14) && geodes.BlocksColumn(7,2,9,9) &&
              geodes.Column(7,5)<geodes.Column(1,5)-3 && !geodes.BlocksColumn(7,8,2,2),
            "the crusher has a continuous painted front and a square funnel rising from its throat above the foot gap");

        var press=Builder.Make(Design.SlimePress,16,31,12);
        check(press.BlocksColumn(8,7,11,11) && !press.BlocksColumn(5,9,11,11) &&
              press.BlocksColumn(2,7,13,13) && press.WorldFaces.Any(f=>f.A.Z>=22 && f.Normal.Z>.4f),
            "the slime press has a central stem, side fittings and a raised funnel");

        var slime=Builder.Make(Design.SlimeIncubator,16,32,12);
        var egg=Builder.Make(Design.OstrichIncubator,16,32,13);
        check(slime.Column(8,6)>22 && egg.Column(8,6)>22 &&
              slime.Column(1,6)<7 && egg.Column(1,6)>slime.Column(1,6)+5 &&
              slime.WorldFaces.Any(f=>f.A.Z>16 && f.Normal.X>.3f && f.Normal.Y>.3f),
            "the glass capsules round around both axes above different supports");

        var paint=new Cutout(7,30,14,30);
        const uint shell=0xff444444, heat=0xff0000cc;
        for(int y=0;y<30;y++)
        for(int x=0;x<14;x++)
            paint.Paint(x,y,x is >=4 and <=9?heat:shell);
        var ink=MachinePaint.From(paint,Design.HeavyFurnace);
        var front=new Vector3(7,0,12);
        check(ink.Sample(front,Vector3.UnitY,out _)==heat &&
              ink.Sample(front with {Y=-12},-Vector3.UnitY,out _)==shell &&
              ink.Sample(front with {Y=-4},Vector3.UnitX,out _)==shell,
            "hot furnace paint stays at the front and does not repeat on the shell");
    }

    static void FireFixtureProfiles(Action<bool,string> check)
    {
        var stone=Builder.Make(Design.StoneFireBowl,14,24,11);
        var gold=Builder.Make(Design.GoldFireBowl,14,24,11);
        check(stone.Column(1,5)>stone.Column(7,5)+1 && gold.Column(1,5)>gold.Column(7,5)+1 &&
              stone.WorldFaces.Any(f=>f.A.Z>5 && f.A.Z<9 && f.Normal.X>.3f && f.Normal.Y>.2f) &&
              gold.WorldFaces.Any(f=>f.A.Z<6 && MathF.Max(f.B.Z,f.C.Z)>6 && f.Normal.X>.68f && f.Normal.Y>.45f),
            "both bowls have hollow rims above rounded stone and cylindrical gold stems");

        var tripod=Builder.Make(Design.TripodBrazier,16,24,10);
        var barrel=Builder.Make(Design.BarrelFireBowl,16,25,12);
        check(!tripod.BlocksColumn(8,7,3,3) && tripod.BlocksColumn(8,5,10.2f,10.2f) &&
              barrel.BlocksColumn(8,7,3,3) && barrel.Column(1,7)>barrel.Column(8,7)+1,
            "light passes under the open wooden tripod but stops at the barrel staves");

        var fire=Builder.Make(Design.Campfire,16,17,12);
        check(fire.Column(7,1)>fire.Column(7,5)+1 &&
              fire.Column(0,0)==0 && fire.Column(15,11)==0 &&
              fire.WorldFaces.Any(f=>f.Normal.X>.3f && f.Normal.Y>.3f && f.Normal.Z>0),
            "the campfire stays low and keeps individual rounded stones around the fuel");
    }

    static void LanternProfiles(Action<bool,string> check)
    {
        foreach(var design in new[]{Design.TimberLantern,Design.IronLantern})
        {
            var lamp=Builder.Make(design,10,31,9);
            check(lamp.WorldFaces.Any(f=>!f.CastsShadow && f.A.Z>16 && MathF.Abs(f.Normal.Y)>.7f) &&
                  !lamp.BlocksColumn(5,4,21,21) && lamp.BlocksColumn(5,4,15,15) &&
                  lamp.BlocksColumn(5,4,24,24) && !lamp.BlocksColumn(0,4,10,10),
                $"{design} keeps glass in the model while casting shadows from only the stand, rim and cap");
        }
    }

    static void SculptureProfiles(Action<bool,string> check)
    {
        var clawed=Builder.Make(Design.ClawedOwl,14,24,10);
        var plinth=Builder.Make(Design.PlinthOwl,15,28,11);
        check(clawed.BlocksColumn(3,9,1,1) && !clawed.BlocksColumn(7,9,1,1) &&
              plinth.BlocksColumn(7,10,1,1) &&
              Designs.Craft(54,"Stone Owl")!=Designs.Craft(95,"Stone Owl"),
            "the two stone owls retain distinct toe geometry and plinths");

        var crystal=Builder.Make(Design.SingingCrystal,16,32,14);
        var obelisk=Builder.Make(Design.MiniObelisk,16,31,12);
        check(crystal.BlocksColumn(8,10,4,4) && crystal.Column(7,7)>crystal.Column(2,7)+2 &&
              crystal.WorldFaces.Any(f=>MathF.Abs(f.Normal.Z)<.25f && f.Normal.X>.3f && f.Normal.Y>.3f) &&
              obelisk.BlocksColumn(7,11,1,1) && !obelisk.BlocksColumn(0,11,1,1),
            "the singing stone is faceted above a plinth and the obelisk has a grounded diamond footprint");

        var dwarf=Builder.Make(Design.DwarfFigure,16,32,12);
        var heart=Builder.Make(Design.HeartEffigy,16,30,12);
        check(!dwarf.BlocksColumn(8,10,18,18) && dwarf.BlocksColumn(8,5,18,18) &&
              dwarf.BlocksColumn(8,10,3,3) && heart.BlocksColumn(8,11,2,2) &&
              heart.WorldFaces.Any(f=>f.A.Y==-.55f && f.Normal.Y>.99f && f.A.Z>7 && f.A.Z<14),
            "the dwarf visor is recessed and the heart stands proud of a grounded figure");
    }

    static void ContainerProfiles(Action<bool,string> check)
    {
        var pot=Builder.Make(Design.GardenPlanter,16,20,12);
        var tub=Builder.Make(Design.EmptyFlowerTub,16,21,12);
        var filled=Builder.Make(Design.FlowerTub,16,30,12);
        check(pot.Column(0,5)>pot.Column(8,5)+.6f && pot.Column(8,5)>7 &&
              tub.Column(8,5)<9 && filled.Center.Z+filled.Radius.Z>20 &&
              Designs.Craft(109,"Tub o' Flowers")==Design.EmptyFlowerTub,
            "soil sits inside the pot rim and a bare tub has no tall flower volume");

        var vase=Builder.Make(Design.ObsidianVase,15,25,10);
        var barrel=Builder.Make(Design.StorageBarrel,16,27,12);
        check(vase.Column(3,5)>vase.Column(7,5)+1 &&
              barrel.Column(2,5)<barrel.Column(7,5)-6 &&
              barrel.BlocksColumn(7,5,1,1) &&
              vase.WorldFaces.Any(f=>f.A.X<1.4f && f.A.Z>7 && f.Normal.Z<-.3f),
            "the vase keeps its hollow and handles while the pipe tank rises above a flat lid");
    }

    static void UtilityProfiles(Action<bool,string> check)
    {
        var panel=Builder.Make(Design.SolarCollector,16,26,12);
        check(panel.Column(8,2)>panel.Column(8,8)+5 &&
              !panel.BlocksColumn(8,7,2,2) && panel.BlocksColumn(2,10,2,2) &&
              panel.WorldFaces.Any(f=>f.Normal.Y>.45f && f.Normal.Z>.3f),
            "a thin sloping solar collector stays open between the physical supports");

        var heater=Builder.Make(Design.PanelHeater,16,25,8);
        check(heater.BlocksColumn(1,3,10,10) && !heater.BlocksColumn(2,3,10,10) &&
              heater.BlocksColumn(2,3,3,3),
            "light passes between the radiator fins above their return pipe");

        var sewing=Builder.Make(Design.SewingStation,16,24,10);
        var bench=Builder.Make(Design.Workbench,16,27,10);
        float arm=sewing.Column(6,5)-.3f;
        check(arm>14 && !sewing.BlocksColumn(6,5,11,11) && sewing.BlocksColumn(6,5,arm,arm) &&
              !bench.BlocksColumn(8,7,1.5f,1.5f) && bench.BlocksColumn(8,7,4,4),
            "the sewing arm and the workbench drawer leave the spaces beneath them open");
    }

    static void MachinePaintOwnership(Action<bool,string> check)
    {
        const uint wood=0xff0000b0,iron=0xffb0b0b0,grass=0xff00c000;
        const int w=64,h=64;
        var terrain=new byte[3*w*h];
        for(int i=0;i<w*h;i++)terrain[i*3+1]=192;
        var ground=new Sprite(Kind.Ground,0,0,w,h);
        var area=new Frame(w,h,terrain,new int[w*h],new[]{ground},Array.Empty<Vector2>());
        var scene=new Scene(area);
        var atlas=new uint[16*32];
        for(int row=5;row<31;row++)
        for(int col=0;col<16;col++)
            if((col+row)%5!=0)
                atlas[row*16+col]=MachinePaint.MetalTexel(Design.PreservesJar,16,col,31-row)?iron:wood;
        var prop=PlacedShape.Machine(Design.PreservesJar,atlas)!;
        var jar=prop.Place(22,12);
        check(prop.HasRelief && Enumerable.Range(0,atlas.Length).Any(i=>{
            int x=jar.Left+i%16,y=jar.Y-31+i/16;
            if(!jar.Covers(x,y))return false;
            var face=jar.LocalNormal(x,y);
            return Vector3.Distance(face,jar.ShadingNormal(x,y,Reconstruction.Game,face))>.01f;
        }),"the placed jar takes relief from its actual moving frame");
        var paint=prop.MachineTexture!;
        check(paint.Sample(new(8,-8.2f,13.3f),Vector3.UnitZ,out bool metal)==iron && metal &&
              paint.Sample(new(8,-8.2f,12.5f),Vector3.UnitZ,out metal)==wood && !metal &&
              paint.Sample(new(-2,-21,4),Vector3.UnitY,out _)==wood,
            "the raised iron handle owns its paint and wood fills only the machine's transparent source gaps");

        var pixels=new uint[w*h];
        foreach(int yaw in new[]{38,88,145})
        {
            var buffers=new OrbitBuffers(pixels.Length);
            var camera=new Survey(w,h,new Orbit(yaw,40),false,pixels,lens:
                OrbitLens.FromGame(w,h,Vector2.Zero,new Vector3(30,37,7)));
            camera.Reuse(buffers);
            var sky=new Sky(Vector3.UnitZ,Vector3.One,Vector3.Zero,Vector3.Zero,0);
            var light=new OrbitLight(scene,sky,new(30,46,26),new[]{jar},Options.Default with {Shadows=false});
            camera.Draw(scene,new[]{jar},light);
            int[] visible=Enumerable.Range(0,pixels.Length).Where(i=>buffers.Owners[i]==ActorRays.Owner(0) &&
                float.IsFinite(camera.Depth[i])).ToArray();
            check(visible.Length>25 && visible.All(i=>pixels[i]!=grass && (pixels[i]&255)>0),
                $"at yaw {yaw} the live machine never samples the bright green ground through a transparent texel");
        }

        int sampleX=jar.Left+7,sampleY=jar.Y-22,i0=sampleY*w+sampleX;
        var props=new[]{ground,prop.At(jar).Art};
        var ownership=new int[w*h];ownership[i0]=1;
        var captured=new WorldGeometry();captured.Paint[1]=jar;captured.StencilOwners.Add(1);
        var still=new Scene(new Frame(w,h,terrain,ownership,props,Array.Empty<Vector2>()){World=captured});
        check(still.Materials[i0].Metal>.8f && still.Materials[i0].Rough<.3f &&
              still.Materials[i0+1].Metal==0,
            "the stationary handle gets metal reflectance without marking neighboring ground");
    }

    static void DynamicMachine(Action<bool,string> check)
    {
        uint[] pixels=new uint[512];
        for(int y=2;y<31;y++)
        for(int x=0;x<16;x++)
        {
            if(y<5 && (x<2 || x>13) || y>=28 && x>=5 && x<11)continue;
            pixels[16*y+x]=0xff113800u+(uint)(y*16+x);
        }
        var body=PlacedShape.Machine(Design.Keg,pixels)!;
        var a=body.Place(16,24);
        var b=body.Place(32,56);
        var current=body.At(a);
        var mesh=current.Mesh!;
        check(ReferenceEquals(mesh,body.At(b).Mesh) && a.Left==16 && a.Y==55 &&
            current.Front==55 && b.Left==32 && b.Y==87 && body.At(b).Front==87,
            "two installed machines share a mesh and retain their own tile and inset at the foot");
        check(Enumerable.Range(0,pixels.Length).All(i=>
        {
            int x=i%16,y=i/16;
            var hit=mesh.Hit(x,y-2,out float z,out _);
            return a.Pixel(16+x,24+y)==pixels[i] && hit==(pixels[i]!=0) &&
                (!hit || a.LocalHeight(16+x,24+y)==z);
        }),"the live processor has exactly the native painted front and clear gaps below it");
        check(mesh.WorldFaces.Length<mesh.Faces.Length &&
            mesh.WorldFaces.Any(f=>f.Normal.Y<-.9f),
            "a fitted keg keeps its separate closed barrel and rear faces during orbit");
        int raised=Enumerable.Range(0,mesh.Width*mesh.Depth).First(i=>mesh.Underside(i%mesh.Width,i/mesh.Width)>1);
        int col=raised%mesh.Width,row=raised/mesh.Width;
        float h=(mesh.Underside(col,row)+mesh.Column(col,row))/2;
        var origin=new Vector3(col+.5f,row+.5f-mesh.Depth,0);
        check(body.Blocks(origin+Vector3.UnitZ*h,new(.1f,0,0)) &&
            !body.Blocks(origin+Vector3.UnitZ*.5f,new(.1f,0,0)),
            "machine shadow rays pass below the suspended barrel and stop inside it");
        pixels[0]=0xff00ff00;
        var active=PlacedShape.Machine(Design.Keg,pixels)!.Place(16,24,a);
        check(ReferenceEquals(body.Place(16,24,a),a) && active.Pixel(16,24)==pixels[0] &&
            !a.Covers(16,24) && !b.Covers(32,56),
            "changing a machine frame leaves the previous frame and other instances immutable");
        check(PlacedShape.Machine(Design.None,pixels)==null &&
            PlacedShape.Machine(Design.Keg,new uint[512])==null &&
            PlacedShape.Machine(Design.Keg,pixels.AsSpan(0,511))==null,
            "empty, incomplete or unsupported machine art retains captured rendering");
    }
}
