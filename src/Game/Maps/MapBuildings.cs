using Microsoft.Xna.Framework;
using MapLayer=xTile.Layers.Layer;
using xTile.Tiles;

namespace StardewPBR;

// A map landmark is painted in multiple tile layers. The door identifies
// the building; adjacent tiles with the same atlas offset give its shell.
internal sealed partial class MapBuildings
{
    internal readonly record struct Site(Design Design,int Left,int Top,int Right,int Bottom)
    {
        internal RoomFixture Fixture=>new(Design,Left,Top);
    }
    readonly record struct Cell(Site Site,string Sheet,int Columns,int Index);
    readonly Dictionary<(int X,int Y),Cell> cells=new();
    readonly Dictionary<(int X,int Y),Cell> details=new();

    readonly Dictionary<(int X,int Y),List<Cell>> parts=new();
    readonly Dictionary<Site,List<((int X,int Y) Key,Cell cell)>> sitePaint=new();
    readonly Dictionary<(int X,int Y),Cell> waterPaint=new();
    readonly Dictionary<(int X,int Y),Cell> festivalGround=new();

    internal bool Gorge {get;}
    internal bool MineLobby {get;}
    internal bool HasFixtures=>sitePaint.Count!=0 || cells.Count!=0;
    internal bool Guild {get;private set;}
    internal bool FieldOffice {get;private set;}
    internal bool RailStation {get;private set;}
    internal bool Museum {get;private set;}
    internal bool Saloon {get;private set;}
    internal bool ShopRoom {get;private set;}
    internal CenterRoomArt.Layout Center {get;private set;}
    internal bool Maze {get;private set;}
    internal readonly List<(int X,int Y,int Height)> MazeLights=new();
    internal bool CenterRoom=>Center!=CenterRoomArt.Layout.Unrecognized;
    internal bool AnimalRoom {get;private set;}
    internal bool ScienceRoom {get;private set;}
    internal bool GlassRoom {get;private set;}
    internal bool TradeRoom {get;private set;}
    internal bool WizardRoom {get;private set;}
    internal bool WizardBasementWall {get;private set;}
    internal bool FishInterior {get;private set;}
    internal bool Summit {get;private set;}
    internal bool Tunnel {get;private set;}
    internal bool Sewer {get;}
    readonly Dictionary<int,bool[]> gorgeInk=new();

