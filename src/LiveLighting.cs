using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Enums;
using StardewModdingAPI.Events;
using StardewValley;

namespace StardewPBR;

// Cache stationary geometry on entry. Only the visible light field is
// uploaded. The actual game renders movement, water, tools and effects.
internal sealed class LiveLighting
{
    internal bool InspectMotion;
    GpuFrame? inspected;
    readonly IModHelper helper;
    readonly IMonitor log;
    readonly NativeFish fish=new();
    internal void UpdateFish(Scene scene,float seconds)=>fish.Update(scene,Game1.currentLocation,helper,log,seconds);
    readonly WorldNotes notes;
    internal WorldNotes Notes=>notes;
    internal Func<System.Numerics.Vector3,NoteSurface?,WorldNote?>? ReviewNote;
    internal Func<WorldNote,System.Numerics.Vector3?>? ReviewNotePosition;
    internal Action<System.Numerics.Vector3>? ReviewApprove;
    internal Func<bool>? ReviewEditing;
    internal bool EditingNote=>ReviewEditing?.Invoke()==true || orbit?.Editing==true;
    // Use the presented frame even in orbit and normal view. FocusScene
    // only exposes lit frames. Never pick against the previous location.
    internal Scene? ReviewScene=>farm==Game1.currentLocation && shown!=null?Renderer?.Scene:null;
    internal Frame? ReviewFrame=>ReviewScene?.Frame;
    internal string ReviewChannel=>InspectionViews.Current(shown?.Mode??DisplayMode.Original,
        GpuComposite.Device?.Inspect??LightInspection.Combined).ToString();

    internal NoteSurface? ReviewOwner(Point pixel)
    {
        if(ReviewScene is not { } scene)return null;
        var area=scene.Frame.Area;
        int x=pixel.X-area.X,y=pixel.Y-area.Y;
        if((uint)x>=scene.W || (uint)y>=scene.H)return null;
        var hit=scene.Pick(x,y,cursorActors);
        return hit.Owner<0?NoteSurface.Actor(cursorActors[-1-hit.Owner],area,-1-hit.Owner):
            NoteSurface.Static(scene,hit.Owner,hit.Form.ToString());
    }

    internal System.Numerics.Vector3? ReviewPick(Point worldPixel,bool includeFloor=false)
    {
        if(Renderer==null || farm!=Game1.currentLocation || shown==null)return null;
        var scene=Renderer.Scene;
        var bounds=scene.Frame.Area;
        int x=worldPixel.X-bounds.X,y=worldPixel.Y-bounds.Y;
        if((uint)x>=scene.W || (uint)y>=scene.H)return null;
        var hit=scene.Pick(x,y,cursorActors);
        if(!includeFloor && (hit.Form is Form.Water or Form.Bank || hit.Owner>=0 &&
            scene.Frame.Sprites[hit.Owner].Kind is Kind.Ground or Kind.Paving or Kind.Wood or Kind.Water))return null;
        return hit.Point+new System.Numerics.Vector3(bounds.X,bounds.Y,0);
    }

    readonly ElevationFiles elevationFiles;
    static bool saveRestored;
    static bool SupportsBareMap(GameLocation location)=>
        (location is Farm && Game1.whichFarm==0 || location.Name=="Backwoods" ||
         MapWindow.ReviewExtent(location.Name,location.mapPath.Value,
             location.Map.DisplayWidth/4,location.Map.DisplayHeight/4).HasValue);
    // The editor needs a bare map. In play the game draws every tree
    // and building again, so the lens and the lights need their owners too.
    internal bool RequestBareMap { get; set; }
    (OrbitDrag Press,Point Hit,int X,int Y)? awaitingEditor;
    bool BareMap(GameLocation location)=>SupportsBareMap(location) &&
        (RequestBareMap || awaitingEditor.HasValue || TerrainEditorOpen);
    internal bool TerrainEditorOpen=>orbit?.ElevationReview==true;
    static string ElevationSave=>Game1.uniqueIDForThisGame.ToString(System.Globalization.CultureInfo.InvariantCulture);

    static TerrainMapKey TerrainMap(GameLocation location,string save)
    {
        if(ReviewYard.CliffSource(location.Name) is { } visit)
            return TerrainMapKey.From(visit.Asset,visit.Region);
        string name=location.NameOrUniqueName;
        string? instance=name==location.Name?null:name;
        if(location is StardewValley.Locations.MineShaft)instance=save+"/"+name;
        if(location is StardewValley.Locations.VolcanoDungeon volcano)
            instance=VolcanoArt.TerrainInstance(save,name,volcano.level.Value,volcano.generationSeed.Value);
        return TerrainMapKey.From(location.mapPath.Value,location.Name,instance);
    }

    static string TerrainSeason=>Game1.season.ToString().ToLowerInvariant();

    internal ElevationEdits ElevationFor(GameLocation location,string? season=null)
    {
        string save=ElevationSave;
        try
        {
            return elevationFiles.Read(TerrainMap(location,save),save,ReviewYard.SavedMapName(location.NameOrUniqueName),season??TerrainSeason);
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            log.LogOnce($"Terrain edits could not be read for {location.NameOrUniqueName}. {error.Message}",LogLevel.Warn);
            return ElevationEdits.Empty;
        }
    }
    readonly BlendState multiply=new()
    {
        ColorSourceBlend=Blend.DestinationColor, ColorDestinationBlend=Blend.InverseSourceAlpha,
        AlphaSourceBlend=Blend.Zero,AlphaDestinationBlend=Blend.One
    };
    readonly BlendState add=new()
    {
        ColorSourceBlend=Blend.One, ColorDestinationBlend=Blend.One,
        AlphaSourceBlend=Blend.Zero,AlphaDestinationBlend=Blend.One
    };
    DisplayMode mode=DisplayMode.Lit;
    int delay=1;
    GameLocation? farm;
    MapWindow area;
    Task? retiring;
    SceneExposure exposure;
    GraphicsFade comparison;
    DisplayMode drawMode=DisplayMode.Lit;
    internal float SkyWeight=>GeometryEnabled && drawMode==DisplayMode.Lit && farm==Game1.currentLocation &&
        Renderer!=null && Available() && !Game1.game1.takingMapScreenshot?comparison.Strength:0;
    // The next preview can be several ticks ahead of a busy GPU. Report
    // the sky of the frame on screen. Null keeps Stardew's own clock.
    internal int? HudMinutes
    {
        get
        {
            if(!GeometryEnabled || farm!=Game1.currentLocation || farm==null ||
                shown==null || !Available())return null;
            return orbit?.ShowingPreview==true?orbit.HudMinutes:
                shown.Value.Mode==DisplayMode.Lit?ready?.Sky?.PreviewMinutes:null;
        }
    }
    WorldPointer pointer;
    internal (int X,int Y) Aim {get;private set;}
    internal float Strength {get;private set;}
    GameLocation? failed;
    internal bool Enabled=>RenderSettings.Current.Enabled;
    internal bool GeometryEnabled=>Enabled && RenderSettings.Current.Geometry3D;
    public bool Inspecting=>GeometryEnabled && (drawMode!=DisplayMode.Lit || Orbiting);
    bool repaired,mailIndicator;
    int fieldOfficeRestoration;
    (int Count,int Signature) museumDisplay;
    int mineOpenings;

