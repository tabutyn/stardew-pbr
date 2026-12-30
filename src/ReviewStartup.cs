using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace StardewPBR;

// The shortcuts opt into a named offline save. Only Terrain Review enables stair travel.
// The normal mod runs without a startup action.
internal sealed record ReviewStartup(string Mode,string Slot)
{
    internal bool Terrain=>Mode=="terrain";
    internal bool Objects=>Mode=="objects";
    bool Play=>Mode=="play";
    readonly string? view=Mode=="terrain"?StartView():null;

    // Keep a preferred editor view alongside this profile's drafts. An
    // explicit single-launch selection always takes precedence.
    static string? StartView()
    {
        string? requested=Environment.GetEnvironmentVariable("PBR_TERRAIN_VIEW");
        if(!string.IsNullOrWhiteSpace(requested))return requested;
        string? folder=Environment.GetEnvironmentVariable("PBR_LAUNCH_TERRAIN_EDITS");
        if(string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder))return null;
        string path=Path.Combine(folder,"start-view.txt");
        try { return File.Exists(path)?File.ReadLines(path).FirstOrDefault()?.Trim():null; }
        catch(IOException) { return null; }
        catch(UnauthorizedAccessException) { return null; }
    }

    internal static ReviewStartup? Read(IMonitor log)
    {
        string? mode=Environment.GetEnvironmentVariable("PBR_LAUNCH_MODE");
        if(mode is null or "" or "game")return null;
        if(mode is not ("terrain" or "objects" or "play"))
        {
            log.Log($"Unknown Stardew PBR launch mode '{mode}'.",LogLevel.Error);
            return null;
        }

        string? slot=Environment.GetEnvironmentVariable("PBR_LAUNCH_SAVE");
        string? saves=Environment.GetEnvironmentVariable("PBR_LAUNCH_SAVES");
        var comparison=OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
        if(string.IsNullOrWhiteSpace(slot) || slot is "." or ".." || slot.IndexOfAny(new[]{'/','\\'})>=0 ||
           string.IsNullOrWhiteSpace(saves) || !Path.IsPathFullyQualified(saves) ||
           !Path.TrimEndingDirectorySeparator(Path.GetFullPath(saves)).Equals(
               Path.TrimEndingDirectorySeparator(Path.GetFullPath(Constants.SavesPath)),comparison) ||
           !File.Exists(Path.Combine(saves,slot,slot)))
        {
            log.Log("Startup could not find the specified save in the offline profile.",LogLevel.Error);
            return null;
        }
        return new(mode,slot);
    }

    internal void Open(IModHelper helper,IMonitor log,LiveLighting live,ReviewYard review)
    {
        var deadline=DateTime.UtcNow.AddSeconds(90);
        var (cliff,place)=view switch
        {
            "farm-path-orbit"=>(new Vector2(41,5),"Farm north path"),
            "town-stairs-orbit"=>(new Vector2(20,49),"west Town stairs"),
            "town-landing-orbit"=>(new Vector2(20,49),"west Town landing corner"),
            "town-approach-orbit"=>(new Vector2(20,49),"west Town stair approach"),
            "town-west-orbit" or "town-west-height"=>(new Vector2(10,54),"west Town entrance"),
            "town-river-height" or "town-river-orbit"=>(new Vector2(88,8),"north Town river cliffs"),
            "town-east-orbit"=>(new Vector2(120,70),"east Town cliff"),
            "town-bend-orbit"=>(new Vector2(63,54),"Town rock 324 bend"),
            "forest-steps-orbit"=>(new Vector2(98,99),"southern Forest steps"),
            "forest-orbit"=>(new Vector2(76,8),"Cindersap Forest"),
            "forest" or "forest-height"=>(new Vector2(69,2),"Cindersap Forest"),
            "backwoods" or "backwoods-height"=>(new Vector2(14,30),"Backwoods"),
            "backwoods-steps"=>(new Vector2(14,30),"Backwoods south steps"),
            "walkway"=>(new Vector2(41,5),"north walkway"),
            "west"=>(new Vector2(9,34),"west cliffs"),
            "northwest"=>(new Vector2(7,10),"northwest corner"),
            _=>(new Vector2(39,10),"north cliff")
        };
        Point? focus=view switch
        {
            "farm-path-orbit"=>new Point(41*16,6*16),
            "town-stairs-orbit"=>new Point(20*16+8,45*16+8),
            "town-landing-orbit"=>new Point(24*16+13,40*16+CliffBoundary.Lip),
            // Frame both cliff connections and the full uphill approach.
            "town-approach-orbit"=>new Point(323,656),
            "town-west-orbit"=>new Point(18*16+8,46*16+8),
            "town-east-orbit"=>new Point(2023,1294),
            // Aim at the exposed side of the bend, clear of the tree on Front.
            "town-bend-orbit"=>new Point(59*16+12,49*16+8),
            _=>null
        };
        bool orbit=focus.HasValue || view is "forest-orbit" or "forest-steps-orbit" or "town-river-orbit";
        bool lit=orbit || view=="walkway";
        string destination=view switch
        {
            "town-west-orbit" or "town-stairs-orbit" or "town-landing-orbit" or "town-approach-orbit" or "town-bend-orbit" or "town-east-orbit" or "town-west-height" or "town-river-height" or "town-river-orbit"=>"Town",
            "forest" or "forest-height" or "forest-orbit" or "forest-steps-orbit"=>"Forest",
            "backwoods" or "backwoods-height" or "backwoods-steps"=>"Backwoods",
            _=>"Farm"
        };
        int stop=-1;
        void SelectStair(bool previous)
        {
            stop=StairVisit.Next(stop,previous);
            var site=StairVisit.Stops[stop];
            destination=site.Map;
            place=site.Name;
            cliff=new Vector2(site.X,site.Y);
            orbit=lit=true;
        }
        if(view=="backwoods-steps-orbit")
        {
            stop=Array.FindIndex(StairVisit.Stops,s=>s.Map=="Backwoods")-1;
            SelectStair(false);
        }
        else if(view=="stair-review")SelectStair(false);
        live.LaunchBareMap=Terrain && !lit;
        bool loading=false,warping=false,opening=false;
        bool? previousPause=null;
        bool travelling=true;
        helper.Events.GameLoop.UpdateTicked+=Update;
        if(Terrain)
        {
            helper.Events.Input.ButtonPressed+=Step;
            helper.Events.GameLoop.ReturnedToTitle+=Leave;
        }

        void Leave(object? sender,ReturnedToTitleEventArgs e)
        {
            helper.Events.Input.ButtonPressed-=Step;
            helper.Events.GameLoop.ReturnedToTitle-=Leave;
            Finish();
        }

        // Reuse the normal warp, capture and lit orbit startup. Travel
        // stays disabled during strokes, note editing and scene changes.
        void Step(object? sender,ButtonPressedEventArgs e)
        {
            if(e.Button is not (SButton.PageDown or SButton.PageUp) || !loading || travelling ||
                !Context.IsWorldReady || review.Active || live.EditingNote || Game1.eventUp ||
                Game1.activeClickableMenu!=null || Game1.fadeToBlack || Game1.player.UsingTool ||
                Game1.keyboardDispatcher?.Subscriber?.Selected==true ||
                !Context.IsPlayerFree && !live.Orbiting || !live.CloseOrbitForReview())return;
            helper.Input.Suppress(e.Button);
            SelectStair(e.Button==SButton.PageUp);
            travelling=true;
            warping=opening=false;
            deadline=DateTime.UtcNow.AddSeconds(90);
            helper.Events.GameLoop.UpdateTicked+=Update;
        }

        void Finish()
        {
            live.LaunchBareMap=false;
            if(previousPause.HasValue)Game1.options.pauseWhenOutOfFocus=previousPause.Value;
            previousPause=null;
            travelling=false;
            helper.Events.GameLoop.UpdateTicked-=Update;
        }

        void Update(object? sender,UpdateTickedEventArgs tick)
        {
            try
            {
                if(DateTime.UtcNow>deadline)
                    throw new InvalidOperationException("The startup scene did not finish opening.");
                if(!loading)
                {
                    if(tick.Ticks<70 || Game1.activeClickableMenu is not TitleMenu)return;
                    loading=true;
                    SaveGame.Load(Slot);
                    Game1.exitActiveMenu();
                    return;
                }
                if(!Context.IsWorldReady)return;
                if(Play)
                {
                    if(!Context.IsPlayerFree)return;
                    if(Game1.whichFarm!=0)
                        throw new InvalidOperationException("Latest needs a Standard Farm save.");
                    if(Game1.currentLocation is not Farm)
                    {
                        if(!warping)
                        {
                            warping=true;
                            var entry=Game1.getFarm().GetMainFarmHouseEntry();
                            Game1.warpFarmer("Farm",entry.X,entry.Y,2);
                        }
                        return;
                    }
                    if(Environment.GetEnvironmentVariable("PBR_LAUNCH_NIGHT")=="1")
                    {
                        RenderSettings.Current=RenderSettings.Current.WithTime(22*60);
                        log.Log("Previewing 10 PM lighting. The farm clock stays live.",LogLevel.Info);
                    }
                    log.Log("Latest ready on the Standard Farm.",LogLevel.Info);
                    Finish();
                    return;
                }
                if(!previousPause.HasValue)
                {
                    previousPause=Game1.options.pauseWhenOutOfFocus;
                    Game1.options.pauseWhenOutOfFocus=false;
                }
                if(!Terrain)
                {
                    if(!review.Active)return;
                    log.Log("Object Review ready in the model review yard.",LogLevel.Info);
                    Finish();
                    return;
                }
                if(!warping)
                {
                    if(!Context.IsPlayerFree)return;
                    if(Game1.whichFarm!=0)
                        throw new InvalidOperationException("Terrain Review needs a Standard Farm save.");
                    warping=true;
                    Game1.warpFarmer(destination,(int)cliff.X,(int)cliff.Y,0);
                    return;
                }
                if(!opening)
                {
                    if(!Context.IsPlayerFree || Game1.currentLocation.Name!=destination || Game1.player.Tile!=cliff)
                        return;
                    if(!RenderSettings.Current.Geometry3D)
                    {
                        const string message="Terrain Review is in 2D. Enable 3D geometry in the 3D menu, then press H.";
                        log.Log(message,LogLevel.Info);
                        Game1.addHUDMessage(new HUDMessage(message,2));
                        Finish();
                        return;
                    }
                    if(lit)
                    {
                        if(!live.CanStartOrbit || live.FocusScene(out _) is not {Frame.TerrainReview:false} scene)return;
                        if(stop>=0)
                        {
                            var site=StairVisit.Stops[stop];
                            if(scene.Terrain?.Landscape is not { } land || site.Flight(land) is not { } run)
                                throw new InvalidOperationException($"No matching staircase for {place}.");
                            focus=new Point(run.X+run.Width/2,run.Top);
                            var area=scene.Frame.Area;
                            if((uint)(focus.Value.X-area.X)>=area.Width || (uint)(focus.Value.Y-area.Y)>=area.Height) return;
                        }
                        Orbit? openingView=stop>=0?new Orbit(35,43):view switch
                        {
                            "town-approach-orbit"=>new Orbit(165,68),
                            "town-landing-orbit"=>new Orbit(140,36),
                            _=>null
                        };
                        float zoom=stop>=0?1.65f:view=="town-landing-orbit"?3.5f:1.5f;
                        if(orbit && !live.OpenLaunchOrbit(focus,openingView,zoom))return;
                        if(stop>=0)Game1.addHUDMessage(new HUDMessage($"{stop+1}/{StairVisit.Stops.Length}  {place}",2));
                        log.Log($"Terrain Review ready at the {place} in lit{(orbit?" orbit":"")} view.",LogLevel.Info);
                        Finish();
                        return;
                    }
                    opening=live.OpenLaunchTerrain(view);
                }
                if(!opening || !live.LaunchTerrainReady)return;
                var mode=view is "backwoods" or "forest"?"terrain art":"Height Map";
                log.Log($"Terrain Review ready at the {place} in {mode} view.",LogLevel.Info);
                Finish();
            }
            catch(Exception error)
            {
                log.Log($"Could not open Stardew PBR review. {error.Message}",LogLevel.Error);
                if(Context.IsWorldReady)Game1.showRedMessage(error.Message);
                Finish();
            }
        }
    }
}