    // Both native captures and installed-map readers use these registrations.
    internal MapBuildings(xTile.Map map,string siteName,bool house=false,bool animalHouse=false,
        bool slime=false,bool library=false,bool dungeon=false,bool standardFarm=false,bool festivalMap=false)
    {
        bool greenhouse=siteName=="Greenhouse";
        if(map.TileSheets.Any(s=>s.SheetWidth==12 && IndoorWall.AtlasKey(s.ImageSource)=="farmhouse_tiles"))
            Kitchen(map);
        if(house)return;
        // These two fixtures share the outdoor atlas across maps.
        // Require the matching top and foot from the same tilesheet.
        if(map.GetLayer("Buildings") is { } bases && map.GetLayer("Front") is { } topsLayer)
        {
            for(int y=1;y<bases.LayerHeight;y++)
            for(int x=0;x<bases.LayerWidth;x++)
            {
                if(bases.Tiles[x,y] is not {TileSheet:{SheetWidth:25} atlas,TileIndex:958 or 1057} item ||
                    !atlas.ImageSource.EndsWith("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))continue;
                int upper=item.TileIndex-25;
                if(!Matches(topsLayer,atlas,upper,x,y-1))continue;
                var design=item.TileIndex==958?Design.MapRailCart:Design.MapFareMeter;
                RegisterPart(new(design,x*16,(y-1)*16,(x+1)*16,(y+1)*16),
                    new[]{bases,topsLayer},atlas,(_,row,id)=>id==upper+25*row);
            }
        }
        if(!standardFarm && !dungeon && !slime && !animalHouse && !festivalMap && !greenhouse && siteName is not ("Town" or "Woods" or "Beach" or "BeachNightMarket" or "Desert" or "Forest" or "Mountain" or "Railroad" or "IslandWest" or "IslandNorth" or "Caldera" or "IslandEast" or "IslandSouth" or "WitchSwamp" or "WitchHut" or "Mine" or "Sewer" or "AdventureGuild" or "Summit" or "Tunnel" or "IslandFieldOffice" or "ArchaeologyHouse" or "Saloon" or "ManorHouse" or "SeedShop" or "Hospital" or "CommunityCenter" or "Blacksmith" or "FishShop" or "Greenhouse" or "ScienceHouse" or "WizardHouse" or "WizardHouseBasement"))return;
        var walls=map.GetLayer("Buildings");
        if(walls==null)return;
        var layers=new[]{walls,map.GetLayer("Buildings2"),map.GetLayer("Front"),map.GetLayer("AlwaysFront")}
            .OfType<MapLayer>().ToArray();
        if(siteName is "Forest" or "Mountain" && !festivalMap && map.GetLayer("Front") is { } valleyTop)
        {
            for(int y=1;y<walls.LayerHeight;y++)
            for(int x=0;x<walls.LayerWidth;x++)
            {
                if(walls.Tiles[x,y] is not {TileSheet:{SheetWidth:25} atlas,TileIndex:148 or 245 or 268} lower ||
                    !atlas.ImageSource.EndsWith("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))continue;
                int first=lower.TileIndex-25;
                if(!Matches(valleyTop,atlas,first,x,y-1))continue;
                var form=first switch {123=>Design.ValleyPlanter,220=>Design.ValleyHay,_=>Design.ValleyCases};
                int width=form==Design.ValleyHay?2:1;
                if(width==2 && (!Matches(valleyTop,atlas,221,x+1,y-1) || !Matches(walls,atlas,246,x+1,y)))continue;
                RegisterPart(new(form,x*16,(y-1)*16,(x+width)*16,(y+1)*16),
                    layers,atlas,(u,v,id)=>id==first+25*v+u);
            }
        }
        if(siteName=="Mountain" && map.GetLayer("Front") is { } facade)
        {
            for(int y=1;y<walls.LayerHeight;y++)
            for(int x=0;x<walls.LayerWidth;x++)
            {
                if(walls.Tiles[x,y] is not { TileSheet:{SheetWidth:25} atlas, TileIndex:435 or 921 or 264 } part ||
                    !atlas.ImageSource.EndsWith("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))continue;
                if(part.TileIndex==435 && Matches(facade,atlas,410,x,y-1))
                    RegisterPart(new(Design.MapTrailPost,x*16,(y-1)*16,(x+1)*16,(y+1)*16),
                        layers,atlas,(_,row,id)=>id==410+25*row);
                if(part.TileIndex==921 && y>=2 && Matches(facade,atlas,871,x,y-2) && Matches(facade,atlas,896,x,y-1))
                    RegisterPart(new(Design.MapPorchTable,x*16,(y-2)*16,(x+1)*16,(y+1)*16),
                        layers,atlas,(_,row,id)=>id==871+25*row);
                if(part.TileIndex==264 && y>=5 && x+2<walls.LayerWidth && Matches(walls,atlas,266,x+2,y) &&
                    Matches(facade,atlas,165,x+1,y-5) && Matches(facade,atlas,240,x+1,y-1))
                    RegisterPart(new(Design.MapCampTent,x*16,(y-5)*16,(x+3)*16,(y+1)*16),
                        layers,atlas,(col,row,id)=>id==164+col+25*(row<3?row:row-1) ||
                            row==2 && col==1 && id==190);
            }
        }
        if(standardFarm || siteName=="Forest")
        {
            // Pair each prop before placement. Neither the top alone
            // nor roots under a different tree should claim a model.
            if(map.GetLayer("Front") is { } tops)
                for(int y=1;y<walls.LayerHeight;y++)
                for(int x=0;x<walls.LayerWidth;x++)
                {
                    if(walls.Tiles[x,y] is not {TileSheet:{SheetWidth:25} sheet,TileIndex:129 or 268} part ||
                        !sheet.ImageSource.EndsWith("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))continue;
                    int lower=part.TileIndex,upper=lower==129?100:243;
                    if(!Matches(tops,sheet,upper,x,y-1))continue;
                    var shape=lower==129?Design.MapFarmStump:Design.MapTrailBox;
                    RegisterPart(new(shape,x*16,(y-1)*16,(x+1)*16,(y+1)*16),
                        layers,sheet,(_,row,index)=>index==(row==0?upper:lower));
                }
        }
        if(standardFarm)
        {
            // These matched flower clusters are on Buildings. Their
            // translucent contact shadow stays on the underlying lawn.
            for(int y=0;y<walls.LayerHeight;y++)
            for(int x=0;x<walls.LayerWidth;x++)
                if(walls.Tiles[x,y] is {TileSheet:{SheetWidth:25} flowers,TileIndex:257 or 307} &&
                    ShoreCatalog.Family(flowers.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
                    RegisterPart(new(Design.MapFarmFlowers,x*16,y*16,(x+1)*16,(y+1)*16),
                        layers,flowers,(_,_,index)=>index is 257 or 307);
            if(map.GetLayer("Front") is { } farmFront && walls.LayerWidth>48 && walls.LayerHeight>6 &&
                walls.Tiles[48,6] is {TileSheet:{SheetWidth:25} stone,TileIndex:835} &&
                stone.ImageSource.EndsWith("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) &&
                Matches(farmFront,stone,810,48,5))
                RegisterPart(new(Design.MapFarmStatue,48*16,5*16,49*16,7*16),layers,stone,
                    (_,row,index)=>index==810+25*row);
            return;
        }
        if(slime)
        {
            if(walls.LayerWidth==18 && walls.LayerHeight==14 &&
                map.TileSheets.FirstOrDefault(s=>s.SheetWidth==32 && GuildArt.Sheet(s.ImageSource)) is { } atlas &&
                Matches(walls,atlas,2160,4,3) && Matches(walls,atlas,2111,16,4))
            {
                void Item(Design model,int x,int y,int tile,int rows=1)
                {
                    if(Matches(walls,atlas,tile,x,y))
                        RegisterPart(new(model,x*16,y*16,x*16+16,(y+rows)*16),new[]{walls},atlas,
                            (_,row,id)=>row==0 && id==tile);
                }
                for(int y=6;y<=9;y++)Item(Design.MapHutchBowl,16,y,2134);
                foreach(int y in new[]{4,11})Item(Design.MapHutchTap,16,y,2111);
                // Rear hardware stands at the foot of the masonry course.
                foreach(int x in new[]{2,15})Item(Design.MapHutchBars,x,2,2133,2);
                foreach(int x in new[]{5,12})Item(Design.MapHutchLamp,x,2,2129,2);
            }
            return;
        }
        if(animalHouse)
        {
            if(map.GetLayer("Front") is { } animalFront && map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==AnimalRoomArt.Columns && AnimalRoomArt.Sheet(s.ImageSource)) is { } room)
                RegisterAnimalRoom(walls,animalFront,map.GetLayer("Back"),layers,room);
            return;
        }
        if(siteName is "WizardHouse" or "WizardHouseBasement")
        {
            if(map.GetLayer("Front") is { } wizardFront && map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==32 && GuildArt.Sheet(s.ImageSource)) is { } primary &&
                map.TileSheets.FirstOrDefault(s=>s.SheetWidth==32 && ShopRoomArt.Secondary(s.ImageSource)) is { } extra)
                RegisterWizardRoom(siteName=="WizardHouseBasement",map.GetLayer("Back"),walls,wizardFront,
                    layers.Concat(new[]{map.GetLayer("Front2"),map.GetLayer("Front3")}.OfType<MapLayer>()).ToArray(),primary,extra);
            return;
        }
        if(siteName=="ScienceHouse")
        {
            if(map.GetLayer("Front") is { } scienceFront && map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==32 && GuildArt.Sheet(s.ImageSource)) is { } science &&
                map.TileSheets.FirstOrDefault(s=>s.SheetWidth==32 && ShopRoomArt.Secondary(s.ImageSource)) is { } extra)
            {
                var scienceLayers=layers.Concat(new[]{map.GetLayer("Front2"),map.GetLayer("Front3")}
                    .OfType<MapLayer>()).ToArray();
                RegisterScienceRoom(walls,scienceFront,scienceLayers,science,extra);
            }
            return;
        }
        if(siteName is "SeedShop" or "Hospital")
        {
            if(map.GetLayer("Front") is { } shopFront && map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==ShopRoomArt.Columns && GuildArt.Sheet(s.ImageSource)) is { } shop)
            {
                bool clinic=siteName=="Hospital";
                var sourceLayers=clinic && map.GetLayer("Front2") is { } wardEquipment
                    ?layers.Append(wardEquipment).ToArray():layers;
                RegisterShopRoom(clinic,map.GetLayer("Back"),walls,shopFront,sourceLayers,shop,
                    map.TileSheets.FirstOrDefault(s=>s.SheetWidth==ShopRoomArt.Columns && ShopRoomArt.Secondary(s.ImageSource)));
            }
            return;
        }
        if(greenhouse)
        {
            if(map.GetLayer("Front") is { } glassFront && map.GetLayer("Back") is { } glassBack &&
                map.TileSheets.FirstOrDefault(s=>s.SheetWidth==32 && GuildArt.Sheet(s.ImageSource)) is { } glass)
                RegisterGlassRoom(walls,glassFront,glassBack,layers,glass);
            return;
        }
        if(siteName is "Blacksmith" or "FishShop")
        {
            if(map.GetLayer("Front") is { } tradeFront && map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==32 && GuildArt.Sheet(s.ImageSource)) is { } trade &&
                map.TileSheets.FirstOrDefault(s=>s.SheetWidth==32 && ShopRoomArt.Secondary(s.ImageSource)) is { } extra)
            {
                var art=layers.Concat(new[]{map.GetLayer("Front2"),map.GetLayer("Front3")}.OfType<MapLayer>()).ToArray();
                RegisterTradeRoom(siteName=="FishShop",walls,tradeFront,art,trade,extra);
            }
            return;
        }
        if(siteName=="CommunityCenter")
        {
            if(map.GetLayer("Front") is { } centerFront && map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==CenterRoomArt.Columns && GuildArt.Sheet(s.ImageSource)) is { } center)
                RegisterCenterRoom(map.GetLayer("Back"),walls,centerFront,layers,center);
            return;
        }
        if(siteName=="Sewer")
        {
            if(map.TileSheets.FirstOrDefault(s=>s.SheetWidth==SewerArt.Columns && SewerArt.Sheet(s.ImageSource)) is { } sewer)
                Sewer=RegisterSewer(walls,layers,sewer);
            return;
        }
        if(siteName=="ManorHouse" && map.GetLayer("Front") is { } manorFront &&
            map.TileSheets.FirstOrDefault(s=>s.SheetWidth==32 && GuildArt.Sheet(s.ImageSource)) is { } manor)
            RegisterManorRoom(walls,manorFront,layers,manor,map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==32 && ShopRoomArt.Secondary(s.ImageSource)));
        if(siteName=="Saloon")
        {
            if(map.GetLayer("Front") is { } saloonFront && map.TileSheets.FirstOrDefault(t=>
                t.SheetWidth==SaloonArt.Columns && SaloonArt.Primary(t.ImageSource)) is { } saloon)
                RegisterSaloon(map.GetLayer("Back"),walls,saloonFront,layers,saloon,map.TileSheets.FirstOrDefault(t=>
                    t.SheetWidth==SaloonArt.Columns && SaloonArt.Secondary(t.ImageSource)));
            return;
        }
        if(siteName=="IslandFieldOffice")
        {
            if(map.GetLayer("Back") is { } officeBack && map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==FieldOfficeArt.Columns && FieldOfficeArt.Sheet(s.ImageSource)) is { } office)
                RegisterFieldOffice(officeBack,walls,layers,office);
            return;
        }
        if(siteName=="Railroad" && map.GetLayer("Back") is { } railBack &&
            map.GetLayer("AlwaysFront") is { } railRoof && map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==25 && RailStationArt.Sheet(s.ImageSource,25)) is { } rail)
        {
            var details=map.TileSheets.FirstOrDefault(s=>s.SheetWidth==16 && RailStationArt.Sheet(s.ImageSource,16));
            RegisterRailStation(railBack,walls,railRoof,layers,rail,details);
        }
        if(library && map.GetLayer("Front") is { } museumFront &&
            map.TileSheets.FirstOrDefault(s=>s.SheetWidth==MuseumArt.Columns && MuseumArt.Sheet(s.ImageSource)) is { } museum)
        {
            RegisterMuseum(map.GetLayer("Back"),walls,museumFront,layers,museum,
                map.TileSheets.FirstOrDefault(s=>s.SheetWidth==MuseumArt.Columns &&
                    MuseumArt.Interior(s.ImageSource) && !MuseumArt.Sheet(s.ImageSource)));
            return;
        }
        if(siteName=="Railroad" && map.TileSheets.FirstOrDefault(s=>
            s.SheetWidth==16 && TrackArt.BoulderSheet(s.ImageSource)) is { } summitRock &&
            Matches(walls,summitRock,40,24,34) && Matches(walls,summitRock,41,25,34) &&
            Matches(walls,summitRock,56,24,35) && Matches(walls,summitRock,57,25,35))
        {
            var site=new Site(Design.MapSummitGateRock,24*16,34*16,26*16,36*16);
            RegisterPart(site,layers,summitRock,TrackArt.BoulderTile);
        }
        if(siteName=="AdventureGuild")
        {
            if(map.TileSheets.FirstOrDefault(s=>s.SheetWidth==GuildArt.Columns && GuildArt.Sheet(s.ImageSource)) is { } guild)
                RegisterGuild(walls,layers,guild);
            return;
        }
        if(siteName=="Summit")
        {
            if(map.GetLayer("Back") is { } summitFloor &&
               map.TileSheets.FirstOrDefault(s=>s.SheetWidth==SummitArt.Columns && SummitArt.Sheet(s.ImageSource)) is { } summit)
                RegisterSummit(walls,summitFloor,layers,summit);
            return;
        }
        if(dungeon)
        {
            foreach(var sheet in map.TileSheets)
                if(sheet.SheetWidth==DungeonArt.Columns && DungeonArt.TerrainSheet(sheet.ImageSource))
                    RegisterDungeon(walls,layers,sheet);
            return;
        }
        if(siteName=="Tunnel")
        {
            if(map.GetLayer("Back") is { } road && map.GetLayer("Front") is { } trim &&
                map.TileSheets.FirstOrDefault(s=>s.SheetWidth==TunnelArt.Columns && TunnelArt.Sheet(s.ImageSource)) is { } tunnel)
                RegisterTunnel(walls,road,trim,layers,tunnel);
            return;
        }
        if(siteName=="Mine")
        {
            if(map.TileSheets.FirstOrDefault(s=>s.SheetWidth==16 && MineLobbyArt.Sheet(s.ImageSource)) is { } mine &&
                Matches(walls,mine,112,17,3) && Matches(walls,mine,4,41,2) && Matches(walls,mine,130,68,4))
            {
                MineLobby=true;
                RegisterMineLobby(walls,layers,mine);
            }
            return;
        }
        if(siteName=="Beach" && map.GetLayer("Back") is { } beachBack &&
            map.TileSheets.FirstOrDefault(s=>s.SheetWidth==BeachPierArt.Columns && BeachPierArt.Sheet(s.ImageSource)) is { } beach)
            RegisterBeachPier(beachBack,walls,layers,beach);
        if(siteName=="WitchHut")
        {
            var sheet=map.TileSheets.FirstOrDefault(s=>s.SheetWidth==8 && SwampArt.HutSheet(s.ImageSource));
            if(sheet!=null)RegisterWitchShrines(walls,layers,sheet);
            return;
        }
        if(siteName=="WitchSwamp")
        {
            RegisterSwamp(walls,layers,map.GetLayer("Back"),map.TileSheets);
            return;
        }
        // During normal festival entry the game switches to a temporary
        // location. Authenticate the layout from its layers and shop action.
        if((festivalMap || siteName is "Forest" or "Town") && map.GetLayer("Front") is { } festivalFront &&
            map.GetLayer("AlwaysFront") is { } eventUpper && map.TileSheets.FirstOrDefault(s=>
                s.SheetWidth==32 && FestivalArt.EventSheet(s.ImageSource)) is { } eventSheet)
        {
            if(festivalMap || siteName=="Forest")
            {
                RegisterIceFestival(walls,festivalFront,eventUpper,layers,eventSheet);
                RegisterFlowerFestival(walls,festivalFront,eventUpper,layers,eventSheet);
            }
            if((festivalMap || siteName=="Town") && map.GetLayer("Back") is { } mazeBack)
                RegisterMaze(walls,festivalFront,eventUpper,mazeBack,layers,eventSheet);
            if(festivalMap || siteName=="Town")
            {
                RegisterEggBuffets(walls,festivalFront,layers,eventSheet);
                var fairLayers=map.GetLayer("AlwaysFront2") is { } highest
                    ? layers.Append(highest).ToArray():layers;
                RegisterTownFair(walls,festivalFront,fairLayers,eventSheet);
                RegisterWinterStar(walls,festivalFront,eventUpper,layers,eventSheet,map.TileSheets);
                RegisterSpiritFeasts(walls,festivalFront,layers,eventSheet);
                RegisterFestivalChairs(walls,festivalFront,layers,eventSheet);
            }
        }
        // The native Town variants still draw the same street and
        // storefront sheets behind their festival-specific fixtures.
        if(festivalMap && siteName!="Town")return;
        if(siteName=="Desert")
        {
            RegisterDesert(walls,layers);
            var festival=map.TileSheets.FirstOrDefault(s=>s.SheetWidth==32 && FestivalArt.Sheet(s.ImageSource));
            if(festival!=null)
            {
                RegisterFestival(walls,layers,festival);
                RegisterFestivalStreet(walls,layers,festival);
                if(map.GetLayer("Back2") is { } ground)ReadFestivalGround(ground,festival);
            }
        }
        if(siteName=="BeachNightMarket" &&
            map.TileSheets.FirstOrDefault(s=>s.SheetWidth==MarketArt.TextureColumns &&
                s.ImageSource.Equals(MarketArt.Atlas,StringComparison.OrdinalIgnoreCase)) is { } market)
            RegisterMarket(layers,market);
        if(siteName=="Town" && walls.LayerWidth>28 && walls.LayerHeight>28 &&
            walls.Tiles[24,28] is {TileIndex:1168,TileSheet:{SheetWidth:32} town} &&
            town.ImageSource.EndsWith("_town",StringComparison.OrdinalIgnoreCase) &&
            Matches(walls,town,1172,28,28) && Matches(walls,town,1072,24,25))
        {
            // The animated droplets overlay three blue Back tiles that
            // are part of the pool, not the ground under the basin.
            var terrain=map.GetLayer("Back");
            var fountain=terrain==null?layers:new[]{terrain}.Concat(layers).ToArray();
            RegisterPart(new(Design.MapTownFountain,24*16,23*16,29*16,29*16),fountain,town,PublicScenery.FountainTile);
        }
        if(siteName=="Woods")
        {
            if(walls.LayerWidth>9 && walls.LayerHeight>13 &&
                walls.Tiles[8,7] is {TileIndex:1140,TileSheet:{SheetWidth:25} woods} &&
                woods.ImageSource.EndsWith("outdoorstilesheet",StringComparison.OrdinalIgnoreCase) &&
                Matches(walls,woods,1141,9,7))
                foreach(var ruin in PublicScenery.Ruins)
                {
                    if(!layers.Any(layer=>Matches(layer,woods,ruin.First,ruin.X,ruin.Y)))continue;
                    RegisterPart(new(ruin.Design,ruin.X*16,ruin.Y*16,(ruin.X+ruin.Width)*16,
                        (ruin.Y+ruin.Height)*16),layers,woods,ruin.Match);
                }
            return;
        }
        if(siteName=="Mountain" && map.GetLayer("Back") is { } back &&
            map.GetLayer("Front") is { } front && back.LayerWidth>89 && back.LayerHeight>26 &&
            back.Tiles[89,26] is { } board &&
            board.TileSheet is {SheetWidth:25} gorgeSheet &&
            gorgeSheet.ImageSource.Replace((char)92,'/').EndsWith("_outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
        {
            int Art(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
                layer.Tiles[x,y] is { } tile && tile.TileSheet==gorgeSheet?tile.TileIndex:-1;
            Gorge=GorgeBridge.Broken((x,y)=>Art(back,x,y),(x,y)=>Art(walls,x,y),(x,y)=>Art(front,x,y));
            if(Gorge)
            {
                var bridgeLayers=new[]{back}.Concat(layers).ToArray();
                foreach(var span in GorgeBridge.Spans)
                    RegisterPart(new(span.Model,span.Left,span.Top,span.Right,span.Bottom),bridgeLayers,gorgeSheet,
                        (x,y,tile)=>GorgeBridge.Part(x+span.Left/16,y+span.Top/16,tile));
            }
        }
        if(siteName is "Forest" or "Mountain")
        {
            var woodland=map.TileSheets.FirstOrDefault(s=>s.SheetWidth==16 && WoodlandArt.Sheet(s.ImageSource));
            if(woodland!=null)RegisterWoodland(siteName,walls,layers,woodland);
        }
        if(siteName=="Caldera")
        {
            var sheet=map.TileSheets.FirstOrDefault(s=>s.SheetWidth==9 && CalderaArt.Sheet(s.ImageSource));
            if(sheet!=null && Matches(walls,sheet,144,19,20) && Matches(walls,sheet,151,26,20) &&
                Matches(walls,sheet,178,26,23))
                RegisterPart(new(Design.MapCalderaForge,19*16,19*16,27*16,24*16),layers,sheet,CalderaArt.Tile);
            return;
        }
        if(siteName is "IslandWest" or "IslandNorth" or "IslandEast" or "IslandSouth")
        {
            var sheet=map.TileSheets.FirstOrDefault(s=>s.SheetWidth==32 && IslandArt.IsSheet(s.ImageSource));
            if(sheet==null)return;
            if(siteName=="IslandWest")RegisterIsland(layers,sheet);
            else if(siteName=="IslandEast")
            {
                if(Matches(walls,sheet,782,19,6) && Matches(walls,sheet,844,17,8) &&
                    Matches(walls,sheet,1011,24,13))
                    RegisterPart(new(Design.MapIslandTreehouse,17*16,6*16,25*16,14*16),layers,sheet,IslandTreehouseArt.Tile);
            }
            else if(siteName=="IslandSouth")RegisterResort(layers,sheet);
            else if(Matches(walls,sheet,1136,45,42) &&
                layers.Any(layer=>Matches(layer,sheet,1201,46,44)))
            {
                var site=new Site(Design.MapIslandTent,43*16,42*16,49*16,47*16);
                RegisterPart(site,layers,sheet,(x,y,tile)=>IslandArt.Matches(site.Design,x,y,tile));
            }
            return;
        }
        if(siteName=="Town")
        {
            var upgradeSheet=map.TileSheets.FirstOrDefault(s=>s.SheetWidth==32 && TownUpgradeArt.Sheet(s.ImageSource));
            if(upgradeSheet!=null)
            {
                RegisterTownUpgrades(walls,layers,upgradeSheet);
                RegisterStreet(layers,upgradeSheet);
                TownDetailsAt(layers,map.GetLayer("Back"),upgradeSheet,map.TileSheets);
            }
        }
        var claimed=new HashSet<(Design,int,int,string)>();
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            if(walls.Tiles[x,y] is not { } entry)continue;
            string command=MapAnchors.Anchor(entry);
            if(siteName=="Forest" && entry.TileIndex==149 && entry.TileSheet.SheetWidth==25)
            {
                var words=command.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(words.Length>=4 && (words[0] is "LockedDoorWarp" or "Warp") && words[3]=="AnimalShop")
                {
                    RegisterRanch(x,y,layers,entry.TileSheet);
                    continue;
                }
            }
            if(siteName=="Town" &&
                TheaterArt.Entrance(entry.TileSheet.ImageSource,entry.TileSheet.SheetWidth,entry.TileIndex,command))
            {
                var theater=entry.TileSheet;
                if(Matches(walls,theater,2246,x+1,y) && Matches(walls,theater,2280,x+3,y+1) &&
                   layers.Any(layer=>Matches(layer,theater,1984,x-5,y-8) ||
                       Matches(layer,theater,1995,x+6,y-8)))
                {
                    RegisterPart(new(Design.MapTheater,(x-5)*16,(y-8)*16,(x+7)*16,(y+2)*16),
                        layers,theater,TheaterArt.Tile);
                    RegisterTheaterCourt(x,y,walls,layers,theater);
                }
                continue;
            }
            if(command.Length==0 && (siteName!="Town" || entry.TileSheet.SheetWidth!=32))continue;
            bool townSheet=siteName=="Town" && entry.TileSheet.SheetWidth==32 &&
                TownUpgradeArt.Sheet(entry.TileSheet.ImageSource);
            var design=command.Length!=0?Door(command):
                townSheet?TownStreet.Door(x,y,entry.TileIndex):Design.None;
            if(design==Design.None)continue;
            if(parts.TryGetValue((x,y),out var mapped) && mapped.Any(cell=>
                (TownUpgradeArt.Model(cell.Site.Design) || cell.Site.Design==Design.MapFishShop) && cell.Index==entry.TileIndex &&
                cell.Sheet==entry.TileSheet.ImageSource))continue;
            var sheet=entry.TileSheet;
            int columns=sheet.SheetWidth;
            if(columns<1)continue;
            int offsetX=x-entry.TileIndex%columns,offsetY=y-entry.TileIndex/columns;
            if(!claimed.Add((design,offsetX,offsetY,sheet.Id)))continue;

            var found=new Dictionary<(int X,int Y),int>();
            var todo=new Queue<(int X,int Y)>();
            todo.Enqueue((x,y));
            while(todo.TryDequeue(out var point) && found.Count<=256)
            {
                if(found.ContainsKey(point))continue;
                int u=point.X-offsetX,v=point.Y-offsetY;
                if((uint)u>=columns || v<0)continue;
                int index=u+v*columns;
                if(!layers.Any(layer=>Matches(layer,sheet,index,point.X,point.Y)))continue;
                found.Add(point,index);
                todo.Enqueue((point.X-1,point.Y));todo.Enqueue((point.X+1,point.Y));
                todo.Enqueue((point.X,point.Y-1));todo.Enqueue((point.X,point.Y+1));
            }
            if(found.Count is <12 or >256)continue;
            var site=new Site(design,found.Keys.Min(p=>p.X)*16,found.Keys.Min(p=>p.Y)*16,
                (found.Keys.Max(p=>p.X)+1)*16,(found.Keys.Max(p=>p.Y)+1)*16);
            if(Math.Abs(site.Right-site.Left-Builder.Shell(design).Width)>16 || site.Bottom-site.Top>224)
                continue;
            // The shared clinic/shop gable is stamped separately above
            // the main facade from two other rows of the same sheet.
            if(townSheet && design==Design.MapClinicShops)
            {
                int left=site.Left/16,top=site.Top/16;
                foreach(var layer in layers)
                for(int dy=-2;dy<0;dy++)
                for(int dx=2;dx<=11;dx++)
                {
                    int col=left+dx,row=top+dy;
                    if((uint)col>=layer.LayerWidth || (uint)row>=layer.LayerHeight ||
                        layer.Tiles[col,row] is not { } cap || cap.TileSheet!=sheet ||
                        !TownStreet.Gable(dx,dy,cap.TileIndex))continue;
                    found[(col,row)]=cap.TileIndex;
                    site=site with {Top=Math.Min(site.Top,row*16)};
                }
            }
            foreach(var (point,index) in found)
            {
                // The two freestanding signs between the market columns
                // use the same atlas block as the building.
                if(design==Design.MapMarket && point.Y*16==site.Bottom-16 &&
                   point.X*16>site.Left && point.X*16<site.Right-16)continue;
                // The fence is a continuation of the annex strip. Its
                // two front jambs are separated by an open gate. Leave
                // the telescope and ground out of the building mask.
                if(design==Design.MapCarpenter && point.X*16<site.Left+48 &&
                   point.Y*16>=site.Bottom-80 && !Builder.PatioFence(index))continue;
                cells.TryAdd(point,new(site,sheet.ImageSource,columns,index));
            }
            // The three treads are in Back, below the door action.
            if(design==Design.MapSaloon && map.GetLayer("Back") is { } pavement &&
                Matches(pavement,sheet,628,x,y+1))
                cells.TryAdd((x,y+1),new(site,sheet.ImageSource,columns,628));
            if(townSheet && design==Design.MapMayorHouse && ((x,y) is (58,85) or (59,85)) &&
                map.GetLayer("Back") is { } manorGround)
            {
                // The steps and the soil beneath the separate flower
                // draws belong to Back. Match the actual native tiles.
                foreach(var (tx,ty,tile) in new[]{(58,86,963),(59,86,964),(62,85,732),(61,86,763),(62,86,822),(63,86,822)})
                    if(Matches(manorGround,sheet,tile,tx,ty))
                        cells.TryAdd((tx,ty),new(site,sheet.ImageSource,columns,tile));
            }
            if(design is Design.MapSpa or Design.MapCarpenter)
                RegisterDetails(site,layers,sheet);
            // The garage is a second atlas rectangle without a door
            // action. Its eaves share Front with the tree crowns. Claim
            // only the matching stamps, including the overlapping bay.
            if(design==Design.MapCarpenter && columns==25)
            {
                int left=site.Right/16-1,top=site.Bottom/16-6;
                if(Enumerable.Range(0,36).All(k=>layers.Any(layer=>
                    Matches(layer,sheet,1566+k%6+25*(k/6),left+k%6,top+k/6))))
                    RegisterPart(new(Design.MapCarpenterGarage,left*16,top*16,left*16+96,site.Bottom),
                        layers,sheet,(u,v,tile)=>tile==1566+u+25*v);
            }
            if(siteName=="Forest" && design==Design.MapLeahCabin && sheet.SheetWidth==25)
                RegisterPart(new(Design.MapLeahAnnex,site.Right,site.Top-16,site.Right+48,site.Bottom+16),
                    layers,sheet,LeahAnnexArt.Match);
        }
    }

    void RegisterStreet(MapLayer[] layers,TileSheet sheet)
    {
        bool Present(int x,int y,int frame)=>layers.Any(l=>Matches(l,sheet,frame,x,y));
        var seen=new HashSet<(int,int,int)>();
        foreach(var layer in layers)
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
        {
            if(layer.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet)continue;
            int first=tile.TileIndex;
            var (model,rows)=TownStreet.Column(first);
            if(rows==0 || !seen.Add((x,y,first)) || TownFenceArt.JoinedEnd(first,x,y,Present))continue;
            int row=1;
            while(row<rows && Present(x,y+row,first+32*row))row++;
            if(row==rows)
                RegisterPart(new(first switch {800 or 896=>Design.TownShort,802 or 898=>Design.TownEnd,897=>Design.TownPanel,_=>model},x*16,y*16,(x+1)*16,(y+rows)*16),
                    layers,sheet,(_,dy,index)=>index==first+dy*32);
        }
        // The two play structures share a sheet, but the swing chains
        // must remain open and the slide needs its own sloping support.
        if(Present(14,9,1127) && Present(18,13,1259))
            RegisterPart(new(Design.MapTownSwings,14*16,9*16,19*16,14*16),
                layers,sheet,TownStreet.Playground);
        if(Present(19,9,1132) && Present(23,13,1264))
            RegisterPart(new(Design.MapTownSlide,19*16,9*16,24*16,14*16),
                layers,sheet,(x,y,index)=>TownStreet.Playground(x+5,y,index));
    }

    void RegisterMarket(MapLayer[] layers,TileSheet sheet)
    {
        foreach(var part in MarketArt.Parts)
        {
            int MapY(int index)=>MarketArt.MapTop+index/MarketArt.TextureColumns;
            bool Present(int index)=>layers.Any(layer=>Matches(layer,sheet,index,index%MarketArt.TextureColumns,MapY(index)));
            if(!Present(part.Anchor) || !Present(part.Foot))continue;
            RegisterPart(new(part.Model,part.Left/16*16,(part.Top/16+MarketArt.MapTop)*16,
                (part.Right+15)/16*16,((part.Bottom+15)/16+MarketArt.MapTop)*16),layers,sheet,part.Match);
        }

        var walls=layers[0];
        for(int y=0;y<walls.LayerHeight-1;y++)
        for(int x=0;x<walls.LayerWidth-2;x++)
        {
            bool Lamp(int dx,int dy)=>walls.Tiles[x+dx,y+dy] is { } t && t.TileSheet==sheet &&
                MarketArt.LanternTile(dx,dy,t.TileIndex);
            if(!Lamp(0,0) || !Lamp(1,0) || !Lamp(1,1))continue;
            RegisterPart(new(Design.MarketFloatLantern,x*16,y*16,(x+3)*16,(y+3)*16),
                layers,sheet,MarketArt.LanternTile);
        }
    }

    void RegisterDesert(MapLayer walls,MapLayer[] layers)
    {
        if(walls.LayerWidth>9 && walls.LayerHeight>6 &&
            walls.Tiles[7,3] is {TileIndex:221} crown && crown.TileSheet.SheetWidth==16 &&
            DesertCliff.Sheet(crown.TileSheet.ImageSource))
        {
            var sheet=crown.TileSheet;
            bool complete=true;
            for(int y=0;y<4;y++)
            for(int x=0;x<3;x++)
            {
                int index=221+x+16*y;
                if(DesertArt.CavernTile(x,y,index) && !Matches(walls,sheet,index,7+x,3+y))
                    complete=false;
            }
            if(complete)
                RegisterPart(new(Design.MapDesertCavern,7*16,3*16,10*16,7*16),
                    layers,sheet,DesertArt.CavernTile);
        }
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            if(walls.Tiles[x,y] is not { } foot || foot.TileSheet.SheetWidth!=16 ||
                !foot.TileSheet.ImageSource.Equals("Maps/DesertTiles",StringComparison.OrdinalIgnoreCase) ||
                DesertArt.FromFoot(foot.TileIndex) is not { } part)continue;

            var sheet=foot.TileSheet;
            int top=y+1-part.Rows;
            bool complete=true;
            for(int row=0;row<part.Rows && complete;row++)
            for(int col=0;col<part.Width && complete;col++)
                complete=layers.Any(layer=>Matches(layer,sheet,part.First+col+16*row,x+col,top+row));
            if(!complete)continue;
            RegisterPart(new(part.Model,x*16,top*16,(x+part.Width)*16,(y+1)*16),
                layers,sheet,part.Match);
        }

        // The trunk tile anchors each palm, including palms whose
        // leaves reach into the next camera crop or outside the map.
        var palms=new HashSet<(int X,int Y)>();
        foreach(var layer in layers)
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
        {
            if(layer.Tiles[x,y] is not {TileIndex:177} foot || foot.TileSheet.SheetWidth!=16 ||
                !foot.TileSheet.ImageSource.Equals("Maps/DesertTiles",StringComparison.OrdinalIgnoreCase))
                continue;
            var sheet=foot.TileSheet;
            if(!layers.Any(l=>Matches(l,sheet,161,x,y-1)) || !palms.Add((x,y)))continue;
            RegisterPart(new(Design.MapDesertPalm,(x-1)*16,(y-4)*16,(x+2)*16,(y+1)*16),
                layers,sheet,(col,row,tile)=>tile==112+col+16*row);
        }

    }

    void RegisterIsland(MapLayer[] layers,TileSheet sheet)
    {
        var wreck=new Site(Design.MapWreck,58*16,85*16,76*16,95*16);
        if(layers.Any(layer=>Matches(layer,sheet,1517,71,85)) &&
            layers.Any(layer=>Matches(layer,sheet,1765,63,93)))
        {
            RegisterPart(wreck,layers,sheet,(x,y,tile)=>IslandArt.Matches(wreck.Design,x,y,tile));

            // The stock wreck's second atlas block is exclusively a
            // translucent underwater tint. Let the native water below
            // retain the surface and accept optical reflections.
            for(int y=95;y<=97;y++)
            for(int x=58;x<76;x++)
            {
                int index=x-58+32*(y-48);
                if(layers.Any(layer=>Matches(layer,sheet,index,x,y)))
                    waterPaint[(x,y)]=new(wreck,sheet.ImageSource,32,index);
            }
        }

        var cabin=new Site(Design.MapIslandRuins,74*16,34*16,81*16,42*16);
        if(layers.Any(layer=>Matches(layer,sheet,1024,74,34)) &&
            layers.Any(layer=>Matches(layer,sheet,1187,77,39)))
            RegisterPart(cabin,layers,sheet,(x,y,tile)=>IslandArt.Matches(cabin.Design,x,y,tile));
        else if(layers.Any(layer=>Matches(layer,sheet,999,74,33)) &&
            layers.Any(layer=>Matches(layer,sheet,1194,77,39)))
        {
            cabin=cabin with {Design=Design.MapIslandCabin,Top=33*16};
            RegisterPart(cabin,layers,sheet,(x,y,tile)=>IslandArt.Matches(cabin.Design,x,y,tile));
        }
    }

    void RegisterResort(MapLayer[] layers,TileSheet sheet)
    {
        foreach(var part in ResortArt.Parts)
        {
            if(!layers.Any(layer=>Matches(layer,sheet,part.First,part.X,part.Y)) ||
                !layers.Any(layer=>Matches(layer,sheet,part.Foot,part.X+part.FootColumn,part.Y+part.Rows-1)))
                continue;
            RegisterPart(new(part.Model,part.X*16,part.Y*16,(part.X+part.Columns)*16,(part.Y+part.Rows)*16),
                layers,sheet,part.Match);
        }
    }

    void RegisterRanch(int doorX,int doorY,MapLayer[] layers,TileSheet sheet)
    {
        void Register(Design design,int left,int top,int right,int bottom) =>
            RegisterPart(new(design,(doorX+left)*16,(doorY+top)*16,(doorX+right)*16,(doorY+bottom)*16),
                layers,sheet,(x,y,tile)=>RanchArt.Matches(design,x+left,y+top,tile));
        Register(Design.MapRanchSilo,-9,-8,-6,0);
        Register(Design.MapRanchWing,-5,-6,3,1);
        Register(Design.MapRanchStable,3,-8,13,1);
    }

    void RegisterTheaterCourt(int x,int y,MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        void Court(Design design,int left,int top,int width,int height,Func<int,int,int,bool> ink) =>
            RegisterPart(new(design,left*16,top*16,(left+width)*16,(top+height)*16),layers,sheet,ink);

        if(Matches(walls,sheet,1968,x-11,y-2) && Matches(walls,sheet,1968,x-8,y-2))
            Court(Design.MapTheaterSign,x-11,y-6,4,5,TheaterArt.SignTile);
        if(Matches(walls,sheet,2299,x+7,y+2) && Matches(walls,sheet,2302,x+10,y+2))
            Court(Design.MapLimousine,x+7,y-4,4,7,TheaterArt.CarTile);
        for(int dy=-3;dy<=0;dy++)
        for(int dx=11;dx<=15;dx++)
        {
            if(Matches(walls,sheet,2143,x+dx,y+dy+1) &&
               layers.Any(layer=>Matches(layer,sheet,2111,x+dx,y+dy)))
                Court(Design.MapTrafficCone,x+dx,y+dy,1,2,TheaterArt.ConeTile);
        }
    }

    void RegisterWitchShrines(MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        void Register(Design design,int x,int y,int width,int height)
        {
            RegisterPart(new(design,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,tile)=>SwampArt.ShrineTile(design,u,v,tile));
        }
        if(Matches(walls,sheet,99,2,6) && Matches(walls,sheet,83,2,4))
            Register(Design.MapWitchShrineLeft,1,3,2,4);
        if(Matches(walls,sheet,124,7,5) && Matches(walls,sheet,108,7,3))
            Register(Design.MapWitchShrineCenter,6,3,3,3);
        if(Matches(walls,sheet,96,12,6) && Matches(walls,sheet,80,12,4))
            Register(Design.MapWitchShrineRight,12,3,2,4);
        if(Matches(walls,sheet,70,1,10) && Matches(walls,sheet,79,2,11))
            Register(Design.MapWitchCauldron,1,10,2,2);
    }

    void RegisterSwamp(MapLayer walls,MapLayer[] layers,MapLayer? back,IEnumerable<TileSheet> sheets)
    {
        var sheet=sheets.FirstOrDefault(s=>
            s.SheetWidth==8 && SwampArt.Sheet(s.ImageSource));
        if(sheet==null)return;
        if(Matches(walls,sheet,123,20,20) && Matches(walls,sheet,120,17,20) &&
            layers.Any(layer=>Matches(layer,sheet,80,17,15)))
            RegisterPart(new(Design.MapSwampHut,17*16,15*16,24*16,22*16),
                back!=null?new[]{back}.Concat(layers).ToArray():layers,sheet,SwampArt.HutTile);
        var front=layers.FirstOrDefault(layer=>layer.Id=="Front");
        if(front==null)return;
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            if(Matches(front,sheet,38,x,y) && Matches(front,sheet,39,x+1,y) &&
               Matches(walls,sheet,70,x,y+4) && Matches(walls,sheet,71,x+1,y+4))
                RegisterPart(new(Design.MapSwampTree,x*16,y*16,(x+2)*16,(y+5)*16),
                    layers,sheet,SwampArt.TreeTile);
            if(Matches(walls,sheet,14,x,y) && Matches(walls,sheet,22,x,y+1))
                RegisterPart(new(Design.MapSwampSapling,x*16,y*16,(x+1)*16,(y+2)*16),
                    layers,sheet,SwampArt.SaplingTile);
        }
    }

    void ReadFestivalGround(MapLayer ground,TileSheet sheet)
    {
        for(int y=0;y<ground.LayerHeight;y++)
        for(int x=0;x<ground.LayerWidth;x++)
            if(ground.Tiles[x,y] is { } tile && tile.TileSheet==sheet)
                festivalGround[(x,y)]=new(default,sheet.ImageSource,sheet.SheetWidth,tile.TileIndex);
    }

    internal bool FestivalGround(string texture,int tileX,int tileY,float x,float y,float u,float v,float du,float dv)=>
        festivalGround.TryGetValue((tileX,tileY),out var cell) &&
        Terrain.MatchesBack(texture,cell.Sheet,cell.Columns,cell.Index,x,y,u,v,du,dv);

    void RegisterEggBuffets(MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet sheet)
    {
        for(int y=0;y<front.LayerHeight;y++)
        for(int x=0;x<front.LayerWidth;x++)
        {
            if(front.Tiles[x,y] is not {TileIndex:0 or 72} top || top.TileSheet!=sheet)continue;
            var design=top.TileIndex==72?Design.MapEggSaladBuffet:Design.MapEggPunchBuffet;
            if(!Matches(front,sheet,top.TileIndex+1,x+1,y) ||
                !Matches(walls,sheet,top.TileIndex+64,x,y+2) ||
                !Matches(walls,sheet,128,x,y+4) || !Matches(walls,sheet,129,x+1,y+4))continue;
            RegisterPart(new(design,x*16,y*16,(x+2)*16,(y+5)*16),layers,sheet,
                (u,v,id)=>TownFestivalArt.BuffetTile(design,u,v,id));
        }
    }

    void RegisterFestivalChairs(MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet sheet)
    {
        for(int y=0;y<front.LayerHeight;y++)
        for(int x=0;x<front.LayerWidth;x++)
        {
            if(front.Tiles[x,y] is not {TileIndex:8 or 10} top || top.TileSheet!=sheet ||
                !Matches(walls,sheet,top.TileIndex+32,x,y+1))continue;
            var chair=top.TileIndex==8?Design.MapFestivalChairLeft:Design.MapFestivalChairRight;
            RegisterPart(new(chair,x*16,y*16,(x+1)*16,(y+2)*16),layers,sheet,
                (_,v,tile)=>TownFestivalArt.ChairTile(chair,v,tile));
        }
    }

    void RegisterSpiritFeasts(MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet sheet)
    {
        for(int y=0;y<front.LayerHeight;y++)
        for(int x=0;x<front.LayerWidth;x++)
        {
            if(front.Tiles[x,y] is not {TileIndex:576 or 580} table || table.TileSheet!=sheet ||
                !Matches(front,sheet,table.TileIndex+3,x+3,y) ||
                !Matches(walls,sheet,table.TileIndex+32,x,y+1) ||
                !Matches(walls,sheet,672,x,y+3) || !Matches(walls,sheet,675,x+3,y+3))continue;
            var design=table.TileIndex==576?Design.MapSpiritFeastCarved:Design.MapSpiritFeastHarvest;
            RegisterPart(new(design,x*16,y*16,(x+4)*16,(y+4)*16),layers,sheet,
                (u,v,index)=>TownFestivalArt.BuffetTile(design,u,v,index));
        }
    }

    void RegisterWinterStar(MapLayer walls,MapLayer front,MapLayer upper,MapLayer[] layers,
        TileSheet festival,IEnumerable<TileSheet> sheets)
    {
        var town=sheets.FirstOrDefault(s=>s.SheetWidth==32 &&
            ShoreCatalog.Family(s.ImageSource).Equals("town",StringComparison.OrdinalIgnoreCase));
        bool winterStar=false;
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            if(front.Tiles[x,y] is {TileIndex:758 or 761} table && table.TileSheet==festival &&
                Matches(front,festival,table.TileIndex+2,x+2,y) &&
                Matches(walls,festival,table.TileIndex+32,x,y+1) &&
                Matches(walls,festival,886,x,y+4) && Matches(walls,festival,888,x+2,y+4))
            {
                var feast=table.TileIndex==761?Design.MapWinterFeastRoast:Design.MapWinterFeastPudding;
                RegisterPart(new(feast,x*16,y*16,(x+3)*16,(y+5)*16),layers,festival,
                    (u,v,id)=>TownFestivalArt.BuffetTile(feast,u,v,id));
            }
            if(town==null || !Matches(upper,festival,585,x,y) ||
                !Matches(upper,festival,586,x+1,y) || !Matches(upper,festival,617,x,y+1) ||
                !Matches(walls,town,983,x-1,y+4) || !Matches(walls,town,1017,x+2,y+5))continue;
            var tree=new Site(Design.MapWinterTree,(x-1)*16,y*16,(x+3)*16,(y+6)*16);
            RegisterPart(tree,layers,festival,TownFestivalArt.DecoratedCrown);
            RegisterPart(tree,layers,town,TownFestivalArt.DecoratedBough);
            winterStar=true;
        }
        if(!winterStar)return;
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            if(walls.Tiles[x,y] is not {TileIndex:>=728 and <=731} gift || gift.TileSheet!=festival)
                continue;
            RegisterPart(new(TownFestivalArt.GiftDesign(gift.TileIndex),x*16,y*16,
                (x+1)*16,(y+1)*16),layers,festival,(_,_,index)=>index==gift.TileIndex);
        }
    }

