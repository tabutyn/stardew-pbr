using xTile.Tiles;

namespace StardewPBR;

internal static partial class MapTerrain
{
    // Every host consumes the same ordered xTile stream. Only live interior
    // recognition and the source of RGBA/seasonal reference pixels differ.
    internal delegate (Func<int,int,uint>? Ink,Func<int,int,uint>? Profile) ReadStamp(
        TileSheet sheet,int id,int columns,string layer,int x,int y,bool required);
    internal static TerrainSpriteMap Decode(xTile.Map map,string source,TerrainLayout layout,
        IReadOnlyDictionary<SpriteKey,TerrainRole>? assignments,
        IReadOnlyDictionary<SpriteKey,SpriteTile.Piece>? models,ReadStamp read,
        Func<TileSheet,int,int,int,string,TerrainRole,TerrainRole>? interior=null)
    {
        var builder=new TerrainSpriteMap.Builder(map.DisplayWidth/64,map.DisplayHeight/64,layout,assignments,models);
        var back=map.GetLayer("Back");
        bool layered=layout!=TerrainLayout.Legacy || HasReviewedSheet(map,assignments);
        var sheets=new Dictionary<TileSheet,(int Key,string Family)>();
        foreach(var layer in map.Layers)
        {
            string name=layer.Id;
            if(!name.StartsWith("Back",StringComparison.Ordinal) &&
                !name.StartsWith("Buildings",StringComparison.Ordinal) &&
                !name.StartsWith("Front",StringComparison.Ordinal) &&
                !name.StartsWith("AlwaysFront",StringComparison.Ordinal))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                var drawn=layer.Tiles[x,y];
                if(MapTerrain.FirstFrame(drawn) is not { } tile || tile.TileIndex<0)continue;
                var sheet=tile.TileSheet;
                int columns=sheet.SheetWidth,id=tile.TileIndex;
                if(columns<=0)continue;
                if(!sheets.TryGetValue(sheet,out var info))
                {
                    string family=TerrainSprite.SheetFamily(sheet.ImageSource,columns);
                    sheets[sheet]=info=(sheets.Count,family);
                }
                var role=TerrainSprite.Classify(source,info.Family,columns,name,x,y,id,layout);
                var key=new SpriteKey(info.Family,id);
                bool assigned=false;
                if(assignments!=null && assignments.TryGetValue(key,out var correction))
                { assigned=true;role=correction; }
                if(interior!=null)role=interior(sheet,id,x,y,name,role);
                bool animated=drawn is AnimatedTile;
                bool required=assigned || role!=TerrainRole.Ground ||
                    layered && TerrainSpriteMap.NeedsInk(name,animated,Cell(back,x,y)!=null) ||
                    TidalArt.NeedsInk(source,false,info.Family,id);
                var (ink,profile)=read(sheet,id,columns,name,x,y,required);
                builder.Add(x,y,new(info.Family,name,id,role),info.Key,animated,
                    required?ink:null,required?profile:null);
            }
        }
        return builder.Finish();
    }

    public static int Side(int tile)=>tile switch {391 or 416=>1,394 or 419 or 444=>-1,_=>0};

    static xTile.Tiles.Tile? Cell(xTile.Layers.Layer? layer,int x,int y)=>
        layer!=null && (uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight?layer.Tiles[x,y]:null;

    internal static xTile.Tiles.Tile? FirstFrame(xTile.Tiles.Tile? tile)=>
        tile is xTile.Tiles.AnimatedTile animation && animation.TileFrames.Length>0?animation.TileFrames[0]:tile;

    internal static bool CalderaFloor(xTile.Tiles.Tile? tile)=>FirstFrame(tile) is { } frame &&
        CalderaArt.LavaFloor(frame.TileSheet.ImageSource,frame.TileIndex,frame.TileSheet.SheetWidth);

    internal static bool AuthoredSurface(xTile.Tiles.Tile? tile)=>tile!=null &&
        (tile.Properties.ContainsKey("StardewPBR.Material") || tile.Properties.ContainsKey("StardewPBR.Height") ||
         tile.Properties.ContainsKey("StardewPBR.WaterZ") || tile.Properties.ContainsKey("StardewPBR.Deck"));

    internal static int Stone(xTile.Tiles.Tile? tile)=>
        tile?.TileSheet is {SheetWidth:25} sheet &&
        Path.GetFileNameWithoutExtension(sheet.ImageSource.Replace((char)92,'/'))
            .EndsWith("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)?tile.TileIndex:-1;

    // This native rock cheek remains visible above the bush. The lower
    // two rock tiles are replaced by its three-layer atlas drawing.
    static bool TimberStairCheek(xTile.Layers.Layer back,xTile.Layers.Layer? buildings,
        xTile.Layers.Layer? front,int x,int y)
    {
        var paint=Cell(buildings,x,y);
        if(paint is not {TileIndex:1370,TileSheet:{SheetWidth:32} sheet} ||
            !IslandArt.IsSheet(sheet.ImageSource))return false;
        int Above(int col,int row)=>Stone(Cell(buildings,col,row));
        int Mask(int row)=>Cell(buildings,x,row) is { } tile && tile.TileSheet==sheet?tile.TileIndex:-1;
        if((Mask(y-2),Mask(y-1),Mask(y))!=(1306,1338,1370) ||
            (Above(x,y-4),Above(x,y-3),Stone(Cell(front,x,y-2)))!=(441,466,491) ||
            Above(x-3,y-1)!=544)return false;
        for(int row=y-5;row<=y-2;row++)
            if(Stone(Cell(back,x-2,row))!=338 || Stone(Cell(back,x-1,row))!=312)return false;
        return Stone(Cell(back,x-2,y-1))==537 && Stone(Cell(back,x-1,y-1))==537;
    }

    static int TentFoot(xTile.Layers.Layer buildings,xTile.Layers.Layer? front,int x,int y)
    {
        var paint=Cell(buildings,x,y-1);
        if(paint?.TileIndex==516)paint=Cell(buildings,x+1,y-1);
        if(paint?.TileSheet is not {SheetWidth:32} canvas ||
            !Path.GetFileNameWithoutExtension(canvas.ImageSource.Replace((char)92,'/'))
                .Equals("island_tilesheet_1",StringComparison.OrdinalIgnoreCase))return 0;

        int Rock(int a,int b)=>Stone(Cell(buildings,a,b));
        int Canvas(int a,int b)=>Cell(buildings,a,b) is { } tile && tile.TileSheet==canvas?tile.TileIndex:-1;
        int Front(int a,int b)=>Stone(Cell(front,a,b));
        return Terrain.OverlaidTentFoot(x,y,Rock,Canvas,Front);
    }

    internal static RoomLanding? Landing(xTile.Map map)
    {
        if(map.GetLayer("Back") is not { } back)return null;
        var sheets=map.TileSheets.Where(s=>s.SheetWidth==GuildArt.Columns &&
            GuildArt.Sheet(s.ImageSource)).ToHashSet();
        if(sheets.Count==0)return null;
        return RoomLanding.Read(back.LayerWidth,back.LayerHeight,(x,y)=>
            back.Tiles[x,y] is { } t?sheets.Contains(t.TileSheet)?t.TileIndex:int.MaxValue:-1);
    }

    // Read map metadata once on the game thread. Hints only affect drawing.
    // Offline map scans and live captures run the same ownership rules.
    internal sealed record Source(xTile.Map Map,string Name,string NameOrUniqueName,string? Asset,
        Func<int,int,bool> Water,Func<Microsoft.Xna.Framework.Vector2,bool> Passable,
        bool IsFarm=false,bool Hilltop=false,bool IslandNorth=false,bool IslandSouth=false,
        bool IslandWest=false,bool Volcano=false);

    internal static TileInfo[] ReadSprites(Source location,int width,int height,int originX,int originY,
        Action<string>? warn,out bool fixedTerraces,bool gorge,TerrainSpriteMap? sprites)
    {
        int columns=(width+15)/16,rows=(height+15)/16;
        var tiles=new TileInfo[columns*rows];
        var map=location.Map;
        var back=map.GetLayer("Back");
        var buildings=map.GetLayer("Buildings");
        var front=map.GetLayer("Front");
        var always=map.GetLayer("AlwaysFront");
        int BackTile(int x,int y)=>sprites?.Tile(x,y,"Back")??Stone(Cell(back,x,y));
        int WallTile(int x,int y)=>sprites?.Tile(x,y,"Buildings")??Stone(Cell(buildings,x,y));
        int FrontTile(int x,int y)=>sprites?.Tile(x,y,"Front")??Stone(Cell(front,x,y));
        string siteName=location.Name;
        var landing=Landing(map);
        bool busRoad=siteName=="BusStop" && TunnelArt.NativeBusStop(BackTile,WallTile);
        bool busBluffs=busRoad && back is {LayerWidth:65,LayerHeight:30} &&
            BusStopBluffs.Native(WallTile,(x,y)=>SecondOutdoor(buildings,x,y));
        bool busCourse=busBluffs && BusStopBluffs.Connected(sprites?.Landscape);
        bool busRim=busBluffs && BusStopBluffs.Foreground((x,y)=>Stone(Cell(always,x,y)));
        bool townTerrace=(siteName is "Town" or "Temp") && TownTerraces.Native(BackTile,WallTile);
        int TownTile(xTile.Layers.Layer? layer,int x,int y)=>
            Cell(layer,x,y) is {TileSheet:{SheetWidth:32} sheet} tile && TownUpgradeArt.Sheet(sheet.ImageSource)
                ?tile.TileIndex:-1;
        int TownFloor(int x,int y)=>TownTile(back,x,y);
        int TownWall(int x,int y)=>TownTile(buildings,x,y);
        int TownFront(int x,int y)=>TownTile(front,x,y);
        bool townStoneStairs=townTerrace && TownTerraces.NativeStoneFlights(TownFloor,WallTile);
        bool tunnel=siteName=="Tunnel" && TunnelArt.NativeTunnel(BackTile,WallTile,FrontTile);
        string? farmMap=location.IsFarm?location.Asset?.Replace((char)92,'/'):null;
        bool fourCornersPassages=string.Equals(farmMap,"Maps/Farm_FourCorners",StringComparison.OrdinalIgnoreCase) &&
            FourCornersPassages.Native(BackTile,WallTile);
        bool fourCornersCenter=fourCornersPassages && FourCornersCenter.Native(BackTile,WallTile);
        bool fourCornersWest=fourCornersPassages && FourCornersWestTerrace.Native(BackTile,WallTile);
        bool eastPasturePond=fourCornersPassages && FourCornersPassages.EastPond.Native(BackTile,WallTile);
        bool westPasturePond=fourCornersWest && FourCornersPassages.WestPond.Native(BackTile,WallTile);
        bool hilltop=(location.Hilltop);
        bool hilltopShoulder=hilltop && WallTile(65,20)==439 && WallTile(66,20)==438 && WallTile(65,21)==391;
        bool hilltopCreek=hilltop && Terrain.HilltopCreekSite(BackTile,WallTile);
        bool islandNorth=location.IslandNorth;
        bool islandSouth=location.IslandSouth;
        WalkLevels.Plan? walkPlan=null;
        short[]? farmBasin=null;
        bool wilderness=string.Equals(farmMap,"Maps/Farm_Combat",StringComparison.OrdinalIgnoreCase);
        bool beachFarm=string.Equals(farmMap,"Maps/Farm_Island",StringComparison.OrdinalIgnoreCase);
        bool wildernessPerimeter=wilderness && WildernessPerimeter.Native(WallTile);
        bool riverland=string.Equals(farmMap,"Maps/Farm_Fishing",StringComparison.OrdinalIgnoreCase);
        bool riverlandWest=riverland && RiverlandRims.WestSite(WallTile);
        bool riverlandNorth=riverland && RiverlandRims.NorthSite(WallTile);
        bool meadow=string.Equals(farmMap,"Maps/Farm_Ranching",StringComparison.OrdinalIgnoreCase);
        int ShortRock(int x,int y)=>SecondOutdoor(buildings,x,y);
        bool meadowEast=meadow && MeadowlandCliffs.Native(BackTile,ShortRock);
        bool meadowWest=meadow && MeadowlandCliffs.NativeWest(ShortRock);
        if(back!=null)
        {
            if(location.IslandWest)
                walkPlan=IslandTimber.Measure(back.LayerWidth,back.LayerHeight,BackTile,WallTile,DryWalk,IslandFoot);
            else if(beachFarm)
                walkPlan=BeachFarmWalk.Measure(back.LayerWidth,back.LayerHeight,BeachBoard,BackTile,BeachSand,WallTile,DryWalk);
            else if(farmMap!=null)
                farmBasin=FarmWalkBasins.Measure(farmMap,back.LayerWidth,back.LayerHeight,BackTile,WallTile,DryWalk);
        }
        int BeachBoard(int x,int y)=>SecondOutdoor(back,x,y);
        static int SecondOutdoor(xTile.Layers.Layer? layer,int x,int y)=>Cell(layer,x,y) is {TileSheet:{SheetWidth:16} sheet} cell &&
            Path.GetFileNameWithoutExtension(sheet.ImageSource.Replace((char)92,'/'))
                .EndsWith("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase)?cell.TileIndex:-1;
        int BeachSand(int x,int y)=>Cell(back,x,y) is {TileSheet:{SheetWidth:32} sheet} cell &&
            Path.GetFileNameWithoutExtension(sheet.ImageSource.Replace((char)92,'/'))
                .EndsWith("island_tilesheet_1",StringComparison.OrdinalIgnoreCase)?cell.TileIndex:-1;
        int IslandFoot(int x,int y)
        {
            int foot=WallTile(x,y);
            return y>=2 && Terrain.CliffStack(foot,WallTile(x,y-1),WallTile(x,y-2),WallTile(x,y-3))?foot:0;
        }
        bool DryWalk(int x,int y)
        {
            var floor=Cell(back,x,y);
            var upper=Cell(buildings,x,y);
            if(floor==null || location.Water(x,y) ||
                floor.Properties.ContainsKey("StardewPBR.Height") || upper?.Properties.ContainsKey("StardewPBR.Height")==true ||
                floor.Properties.ContainsKey("StardewPBR.Material") || upper?.Properties.ContainsKey("StardewPBR.Material")==true ||
                floor.Properties.ContainsKey("StardewPBR.Deck") || upper?.Properties.ContainsKey("StardewPBR.Deck")==true)
                return false;
            return IslandFoot(x,y)==0 && location.Passable(new Microsoft.Xna.Framework.Vector2(x,y));
        }
        int invalid=0;
        bool desert=siteName=="Desert";
        bool caldera=siteName=="Caldera" && back is {LayerWidth:48,LayerHeight:48} &&
            TerrainMapKey.From(location.Asset,location.Name).Value=="maps/caldera" &&
            CalderaArt.Native((x,y)=>CalderaFloor(Cell(back,x,y)),
                (x,y)=>FirstFrame(Cell(buildings,x,y)) is {TileSheet:{SheetWidth:9} sheet} frame &&
                    CalderaArt.Sheet(sheet.ImageSource)?frame.TileIndex:-1);
        bool volcano=location.Volcano;
        int BeachBack(int x,int y)=>Cell(back,x,y) is {TileSheet:{SheetWidth:BeachPierArt.Columns} sheet} cell &&
            BeachPierArt.Sheet(sheet.ImageSource)?cell.TileIndex:-1;
        bool beach=siteName=="Beach" && BeachPierArt.Native(BeachBack);
        int SewerTile(xTile.Layers.Layer? layer,int x,int y)=>Cell(layer,x,y) is {TileSheet:{SheetWidth:SewerArt.Columns} sheet} cell &&
            SewerArt.Sheet(sheet.ImageSource)?cell.TileIndex:-1;
        bool sewer=siteName=="Sewer" && SewerArt.Native((x,y)=>SewerTile(buildings,x,y));
        bool islandEast=siteName=="IslandEast";
        bool treehouse=islandEast && buildings!=null && buildings.LayerWidth>24 && buildings.LayerHeight>13 &&
            buildings.Tiles[19,6] is {TileIndex:782} crown && IslandArt.IsSheet(crown.TileSheet.ImageSource) &&
            buildings.Tiles[24,13] is {TileIndex:1011} edge && edge.TileSheet==crown.TileSheet;
        int IslandEastTile(xTile.Layers.Layer? layer,int x,int y)=>Cell(layer,x,y) is { } t &&
            IslandArt.IsSheet(t.TileSheet.ImageSource)?t.TileIndex:-1;
        bool longStair=treehouse && IslandTreehouseArt.LongSite(
            (x,y)=>IslandEastTile(back,x,y),(x,y)=>IslandEastTile(buildings,x,y));
        int DesertTile(int x,int y)=>buildings!=null && (uint)x<buildings.LayerWidth && (uint)y<buildings.LayerHeight &&
            buildings.Tiles[x,y] is { } stone && stone.TileSheet.SheetWidth==16 &&
            DesertCliff.Sheet(stone.TileSheet.ImageSource)?stone.TileIndex:-1;
        bool fossils=desert && DesertCliff.FossilSite(DesertTile);
        bool north=desert && DesertCliff.NorthSite(DesertTile);
        bool west=north && DesertCliff.WestSite(DesertTile);
        bool south=desert && DesertCliff.SouthSite(DesertTile);
        bool mesa=desert && DesertCliff.MesaSite(DesertTile);
        int IslandStone(int x,int y)=>Stone(Cell(buildings,x,y));
        bool southeast=siteName=="IslandSouthEast" && back!=null &&
            back.LayerWidth*16==IslandSoutheastCliffs.Width && back.LayerHeight*16==IslandSoutheastCliffs.Height &&
            IslandSoutheastCliffs.Native(IslandStone,(x,y)=>IslandEastTile(always,x,y));
        bool secretGrove=siteName=="IslandSecret" && SecretGrove.Native(IslandStone,(x,y)=>Stone(Cell(back,x,y)));
        bool groveEast=secretGrove && SecretGrove.EastSite(IslandStone,BackTile);
        short[]? groveFloor=groveEast && back!=null?
            FarmWalkBasins.Flood(back.LayerWidth,back.LayerHeight,(30,51),GroveFloor):null;
        bool GroveFloor(int x,int y)
        {
            var soil=Cell(back,x,y);
            var upper=Cell(buildings,x,y);
            return soil!=null && !location.Water(x,y) && !AuthoredSurface(soil) &&
                !AuthoredSurface(upper) && SecretGrove.ConnectedFloor(x,y) &&
                Stone(soil) is not (312 or 313 or 322 or 338 or 339 or 347 or 397 or 736 or 737 or 752 or 753) &&
                location.Passable(new Microsoft.Xna.Framework.Vector2(x,y));
        }
        int IslandSand(int x,int y)=>Cell(back,x,y) is {TileSheet:{SheetWidth:32} sheet} cell &&
            IslandArt.IsSheet(sheet.ImageSource)?cell.TileIndex:-1;
        bool islandSouthSteps=islandSouth && IslandSouthSteps.Native(IslandSand,IslandStone);
        // The stream sides cycle through the outdoor atlas. Their first
        // authored frame identifies the course across every recapture.
        int FirstStone(int x,int y)
        {
            var tile=Cell(buildings,x,y);
            return Stone(tile is xTile.Tiles.AnimatedTile animated && animated.TileFrames.Length>0?
                animated.TileFrames[0]:tile);
        }
        bool WetStack(int x,int y)
        {
            // The lower landing can use a second stone sheet and the
            // middle cascade frame can sit behind a foreground shrub.
            int row=FirstStone(x,y) switch {
                295 or 446 or 468=>0,320 or 393 or 492 or 493=>1,517 or 518=>2,
                -1 when Cell(buildings,x,y) is {TileIndex:481,TileSheet:{SheetWidth:16} alt} &&
                    ShoreCatalog.Family(alt.ImageSource)=="outdoorsTileSheet2"=>2,
                _=>-1
            };
            int top=y-row;
            if(row<0 || FirstFrame(Cell(front,x,top)) is not {TileSheet:{SheetWidth:36} sheet} flow ||
               !ShoreCatalog.Family(sheet.ImageSource).Equals("Waterfalls",StringComparison.OrdinalIgnoreCase))return false;
            int low=FirstStone(x,top+2);
            if(low<0 && Cell(buildings,x,top+2) is {TileIndex:481,TileSheet:{SheetWidth:16} other} &&
                ShoreCatalog.Family(other.ImageSource)=="outdoorsTileSheet2")low=481;
            return RiverFall.RockStack(FirstStone(x,top),FirstStone(x,top+1),low,flow.TileIndex);
        }
        bool islandCavern=islandNorth && IslandCavern.Native(IslandSand,
            (x,y)=>IslandEastTile(buildings,x,y),(x,y)=>IslandEastTile(always,x,y));
        bool islandShore=islandCavern && IslandNortheast.Native(IslandSand,(x,y)=>IslandEastTile(buildings,x,y));
        bool islandEastShelf=islandShore && IslandNortheast.GrassShelf(BackTile,WallTile);
        bool islandOutlet=islandNorth && IslandOutlet.Native(FirstStone,
            (x,y)=>Stone(Cell(back,x,y)),(x,y)=>IslandEastTile(buildings,x,y));
        // The hidden lower closure only depends on the native arch.
        // The exposed stream banks also require their own board and water tiles.
        bool islandOutletShell=islandNorth && Terrain.WaterfallArch(30,51,FirstStone)==1;
        bool islandTrailReturn=islandNorth && IslandTrailReturn.Native(IslandStone,FrontTile,IslandSand,
            (x,y)=>location.Passable(new Microsoft.Xna.Framework.Vector2(x,y)));
        bool sandCrossing=islandTrailReturn && IslandSandCrossing.Native(IslandSand,
            (x,y)=>location.Passable(new Microsoft.Xna.Framework.Vector2(x,y)));
        bool eastApron=islandNorth && IslandApron.Matches(IslandStone,IslandSand);
        bool westIsland=islandNorth && IslandWestLanding.Matches(
            (x,y)=>Stone(Cell(back,x,y)),
            (x,y)=>Cell(buildings,x,y)!=null?IslandStone(x,y):Stone(Cell(always,x,y)),
            (x,y)=>(Cell(buildings,x,y)??Cell(always,x,y)) is {TileSheet:{SheetWidth:32} sheet} cell &&
                IslandArt.IsSheet(sheet.ImageSource)?cell.TileIndex:-1);
        bool mine=siteName=="Mountain";
        bool mineWall=mine && MinePortal.NativeWall(
            (x,y)=>Stone(Cell(buildings,x,y)??Cell(front,x,y)??Cell(back,x,y)),(x,y)=>Stone(Cell(back,x,y)));
        bool mineReturn=mine && MinePortal.NativeReturn(IslandStone);
        bool quarryShoulder=siteName=="Mountain" && QuarryShoulder.Matches(IslandStone,location.Water);
        bool quarryUpper=quarryShoulder && QuarryShoulder.UpperJoin(IslandStone,(x,y)=>Stone(Cell(back,x,y)));
        int BackwoodsTread(int x,int y)=>Cell(back,x,y) is {TileSheet:{SheetWidth:16} sheet} cap &&
            Path.GetFileNameWithoutExtension(sheet.ImageSource.Replace((char)92,'/'))
                .EndsWith("_outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase)?cap.TileIndex:Stone(Cell(back,x,y));
        bool backwoodsShortcut=siteName=="Backwoods" && BackwoodsTrail.NativeShortcut(BackwoodsTread,IslandStone);
        var backwoods=siteName=="Backwoods" && back!=null && BackwoodsTrail.Native(
            BackwoodsTread,IslandStone)?BackwoodsTrail.Measure(back.LayerWidth,(x,y)=>
                !(backwoodsShortcut && BackwoodsTrail.ShortcutTread(x,y)) &&
                BackwoodsTread(x,y)>=0 && !location.Water(x,y) &&
                (BackwoodsTrail.TerraceInk(IslandStone(x,y)) ||
                location.Passable(new Microsoft.Xna.Framework.Vector2(x,y)))):null;
        var tracks=sprites?.Tracks??TrackBeds.Measure(back?.LayerWidth??0,back?.LayerHeight??0,BackTile);
        bool mountainTrail=siteName=="Mountain" && MountainTrailSteps.Native(BackTile,WallTile);
        bool forest=siteName=="Forest";
        bool flowerCliffs=FlowerDanceCliffs.Native(WallTile,FrontTile);
        bool forestRim=forest && ForestFarmRim.Matches(IslandStone,
            (x,y)=>location.Passable(new Microsoft.Xna.Framework.Vector2(x,y)));
        bool ranchRoof=forest && RanchArt.CoveredCliffFoot(
            (x,y)=>Stone(Cell(back,x,y)),IslandStone,
            (x,y)=>Stone(Cell(always,x,y)??Cell(front,x,y)));
        // Both bridge states meet the same authored quarry banks.
        bool quarryRim=mine && QuarryLanding.NativeRim(IslandStone);
        bool quarryEast=quarryRim && QuarryLanding.NativeSide(IslandStone,
            (x,y)=>Stone(Cell(front,x,y)),(x,y)=>Stone(Cell(back,x,y)));
        var quarry=quarryRim
            ?QuarryLanding.Measure(GorgeWalkable,QuarrySand):null;
        var westGorge=mine && QuarryLanding.NativeWest(IslandStone)
            ?QuarryLanding.MeasureWest(GorgeWalkable):null;
        bool lakeGorge=quarry?.Count>0 && westGorge?.Count>0;
        bool gorgeSpur=westGorge!=null && Terrain.NativeGorgeSpur(IslandStone,BackTile);
        // Decide for the whole location, even when a small capture
        // contains only a regular cliff beside a measured landing.
        fixedTerraces=walkPlan!=null || landing!=null || fourCornersPassages || islandNorth ||
            islandSouth || islandEast || tracks.Runs.Count>0 || backwoods!=null || forestRim ||
            quarryShoulder || quarryRim || westGorge!=null;
        bool QuarrySand(int x,int y)=>
            QuarryLanding.SupportsScenery(x,y,Stone(Cell(back,x,y)),IslandStone(x,y)) && !location.Water(x,y);
        bool GorgeWalkable(int x,int y)
        {
            var tile=Cell(back,x,y);
            int atlas=Stone(tile);
            if(atlas<0 || atlas is 312 or 338 or 339 or 322 or 347 or 397 ||
                tile!.Properties.ContainsKey("StardewPBR.Height") ||
                tile.Properties.ContainsKey("StardewPBR.Material"))return false;
            var wall=Cell(buildings,x,y);
            if(wall!=null && (wall.Properties.ContainsKey("StardewPBR.Height") ||
                wall.Properties.ContainsKey("StardewPBR.Material")))return false;
            return !location.Water(x,y) &&
                location.Passable(new Microsoft.Xna.Framework.Vector2(x,y));
        }
        for(int localY=0;localY<rows;localY++)
        for(int localX=0;localX<columns;localX++)
        {
            int x=originX+localX,y=originY+localY;
            if(back==null||x>=back.LayerWidth||y>=back.LayerHeight)continue;
            var top=buildings!=null && x<buildings.LayerWidth && y<buildings.LayerHeight ? buildings.Tiles[x,y]:null;
            var floor=back.Tiles[x,y];
            string? Property(string key)
            {
                if(top!=null && top.Properties.TryGetValue(key,out var t))return t.ToString();
                if(floor!=null && floor.Properties.TryGetValue(key,out var v))return v.ToString();
                return null;
            }
            void Bad(string key)
            {
                if(invalid++<5)warn?.Invoke($"Ignoring invalid {key} at {location.NameOrUniqueName} ({x},{y}).");
            }
            int? Height(string key)
            {
                var v=Property(key);if(v==null)return null;
                if(Terrain.ParseHeight(v) is int z)return z;
                Bad(key);return null;
            }
            Kind? material=null;
            var m=Property("StardewPBR.Material");
            if(m!=null)
            {
                material=m.ToLowerInvariant() switch {
                    "water"=>Kind.Water, "ground"=>Kind.Ground, "wood"=>Kind.Wood,
                    "stone"=>Kind.Paving, "cliff"=>Kind.Ridge, _=>null
                };
                if(material==null)Bad("StardewPBR.Material");
            }
            // The path continues to the first and last boards. The Back
            // tile is marked wet even where its surface is entirely dirt.
            bool abutment=m==null && top==null && floor!=null &&
                Property("StardewPBR.Height")==null && Property("StardewPBR.WaterZ")==null &&
                Property("StardewPBR.Deck")==null &&
                ((forest || hilltop || townTerrace) && Terrain.BridgeLanding(Stone(floor),FirstStone(x-1,y),FirstStone(x+1,y)) ||
                Terrain.PathLanding(Stone(floor),x,y,FirstStone));
            bool beachPier=beach && material==null && BeachPierArt.Board(BeachBack(x,y));
            bool sewerChannel=sewer && material==null && SewerArt.Channel(SewerTile(back,x,y));
            bool coveredRanchFoot=ranchRoof && x==RanchArt.CliffFootX && y==RanchArt.CliffFootY && m==null &&
                Property("StardewPBR.Height")==null && Property("StardewPBR.WaterZ")==null &&
                Property("StardewPBR.Deck")==null;
            bool molten=volcano && floor is {TileSheet:{SheetWidth:VolcanoArt.Columns} sheet} &&
                VolcanoArt.LavaFloor(sheet.ImageSource,floor.TileIndex);
            bool calderaLava=caldera && CalderaFloor(floor) && !AuthoredSurface(floor) && !AuthoredSurface(top);
            bool townDeck=townTerrace && material==null && !AuthoredSurface(floor) && !AuthoredSurface(top) &&
                TownDetails.BridgeDeckTile(x,y,TownFloor,TownWall,TownFront);
            // A native animated waterfall is painted over the
            // solid upper courses. Its wet Back tiles must not cut a
            // channel through those rock sprites.
            bool fallFace=sprites?.UsesAssets==true && WetStack(x,y) &&
                !AuthoredSurface(floor) && !AuthoredSurface(top);
            bool water=beachPier || townDeck || sewerChannel ||
                !coveredRanchFoot && !abutment && !fallFace && !molten && !calderaLava && location.Water(x,y) ||
                material==Kind.Water || desert && material==null &&
                (floor!=null && DesertPond.Tile(floor.TileSheet.ImageSource,floor.TileIndex) ||
                 top!=null && DesertPond.Tile(top.TileSheet.ImageSource,top.TileIndex));
            if(beach && material==null && !AuthoredSurface(floor) && !AuthoredSurface(top))
            {
                if(BeachPierArt.DryBridge(BeachBack(x,y),top?.TileIndex??-1))water=false;
                if(BeachPierArt.BedRock(BeachBack(x,y)))water=true;
            }
            // 884 and 885 are planks on the first outdoor sheet and
            // diagonal bank sprites on the second. Match the sheet too.
            bool meadowBridge=meadowWest && water && !AuthoredSurface(floor) && !AuthoredSurface(top) &&
                MeadowlandCliffs.CreekBridge(x,y,FirstStone);
            bool timber=water && Terrain.TimberSpan(x,y,location.Map.Layers[0].LayerHeight,FirstStone);
            bool deck=beachPier || townDeck || timber || meadowBridge;
            if(Property("StardewPBR.Deck") is string value)
            {
                if(bool.TryParse(value,out bool flag))deck=flag;
                else Bad("StardewPBR.Deck");
            }
            // A vertical stack ends in a specific foot tile. Match the
            // rock above it on the same sheet so fences and stairs cannot
            // accidentally join the wall. Read beyond the capture boundary.
            int foot=0;
            if(material==null && !water && top!=null && buildings!=null && y>=2 &&
                top.TileSheet.ImageSource.Contains("outdoor",StringComparison.OrdinalIgnoreCase))
            {
                int Above(int n)=>buildings.Tiles[x,y-n] is { } t && t.TileSheet==top.TileSheet?t.TileIndex:-1;
                if(sprites?.OutdoorFoot(x,y) is int measured && measured>0)foot=measured;
                else if(sprites==null && Terrain.CliffStack(top.TileIndex,Above(1),Above(2),
                    y>=3 && (top.TileIndex is 365 or 371 or 396 or 443 or 539 or 542)?Above(3):-1))foot=top.TileIndex;
                else if(y>=3 && top.TileIndex is >=1956 and <=1958 && top.TileSheet.SheetWidth==25 &&
                    ShoreCatalog.Family(top.TileSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
                {
                    int frontCrest=Cell(front,x,y-3) is xTile.Tiles.StaticTile paintedCrest && paintedCrest.TileSheet==top.TileSheet
                        ?paintedCrest.TileIndex:-1;
                    if(CliffArt.Match(top.TileIndex,Above,frontCrest)!=null)foot=top.TileIndex;
                }
                else if(y>=4 && Terrain.SewerStack(top.TileIndex,Above(1),Above(2),Above(3),Above(4)))
                    foot=543;
                else if(top.TileIndex==444 && y>=6 && front!=null && x<front.LayerWidth && y<front.LayerHeight &&
                    front.Tiles[x,y] is {TileIndex:541} frontFoot && frontFoot.TileSheet==top.TileSheet &&
                    front.Tiles[x,y-1] is {TileIndex:516} frontToe && frontToe.TileSheet==top.TileSheet &&
                    buildings.Tiles[x,y-2] is {TileIndex:54} cheek && cheek.TileSheet.SheetWidth==16 &&
                    cheek.TileSheet.ImageSource.Contains("outdoor",StringComparison.OrdinalIgnoreCase) &&
                    Terrain.OverlaidStairCheek(Above(1),Above(3),Above(4),Above(5),Above(6)))
                    foot=541;
            }
            bool foregroundShelf=busRim && x<13 && y is >=9 and <=13;
            bool road=material==null && !water && !deck && floor!=null &&
                (busRoad && !foregroundShelf && TunnelArt.BusRoad(y,Stone(floor)) || tunnel && TunnelArt.Road(y,Stone(floor)));
            int? surfaceZ=Height("StardewPBR.Height")??(beachPier && deck?BeachPierArt.DeckRise:
                townDeck && deck || road || abutment?0:null);
            if(surfaceZ==null && !water && material==null && floor is { } plank &&
                plank.TileSheet.SheetWidth==10 && new RoomKey(IndoorWall.AtlasKey(plank.TileSheet.ImageSource),
                    plank.TileSheet.SheetWidth,plank.TileIndex).Planks)surfaceZ=0;
            if(road)foot=0;
            if(townTerrace && foot==369 && TownTerraces.JoinedReturn(WallTile,x,y))foot=0;
            byte tunnelSide=tunnel && material==null && surfaceZ==null?
                TunnelArt.Wall(y,Stone(top),FrontTile(x,y)):(byte)0;
            bool nativeCliff=material==null && !water && !deck && surfaceZ==null;
            if(nativeCliff)
            {
                if(flowerCliffs && FlowerDanceCliffs.NorthReturn(x,y))foot=0;
                if(flowerCliffs && FlowerDanceCliffs.NorthCourse(x,y,Stone(top),n=>WallTile(x,y-n)) is { } course)
                    foot=course.Foot;
                if(mineWall && MinePortal.WallFoot(x,y))foot=543;
                if(mineReturn && MinePortal.ReturnTrim(x,y))foot=0;
                if(quarryShoulder && QuarryShoulder.UpperTrim(x,y))foot=0;
                if(foot==0 && (islandNorth || islandSouth) && top is {TileSheet:{SheetWidth:32} islandSheet} &&
                    IslandArt.IsSheet(islandSheet.ImageSource))
                    foot=islandNorth?IslandArt.TraderCliffFoot(x,y,top.TileIndex):
                        ResortArt.CoveredCliffFoot(x,y,top.TileIndex);
            }
            bool tentOpening=false;
            if(foot==0 && islandNorth && buildings!=null && !water && !deck && material==null &&
                !surfaceZ.HasValue && y>=7 && top?.TileIndex is null or 541 or >=1198 and <=1203)
            {
                foot=TentFoot(buildings,front,x,y);
                tentOpening=foot!=0 && top==null;
            }
            bool hiddenCheek=foot==0 && islandNorth && top?.TileIndex==1370 && !water && !deck &&
                material==null && !surfaceZ.HasValue && TimberStairCheek(back,buildings,always,x,y);
            byte arch=0;
            if(y>=3 && buildings!=null && x<buildings.LayerWidth && y<buildings.LayerHeight)
            {
                var paint=buildings.Tiles[x,y-1];
                if(top?.TileIndex==443 && x+1<buildings.LayerWidth)paint=buildings.Tiles[x+1,y-1];
                if(paint is {TileIndex:>=1792 and <=1795} && paint.TileSheet.SheetWidth==25 &&
                    paint.TileSheet.ImageSource.Contains("outdoor",StringComparison.OrdinalIgnoreCase))
                {
                    int At(int col,int row)=>(uint)col<buildings.LayerWidth && (uint)row<buildings.LayerHeight &&
                        buildings.Tiles[col,row] is { } cell && cell.TileSheet==paint.TileSheet?cell.TileIndex:-1;
                    arch=Terrain.WaterfallArch(x,y,At);
                }
            }
            // Stairs are on Back. Their open, walkable center has no
            // Buildings tiles, so it cannot be inferred from rock alone.
            int stair=0;
            if(floor!=null && floor.TileSheet.ImageSource.Contains("outdoor",StringComparison.OrdinalIgnoreCase))
                stair=floor.TileSheet.SheetWidth switch {
                    16 when floor.TileIndex is 736 or 737 or 769 or 752 or 753 or 768=>floor.TileIndex,
                    25 when floor.TileIndex is 312 or 338 or 339 or 322 or 347 or 397=>floor.TileIndex,
                    _=>0
                };
            // Query the map collision rule on the game thread. Temporary
            // obstacles (crops, actors, buildings) don't divide a terrace.
            bool walkable=!water && !molten && floor!=null &&
                location.Passable(new Microsoft.Xna.Framework.Vector2(x,y));
            byte railBand=0;
            bool sleeper=tracks.Contains(x,y);
            if(nativeCliff && !molten && (sleeper || tracks.Return(x,y)!=null))
            {
                railBand=sleeper?TrackBeds.Track:TrackBeds.Shelter;
                foot=0;
                stair=0;
            }
            bool outdoor=top!=null && top.TileSheet.SheetWidth==25 &&
                top.TileSheet.ImageSource.Contains("outdoor",StringComparison.OrdinalIgnoreCase);
            byte taper=0;
            if(outdoor && top!.TileIndex is >=545 and <=548 && buildings!=null)
            {
                int At(int col,int row)=>(uint)col<buildings.LayerWidth && (uint)row<buildings.LayerHeight &&
                    buildings.Tiles[col,row] is { } cell && cell.TileSheet==top.TileSheet ?cell.TileIndex:-1;
                taper=CliffTaper.Foot(top.TileIndex,x,y,At);
            }
            byte rim=front!=null && x<front.LayerWidth && y<front.LayerHeight &&
                front.Tiles[x,y] is { } trim && trim.TileSheet.SheetWidth==25 &&
                trim.TileSheet.ImageSource.Contains("outdoor",StringComparison.OrdinalIgnoreCase)
                ?GrassTurn.Mark(trim.TileIndex):(byte)0;
            if(fossils && surfaceZ==null && material==null && !water && !deck && DesertCliff.FossilShelf(x,y))
                surfaceZ=DesertCliff.FossilRise;
            bool dry=material==null && !water && !deck && surfaceZ==null;
            int desertToe=fossils && dry && DesertCliff.FossilWall(x,y)?DesertCliff.FossilFoot:0;
            bool desertGrade=fossils && dry && DesertCliff.FossilGrade(x,y);
            bool desertRim=fossils && dry && DesertCliff.FossilRim(x,y,DesertTile(x,y));
            bool desertNorth=north && dry && (DesertCliff.NorthRim(x,y) ||
                west && DesertCliff.WestRim(x,y));
            bool desertSouth=south && dry && DesertCliff.SouthRim(x,y);
            bool desertMesa=mesa && dry && DesertCliff.MesaTile(x,y);
            bool treehouseTread=treehouse && dry && walkable && floor!=null &&
                IslandArt.IsSheet(floor.TileSheet.ImageSource) && (IslandTreehouseArt.Step(x,y,floor.TileIndex) ||
                    longStair && IslandTreehouseArt.LowerStep(x,y,floor.TileIndex));
            bool treehouseWall=longStair && dry && top!=null && IslandArt.IsSheet(top.TileSheet.ImageSource) &&
                IslandTreehouseArt.StairWall(x,y,top.TileIndex);
            bool sewerBackdrop=sewer && (SewerTile(front,x,y)==0 ||
                SewerTile(back,x,y)==0 && SewerTile(buildings,x,y)<1 && SewerTile(front,x,y)<1);
            bool orbitBackdrop=sewerBackdrop || southeast && dry && (floor==null || IslandEastTile(always,x,y)==17) ||
                islandEast && dry && (floor==null ||
                longStair && !walkable && IslandArt.IsSheet(floor.TileSheet.ImageSource) &&
                IslandTreehouseArt.BackdropTile(x,y,floor.TileIndex));
            bool mineOpening=nativeCliff && mineWall && walkable && MinePortal.Opening(x,y);
            bool gorgeBed=gorge && dry && GorgeBridge.BedTile(x,y,Stone(floor),Stone(top));
            bool quarryLanding=quarry!=null && dry && !gorgeBed && foot==0 && stair==0 &&
                quarry.Contains((x,y));
            bool westLanding=westGorge!=null && dry && !gorgeBed && foot==0 && stair==0 &&
                westGorge.Contains((x,y));
            if(gorgeBed)surfaceZ=0;
            if(quarryLanding)surfaceZ??=lakeGorge?0:WalkLevels.Rise;
            // The measured path can run clear across the map. Only pin
            // the actual abutment. The approach meets the low path at
            // the opposite rim and stops at the first solid rock course.
            bool approach=false;
            if(dry && !gorgeBed && quarry?.Count>0 && westGorge!=null && x>=QuarryLanding.WestRim)
            {
                int rock=Stone(top);
                // Trees and a grass return can hide a piece of the
                // landing. Do not cut a hole in the field below them.
                bool fringe=rock is 102 or 125 or 136 or 419 &&
                    (westGorge.Contains((x,y+1)) || westGorge.Contains((x-1,y+1)));
                approach=westLanding || fringe;
                // A walkable shore fixes both ends of the level deck.
                // The upper surface begins only at the back of the spur.
                if(approach && y<28)surfaceZ??=0;
                if(!approach && rock>=0 && SpriteProfiles.RockTile(rock))
                {
                    var stoneKey=new SpriteKey("outdoorsTileSheet",rock);
                    var stone=sprites?.AssetFor(stoneKey)??SpriteTile.Get(stoneKey);
                    int inside=stone.Side?stone.ShelfDirection:rock switch {441=>1,444=>-1,_=>0};
                    approach=inside!=0 && westGorge.Contains((x+inside,y)) &&
                        QuarryLanding.Approach((x+inside)*16,y*16)==WalkLevels.Rise;
                }
            }
            int? waterZ=Height("StardewPBR.WaterZ");
            if(beach && water && waterZ==null && BeachBack(x,y)>=0)waterZ=TidalArt.BeachWater;
            if(beachFarm && water && waterZ==null && floor!=null &&
                ShoreCatalog.Family(floor.TileSheet.ImageSource)=="island_tilesheet_1")waterZ=TidalArt.BeachWater;
            int northBank=water && !deck && surfaceZ==null && y>0 && !location.Water(x,y-1) &&
                material==null && waterZ==null?FirstStone(x,y):0;
            int mapIndex=y*back.LayerWidth+x;
            short? nativeWalk=(farmBasin??groveFloor)?[mapIndex] is >=0 and short datum?datum:null;
            WalkLevels.NativeStair? nativeStair=null;
            WalkLevels.Grade? nativeGrade=islandSouthSteps && nativeCliff?IslandSouthSteps.At(x,y):null;
            if(landing!=null && dry)
            {
                nativeGrade=landing.Grade(x,y);
                if(landing.Raised(x,y))nativeWalk=RoomLanding.Rise;
            }
            else if(fourCornersPassages && nativeCliff)
            {
                nativeGrade=FourCornersPassages.Grade(x,y);
                if(walkable)
                {
                    nativeWalk=FourCornersPassages.Field(x,y);
                    nativeStair=FourCornersPassages.Stair(x,y);
                }
                else if(nativeGrade is {Shape:WalkLevels.GradeShape.FullTile})nativeGrade=null;
                // The wide lower field begins beyond the two dirt toes.
                // Resolve it from the native map instead of the view origin.
                if(fourCornersCenter && dry && floor!=null && y>=43 && x is >=2 and <=77 &&
                    !orbitBackdrop && foot==0 && stair==0)
                    nativeWalk=0;
            }
            else if(walkPlan!=null && nativeCliff)
            {
                if(walkPlan.Levels[mapIndex]>=0)nativeWalk=walkPlan.Levels[mapIndex];
                if(walkPlan.Grades.TryGetValue(mapIndex,out var grade))nativeGrade=grade;
                if(walkPlan.Stairs is { } stairs)
                    foreach(var site in stairs)
                        if(site.CoversTile(x,y))
                        {
                            nativeStair=site;
                            break;
                        }
            }
            if(mountainTrail && nativeCliff && walkable && MountainTrailSteps.Stair.CoversTile(x,y))
                nativeStair=MountainTrailSteps.Stair;
            tiles[localY*columns+localX]=new(water||deck,deck,surfaceZ,
                waterZ,material,foot,stair,walkable,outdoor?Side(top!.TileIndex):0,taper,rim,arch,
                tentOpening && walkable || mineOpening || islandCavern && dry && walkable && IslandCavern.Mouth(x,y),desertToe,desertGrade,desertRim,desertNorth,hiddenCheek,
                BusStopBluff:busBluffs && dry && BusStopBluffs.Covers(x,y) &&
                    !(busCourse && BusStopBluffs.SharedFront(x,y)),
                BusStopRim:foregroundShelf && dry,
                EastApron:eastApron && dry && IslandApron.Covers(x,y),
                DesertSouth:desertSouth,DesertMesa:desertMesa,TreehouseTread:treehouseTread,OrbitBackdrop:orbitBackdrop && !treehouseWall,
                TreehouseLong:longStair && treehouseTread,TreehouseWall:treehouseWall,GorgeBed:gorgeBed,QuarryLanding:quarryLanding,WestGorgeLanding:westLanding,
                IslandWestLanding:westIsland && dry && IslandWestLanding.Covers(x,y),MineCeiling:mineOpening,
                BeachPier:beachPier && deck,SewerChannel:sewerChannel,
                GroveTerrace:secretGrove && SecretGrove.Covers(x,y) || groveEast && SecretGrove.CoversEast(x,y),
                GroveEastShelf:groveEast && SecretGrove.CoversEast(x,y),
                GroveSand:secretGrove && SecretGrove.Sand(x,y,IslandSand(x,y)),
                HilltopCreek:hilltopCreek && (x is >=10 and <=32 && y is >=28 and <=37 ||
                    x==31 && y==39 && WallTile(x,y)==444),
                GorgeSpur:gorgeSpur && x is >=87 and <=94 && y is >=27 and <=40,
                TownTerrace:townTerrace && x<88 && y<54,
                TownStoneStairs:townStoneStairs && (x is 20 or 21 && y is >=40 and <=49 ||
                    x is 48 or 49 && y is >=41 and <=50),
                QuarryShoulder:quarryShoulder && dry && QuarryShoulder.Covers(x,y),
                ForestFarmRim:forestRim && dry && ForestFarmRim.Covers(x,y),
                QuarryUpperToe:quarryUpper && dry && !walkable &&
                    x==QuarryShoulder.UpperToeColumn && y==QuarryShoulder.UpperToeRow,
                QuarryEastSide:quarryEast && dry && x is >=100 and <=108 && y<20,
                TunnelSide:tunnelSide,
                FourCornersCenter:fourCornersCenter && FourCornersCenter.Covers(x,y),
                FourCornersWest:fourCornersWest && dry && FourCornersWestTerrace.Covers(x,y),
                FourCornersPond:surfaceZ==null && material==null && waterZ==null &&
                    (eastPasturePond && FourCornersPassages.EastPond.Covers(x,y) ||
                     westPasturePond && FourCornersPassages.WestPond.Covers(x,y)),
                IslandOutlet:islandOutlet && IslandOutlet.Covers(x,y),
                IslandOutletShell:islandOutletShell && x is >=28 and <=34 && y is >=51 and <=60,
                IslandTrailReturn:islandTrailReturn && dry && IslandTrailReturn.Covers(x,y),
                IslandCavern:islandCavern && dry && IslandCavern.Covers(x,y),
                IslandShore:islandShore && dry && floor==null && IslandNortheast.Opening(x,y),
                IslandEastReturn:islandEastShelf && dry && IslandNortheast.GrassReturn(x,y,Stone(top)),
                IslandEastShelf:islandEastShelf && dry && stair==0 && foot==0 && IslandNortheast.EastShelf(x,y) &&
                    (BackTile(x,y)>=0 || IslandSand(x,y)==866 ||
                        IslandNortheast.SandLip(IslandEastTile(buildings,x,y))),
                IslandCavernShrub:islandCavern && dry && IslandCavern.ShrubTile(x,y,
                    (u,v)=>IslandEastTile(front,u,v),(u,v)=>IslandEastTile(buildings,u,v)),
                IslandSandCrossing:sandCrossing && dry && (IslandSandCrossing.Ground(x,y,IslandSand(x,y)) ||
                    IslandSandCrossing.TurnTile(x,y) && Stone(top)==441),
                BackwoodsBand:backwoods!=null && dry && foot==0?BackwoodsTrail.Band(x,y,backwoods,backwoodsShortcut):(byte)0,
                TrackSupport:railBand,HilltopShoulder:hilltopShoulder && x==65 && y==20,
                NorthBank:ShoreCap.NorthBank(northBank)?northBank:0,Molten:molten && !water,
                NativeWalk:nativeWalk,NativeGrade:nativeGrade,NativeStair:nativeStair,
                RiverlandRim:RiverlandRims.Tile(x,y,riverlandWest,riverlandNorth),
                NativeFlat:(farmBasin!=null || groveFloor!=null) && nativeWalk==0,
                WildernessRim:wilderness && farmBasin!=null && FarmWalkBasins.RimTile(x,y),
                WildernessPerimeter:nativeCliff && wildernessPerimeter && WildernessPerimeter.CoversTile(x,y),
                MeadowCreek:meadowWest && MeadowlandCliffs.CreekTile(x,y),MeadowBridge:meadowBridge && deck,
                TownStoneDeck:townDeck && deck,
                MeadowBridgeLanding:meadowWest && dry && x is >=24 and <=26 &&
                    y is 17 or 18 or 22 or 23 && MeadowlandCliffs.CreekBridge(25,20,FirstStone),
                IslandSoutheastCliff:southeast && y*16<IslandSoutheastCliffs.End,
                CalderaLava:calderaLava,
                MeadowCliff:nativeCliff && (meadowEast && MeadowlandCliffs.EastTile(x,y) ||
                    meadowWest && MeadowlandCliffs.WestTile(x,y)),
                StairCrown:outdoor && top!.TileIndex is 438 or 439,
                // These multi-layer assemblies have their own surveyed
                // surfaces. Reserve their footprint before projecting the
                // shared outdoor fields, including off-camera continuations.
                TimberDeck:timber && deck,PairedApproach:approach,LakeGorge:lakeGorge,SiteSurface:AuthoredSurface(floor) || AuthoredSurface(top) ||
                    mineWall && x*16>=MountainMineCliff.Left && x*16<MountainMineCliff.Right && y*16<MountainMineCliff.Bottom &&
                        (!SpriteProfiles.RockTile(Stone(top)) ||
                         x*16>=MountainMineCliff.ArchLeft-16 && x*16<=MountainMineCliff.ArchRight &&
                         y*16>=MountainMineCliff.ArchTop && y*16<MountainMineCliff.ArchBottom) ||
                    (quarryRim || westGorge!=null) && x>=QuarryLanding.WestRim,
                GroundFinish:floor==null?default:GroundRelief.Classify(floor.TileSheet.ImageSource,floor.TileIndex,
                    floor.TileIndexProperties.TryGetValue("Type",out var type)?type.ToString():null));
        }
        return tiles;
    }

    // Capture the neighboring alpha masks for an incomplete layout only
    // if its sheet could actually contain one of the corrected sprites.
    internal static bool HasReviewedSheet(xTile.Map map,IReadOnlyDictionary<SpriteKey,TerrainRole>? choices)=>
        choices is {Count:>0} && map.TileSheets.Any(sheet=>
        {
            string family=TerrainSprite.SheetFamily(sheet.ImageSource,sheet.SheetWidth);
            return choices.Keys.Any(k=>k.Family==family);
        });

    internal static TerrainLayout LayoutFor(xTile.Map map,bool town,bool forest,bool outdoorsMap)
    {
        if(town)return TerrainLayout.Town;
        if(forest)return TerrainLayout.Forest;
        if(!outdoorsMap || map.GetLayer("Buildings") is not { } walls || map.GetLayer("Back")==null)
            return TerrainLayout.Legacy;
        SpriteKey? Stone(int x,int y)
        {
            if(FirstFrame(walls.Tiles[x,y]) is not {TileIndex:>=0} tile)return null;
            string family=ShoreCatalog.Family(tile.TileSheet.ImageSource);
            string? sheet=tile.TileSheet.SheetWidth switch {
                25=>"outdoorsTileSheet",16=>"outdoorsTileSheet2",_=>null};
            return sheet!=null && family.Equals(sheet,StringComparison.OrdinalIgnoreCase)
                ?new SpriteKey(sheet,tile.TileIndex):null;
        }
        return TerrainSpriteMap.HasCourses(walls.LayerWidth,walls.LayerHeight,Stone)
            ?TerrainLayout.Outdoor:TerrainLayout.Legacy;
    }
}
