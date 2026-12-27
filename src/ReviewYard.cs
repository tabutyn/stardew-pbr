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

// A temporary location reached by a direct LocationRequest. It is never added
// to the game's locations list and never has a bed, exit trigger or save data.
internal sealed class ReviewYard
{
    const string MapAsset="Mods/BallRoller.StardewPBR/ReviewYard";
    const string MapPrefix="StardewPBR_ReviewYard_";
    internal static bool IsReviewMap(string name)=>name.StartsWith(MapPrefix,StringComparison.Ordinal);
    const int WaterStart=13, MapRows=20, LeftStart=4, RightMargin=7;
    internal const int WalkRow=17;
    const int ExhibitsPerSection=14;
    readonly IModHelper helper;
    readonly IMonitor log;
    readonly LiveLighting live;
    readonly WorldNotes notes;
    readonly WorldNoteEditor editor;
    readonly List<Section> sections=new();
    readonly List<Station> stations=new();
    List<WorldNote> markers=new();
    GameLocation? yard,origin;
    Point originTile;
    int originDirection,originClock,section,width;
    xTile.Map? reviewMap;
    string? reviewAsset;
    bool crossing;
    int? pendingStartSection;
    string SaveId=>Game1.uniqueIDForThisGame.ToString(System.Globalization.CultureInfo.InvariantCulture);
    internal bool Editing=>editor.Editing;
    internal bool Active=>yard!=null && ReferenceEquals(yard,Game1.currentLocation);

    sealed record Exhibit(string Id,string Name,string Category,Func<int,Installation> Create);
    sealed record Section(string Key,string Label,(Exhibit Exhibit,bool Visible)[] Slots);
    sealed record Installation(int Width,int FootY,Action<GameLocation> Place);
    sealed record Station(Exhibit Exhibit,int Left,int Width,int FootY)
    {
        public bool Covers(float x)=>x>=Left*16-12 && x<(Left+Width)*16+12;
        public V3 Anchor=>new(Left*16,FootY,0);
    }

    internal ReviewYard(IModHelper helper,IMonitor log,LiveLighting live,WorldNotes notes,int? startSection)
    {
        this.helper=helper;
        this.log=log;
        this.live=live;
        this.notes=notes;
        editor=new(notes,log,enterSaves:true);
        helper.ConsoleCommands.Add("pbr_review","Open or leave the proxy review yard. Usage: pbr_review [section].",Command);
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
        if(startSection is int number && number>0)
            helper.Events.GameLoop.SaveLoaded+=(_,_)=>pendingStartSection=number-1;
        helper.Events.GameLoop.UpdateTicked+=(_,_)=>Update();
        helper.Events.Player.Warped+=(_,e)=>{
            if(!e.IsLocalPlayer)return;
            if(ReferenceEquals(e.NewLocation,yard))
            {
                crossing=false;
                editor.Close();
                Reload();
            }
            else if(!crossing || ReferenceEquals(e.NewLocation,origin))
                Clear();
        };
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{
            pendingStartSection=null;
            Clear();
        };
    }

    void Command(string name,string[] args)
    {
        if(args.Length==0)Switch();
        else if(args.Length==1 && int.TryParse(args[0],out int number) && number>0)Open(number-1);
        else log.Log("Usage: pbr_review [section]",LogLevel.Info);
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
        if(e.Button==SButton.F10 && Context.IsPlayerFree)
        {
            helper.Input.Suppress(e.Button);
            Switch();
            return;
        }
        if(!Active || !Context.IsPlayerFree || live.Orbiting)return;
        if(e.Button is SButton.OemOpenBrackets or SButton.OemCloseBrackets)
        {
            helper.Input.Suppress(e.Button);
            Open(section+(e.Button==SButton.OemCloseBrackets?1:-1));
        }
        else if(e.Button==SButton.MouseRight)
        {
            helper.Input.Suppress(e.Button);
            Reload();
            var mouse=new Vector2(Game1.getMouseX(true),Game1.getMouseY(true));
            var existing=markers.LastOrDefault(n=>TryScreen(n,out var point) && Vector2.DistanceSquared(point,mouse)<144);
            if(existing!=null){editor.Open(existing,true,Reload);return;}
            var pixel=(e.Cursor.AbsolutePixels/4f).ToPoint();
            if(live.ReviewPick(pixel) is not V3 contact)
            {
                Hint("Right-click a model surface. Wait for lighting to load after entering.");
                return;
            }
            if(CreateNote(contact) is { } draft)editor.Open(draft,false,Reload);
        }
        // Keep the display in its original state. F6's left drag still
        // enters the normal orbit inspector with the native input path.
        else if(!(e.Button==SButton.MouseLeft && live.InspectionMode!=DisplayMode.Lit) &&
            (e.Button.IsUseToolButton() || e.Button.IsActionButton()))helper.Input.Suppress(e.Button);
    }

