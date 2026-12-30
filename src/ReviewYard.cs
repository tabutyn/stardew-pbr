using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using MapLayer=xTile.Layers.Layer;
using xTile.Tiles;
using TileSize=xTile.Dimensions.Size;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

// The yard and its exhibit rooms are temporary locations reached through
// direct requests. The loaded save never registers them.
internal sealed partial class ReviewYard
{
    const string MapAsset="Mods/BallRoller.StardewPBR/ReviewYard";
    const string MapPrefix="StardewPBR_ReviewYard_";
    // Stardew updates unregistered locations with its reserved Temp prefix.
    const string TemporaryMapPrefix="Temp_"+MapPrefix;
    const string QueueKey="queue-";
    internal static string SavedMapName(string name)=>(name.StartsWith(TemporaryMapPrefix,StringComparison.Ordinal) || name.StartsWith("Temp_"+InteriorPrefix,StringComparison.Ordinal))
        ?name["Temp_".Length..]:name;
    internal static bool IsReviewMap(string name)=>SavedMapName(name).StartsWith(MapPrefix,StringComparison.Ordinal);
    internal static bool IsShoreMap(string name)=>SavedMapName(name).StartsWith(MapPrefix+ShoreLayout.Prefix,StringComparison.Ordinal);
    internal static bool IsQueueMap(string name)=>SavedMapName(name).StartsWith(MapPrefix+QueueKey,StringComparison.Ordinal);
    internal const int WaterStart=13;
    const int MapRows=20, LeftStart=4, RightMargin=7;
    internal const int WalkRow=17;
    const int FrontRow=WaterStart-1;
    const int ExhibitsPerSection=14;
    readonly IModHelper helper;
    readonly IMonitor log;
    readonly LiveLighting live;
    readonly WorldNotes notes;
    readonly SpriteInventory inventory;
    readonly WorldNoteEditor editor;
    List<Section> sections=new();
    Dictionary<string,SpriteEntry> entries=new(StringComparer.Ordinal);
    Dictionary<string,bool> comments=new(StringComparer.Ordinal);
    bool reviewLoaded;
    readonly List<Station> stations=new();
    List<WorldNote> markers=new();
    GameLocation? yard,origin;
    Point originTile;
    RenderSettings? priorClock;
    int originDirection,originClock,section,width;
    xTile.Map? reviewMap;
    string? reviewAsset;
    bool crossing;
    (int Section,bool Queue)? pendingStart;
    string SaveId=>Game1.uniqueIDForThisGame.ToString(System.Globalization.CultureInfo.InvariantCulture);
    internal bool Editing=>editor.Editing;
    internal bool Active=>yard!=null && (ReferenceEquals(yard,Game1.currentLocation) || InRoom);

    record Model(string Id,string Name,string Category);
    sealed record Exhibit(string Id,string Name,string Category,Func<int,Installation> Create):Model(Id,Name,Category);
    sealed record Section(string Key,string Label,(Exhibit Exhibit,bool Visible)[] Slots,ShoreLayout? Coast=null,CliffAssembly? Cliff=null,bool WaterTour=false);
    sealed record Installation(int Width,int FootY,Action<GameLocation> Place);
    sealed record Station(Model Exhibit,int Left,int Width,int FootY,string? Revision)
    {
        public bool Covers(float x)=>x>=Left*16-12 && x<(Left+Width)*16+12;
        public V3 Anchor=>new(Left*16,FootY,0);
    }

    internal ReviewYard(IModHelper helper,IMonitor log,LiveLighting live,WorldNotes notes,WorldNotesConfig config)
    {
        this.helper=helper;
        this.log=log;
        this.live=live;
        this.notes=notes;
        inventory=SpriteInventory.Open(helper.DirectoryPath,config.NotesFile,config.SpriteInventoryFile);
        editor=new(notes,log,enterSaves:true);
        notes.Changed+=()=>{if(Active)Reload();};
        helper.ConsoleCommands.Add("pbr_review","Open the sprite review queue or a fixed catalog section. Usage: pbr_review [queue|water [map number]|shoreline|cliffs|town|window|section].",Command);
        helper.Events.Content.AssetRequested+=(_,e)=>{
            if(reviewMap!=null && reviewAsset!=null && e.NameWithoutLocale.IsEquivalentTo(reviewAsset))
            {
                var map=reviewMap;
                e.LoadFrom(()=>map,AssetLoadPriority.Exclusive);
            }
        };
        helper.Events.Input.ButtonPressed+=Input;
        helper.Events.Input.MouseWheelScrolled+=(_,e)=>editor.Wheel(e.Delta);
        helper.Events.Display.Rendered+=(_,e)=>Draw(e.SpriteBatch);
        if(config.ReviewYardStartQueue || config.ReviewYardStartSection is >0)
            helper.Events.GameLoop.SaveLoaded+=(_,_)=>pendingStart=config.ReviewYardStartQueue || config.ReviewYardStartSection==1
                ?(0,true):(config.ReviewYardStartSection!.Value-1,false);
        helper.Events.GameLoop.UpdateTicked+=(_,_)=>Update();
        helper.Events.Player.Warped+=(_,e)=>{
            if(!e.IsLocalPlayer)return;
            if(ReviewWeather.Active(e.NewLocation) || ReviewWeather.Active(e.OldLocation))
                Game1.updateWeatherIcon();
            if(StudyWarp(e.NewLocation))return;
            if(ReferenceEquals(e.NewLocation,yard))
            {
                roomVisit=null;
                Arrived();
            }
            else if(ReferenceEquals(e.NewLocation,roomVisit?.Room))Arrived();
            else if(!crossing || ReferenceEquals(e.NewLocation,origin))
                Clear();
        };
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{
            pendingStart=null;
            EndStudy();
            Clear();
            RenderSettings.Current=RenderSettings.Current with {PreviewMinutes=null,SweepStart=null,Transition=null,IndirectPercent=100};
        };
    }