    // The down ladder is drawn into Buildings when the last monster dies
    // or a stone breaks, without adding a game object or changing floors.
    static int MineOpenings(GameLocation location)
    {
        if(location is not StardewValley.Locations.MineShaft ||
            location.Map.GetLayer("Buildings") is not { } layer)return 0;
        int key=0;
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
            if(layer.Tiles[x,y]?.TileIndex==173)key=HashCode.Combine(key,x,y);
        return key;
    }
    int petBowlState;
    int checkoutState;
    bool pendingRipples;
    Cutout[] cursorActors=Array.Empty<Cutout>();
    readonly SceneSwap scenes=new();
    bool emittersChanged;
    LiveObjects? objects,stagedObjects;
    ObjectChanges? changes;
    readonly System.Collections.Concurrent.ConcurrentQueue<string> invalidated=new();
    Lighting? Renderer=>scenes.Active?.Renderer;
    Task<WorldMesh>? orbitMesh;
    OrbitMenu? orbit;
    readonly LanternMotion lantern=new();
    System.Numerics.Vector3? lanternPosition;
    internal bool Orbiting=>orbit!=null;
    internal Inspection ViewMode=>InspectionViews.Current(orbit?.Channel??mode,GpuComposite.Device?.Inspect??LightInspection.Combined);
    internal string WaterLabel=>orbit?.Water.ToString()??"Open orbit";
    internal void RefreshControls()
    {
        GpuComposite.Device?.RepaintLighting();
        orbit?.RefreshControls();
    }
    internal void ChangeWater()
    {
        if(orbit==null)ToggleOrbit();
        if(orbit?.ElevationReview==false)orbit.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.U);
    }
    internal void ToggleOrbit()
    {
        if(orbit!=null){CloseOrbitForReview();return;}
        if(!OpenSceneOrbit(null))DeveloperPanel.Message("Wait for 3D geometry to load.");
    }
    internal void ToggleEditor()
    {
        if(orbit!=null){orbit.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.H);return;}
        var feet=Game1.player.GetBoundingBox();
        var p=TerrainPointer();
        if(!BeginOrbit(new(default,p.X,p.Y),new(feet.Center.X/4,feet.Bottom/4),p.X,p.Y,elevation:true))
            DeveloperPanel.Message("Wait for 3D geometry to load.");
    }
    internal void ResetCamera()=>orbit?.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Home);
    internal bool SelectView(Inspection view)
    {
        if(!GeometryEnabled || TerrainEditorOpen || EditingNote)return false;
        if(GpuComposite.Device is { } gpu && gpu.Inspect!=view.Light())
        {
            gpu.Inspect=view.Light();
            gpu.RepaintLighting();
        }
        if(orbit!=null)orbit.Select(view.Surface());
        else mode=view.Surface();
        return true;
    }
    void CloseOrbit()
    {
        if(orbit==null)return;
        orbit.Dispose();
        orbit=null;
        log.Log("Closed the geometry inspector.",LogLevel.Trace);
    }
    internal bool CloseOrbitForReview()
    {
        if(orbit?.CanTravel==false)return false;
        CloseOrbit();
        mode=DisplayMode.Lit;
        return true;
    }

    Task? pending;
    LightWindow? work,ready;
    Texture2D? scale,emit;
    RenderSettings? displayedSettings;
    Texture2D? patchScale,patchEmit;
    Rectangle patchBounds;
    Vector2 patchOffset;
    View? shown;
    Capture.ActorPass actors=new();
    Cutout[]? displayedActors;
    internal bool CanStartOrbit=>GeometryEnabled && !Directed && Available() && farm==Game1.currentLocation &&
        shown.HasValue && Renderer!=null && !Game1.fadeToBlack && !Game1.player.UsingTool;

    internal bool LaunchTerrainReady=>orbit?.ElevationReady==true;

    internal bool OpenSceneOrbit(Point? focus,Orbit? opening=null,float zoom=1.5f)
    {
        var cursor=TerrainPointer();
        var feet=Game1.player.GetBoundingBox();
        int offset=focus.HasValue?-100:100;
        if(!BeginOrbit(new(default,cursor.X+offset,cursor.Y+40),focus??new(feet.Center.X/4,feet.Bottom/4),
            cursor.X,cursor.Y,spotlight:focus.HasValue))return false;
        if(focus.HasValue)orbit!.FrameLaunchSubject(opening,zoom);
        return true;
    }

    internal bool OpenSceneTerrain(string? location)
    {
        if(SupportsBareMap(Game1.currentLocation) && Renderer?.Scene.Frame.TerrainOnly!=true)return false;
        var cursor=TerrainPointer();
        var feet=Game1.player.GetBoundingBox();
        if(!BeginOrbit(new(default,cursor.X,cursor.Y),new(feet.Center.X/4,feet.Bottom/4),
            cursor.X,cursor.Y,elevation:true))return false;
        orbit!.FocusTerrainEditor(location);
        if(Renderer?.Scene is {Terrain: { } terrain} scene &&
            (scene.Frame.FarmCliffs || Game1.currentLocation.Name=="Backwoods"))
            log.Log($"Terrain editor fitted {terrain.FittedRockColumns} rock columns on {Game1.currentLocation.Name}.",LogLevel.Info);
        return true;
    }

    // Called after the world pass. Geometry is immutable after the build,
    // and cursorActors belongs to this draw, not the previous light upload.
    internal Func<Scene,Cutout[],ActorCoverage,Action?>? LensWork;
    internal ActorCoverage? Coverage=>Renderer?.Coverage;
    internal Scene? FocusScene(out Cutout[] shapes)
    {
        shapes = cursorActors;
        return GeometryEnabled && farm == Game1.currentLocation && drawMode == DisplayMode.Lit &&
            shown is { Mode: DisplayMode.Lit }
            ? Renderer?.Scene : null;
    }

    internal bool BeginOrbit(OrbitDrag drag,Point hit,int x,int y,bool elevation=false,bool dragging=false,
        bool spotlight=false)
    {
        if(!CanStartOrbit || shown is not View view || Renderer is not { } renderer)return false;
        try
        {
            var scene=renderer.Scene;
            if(elevation && SupportsBareMap(Game1.currentLocation) && !scene.Frame.TerrainOnly)
            {
                awaitingEditor=(drag,hit,x,y);
                delay=1;
                return true;
            }
            var shapes=scene.Frame.TerrainOnly?Array.Empty<Cutout>():cursorActors;
            var picked=scene.Pick(hit.X-area.X,hit.Y-area.Y,shapes);
            var location=Game1.currentLocation;
            string save=ElevationSave;
            var map=TerrainMap(location,save);
            string name=ReviewYard.SavedMapName(location.NameOrUniqueName);
            string season=TerrainSeason;
            var edits=ElevationFor(location,season);
            var displayed=scene.Frame.ElevationEdits??ElevationEdits.Empty;
            bool annotations=scene.Frame.TerrainSprites?.AnnotationsOnly==true;
            if(!annotations && (!edits.Pins.SequenceEqual(displayed.Pins) || !edits.Edges.SequenceEqual(displayed.Edges) ||
                !edits.Fronts.SequenceEqual(displayed.Fronts) || !edits.SingleEdges.SequenceEqual(displayed.SingleEdges)))delay=1;
            orbit=new OrbitMenu(scene,shapes,view with {Mode=mode},picked.Point,drag,x,y,
                orbitMesh??=Task.Run(()=>Survey.Prepare(scene)),log,notes,edits,(before,after)=>
                {
                    var saved=elevationFiles.Update(map,save,name,before,after,season);
                    if(!annotations && farm==location && !saved.SameGeometry(before))delay=1;
                    return saved;
                },spotlight?picked.Light:lanternPosition,elevation,ReviewNote,dragging,
                ReviewNotePosition,ReviewApprove);
            log.Log(elevation?"Opened the elevation inspector.":"Opened the orbit inspector.",LogLevel.Trace);
            return true;
        }
        catch(Exception error){log.Log($"Could not open the orbit view. {error}",LogLevel.Error);return false;}
    }

    public LiveLighting(IModHelper helper,IMonitor log,WorldNotesConfig noteConfig)
    {
        this.helper=helper;this.log=log;
        string? sharedNotes=!Path.IsPathFullyQualified(noteConfig.NotesFile) &&
            noteConfig.SpriteInventoryFile is { } path && Path.IsPathFullyQualified(path)
            ?Path.GetDirectoryName(path):null;
        notes=new WorldNotes(Path.Combine(helper.DirectoryPath,noteConfig.NotesFile),sharedNotes);
        notes.Changed+=()=>orbit?.ReloadNotes();
        elevationFiles=new ElevationFiles(
            ElevationFiles.StorageDirectory(noteConfig.TerrainEditsDirectory,noteConfig.NotesFile,Constants.DataPath),
            ElevationFiles.LegacyInstallations(helper.DirectoryPath));
        var events=helper.Events;
        events.GameLoop.UpdateTicking+=(_,_)=>{
            if(Context.IsWorldReady && TerrainEditorOpen)Game1.gameTimeInterval=0;
        };
        events.GameLoop.UpdateTicked+=Tick;
        events.GameLoop.OneSecondUpdateTicked+=(_,_)=>{if(Context.IsWorldReady)notes.Refresh();};
        events.Content.AssetsInvalidated+=(_,e)=>{
            foreach(var name in e.NamesWithoutLocale)
            {
                if(farm!=null)invalidated.Enqueue(name.Name);
                if(name.IsEquivalentTo("Data/AquariumFish") || name.IsEquivalentTo("LooseSprites/AquariumFish") ||
                    name.IsEquivalentTo("Data/Fish") || name.IsEquivalentTo("Data/Locations"))fish.Refresh();
            }
        };
        events.Display.RenderingWorld+=(_,_)=>{
            SurfaceCursor.Active=false;
            Strength=0;
            actors.End();
            if(!GeometryEnabled || Game1.game1.takingMapScreenshot ||
                Game1.activeClickableMenu is OrbitMenu)return;
            if(!Available())
            {
                if(farm!=null)SuspendWorld();
                return;
            }
            // Keep the old pass fully live through the last frame of a refresh.
            // Swap before capturing any UVs, including on a section boundary.
            try
            {
                if(farm!=Game1.currentLocation)return;
                bool entering=Renderer==null;
                // The save/warp handlers begin preparation during the game's
                // transition. The first uncovered world frame consumes it.
                if(entering && Game1.fadeToBlackAlpha<.98f)scenes.AwaitFirst();
                var vp=Game1.viewport;
                var map=Game1.currentLocation.Map;
                if(pending is not {IsCompleted:false} && scenes.Ready &&
                    scenes.Cover(map.DisplayWidth,map.DisplayHeight,vp.X,vp.Y,vp.Width,vp.Height,drawMode,Current) &&
                    scenes.Present(stagedObjects!.Bind))
                {
                    var live=scenes.Active!;
                    var next=live.Renderer.Scene.Frame.Area;
                    if(area!=next)actors=new Capture.ActorPass{Area=next};
                    objects=stagedObjects;
                    stagedObjects=null;
                    area=next;
                    ready=live.First;
                    work=new LightWindow(0,0);
                    pending=null;
                    orbitMesh=null;
                    if(orbit!=null)
                    {
                        var source=live.Renderer.Scene;
                        orbit.Refresh(source,orbitMesh=Task.Run(()=>Survey.Prepare(source)));
                    }
                    pendingRipples=false;
                    displayedActors=null;
                    shown=null;
                    if(entering)exposure.Prime();
                }
                if(!scenes.Building && stagedObjects!=null)
                {
                    stagedObjects=null;
                    delay=1;
                }
                // Rotation is an in-place change. Resolve it after the
                // game update, on the same draw that uses the new frame.
                if(changes?.Flush(objects,stagedObjects)==true)Invalidate(Game1.currentLocation);
                if(!invalidated.IsEmpty)ReloadArt(Game1.currentLocation);
                SyncFurniture(Game1.currentLocation);
                if(objects?.SyncMachines()==true && stagedObjects==null)Invalidate(Game1.currentLocation);
                bool structural=objects?.SyncWorld(Game1.currentLocation)==true;
                if(Renderer!=null && objects!=null && GpuComposite.Active &&
                    objects.SyncLights(Renderer.Scene,Game1.currentLocation,LocalSky.Seconds))
                    emittersChanged=true;
                if(stagedObjects?.SyncWorld(Game1.currentLocation)??structural)Invalidate(Game1.currentLocation);
            }
            catch(Exception error){RefreshFailed(error);}
            drawMode=comparison.Advance(mode,Game1.currentGameTime.TotalGameTime.TotalSeconds);
            if(objects!=null)objects.InspectMotion=InspectMotion;
            if(Renderer!=null)actors.Begin(objects,drawMode,orbit?.OriginalPreview==true);
        };
        events.Display.RenderedWorld+=Draw;
        // Keep the simulation and native movement controls running. Only
        // the inspector owns the mouse and its own navigation keys.
        events.Display.Rendered+=(_,e)=>{
            actors.End();
            if(orbit==null || Game1.game1.takingMapScreenshot)return;
            if(Game1.activeClickableMenu!=null || !Available()){CloseOrbit();return;}
            if(orbit.ElevationReview)orbit.draw(e.SpriteBatch);
        };
        events.GameLoop.UpdateTicked+=(_,_)=>{
            if(orbit==null || DeveloperPanel.HoldsPointer)return;
            var p=orbit.ElevationReview?TerrainPointer():OrbitPointer(helper.Input.GetCursorPosition());
            orbit.UpdatePointer(p.X,p.Y);
        };
        events.Input.MouseWheelScrolled+=(_,e)=>{if(!DeveloperPanel.HoldsPointer)orbit?.receiveScrollWheelAction(e.Delta);};
        events.GameLoop.ReturnedToTitle+=(_,_)=>Reset();
        events.Specialized.LoadStageChanged+=(_,e)=>{
            saveRestored=e.NewStage==LoadStage.Loaded;
            if(e.NewStage is LoadStage.Loaded or LoadStage.Ready)PrepareEntry();
        };
        events.GameLoop.SaveLoaded+=(_,_)=>PrepareEntry();
        events.GameLoop.DayStarted+=(_,_)=>{
            RenderSettings.Current=RenderSettings.Current.WithTime(null);
            if(Renderer==null && scenes.Building && farm==Game1.currentLocation)return;
            Reset();
            PrepareEntry();
        };
        events.Player.Warped+=(_,e)=>{
            if(e.IsLocalPlayer && farm!=e.NewLocation)PrepareEntry();
        };
        events.World.BuildingListChanged+=(_,e)=>Invalidate(e.Location);
        events.World.FurnitureListChanged+=(_,e)=>{
            if(e.Location!=farm)return;
            try {SyncFurniture(e.Location);}
            catch(Exception error){RefreshFailed(error);}
        };
        events.Input.ButtonPressed+=(_,e)=>{
            if(DeveloperPanel.Consumed==e.Button || ReviewEditing?.Invoke()==true)return;
            if(orbit!=null)
            {
                if(!Available()){CloseOrbit();return;}
                if(!orbit.Editing && Game1.keyboardDispatcher?.Subscriber?.Selected==true)return;
                if(e.Button is SButton.MouseRight or SButton.MouseLeft)
                {
                    helper.Input.Suppress(e.Button);
                    if(e.Button==SButton.MouseLeft)
                    {
                        var p=orbit.ElevationReview?TerrainPointer():OrbitPointer(e.Cursor);
                        orbit.receiveLeftClick(p.X,p.Y);
                    }
                    else if(orbit.ElevationReview)
                    {
                        var p=TerrainPointer();
                        orbit.SampleElevation(p.X,p.Y);
                    }
                    else if(orbit.Editing)orbit.EndNote();
                }
                else if(orbit.Editing && e.Button.TryGetKeyboard(out Microsoft.Xna.Framework.Input.Keys noteKey))
                {
                    helper.Input.Suppress(e.Button);
                    orbit.receiveKeyPress(noteKey);
                }
                else if((e.Button is SButton.Escape or SButton.Z ||
                    orbit.ElevationReview && e.Button is SButton.M or SButton.R or SButton.Home or SButton.D2 or SButton.D3 or SButton.D4
                        or SButton.OemOpenBrackets or SButton.OemCloseBrackets or SButton.V ||
                    orbit.GuideEditing && e.Button is SButton.T or SButton.B or SButton.E ||
                    e.Button==SButton.P && orbit.CanApproveSprite) &&
                    e.Button.TryGetKeyboard(out var orbitKey))
                {
                    helper.Input.Suppress(e.Button);
                    orbit.receiveKeyPress(orbitKey);
                    if(orbit.ReturningToPbr)mode=DisplayMode.Lit;
                }
            }
        };
    }

    internal static Point TerrainPointer()=>new(Game1.getMouseX(true),Game1.getMouseY(true));

    internal static Point OrbitPointer(ICursorPosition cursor)
    {
        var p=cursor.ScreenPixels*ReviewOverlay.WorldToUI(Game1.viewport.Width,Game1.viewport.Height);
        return p.ToPoint();
    }

    internal static bool WorldCamera()=>SceneExposure.WorldCamera(Game1.currentMinigame!=null,
        Game1.farmEvent!=null,Game1.eventUp || Game1.CurrentEvent!=null);

    internal static float CursorGain=>LanternMotion.Gain(
        !RenderSettings.Current.StudyLamp && ReviewYard.Study(Game1.currentLocation,out _),
        Game1.currentLocation is { } location && LocalSky.Cave(location));

    static bool Directed=>SceneExposure.Directed(Game1.eventUp || Game1.CurrentEvent!=null,
        Game1.CurrentEvent?.playerControlSequence==true);

    // During SMAPI's post-load countdown the native game can already draw.
    // Use the restored location once its actual player and map are ready.
    internal static bool Available()=>(Context.IsWorldReady || saveRestored &&
        Game1.gameMode==Game1.playingGameMode && Game1.player?.currentLocation==Game1.currentLocation) &&
        Game1.currentLocation?.Map!=null &&
        !Context.IsMultiplayer && !Context.IsSplitScreen && WorldCamera();

    // Some minigames never draw the world. Release the cursor and suspend
    // the lens from the update event as well, keeping the local geometry
    // and its object observers alive until a real location change.
    void SuspendWorld()
    {
        if(orbit!=null)CloseOrbit();
        actors.End();
        SurfaceCursor.Active=false;
        exposure=default;
        pointer=default;
        Strength=0;
    }
    void SyncFurniture(GameLocation location)
    {
        bool structural=objects?.Furniture.Sync()==true;
        if(stagedObjects?.Furniture.Sync()??structural)Invalidate(location);
    }
    void ReloadArt(GameLocation location)
    {
        var batch=new SceneArt();
        while(invalidated.TryDequeue(out var name))batch.Track(name);
        ShadowTextures.Reload(batch);
        actors.Reload(batch);
        bool structural=objects?.Reload(location,batch)??false;
        // Keep changes made during a capture. Only the newest snapshot
        // determines whether a further background refresh is necessary.
        if(stagedObjects?.Reload(location,batch)??structural)Invalidate(location);
    }
    bool refreshSky;
    internal void RefreshStudy()=>refreshSky=true;
    internal void RefreshStudyMaterial()=>Invalidate(Game1.currentLocation);
    void Invalidate(GameLocation location)
    {
        if(farm==location && delay<=0)delay=1;
    }
    void Reset()
    {
        CloseOrbit();
        SurfaceCursor.Active=false;
        var building=scenes.Clear();
        var jobs=new[]{retiring,building,pending}.OfType<Task>().Where(t=>!t.IsCompleted).ToArray();
        retiring=jobs.Length==0?null:Task.WhenAll(jobs);
        failed=null;orbitMesh=null;awaitingEditor=null;
        pointer=default;Aim=default;
        lantern.Reset();lanternPosition=null;
        exposure=default;
        Strength=0;
        changes?.Dispose();
        changes=null;
        inspected=null;
        objects=stagedObjects=null;
        invalidated.Clear();
        ShadowTextures.Reload();
        actors.End();
        actors=new();
        pendingRipples=false;
        displayedActors=null;
        cursorActors=Array.Empty<Cutout>();
        scale?.Dispose();emit?.Dispose();
        patchScale?.Dispose();patchEmit?.Dispose();
        patchScale=patchEmit=null;patchBounds=default;
        scale=null;emit=null;farm=null;area=default;pending=null;shown=null;work=ready=null;
        delay=1;
    }
    void Fail(Exception error)
    {
        Reset();
        failed=Game1.currentLocation;
        log.Log($"Lighting skipped this location. Change locations to retry. {error}",LogLevel.Error);
    }
    void RefreshFailed(Exception error)
    {
        if(Renderer==null){Fail(error);return;}
        if(!scenes.Building)stagedObjects=null;
        delay=120;
        log.Log($"Keeping the previous lighting while waiting to retry. {error}",LogLevel.Warn);
    }
    bool Fishing()=>Game1.player.UsingTool && Game1.player.CurrentTool is StardewValley.Tools.FishingRod;
    MapWindow? FishingLine()
    {
        if(Game1.player.CurrentTool is not StardewValley.Tools.FishingRod rod || !rod.isFishing ||
            rod.bobber.Value==Vector2.Zero)return null;
        var from=Game1.player.GetBoundingBox().Center;
        var to=rod.bobber.Value.ToPoint();
        return new(Math.Min(from.X,to.X)/4-area.X-12,Math.Min(from.Y,to.Y)/4-area.Y-40,
            Math.Abs(from.X-to.X)/4+25,Math.Abs(from.Y-to.Y)/4+55);
    }
    (TreeState Trees,int Orchard,int Shrubs) plants;
    // A stump can change the world without a terrain list event.
    static (TreeState Trees,int Orchard,int Shrubs) ReadPlants(GameLocation location,LiveTrees? live)
    {
        var trees=new TreeState();
        int orchard=0,shrubs=0;
        foreach(var (tile,feature) in location.terrainFeatures.Pairs)
        {
            if(feature is StardewValley.TerrainFeatures.Tree tree && live?.Owns(tree)!=true)
                trees.Add((int)tile.X,(int)tile.Y,tree.stump.Value,tree.falling.Value);
            else if(feature is StardewValley.TerrainFeatures.FruitTree fruit)
                orchard^=HashCode.Combine(tile,fruit.treeId.Value,fruit.growthStage.Value,fruit.fruit.Count,fruit.stump.Value);
            else if(feature is StardewValley.TerrainFeatures.Bush bush)
                shrubs^=HashCode.Combine(tile,bush.sourceRect.Value,bush.flipped.Value);
        }
        foreach(var feature in location.largeTerrainFeatures)
            if(feature is StardewValley.TerrainFeatures.Bush bush)
                shrubs^=HashCode.Combine(bush.Tile,bush.sourceRect.Value,bush.flipped.Value);
        return (trees,orchard,shrubs);
    }
    static int PetBowlState(GameLocation location)
    {
        var state=new HashCode();
        foreach(var building in location.buildings)
            if(building is StardewValley.Buildings.PetBowl bowl)
            {
                state.Add(bowl.tileX.Value);state.Add(bowl.tileY.Value);
                state.Add(bowl.skinId.Value);state.Add(bowl.watered.Value);
            }
        return state.ToHashCode();
    }

    static (int Count,int Signature) MuseumState(GameLocation location)
    {
        if(location is not StardewValley.Locations.LibraryMuseum museum)return default;
        int signature=0;
        foreach(var (tile,item) in museum.museumPieces.Pairs)
            signature^=HashCode.Combine(tile.X,tile.Y,item);
        return (museum.museumPieces.Count(),signature);
    }

    static int FieldOfficeRestoration(GameLocation location)=>
        location is StardewValley.Locations.IslandFieldOffice office
            ?FieldOfficeArt.RestoreMask(office.centerSkeletonRestored.Value,office.snakeRestored.Value,
                office.batRestored.Value,office.frogRestored.Value,office.plantsRestoredLeft.Value,
                office.plantsRestoredRight.Value):0;

    bool Retired(bool wait=false)
    {
        if(retiring is {IsCompleted:false} old)
        {
            if(!wait)return false;
            try {old.GetAwaiter().GetResult();}
            catch when(old.IsCompleted){ }
        }
        if(retiring?.Exception is Exception error)
            log.Log($"Retired scene failed. {error}",LogLevel.Trace);
        retiring=null;
        return true;
    }

    void PrepareEntry(bool waitForOld=false)
    {
        if(!GeometryEnabled || !Game1.IsOnMainThread() || !Available() || Game1.game1.takingMapScreenshot)return;
        try
        {
            var location=Game1.currentLocation;
            if(farm!=null && farm!=location)Reset();
            if(failed==location || Renderer!=null || scenes.Building || !Retired(waitForOld))return;
            StageScene(location);
        }
        catch(Exception error){RefreshFailed(error);}
    }

    void StageScene(GameLocation location)
    {
        farm=location;
        delay=0;
        repaired=location is StardewValley.Locations.Beach sand && sand.bridgeFixed.Value;
        fieldOfficeRestoration=FieldOfficeRestoration(location);
        mailIndicator=location is Farm && Game1.mailbox.Count>0;
        museumDisplay=MuseumState(location);
        mineOpenings=MineOpenings(location);
        petBowlState=PetBowlState(location);
        checkoutState=location.Name=="SeedShop"?ShopRoomArt.CheckoutState(Game1.player.MaxItems):0;
        changes??=new ObjectChanges(location);
        bool bare=BareMap(location);
        var layer=new LiveObjects(location,Capture.Window(location,bare));
        plants=ReadPlants(location,layer.Trees);
        var capture=Capture.TakeLive(location,layer,m=>log.Log(m,LogLevel.Warn),bare);
        stagedObjects=layer;
        var initial=Current(capture.Area);
        var shapes=capture.Area==area?cursorActors:Array.Empty<Cutout>();
        var sky=LocalSky.Read(location);
        float seconds=(float)Game1.currentGameTime.TotalGameTime.TotalSeconds;
        bool fishing=Fishing();
        var edits=ElevationFor(location);
        // All game reads are complete. Build geometry and its first light
        // field together while the game finishes the transition.
        scenes.Stage(Task.Run(()=>LiveScene.Prepare(capture.Finish(edits),
            initial,sky,seconds,fishing,shapes)));
        log.Log($"Prepared capture for {location.Name} at {capture.Area.Width} x {capture.Area.Height}.",LogLevel.Trace);
    }

    void Tick(object? sender,UpdateTickedEventArgs e)
    {
        if(!GeometryEnabled)
        {
            // Retire the observers, outstanding jobs and 3D cursor together.
            // Re-enabling builds a fresh scene including edits made in 2D.
            if(farm!=null || failed!=null)Reset();
            drawMode=mode=DisplayMode.Lit;
            comparison=default;
            return;
        }
        if(Game1.game1.takingMapScreenshot ||
            Game1.activeClickableMenu is OrbitMenu)return;
        if(!Available())
        {
            if(farm!=null)SuspendWorld();
            return;
        }
        try
        {
            var location=Game1.currentLocation;
            if(farm!=location || Renderer==null)
            {
                PrepareEntry(waitForOld:Game1.fadeToBlackAlpha<.98f);
                return;
            }
            if(scenes.Building || !Retired() || Game1.fadeToBlack)return;
            // Do not defer a requested structural refresh until the tool is put away.
            // Scripted pans can leave the current map section while input
            // is locked. Keep streaming ahead of the camera in that case.
            if(!Directed && (Game1.player.UsingTool?delay<=0:!Context.IsPlayerFree))return;
            {
                bool bare=Renderer.Scene.Frame.TerrainOnly;
                if(bare && awaitingEditor is { } request && CanStartOrbit)
                {
                    awaitingEditor=null;
                    BeginOrbit(request.Press,request.Hit,request.X,request.Y,elevation:true);
                }
                if(bare!=BareMap(location) && delay<=0)delay=1;
            }
            if(delay<=0 && e.IsMultipleOf(12) &&
                (ReadPlants(location,objects?.Trees)!=plants || MuseumState(location)!=museumDisplay || MineOpenings(location)!=mineOpenings ||
                 PetBowlState(location)!=petBowlState))delay=1;
            if(delay<=0)
            {
                var v=Game1.viewport;
                if((location is StardewValley.Locations.Beach beach && beach.bridgeFixed.Value!=repaired) ||
                    FieldOfficeRestoration(location)!=fieldOfficeRestoration ||
                    (location.Name=="SeedShop" && ShopRoomArt.CheckoutState(Game1.player.MaxItems)!=checkoutState) ||
                    (location is Farm && Game1.mailbox.Count>0)!=mailIndicator ||
                    area.NeedsRefresh(location.Map.DisplayWidth/4,location.Map.DisplayHeight/4,
                    v.X/4,v.Y/4,v.Width/4,v.Height/4))delay=1;
            }
            if(delay<=0 || --delay>0)return;
            var observed=ReadPlants(location,objects?.Trees);
            if(observed.Trees.Falling){delay=4;return;}
            StageScene(location);
        }
        catch(Exception ex){RefreshFailed(ex);}
    }

    internal (int X,int Y) ReadAim()
    {
        var view=Game1.viewport;
        // SMAPI's absolute position may still reference the previous
        // viewport on the first tick through a door.
        if(Directed)return (view.Width/2,view.Height/2);
        var mouse=helper.Input.GetCursorPosition().ScreenPixels;
        bool hold=DeveloperPanel.HoldsPointer || (Game1.activeClickableMenu!=null || Game1.dialogueUp) && !TelevisionDialogue();
        return pointer.Read(view.X,view.Y,view.Width,view.Height,(int)mouse.X,(int)mouse.Y,hold);
    }

    static bool TelevisionDialogue()
    {
        if(Game1.activeClickableMenu is not StardewValley.Menus.DialogueBox dialogue)return false;
        // Stardew keeps callbacks around after a broadcast. Check the
        // current question or the actual playing screen as well.
        return dialogue.isQuestion && Game1.currentLocation?.afterQuestion?.Target is StardewValley.Objects.TV ||
            Game1.afterDialogues?.Target is StardewValley.Objects.TV tv && PlacedFurniture.Broadcast(tv)!=null;
    }

    View Current()=>Current(area);
    View Current(MapWindow area)
    {
        int w=area.Width,h=area.Height;
        var view=Game1.viewport;
        Aim=ReadAim();
        var p=new Point(view.X+Aim.X,view.Y+Aim.Y);
        int width=Math.Min(w,view.Width/4+66),height=Math.Min(h,view.Height/4+66);
        int x=Math.Clamp(view.X/4-area.X-32,0,w-width),y=Math.Clamp(view.Y/4-area.Y-32,0,h-height);
        return new(x,y,width,height,Math.Clamp(p.X/4-area.X,0,w-1),Math.Clamp(p.Y/4-area.Y,0,h-1),drawMode,Directed?0:CursorGain);
    }
    void Draw(object? sender,RenderedWorldEventArgs e)
    {
        if(!GeometryEnabled || !Available() || farm!=Game1.currentLocation ||
            Game1.game1.takingMapScreenshot || Game1.activeClickableMenu is OrbitMenu ||
            Renderer is not { } renderer || work==null){actors.End();return;}
        try
        {
            // Flush deferred world sprites before reading this frame's UVs.
            var batch=e.SpriteBatch;
            batch.End();
            actors.End();
            batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);
            var v=Current();
            var shapes=actors.Collect();
            bool changed=false;
            if(objects!=null)
            {
                shapes=objects.Compose(renderer.Scene,shapes,v,out changed);
                if(changed)displayedActors=null;
            }
            cursorActors=shapes;
            double clock=Game1.currentGameTime.TotalGameTime.TotalSeconds;
            var contact=renderer.Scene.Pick(v.LampX,v.LampY,shapes);
            if(v.CursorLight)
                lanternPosition=lantern.Advance(renderer.Scene,renderer.Scene.LanternTarget(contact),clock);
            else if(lanternPosition.HasValue)
            {
                lantern.Reset();
                lanternPosition=null;
            }
            UpdateFish(renderer.Scene,(float)clock);
            if(v.Mode==DisplayMode.Lit && lanternPosition is { } position)
            {
                var screen=ArtCamera.Project(position);
                v=v with {LampX=Math.Clamp((int)MathF.Floor(screen.X),0,renderer.Scene.W-1),
                    LampY=Math.Clamp((int)MathF.Floor(screen.Y),0,renderer.Scene.H-1)};
            }
            var viewport=Game1.viewport;
            var map=Game1.currentLocation.Map;
            bool Covers(LightWindow field)=>SceneExposure.Covers(field.View,area,map.DisplayWidth,map.DisplayHeight,
                viewport.X,viewport.Y,viewport.Width,viewport.Height);
            bool fresh=false;
            if(pending is {IsCompleted:true})
            {
                if(pending.Exception!=null)throw pending.Exception;
                if(pendingRipples)ready!.PresentRipples(work);
                // A quick reversal can make a newer job older than the
                // displayed field in camera space. Keep the usable pair.
                else if(ready==null || ready.View.Mode!=v.Mode || !Covers(ready) ||
                    work.View.Mode==v.Mode && Covers(work))
                {
                    (ready,work)=(work,ready??new LightWindow(0,0));
                    fresh=true;
                }
                fresh|=pendingRipples;
                pendingRipples=false;
                pending=null;
            }
            if(orbit!=null)
            {
                if(Game1.activeClickableMenu==null)
                {
                    bool fallback=false;
                    var soil=objects?.Crops.Snapshot(out fallback);
                    if(fallback)Invalidate(Game1.currentLocation);
                    bool terrainOnly=renderer.Scene.Frame.TerrainOnly;
                    orbit.Follow(terrainOnly?Array.Empty<Cutout>():shapes,!terrainOnly && changed,terrainOnly?null:soil,
                        terrainOnly?null:actors.Contacts?.Snapshot(area));
                    orbit.update(Game1.currentGameTime);
                    if(!orbit.Closed && orbit.ShowingPreview)return;
                }
                if(orbit.Closed || Game1.activeClickableMenu!=null)CloseOrbit();
            }
            // Keep actor picks and orbit entry live while leaving the native
            // world buffer untouched. Drain any in-flight work above so a
            // pending light pass cannot overwrite the comparison.
            if(v.Mode==DisplayMode.Original)
            {
                displayedActors=null;
                shown=v;
                Strength=0;
                return;
            }
            if(pending==null && !scenes.Ready)
            {
                float seconds=(float)clock;
                bool fishing=Fishing();
                // Use the actual pointer hit, before the lamp's collision
                // response and smoothing move its projected position.
                bool hover=!DeveloperPanel.HoldsPointer && v.Mode==DisplayMode.Lit && !fishing && CursorReady() && !EditingNote &&
                    Game1.game1.IsActive && !Game1.dialogueUp && contact.Owner>=0;
                var mouse=Microsoft.Xna.Framework.Input.Mouse.GetState();
                var rings=renderer.Scene.Water?.Cursor.Update(renderer.Scene,hover?contact.Point:null,clock,
                    new(mouse.X,mouse.Y)).AtSea(renderer.Scene,Game1.currentLocation.waterPosition)
                    .WithImpact(renderer.Scene,clock)??default;
                var update=ready?.Next(renderer.Scene,v,seconds,fishing,shapes,lanternPosition)??LightUpdate.Full;
                if(v.Mode==DisplayMode.Lit &&
                    (refreshSky || ready?.Sky?.PreviewMinutes!=LocalSky.PreviewTime))update=LightUpdate.Full;
                if(update==LightUpdate.Ripples)
                {
                    var shownWindow=ready!;
                    var spare=work;
                    pendingRipples=true;
                    pending=Task.Run(()=>renderer.PrepareRipples(shownWindow,spare,seconds,rings));
                }
                else if(update==LightUpdate.Full)
                {
                    if(work.Scale.Length<v.Width*v.Height)work=new LightWindow(v.Width,v.Height);
                    work.View=v;
                    work.Seconds=seconds;
                    work.Sky=LocalSky.Read(Game1.currentLocation);
                    refreshSky=false;
                    work.Fishing=fishing;
                    work.Line=fishing?FishingLine():null;
                    work.Actors=shapes;
                    work.RequestedLantern=lanternPosition;
                    work.Rings=rings;
                    var target=work;
                    pending=Task.Run(()=>renderer.PrepareLive(target));
                }
            }
            bool covered=ready!=null && Covers(ready);
            if(!covered || ready==null || ready.View.Mode!=v.Mode)
            {
                // A camera cut within one location can leave the old field
                // entirely off screen. Start the new field on the pointer.
                // Keep the spring through ordinary panning and mode switches.
                if(!covered)lantern.Reset();
                exposure=default;
                displayedActors=null;
                shown=null;
                return;
            }
            var fruit=ready.View.Mode==DisplayMode.Lit?actors.Pickup(renderer.Scene):null;
            // The cursor is a uniform on the GPU. Apply equipment changes
            // even when a previous scene window is still in flight.
            if(ready.Deferred && (ready.View.CursorGain!=v.CursorGain ||
                ready.View.Mode==DisplayMode.Lit && ready.RequestedLantern!=lanternPosition))
            {
                ready.View=ready.View with {CursorGain=v.CursorGain};
                ready.RequestedLantern=lanternPosition;
                if(lanternPosition is { } source)ready.Source=source;
                fresh=true;
            }
            if((emittersChanged || GpuComposite.Device?.PendingLights==true) && ready.Deferred)
            {
                fresh=true;
                emittersChanged=false;
            }
            if(!shown.HasValue || fresh || displayedSettings!=RenderSettings.Current || fruit!=ready.Fruit || !ReferenceEquals(displayedActors,shapes))
            {
                var lens=ready.View.Mode==DisplayMode.Lit && shapes.Length>=128?
                    LensWork?.Invoke(renderer.Scene,shapes,renderer.Coverage):null;
                inspected=null;
                displayedSettings=RenderSettings.Current;
                if(ready.Deferred && ready.View.Mode is DisplayMode.Lit or DisplayMode.Occlusion)
                {
                    var frame=renderer.Receivers(ready,shapes,lens,fruit);
                    if(Upload(ready,frame))inspected=frame;
                    else
                    {
                        renderer.PrepareSoftware(ready);
                        renderer.ComposeLive(ready,shapes,null,fruit);
                        Upload(ready);
                    }
                }
                else
                {
                    renderer.ComposeLive(ready,shapes,lens,fruit);
                    Upload(ready);
                }
            }
            if(shown is View last)
            {
                Strength=exposure.Advance(clock)*comparison.Strength;
                Composite(e.SpriteBatch,last);
                if(InspectMotion && objects!=null && inspected is { } packet && packet.World==renderer.Scene &&
                    last==ready.View && ReferenceEquals(ready.Actors,shapes))
                {
                    var aim=new Point((Game1.viewport.X+Aim.X)/4-area.X,(Game1.viewport.Y+Aim.Y)/4-area.Y);
                    string info=objects.Inspect(batch,last,aim,shapes,renderer.Coverage,packet);
                    string text="Cyan  live    Orange  unmatched draw    Pink  stale receiver\n"+info;
                    float scale=Math.Min(1,(Game1.viewport.Width-32)/Game1.smallFont.MeasureString(text).X);
                    var size=Game1.smallFont.MeasureString(text)*scale;
                    int x=(int)(Game1.viewport.Width-size.X)/2;
                    batch.Draw(Game1.staminaRect,new Rectangle(x-6,12,(int)size.X+12,(int)size.Y+8),Color.Black*.8f);
                    batch.DrawString(Game1.smallFont,text,new Vector2(x,16),Color.White,0,Vector2.Zero,scale,SpriteEffects.None,0);
                }
            }
        }
        catch(Exception ex){Fail(ex);}
    }
    bool CursorReady()=>!Directed && GeometryEnabled && mode!=DisplayMode.Original && Available() && farm==Game1.currentLocation &&
        !Game1.game1.takingMapScreenshot && Game1.activeClickableMenu==null && Context.IsPlayerFree &&
        !Game1.fadeToBlack && shown.HasValue && Renderer!=null && !Orbiting;

    bool cursorOnHud;

    [EventPriority(EventPriority.Low)]
    internal void DrawCursor(object? sender,RenderedWorldEventArgs e)
    {
        cursorOnHud=false;
        if(Game1.game1.takingMapScreenshot)return;
        // Keep the orbit picture in the world pass. The toolbar and clock
        // can be composited over it even after SMAPI raises Rendered.
        bool preview=orbit is {ElevationReview:false,ShowingPreview:true} &&
            Game1.activeClickableMenu==null && Available();
        if(preview)orbit!.DrawScene(e.SpriteBatch);
        SurfaceCursor.Active=preview || EditingNote || DeveloperPanel.HoldsPointer || CursorReady();
    }

    internal void DrawHudCursor(object? sender,RenderedHudEventArgs e)
    {
        DrawReviewControls(e.SpriteBatch);
        cursorOnHud=true;
    }

    internal void DrawOverlayCursor(object? sender,RenderedEventArgs e)
    {
        if(!cursorOnHud)DrawReviewControls(e.SpriteBatch);
    }

    void DrawReviewControls(SpriteBatch batch)
    {
        if(Game1.game1.takingMapScreenshot || Game1.activeClickableMenu!=null)return;
        if(orbit is {ElevationReview:false} && Available())orbit.DrawHud(batch);
        else if(CursorReady() && !EditingNote && !DeveloperPanel.HoldsPointer)DrawOverlay(batch);
    }

    void DrawOverlay(SpriteBatch batch)
    {
        using var overlay=new ReviewOverlay(batch);
        var pointer=OrbitPointer(helper.Input.GetCursorPosition());
        var scale=4*ReviewOverlay.WorldToUI(Game1.viewport.Width,Game1.viewport.Height).X;
        if(Game1.displayHUD && Game1.onScreenMenus.Any(menu=>menu is (StardewValley.Menus.Toolbar
            or StardewValley.Menus.DayTimeMoneyBox) && menu.isWithinBounds(pointer.X,pointer.Y)))
        {
            SurfaceCursor.DrawPointer(batch,pointer.ToVector2(),scale);
            return;
        }
        var cursor=Current();
        SurfaceCursor.Draw(batch,Renderer!.Scene,cursor.LampX,cursor.LampY,pointer.ToVector2(),scale,cursorActors);
    }

    bool Upload(LightWindow result,GpuFrame? frame=null)
    {
        var v=result.View;
        if(scale==null || scale.Width!=v.Width || scale.Height!=v.Height)
        {
            scale?.Dispose();emit?.Dispose();
            var device=Game1.graphics.GraphicsDevice;
            scale=new Texture2D(device,v.Width,v.Height);
            emit=new Texture2D(device,v.Width,v.Height);
        }
        if(frame==null)
        {
            scale.SetData(result.Scale,0,v.Width*v.Height);
            emit!.SetData(result.Emit,0,v.Width*v.Height);
        }
        patchBounds=default;
        var patch=result.Patch;
        if(v.Mode is (DisplayMode.Lit or DisplayMode.Occlusion) && patch.Width>0)
        {
            if(patchScale==null || patchScale.Width<patch.Width || patchScale.Height<patch.Height)
            {
                int width=Math.Max(patchScale?.Width??128,patch.Width);
                int height=Math.Max(patchScale?.Height??192,patch.Height);
                patchScale?.Dispose();patchEmit?.Dispose();
                patchScale=new Texture2D(scale.GraphicsDevice,width,height);
                patchEmit=new Texture2D(scale.GraphicsDevice,width,height);
            }
            patchBounds=new Rectangle(0,0,patch.Width,patch.Height);
            patchOffset=new Vector2(patch.X*4,patch.Y*4);
            if(frame==null)
            {
                patchScale.SetData(0,patchBounds,patch.Scale,0,patch.Width*patch.Height);
                patchEmit!.SetData(0,patchBounds,patch.Emit,0,patch.Width*patch.Height);
            }
        }
        if(frame!=null && !GameComposite.Draw(log,frame,scale,emit,patchScale,patchEmit))return false;
        if(shown==null)log.Log($"Live lighting ready at {v.Width} x {v.Height}.",LogLevel.Trace);
        if(v.Mode!=DisplayMode.Lit && orbitMesh==null && Renderer!=null)
        {
            var scene=Renderer.Scene;
            orbitMesh=Task.Run(()=>Survey.Prepare(scene));
        }
        displayedActors=result.Actors;
        shown=v;
        return true;
    }
    void Composite(SpriteBatch b,View v)
    {
        var at=new Vector2((area.X+v.X)*4-Game1.viewport.X,(area.Y+v.Y)*4-Game1.viewport.Y);
        Color tint=Color.White*Strength;
        void Pass(Texture2D tex,Texture2D? patch,BlendState blend)
        {
            b.Begin(SpriteSortMode.Deferred,blend,SamplerState.PointClamp);
            try
            {
                b.Draw(tex,at,null,tint,0,Vector2.Zero,4,SpriteEffects.None,0);
                if(patchBounds.Width>0)b.Draw(patch!,at+patchOffset,patchBounds,tint);
            }
            finally { b.End(); }
        }
        b.End();
        try
        {
            if(v.Mode is DisplayMode.Lit or DisplayMode.Occlusion)
            {
                Pass(scale!,patchScale,multiply);
                Pass(emit!,patchEmit,add);
            }
            else
            {
                b.Begin(SpriteSortMode.Deferred,BlendState.Opaque,SamplerState.PointClamp);
                try
                {
                    b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.viewport.Width,Game1.viewport.Height),new Color(23,28,34));
                    b.Draw(emit!,at,null,Color.White,0,Vector2.Zero,4,SpriteEffects.None,0);
                }
                finally { b.End(); }
            }
        }
        finally { b.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp); }
    }
}