    void RegisterTownFair(MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet sheet)
    {
        bool fair=false;
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            bool Has(int tile,int tx,int ty)=>layers.Any(layer=>Matches(layer,sheet,tile,tx,ty));
            if(Matches(walls,sheet,241,x,y) && Matches(walls,sheet,246,x+5,y) &&
                Has(114,x+1,y-4) && Has(115,x+2,y-4))
            {
                RegisterPart(new(Design.MapFairTent,x*16,(y-4)*16,(x+6)*16,(y+1)*16),
                    layers,sheet,TownFestivalArt.TentTile);
                fair=true;
            }
            if(Matches(walls,sheet,143,x,y) && Matches(walls,sheet,144,x+1,y) &&
                Matches(walls,sheet,176,x+1,y+1) && Matches(front,sheet,111,x,y-1))
                RegisterPart(new(Design.MapFairCabinet,x*16,(y-1)*16,(x+2)*16,(y+2)*16),
                    layers,sheet,TownFestivalArt.CabinetTile);
        }
        if(!fair)return;
        var seen=new HashSet<(int X,int Y,Design Shape)>();
        foreach(var layer in layers)
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
        {
            if(layer.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet)continue;
            var (shape,width,height)=FairDisplayArt.Start(tile.TileIndex);
            if(shape==Design.None || !seen.Add((x,y,shape)))continue;
            int last=tile.TileIndex+width-1+(height-1)*32;
            if(!layers.Any(l=>Matches(l,sheet,last,x+width-1,y+height-1)))continue;
            RegisterPart(new(shape,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,id)=>FairDisplayArt.Tile(tile.TileIndex,u,v,id));
        }
    }

    void RegisterIceFestival(MapLayer walls,MapLayer front,MapLayer upper,MapLayer[] layers,TileSheet sheet)
    {
        void Fit(Design shape,int x,int y,int width,int height)=>
            RegisterPart(new(shape,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,id)=>IceFestivalArt.Tile(shape,u,v,id));
        for(int y=4;y<walls.LayerHeight;y++)
        for(int x=1;x<walls.LayerWidth;x++)
        {
            if(walls.Tiles[x,y] is not {TileIndex:1006} counter || counter.TileSheet!=sheet ||
                !IceFestivalArt.Native(MapAnchors.Anchor(counter)==IceFestivalArt.Merchant,Matches(upper,sheet,877,x-1,y-4)?877:-1,counter.TileIndex))
                continue;
            Fit(Design.MapIceMerchant,x-1,y-4,4,5);
            if(Matches(front,sheet,980,x+3,y-1) && Matches(walls,sheet,1013,x+4,y))
                Fit(Design.MapIceStand,x+2,y-1,3,2);
            FitProps();
            return;
        }
        void FitProps()
        {
            for(int y=0;y<front.LayerHeight;y++)
            for(int x=0;x<front.LayerWidth;x++)
            {
                if(front.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet)continue;
                int index=tile.TileIndex;
                if(index==704 && Matches(front,sheet,707,x+3,y) && Matches(walls,sheet,803,x+3,y+3))
                    Fit(Design.MapIceDome,x,y,4,4);
                if(index is 708 or 710 or 712 && Matches(walls,sheet,index+65,x+1,y+2))
                    Fit(index==708?Design.MapIceMermaid:index==710?Design.MapIceWizard:Design.MapIceCastle,x,y,2,3);
                if(index is >=804 and <=807 && Matches(walls,sheet,index+32,x,y+1))
                    Fit(index==806?Design.MapIceSnowPile:Design.MapIceSnowman,x,y,1,2);
            }
            // The four pieces above each fishing hole are floor paint,
            // even though xTile draws them from its Buildings layer.
            for(int y=0;y<walls.LayerHeight;y++)
            for(int x=0;x<walls.LayerWidth;x++)
                if(walls.Tiles[x,y] is { } tile && tile.TileSheet==sheet && IceFestivalArt.FishingSurface(tile.TileIndex))
                    festivalGround[(x,y)]=new(default,sheet.ImageSource,sheet.SheetWidth,tile.TileIndex);
        }
    }

    void RegisterFlowerFestival(MapLayer walls,MapLayer front,MapLayer upper,MapLayer[] layers,TileSheet sheet)
    {
        void Fit(Design shape,int x,int y,int width,int height)=>
            RegisterPart(new(shape,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,id)=>FlowerFestivalArt.Tile(shape,u,v,id));
        for(int y=4;y<walls.LayerHeight;y++)
        for(int x=1;x<walls.LayerWidth;x++)
        {
            if(walls.Tiles[x,y] is not {TileIndex:140} counter || counter.TileSheet!=sheet ||
                !FlowerFestivalArt.Native(MapAnchors.Anchor(counter)==FlowerFestivalArt.Merchant,Matches(upper,sheet,12,x,y-4)?12:-1,counter.TileIndex))
                continue;
            Fit(Design.MapFlowerStall,x-1,y-4,4,5);
            FitProps();
            return;
        }
        void FitProps()
        {
            for(int y=0;y<front.LayerHeight;y++)
            for(int x=0;x<front.LayerWidth;x++)
            {
                if(front.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet)continue;
                int id=tile.TileIndex;
                if(id==170 && Matches(front,sheet,174,x+4,y) && Matches(walls,sheet,270,x+4,y+3))
                    Fit(Design.MapFlowerBanquet,x,y,5,4);
                if(id==8 && Matches(front,sheet,10,x+2,y) && Matches(walls,sheet,42,x+2,y+1))
                    Fit(Design.MapFlowerPicnic,x,y,3,2);
                if(id==167 && Matches(walls,sheet,199,x,y+1))
                    Fit(Design.MapFlowerBarrel,x,y,1,2);
                if(id==702 && Matches(front,sheet,703,x+1,y) && Matches(walls,sheet,767,x+1,y+2))
                    Fit(Design.MapFlowerTub,x,y,2,3);
            }
            for(int y=0;y<walls.LayerHeight;y++)
            for(int x=0;x<walls.LayerWidth;x++)
                if(Matches(walls,sheet,106,x,y))
                    Fit(Design.MapFlowerBunch,x,y,1,1);
        }
    }

    void RegisterMaze(MapLayer walls,MapLayer front,MapLayer upper,MapLayer back,MapLayer[] layers,TileSheet sheet)
    {
        int Tile(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        int Solid(int x,int y)=>Tile(walls,x,y);
        int Front(int x,int y)=>Tile(front,x,y);
        int Upper(int x,int y)=>Tile(upper,x,y);
        bool shop=false;
        var tower=(-1,-1);
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            if(Solid(x,y)==849 && Upper(x-3,y-6)==654)tower=(x-3,y-7);
            if(Solid(x,y)==140 && MapAnchors.Anchor(walls.Tiles[x,y])=="Shop shop")shop=true;
        }
        if(tower.Item1<0 || !MazeArt.Native(shop,Upper(tower.Item1,tower.Item2+1),Solid(tower.Item1+3,tower.Item2+7)))
            return;
        Maze=true;
        var modeled=new bool[walls.LayerWidth*walls.LayerHeight];
        foreach(var span in MazeArt.Trace(walls.LayerWidth,walls.LayerHeight,Solid,Front,Upper))
        {
            Fit(span.Model,span.X,span.Y,span.Width,span.Height);
            for(int row=0;row<span.Height;row++)
                Array.Fill(modeled,true,(span.Y+row)*walls.LayerWidth+span.X,span.Width);
        }
        foreach(var pen in MazeArt.Pens(walls.LayerWidth,walls.LayerHeight,Solid,Front))
            RegisterPart(new(pen.Model,pen.X*16,pen.Y*16,(pen.X+pen.Width)*16,(pen.Y+pen.Height)*16),
                layers,sheet,(_,_,id)=>MazeArt.PenTile(id));
        Fit(Design.MapMazeWitchHut,tower.Item1,tower.Item2,4,8);
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            if(Upper(x,y)==598 || Front(x,y)==598)
                MazeLights.Add((x*16+8,y*16+8,23));
            if(Solid(x,y)==723 && Solid(x-1,y)==722 && Front(x,y-1)==691 && Front(x-1,y-1)==690)
                MazeLights.Add((x*16,y*16+2,12));
            if((Solid(x,y)==528 || Upper(x,y)==528) && layers.Any(layer=>Matches(layer,sheet,561,x+1,y+1)))
                Fit(Design.MapMazeSpider,x,y,2,2);
            if(MazeArt.Backdrop(Solid(x,y)))
                festivalGround[(x,y)]=new(default,sheet.ImageSource,sheet.SheetWidth,Solid(x,y));
            if(modeled[y*walls.LayerWidth+x] || !MazeArt.Leaf(Tile(back,x,y)))continue;
            int overlay=MazeArt.Leaf(Upper(x,y))?Upper(x,y):Front(x,y);
            if(MazeArt.Leaf(overlay))festivalGround[(x,y)]=new(default,sheet.ImageSource,sheet.SheetWidth,overlay);
        }
        void Fit(Design shape,int x,int y,int width,int height)=>
            RegisterPart(new(shape,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,id)=>MazeArt.Tile(shape,u,v,id));
    }

    void RegisterFestival(MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        void Stand(Design design,int center,int floor,int middle,int foot,int apex,int apexX,int h)
        {
            int left=center-3,top=floor-h+1;
            if(!Matches(walls,sheet,middle,center,floor) || !Matches(walls,sheet,foot,left,floor) ||
                !layers.Any(layer=>Matches(layer,sheet,apex,left+apexX,top)))return;
            RegisterPart(new(design,left*16,top*16,(left+7)*16,(floor+1)*16),layers,sheet,
                (x,y,index)=>FestivalArt.Tile(design,x,y,index));
        }

        Stand(Design.MapFestivalStall,15,41,587,584,363,3,8);
        Stand(Design.MapFestivalStall,26,41,587,584,363,3,8);
        Stand(Design.MapFestivalEggTent,37,13,515,512,259,3,9);
        Stand(Design.MapFestivalKitchen,8,23,1008,1005,783,2,8);
    }

    void RegisterFestivalStreet(MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        void Fit(Design design,int x,int y,int width,int height,int topU,int topV,int topTile,int rootU,int rootV,int rootTile)
        {
            if(!Matches(walls,sheet,rootTile,x+rootU,y+rootV) ||
                !layers.Any(layer=>Matches(layer,sheet,topTile,x+topU,y+topV)))return;
            RegisterPart(new(design,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,tile)=>FestivalStreetArt.Tile(design,u,v,tile));
        }

        Fit(Design.MapFestivalArena,16,2,7,7,3,0,4,3,5,164);
        Fit(Design.MapFestivalAidTent,26,6,5,5,2,0,20,0,4,146);
        Fit(Design.MapFestivalWagon,43,12,6,5,0,0,666,0,4,794);
        Fit(Design.MapFestivalPig,41,14,2,3,0,0,728,0,2,792);
        Fit(Design.MapFestivalCotSide,25,10,3,3,0,0,87,0,2,27);
        Fit(Design.MapFestivalCotFront,28,12,2,4,0,0,24,0,3,126);
    }

    void RegisterTownUpgrades(MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        void Fit(Design design,int x,int y,int width,int height)=>
            RegisterPart(new(design,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,index)=>TownUpgradeArt.Tile(design,u,v,index));

        if(Matches(walls,sheet,1595,72,68) && layers.Any(layer=>Matches(layer,sheet,1336,69,60)))
        {
            Fit(Design.MapPamHouse,69,60,8,9);
            Fit(Design.MapPamPlanter,74,68,1,2);
            Fit(Design.MapPamChair,75,68,1,2);
        }
        if(Matches(walls,sheet,1941,91,50) && layers.Any(layer=>Matches(layer,sheet,1684,90,42)))
        {
            Fit(Design.MapRuinedMarket,90,42,12,10);
            Fit(Design.MapMarketBin,93,50,1,2);
            Fit(Design.MapMarketBin,94,50,1,2);
            Fit(Design.MapMarketClosedSign,97,51,2,1);
        }
        if(Matches(walls,sheet,1964,102,52) && layers.Any(layer=>Matches(layer,sheet,1740,102,45)))
            Fit(Design.MapMarketVan,102,45,4,8);
        if(Matches(walls,sheet,2069,53,67) && layers.Any(layer=>Matches(layer,sheet,2005,53,65)))
        {
            Fit(Design.MapDogHouse,52,65,3,3);
            Fit(Design.MapDogPen,51,65,5,6);
            Fit(Design.MapDogBowl,52,68,1,1);
            Fit(Design.MapDogBowl,54,68,1,1);
        }
    }

    void RegisterWoodland(string location,MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        void Model(Design design,int x,int y,int height)=>
            RegisterPart(new(design,x*16,y*16,(x+7)*16,(y+height)*16),layers,sheet,
                (u,v,tile)=>WoodlandArt.Tile(design,u,v,tile));

        if(location=="Forest")
        {
            if(Matches(walls,sheet,307,56,6) && layers.Any(layer=>Matches(layer,sheet,243,56,2)))
                Model(Design.MapRaccoonStump,53,2,6);
            if(Matches(walls,sheet,314,56,6) && layers.Any(layer=>Matches(layer,sheet,250,56,2)))
                Model(Design.MapRaccoonHouse,53,2,6);
        }
        else if(Matches(walls,sheet,213,16,7) && layers.Any(layer=>Matches(layer,sheet,112,13,1)))
            Model(Design.MapLeoTreehouse,13,1,7);
    }

    void RegisterManorRoom(MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet sheet,TileSheet? extra)
    {
        int Tile(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        if(!ManorRoomArt.Native((x,y)=>Tile(walls,x,y),(x,y)=>Tile(front,x,y)))return;

        RegisterPart(new(Design.MapManorDining,160,80,208,144),layers,sheet,ManorRoomArt.TableTile);
        void Seat(Design shape,int x,int y,int back,int foot)
        {
            if(Tile(walls,x,y+(back>=0?1:0))!=foot || back>=0 && Tile(front,x,y)!=back)return;
            int height=back>=0?2:1;
            RegisterPart(new(shape,x*16,y*16,(x+1)*16,(y+height)*16),layers,sheet,
                (_,row,id)=>id==(row==0 && back>=0?back:foot));
        }
        for(int y=6;y<=7;y++)
        {
            Seat(Design.MapManorSeatLeft,9,y,360,392);
            Seat(Design.MapManorSeatRight,13,y,424,456);
        }
        Seat(Design.MapManorSeatNorth,11,4,489,521);
        Seat(Design.MapManorSeatSouth,12,9,-1,553);

        void Office(Design design,TileSheet atlas,int x,int y,int w,int h)=>
            RegisterPart(new(design,x*16,y*16,(x+w)*16,(y+h)*16),layers,atlas,
                (u,v,id)=>ManorRoomArt.OfficeTile(design,u,v,id));
        // The upper notice is mounted above the ledger and shares its
        // wall depth. Its lower, transparent row sets that wall anchor.
        if(Tile(walls,2,3)==720 && Tile(walls,3,3)==721 && Tile(walls,2,5)==514 &&
            Tile(walls,3,5)==515 && Tile(front,2,4)==414 && Tile(front,3,4)==759)
        {
            Office(Design.MapManorNotice,sheet,2,3,2,2);
            Office(Design.MapManorLedger,sheet,2,4,2,2);
        }
        if(extra!=null)
        {
            if(Matches(front,extra,52,1,3) && Matches(walls,extra,84,1,4) &&
                Matches(walls,extra,111,1,5))Office(Design.MapManorPrize,extra,1,3,1,3);
            if(Matches(front,extra,110,4,3) && Matches(front,extra,77,4,4) &&
                Matches(walls,extra,109,4,5))Office(Design.MapManorLost,extra,4,3,1,3);
            if(Matches(front,extra,1056,17,0) && Matches(front,extra,1153,18,3) &&
                Matches(walls,extra,1155,17,4) && Matches(walls,extra,1156,18,4))
                Bedroom(Design.MapManorHearth,extra,17,0,5);
        }

        void Bedroom(Design shape,TileSheet atlas,int x,int y,int h)=>
            RegisterPart(new(shape,x*16,y*16,(x+2)*16,(y+h)*16),layers,atlas,
                (u,v,id)=>ManorRoomArt.BedroomTile(shape,u,v,id));
        if(Matches(front,sheet,324,21,2) && Matches(front,sheet,391,22,4) &&
            Matches(walls,sheet,320,21,5) && Matches(walls,sheet,321,22,5))
            Bedroom(Design.MapManorBed,sheet,21,2,4);
        if(Matches(front,sheet,554,22,6) && Matches(walls,sheet,587,23,7) &&
            Matches(walls,sheet,618,22,8) && Matches(walls,sheet,619,23,8))
            Bedroom(Design.MapManorSettee,sheet,22,6,3);
    }

    void RegisterSaloon(MapLayer? back,MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet sheet,TileSheet? panel)
    {
        int Tile(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } tile && tile.TileSheet==sheet?tile.TileIndex:-1;
        if(!SaloonArt.Native((x,y)=>Tile(walls,x,y),(x,y)=>Tile(front,x,y)))return;
        Saloon=true;
        var wallArt=back==null?layers:new[]{back}.Concat(layers).ToArray();
        foreach(var part in SaloonArt.Walls.Concat(SaloonArt.Furniture))
        {
            var site=new Site(part.Model,part.X*16,part.Y*16,(part.X+part.W)*16,(part.Y+part.H)*16);
            var art=part.Model==Design.MapSaloonWall?wallArt:layers;
            RegisterPart(site,art,sheet,(u,v,id)=>SaloonArt.Tile(part.Model,id,false) &&
                !(part.Model==Design.MapSaloonWall && id==829 && part.X+u==19 && part.Y+v==16));
            if(panel!=null)RegisterPart(site,art,panel,(_,_,id)=>SaloonArt.Tile(part.Model,id,true));
        }
        // These are the same cutaway trims used in the Guild. Join each
        // straight native run and stop wherever the authored doors break it.
        for(int x=0;x<front.LayerWidth;x++)
        for(int y=0;y<front.LayerHeight;)
        {
            int start=y++,id=Tile(front,x,start);
            if(id is not (64 or 68))continue;
            while(y<front.LayerHeight && Tile(front,x,y)==id)y++;
            if(y-start<2)continue;
            var model=id==64?Design.MapGuildLeftWall:Design.MapGuildRightWall;
            RegisterPart(new(model,x*16,start*16,(x+1)*16,y*16),layers,sheet,(_,_,index)=>index==id);
        }
        for(int y=3;y<front.LayerHeight-1;y++)
        for(int x=1;x<front.LayerWidth-1;x++)
        {
            int tile=Tile(front,x,y);
            if(tile==854 && Tile(walls,x,y+1)==886)
                RegisterPart(new(Design.MapSaloonStool,x*16,y*16,(x+1)*16,(y+2)*16),
                    layers,sheet,(_,v,id)=>id==854+32*v);
            if(tile==1297 && Tile(front,x+1,y)==1298 &&
                Tile(walls,x,y+1)==887 && Tile(walls,x+1,y+1)==888)
                RegisterPart(new(Design.MapGuildTable,x*16,y*16,(x+2)*16,(y+2)*16),
                    layers,sheet,(u,v,id)=>id==(v==0?1297:887)+u);
        }
        for(int y=4;y<=9;y++)
        for(int x=28;x<=36;x++)
        {
            int id=Tile(front,x,y);
            if(id==1327 && Tile(front,x+1,y)==1328 && Tile(walls,x,y+1)==1359 &&
                Tile(walls,x+1,y+1)==1360)
                RegisterPart(new(Design.MapGuildBarrel,x*16,y*16,(x+2)*16,(y+2)*16),
                    layers,sheet,(u,v,index)=>GuildArt.Tile(Design.MapGuildBarrel,u,v,index));
            if(id==1335 && Tile(walls,x,y+1)==1367)
                RegisterPart(new(Design.MapGuildKeg,x*16,y*16,(x+1)*16,(y+2)*16),
                    layers,sheet,(_,v,index)=>index==1335+v*32);
        }
    }

    void RegisterAnimalRoom(MapLayer walls,MapLayer front,MapLayer? floor,MapLayer[] layers,TileSheet sheet)
    {
        int width=walls.LayerWidth,height=walls.LayerHeight;
        int Tile(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        int Wall(int x,int y)=>Tile(walls,x,y);
        int Front(int x,int y)=>Tile(front,x,y);
        if(!AnimalRoomArt.Native(width,height,Wall,Front))return;
        int trough=height==15?7:5;
        int end=AnimalRoomArt.TroughEnd(trough,width,x=>Wall(x,2));
        if(end<0)return;
        AnimalRoom=true;
        void Fit(Design model,int x,int y,int w,int h,Func<int,int,int,bool> ink)=>
            RegisterPart(new(model,x*16,y*16,(x+w)*16,(y+h)*16),layers,sheet,ink);
        // RoomPerimeter owns the walls independently of the fixtures.
        // Do not stencil a second, shorter wall from the trough or sill.
        var bay=Wall(trough+1,2)==49?Design.MapAnimalAutoTrough:Design.MapAnimalTrough;
        var feedLayers=floor==null?layers:layers.Append(floor).ToArray();
        RegisterPart(new(bay,trough*16,32,(end+1)*16,64),feedLayers,sheet,
            (col,row,id)=>row==0?AnimalRoomArt.TroughTile(id):col>0 && col<end-trough && id==33);
        for(int y=1;y<height;y++)
        for(int x=1;x<width-1;x++)
        {
            int upper=Front(x,y),lower=Wall(x,y+1),current=Wall(x,y);
            if(upper==64 && Front(x,y+1)==68 && Wall(x,y+2)==72)
                Fit(Design.MapAnimalBeam,x,y,1,3,(_,row,id)=>id==64+row*4);
            if(upper==71 && lower==75)
                Fit(Design.MapAnimalBarrel,x,y,1,2,(_,row,id)=>id==71+row*4);
            if(upper==69 && Front(x+1,y)==70 && lower==73 && Wall(x+1,y+1)==74)
                Fit(Design.MapAnimalBasin,x,y,2,2,(col,row,id)=>id==69+row*4+col);
            if(upper==38 && Front(x+1,y)==39 && lower==42 && Wall(x+1,y+1)==43)
                Fit(Design.MapAnimalPen,x,y,2,2,(col,row,id)=>id==38+row*4+col);
            if(upper==58 && lower==62)
                Fit(Design.MapAnimalWood,x,y,1,2,(_,row,id)=>id==58+row*4);
            if(current==59 && lower==63)
                Fit(Design.MapAnimalTools,x,y,1,2,(_,row,id)=>id==59+row*4);
            if(current==57)Fit(Design.MapAnimalBucket,x,y,1,1,(_,_,id)=>id==57);
            if(y==3 && (x==trough && current is 32 or 40 || x==end && current is 34 or 41))
                Fit(AnimalRoomArt.EndPiece(current),x,y,1,1,(_,_,id)=>id==current);
        }
    }

    void RegisterScienceRoom(MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet primary,TileSheet secondary)
    {
        int Tile(MapLayer layer,TileSheet sheet,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        int Wall(int x,int y)=>Tile(walls,primary,x,y);
        int Front(int x,int y)=>Tile(front,primary,x,y);
        if(!ScienceRoomArt.Native(Wall,Front,(x,y)=>Tile(front,secondary,x,y)))return;
        ScienceRoom=true;
        // Register fixtures first when a compound map tile shares the
        // same address as wall trim. Each atlas sample has one owner.
        foreach(var part in ScienceRoomArt.Sites.OrderBy(p=>p.Model==Design.MapScienceWalls))
        {
            var site=new Site(part.Model,part.X*16,part.Y*16,(part.X+part.Width)*16,(part.Y+part.Height)*16);
            RegisterPart(site,layers,primary,(_,_,id)=>Array.IndexOf(part.Native,id)>=0);
            if(part.Extra.Length>0)RegisterPart(site,layers,secondary,(_,_,id)=>Array.IndexOf(part.Extra,id)>=0);
        }
        for(int x=0;x<front.LayerWidth;x++)
        for(int y=0;y<front.LayerHeight;)
        {
            int first=y++,side=Side(Front(x,first));
            if(side==0)continue;
            while(y<front.LayerHeight && Side(Front(x,y))==side)y++;
            if(y-first<2)continue;
            Fit(side<0?Design.MapGuildLeftWall:Design.MapGuildRightWall,x,first,y-first,(_,_,id)=>Side(id)==side);
        }
        for(int y=1;y<walls.LayerHeight-1;y++)
        for(int x=1;x<walls.LayerWidth-1;x++)
        {
            int top=Front(x,y),low=Wall(x,y+1);
            if(top is 682 or 683 && low is 714 or 715)
                Fit(Design.MapScienceSeat,x,y,2,(_,row,id)=>id==(row==0?top:low));
            else if(top is 812 or 854 && low is 844 or 886)
                Fit(Design.MapScienceSeat,x,y,2,(_,row,id)=>id==(row==0?top:low));
        }
        void Fit(Design shape,int x,int y,int rows,Func<int,int,int,bool> ink)=>
            RegisterPart(new(shape,x*16,y*16,(x+1)*16,(y+rows)*16),layers,primary,ink);
        static int Side(int tile)=>tile switch{64 or 2152=>-1,68 or 2153=>1,_=>0};
    }

    void RegisterShopRoom(bool clinic,MapLayer? back,MapLayer walls,MapLayer front,MapLayer[] layers,
        TileSheet sheet,TileSheet? panel)
    {
        int Tile(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        int Wall(int x,int y)=>Tile(walls,x,y);
        int Front(int x,int y)=>Tile(front,x,y);
        if(clinic?!ShopRoomArt.ClinicNative(Wall,Front):!ShopRoomArt.StoreNative(Wall,Front))return;
        ShopRoom=true;
        var backdrop=back==null?layers:new[]{back}.Concat(layers).ToArray();
        foreach(var part in clinic?ShopRoomArt.Clinic:ShopRoomArt.GeneralStore)
        {
            var site=new Site(part.Shape,part.X*16,part.Y*16,(part.X+part.W)*16,(part.Y+part.H)*16);
            var art=ShopRoomArt.Rear(part.Shape)?backdrop:layers;
            RegisterPart(site,art,sheet,(_,_,id)=>ShopRoomArt.Tile(part.Shape,id,false));
            if(panel!=null)RegisterPart(site,art,panel,(_,_,id)=>ShopRoomArt.Tile(part.Shape,id,true));
        }
        RegisterShopSides(front,layers,clinic?panel:sheet,clinic);
        if(!clinic)return;
        for(int x=11;x<=15;x++)
        for(int y=14;y<=18;y++)
        {
            int top=Front(x,y),baseTile=Wall(x,y+1);
            if(top is not (810 or 811 or 812) || baseTile is not (842 or 843 or 874))continue;
            RegisterPart(new(Design.MapClinicSeat,x*16,y*16,(x+1)*16,(y+2)*16),
                layers,sheet,(_,v,index)=>index==(v==0?top:baseTile));
        }
    }

    void RegisterShopSides(MapLayer front,MapLayer[] layers,TileSheet? sheet,bool clinic)
    {
        if(sheet==null)return;
        int left=clinic?888:64,right=clinic?892:68;
        int Art(int x,int y)=>front.Tiles[x,y] is { } tile && tile.TileSheet==sheet?tile.TileIndex:-1;
        for(int x=0;x<front.LayerWidth;x++)
        for(int y=0;y<front.LayerHeight;)
        {
            int first=y++,id=Art(x,first);
            if(id!=left && id!=right)continue;
            while(y<front.LayerHeight && Art(x,y)==id)y++;
            if(y-first<2)continue;
            var kind=id==left?Design.MapGuildLeftWall:Design.MapGuildRightWall;
            RegisterPart(new(kind,x*16,first*16,(x+1)*16,y*16),layers,sheet,(_,_,index)=>index==id);
        }
    }

    void RegisterGlassRoom(MapLayer walls,MapLayer front,MapLayer back,MapLayer[] layers,TileSheet sheet)
    {
        int Tile(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        int Wall(int x,int y)=>Tile(walls,x,y);
        int Front(int x,int y)=>Tile(front,x,y);
        if(!GlassRoomArt.Native(walls.LayerWidth,walls.LayerHeight,Wall,Front))return;
        GlassRoom=true;
        var withBack=new[]{back}.Concat(layers).ToArray();
        void Fit(Design shape,int x,int y,int w,int h,Func<int,bool> ink,bool behind=false)=>
            RegisterPart(new(shape,x*16,y*16,(x+w)*16,(y+h)*16),behind?withBack:layers,sheet,(_,_,id)=>ink(id));
        // The pane behind the basin is on Back. The beveled bays start
        // on Front and continue on Buildings. The remaining perimeter
        // is a connected cutaway, registered by InteriorBuilder.
        Fit(Design.MapGlassRear,2,0,16,7,GlassRoomArt.Rear,true);
        Fit(Design.MapGlassLeft,1,0,1,8,GlassRoomArt.LeftBay);
        Fit(Design.MapGlassRight,18,0,1,8,GlassRoomArt.RightBay);
        for(int y=1;y<walls.LayerHeight-1;y++)
        for(int x=1;x<walls.LayerWidth-1;x++)
        {
            if(Front(x,y)==1950 && Front(x+1,y)==1951 && Wall(x,y+1)==1982 && Wall(x+1,y+1)==1983)
                Fit(Design.MapGlassPlanter,x,y,2,2,id=>id is 1950 or 1951 or 1982 or 1983);
        }
        Fit(Design.MapAnimalBasin,9,6,2,2,GlassRoomArt.Basin);
        Fit(Design.MapGlassHose,8,7,1,1,id=>id==2111);
        // Front leaves and Buildings roots must use the same support.
        if(Front(18,6)==1136 && Front(18,7)==1168 && Wall(18,8)==1200)
            Fit(Design.MapGlassPalm,18,6,1,3,id=>id is 1136 or 1168 or 1200);
        if(Front(14,6)==503 && Wall(14,7)==535)
            Fit(Design.MapGlassFlower,14,6,1,2,id=>id is 503 or 535);
        for(int y=8;y<=22;y++)
        foreach(int x in new[]{1,18})
        {
            if(Wall(x,y)==1919)Fit(Design.MapGlassPot,x,y,1,1,id=>id==1919);
            if(Wall(x,y) is 432 or 433 or 434)Fit(Design.MapGlassSprout,x,y,1,1,id=>id is 432 or 433 or 434);
        }
        for(int y=9;y<=20;y++)
        for(int x=3;x<=16;x++)
            if((x is 3 or 16 || y is 9 or 20) && Tile(back,x,y) is 2078 or 1885 or 2079 or 2106)
                Fit(Design.MapGlassEdging,x,y,1,1,id=>id is 2078 or 1885 or 2079 or 2106,true);
        Fit(Design.MapGlassShelf,4,6,2,2,id=>id is 1886 or 1918 or 1919);
        Fit(Design.MapAnimalBarrel,15,6,1,2,id=>id is 1335 or 1367);
    }

    void RegisterTradeRoom(bool fish,MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet primary,TileSheet extra)
    {
        int Tile(MapLayer layer,TileSheet sheet,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        if(!TradesRoomArt.Native(fish,(x,y)=>Tile(walls,primary,x,y),(x,y)=>Tile(front,primary,x,y),
            (x,y)=>Tile(front,extra,x,y)))return;
        TradeRoom=true;
        FishInterior=fish;
        foreach(var part in (fish?TradesRoomArt.Fish:TradesRoomArt.Smith).OrderBy(p=>p.Model==Design.MapTradeWall))
        {
            var site=new Site(part.Model,part.X*16,part.Y*16,(part.X+part.Width)*16,(part.Y+part.Height)*16);
            RegisterPart(site,layers,primary,(x,y,id)=>Array.IndexOf(part.Native,id)>=0 ||
                part.Model==Design.MapTradeForge && TradesRoomArt.ForgeFlame(x,y,id));
            if(part.Extra.Length>0)RegisterPart(site,layers,extra,(_,_,id)=>Array.IndexOf(part.Extra,id)>=0);
        }
        int Side(int x,int y)
        {
            int id=Tile(front,primary,x,y);
            if(id<0)id=Tile(walls,primary,x,y);
            return SideTile(id);
        }
        for(int x=0;x<front.LayerWidth;x++)
        for(int y=0;y<front.LayerHeight;)
        {
            int start=y++,side=Side(x,start);
            if(side==0)continue;
            while(y<front.LayerHeight && Side(x,y)==side)y++;
            if(y-start<2)continue;
            var shape=side<0?Design.MapGuildLeftWall:Design.MapGuildRightWall;
            RegisterPart(new(shape,x*16,start*16,(x+1)*16,y*16),layers,primary,(_,_,id)=>SideTile(id)==side);
        }
        static int SideTile(int id)=>id switch{64 or 2152=>-1,68 or 2153=>1,_=>0};
    }

    void RegisterWizardRoom(bool basement,MapLayer? back,MapLayer walls,MapLayer front,MapLayer[] layers,
        TileSheet main,TileSheet extra)
    {
        int Tile(MapLayer layer,int x,int y,TileSheet sheet)=>(uint)x<layer.LayerWidth &&
            (uint)y<layer.LayerHeight && layer.Tiles[x,y] is { } tile && tile.TileSheet==sheet
            ?tile.TileIndex:-1;
        if(!WizardRoomArt.Native(basement,(x,y)=>Tile(walls,x,y,main),(x,y)=>Tile(front,x,y,main)))return;
        WizardRoom=true;
        var trimLayer=basement?walls:front;
        var trimSheet=basement?main:extra;
        for(int x=0;x<trimLayer.LayerWidth;x++)
        for(int y=0;y<trimLayer.LayerHeight;)
        {
            int start=y++,side=WizardRoomArt.Side(Tile(trimLayer,x,start,trimSheet),basement);
            if(side==0)continue;
            while(y<trimLayer.LayerHeight && WizardRoomArt.Side(Tile(trimLayer,x,y,trimSheet),basement)==side)y++;
            if(y-start<2)continue;
            var trim=side<0?Design.MapWizardRoomLeftTrim:
                basement?Design.MapWizardRoomBasementRightTrim:Design.MapWizardRoomRightTrim;
            RegisterPart(new(trim,x*16,start*16,(x+1)*16,y*16),layers,trimSheet,
                (_,_,index)=>WizardRoomArt.Side(index,basement)==side);
        }
        if(basement && back!=null && Tile(back,3,1,main)==1403 && Tile(back,3,2,main)==1435 &&
            Tile(walls,2,3,main)==1468 && Tile(front,2,6,main)==165)
        {
            // The visible plank wall seats at source row 64. Its left
            // and right returns are separate from this straight course.
            WizardBasementWall=true;
            RegisterPart(new(Design.MapWizardRoomBasementWall,WizardRoomArt.BasementWallLeft,0,
                WizardRoomArt.BasementWallRight,WizardRoomArt.BasementWallFoot),
                new[]{back}.Concat(layers).ToArray(),main,(_,row,index)=>WizardRoomArt.BasementWallTile(row,index));
            RegisterPart(new(Design.MapWizardRoomBasementFront,32,96,288,112),
                layers,main,(_,_,index)=>index==165);
        }
        foreach(var part in basement?WizardRoomArt.Basement:WizardRoomArt.Tower)
        {
            var site=new Site(part.Model,part.X*16,part.Y*16,(part.X+part.Width)*16,(part.Y+part.Height)*16);
            if(part.Main.Length!=0)RegisterPart(site,layers,main,(_,_,index)=>Array.IndexOf(part.Main,index)>=0);
            if(part.Extra.Length!=0)RegisterPart(site,layers,extra,(_,_,index)=>Array.IndexOf(part.Extra,index)>=0);
        }
    }

    void RegisterCenterRoom(MapLayer? back,MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet sheet)
    {
        int Tile(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        int Wall(int x,int y)=>Tile(walls,x,y);
        int Front(int x,int y)=>Tile(front,x,y);
        var layout=CenterRoomArt.Resolve(Wall,Front);
        if(layout==CenterRoomArt.Layout.Unrecognized)return;
        Center=layout;
        var backdrop=back==null?layers:new[]{back}.Concat(layers).ToArray();
        var sites=layout==CenterRoomArt.Layout.Warehouse
            ?CenterRoomArt.Common:CenterRoomArt.Common.Concat(CenterRoomArt.HallFurniture);
        foreach(var part in sites)
        {
            var site=new Site(part.Model,part.X*16,part.Y*16,(part.X+part.W)*16,(part.Y+part.H)*16);
            RegisterPart(site,part.Model==Design.MapCenterRear?backdrop:layers,
                sheet,(_,_,index)=>CenterRoomArt.Tile(part.Model,index,layout));
        }
        if(layout!=CenterRoomArt.Layout.Warehouse)return;
        int CrateArt(int x,int y)
        {
            int a=Front(x,y);
            return CenterRoomArt.CrateTop(a)?a:Wall(x,y);
        }
        bool Base(int x,int y,int tile)=>Wall(x,y+1)==tile+32 || Front(x,y+1)==tile+32;
        for(int y=0;y<front.LayerHeight-1;y++)
        for(int x=0;x<front.LayerWidth;x++)
        {
            int a=CrateArt(x,y);
            if(!CenterRoomArt.CrateTop(a) || !Base(x,y,a))continue;
            int b=CrateArt(x+1,y);
            bool wide=CenterRoomArt.Paired(a,b) && Base(x+1,y,b);
            var model=wide?Design.MapCenterPallet:Design.MapCenterCrate;
            RegisterPart(new(model,x*16,y*16,(x+(wide?2:1))*16,(y+2)*16),
                layers,sheet,(u,v,index)=>index==(u==0?a:b)+v*32);
            if(wide)x++;
        }
    }

    void RegisterFieldOffice(MapLayer back,MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        int Wall(int x,int y)=>(uint)x<walls.LayerWidth && (uint)y<walls.LayerHeight &&
            walls.Tiles[x,y] is { } tile && tile.TileSheet==sheet?tile.TileIndex:-1;
        if(!FieldOfficeArt.Native(Wall))return;
        FieldOffice=true;
        var all=new[]{back}.Concat(layers).ToArray();
        void Fit(Design design,int x,int y,int width,int height)
        {
            var site=new Site(design,x*16,y*16,(x+width)*16,(y+height)*16);
            RegisterPart(site,all,sheet,(u,v,index)=>FieldOfficeArt.Tile(design,u,v,index));
        }
        Fit(Design.MapFieldTable,3,5,3,3);
        Fit(Design.MapFieldDesk,7,5,3,3);
        Fit(Design.MapFieldCabinet,1,5,1,3);
        Fit(Design.MapFieldPot,1,4,1,1);
        Fit(Design.MapFieldPot,8,4,1,1);
        Fit(Design.MapFieldFoliage,1,8,2,2);
        Fit(Design.MapFieldSurvey,4,3,2,1);
        Fit(Design.MapFieldPlaque,2,2,2,2);
        Fit(Design.MapFieldPlaque,6,2,2,2);
        Fit(Design.MapFieldCanvas,0,0,10,5);
    }

    void RegisterRailStation(MapLayer back,MapLayer walls,MapLayer roof,MapLayer[] layers,
        TileSheet sheet,TileSheet? details)
    {
        int Tile(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } tile && tile.TileSheet==sheet?tile.TileIndex:-1;
        bool platform=RailStationArt.Native((x,y)=>Tile(roof,x,y),(x,y)=>Tile(walls,x,y));
        bool west=Tile(roof,4,39)==427 && Tile(roof,4,43)==527 && Tile(walls,5,42)==503;
        bool east=Tile(roof,65,39)==648 && Tile(roof,65,43)==748 && Tile(walls,64,42)==722;
        // The seal is removed when the passage opens. Do not infer it
        // from the neighbouring stone or from the platform roof.
        bool seal=Tile(walls,54,35)==287 && layers.Any(l=>l.Id=="Front" && Tile(l,54,34)==262);
        RailStation=platform || west || east || seal;
        var all=new[]{back}.Concat(layers).ToArray();
        void Fit(Design design,int x,int y,int width,int height,TileSheet atlas)
        {
            var site=new Site(design,x*16,y*16,(x+width)*16,(y+height)*16);
            RegisterPart(site,all,atlas,(u,v,index)=>RailStationArt.Tile(design,u,v,index));
        }
        if(west)Fit(Design.MapRailWestArch,3,39,4,7,sheet);
        if(east)Fit(Design.MapRailEastArch,63,39,4,7,sheet);
        if(seal)Fit(Design.MapRailSeal,54,34,1,2,sheet);
        if(!platform)return;
        Fit(Design.MapStationCanopy,33,37,18,6,sheet);
        Fit(Design.MapStationBench,38,40,3,1,sheet);
        Fit(Design.MapStationChair,45,39,1,2,sheet);
        Fit(Design.MapStationSignal,32,37,1,2,sheet);
        if(details!=null && Matches(walls,details,25,28,36) && Matches(walls,details,26,29,36))
            Fit(Design.MapStationDropBox,28,35,2,2,details);
    }

    void RegisterMuseum(MapLayer? back,MapLayer walls,MapLayer front,MapLayer[] layers,TileSheet sheet,TileSheet? panel)
    {
        int Native(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } tile && tile.TileSheet==sheet?tile.TileIndex:-1;
        if(!MuseumArt.Native((x,y)=>Native(walls,x,y),(x,y)=>Native(front,x,y)))return;
        Museum=true;
        foreach(var p in MuseumArt.Displays.Concat(MuseumArt.Fixtures))
            RegisterPart(new(p.Shape,p.X*16,p.Y*16,(p.X+p.Width)*16,(p.Y+p.Height)*16),
                layers,sheet,(_,_,index)=>MuseumArt.Tile(p.Shape,index));
        var art=back==null?layers:new[]{back}.Concat(layers).ToArray();
        foreach(var p in MuseumArt.Walls)
        {
            var site=new Site(p.Shape,p.X*16,p.Y*16,(p.X+p.Width)*16,(p.Y+p.Height)*16);
            RegisterPart(site,art,sheet,(_,_,tile)=>MuseumArt.WallTile(p.Shape,false,tile));
            if(panel!=null)RegisterPart(site,art,panel,(_,_,tile)=>MuseumArt.WallTile(p.Shape,true,tile));
        }
    }

    void RegisterGuild(MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        int Wall(int x,int y)=>(uint)x<walls.LayerWidth && (uint)y<walls.LayerHeight &&
            walls.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        if(!GuildArt.Native(Wall))return;
        Guild=true;
        void Fit(Design design,int x,int y,int width,int height)
        {
            var site=new Site(design,x*16,y*16,(x+width)*16,(y+height)*16);
            RegisterPart(site,layers,sheet,(u,v,index)=>GuildArt.Tile(design,u,v,index));
        }
        foreach(var (x,index,side) in new[]{(0,64,Design.MapGuildLeftWall),(walls.LayerWidth-1,68,Design.MapGuildRightWall)})
        for(int y=1;y<walls.LayerHeight;)
        {
            int top=y++;
            if(Wall(x,top)!=index)continue;
            while(y<walls.LayerHeight && Wall(x,y)==index)y++;
            if(y-top>=3)Fit(side,x,top,1,y-top);
        }
        Fit(Design.MapGuildHearth,9,7,2,5);
        Fit(Design.MapGuildCounter,2,11,5,2);
        Fit(Design.MapGuildCabinet,5,3,2,2);
        Fit(Design.MapGuildShelf,7,2,3,3);
        foreach(var (x,y) in new[]{(11,14),(1,16)})Fit(Design.MapGuildBarrel,x,y,2,2);
        foreach(var (x,y) in new[]{(12,13),(1,15)})Fit(Design.MapGuildKeg,x,y,1,1);
        foreach(var (x,y) in new[]{(2,4),(2,13),(11,16),(9,17),(11,18)})
            Fit(Design.MapGuildStool,x,y,1,1);
        Fit(Design.MapGuildTable,10,16,2,2);
    }

    void RegisterSummit(MapLayer walls,MapLayer back,MapLayer[] layers,TileSheet sheet)
    {
        int At(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        if(!SummitArt.Native((x,y)=>At(walls,x,y),(x,y)=>At(back,x,y)))return;
        Summit=true;
        RegisterPart(new(Design.MapSummitSeat,10*16,14*16,13*16,15*16),layers,sheet,
            (x,y,index)=>y==0 && index==157+x);
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            int index=At(walls,x,y);
            var model=SummitArt.Prop(index);
            if(model==Design.None)continue;
            RegisterPart(new(model,x*16,y*16,(x+1)*16,(y+1)*16),layers,sheet,
                (u,v,tile)=>u==0 && v==0 && tile==index);
        }
    }

    void RegisterDungeon(MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        bool standard=DungeonArt.Sheet(sheet.ImageSource);
        for(int y=0;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            if(walls.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet)continue;
            if(!standard && tile.TileIndex!=173)continue;
            if(tile.TileIndex is >=4 and <=6 && y+4<=walls.LayerHeight)
            {
                int cap=tile.TileIndex;
                if(Enumerable.Range(1,3).All(row=>walls.Tiles[x,y+row] is { } piece &&
                    piece.TileSheet==sheet && DungeonArt.Timber(cap,row,piece.TileIndex)))
                {
                    bool bell=layers.Any(layer=>Matches(layer,sheet,51,x,y+1));
                    RegisterPart(new(bell?Design.MapDungeonBell:Design.MapDungeonTimber,x*16,y*16,(x+1)*16,(y+4)*16),
                        layers,sheet,(u,v,index)=>u==0 && (DungeonArt.Timber(cap,v,index) || bell && v==1 && index==51));
                }
                continue;
            }
            int rows=tile.TileIndex switch {67=>4,48 or 80=>3,173=>1,_=>0};
            if(rows==0 || y+rows>walls.LayerHeight)continue;
            var design=tile.TileIndex switch {67=>Design.MapDungeonLadder,48 or 80=>Design.MapDungeonElevator,_=>Design.MapMineHatch};
            if(design!=Design.MapMineHatch && !Enumerable.Range(0,rows).All(row=>
                walls.Tiles[x,y+row] is { } cell && cell.TileSheet==sheet &&
                DungeonArt.Tile(design,row,cell.TileIndex)))continue;
            RegisterPart(new(design,x*16,y*16,(x+1)*16,(y+rows)*16),layers,sheet,
                (u,v,index)=>u==0 && (design==Design.MapMineHatch?index==173:DungeonArt.Tile(design,v,index)));
        }
    }

    void RegisterTunnel(MapLayer walls,MapLayer back,MapLayer front,MapLayer[] layers,TileSheet sheet)
    {
        int At(MapLayer layer,int x,int y)=>(uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        if(!TunnelArt.NativeTunnel((x,y)=>At(back,x,y),(x,y)=>At(walls,x,y),(x,y)=>At(front,x,y)))return;
        Tunnel=true;
        for(int x=0;x<front.LayerWidth;x++)
            if(At(front,x,4)==1655)
                RegisterPart(new(Design.MapTunnelLamp,x*16,4*16,(x+1)*16,TunnelArt.NorthFoot),layers,sheet,
                    (u,v,i)=>u==0 && v==0 && i==1655);
        if(At(walls,17,5)==1706)
            RegisterPart(new(Design.MapTunnelPanel,17*16,5*16,18*16,TunnelArt.NorthFoot),layers,sheet,
                (u,v,i)=>u==0 && v==0 && i==1706);
        if(At(walls,6,11)==1682 && At(walls,6,12)==1707)
            RegisterPart(new(Design.MapTunnelOutlet,6*16,11*16,7*16,13*16),layers,sheet,
                (u,v,i)=>u==0 && (v,i) is (0,1682) or (1,1707));
    }

    bool RegisterSewer(MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        int Wall(int x,int y)=>(uint)x<walls.LayerWidth && (uint)y<walls.LayerHeight &&
            walls.Tiles[x,y] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
        if(!SewerArt.Native(Wall))return false;
        void Fit(Design design,int x,int y,int width,int height)=>
            RegisterPart(new(design,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,index)=>SewerArt.Tile(design,u,v,index));
        Fit(Design.MapSewerGrate,7,1,2,2);
        Fit(Design.MapSewerGrate,36,2,2,2);
        Fit(Design.MapSewerIdol,7,19,2,2);
        Fit(Design.MapSewerArch,2,16,3,4);
        Fit(Design.MapSewerLadder,16,8,1,3);
        Fit(Design.MapSewerSconce,24,18,1,1);
        foreach(var (x,y) in new[]{(29,14),(33,14),(29,18),(33,18)})
            Fit(Design.MapSewerCap,x,y,1,2);
        return true;
    }

    void RegisterMineLobby(MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        void Fit(Design design,int x,int y,int width,int height)=>
            RegisterPart(new(design,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,index)=>MineLobbyArt.Tile(design,u,v,index));
        if(Matches(walls,sheet,112,17,3) && Matches(walls,sheet,96,17,2))
            Fit(Design.MapMineElevator,16,1,2,3);
        if(Matches(walls,sheet,4,41,2) && Matches(walls,sheet,54,44,5))
            Fit(Design.MapMineHoist,41,2,4,4);
        if(Matches(walls,sheet,130,68,4) && Matches(walls,sheet,163,69,6))
            Fit(Design.MapMineBoarded,68,4,2,3);
        if(Matches(walls,sheet,195,11,10) && Matches(walls,sheet,224,12,10))
            Fit(Design.MapMineCart,11,9,2,2);
        Fit(Design.MapMineHatch,23,9,1,1);
        Fit(Design.MapMineHatch,67,9,1,1);
        Fit(Design.MapMineSupply,41,6,1,1);
        Fit(Design.MapMineSupply,45,7,1,1);
        Fit(Design.MapMineCrate,42,6,1,1);
        Fit(Design.MapMineCoal,44,6,1,1);
    }

    void RegisterBeachPier(MapLayer back,MapLayer walls,MapLayer[] layers,TileSheet sheet)
    {
        int Board(int x,int y)=>(uint)x<back.LayerWidth && (uint)y<back.LayerHeight &&
            back.Tiles[x,y] is { } b && b.TileSheet==sheet?b.TileIndex:-1;
        // The atlas and local stamp pairs authenticate the props independently.
        // A changed water tile at a pier cannot invalidate a distant crown.
        void Fit(Design design,int x,int y,int width,int height)=>
            RegisterPart(new(design,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,index)=>BeachPierArt.Accessory(design,u,v,index));
        for(int y=1;y<walls.LayerHeight;y++)
        for(int x=0;x<walls.LayerWidth;x++)
        {
            if(walls.Tiles[x,y] is not { } cell || cell.TileSheet!=sheet)continue;
            var trim=BeachPierArt.Trim(cell.TileIndex);
            if(trim==Design.None)continue;
            if(BeachPierArt.Board(Board(x,y-1)) || BeachPierArt.Board(Board(x-1,y)) ||
                BeachPierArt.Board(Board(x+1,y)))Fit(trim,x,y,1,1);
        }
        var sand=new[]{back};
        for(int y=0;y<back.LayerHeight;y++)
        for(int x=0;x<back.LayerWidth;x++)
            if(Board(x,y) is 169 or 186)
                RegisterPart(new(Design.CoastStone,x*16,y*16,(x+1)*16,(y+1)*16),sand,sheet,
                    (_,_,index)=>index is 169 or 186);
        bool Has(int x,int y,int index)=>layers.Any(layer=>Matches(layer,sheet,index,x,y));
        void Patch(Design design,int x,int y,int width,int height,int first)=>
            RegisterPart(new(design,x*16,y*16,(x+width)*16,(y+height)*16),layers,sheet,
                (u,v,index)=>index==first+u+BeachPierArt.Columns*v);
        bool Foliage(int x,int y)=>layers.Any(layer=>(uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is { } t && t.TileSheet==sheet && BeachPierArt.Leaves(t.TileIndex));
        // Enumerate original stamps, including repetitions away from the pier.
        // Multi-tile props are anchored by one cell and validated at the other end.
        foreach(var layer in layers)
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
        {
            if(layer.Tiles[x,y] is not { } cell || cell.TileSheet!=sheet)continue;
            int id=cell.TileIndex;
            switch(id)
            {
                case 358 when Has(x+1,y,359) && Has(x+3,y+8,497):
                    RegisterPart(new(Design.MapFishShop,(x-1)*16,y*16,(x+9)*16,(y+10)*16),
                        layers,sheet,BeachPierArt.Shop);break;
                case 457 when Has(x,y+1,474): Fit(Design.MapPierBarrel,x,y,1,2);break;
                case 318 when Has(x+2,y,320): Fit(Design.MapPierBench,x,y-1,3,2);break;
                case 369 when Has(x,y+3,401): Fit(Design.MapPierLamp,x,y,1,4);break;
                case 330: Patch(Design.CoastCrate,x,y,1,1,id);break;
                case 283: Patch(Design.CoastRope,x,y,1,1,id);break;
                case 317: Patch(Design.CoastBollard,x,y,1,1,id);break;
                case 519: Patch(Design.CoastPail,x,y,1,1,id);break;
                case 173 when Has(x+1,y+1,191): Patch(Design.CoastFireRing,x,y,2,2,id);break;
                case 182 when Has(x+2,y+2,218): Patch(Design.CoastStack,x,y,3,3,id);break;
                case 119 when Has(x+4,y+2,157): Patch(Design.CoastTimber,x,y,5,3,id);break;
                case 149 when Has(x+1,y+1,167): Patch(Design.CoastTrunk,x,y,2,2,id);break;
                case 286 when Has(x,y+1,303): Patch(Design.CoastTotem,x,y,1,2,id);break;
                case var leaf when BeachPierArt.Leaves(leaf):
                    // Front and AlwaysFront overlap on the same crown.
                    // Give all courses the same upright plane and base.
                    if(Foliage(x,y-1) || x>0 && Foliage(x-1,y) && !Foliage(x-1,y-1))break;
                    int end=y+1,right=x;
                    while(right<layer.LayerWidth && Foliage(right,y) && !Foliage(right,y-1))
                    {
                        int foot=y+1;
                        while(Foliage(right,foot))foot++;
                        end=Math.Max(end,foot);
                        right++;
                    }
                    RegisterPart(new(Design.CoastLeaves,x*16,y*16,right*16,end*16),layers,sheet,
                        (_,_,index)=>BeachPierArt.Leaves(index));
                    break;
                case 137 or 138 or 139 or 140 or 153 or 154 or 155 or 156 or 157:
                    // Register loose log fragments only outside joined piles.
                    if(!parts.TryGetValue((x,y),out var pieces) || !pieces.Any(p=>p.Site.Design==Design.CoastTimber))
                        Patch(Design.CoastDrift,x,y,1,1,id);
                    break;
            }
        }
    }

    void Kitchen(xTile.Map map)
    {
        if(map.GetLayer("Buildings") is not { } low || map.GetLayer("Front") is not { } high)return;
        var layers=new[]{low,high};
        for(int y=0;y+2<low.LayerHeight;y++)
        for(int x=0;x<low.LayerWidth;x++)
        {
            var tile=low.Tiles[x,y] is {TileIndex:191} side?side:
                x<high.LayerWidth && y<high.LayerHeight && high.Tiles[x,y] is {TileIndex:145 or 155} back?back:null;
            if(tile?.TileSheet is not {SheetWidth:12} sheet || IndoorWall.AtlasKey(sheet.ImageSource)!="farmhouse_tiles")continue;
            int At(int u,int v,bool above)
            {
                var layer=above?high:low;
                return x+u<layer.LayerWidth && y+v<layer.LayerHeight &&
                    layer.Tiles[x+u,y+v] is { } cell && cell.TileSheet==sheet?cell.TileIndex:-1;
            }
            if(tile.TileIndex==145 && FarmKitchen.Cabinets(At))
                RegisterPart(new(Design.KitchenBack,x*16,y*16,(x+5)*16,(y+3)*16),
                    layers,sheet,(u,v,i)=>FarmKitchen.Tile(u+1,v)==i);
            if(tile.TileIndex==155 && At(0,1,true)==167 && At(0,2,false)==179)
                RegisterPart(new(Design.KitchenHutch,x*16,y*16,(x+1)*16,(y+3)*16),
                    layers,sheet,(u,v,i)=>i==155+12*v);
            int length=FarmKitchen.SideLength(v=>At(0,v,false),low.LayerHeight-y);
            if(length>0)
                RegisterPart(new(Design.KitchenSide,x*16,y*16,(x+1)*16,(y+length)*16),
                    layers,sheet,(u,v,i)=>At(0,v,false)==i);
        }
    }

    void RegisterPart(Site site,MapLayer[] layers,TileSheet sheet,Func<int,int,int,bool> matches)
    {
        int left=site.Left/16,top=site.Top/16;
        for(int y=top;y<site.Bottom/16;y++)
        for(int x=left;x<site.Right/16;x++)
        {
            foreach(var layer in layers)
            {
                if((uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                   layer.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet ||
                   !matches(x-left,y-top,tile.TileIndex))continue;
                if(!parts.TryGetValue((x,y),out var list))parts.Add((x,y),list=new());
                var cell=new Cell(site,sheet.ImageSource,sheet.SheetWidth,tile.TileIndex);
                if(list.Contains(cell))continue;
                list.Add(cell);
                if(!sitePaint.TryGetValue(site,out var paint))sitePaint.Add(site,paint=new());
                paint.Add(((x,y),cell));
            }
        }
    }

    // These insets are drawn from a separate atlas patch over the
    // aligned facade. Keep the glass and dormer on the building surface.
    void RegisterDetails(Site site,MapLayer[] layers,TileSheet sheet)
    {
        int x0=site.Left/16,y0=site.Top/16;
        for(int y=y0;y<site.Bottom/16;y++)
        for(int x=x0;x<site.Right/16;x++)
        {
            foreach(var layer in layers)
            {
                if((uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                   layer.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet)continue;
                int index=tile.TileIndex,rx=x-x0,ry=y-y0;
                bool inset=site.Design==Design.MapSpa
                    ?rx is 2 or 6 && ry is 9 or 10 && index is 90 or 115
                    :rx==6 && ry is 6 or 7 && index==771;
                if(inset)details.TryAdd((x,y),new(site,sheet.ImageSource,sheet.SheetWidth,index));
            }
        }
    }

    // The four native sheets share bridge silhouettes, but recolouring
    // can give winter snow or fall soil the same colour as the wood.
    // Read the mixed lower tiles from the canonical spring sheet once.
    internal void ReadGorgeInk(Color[] atlas,int width)
    {
        if(width!=400 || atlas.Length<width*76*16)return;
        foreach(int tile in parts.Values.SelectMany(cells=>cells).Where(cell=>
            GorgeBridge.Model(cell.Site.Design) && cell.Index>=1825).Select(cell=>cell.Index).Distinct())
        {
            int u=tile%25*16,v=tile/25*16;
            var mask=new bool[16*16];
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
                mask[y*16+x]=GorgeBridge.Timber(atlas[(v+y)*width+u+x].PackedValue);
            gorgeInk.Add(tile,mask);
        }
    }

    internal bool GorgeWood(int tile,int x,int y)=>
        !gorgeInk.TryGetValue(tile,out var mask) || mask[y*16+x];

    internal int[]? TownFenceTiles(Site site)
    {
        if(site.Design is not (Design.TownPost or Design.TownRight or Design.TownLeft) ||
            !sitePaint.TryGetValue(site,out var paint))return null;
        var stamps=new int[(site.Bottom-site.Top)/16];
        Array.Fill(stamps,-1);
        foreach(var (point,cell) in paint)
        {
            int row=(point.Y*16-site.Top)/16;
            if(stamps[row] is not (896 or 898))stamps[row]=cell.Index;
        }
        return stamps;
    }

    internal (Cutout Art,Rectangle Bounds) Paint(Site site,MapWindow area,Color[] sheet,int textureWidth,Color[]? reference=null)
    {
        int left=site.Left-area.X,top=site.Top-area.Y;
        int right=site.Right-area.X,bottom=site.Bottom-area.Y;
        bool tent=site.Design==Design.MapIslandTent,gorge=GorgeBridge.Model(site.Design);
        bool landmark=TownUpgradeArt.Model(site.Design) || WoodlandArt.Model(site.Design);
        bool festival=FestivalArt.Model(site.Design);
        bool swamp=SwampArt.Model(site.Design);
        bool theater=TheaterArt.Model(site.Design);
        bool authored=site.Design==Design.MapFishShop && sitePaint.ContainsKey(site) || TownStreet.Fixture(site.Design) || site.Design is Design.MapFarmStatue or Design.MapFarmStump or Design.MapFarmFlowers or Design.MapTrailBox || MineLobbyArt.Model(site.Design) || SewerArt.Model(site.Design) || BeachPierArt.Model(site.Design) || TunnelArt.Model(site.Design) || SummitArt.Model(site.Design) || DungeonArt.Model(site.Design) || GuildArt.Model(site.Design) || FieldOfficeArt.Model(site.Design) || RailStationArt.Model(site.Design) || MuseumArt.Model(site.Design) || AnimalRoomArt.Model(site.Design) || TradesRoomArt.Model(site.Design) || (GlassRoomArt.Model(site.Design) || HutchHardware.Model(site.Design)) || ScienceRoomArt.Model(site.Design) || MazeArt.Model(site.Design) || site.Design==Design.MapSummitGateRock;
        authored|=Builder.SharedFitting(site.Design) || FarmKitchen.Model(site.Design) || WizardRoomArt.Boundary(site.Design) || ManorRoomArt.Model(site.Design) ||
            site.Design is Design.MapCarpenterGarage or Design.MapCampTent or Design.MapTrailPost or Design.MapPorchTable or Design.MapRailCart or Design.MapFareMeter;
        bool fixedBounds=authored || site.Design==Design.MapCarpenter || (site.Design is Design.TownPost or Design.TownRight or Design.TownLeft) ||
            SaloonArt.Fixture(site.Design) || ShopRoomArt.Fixture(site.Design) ||
            ShopRoomArt.ClinicFixture(site.Design) || gorge || tent || theater || swamp || festival || landmark || site.Design is Design.MapCalderaForge or Design.MapIslandTreehouse;
        if(tent)bottom+=Builder.TentFooting;
        bottom+=RailStationArt.Footing(site.Design);
        var art=new Cutout((left+right)/2,bottom,right-left,bottom-top);
        int l=right,r=left,t=bottom,b=top;
        var paint=authored || ShopRoomArt.Fixture(site.Design) ||
            ShopRoomArt.ClinicFixture(site.Design) || gorge || theater || swamp || festival || landmark || RanchArt.Model(site.Design) || IslandArt.IsCabin(site.Design) || DesertArt.IsModel(site.Design) ||
            ResortArt.IsModel(site.Design) ||
            MarketArt.IsBoat(site.Design) || site.Design==Design.MarketFloatLantern ||
            PublicScenery.IsModel(site.Design) ||
            site.Design is Design.MapLeahAnnex or Design.MapWreck or Design.MapIslandTent or Design.MapCalderaForge or Design.MapIslandTreehouse
            ?sitePaint.GetValueOrDefault(site)?.AsEnumerable() ?? Enumerable.Empty<((int X,int Y),Cell)>()
            :cells.Concat(details).Select(pair=>(pair.Key,pair.Value));
        foreach(var (point,cell) in paint)
        {
            if(cell.Site!=site)continue;
            int x0=point.X*16-area.X,y0=point.Y*16-area.Y;
            int u=cell.Index%cell.Columns*16,v=cell.Index/cell.Columns*16;
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
            {
                int i=(v+y)*textureWidth+u+x;
                int dx=x0+x,dy=y0+y;
                if((uint)i>=sheet.Length || !SolidInk(site,dy+area.Y,sheet[i]) ||
                    !Owns(site,u+x,v+y,reference?[i]??sheet[i]) ||
                    ResortArt.PaintOnly(site.Design,sheet[i].R,sheet[i].G,sheet[i].B))continue;
                uint ink=sheet[i].PackedValue;
                if(tent && !IslandArt.TentCanvas(dx-left,dy-top,ink) ||
                    gorge && !GorgeWood(cell.Index,x,y))continue;
                art.Paint(dx,dy,ink);
                l=Math.Min(l,dx);r=Math.Max(r,dx+1);
                t=Math.Min(t,dy);b=Math.Max(b,dy+1);
            }
        }
        // Keep the tent's footing fixed when a side is partially covered.
        var bounds=l<r && t<b && !fixedBounds && site.Design!=Design.MapDesertCavern
            ?new Rectangle(l,t,r-l,b-t)
            :new Rectangle(left,top,right-left,bottom-top);
        return (art,bounds);
    }

    internal static Kind KindOf(Design design)=>design switch
    {
        Design.MapWreck or Design.MapGorgeWest or Design.MapGorgeEast or Design.MapLimousine or Design.MapMarketVan=>Kind.Transport,
        Design.MapTheaterSign or Design.MapTrafficCone=>Kind.Prop,
        Design.MapMineCart=>Kind.Transport,
        _ when MineLobbyArt.Model(design) || DungeonArt.Model(design)=>Kind.Prop,
        Design.MapSummitGateRock or Design.MapFarmStatue or Design.MapFarmStump or Design.MapFarmFlowers or Design.MapTrailBox or
        Design.MapCampTent or Design.MapTrailPost or Design.MapPorchTable or Design.MapRailCart or Design.MapFareMeter=>Kind.Prop,
        _ when BeachPierArt.Model(design)=>Kind.Prop,
        _ when SewerArt.Model(design) || TunnelArt.Model(design) || SummitArt.Model(design) || GuildArt.Model(design) || FieldOfficeArt.Model(design) || RailStationArt.Model(design) || MuseumArt.Model(design) || ShopRoomArt.Model(design) || SaloonArt.Model(design) || AnimalRoomArt.Model(design) || TradesRoomArt.Model(design) || (GlassRoomArt.Model(design) || HutchHardware.Model(design)) || ScienceRoomArt.Model(design) || CenterRoomArt.Model(design) || WizardRoomArt.Model(design)=>Kind.Prop,
        Design.KitchenSide or Design.KitchenBack or Design.KitchenHutch=>Kind.Prop,
        Design.MapCalderaForge=>Kind.Machine,
        Design.MarketFloatLantern=>Kind.Prop,
        _ when MarketArt.IsBoat(design)=>Kind.Transport,
        Design.TownPebble=>Kind.Rock,
        _ when PublicScenery.IsModel(design) || TownStreet.Fixture(design)=>Kind.Prop,
        Design.MapSwampTree or Design.MapSwampSapling or Design.MapWitchCauldron or
        Design.MapWitchShrineLeft or Design.MapWitchShrineCenter or Design.MapWitchShrineRight=>Kind.Prop,
        _ when IceFestivalArt.Model(design) || FlowerFestivalArt.Model(design) || TownFestivalArt.Model(design)=>Kind.Prop,
        _ when MazeArt.Model(design) || ManorRoomArt.Model(design) || Builder.SharedFitting(design)=>Kind.Prop,
        Design.MapFestivalWagon=>Kind.Transport,
        Design.MapFestivalPig or Design.MapFestivalCotSide or Design.MapFestivalCotFront=>Kind.Prop,
        Design.MapPamPlanter or Design.MapPamChair or Design.MapMarketBin or
        Design.MapMarketClosedSign or Design.MapDogBowl=>Kind.Prop,
        Design.MapRaccoonStump=>Kind.Prop,
        Design.MapWizardTower or Design.MapRanchSilo=>Kind.Silo,
        Design.MapSpa=>Kind.Glasshouse,
        Design.MapRanchWing or Design.MapRanchStable=>Kind.Barn,
        Design.MapDesertPillar=>Kind.Post,
        Design.MapDesertRibHigh or Design.MapDesertRibLow or Design.MapDesertSkull=>Kind.Rock,
        _=>DesertArt.IsModel(design)?Kind.Prop:Kind.House
    };

    // Framing and glazing share a texture. Low opacity in the actual
    // roof should not let the ground claim the corresponding world point.
    internal static byte AlphaFloor(Site site,int mapY) =>
        site.Design switch
        {
            // The patio stamps include semitransparent shade between
            // the legs. The captured original still draws those colors.
            Design.TownChair or Design.TownTable or Design.TownSpade or Design.TownBoard or
            Design.TownBench or Design.TownSideBench or Design.TownRightBench or Design.TownPicnic => 255,
            // The Town stump's wood is drawn with alpha 253 in spring.
            // Lower-opacity toe paint is the shadow near the roots.
            Design.TownStump => 240,
            Design.TownBrokenFence or Design.TownClayPot=>255,
            Design.MapSpa when mapY-site.Top<8*16 => 12,
            _ => 128
        };

    internal static bool Owns(Site site,int u,int v,Color ink)=>site.Design switch
    {
        Design.CoastStone=>BeachPierArt.Pebble(ink.R,ink.G,ink.B),
        Design.MapAnimalTrough or Design.MapAnimalAutoTrough=>AnimalRoomArt.TroughInk(u,v),
        Design.MapBlacksmith=>v/16!=4 || u/16!=30,
        // Brown wear patches on the sand are flat marks beneath the
        // swings and slide. They cannot cast or catch elevated shadows.
        Design.MapTownSwings or Design.MapTownSlide=>!TownNative.PlaygroundSand(ink.R,ink.G,ink.B,v/16),
        Design.MapTownBin=>!TownBinArt.GroundShade(u,v,ink.PackedValue),
        Design.TownTire=>!TownNative.TireShade(ink.PackedValue),
        Design.TownMarker=>!TownNative.MarkerGround(v%16,ink.PackedValue),
        Design.TownGrave or Design.TownGraveSide=>!TownMarkerArt.GroundShade(u,v,ink.PackedValue),
        Design.TownTuft=>TownDetails.Blade(u%16,v%16),
        Design.TownPebble=>TownNative.PebbleStone(ink.R,ink.G,ink.B),
        Design.TownBird=>!TownNative.RiderSand(v,ink.R,ink.G,ink.B),
        Design.TownBridgeRail=>TownDetails.BridgeRailStone(ink.PackedValue),
        Design.TownBridge=>TownDetails.ArchStone(u,v,ink.PackedValue),
        Design.TownTimberPost=>!TownNative.TimberShade(v%16,ink.R,ink.G,ink.B),
        _ when TownFenceArt.Rail(site.Design) || TownFenceArt.Pickets(site.Design) ||
            site.Design is Design.TownPost or Design.TownRight
            =>!TownFenceArt.Ground(site.Design,u,v,ink.R,ink.G,ink.B),
        Design.TownPot or Design.TownTrough or Design.TownPlantedBox or Design.TownPicnicPot or Design.TownPots
            =>!TownNative.PotShade(site.Design,v%16,ink.R,ink.G,ink.B),
        Design.TownJoin=>v/16==61 || TownDetails.JoinBoard(u,v),
        Design.MapMarket=>!TownDetails.JoinBoard(u,v) && TownDetails.MarketInk(u,v),
        Design.MarketFloatLantern=>MarketArt.LanternInk(u,v,ink.A),
        Design.MapSaloonJukebox=>SaloonArt.JukeboxInk(u,v),
        _ when ManorRoomArt.Model(site.Design) || Builder.SharedFitting(site.Design)=>ink.A>=128,
        _ when ShopRoomArt.Fixture(site.Design) || ShopRoomArt.ClinicFixture(site.Design)
            =>!GuildArt.Matte(ink.R,ink.G,ink.B),
        _ when RailStationArt.Model(site.Design)=>RailStationArt.Ink(site.Design,u,v,ink.R,ink.G,ink.B),
        _ when GuildArt.Side(site.Design)=>!GuildArt.SideMatte(site.Design,u&15),
        _ when WizardRoomArt.Trim(site.Design)=>WizardRoomArt.TrimInk(site.Design,u&15,ink.R,ink.G,ink.B),
        Design.MapWizardRoomBasementWall=>!GuildArt.Matte(ink.R,ink.G,ink.B),
        Design.MapWizardRoomBasementFront=>v%16>=WizardRoomArt.BasementFrontTop &&
            !GuildArt.Matte(ink.R,ink.G,ink.B),
        _ when FieldOfficeArt.Model(site.Design)=>FieldOfficeArt.Ink(site.Design,u,v,ink.R,ink.G,ink.B),
        _ when SummitArt.Model(site.Design)=>SummitArt.Ink(site.Design,ink.R,ink.G,ink.B),
        _ when TunnelArt.Model(site.Design)=>TunnelArt.Ink(site.Design,u,v,ink.R,ink.G,ink.B,ink.A),
        _ when SewerArt.Model(site.Design)=>SewerArt.Ink(site.Design,u,v,ink.R,ink.G,ink.B),
        _ when DungeonArt.Model(site.Design)=>DungeonArt.Ink(site.Design,u,v) &&
            !MineLobbyArt.VoidInk(ink.R,ink.G,ink.B),
        _ when MineLobbyArt.Model(site.Design)=>MineLobbyArt.Ink(site.Design,u,v,ink.R,ink.G,ink.B),
        _ when MarketArt.IsBoat(site.Design)=>MarketArt.Ink(site.Design,u,v,ink.R,ink.G,ink.B,ink.A),
        _=>true
    };

    internal static bool SolidInk(Site site,int mapY,Color ink)
    {
        if(DesertArt.IsModel(site.Design))return DesertArt.SolidInk(ink.R,ink.G,ink.B,ink.A);
        if(ink.A<AlphaFloor(site,mapY))return false;
        return site.Design switch
        {
            Design.MapCenterPipe or Design.MapCenterFloorPipe=>!CenterRoomArt.PipeBackdrop(ink.PackedValue),
            Design.MapTradeCupboard when site.Bottom-site.Top==48=>
                FishShopFittings.CupboardInk(mapY-site.Top,ink.PackedValue),
            Design.MapWreck=>IslandArt.WreckInk(ink.R,ink.G,ink.B,ink.A),
            Design.MapSwampTree or Design.MapSwampSapling=>SwampArt.PlantInk(ink.R,ink.G,ink.B),
            Design.MapIslandRuins or Design.MapIslandCabin=>
                IslandArt.CabinInk(site.Design,mapY-site.Top,ink.R,ink.G,ink.B),
            _=>true
        };
    }

    internal bool WaterPaint(string texture,int tileX,int tileY,float x,float y,float u,float v,float du,float dv) =>
        waterPaint.TryGetValue((tileX,tileY),out var cell) &&
        Terrain.MatchesBack(texture,cell.Sheet,cell.Columns,cell.Index,x,y,u,v,du,dv);

    static bool Matches(MapLayer layer,TileSheet sheet,int index,int x,int y)=>
        (uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
        layer.Tiles[x,y] is { } tile && tile.TileSheet==sheet && tile.TileIndex==index;

    static Design Door(string action)
    {
        if(action=="WarpCommunityCenter")return Design.MapCommunityHall;
        var words=action.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(words.Length<4 || words[0] is not ("LockedDoorWarp" or "Warp"))return Design.None;
        return words[3] switch
        {
            "Saloon"=>Design.MapSaloon,
            "JojaMart"=>Design.MapMarket,
            "FishShop"=>Design.MapFishShop,
            "Hospital" or "SeedShop"=>Design.MapClinicShops,
            "SandyHouse"=>Design.MapOasis,
            "SamHouse"=>Design.MapSamHouse,
            "HaleyHouse"=>Design.MapHaleyHouse,
            "JoshHouse"=>Design.MapAlexHouse,
            "ManorHouse"=>Design.MapMayorHouse,
            "ArchaeologyHouse"=>Design.MapMuseum,
            "Blacksmith"=>Design.MapBlacksmith,
            "Trailer"=>Design.MapTrailer,
            "ElliottHouse"=>Design.MapBeachCabin,
            "WizardHouse"=>Design.MapWizardTower,
            "LeahHouse"=>Design.MapLeahCabin,
            "ScienceHouse"=>Design.MapCarpenter,
            "AdventureGuild"=>Design.MapAdventureGuild,
            "BathHouse_Entry"=>Design.MapSpa,
            _=>Design.None
        };
    }

    internal Site? Match(string texture,int tileX,int tileY,float x,float y,float u,float v,float du,float dv)
    {
        bool Match(Cell cell)=>Terrain.MatchesBack(texture,cell.Sheet,cell.Columns,cell.Index,x,y,u,v,du,dv);
        var point=(tileX,tileY);
        // The forge roof overlaps one of the flue cells. Give the tube its
        // own ink and do not stretch the forge facade onto its first ring.
        if(parts.TryGetValue(point,out var attachments))
            foreach(var part in attachments)
                if((part.Site.Design is Design.TownBoiler or Design.TownFlowerCluster or Design.TownPlantedBox or
                    Design.TownTrough or Design.MapFishShop || BeachPierArt.Model(part.Site.Design)) && Match(part))return part.Site;
        if(cells.TryGetValue(point,out var cell) && Match(cell))return cell.Site;
        if(details.TryGetValue(point,out cell) && Match(cell))return cell.Site;
        Site? selected=null;
        if(parts.TryGetValue(point,out var list))
            foreach(var component in list)
            {
                if(!Match(component))continue;
                if(selected==null || PlacementRules.Prefer(component.Site.Design,selected.Value.Design))
                    selected=component.Site;
            }
        return selected;
    }
}