    void Command(string name,string[] args)
    {
        if(args.Length==1 && args[0].Equals("window",StringComparison.OrdinalIgnoreCase))ToggleStudy();
        else if(study!=null)return;
        else if(args.Length==0)Switch();
        else if(args.Length==1 && string.Equals(args[0],"queue",StringComparison.OrdinalIgnoreCase))Open(0,rebuildQueue:true);
        else if(args.Length is 1 or 2 && args[0].Equals("water",StringComparison.OrdinalIgnoreCase))
        {
            int page=1;
            if(args.Length==2 && (!int.TryParse(args[1],out page) || page<1 || page>CliffVisit.WaterMaps.Count))
                log.Log($"Use pbr_review water 1 through {CliffVisit.WaterMaps.Count}.",LogLevel.Info);
            else Open(page-1,water:true);
        }
        else if(args.Length==1 && args[0].Equals("shoreline",StringComparison.OrdinalIgnoreCase))Open(0,shoreline:true);
        else if(args.Length==1 && args[0].Equals("cliffs",StringComparison.OrdinalIgnoreCase))Open(0,cliffs:true);
        else if(args.Length==1 && args[0].Equals("town",StringComparison.OrdinalIgnoreCase))OpenTown();
        else if(args.Length==1 && int.TryParse(args[0],out int number) && number>0)Open(number-1,rebuildQueue:false);
        else log.Log("Usage: pbr_review [queue|water [map number]|shoreline|cliffs|town|window|section]",LogLevel.Info);
    }

    void Input(object? sender,ButtonPressedEventArgs e)
    {
        if(editor.Editing)
        {
            helper.Input.Suppress(e.Button);
            if(e.Button==SButton.MouseRight)editor.Close();
            else if(e.Button==SButton.MouseLeft)editor.Click(Game1.getMouseX(true),Game1.getMouseY(true));
            else if(e.Button.TryGetKeyboard(out var key))editor.Key(key);
            return;
        }
        if(LightingInput(e) || study!=null)return;
        if(e.Button==SButton.F10 && (Context.IsPlayerFree || Active && live.Orbiting))
        {
            helper.Input.Suppress(e.Button);
            if(live.CloseOrbitForReview())Switch();
            return;
        }
        if(e.Button==SButton.L && !Active && Context.IsWorldReady && (Context.IsPlayerFree || live.Orbiting) &&
            CliffVisit.ForAsset(Game1.currentLocation.mapPath.Value) is { } visit)
        {
            helper.Input.Suppress(e.Button);
            if(live.CloseOrbitForReview())Open(0,cliffs:true,fromNativeMap:visit);
            return;
        }
        bool bracket=e.Button is SButton.OemOpenBrackets or SButton.OemCloseBrackets;
        int step=e.Button==SButton.OemCloseBrackets?1:-1;
        if(bracket && Active && nativeCliff!=null && live.Orbiting && !live.TerrainEditorOpen)
        {
            helper.Input.Suppress(e.Button);
            if(live.CloseOrbitForReview())StepPage(step);
            return;
        }
        if(!Active || !Context.IsPlayerFree || live.Orbiting)return;
        if(e.Button==SButton.MouseRight && !InRoom && !crossing &&
            TryCampfire((e.Cursor.AbsolutePixels/4f).ToPoint()))
        {
            helper.Input.Suppress(e.Button);
            return;
        }
        if(e.Button==SButton.T && !InRoom)
        {
            helper.Input.Suppress(e.Button);
            OpenTown();
        }
        else if(e.Button==SButton.J && nativeCliff!=null && !crossing)
        {
            helper.Input.Suppress(e.Button);
            MoveToStop(helper.Input.IsDown(SButton.LeftShift) || helper.Input.IsDown(SButton.RightShift)?-1:1);
        }
        else if(e.Button==SButton.J && !ShorePages && !CliffPages)
        {
            helper.Input.Suppress(e.Button);
            JumpToNotes();
        }
        else if(e.Button==SButton.K && !InRoom)
        {
            helper.Input.Suppress(e.Button);
            if(helper.Input.IsDown(SButton.LeftShift) || helper.Input.IsDown(SButton.RightShift))
            {
                var pond=CliffVisit.Stops.Single(v=>v.Source=="Farm" && v.Label=="South pond");
                if(nativeCliff!=null && sections[section].Key==pond.MapKey)
                    MoveToStop(Array.IndexOf(sections[section].Cliff!.Visits,pond)-cliffStop);
                else Open(0,cliffs:true,fromNativeMap:pond,atStop:true);
            }
            else Open(0,rebuildQueue:true,shoreline:!ShorePages);
        }
        else if(e.Button==SButton.L && !InRoom)
        {
            helper.Input.Suppress(e.Button);
            if(helper.Input.IsDown(SButton.LeftShift) || helper.Input.IsDown(SButton.RightShift))
                Open(0,rebuildQueue:true,water:!WaterPages);
            else Open(0,rebuildQueue:true,cliffs:!CliffPages || WaterPages);
        }
        else if(bracket)
        {
            helper.Input.Suppress(e.Button);
            StepPage(step);
        }
        else if(e.Button==SButton.P)
        {
            helper.Input.Suppress(e.Button);
            var pixel=(e.Cursor.AbsolutePixels/4f).ToPoint();
            if(!RenderSettings.Current.Geometry3D){Hint("Enable 3D geometry to approve a model.");return;}
            if(live.ReviewPick(pixel,InRoom || AssemblyHit(pixel.X,pixel.Y)) is V3 hit)Approve(hit);
            else Hint("Point at a model to approve it.");
        }
        else if(e.Button==SButton.Z)
        {
            helper.Input.Suppress(e.Button);
            Reload();
            var mouse=new Vector2(Game1.getMouseX(true),Game1.getMouseY(true));
            var existing=markers.LastOrDefault(n=>TryScreen(n,out var point) && Vector2.DistanceSquared(point,mouse)<144);
            if(existing!=null){editor.Open(existing,true,live.ReviewScene);return;}
            var pixel=(e.Cursor.AbsolutePixels/4f).ToPoint();
            if(!RenderSettings.Current.Geometry3D){Hint("Enable 3D geometry to place a note.");return;}
            if(live.ReviewPick(pixel,includeFloor:true) is not V3 contact)
            {
                Hint("Point at the ground or a model and press Z once the scene loads.");
                return;
            }
            if(CreateNote(contact) is { } draft)editor.Open(draft,false,live.ReviewScene);
        }
    }

