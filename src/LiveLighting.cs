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
    readonly IModHelper helper;
    readonly IMonitor log;
    readonly NativeFish fish=new();
    internal void UpdateFish(Scene scene,float seconds)=>fish.Update(scene,Game1.currentLocation,helper,log,seconds);
    readonly WorldNotes notes;
    internal WorldNotes Notes=>notes;
    internal Func<System.Numerics.Vector3,WorldNote?>? ReviewNote;
    internal Func<WorldNote,System.Numerics.Vector3?>? ReviewNotePosition;
    internal Action<System.Numerics.Vector3>? ReviewApprove;
    internal Func<bool>? ReviewEditing;
    internal bool EditingNote=>ReviewEditing?.Invoke()==true || orbit?.Editing==true;
    // Use the presented frame even in orbit and normal view. FocusScene
    // only exposes lit frames. Never pick against the previous location.
    internal Scene? ReviewScene=>farm==Game1.currentLocation && shown!=null?Renderer?.Scene:null;
    internal Frame? ReviewFrame=>ReviewScene?.Frame;

    internal const string AtlasHelp="pbr_probe_atlas [live | centerX centerY baseZ]  Physical source pixels, Z up. One static capture. May pause rendering briefly.";
    Task<string>? atlasResult;
    internal string RequestAtlas(string[] args)
    {
        if(atlasResult!=null)return "A probe atlas is already in progress.";
        if(GpuComposite.Device is not { Directional:true,Atlas:null } gpu ||
            ReviewScene is not { } scene || !GeometryEnabled)
            return "Use remastered 3D lighting with Cascades and wait for the scene.";
        System.Numerics.Vector3? center=null;
        bool live=args.Length==1 && args[0].Equals("live",StringComparison.OrdinalIgnoreCase);
        if(live && gpu.Grids!=ProbeMode.Volume)return "Enable 3D lighting first with pbr_probes volume.";
        if(!live && args.Length>0)
        {
            if(args.Length!=3 || !int.TryParse(args[0],out int x) || !int.TryParse(args[1],out int y) ||
                !int.TryParse(args[2],out int z) || (uint)(x-scene.Frame.Area.X)>=scene.W ||
                (uint)(y-scene.Frame.Area.Y)>=scene.H || z is < -512 or >512)return AtlasHelp;
            center=new(x-scene.Frame.Area.X,y-scene.Frame.Area.Y,z);
        }
        var done=new TaskCompletionSource<string>();
        atlasResult=done.Task;
        gpu.Atlas=new(Path.Combine(Constants.DataPath,"ProbeAtlases"),scene,center,done.SetResult,live);
        gpu.RepaintLighting();
        return "Capturing a 3D probe atlas. Hold still briefly.";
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
    readonly bool standardFarmTerrainReview;
    bool TerrainReview(GameLocation location)=>standardFarmTerrainReview &&
        (location is Farm && Game1.whichFarm==0 || location.Name=="Backwoods" ||
         MapWindow.ReviewExtent(location.Name,location.mapPath.Value,
             location.Map.DisplayWidth/4,location.Map.DisplayHeight/4).HasValue);
    // The editor needs a bare map. In play the game draws every tree
    // and building again, so the lens and the lights need their owners too.
    internal bool LaunchBareMap { get; set; }
    (OrbitDrag Press,Point Hit,int X,int Y)? awaitingEditor;
    bool BareMap(GameLocation location)=>TerrainReview(location) &&
        (LaunchBareMap || awaitingEditor.HasValue || TerrainEditorOpen);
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
    bool enabled=true;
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
    // the sky of the frame on screen, including the yard's fixed morning.
    internal int? HudMinutes
    {
        get
        {
            if(!GeometryEnabled || farm!=Game1.currentLocation || farm==null ||
                shown==null || !Available())return null;
            int? time=orbit?.ShowingPreview==true?orbit.HudMinutes:
                shown.Value.Mode==DisplayMode.Lit?ready?.Sky?.PreviewMinutes:null;
            return time??(ReviewWeather.Active(farm)?(int)Sky.Minutes(Sky.ReviewTime):null);
        }
    }
    WorldPointer pointer;
    internal (int X,int Y) Aim {get;private set;}
    internal float Strength {get;private set;}
    GameLocation? failed;
    internal bool Enabled=>enabled;
    internal bool GeometryEnabled=>enabled && RenderSettings.Current.Geometry3D;
    public bool Inspecting=>GeometryEnabled && (drawMode!=DisplayMode.Lit || Orbiting);
    bool repaired,mailIndicator;
    int fieldOfficeRestoration;
    (int Count,int Signature) museumDisplay;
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
    internal bool CanStartOrbit=>GeometryEnabled && Available() && farm==Game1.currentLocation &&
        shown.HasValue && Renderer!=null && !Game1.fadeToBlack && !Game1.player.UsingTool;

    internal bool LaunchTerrainReady=>orbit?.ElevationReady==true;

    internal bool OpenLaunchOrbit(Point? focus,Orbit? opening=null,float zoom=1.5f)
    {
        var cursor=TerrainPointer();
        var feet=Game1.player.GetBoundingBox();
        int offset=focus.HasValue?-100:100;
        if(!BeginOrbit(new(default,cursor.X+offset,cursor.Y+40),focus??new(feet.Center.X/4,feet.Bottom/4),
            cursor.X,cursor.Y,spotlight:focus.HasValue))return false;
        if(focus.HasValue)orbit!.FrameLaunchSubject(opening,zoom);
        return true;
    }

    internal bool OpenLaunchTerrain(string? location)
    {
        if(TerrainReview(Game1.currentLocation) && Renderer?.Scene.Frame.TerrainReview!=true)return false;
        var cursor=TerrainPointer();
        var feet=Game1.player.GetBoundingBox();
        if(!BeginOrbit(new(default,cursor.X,cursor.Y),new(feet.Center.X/4,feet.Bottom/4),
            cursor.X,cursor.Y,elevation:true))return false;
        orbit!.FocusTerrainReview(location);
        if(Renderer?.Scene is {Terrain: { } terrain} scene &&
            (scene.Frame.FarmCliffs || Game1.currentLocation.Name=="Backwoods"))
            log.Log($"Terrain Review fitted {terrain.FittedRockColumns} rock columns on {Game1.currentLocation.Name}.",LogLevel.Info);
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
            if(elevation && TerrainReview(Game1.currentLocation) && !scene.Frame.TerrainReview)
            {
                awaitingEditor=(drag,hit,x,y);
                delay=1;
                return true;
            }
            var shapes=scene.Frame.TerrainReview?Array.Empty<Cutout>():cursorActors;
            var picked=scene.Pick(hit.X-area.X,hit.Y-area.Y,shapes);
            var location=Game1.currentLocation;
            string save=ElevationSave;
            var map=TerrainMap(location,save);
            string name=ReviewYard.SavedMapName(location.NameOrUniqueName);
            string season=TerrainSeason;
            var edits=ElevationFor(location,season);
            var displayed=scene.Frame.ElevationEdits??ElevationEdits.Empty;
            bool annotations=scene.Terrain?.Landscape!=null;
            if(!annotations && (!edits.Pins.SequenceEqual(displayed.Pins) || !edits.Edges.SequenceEqual(displayed.Edges) ||
                !edits.Fronts.SequenceEqual(displayed.Fronts) || !edits.SingleEdges.SequenceEqual(displayed.SingleEdges)))delay=1;
            orbit=new OrbitMenu(scene,shapes,view with {Mode=mode},picked.Point,drag,x,y,
                orbitMesh??=Task.Run(()=>Survey.Prepare(scene)),log,notes,edits,(before,after)=>
                {
                    var saved=elevationFiles.Update(map,save,name,before,after,season);
                    if(!annotations && farm==location && !saved.SameGeometry(before))delay=1;
                    return saved;
                },spotlight?picked.Light:lanternPosition,elevation,ReviewNote,dragging,
                ReviewYard.IsObjectReviewMap(name)?ReviewNotePosition:null,
                ReviewYard.IsObjectReviewMap(name)?ReviewApprove:null);
            log.Log(elevation?"Opened the elevation inspector.":"Opened the orbit inspector.",LogLevel.Trace);
            return true;
        }
        catch(Exception error){log.Log($"Could not open the orbit view. {error}",LogLevel.Error);return false;}
    }

    public LiveLighting(IModHelper helper,IMonitor log,WorldNotesConfig noteConfig)
    {
        this.helper=helper;this.log=log;
        standardFarmTerrainReview=noteConfig.StandardFarmTerrainReview;
        string? sharedNotes=!Path.IsPathFullyQualified(noteConfig.NotesFile) &&
            noteConfig.SpriteInventoryFile is { } path && Path.IsPathFullyQualified(path)
            ?Path.GetDirectoryName(path):null;
        notes=new WorldNotes(Path.Combine(helper.DirectoryPath,noteConfig.NotesFile),sharedNotes);
        notes.Changed+=()=>orbit?.ReloadNotes();
        elevationFiles=new ElevationFiles(
            ElevationFiles.StorageDirectory(noteConfig.TerrainEditsDirectory,noteConfig.NotesFile,Constants.DataPath),
            ElevationFiles.LegacyInstallations(helper.DirectoryPath),farmReview:standardFarmTerrainReview);
        var events=helper.Events;
        // Hold the offline review clock without telling the game to pause
        // tool swings, charged tools, movement or other gameplay updates.
        if(standardFarmTerrainReview)
            events.GameLoop.UpdateTicking+=(_,_)=>{if(Context.IsWorldReady)Game1.gameTimeInterval=0;};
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
                Game1.activeClickableMenu is PreviewMenu or OrbitMenu)return;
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
                if(pending is not {IsCompleted:false} && scenes.Ready && scenes.Present(stagedObjects!.Bind))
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
            if(Renderer!=null)actors.Begin(objects,drawMode,orbit?.OriginalPreview==true);
        };
        events.Display.RenderedWorld+=Draw;
        // Keep the simulation and native movement controls running. Only
        // the inspector owns the mouse and its own navigation keys.
        events.Display.Rendered+=(_,e)=>{
            actors.End();
            if(orbit==null || Game1.game1.takingMapScreenshot)return;
            if(Game1.activeClickableMenu!=null || !Available()){CloseOrbit();return;}
            orbit.draw(e.SpriteBatch);
        };
        events.GameLoop.UpdateTicked+=(_,_)=>{
            if(orbit==null)return;
            var p=orbit.ElevationReview?TerrainPointer():OrbitPointer(helper.Input.GetCursorPosition());
            orbit.UpdatePointer(p.X,p.Y);
        };
        events.Input.MouseWheelScrolled+=(_,e)=>orbit?.receiveScrollWheelAction(e.Delta);
        events.GameLoop.ReturnedToTitle+=(_,_)=>Reset();
        events.Specialized.LoadStageChanged+=(_,e)=>{
            saveRestored=e.NewStage==LoadStage.Loaded;
            if(e.NewStage is LoadStage.Loaded or LoadStage.Ready)PrepareEntry();
        };
        events.GameLoop.SaveLoaded+=(_,_)=>PrepareEntry();
        events.GameLoop.DayStarted+=(_,_)=>{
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
            if(ReviewEditing?.Invoke()==true)return;
            if(e.Button==SButton.V && orbit?.ElevationReview!=true && orbit?.Editing!=true &&
                Game1.keyboardDispatcher?.Subscriber?.Selected!=true && Available() && GeometryEnabled &&
                (Context.IsPlayerFree && Game1.activeClickableMenu==null || TelevisionDialogue()) &&
                GpuComposite.Device is { } airDevice)
            {
                helper.Input.Suppress(e.Button);
                if(helper.Input.IsDown(SButton.LeftShift) || helper.Input.IsDown(SButton.RightShift))
                {
                    airDevice.AirScope=(AirSource)(((int)airDevice.AirScope+1)%4);
                    airDevice.SetAir(airDevice.Air==AirMode.Off?AirMode.Only:airDevice.Air);
                }
                else airDevice.SetAir((AirMode)(((int)airDevice.Air+1)%4));
                Game1.addHUDMessage(new HUDMessage($"Light in air · {airDevice.AirLabel} · {airDevice.AirScope}",2));
                return;
            }
            bool compare=e.Button==SButton.F8 && (helper.Input.IsDown(SButton.LeftShift) || helper.Input.IsDown(SButton.RightShift));
            bool indirect=e.Button==SButton.F8 && (helper.Input.IsDown(SButton.LeftControl) || helper.Input.IsDown(SButton.RightControl));
            if(compare || indirect)
            {
                if(orbit?.Editing==true ||
                   ((!Context.IsPlayerFree || Game1.activeClickableMenu!=null) && !TelevisionDialogue()) ||
                   Game1.keyboardDispatcher?.Subscriber?.Selected==true || !Available())return;
                helper.Input.Suppress(e.Button);
                if(GpuComposite.Device is not { } gpu)
                {
                    Game1.showRedMessage("GPU lighting is unavailable.");
                    return;
                }
                if(compare && indirect)
                {
                    Game1.addHUDMessage(new HUDMessage(RequestAtlas(Array.Empty<string>()),2));
                    return;
                }
                if(compare)gpu.Grids=gpu.Grids==ProbeMode.Volume?ProbeMode.Cascades:ProbeMode.Volume;
                else gpu.Inspect=gpu.Inspect==LightInspection.Bounce?LightInspection.Combined:LightInspection.Bounce;
                gpu.RepaintLighting();
                string label=gpu.Grids switch {ProbeMode.Volume=>"3D radiance cascades",ProbeMode.Cascades=>"Projected cascades",_=>gpu.Grids.ToString()};
                if(gpu.Inspect==LightInspection.Bounce)label+=" - indirect only";
                Game1.addHUDMessage(new HUDMessage(label,2));
                log.Log(label,LogLevel.Trace);
                return;
            }
            if(e.Button is SButton.Q or SButton.C or SButton.M &&
                Game1.keyboardDispatcher?.Subscriber?.Selected==true && orbit?.Editing!=true)return;
            if(orbit!=null)
            {
                if(!Available()){CloseOrbit();return;}
                if(e.Button==SButton.F8 && !orbit.Editing)CloseOrbit();
                else
                {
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
                    else if((e.Button is SButton.Escape or SButton.F9 or SButton.Q or SButton.C or SButton.M or SButton.U or SButton.Z or SButton.R or SButton.H
                        or SButton.D9 or SButton.D0 or SButton.Home or SButton.Left or SButton.Right or SButton.Up or SButton.Down ||
                        orbit.ElevationReview && e.Button is SButton.D2 or SButton.D3 or SButton.D4
                            or SButton.OemOpenBrackets or SButton.OemCloseBrackets or SButton.V ||
                        orbit.GuideEditing && e.Button is SButton.T or SButton.B or SButton.E ||
                        e.Button==SButton.P && orbit.CanApproveSprite) &&
                        e.Button.TryGetKeyboard(out var orbitKey))
                    {
                        helper.Input.Suppress(e.Button);
                        orbit.receiveKeyPress(orbitKey);
                        if(orbit.ReturningToPbr)mode=DisplayMode.Lit;
                    }
                    return;
                }
            }
            // The study uses H for its hearth. This handler runs before
            // ReviewYard's input handler, so leave the key to that room.
            if(e.Button==SButton.H && Context.IsPlayerFree && CanStartOrbit &&
                !ReviewYard.Study(Game1.currentLocation,out bool _))
            {
                helper.Input.Suppress(e.Button);
                var (x,y)=OrbitPointer(e.Cursor);
                var hit=(e.Cursor.AbsolutePixels/4f).ToPoint();
                BeginOrbit(new(default,x,y),hit,x,y,elevation:true);
                return;
            }
            if(e.Button is (SButton.Q or SButton.C) && GeometryEnabled && Context.IsPlayerFree &&
                Game1.activeClickableMenu==null && Available())
            {
                helper.Input.Suppress(e.Button);
                mode=e.Button==SButton.Q?ReviewLayers.ToggleGraphics(mode):ReviewLayers.NextWorldChannel(mode);
                Game1.addHUDMessage(new HUDMessage(ReviewLayers.Label(mode),2));
                log.Log($"PBR view: {mode}.",LogLevel.Trace);
                return;
            }
            if(e.Button!=SButton.F8 || !Context.IsPlayerFree || !Available())return;
            helper.Input.Suppress(e.Button);
            enabled=!enabled;
            mode=DisplayMode.Lit;
            Reset();
            Game1.addHUDMessage(new HUDMessage(enabled?"Mouse lantern on":"Mouse lantern off",2));
        };
    }

    internal static Point TerrainPointer()=>new(Game1.getMouseX(true),Game1.getMouseY(true));

    internal static Point OrbitPointer(ICursorPosition cursor)
    {
        var p=cursor.ScreenPixels*ReviewOverlay.WorldToUI(Game1.viewport.Width,Game1.viewport.Height);
        return p.ToPoint();
    }

    internal static bool WorldCamera()=>SceneExposure.WorldCamera(Game1.currentMinigame!=null,
        Game1.farmEvent!=null,Game1.eventUp,Game1.CurrentEvent?.playerControlSequence==true);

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
        if(farm==location && delay<=0)delay=12;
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
        log.Log($"Lighting skipped this location. Change locations or toggle F8 to retry. {error}",LogLevel.Error);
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
    static (TreeState Trees,int Orchard,int Shrubs) ReadPlants(GameLocation location)
    {
        var trees=new TreeState();
        int orchard=0,shrubs=0;
        foreach(var (tile,feature) in location.terrainFeatures.Pairs)
        {
            if(feature is StardewValley.TerrainFeatures.Tree tree)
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
            StageScene(location,ReadPlants(location));
        }
        catch(Exception error){RefreshFailed(error);}
    }

    void StageScene(GameLocation location,(TreeState Trees,int Orchard,int Shrubs) observed)
    {
        plants=observed;
        farm=location;
        delay=0;
        repaired=location is StardewValley.Locations.Beach sand && sand.bridgeFixed.Value;
        fieldOfficeRestoration=FieldOfficeRestoration(location);
        mailIndicator=location is Farm && Game1.mailbox.Count>0;
        museumDisplay=MuseumState(location);
        petBowlState=PetBowlState(location);
        checkoutState=location.Name=="SeedShop"?ShopRoomArt.CheckoutState(Game1.player.MaxItems):0;
        changes??=new ObjectChanges(location);
        bool bare=BareMap(location);
        var layer=new LiveObjects(location,Capture.Window(location,bare));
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
        if(atlasResult is { } result)
        {
            if(GpuComposite.Device is { Atlas:{ } request } gpu && (!enabled ||
                !RenderSettings.Current.Geometry3D || request.Scene!=ReviewScene || !gpu.Directional))
                gpu.CancelAtlas();
            if(result.IsCompletedSuccessfully)
            {
                atlasResult=null;
                log.Log(result.Result,LogLevel.Info);
                if(Context.IsWorldReady)Game1.addHUDMessage(new HUDMessage(result.Result.StartsWith("Saved probe atlas ",StringComparison.Ordinal)
                    ?"Saved an HTML viewer in ProbeAtlases. Check the SMAPI log for the path.":result.Result,2));
            }
        }
        if(!RenderSettings.Current.Geometry3D)
        {
            // Retire the observers, outstanding jobs and 3D cursor together.
            // Re-enabling builds a fresh scene including edits made in 2D.
            if(farm!=null || failed!=null)Reset();
            drawMode=mode=DisplayMode.Lit;
            comparison=default;
            return;
        }
        if(!enabled || Game1.game1.takingMapScreenshot ||
            Game1.activeClickableMenu is PreviewMenu or OrbitMenu)return;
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
            if(scenes.Building || !Retired() || !Context.IsPlayerFree || Game1.fadeToBlack || Game1.player.UsingTool)return;
            if(standardFarmTerrainReview)
            {
                bool bare=Renderer.Scene.Frame.TerrainReview;
                if(bare && awaitingEditor is { } request && CanStartOrbit)
                {
                    awaitingEditor=null;
                    BeginOrbit(request.Press,request.Hit,request.X,request.Y,elevation:true);
                }
                if(bare!=BareMap(location) && delay<=0)delay=1;
            }
            if(delay<=0 && e.IsMultipleOf(12) &&
                (ReadPlants(location)!=plants || MuseumState(location)!=museumDisplay ||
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
            var observed=ReadPlants(location);
            if(observed.Trees.Falling){delay=4;return;}
            StageScene(location,observed);
        }
        catch(Exception ex){RefreshFailed(ex);}
    }

    internal (int X,int Y) ReadAim()
    {
        var view=Game1.viewport;
        // SMAPI's absolute position may still reference the previous
        // viewport on the first tick through a door.
        var mouse=helper.Input.GetCursorPosition().ScreenPixels;
        bool hold=(Game1.activeClickableMenu!=null || Game1.dialogueUp) && !TelevisionDialogue();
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
        return new(x,y,width,height,Math.Clamp(p.X/4-area.X,0,w-1),Math.Clamp(p.Y/4-area.Y,0,h-1),drawMode);
    }
    void Draw(object? sender,RenderedWorldEventArgs e)
    {
        if(!GeometryEnabled || !Available() || farm!=Game1.currentLocation ||
            Game1.game1.takingMapScreenshot || Game1.activeClickableMenu is PreviewMenu or OrbitMenu ||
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
            var source=lantern.Advance(renderer.Scene,renderer.Scene.LanternTarget(contact),clock);
            lanternPosition=source;
            UpdateFish(renderer.Scene,(float)clock);
            if(v.Mode==DisplayMode.Lit)
            {
                var screen=ArtCamera.Project(source);
                v=v with {LampX=Math.Clamp((int)MathF.Floor(screen.X),0,renderer.Scene.W-1),
                    LampY=Math.Clamp((int)MathF.Floor(screen.Y),0,renderer.Scene.H-1)};
            }
            bool fresh=false;
            if(pending is {IsCompleted:true})
            {
                if(pending.Exception!=null)throw pending.Exception;
                if(pendingRipples)ready!.PresentRipples(work);
                else (ready,work)=(work,ready??new LightWindow(0,0));
                pendingRipples=false;
                fresh=true;
                pending=null;
            }
            if(orbit!=null)
            {
                if(Game1.activeClickableMenu==null)
                {
                    bool fallback=false;
                    var soil=objects?.Crops.Snapshot(out fallback);
                    if(fallback)Invalidate(Game1.currentLocation);
                    bool terrainOnly=renderer.Scene.Frame.TerrainReview;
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
                bool hover=v.Mode==DisplayMode.Lit && !fishing && CursorReady() && !EditingNote &&
                    Game1.game1.IsActive && !Game1.dialogueUp && contact.Owner>=0;
                var mouse=Microsoft.Xna.Framework.Input.Mouse.GetState();
                var rings=renderer.Scene.Water?.Cursor.Update(renderer.Scene,hover?contact.Point:null,clock,
                    new(mouse.X,mouse.Y)).AtSea(renderer.Scene,Game1.currentLocation.waterPosition)
                    .WithImpact(renderer.Scene,clock)??default;
                var update=ready?.Next(renderer.Scene,v,seconds,fishing,shapes,source)??LightUpdate.Full;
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
                    work.RequestedLantern=source;
                    work.Rings=rings;
                    var target=work;
                    pending=Task.Run(()=>renderer.PrepareLive(target));
                }
            }
            var viewport=Game1.viewport;
            var map=Game1.currentLocation.Map;
            bool covered=ready!=null && SceneExposure.Covers(ready.View,area,map.DisplayWidth,map.DisplayHeight,
                viewport.X,viewport.Y,viewport.Width,viewport.Height);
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
            if(ready.Deferred && ready.View.Mode==DisplayMode.Lit && ready.Source!=source)
            {
                ready.RequestedLantern=ready.Source=source;
                fresh=true;
            }
            if((emittersChanged || GpuComposite.Device?.PendingLights==true) && ready.Deferred)
            {
                fresh=true;
                emittersChanged=false;
            }
            if(fresh || displayedSettings!=RenderSettings.Current || fruit!=ready.Fruit || !ReferenceEquals(displayedActors,shapes))
            {
                var lens=ready.View.Mode==DisplayMode.Lit && shapes.Length>=128?
                    LensWork?.Invoke(renderer.Scene,shapes,renderer.Coverage):null;
                displayedSettings=RenderSettings.Current;
                if(ready.Deferred && ready.View.Mode is DisplayMode.Lit or DisplayMode.Occlusion)
                {
                    var frame=renderer.Receivers(ready,shapes,lens,fruit);
                    if(!Upload(ready,frame))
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
            }
        }
        catch(Exception ex){Fail(ex);}
    }
    bool CursorReady()=>GeometryEnabled && mode!=DisplayMode.Original && Available() && farm==Game1.currentLocation &&
        !Game1.game1.takingMapScreenshot && Game1.activeClickableMenu==null && Context.IsPlayerFree &&
        !Game1.fadeToBlack && shown.HasValue && Renderer!=null && !Orbiting;

    [EventPriority(EventPriority.Low)]
    internal void DrawCursor(object? sender,RenderedWorldEventArgs e)
    {
        bool editing=ReviewEditing?.Invoke()==true;
        if(!editing && !CursorReady())return;
        SurfaceCursor.Active=true;
        if(!editing && !Renderer!.Scene.Frame.Indoors)DrawCursor(e.SpriteBatch,false);
    }

    internal void DrawIndoorCursor(object? sender,RenderedEventArgs e)
    {
        if(EditingNote || !CursorReady() || !Renderer!.Scene.Frame.Indoors)return;
        using var overlay=new ReviewOverlay(e.SpriteBatch);
        DrawCursor(e.SpriteBatch,true);
    }

    void DrawCursor(SpriteBatch batch,bool overlay)
    {
        var cursor=Current();
        var origin=new Vector2(area.X*4-Game1.viewport.X,area.Y*4-Game1.viewport.Y);
        float scale=4;
        Vector2? pointer=null;
        if(overlay)
        {
            var ui=ReviewOverlay.WorldToUI(Game1.viewport.Width,Game1.viewport.Height);
            origin*=ui;
            scale*=ui.X;
            pointer=new(Game1.getMouseX(true),Game1.getMouseY(true));
        }
        SurfaceCursor.Draw(batch,Renderer!.Scene,cursor.LampX,cursor.LampY,origin,scale,cursorActors,
            shown!.Value.Mode==DisplayMode.Lit?ready?.Source:lanternPosition,pointer);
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
