using System.Numerics;

namespace StardewPBR;

// Fit a templated solid to the complete painted silhouette.
// In the tilted game camera a different Z on the same view ray does not
// move a texel. Preserve the original seat, armrest and leg openings even
// when the underlying generic model has a broader outline.
internal static class SpriteSkin
{
    internal static void Fit(Frame frame,Proxy[] proxies)
    {
        var cache=new Dictionary<(Structure,string),Structure>();
        HashSet<(int,int)>? boards=null;
        for(int id=0;id<proxies.Length;id++)
        {
            var proxy=proxies[id];
            var sprite=proxy.Art;
            if(sprite.FurnitureFoot.HasValue && frame.World.Paint.GetValueOrDefault(id) is {Prop:not null} body)
            {
                proxies[id]=TabletopPlacement.Frozen(body);
                continue;
            }
            bool stencil=frame.World.StencilOwners.Contains(id) || FarmKitchen.Model(sprite.Design) ||
                sprite.Design is Design.MapCarpenterGarage or Design.MapCarpenter;
            bool machine=Builder.AuthoredCraftablePaint(sprite.Design);
            bool completePaint=machine || Builder.FarmObeliskModel(sprite.Design) || Builder.PetBowlModel(sprite.Design) || sprite.Design is Design.Mill or Design.ShippingBin or Design.Hut;
            bool measured=sprite.Design==Design.FurnitureTubeTV || Builder.MeasuredBuilding(sprite.Design) || Builder.MeasuredCraftable(sprite.Design);
            bool wreck=sprite.Design==Design.MapWreck;
            bool cabin=IslandArt.IsCabin(sprite.Design);
            bool tent=sprite.Design==Design.MapIslandTent;
            bool forge=sprite.Design==Design.MapCalderaForge;
            bool treehouse=sprite.Design==Design.MapIslandTreehouse;
            bool pier=BeachPierArt.Model(sprite.Design);
            bool fishShop=sprite.Design==Design.MapFishShop;
            bool mine=MineLobbyArt.Model(sprite.Design) || DungeonArt.Model(sprite.Design) || sprite.Design==Design.MapMinePortal;
            bool sewer=SewerArt.Model(sprite.Design);
            bool guild=GuildArt.Model(sprite.Design);
            bool field=FieldOfficeArt.Model(sprite.Design);
            bool station=RailStationArt.Model(sprite.Design);
            bool museum=MuseumArt.Model(sprite.Design);
            bool shop=ShopRoomArt.Model(sprite.Design);
            bool stableInterior=AnimalRoomArt.Model(sprite.Design);
            bool workshop=ScienceRoomArt.Model(sprite.Design);
            bool greenhouse=(GlassRoomArt.Model(sprite.Design) || HutchHardware.Model(sprite.Design));
            bool trades=TradesRoomArt.Model(sprite.Design);
            bool maze=MazeArt.Model(sprite.Design);
            bool saloon=SaloonArt.Model(sprite.Design) || ManorRoomArt.Model(sprite.Design);
            bool summit=SummitArt.Model(sprite.Design) || sprite.Design==Design.MapSummitGateRock;
            bool center=CenterRoomArt.Model(sprite.Design);
            bool wizard=WizardRoomArt.Model(sprite.Design);
            bool tunnel=TunnelArt.Model(sprite.Design);
            bool upgrade=TownUpgradeArt.Model(sprite.Design);
            bool woodland=WoodlandArt.Model(sprite.Design);
            bool festival=FestivalArt.Model(sprite.Design);
            bool swamp=SwampArt.Model(sprite.Design);
            bool theater=TheaterArt.Model(sprite.Design);
            bool ranch=RanchArt.Model(sprite.Design);
            bool farmFixture=sprite.Design is Design.MapFarmStatue or Design.MapFarmStump or Design.MapFarmFlowers or Design.MapTrailBox or
                Design.MapCampTent or Design.MapTrailPost or Design.MapPorchTable or Design.MapRailCart or Design.MapFareMeter;
            bool street=sprite.Kind==Kind.House && TownStreet.Building(sprite.Design);
            bool streetFixture=TownStreet.Fixture(sprite.Design);
            int limit=sprite.Design==Design.MapCarpenter?224:TownDetails.Return(sprite.Design)?512:street?256:measured?160:saloon || stableInterior || maze || trades || greenhouse || workshop || wizard?400:GuildArt.Side(sprite.Design) || station || MuseumArt.Wall(sprite.Design) || ShopRoomArt.Rear(sprite.Design) || sprite.Design==Design.MapCenterRear?320:upgrade || fishShop?224:festival || ranch || field || museum?160:wreck || MarketArt.IsBoat(sprite.Design)?320:sprite.Kind==Kind.Transport || theater?256:cabin?160:128;
            if((sprite.Kind is not (Kind.Furniture or Kind.Transport) && !street && !streetFixture && !measured && !stencil && !cabin && !tent && !forge && !treehouse && !theater && !swamp && !festival && !mine && !pier && !sewer && !tunnel && !guild && !station && !field && !museum && !saloon && !shop && !center && !wizard && !stableInterior && !maze && !trades && !greenhouse && !workshop && !summit && !fishShop && !upgrade && !woodland && !ranch && !farmFixture && sprite.Design!=Design.MarketFloatLantern &&
                !PublicScenery.IsModel(sprite.Design) && !ResortArt.IsModel(sprite.Design) && !DesertArt.IsModel(sprite.Design)) || proxy.Mesh is not { } template ||
               sprite.Width<2 || sprite.Width>limit || sprite.Height<2 || sprite.Height>limit)continue;
            frame.World.Paint.TryGetValue(id,out var art);
            if(art==null && (!measured || sprite.X<0 || sprite.Y<0 ||
                sprite.X+sprite.Width>frame.Width || sprite.Y+sprite.Height>frame.Height))continue;

            var mask=new byte[sprite.Width*sprite.Height];
            int ink=0;
            for(int y=0;y<sprite.Height;y++)
            for(int x=0;x<sprite.Width;x++)
            {
                int sx=sprite.X+x,sy=sprite.Y+y;
                bool captured=measured && (!completePaint || art==null) && (uint)sx<frame.Width && (uint)sy<frame.Height;
                bool covered=captured?frame.Owner[sy*frame.Width+sx]==id:art?.Covers(sx,sy)==true;
                if(!covered)continue;
                if((sprite.Design==Design.MapMuseumBookcase ||
                    sprite.Design==Design.MapWizardRoomShelf && y<16) &&
                    (uint)sx<frame.Width && (uint)sy<frame.Height)
                {
                    int i=sy*frame.Width+sx,rgb=i*3;
                    if(frame.Owner[i]==0 && (frame.Rgb[rgb] | frame.Rgb[rgb+1] | frame.Rgb[rgb+2])==0)
                        continue;
                }
                // Native grass and planks can cover the bottom of a model.
                // Keep their texels on the ground and retain the full
                // physical volume for rotated views and shadows.
                if((woodland || fishShop || ranch) && (uint)sx<frame.Width && (uint)sy<frame.Height)
                {
                    int front=frame.Owner[sy*frame.Width+sx];
                    if(front!=id && (uint)front<frame.Sprites.Length &&
                        frame.Sprites[front].Kind is Kind.Ground or Kind.Paving or Kind.Wood or Kind.Water or Kind.Leaf)
                        continue;
                }
                mask[y*sprite.Width+x]=1;
                ink++;
            }
            bool groundPlant=TownNative.GroundPlant(sprite.Design) && sprite.Width==16 &&
                sprite.Height==(sprite.Design==Design.TownFlowerCluster?32:16);
            bool townFence=sprite.Width==16 && sprite.Height==32 &&
                (TownFenceArt.Rail(sprite.Design) || TownFenceArt.Pickets(sprite.Design));
            bool townHardware=Builder.TownHardwareModel(sprite.Design,sprite.Width,sprite.Height);
            bool looseTown=sprite is {Design:Design.TownBrokenFence,Width:48,Height:32} or
                {Design:Design.TownClayPot or Design.TownFeedBowl,Width:16,Height:16};
            if(ink==0)
            {
                if(looseTown || groundPlant || townFence || townHardware || maze || sprite.Design is Design.TownCap or Design.TownSeed)
                    proxies[id]=proxy with {Mesh=null,Depth=0};
                continue;
            }
            if(sprite is {Design:Design.MapMineHatch,Width:16,Height:16})
            {
                proxies[id]=proxy with {Mesh=MineShaftMouth.Fit(template,mask)};
                continue;
            }
            if(art!=null && sprite is {Design:Design.MapSaloonStool,Width:16,Height:32})
            {
                var stool=Builder.FitSaloonStool(mask);
                proxies[id]=proxy with {Mesh=stool,Depth=stool.RearDepth};
                continue;
            }
            if(art!=null && sprite.Design==Design.MapTownFountain && sprite.Width==76 && sprite.Height==87)
            {
                var fountain=Builder.FitTownFountain(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=fountain,Depth=fountain.RearDepth};
                continue;
            }
            if(art!=null && sprite.Design==Design.MapTrailer && sprite.Width==124 && sprite.Height==64)
            {
                var trailer=Builder.FitTownTrailer(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=trailer,Depth=trailer.RearDepth};
                continue;
            }
            if(art!=null && sprite.Design==Design.TownPicnic && sprite.Width==48 && sprite.Height==48)
            {
                bool snowy=(art.Pixel(sprite.X+24,sprite.Y+24)&0xffffff)==0xfbfbf9;
                var picnic=Builder.FitTownPicnic(mask,snowy);
                proxies[id]=proxy with {Mesh=picnic,Depth=picnic.RearDepth};
                continue;
            }
            if(art!=null && sprite.Design==Design.TownPlanter && sprite.Width==64 && sprite.Height==48)
            {
                var planter=Builder.FitTownPlanter(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=planter,Depth=planter.RearDepth};
                continue;
            }
            if(art!=null && sprite.Design==Design.MapTownBin && sprite.Width==16 && sprite.Height==32)
            {
                var bin=Builder.TownBin(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=bin,Depth=bin.RearDepth};
                continue;
            }
            if(art!=null && sprite.Width==80 && sprite.Height==80 &&
                sprite.Design is Design.MapTownSlide or Design.MapTownSwings)
            {
                var fitted=Builder.FitTownPlayground(sprite.Design,mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=fitted,Depth=fitted.RearDepth};
                continue;
            }
            if(frame.World.TownFenceStamps.TryGetValue(id,out var stamps) && sprite.Width==16 &&
                sprite.Height==stamps.Length*16)
            {
                template=Builder.TownFenceReturn(sprite.Design,sprite.Height,mask,stamps);
                proxies[id]=proxy with {Mesh=template,Depth=template.RearDepth};
                continue;
            }
            if(groundPlant || townFence || townHardware)
            {
                var fitKey=(template,Convert.ToBase64String(mask));
                if(!cache.TryGetValue(fitKey,out var fittedMesh))
                {
                    fittedMesh=townFence?Builder.TownFence(sprite.Design,mask):
                        townHardware?Builder.TownHardware(sprite.Design,sprite.Width,sprite.Height,mask):
                        Builder.TownGroundPlant(sprite.Design,sprite.Width,sprite.Height,mask);
                    cache[fitKey]=fittedMesh;
                }
                proxies[id]=proxy with {Mesh=fittedMesh,Depth=fittedMesh.RearDepth};
                continue;
            }
            if(frame.World.IndoorPlants.TryGetValue(id,out var plant) && sprite.Width==plant.Width && sprite.Height==plant.Height)
            {
                var mesh=IndoorPlantGeometry.Fit(plant,mask);
                proxies[id]=proxy with {Mesh=mesh,Depth=mesh.RearDepth};
                continue;
            }
            if(frame.World.Beds.TryGetValue(id,out var bed) && sprite.Width==bed.Width && sprite.Height==BedLayout.Height)
            {
                proxies[id]=proxy with {Mesh=Builder.FitBed(bed,template,mask)};
                continue;
            }
            if(frame.World.Bookcases.TryGetValue(id,out var shelves) && sprite.Width==shelves.Width && sprite.Height==shelves.Height)
            {
                proxies[id]=proxy with {Mesh=Builder.FitBookcase(shelves,template,mask)};
                continue;
            }
            if(frame.World.Dressers.TryGetValue(id,out var dresser) && sprite.Width==dresser.Width && sprite.Height==dresser.Height)
            {
                var mesh=Builder.FitDresser(dresser,mask);
                proxies[id]=proxy with {Mesh=mesh,Depth=mesh.RearDepth};
                continue;
            }
            if(frame.World.Upholstered.TryGetValue(id,out var cushions) && sprite.Width==cushions.Width &&
                sprite.Height==cushions.Height && Builder.FitUpholstery(cushions,mask) is { } fittedSeat)
            {
                proxies[id]=proxy with {Mesh=fittedSeat,Depth=fittedSeat.RearDepth};
                continue;
            }
            if(frame.World.Aquariums.TryGetValue(id,out var tank) && sprite.Width==tank.Width && sprite.Height==AquariumArt.Height)
            {
                var mesh=Builder.FitAquarium(tank,mask);
                proxies[id]=proxy with {Mesh=mesh,Depth=mesh.RearDepth};
                continue;
            }
            if(frame.World.Fixtures.TryGetValue(id,out var fixture) && sprite.Width==FixtureArt.Width && sprite.Height==fixture.Height)
            {
                var mesh=Builder.FitFixture(fixture,mask);
                proxies[id]=proxy with {Mesh=mesh,Depth=mesh.RearDepth};
                continue;
            }
            if(frame.World.Hearths.TryGetValue(id,out var hearth) && sprite.Width==HearthArt.Width && sprite.Height==HearthArt.Height)
            {
                var solid=Builder.FitHearth(hearth,mask);
                proxies[id]=proxy with {Mesh=solid,Depth=solid.RearDepth};
                continue;
            }
            if(art!=null && sprite is ({Design:Design.MapSaloonCounter,Width:192,Height:64} or
                {Design:Design.MapSaloonCooler,Width:32,Height:48}))
            {
                uint Pixel(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
                var cabinetFitting=sprite.Design==Design.MapSaloonCounter?Builder.FitSaloonCounter(mask,Pixel):
                    Builder.FitSaloonCooler(mask,Pixel);
                proxies[id]=proxy with {Mesh=cabinetFitting,Depth=cabinetFitting.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.MapSaloonHearth,Width:32,Height:80})
            {
                var fittedHearth=Builder.FitSaloonHearth(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=fittedHearth,Depth=fittedHearth.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.MapSaloonBear,Width:32,Height:64})
            {
                var statue=Builder.FitSaloonBear(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=statue,Depth=statue.RearDepth};
                continue;
            }
            if(art!=null && ManorRoomArt.Model(sprite.Design) &&
                Builder.FitManorFixture(sprite,mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y)) is { } manorFitting)
            {
                proxies[id]=proxy with {Mesh=manorFitting,Depth=manorFitting.RearDepth};
                continue;
            }
            if(SaloonArt.Fixture(sprite.Design) && art!=null &&
                Builder.FitSaloonFixture(sprite,art,mask) is { } cabinet)
            {
                proxies[id]=proxy with {Mesh=cabinet,Depth=cabinet.RearDepth};
                continue;
            }
            if(ShopRoomArt.Fixture(sprite.Design) && art!=null &&
                Builder.FitShopFixture(sprite,art,mask) is { } shopFitting)
            {
                proxies[id]=proxy with {Mesh=shopFitting,Depth=shopFitting.RearDepth};
                continue;
            }
            if(ShopRoomArt.ClinicFixture(sprite.Design) && art!=null &&
                Builder.FitClinicFixture(sprite,art,mask) is { } clinicFitting)
            {
                proxies[id]=proxy with {Mesh=clinicFitting,Depth=clinicFitting.RearDepth};
                continue;
            }
            if(GuildArt.Fixture(sprite.Design) && art!=null &&
                Builder.FitGuildFixture(sprite,art,mask) is { } guildFitting)
            {
                proxies[id]=proxy with {Mesh=guildFitting,Depth=guildFitting.RearDepth};
                continue;
            }
            if(center && art!=null)
            {
                bool crate=CenterRoomArt.Box(sprite.Design);
                var crateKey=(template,crate?Convert.ToBase64String(mask):"");
                var fitted=crate && cache.TryGetValue(crateKey,out var existing)?existing:
                    Builder.FitCenterFixture(sprite,frame.World.CenterLayout,art,mask);
                if(fitted!=null)
                {
                    if(crate)cache[crateKey]=fitted;
                    proxies[id]=proxy with {Mesh=fitted,Depth=fitted.RearDepth};
                    continue;
                }
            }
            if(museum && Builder.FitMuseumCase(sprite,mask) is { } museumCase)
            {
                proxies[id]=proxy with {Mesh=museumCase,Depth=museumCase.RearDepth};
                continue;
            }
            if(museum && Builder.FitMuseumExhibit(sprite,mask) is { } museumExhibit)
            {
                proxies[id]=proxy with {Mesh=museumExhibit,Depth=museumExhibit.RearDepth};
                continue;
            }
            if(museum && art!=null && Builder.FitLibraryFixture(sprite,art,mask) is { } libraryFitting)
            {
                proxies[id]=proxy with {Mesh=libraryFitting,Depth=libraryFitting.RearDepth};
                continue;
            }
            if(workshop && art!=null && Builder.FitScienceFixture(sprite,frame,id,art,template,mask) is { } scienceFitting)
            {
                proxies[id]=proxy with {Mesh=scienceFitting,Depth=scienceFitting.RearDepth};
                continue;
            }
            if(sprite.Design==Design.MapGlassEdging && sprite.Width==16 && sprite.Height==16)
            {
                boards??=frame.Sprites.Where(s=>s.Design==Design.MapGlassEdging)
                    .Select(s=>(s.X,s.Y)).ToHashSet();
                if(!boards.Contains((sprite.X,sprite.Y+16)))
                {
                    proxies[id]=proxy with {Mesh=Builder.BedEnd(mask)};
                    continue;
                }
            }
            if(Builder.FitLeafRuns(sprite,mask,art) is { } plantBody)
            {
                proxies[id]=proxy with {Mesh=plantBody,Depth=plantBody.RearDepth};
                continue;
            }
            if(GlassRoomArt.Frame(sprite.Design) && art!=null &&
                Builder.FitGlassRoomFrame(sprite,art,mask) is { } glassFrame)
            {
                proxies[id]=proxy with {Mesh=glassFrame,Depth=glassFrame.RearDepth};
                continue;
            }
            if((frame.World.GreenhouseInterior || sprite.Design==Design.MapAnimalBasin) && art!=null &&
                Builder.FitGreenhouseFixture(sprite,art,mask) is { } greenhouseFitting)
            {
                proxies[id]=proxy with {Mesh=greenhouseFitting,Depth=greenhouseFitting.RearDepth};
                continue;
            }
            if(trades && art!=null && Builder.FitBlacksmithFixture(sprite,frame.Area,art,template,mask) is { } smithFitting)
            {
                proxies[id]=proxy with {Mesh=smithFitting,Depth=smithFitting.RearDepth};
                continue;
            }
            if(trades && art!=null && Builder.FitFishShopFixture(sprite,frame.Area,art,mask) is { } fishFitting)
            {
                proxies[id]=proxy with {Mesh=fishFitting,Depth=fishFitting.RearDepth};
                continue;
            }
            if(art!=null && TownFestivalArt.Buffet(sprite.Design) &&
                sprite.Width==TownFestivalArt.BuffetWidth(sprite.Design) &&
                sprite.Height==TownFestivalArt.BuffetHeight(sprite.Design))
            {
                var table=Builder.FitTownBuffet(sprite.Design,mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=table,Depth=table.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.MapFestivalChairLeft or Design.MapFestivalChairRight,Width:16,Height:32})
            {
                var chair=Builder.FitFestivalChair(sprite.Design,mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=chair,Depth=chair.RearDepth};
                continue;
            }
            if(art!=null && sprite is ({Design:Design.MapWinterTree,Width:64,Height:96} or
                {Design:Design.TownWinterDisplay,Width:48,Height:80}))
            {
                var tree=Builder.FitWinterTree(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y),
                    sprite.Width,sprite.Height);
                proxies[id]=proxy with {Mesh=tree,Depth=tree.RearDepth};
                continue;
            }
            if(art!=null && TownFestivalArt.Gift(sprite.Design) && sprite.Width==16 && sprite.Height==16)
            {
                var gift=Builder.FitWinterGift(sprite.Design,mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=gift,Depth=gift.RearDepth};
                continue;
            }
            if(art!=null && sprite.Design==Design.MapMazePen && sprite.Height>=96)
            {
                var pen=Builder.FitMazePen(sprite.Width,sprite.Height,mask);
                proxies[id]=proxy with {Mesh=pen,Depth=pen.RearDepth};
                continue;
            }
            if(art!=null && sprite.Design is Design.MapMazeAcross or Design.MapMazeAlong)
            {
                var fitKey=(template,Convert.ToBase64String(mask));
                if(!cache.TryGetValue(fitKey,out var hedge))
                {
                    hedge=Builder.FitMazeHedge(sprite.Design,sprite.Width,sprite.Height,mask);
                    cache[fitKey]=hedge;
                }
                proxies[id]=proxy with {Mesh=hedge,Depth=hedge.RearDepth};
                continue;
            }
            if(art!=null && sprite is ({Design:Design.MapMazeSpider,Width:32,Height:32} or
                {Design:Design.MapMazeWitchHut,Width:64,Height:128}))
            {
                uint Pixel(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
                var mazeFitting=sprite.Design==Design.MapMazeSpider?Builder.FitMazeSpider(mask,Pixel):
                    Builder.FitMazeWitchHut(mask,Pixel);
                proxies[id]=proxy with {Mesh=mazeFitting,Depth=mazeFitting.RearDepth};
                continue;
            }
            if(art!=null && FairDisplayArt.Dimensions(sprite))
            {
                var fitted=Builder.FitFairDisplayFurniture(sprite.Design,mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=fitted,Depth=fitted.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.MapFairTent,Width:96,Height:80})
            {
                var fairTent=Builder.FitTownFairTent(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=fairTent,Depth=fairTent.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.MapFairCabinet,Width:32,Height:48})
            {
                var fairCabinet=Shape(template,mask,false,.45f,stenciledShadowGaps:true,compactRuns:true,
                    surfaceOffset:(x,y)=>TownFestivalArt.CabinetSurface(x,y,art.Pixel(sprite.X+x,sprite.Y+y)));
                fairCabinet.UsePaintedContacts();
                proxies[id]=proxy with {Mesh=fairCabinet,Depth=fairCabinet.RearDepth};
                continue;
            }
            if(art!=null && looseTown)
            {
                var looseModel=Builder.FitLooseTownFixtures(sprite.Design,mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=looseModel,Depth=looseModel.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.TownBridgeRail,Width:128,Height:16})
            {
                var rail=Builder.FitBridgeRail(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=rail,Depth=rail.RearDepth};
                continue;
            }
            if(art!=null && sprite is ({Design:Design.TownDogSign,Width:16,Height:32} or
                {Design:Design.TownYardPot,Width:16,Height:16}))
            {
                var model=sprite.Design==Design.TownDogSign?Builder.FitTownDogSign(mask):
                    Builder.FitTownYardPot(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=model,Depth=model.RearDepth};
                continue;
            }
            if(art!=null && sprite is ({Design:Design.TownParcelTier,Width:16,Height:48} or
                {Design:Design.TownParcelBin,Width:16,Height:32}))
            {
                uint Pixel(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
                var cargo=sprite.Design==Design.TownParcelTier?Builder.FitTownParcelTier(mask,Pixel):
                    Builder.FitTownParcelBin(mask,Pixel);
                proxies[id]=proxy with {Mesh=cargo,Depth=cargo.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.TownTable or Design.TownKennel,Width:16,Height:32})
            {
                uint Pixel(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
                var fitting=sprite.Design==Design.TownTable?Builder.FitPatioBottle(mask,Pixel):Builder.FitTownKennel(mask,Pixel);
                proxies[id]=proxy with {Mesh=fitting,Depth=fitting.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.TownBoard,Width:16,Height:16})
            {
                var board=Builder.FitTownBoard(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=board,Depth=board.RearDepth};
                continue;
            }
            if(art!=null && TownNative.FitWorkshop(sprite))
            {
                var fitting=Shape(template,mask,sprite.Design==Design.TownTimberBox,.3f,
                    stenciledShadowGaps:true,compactRuns:true,
                    surfaceOffset:(x,y)=>TownNative.WorkshopDepth(sprite.Design,x,y,art.Pixel(sprite.X+x,sprite.Y+y)));
                fitting.UsePaintedContacts();
                proxies[id]=proxy with {Mesh=fitting,Depth=fitting.RearDepth};
                continue;
            }
            if(art!=null && TownNative.FitHardware(sprite))
            {
                bool vehicle=sprite.Design!=Design.TownBoiler;
                var pieces=Shape(template,mask,vehicle,.35f,stenciledShadowGaps:true,compactRuns:true,
                    surfaceOffset:(x,y)=>TownNative.HardwareInset(sprite.Design,sprite.Width,x,y,art.Pixel(sprite.X+x,sprite.Y+y)));
                pieces.UsePaintedContacts();
                proxies[id]=proxy with {Mesh=pieces,Depth=pieces.RearDepth};
                continue;
            }
            if(art!=null && TownNative.Fitted(sprite.Design))
                template=TownNative.Attach(template,sprite.Design,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
            bool groundPot=sprite is {Design:Design.TownPot,Width:16,Height:32};
            bool gardenDisplay=sprite is {Design:Design.TownPots,Width:48,Height:48};
            bool tablePot=sprite is {Design:Design.TownPicnicPot,Width:16,Height:32};
            if(art!=null && (groundPot || gardenDisplay || tablePot))
            {
                // Use the fitted lip, contained soil and native stem
                // poses in both orbit and cast geometry. The table pot
                // shares its support height with the wood underneath.
                var pot=Shape(template,mask,gardenDisplay,tablePot?.3f:.35f,minimumHeight:tablePot?8.75f:0,
                    stenciledShadowGaps:true,compactRuns:true);
                pot.UsePaintedContacts();
                proxies[id]=proxy with {Mesh=pot,Depth=pot.RearDepth};
                continue;
            }
            bool shopDisplay=sprite is {Design:Design.TownDesk,Width:64,Height:64};
            bool patioChair=sprite is {Design:Design.TownChair,Width:16,Height:32};
            if(art!=null && (shopDisplay || patioChair))
            {
                var furnishing=Shape(template,mask,shopDisplay,.3f,stenciledShadowGaps:true,compactRuns:true,
                    surfaceOffset:(x,y)=>TownNative.FurnishingOffset(sprite.Design,x,y,art.Pixel(sprite.X+x,sprite.Y+y)));
                furnishing.UsePaintedContacts();
                proxies[id]=proxy with {Mesh=furnishing,Depth=furnishing.RearDepth};
                continue;
            }
            if(art!=null && sprite is ({Design:Design.MapDogHouse,Width:48,Height:48} or
                {Design:Design.MapDogPen,Width:80,Height:96}))
            {
                var fitted=Builder.FitDogShelter(sprite.Design,mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=fitted,Depth=fitted.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.MapRuinedMarket,Width:192,Height:160})
            {
                var ruin=Builder.FitRuinedMarket(mask,(x,y)=>art.Pixel(sprite.X+x,sprite.Y+y));
                proxies[id]=proxy with {Mesh=ruin,Depth=ruin.RearDepth};
                continue;
            }
            if(art!=null && sprite is {Design:Design.MapMarketBin,Width:16,Height:32})
            {
                var bin=Builder.FitMarketBin(mask);
                proxies[id]=proxy with {Mesh=bin,Depth=bin.RearDepth};
                continue;
            }
            if(art!=null && TheaterArt.Fit(sprite))
            {
                var pictureHouse=Shape(template,mask,true,.5f,stenciledShadowGaps:true,compactRuns:true,
                    surfaceOffset:(x,y)=>TheaterArt.Relief(sprite.Design,x,y,art.Pixel(sprite.X+x,sprite.Y+y)));
                pictureHouse.UsePaintedContacts();
                proxies[id]=proxy with {Mesh=pictureHouse,Depth=pictureHouse.RearDepth};
                continue;
            }
            if(art!=null && TownNative.FitFacade(sprite))
            {
                uint Pixel(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
                if(sprite.Design is Design.MapMuseum or Design.MapBlacksmith)
                {
                    var front=sprite.Design==Design.MapMuseum
                        ?Builder.FitMuseum(mask,Pixel):Builder.TownBlacksmithShell(Pixel,mask);
                    proxies[id]=proxy with {Mesh=front,Depth=front.RearDepth};
                    continue;
                }
                var hull=sprite.Design==Design.MapCommunityHall?TownDetails.HallLeaves(template,Pixel):template;
                int forward=sprite.Design is Design.MapAlexHouse or Design.MapSaloon?2:hull.ForwardDepth;
                var shell=Shape(hull,mask,true,.6f,stenciledShadowGaps:true,compactRuns:true,
                    surfaceOffset:sprite.Design==Design.MapCommunityHall?null:
                        (x,y)=>TownNative.FacadeOffset(sprite.Design,x,y,Pixel(x,y)),forwardPaint:forward,
                    transmitsLight:sprite.Design==Design.MapClinicShops?(x,y)=>TownNative.ClinicPane(x,y,Pixel(x,y)):null);
                shell.UsePaintedContacts();
                proxies[id]=proxy with {Mesh=shell,Depth=shell.RearDepth};
                continue;
            }
            if(measured && ClosedDoor(sprite,mask))
                template=Builder.Make(sprite.Design,sprite.Width,sprite.Height,template.RearDepth,
                    sprite.Sections,sprite.Turn,closedDoor:true);
            if(wizard && art!=null && Builder.FitWizardFixture(sprite,art,mask) is { } wizardFixture)
            {
                proxies[id]=proxy with {Mesh=wizardFixture,Depth=wizardFixture.RearDepth};
                continue;
            }
            // These stock chairs distinguish wood and foliage by the
            // captured color, so opacity alone is not a valid cache key.
            if(Builder.GardenChairModel(sprite.Design) && art!=null &&
                Builder.FitMeasuredFurniture(sprite,template,mask,art) is { } gardenSeat)
            {
                proxies[id]=proxy with {Mesh=gardenSeat,Depth=gardenSeat.RearDepth};
                continue;
            }
            var key=(template,Convert.ToBase64String(mask));
            if((fishShop && sprite.Width==160 || BeachPierArt.Fixture(sprite.Design) &&
                sprite.Design!=Design.CoastStack || BeachPierArt.MarineSupport(sprite.Design) || sprite.Design is Design.MapPierBench or Design.MapPierLamp or
                    Design.MapPierBarrel or Design.MapBeachCabin) && ink>0)
            {
                if(!cache.TryGetValue(key,out var native))
                    cache[key]=native=Shape(template,mask,fishShop,.35f,measuredContacts:true,
                        preserveSolid:fishShop || sprite.Design is Design.MapPierPiling or Design.MapPierBarrel,
                        stenciledShadowGaps:true,compactRuns:true);
                proxies[id]=proxy with {Mesh=native,Depth=native.RearDepth};
                continue;
            }
            if(!cache.TryGetValue(key,out var skin))
            {
                cache[key]=skin=FitReviewSolid(sprite.Design,template,mask) ?? Builder.FitMeasuredFurniture(sprite,template,mask) ?? Shape(template,mask,street || sprite.Kind==Kind.Transport || cabin || theater || swamp || festival || upgrade || woodland || fishShop || ranch,
                    wreck?.9f:street || cabin || theater || swamp || festival || upgrade || woodland || fishShop || ranch?.6f:0,preserveSolid:street || sprite.Design==Design.MapCarpenter || FarmKitchen.Model(sprite.Design) || sprite.Design==Design.MapTownFountain || streetFixture && sprite.Design is not
                        (Design.TownTuft or Design.TownBloom) || farmFixture || measured || Builder.FixedTableRise(sprite.Design)>0 || sprite.Design==Design.StoneFireplace || TheaterArt.ClosedShell(sprite.Design) || mine || sewer || tunnel || guild || maze || stableInterior || IceFestivalArt.Model(sprite.Design) || FlowerFestivalArt.Model(sprite.Design) || trades || greenhouse || center || wizard || shop || saloon || workshop || station || field && !FieldOfficeArt.Specimen(sprite.Design) && sprite.Design!=Design.MapFieldCanvas || museum && !MuseumArt.Exhibit(sprite.Design) && sprite.Design!=Design.MapMuseumDivider || summit || pier || woodland || fishShop || ranch || TownUpgradeArt.ClosedShell(sprite.Design),
                    forwardPaint:IrrigationArt.BaseModel(sprite.Design) || DungeonArt.Model(sprite.Design)?template.ForwardDepth:0,minimumHeight:sprite.Design is Design.MapStationBench or Design.MapStationChair?RailStationArt.PlatformHeight:
                        MuseumArt.Exhibit(sprite.Design)?MuseumArt.TableTop:
                        Math.Max(Builder.CraftableContactMinimum(sprite.Design),FieldOfficeArt.Support(sprite.Design)),
                    measuredContacts:DungeonArt.Model(sprite.Design) || street || sprite.Design==Design.MapCarpenter || FarmKitchen.Model(sprite.Design) || streetFixture || measured || HutchHardware.Model(sprite.Design) ||
                        sprite.Design is Design.MapAnimalBarrel or Design.MapAnimalPen or Design.MapAnimalWood or Design.MapAnimalTools or Design.MapAnimalFeed or Design.MapGlassPot or Design.MapGlassEdging);
            }
            proxies[id]=proxy with { Mesh=skin };
        }
    }

    // Only build the door when its opening is covered in the frame
    // Stardew drew. The open frame retains a gap for light and picking.
    internal static bool ClosedDoor(Sprite sprite,byte[] paint)
    {
        if(sprite.Design==Design.Hut && sprite.Width==Builder.HutWidth && sprite.Height==Builder.HutHeight)
        {
            // These twelve inner arch texels are wood only in the closed
            // seasonal frame. A ground shadow never qualifies.
            for(int y=54;y<58;y++)
            for(int x=22;x<25;x++)
                if(paint[y*sprite.Width+x]==0)return false;
            return true;
        }
        var door=Builder.AnimalDoor(sprite.Design);
        if(door.Width==0)return false;
        int width=Builder.Shell(sprite.Design).Width;
        int left=door.Left*sprite.Width/width+2,right=(door.Left+door.Width)*sprite.Width/width-2;
        int top=sprite.Height-door.Height+3,bottom=sprite.Height-2;
        if(left>=right || top>=bottom || top<0)return false;
        int opaque=0;
        for(int y=top;y<bottom;y++)
        for(int x=left;x<right;x++)
            opaque+=paint[y*sprite.Width+x];
        return opaque*4>=(right-left)*(bottom-top)*3;
    }

    // Both the live object and the static scene need the same cut along
    // the painted outline. Keep the broad faces truly planar between cuts.
    internal static Structure? FitReviewSolid(Design design,Structure template,byte[] mask)
    {
        if(design is not (Design.CavernBarrel or Design.GraveMarker))return null;
        int w=template.Width,h=template.Height;
        bool barrel=design==Design.CavernBarrel;
        return Shape(template,mask,false,compactRuns:true,stenciledShadowGaps:true,contour:Profile);

        (float,float) Profile(int x,int y,float front,float back)
        {
            float rise=h-y;
            if(barrel)
            {
                float u=2f*x/w-1;
                float spread=MathF.Sqrt(MathF.Max(0,1-u*u));
                float lid=h*14f/25;
                float radius=(h-lid)/2;
                front=Math.Clamp(rise-radius*(1-spread),0,lid);
                back=Math.Clamp(rise-radius*(1+spread),0,front);
            }
            else if(rise>=12)
            {
                // Preserve the arched shoulders and bevels of the cap.
                float dx=2f*x/w-1;
                float top=(16+5*MathF.Sqrt(MathF.Max(0,1-dx*dx)))*h/28;
                front=Math.Clamp(rise-1,0,top);
                back=Math.Clamp(rise-7,0,front);
            }
            return (front,back);
        }
    }

    internal static Structure Shape(Structure template,byte[] mask,bool transport,float tolerance=0,bool preserveSolid=false,float minimumHeight=0,bool measuredContacts=false,
        bool stenciledShadowGaps=false,RootFoot? roots=null,bool compactRuns=false,
        Func<int,int,float>? surfaceOffset=null,int forwardPaint=0,Func<int,int,bool>? transmitsLight=null,
        Func<int,int,float,float,(float Front,float Back)>? contour=null)
    {
        int w=template.Width,h=template.Height,stride=w+1;
        var near=new float[mask.Length];
        var far=template.BackSamples();
        var closest=new int[mask.Length];
        var queue=new int[mask.Length];
        Array.Fill(closest,-1);
        int count=0;
        for(int i=0;i<mask.Length;i++)
        {
            if(!template.Hit(i%w,i/w,out near[i],out _))continue;
            closest[i]=i;
            queue[count++]=i;
        }
        if(count==0)return template;
        // Continue the nearest solid surface into a painted extension such
        // as a rolled armrest. A blank texel still contributes no faces.
        for(int i=0;i<count;i++)
        {
            int p=queue[i];
            if(p%w>0)Offer(p-1);
            if(p%w+1<w)Offer(p+1);
            if(p>=w)Offer(p-w);
            if(p+w<closest.Length)Offer(p+w);
            void Offer(int neighbor)
            {
                if(closest[neighbor]>=0)return;
                closest[neighbor]=closest[p];
                queue[count++]=neighbor;
            }
        }

        bool Painted(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        bool Casts(int x,int y)=>transmitsLight?.Invoke(x,y)!=true;
        var front=new Vector3[stride*(h+1)];
        var back=new Vector3[front.Length];
        int rearDepth=template.RearDepth;
        for(int y=0;y<=h;y++)
        for(int x=0;x<=w;x++)
        {
            float high=0,low=0;
            int n=0;
            for(int dv=-1;dv<=0;dv++)
            for(int du=-1;du<=0;du++)
            {
                if(!Painted(x+du,y+dv))continue;
                int texel=(y+dv)*w+x+du;
                int seed=closest[texel];
                float shift=seed/w+.5f-y;
                high+=near[seed]+shift+(surfaceOffset?.Invoke(x+du,y+dv)??0);
                low+=far[seed]+shift;
                n++;
            }
            float upper=h-y+forwardPaint;
            float z=n==0?0:Math.Clamp(high/n,Math.Min(minimumHeight,h-y),upper);
            float rear=n==0?0:Math.Clamp(low/n,0,Math.Max(0,z-.28f));
            if(n>0 && contour!=null)
                (z,rear)=contour(x,y,z,rear);
            if(roots!=null)
            {
                float weight=roots.Weight(x,y);
                // Leave the front of a rooted toe above the ground even
                // where the rear of the bark meets it. Keep the bottom
                // edge at zero and the same projected silhouette.
                z=Math.Max(z*weight,Math.Min(minimumHeight,h-y));
                rear*=weight;
            }
            int i=y*stride+x;
            front[i]=ArtCamera.Surface(x,y-h,z);
            back[i]=ArtCamera.Surface(x,y-h,rear);
            if(n!=0 && !preserveSolid)
                rearDepth=Math.Max(rearDepth,(int)MathF.Ceiling(-back[i].Y));
        }

        // Large flat tabletops and cabinet doors need only a few facets.
        // Never merge across an alpha edge or a change in the underlying
        // profile, including the rim between a shelf and its side.
        var coarse=new byte[mask.Length];
        float deviation=tolerance>0?tolerance:transport?.40f:.30f;
        // Power-of-two blocks share collinear edges with smaller patches.
        // A coarse edge therefore meets the original one-texel perimeter
        // without exposing a crack from an oblique camera angle.
        for(int size=transport?16:4;size>=(compactRuns?2:4);size/=2)
        for(int y=size;y+size<h;y+=size)
        for(int x=size;x+size<w;x+=size)
        {
            int texel=y*w+x,first=y*stride+x;
            if(coarse[texel]!=0)continue;
            bool okay=true,casts=Casts(x,y);
            for(int dy=-1;dy<=size && okay;dy++)
            for(int dx=-1;dx<=size && okay;dx++)
                okay=Painted(x+dx,y+dy) && (transmitsLight==null || Casts(x+dx,y+dy)==casts);
            if(!okay || !Planar(front,first,size) || !Planar(back,first,size))continue;
            for(int dy=0;dy<size;dy++)Array.Fill(coarse,byte.MaxValue,texel+dy*w,size);
            coarse[texel]=(byte)size;
            Flatten(front,first,size);
            Flatten(back,first,size);
        }
        float Interpolate(Vector3[] points,int i,int dx,int dy,int size)
        {
            float a=points[i].Z,b=points[i+size].Z,c=points[i+size*stride+size].Z,d=points[i+size*stride].Z;
            float u=(float)dx/size,v=(float)dy/size;
            return u>=v?a+(b-a)*u+(c-b)*v:a+(c-d)*u+(d-a)*v;
        }
        bool Planar(Vector3[] points,int i,int size)
        {
            for(int y=0;y<=size;y++)
            for(int x=0;x<=size;x++)
                if(Math.Abs(points[i+y*stride+x].Z-Interpolate(points,i,x,y,size))>deviation)return false;
            return true;
        }
        void Flatten(Vector3[] points,int i,int size)
        {
            for(int n=1;n<size;n++)
            {
                float t=(float)n/size;
                points[i+n]=Vector3.Lerp(points[i],points[i+size],t);
                points[i+n*stride]=Vector3.Lerp(points[i],points[i+size*stride],t);
                int right=i+size,bottom=i+size*stride;
                points[right+n*stride]=Vector3.Lerp(points[right],points[right+size*stride],t);
                points[bottom+n]=Vector3.Lerp(points[bottom],points[bottom+size],t);
            }
        }

        var faces=new List<Facet>();
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(!Painted(x,y))continue;
            int block=coarse[y*w+x];
            if(block==byte.MaxValue)continue;
            int step=Math.Max(block,1),run=step;
            bool casts=Casts(x,y);
            int a=y*stride+x,d=a+stride*step;
            // Merge strips only where the adjoining edges stay coplanar.
            // The painted border stays exact even next to a small facet.
            bool Plane(Vector3[] data)=>
                MathF.Abs((data[a+1].Z-data[a].Z)-(data[d+1].Z-data[d].Z))<.00005f;
            if(compactRuns && (roots==null || y<h-16) && step==1 && Plane(front) && Plane(back))
            {
                bool Follows(Vector3[] surface,int from,int offset)=>
                    MathF.Abs(surface[from+offset].Z-surface[from].Z-
                        (surface[from+1].Z-surface[from].Z)*offset)<.0001f;
                while(x+run<w && Painted(x+run,y) && coarse[y*w+x+run]==0 && Casts(x+run,y)==casts &&
                    Follows(front,a,run+1) && Follows(front,d,run+1) &&
                    Follows(back,a,run+1) && Follows(back,d,run+1))run++;
            }
            int b=a+run,c=d+run;
            SpriteProfiles.Quad(faces,front[a],front[b],front[c],front[d],casts);
            SpriteProfiles.Quad(faces,back[a],back[d],back[c],back[b],casts);
            if(step>1)continue;
            void Rim(int u,int v)=>SpriteProfiles.Quad(faces,front[v],front[u],back[u],back[v],casts);
            for(int i=0;i<run;i++)
            {
                if(!Painted(x+i,y-1))Rim(a+i,a+i+1);
                if(!Painted(x+i,y+1))Rim(d+i+1,d+i);
            }
            if(!Painted(x+run,y))Rim(b,c);
            if(!Painted(x-1,y))Rim(d,a);
            x+=run-1;
        }
        var fitted=new Structure(faces.ToArray(),w,h,rearDepth,true,
            forwardDepth:Math.Max(template.ForwardDepth,forwardPaint),physicalFaces:preserveSolid?template.WorldFaces:null,
            separateShadowParts:(preserveSolid || stenciledShadowGaps) && template.SeparateShadowParts);
        if(contour!=null)fitted.UsePaintedContacts();
        else if(measuredContacts)fitted.CopyPaintedContacts(template,mask,minimumHeight,roots);
        return fitted;
    }
}