    void Switch()
    {
        if(InRoom)LeaveRoom();
        else if(Active)Leave();
        else Open(0,rebuildQueue:true);
    }

    void StepPage(int step)
    {
        if(!InRoom && sections.Count>1)Open((section+step+sections.Count)%sections.Count);
    }

    void Open(int index,bool fromRight=false,bool? rebuildQueue=null,bool shoreline=false,bool cliffs=false,
        bool town=false,CliffVisit? fromNativeMap=null,bool atStop=false,bool water=false)
    {
        if(crossing || InRoom || editor.Editing || !Context.IsPlayerFree)return;
        if(!LiveLighting.Available())
        {
            Hint("The review yard opens from a loaded single-player world.");
            return;
        }

        try
        {
            var pages=water?WaterSections():cliffs?CliffSections():shoreline?ShoreSections():rebuildQueue.HasValue || sections.Count==0?BuildSections(rebuildQueue??true):sections;
            if(town)
            {
                if(!pages.Any(page=>page.Key==TownStreet.Page))pages=BuildSections(true);
                index=pages.FindIndex(page=>page.Key==TownStreet.Page);
            }
            else if(fromNativeMap!=null)index=pages.FindIndex(page=>page.Key==fromNativeMap.MapKey);
            if(index<0 || index>=pages.Count)
            {
                Hint($"Review yard sections run from 1 to {pages.Count}.");
                return;
            }
            if(origin==null)
            {
                priorClock=RenderSettings.Current;
                RenderSettings.Current=priorClock.WithTime((int)Sky.Minutes(Sky.ReviewTime));
                origin=Game1.currentLocation;
                originTile=Game1.player.TilePoint;
                originDirection=Game1.player.FacingDirection;
                originClock=Game1.gameTimeInterval;
            }

            var page=pages[index];
            // Switching tours may keep the very same map. A warp to its
            // own name can skip Warped and leave the input gate closed.
            if(nativeCliff!=null && page.Key==sections[section].Key && page.Cliff?.Visit!=null)
            {
                sections=pages;
                section=index;
                MoveToStop(-cliffStop);
                return;
            }
            var placements=new List<(Station Station,Installation Placement)>();
            int next=7;
            foreach(var (item,visible) in page.Slots)
            {
                try
                {
                    var placement=item.Create(next);
                    if(visible)placements.Add((new(item,next,placement.Width,placement.FootY,
                        entries.GetValueOrDefault(item.Id)?.GeometryRevision),placement));
                    next+=placement.Width+6;
                }
                catch(Exception error){log.Log($"Couldn't prepare {item.Id} for review. {error.Message}",LogLevel.Warn);}
            }
            var native=page.Cliff?.Visit is { } visit?LoadCliff(visit):null;
            int newWidth=native?.Water.GetLength(0)??(page.Cliff!=null?CliffAssembly.Width:(page.Coast?.End??next)+RightMargin);
            var wet=native?.Water??new bool[newWidth,MapRows];
            if(nativeCliff!=null && reviewAsset!=null)helper.GameContent.InvalidateCache(reviewAsset);
            reviewMap=native?.Map??MakeMap(newWidth,page.Coast,page.Cliff,wet);
            reviewAsset=$"{MapAsset}/{page.Key}";
            helper.GameContent.InvalidateCache(reviewAsset);
            var location=new GameLocation(reviewAsset,TemporaryMapPrefix+page.Key);
            ReviewWeather.Attach(location);
            location.isOutdoors.Value=page.Cliff?.Visit?.Underground!=true;
            location.waterTiles=new WaterTiles(wet);

            stations.Clear();
            markers.Clear();
            nativeCliff=native;
            cliffStop=0;
            if(page.Key==TownStreet.Page)
            {
                foreach(var stop in TownStreet.Stops)
                    if(entries.TryGetValue(stop.Id,out var target))
                        stations.Add(new(new Model(stop.Id,target.Name,target.Category),stop.X,1,stop.Y*16,target.GeometryRevision));
            }
            else if(native!=null)
            {
                foreach(var ((x,y),ids) in native.Stations)
                foreach(string id in ids)
                    if(entries.TryGetValue(id,out var entry))
                        stations.Add(new(new Model(id,entry.Name,entry.Category),x,1,y*16,entry.GeometryRevision));
            }
            else if((page.Cliff?.Stations??page.Coast?.Water) is { } sites)
            {
                foreach(var ((x,y),id) in sites)
                {
                    if(id.Length==0)continue;
                    var entry=entries[id];
                    stations.Add(new(new Model(id,entry.Name,entry.Category),x,1,y*16,entry.GeometryRevision));
                }
            }
            foreach(var (station,placement) in placements)
            {
                try {placement.Place(location);stations.Add(station);}
                catch(Exception error){log.Log($"Couldn't place {station.Exhibit.Id} for review. {error.Message}",LogLevel.Warn);}
            }
            yard=location;
            sections=pages;
            section=index;
            width=newWidth;
            crossing=true;
            int count=sections.Sum(s=>s.Cliff?.Models.Length??s.Coast?.Models.Length??s.Slots.Count(slot=>slot.Visible));
            log.Log($"Review yard section {index+1}/{sections.Count}, {stations.Count} exhibits ({page.Label}), {count} catalog entries.",LogLevel.Trace);
            var entrance=page.Cliff?.Entrance??page.Coast?.Entrance??(LeftStart,FrontRow);
            var tile=new Point(fromRight && page.Cliff==null?width-RightMargin:entrance.X,entrance.Y);
            int direction=fromRight?3:1;
            if(native!=null)
            {
                if(fromNativeMap!=null)
                {
                    tile=atStop?new Point(fromNativeMap.X,fromNativeMap.Y):Game1.player.TilePoint;
                    direction=atStop?2:Game1.player.FacingDirection;
                    var visits=page.Cliff!.Visits;
                    var closest=visits.MinBy(stop=>Vector2.DistanceSquared(new(tile.X,tile.Y),new(stop.X,stop.Y)));
                    cliffStop=Array.IndexOf(visits,closest!);
                }
                tile=CliffLanding(native,location,tile);
            }
            Warp(location,tile,direction);
        }
        catch(Exception error)
        {
            crossing=false;
            if(!Active)Clear();
            log.Log($"Couldn't open the proxy review yard. {error}",LogLevel.Error);
            Hint("The review yard could not open. See the SMAPI log.");
        }
    }