    void Switch()
    {
        if(Active)Leave();
        else Open(0);
    }

    void Open(int index,bool fromRight=false)
    {
        if(crossing || !Context.IsPlayerFree)return;
        if(!LiveLighting.Available())
        {
            Hint("The review yard opens from a loaded single-player world.");
            return;
        }

        try
        {
            if(sections.Count==0)BuildSections();
            if(index<0 || index>=sections.Count)
            {
                Hint($"Review yard sections run from 1 to {sections.Count}.");
                return;
            }
            if(origin==null)
            {
                origin=Game1.currentLocation;
                originTile=Game1.player.TilePoint;
                originDirection=Game1.player.FacingDirection;
                originClock=Game1.gameTimeInterval;
            }

            var page=sections[index];
            var placements=new List<(Station Station,Installation Placement)>();
            int next=7;
            foreach(var (item,visible) in page.Slots)
            {
                try
                {
                    var placement=item.Create(next);
                    if(visible)placements.Add((new(item,next,placement.Width,placement.FootY),placement));
                    next+=placement.Width+6;
                }
                catch(Exception error){log.Log($"Couldn't prepare {item.Id} for review. {error.Message}",LogLevel.Warn);}
            }
            int newWidth=next+RightMargin;
            reviewMap=MakeMap(newWidth);
            reviewAsset=$"{MapAsset}/{page.Key}";
            helper.GameContent.InvalidateCache(reviewAsset);
            var location=new GameLocation(reviewAsset,$"{MapPrefix}{page.Key}");
            location.isOutdoors.Value=true;
            var wet=new bool[newWidth,MapRows];
            for(int y=WaterStart;y<WalkRow;y++)
            for(int x=ReviewRiver.Left;x<newWidth-ReviewRiver.Left;x++)
                wet[x,y]=true;
            location.waterTiles=new WaterTiles(wet);

            stations.Clear();
            markers.Clear();
            foreach(var (station,placement) in placements)
            {
                try {placement.Place(location);stations.Add(station);}
                catch(Exception error){log.Log($"Couldn't place {station.Exhibit.Id} for review. {error.Message}",LogLevel.Warn);}
            }
            yard=location;
            section=index;
            width=newWidth;
            crossing=true;
            int count=sections.Sum(s=>s.Slots.Count(slot=>slot.Visible));
            log.Log($"Review yard section {index+1}/{sections.Count}, {stations.Count} exhibits ({page.Label}), {count} catalog entries.",LogLevel.Trace);
            Warp(location,new Point(fromRight?width-RightMargin:LeftStart,WalkRow),fromRight?3:1);
            Hint($"Review yard  {index+1}/{sections.Count}  ·  {page.Label}  ·  Right-click to note  ·  F10 to leave");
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
        if(pendingStartSection is int index && !crossing && !Game1.fadeToBlack &&
            Context.IsPlayerFree && LiveLighting.Available())
        {
            pendingStartSection=null;
            if(!Active)Open(index);
        }
        if(!Active)return;
        // Leave plenty of time for reviewing without advancing the day.
        Game1.gameTimeInterval=0;
        if(crossing || editor.Editing || !Context.IsPlayerFree || live.Orbiting)return;
        var position=Game1.player.TilePoint;
        if(position.Y<WalkRow)return;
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
        yard=origin=null;
        reviewMap=null;
        reviewAsset=null;
        sections.Clear();
        stations.Clear();
        markers.Clear();
        crossing=false;
    }

    static void Hint(string text)=>Game1.addHUDMessage(new HUDMessage(text,2));

    xTile.Map MakeMap(int width)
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
        for(int y=0;y<MapRows;y++)
        for(int x=0;x<width;x++)
        {
            bool wet=ReviewRiver.Wet(x,y,width,WaterStart,WalkRow);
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

    void BuildSections()
    {
        var catalog=Catalog().ToArray();
        var byId=catalog.ToDictionary(e=>e.Id,StringComparer.Ordinal);
        var featured=new HashSet<string>(StringComparer.Ordinal);
        foreach(var (key,label,ids) in starterSections)
        {
            var slots=ids.Where(id=>byId.ContainsKey(id) && featured.Add(id))
                .Select(id=>(byId[id],true)).ToArray();
            if(slots.Length>0)sections.Add(new(key,label,slots));
        }

        // Do not renumber the existing map keys or shift the other slots.
        // World-space bank notes and terrain corrections use those keys.
        int oldPage=0;
        foreach(var group in catalog.GroupBy(e=>e.Category))
        foreach(var page in group.Chunk(ExhibitsPerSection))
        {
            string key=(++oldPage).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var slots=page.Select(e=>(Exhibit:e,Visible:!featured.Contains(e.Id))).ToArray();
            sections.Add(new(key,group.Key,slots));
        }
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

    static IEnumerable<Exhibit> Catalog()
    {
        var buildings=DataLoader.Buildings(Game1.content);
        foreach(var (id,data) in buildings.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            if(string.IsNullOrEmpty(data.Texture) || data.Size.X<=0 || data.Size.Y is <1 or >8)continue;
            yield return new($"building:{id}",id,"Buildings",x=>{
                var tile=new Vector2(x,WaterStart-data.Size.Y);
                Building model=id switch
                {
                    "Fish Pond"=>new FishPond(tile){nettingStyle={Value=3}},
                    "Pet Bowl"=>new PetBowl(tile){watered={Value=true}},
                    "Shipping Bin"=>new ReviewShippingBin(tile),
                    _=>new Building(id,tile)
                };
                // Model fixtures never need a real building interior.
                model.indoors.Value=null;
                model.daysOfConstructionLeft.Value=0;
                model.daysUntilUpgrade.Value=0;
                return new(data.Size.X,WaterStart*16,location=>location.buildings.Add(model));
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
                int row=WaterStart-height;
                furniture.TileLocation=new Vector2(x,row);
                furniture.updateDrawPosition();
                return new(Math.Max(1,(size.X+63)/64),WaterStart*16,location=>location.furniture.Add(furniture));
            });
        }
        foreach(var (item,label) in new[]{("(O)599","Sprinkler"),("(O)621","Quality Sprinkler"),
            ("(O)645","Iridium Sprinkler"),("(O)93","Torch"),("(O)710","Crab Pot"),
            ("(O)463","Drum Block"),("(O)464","Flute Block"),("(O)390","Stone"),("(O)294","Twig")})
            yield return ObjectExhibit(item,label,"Small objects");
        foreach(string id in new[]{"322","323","324","298"})
        foreach(bool gate in new[]{false,true})
            yield return new($"fence:{id}:{gate}",gate?"Gate":"Fence","Fences and gates",x=>{
                int row=WaterStart-1;
                return new(3,WaterStart*16,location=>{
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
                    var tile=new Vector2(x+2,WaterStart-1);
                    return new(5,WaterStart*16,location=>location.terrainFeatures[tile]=new Tree(type,stage));
                });
        }
        foreach(string id in DataLoader.FruitTrees(Game1.content).Keys.OrderBy(id=>id,StringComparer.Ordinal))
            yield return new($"fruit-tree:{id}",$"{ItemRegistry.GetData(id)?.InternalName??id} · mature tree","Fruit trees",x=>
                new(5,WaterStart*16,location=>{
                    var tile=new Vector2(x+2,WaterStart-1);
                    location.terrainFeatures[tile]=new FruitTree(id,FruitTree.treeStage);
                }));
        foreach(string id in DataLoader.Crops(Game1.content).Keys.OrderBy(id=>id,StringComparer.Ordinal))
            yield return new($"crop:{id}",ItemRegistry.GetData(id)?.InternalName??id,"Crops",x=>
                new(1,WaterStart*16,location=>{
                    int row=WaterStart-1;
                    var crop=new Crop(id,x,row,location);
                    crop.growCompletely();
                    location.terrainFeatures[new Vector2(x,row)]=new HoeDirt(HoeDirt.dry,crop);
                }));
        yield return new("grass:1","Grass","Vegetation and resources",x=>
            new(1,WaterStart*16,location=>location.terrainFeatures[new Vector2(x,WaterStart-1)]=new Grass(1,4)));
        foreach(var (index,label) in new[]{(600,"Stump"),(602,"Fallen log"),(622,"Boulder")})
            yield return new($"clump:{index}",label,"Vegetation and resources",x=>
                new(2,WaterStart*16,location=>location.resourceClumps.Add(
                    new ResourceClump(index,2,2,new Vector2(x,WaterStart-2)))));
    }

    static Exhibit ObjectExhibit(string id,string name,string category)=>new(id,name,category,x=>{
        var tile=new Vector2(x,WaterStart-1);
        var item=(StardewValley.Object)ItemRegistry.Create(id);
        item.TileLocation=tile;
        item.IsSpawnedObject=false;
        return new(1,WaterStart*16,location=>location.objects[tile]=item);
    });

    internal WorldNote? CreateNote(V3 hit)
    {
        if(!Active || hit.Y-hit.Z>=WaterStart*16)return null;
        var station=stations.FirstOrDefault(s=>s.Covers(hit.X));
        if(station==null)return null;
        var local=hit-station.Anchor;
        return new WorldNote{
            Map=yard!.NameOrUniqueName,Save=SaveId,X=hit.X,Y=hit.Y,Z=hit.Z,
            ModelId=station.Exhibit.Id,ModelName=station.Exhibit.Name,ModelX=local.X,ModelY=local.Y,ModelZ=local.Z
        };
    }

    internal V3? NotePosition(WorldNote note)
    {
        if(!Active)return null;
        if(note.ModelId==null)
            return note.Map==yard!.NameOrUniqueName &&
                float.IsFinite(note.X) && float.IsFinite(note.Y) && float.IsFinite(note.Z)
                ?new V3(note.X,note.Y,note.Z):null;
        var station=stations.FirstOrDefault(s=>s.Exhibit.Id==note.ModelId);
        if(station==null || note.ModelX is not float x || note.ModelY is not float y || note.ModelZ is not float z ||
            !float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z))return null;
        return station.Anchor+new V3(x,y,z);
    }

    void Reload()
    {
        try {markers=notes.Load().Where(n=>n.Save==SaveId && NotePosition(n)!=null).ToList();}
        catch(Exception error){log.Log($"Couldn't read review notes. {error.Message}",LogLevel.Warn);}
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

    void Draw(SpriteBatch b)
    {
        if(!Active || live.Orbiting || Game1.game1.takingMapScreenshot)return;
        var cursor=helper.Input.GetCursorPosition().AbsolutePixels/4f;
        var station=cursor.Y<WaterStart*16?stations.FirstOrDefault(s=>s.Covers(cursor.X)):null;
        string label=$"Review yard {section+1}/{sections.Count}  ·  {sections[section].Label}   [ ] Sections   F10 Exit";
        if(station!=null)label+=$"   ·   {station.Exhibit.Name}";
        Utility.drawTextWithShadow(b,label,Game1.smallFont,new Vector2(18,22),Color.White);
        foreach(var note in markers)
            if(TryScreen(note,out var point))WorldNoteEditor.Marker(b,point,note.Resolved);
        editor.Draw(b);
    }
}