    void Update()
    {
        if(study!=null)
        {
            if(InStudy)
            {
                Game1.gameTimeInterval=0;
                DragGain();
                if(!crossing && Game1.player.TilePoint.Y>=13 && Context.IsPlayerFree && !live.Orbiting)ToggleStudy();
            }
            return;
        }
        if(pendingStart is { } start && !crossing && !Game1.fadeToBlack &&
            Context.IsPlayerFree && LiveLighting.Available())
        {
            pendingStart=null;
            if(!Active)Open(start.Section,rebuildQueue:start.Queue);
        }
        if(!Active)return;
        editor.Update();
        // Leave plenty of time for reviewing without advancing the day.
        Game1.gameTimeInterval=0;
        if(crossing || editor.Editing || !Context.IsPlayerFree || live.Orbiting)return;
        if(pendingRoom!=null && !Game1.fadeToBlack){ContinueJump();return;}
        var position=Game1.player.TilePoint;
        if(InRoom)
        {
            if(position==roomVisit!.Exit)LeaveRoom();
            return;
        }
        if(nativeCliff!=null)return; // The original map boundary is part of the exhibit.
        if(position.Y<FrontRow && sections[section].Coast==null && sections[section].Cliff==null)return;
        int tile=position.X;
        if(tile>=width-2 && section+1<sections.Count)Open(section+1);
        else if(tile<=1 && section>0)Open(section-1,true);
    }

    void Leave()
    {
        if(crossing || origin==null)return;
        editor.Close();
        crossing=true;
        Warp(origin,originTile,originDirection);
        Game1.gameTimeInterval=originClock;
    }

    static void Warp(GameLocation place,Point tile,int direction)=>
        Game1.warpFarmer(new LocationRequest(place.NameOrUniqueName,place.isStructure.Value,place),tile.X,tile.Y,direction);

    void Clear()
    {
        editor.Close();
        pendingRoom=null;
        roomNotes.Clear();
        if(priorClock is { } clock)
        {
            RenderSettings.Current=RenderSettings.Current with {PreviewMinutes=clock.PreviewMinutes,SweepStart=clock.SweepStart,Transition=clock.Transition};
            priorClock=null;
        }
        yard=origin=null;
        roomVisit=null;
        if(nativeCliff!=null && reviewAsset!=null)helper.GameContent.InvalidateCache(reviewAsset);
        nativeCliff=null;
        reviewMap=null;
        reviewAsset=null;
        sections.Clear();
        entries.Clear();
        comments.Clear();
        reviewLoaded=false;
        stations.Clear();
        markers.Clear();
        crossing=false;
    }

    static void Hint(string text)=>Game1.addHUDMessage(new HUDMessage(text,2));

    xTile.Map MakeMap(int width,ShoreLayout? layout,CliffAssembly? cliff,bool[,] water)
    {
        static bool OutdoorSheet(TileSheet sheet)=>sheet.SheetWidth==ReviewRiver.AtlasColumns &&
            Path.GetFileNameWithoutExtension(sheet.ImageSource)
                .EndsWith("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase);
        var outdoor=Game1.getFarm().Map.TileSheets.FirstOrDefault(OutdoorSheet) ??
            helper.GameContent.Load<xTile.Map>("Maps/Farm_Fishing").TileSheets.First(OutdoorSheet);

        var map=new xTile.Map();
        map.Properties["Outdoors"]="T";
        map.Properties["NoFishing"]="T";
        var sheet=new TileSheet("outdoors",map,outdoor.ImageSource,outdoor.SheetSize,outdoor.TileSize);
        map.AddTileSheet(sheet);
        var size=new TileSize(width,MapRows);
        var tileSize=new TileSize(Game1.tileSize,Game1.tileSize);
        var back=new MapLayer("Back",map,size,tileSize);
        var banks=new MapLayer("Buildings",map,size,tileSize);
        map.AddLayer(back);
        map.AddLayer(banks);
        foreach(string name in new[]{"Front","AlwaysFront"})map.AddLayer(new MapLayer(name,map,size,tileSize));
        if(cliff!=null)
        {
            PlaceCliffs(map,sheet,back,banks,cliff);
            return map;
        }
        for(int y=0;y<MapRows;y++)
        for(int x=0;x<width;x++)
        {
            if(layout!=null)
            {
                if(layout.Sandy || layout.Water.ContainsKey((x,y)))continue;
                var ground=new StaticTile(back,sheet,BlendMode.Alpha,layout.Ground(x,y));
                ground.Properties["StardewPBR.Material"]="ground";
                back.Tiles[x,y]=ground;
                continue;
            }
            bool wet=ReviewRiver.Wet(x,y,width,WaterStart,WalkRow);
            water[x,y]=wet;
            var art=ReviewRiver.Art(x,y,width,WaterStart,WalkRow);
            var tile=new StaticTile(back,sheet,BlendMode.Alpha,art.Back);
            tile.Properties["StardewPBR.Material"]=wet?"water":"ground";
            if(wet)
            {
                tile.Properties["Water"]="T";
                tile.Properties["StardewPBR.WaterZ"]=ReviewRiver.WaterLevel.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            back.Tiles[x,y]=tile;
            if(art.Bank<0)continue;
            var bank=new StaticTile(banks,sheet,BlendMode.Alpha,art.Bank);
            banks.Tiles[x,y]=art.Wave<0?bank:new AnimatedTile(banks,
                new[]{bank,new StaticTile(banks,sheet,BlendMode.Alpha,art.Wave)},1000);
        }
        if(layout!=null)PlaceShores(map,sheet,back,banks,layout,water);
        return map;
    }

    // Prioritize familiar farm models and keep the regular catalog behind
    // them. The Fish Pond stays at the entrance for the review launcher.
    static readonly (string Key,string Label,string[] Ids)[] starterSections={
        ("farm","Everyday farm",new[]{"building:Fish Pond","(BC)130","building:Coop","building:Barn",
            "building:Silo","building:Shed","(O)621","(O)645","(BC)8","fence:322:False",
            "fence:322:True","(BC)BigChest","(O)599","(O)93"}),
        ("machines","Common machines",new[]{"(BC)13","(BC)12","(BC)15","(BC)24","(BC)16","(BC)10",
            "(BC)105","(BC)25","(BC)17","(BC)20","(BC)19","(BC)163","(BC)Dehydrator","(BC)FishSmoker"}),
        ("fields","Fields and trees",new[]{"grass:1","(O)390","(O)294",$"tree:1:{Tree.treeStage}",
            $"tree:2:{Tree.treeStage}",$"tree:3:{Tree.treeStage}","crop:472","crop:474","crop:481",
            "crop:487","crop:490","fruit-tree:633","clump:600","(O)710"}),
        ("furniture","Common furniture",new[]{"(F)0","(F)1120","(F)1280","(F)1414",
            "(F)1614","(F)1792","(F)2048","(F)2076","(F)1376","(F)1466"})
    };

    List<Section> BuildSections(bool queue)
    {
        Reload();
        if(reviewLoaded)
        {
            int approved=entries.Count(item=>Status(item.Key)==SpriteReview.Approved);
            int changed=entries.Count(item=>item.Value.ReviewedRevision!=null &&
                item.Value.ReviewedRevision!=item.Value.GeometryRevision);
            log.Log($"Object Review loaded {entries.Count} sprites, {approved} approved, {changed} revised since approval. Inventory {inventory.FilePath}",LogLevel.Info);
        }
        var catalog=Catalog(queue).ToArray();
        var pages=new List<Section>();
        if(queue)
        {
            var ordered=SpriteInventory.Queue(catalog,item=>item.Id,entries,comments).ToArray();
            var pickups=SpriteInventory.PickupQueue(ordered,item=>item.Id,Status).ToArray();
            int pickupPage=0;
            foreach(var page in pickups.Chunk(ExhibitsPerSection))
                pages.Add(new Section($"{QueueKey}pickups-{++pickupPage}","Loose pickups",page.Select(item=>(item,true)).ToArray()));
            int pageNumber=0;
            var items=ordered.ExceptBy(pickups.Select(item=>item.Id),item=>item.Id).ToLookup(item=>Status(item.Id));
            // A whole wall or river moves with its first pending review.
            var assemblies=Assemblies().Concat(CliffAssemblies()).Prepend(TownSection()).ToLookup(Priority);
            foreach(var status in Enum.GetValues<SpriteReview>())
            {
                var aisles=items[status].Chunk(ExhibitsPerSection).Select(page=>
                    new Section($"{QueueKey}{++pageNumber}",SpriteInventory.Label(status),page.Select(item=>(item,true)).ToArray()));
                pages.AddRange(SpriteInventory.Pages(status,aisles,assemblies[status],page=>page.Key));
            }
            return pages;
        }
        var byId=catalog.ToDictionary(e=>e.Id,StringComparer.Ordinal);
        var featured=new HashSet<string>(StringComparer.Ordinal);
        foreach(var (key,label,ids) in starterSections)
        {
            var slots=ids.Where(id=>byId.ContainsKey(id) && featured.Add(id))
                .Select(id=>(byId[id],true)).ToArray();
            if(slots.Length>0)pages.Add(new(key,label,slots));
        }

        // Do not renumber the existing map keys or shift the other slots.
        // World-space bank notes and terrain corrections use those keys.
        int oldPage=0;
        foreach(var group in catalog.GroupBy(e=>e.Category))
        foreach(var page in group.Chunk(ExhibitsPerSection))
        {
            string key=(++oldPage).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var slots=page.Select(e=>(Exhibit:e,Visible:!featured.Contains(e.Id))).ToArray();
            pages.Add(new(key,group.Key,slots));
        }
        pages.AddRange(Assemblies());
        pages.AddRange(CliffAssemblies());
        pages.Add(TownSection());
        return pages;
    }

    sealed class ReviewShippingBin : ShippingBin
    {
        internal ReviewShippingBin(Vector2 tile) : base(tile)=>initLid();

        // Keep the native proximity animation in the yard without
        // placing any of the player's items into that day's shipment.
        public override bool CanLeftClick(int x,int y)=>false;
        public override bool leftClicked()=>false;
        public override bool doAction(Vector2 tile,Farmer who)=>false;
    }

    // A plain Building draws the entire 256px sheet, including the winter
    // panel, light and bag. Use the same 48px source windows as JunimoHut
    // without running harvesting or creating a hut inventory in the yard.
    sealed class ReviewHut : Building
    {
        readonly int u;
        internal ReviewHut(Vector2 tile,int u):base("Junimo Hut",tile)=>this.u=u;
        public override Rectangle getSourceRect()=>new(u,0,Builder.HutWidth,Builder.HutHeight);
        public override bool doAction(Vector2 tile,Farmer who)=>false;
    }

    IEnumerable<Exhibit> Catalog(bool expanded)
    {
        var buildings=DataLoader.Buildings(Game1.content);
        foreach(var (id,data) in buildings.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            if(string.IsNullOrEmpty(data.Texture) || data.Size.X<=0 || data.Size.Y is <1 or >8)continue;
            yield return new($"building:{id}",id,"Buildings",x=>{
                var tile=new Vector2(x,FrontRow-data.Size.Y);
                if(id=="Junimo Hut" && data.Size.X*16==Builder.HutWidth && data.Size.Y*16==Builder.HutDepth)
                {
                    // One inventory entry, three independent buildings. A
                    // tile of ground between the footprints exposes the sides.
                    const int stride=Builder.HutStride/16;
                    return new((Builder.HutCount-1)*stride+data.Size.X,FrontRow*16,location=>{
                        bool winter=Game1.GetSeasonIndexForLocation(location)==3;
                        for(int i=0;i<Builder.HutCount;i++)
                        {
                            var hut=new ReviewHut(tile+new Vector2(i*stride,0),Builder.HutReviewU(i,winter));
                            hut.daysOfConstructionLeft.Value=0;
                            hut.daysUntilUpgrade.Value=0;
                            location.buildings.Add(hut);
                        }
                    });
                }
                Building model=id switch
                {
                    "Fish Pond"=>new FishPond(tile){nettingStyle={Value=3}},
                    "Pet Bowl"=>new PetBowl(tile){watered={Value=true}},
                    "Shipping Bin"=>new ReviewShippingBin(tile),
                    _=>new ReviewBuilding(this,id,tile,data)
                };
                // Exhibit doors use an isolated review room when available.
                model.indoors.Value=null;
                model.nonInstancedIndoorsName.Value=null;
                model.daysOfConstructionLeft.Value=0;
                model.daysUntilUpgrade.Value=0;
                return new(data.Size.X,FrontRow*16,location=>location.buildings.Add(model));
            });
        }
        foreach(var (id,data) in DataLoader.BigCraftables(Game1.content).OrderBy(p=>p.Key,StringComparer.Ordinal))
            yield return ObjectExhibit("(BC)"+id,data.Name,"Craftables");
        foreach(var id in DataLoader.Furniture(Game1.content).Keys.OrderBy(id=>id,StringComparer.Ordinal))
        {
            string item="(F)"+id;
            string name=ItemRegistry.GetData(item)?.InternalName??id;
            yield return new(item,name,"Furniture",x=>{
                var furniture=(Furniture)ItemRegistry.Create(item);
                var size=furniture.GetBoundingBox().Size;
                int height=Math.Max(1,(size.Y+63)/64);
                int row=FrontRow-height;
                furniture.TileLocation=new Vector2(x,row);
                furniture.updateDrawPosition();
                return new(Math.Max(1,(size.X+63)/64),FrontRow*16,location=>location.furniture.Add(furniture));
            });
        }
        var smallObjects=new[]{("(O)599","Sprinkler"),("(O)621","Quality Sprinkler"),
            ("(O)645","Iridium Sprinkler"),("(O)93","Torch"),("(O)710","Crab Pot"),
            ("(O)463","Drum Block"),("(O)464","Flute Block"),("(O)390","Stone"),("(O)294","Twig")};
        // The loose Stone is a pickup. Breakable rocks and placed tools
        // keep the native world object path instead.
        foreach(var (item,label) in smallObjects)
            yield return ObjectExhibit(item,label,"Small objects",spawned:item=="(O)390");
        foreach(string id in new[]{"322","323","324","298"})
        foreach(bool gate in new[]{false,true})
            yield return new($"fence:{id}:{gate}",gate?"Gate":"Fence","Fences and gates",x=>{
                int row=FrontRow-1;
                return new(3,FrontRow*16,location=>{
                    for(int dx=0;dx<3;dx++)
                    {
                        var tile=new Vector2(x+dx,row);
                        location.objects[tile]=new Fence(tile,id,gate && dx==1);
                    }
                });
            });
        foreach(string type in DataLoader.WildTrees(Game1.content).Keys.OrderBy(id=>id,StringComparer.Ordinal))
        {
            foreach(int stage in new[]{Tree.bushStage,Tree.treeStage})
                yield return new($"tree:{type}:{stage}",$"Tree {type} · stage {stage}","Vegetation and resources",x=>{
                    var tile=new Vector2(x+2,FrontRow-1);
                    return new(5,FrontRow*16,location=>location.terrainFeatures[tile]=new Tree(type,stage));
                });
        }
        foreach(string id in DataLoader.FruitTrees(Game1.content).Keys.OrderBy(id=>id,StringComparer.Ordinal))
            yield return new($"fruit-tree:{id}",$"{ItemRegistry.GetData(id)?.InternalName??id} · mature tree","Fruit trees",x=>
                new(5,FrontRow*16,location=>{
                    var tile=new Vector2(x+2,FrontRow-1);
                    location.terrainFeatures[tile]=new FruitTree(id,FruitTree.treeStage);
                }));
        foreach(string id in DataLoader.Crops(Game1.content).Keys.OrderBy(id=>id,StringComparer.Ordinal))
            yield return new($"crop:{id}",ItemRegistry.GetData(id)?.InternalName??id,"Crops",x=>
                new(1,FrontRow*16,location=>{
                    int row=FrontRow-1;
                    var crop=new Crop(id,x,row,location);
                    crop.growCompletely();
                    location.terrainFeatures[new Vector2(x,row)]=new HoeDirt(HoeDirt.dry,crop);
                }));
        yield return new("grass:1","Grass","Vegetation and resources",x=>
            new(1,FrontRow*16,location=>location.terrainFeatures[new Vector2(x,FrontRow-1)]=new Grass(1,4)));
        foreach(var (index,label) in new[]{(600,"Stump"),(602,"Fallen log"),(622,"Boulder")})
            yield return new($"clump:{index}",label,"Vegetation and resources",x=>
                new(2,FrontRow*16,location=>location.resourceClumps.Add(
                    new ResourceClump(index,2,2,new Vector2(x,FrontRow-2)))));
        if(!expanded)yield break;
        var displayed=smallObjects.Select(item=>item.Item1).ToHashSet(StringComparer.Ordinal);
        foreach(var (key,data) in DataLoader.Objects(Game1.content).OrderBy(pair=>pair.Key,StringComparer.Ordinal))
        {
            string id="(O)"+key;
            if(data.Type=="Ring" || displayed.Contains(id))continue;
            yield return ObjectExhibit(id,data.Name,"Objects",spawned:true);
        }
    }

    static Exhibit ObjectExhibit(string id,string name,string category,bool spawned=false)=>new(id,name,category,x=>{
        var tile=new Vector2(x,FrontRow-1);
        // ItemRegistry returns the inventory object. A placed campfire
        // uses Stardew's Torch subclass to draw flames and change state.
        var item=id is "(BC)146" or "(BC)278"?new StardewValley.Torch(id[4..],true):
            (StardewValley.Object)ItemRegistry.Create(id);
        if(LiveObjects.Campfire(item))item.isOn.Value=false;
        item.TileLocation=tile;
        // Constructors can randomly mirror field objects. Show loose
        // exhibits in the same orientation as a native drop or held stack.
        if(spawned && DropGeometry.LooseStack(ForageArt.Item(id)))item.flipped.Value=false;
        item.IsSpawnedObject=spawned;
        return new(1,FrontRow*16,location=>location.objects[tile]=item);
    });

    // Use the picked surface so the exhibit can be operated from
    // across the water, even when its anchor is outside interaction range.
    bool TryCampfire(Point pixel)
    {
        if(yard==null || live.ReviewPick(pixel) is not V3 hit || StationAt(hit) is not { } station ||
            station.Exhibit.Id is not ("(BC)146" or "(BC)278") ||
            !yard.objects.TryGetValue(new Vector2(station.Left,FrontRow-1),out var item) ||
            item is not StardewValley.Torch fire || item.QualifiedItemId!=station.Exhibit.Id)return false;
        // 278 normally opens the cooking menu. In this temporary yard
        // only, let it demonstrate the fire state like the other hearth.
        if(item.QualifiedItemId=="(BC)146")return fire.checkForAction(Game1.player,false);
        fire.isOn.Value=!fire.isOn.Value;
        if(fire.isOn.Value)fire.initializeLightSource(fire.TileLocation,false);
        else fire.performRemoveAction();
        return true;
    }

    internal WorldNote? CreateNote(V3 hit)
    {
        // An aisle spans a whole column. Its bare floor must never
        // open a review against the machine at the far end of it.
        if(Active && !InRoom && GroundSprite.At(live.ReviewScene,hit.X,hit.Y,hit.Z) &&
            !AssemblyHit((int)hit.X,(int)MathF.Floor(hit.Y-hit.Z)))
            return new WorldNote {Map=SavedMapName(yard!.NameOrUniqueName),Save=SaveId,X=hit.X,Y=hit.Y,Z=hit.Z};
        var station=StationAt(hit);
        if(station==null)
        {
            // Unidentified pieces are precisely what a map audit should
            // capture. Keep a positional note without approving a neighbor.
            if((InTown || WaterPages) && !InRoom)
                return new WorldNote {Map=SavedMapName(yard!.NameOrUniqueName),Save=SaveId,X=hit.X,Y=hit.Y,Z=hit.Z};
            return null;
        }
        var local=InRoom?hit:hit-station.Anchor;
        return new WorldNote{
            Map=SavedMapName(Game1.currentLocation.NameOrUniqueName),Save=SaveId,X=hit.X,Y=hit.Y,Z=hit.Z,
            ModelId=station.Exhibit.Id,ModelName=station.Exhibit.Name,ModelRevision=station.Revision,
            ModelX=local.X,ModelY=local.Y,ModelZ=local.Z
        };
    }

    internal V3? NotePosition(WorldNote note)
    {
        if(!Active)return null;
        if(InRoom)
        {
            if(SavedMapName(note.Map)!=SavedMapName(roomVisit!.Room.NameOrUniqueName))return null;
            return float.IsFinite(note.X) && float.IsFinite(note.Y) && float.IsFinite(note.Z)
                ?new V3(note.X,note.Y,note.Z):null;
        }
        if(IsInteriorMap(note.Map))return null;
        // The Town page has one persistent map space. Markers at the
        // far end of town must survive loading a different camera crop.
        if(note.ModelId!=null && InTown)
            return SavedMapName(note.Map)==MapPrefix+TownStreet.Page && Streets.Models.Contains(note.ModelId) &&
                float.IsFinite(note.X) && float.IsFinite(note.Y) && float.IsFinite(note.Z)
                ?new V3(note.X,note.Y,note.Z):null;
        if(note.ModelId==null)
            return SavedMapName(note.Map)==SavedMapName(yard!.NameOrUniqueName) &&
                float.IsFinite(note.X) && float.IsFinite(note.Y) && float.IsFinite(note.Z)
                ?new V3(note.X,note.Y,note.Z):null;
        // A terrain frame occurs on several different bends. Keep its note
        // on the exact join that was clicked, even when the queue reorders.
        if(IsShoreMap(note.Map) || IsCliffMap(note.Map))
        {
            if(SavedMapName(note.Map)!=SavedMapName(yard!.NameOrUniqueName) ||
                YardStation(note.X,note.Y-note.Z)?.Exhibit.Id!=note.ModelId)return null;
            return new V3(note.X,note.Y,note.Z);
        }
        var station=stations.FirstOrDefault(s=>s.Exhibit.Id==note.ModelId);
        if(station==null || note.ModelX is not float x || note.ModelY is not float y || note.ModelZ is not float z ||
            !float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z))return null;
        return station.Anchor+new V3(x,y,z);
    }

    Station? StationAt(V3 hit)=>InRoom?roomVisit!.Station:Active?YardStation(hit.X,hit.Y-hit.Z):null;

    SpriteReview Status(string id)=>SpriteInventory.Status(id,entries,comments);

    bool Approved(Station station)=>station.Revision!=null &&
        entries.GetValueOrDefault(station.Exhibit.Id)?.ReviewedRevision==station.Revision;

    internal void Approve(V3 hit)
    {
        if(StationAt(hit) is not { } station){Hint("Point at a model to approve it.");return;}
        Reload();
        if(!reviewLoaded){Hint("The sprite inventory could not be read.");return;}
        string id=station.Exhibit.Id;
        bool revoke=Approved(station);
        if(!revoke && comments.GetValueOrDefault(id)){Hint("This model has open feedback. Resolve it before approving.");return;}
        if(station.Revision is not { } revision){Hint("This model still needs a geometry revision.");return;}
        try
        {
            if(!(revoke?inventory.Revoke(id,revision):inventory.Approve(id,revision,DateTime.UtcNow)))
            {
                Hint("This revision is unavailable for approval.");
                return;
            }
            Reload();
            log.Log($"Object Review saved {(revoke?"removal":"approval")} for {id} at {revision} in {inventory.FilePath}.",LogLevel.Trace);
            Hint(revoke?$"Approval removed for {station.Exhibit.Name}":$"Approved {station.Exhibit.Name}");
        }
        catch(Exception error)
        {
            log.Log($"Couldn't save sprite approval. {error.Message}",LogLevel.Warn);
            Hint("The sprite approval could not be saved.");
        }
    }

    void Reload()
    {
        reviewLoaded=false;
        markers.Clear();
        roomNotes.Clear();
        try
        {
            var saved=notes.Load();
            markers=saved.Where(n=>(n.ModelId!=null || n.Save==SaveId) && NotePosition(n)!=null).ToList();
            IndexRooms(saved);
            comments=SpriteInventory.Comments(saved);
            entries=inventory.Load();
            reviewLoaded=true;
        }
        catch(Exception error){log.Log($"Couldn't load the sprite inventory or review notes. {error.Message}",LogLevel.Warn);}
    }

    bool TryScreen(WorldNote n,out Vector2 screen)
    {
        screen=default;
        if(NotePosition(n) is not V3 p)return false;
        float sx=Game1.uiViewport.Width/(float)Game1.viewport.Width;
        float sy=Game1.uiViewport.Height/(float)Game1.viewport.Height;
        screen=new((p.X*4-Game1.viewport.X)*sx,((p.Y-p.Z)*4-Game1.viewport.Y)*sy);
        return true;
    }

    static void DrawLabel(SpriteBatch batch,string text,int y)
    {
        const int margin=18;
        float width=Game1.uiViewport.Width-2*margin;
        var font=Game1.smallFont;
        if(width<font.MeasureString("…").X)return;
        if(font.MeasureString(text).X>width)
        {
            var elements=System.Globalization.StringInfo.ParseCombiningCharacters(text);
            int end=elements.Length-1;
            do {text=text[..elements[end--]]+"…";}
            while(end>=0 && font.MeasureString(text).X>width);
        }
        Utility.drawTextWithShadow(batch,text,font,new Vector2(margin,y),Color.White);
    }

    void Draw(SpriteBatch b)
    {
        if(Game1.game1.takingMapScreenshot)return;
        if(InStudy){StudyLegend(b);return;}
        if(!Active || live.Orbiting)return;
        var cursor=helper.Input.GetCursorPosition().AbsolutePixels/4f;
        var station=InRoom?roomVisit!.Station:YardStation(cursor.X,cursor.Y);
        string page=InRoom?$"{station!.Exhibit.Name} interior  ·  F10 returns to the aisle":
            $"{section+1}/{sections.Count}  ·  {sections[section].Label}";
        if(!InRoom)
        {
            if(nativeCliff!=null)
            {
                var visits=sections[section].Cliff!.Visits;
                var title=$"{section+1}/{sections.Count}  ·  {visits[cliffStop].Label}";
                var nextStop=$"J {cliffStop+1}/{visits.Length}";
                page=WaterPages?$"Water {title}  ·  [ ] Maps  ·  {nextStop}  ·  Shift+L Queue":
                    $"{title}  ·  [ ] Areas  ·  {nextStop}  ·  F10 Return";
            }
            if(!WaterPages)
            {
                if(!InTown)page+="  ·  T Town";
                page+=ShorePages?"  ·  K Queue":"  ·  K Shoreline";
                page+=CliffPages?"  ·  L Queue":"  ·  L Cliffs";
                if(!CliffPages)page+="  ·  Shift+L Water";
            }
        }
        if(nativeCliff==null && !ShorePages && !CliffPages && NextRoom() is { } next)
            page+=$"  ·  J  {next.Name} ({next.Count} open)";
        DrawLabel(b,page,20);
        if(station!=null)
        {
            string id=station.Exhibit.Id;
            var status=SpriteInventory.Label(Status(id));
            string name=InRoom?status:$"{station.Exhibit.Name}  ·  {status}";
            if(roomNotes.Find(r=>r.Id==id) is { } room)name+=$"  ·  {room.Count} open inside";
            if(Approved(station))name+="  ·  P  Undo approval";
            else if(station.Revision!=null && !comments.GetValueOrDefault(id))name+="  ·  P  Approve";
            DrawLabel(b,name,44);
        }
        foreach(var note in markers)
            if(TryScreen(note,out var point))WorldNoteEditor.Marker(b,point,note.Resolved);
        editor.Draw(b);
        if(editor.Editing)
        {
            var pointer=new Vector2(Game1.getMouseX(true),Game1.getMouseY(true));
            SurfaceCursor.DrawPointer(b,pointer,4f*Game1.uiViewport.Width/Game1.viewport.Width);
        }
    }
}
