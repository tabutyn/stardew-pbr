using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewPBR;

public sealed class ModEntry : Mod
{
    LiveLighting? live;
    Aperture? aperture;
    MenuLighting? menuLighting;
    public override void Entry(IModHelper helper)
    {
        helper.Events.GameLoop.GameLaunched+=(_,_)=>{
            // ProcessExit can run after SDL destroys its window. Release on
            // the presentation thread while the game context is still valid.
            GameRunner.instance.Exiting+=(_,_)=>GpuComposite.Stop();
            GpuComposite.Start(message=>Monitor.Log(message,LogLevel.Warn));
            if(GpuComposite.Device is { } gpu)Monitor.Log($"GPU shadows and compositing active on {gpu.Renderer}.",LogLevel.Info);
        };
        var revision=new DirectoryInfo(helper.DirectoryPath).Parent?.Parent?.Name;
        if(revision is {Length:40} && revision.All(Uri.IsHexDigit))
        {
            WorldNoteEditor.Build=revision;
            Monitor.Log($"Loaded Stardew PBR build {revision[..12]}.",LogLevel.Info);
        }
        try
        {
            var harmony=new Harmony(ModManifest.UniqueID);
            ShadowTextures.Warn=message=>Monitor.Log(message,LogLevel.Warn);
            Capture.Hook(harmony);
            LiveGrass.Hook(harmony,Monitor);
            ChestArt.Hook(harmony,Monitor);
            LiveResources.Hook(harmony,Monitor);
            LiveTrees.Log=Monitor;
            LiveCrops.Hook(harmony,Monitor);
            Capture.HookMotion(harmony,Monitor);
            SurfaceCursor.Hook(harmony);
        }
        catch(Exception e)
        {
            Monitor.Log($"Outdoor preview unavailable with this version of MonoGame. {e}",LogLevel.Error);
            return;
        }
        // Retire only the obsolete mod item, including stored copies.
        // No object registration or changes to vanilla lamps are needed.
        helper.Events.GameLoop.SaveLoaded+=(_,_)=>{
            if(Context.IsMultiplayer)return;
            Utility.ForEachItemContext((in StardewValley.Internal.ForEachItemContext context)=>{
                if(context.Item.QualifiedItemId=="(O)BallRoller.StardewPBR_HandLantern")context.RemoveItem();
                return true;
            });
        };
        var config=helper.ReadConfig<WorldNotesConfig>();
        var inputHarmony=new Harmony(ModManifest.UniqueID);
        if(Environment.GetEnvironmentVariable("PBR_LAUNCH_NOTES") is string notes &&
            Path.IsPathFullyQualified(notes))config.NotesFile=notes;
        if(Environment.GetEnvironmentVariable("PBR_LAUNCH_TERRAIN_EDITS") is string terrainEdits &&
            Path.IsPathFullyQualified(terrainEdits))config.TerrainEditsDirectory=terrainEdits;
        var startup=LatestStartup.Read(Monitor);
        var panel=new DeveloperPanel(helper,Monitor,config);
        live=new LiveLighting(helper,Monitor,config);
        try{ReviewWeather.Hook(inputHarmony,live);}
        catch(Exception error){Monitor.Log($"Review weather override unavailable. {error}",LogLevel.Warn);}
        try{LightingClock.Hook(inputHarmony,live);}
        catch(Exception error){Monitor.Log($"Lighting preview clock unavailable. {error}",LogLevel.Warn);}
        helper.ConsoleCommands.Add("pbr_air","pbr_air [off|soft|strong|only|shafts] [all|sun|cursor|fixtures]",(_,args)=>
        {
            if(GpuComposite.Device is not { } gpu)
            {
                Monitor.Log("GPU compositing is unavailable.",LogLevel.Info);
                return;
            }
            if(args.Length>0)
            {
                var source=gpu.AirScope;
                if(args.Length>2 || !Enum.TryParse<AirMode>(args[0],true,out var selected) ||
                    !Enum.IsDefined(typeof(AirMode),selected) || args.Length==2 &&
                    (!Enum.TryParse(args[1],true,out source) || !Enum.IsDefined(typeof(AirSource),source)))
                {
                    Monitor.Log("pbr_air [off|soft|strong|only|shafts] [all|sun|cursor|fixtures]",LogLevel.Info);
                    return;
                }
                gpu.AirScope=source;
                gpu.SetAir(selected);
            }
            Monitor.Log($"Light in air · {gpu.AirLabel} · {gpu.AirScope}",LogLevel.Info);
        });
        const string probeHelp="pbr_probes [status|direct|send|bounce|combined]";
        helper.ConsoleCommands.Add("pbr_probes",probeHelp,(_,args)=>
        {
            if(GpuComposite.Device is not { } gpu)
            {
                Monitor.Log("GPU compositing is unavailable.",LogLevel.Info);
                return;
            }
            switch(args.FirstOrDefault()?.ToLowerInvariant())
            {
                case "direct":gpu.Inspect=LightInspection.Direct;break;
                case "send":gpu.Inspect=LightInspection.Send;break;
                case "bounce":gpu.Inspect=LightInspection.Bounce;break;
                case "combined":gpu.Inspect=LightInspection.Combined;break;
                case "status":case null:break;
                default:Monitor.Log(probeHelp,LogLevel.Info);return;
            }
            gpu.RepaintLighting();
            Monitor.Log($"{gpu.Renderer} · Cascades / {gpu.Inspect} · {gpu.SubmittedLights} lights submitted, "+
                $"{gpu.CapturedLights} in capture · {gpu.FixtureUpdates} static updates · {gpu.MovingLights} moving shadow lights, {gpu.MovingSamples} samples {gpu.CasterPositions} · "+
                $"{gpu.QueuedProbes} waiting patches, oldest {gpu.OldestProbe} draws · {gpu.ProbeSubmitMs:F2} ms CPU submission · "+
                $"{(gpu.FixtureBytes+gpu.ProbeBytes)/1048576f:F1} MiB light textures",LogLevel.Info);
        });
        helper.ConsoleCommands.Add("pbr_terrain_inventory","List terrain sprites. Use joints [frame] for rock contacts or gaps for unsupported ground steps in view.",(_,args)=>
        {
            if(live.ReviewScene?.Terrain?.Landscape is not { } world)
            {
                Monitor.Log("Open an outdoor map with recognized cliff courses and PBR active.",LogLevel.Info);
                return;
            }
            Monitor.Log($"{world.RegionCount} terrain regions · {world.Flights.Length} stairways · {world.UnmetGrades} unresolved terrain grades",LogLevel.Info);
            Monitor.Log($"{world.SplitTiles} layered tiles, {world.Connections} fitted ends, {world.HiddenSteps} steps behind foreground, {world.Conflicts.Length} initial sprite joins including intentional cuts. Use gaps for final terrain.",LogLevel.Info);
            if(args.Length>0 && args[0]=="gaps")
            {
                var gaps=live.ReviewScene.Terrain.DrySteps().ToArray();
                Monitor.Log($"{gaps.Length} dry ground steps after terrain fitting, including authored changes in this window.",LogLevel.Info);
                foreach(var gap in gaps)
                    Monitor.Log($"({gap.X},{gap.Y}) {(gap.South?"south":"east")} · {gap.Step:0.###}",LogLevel.Warn);
                return;
            }
            if(args.Length>0 && args[0]=="joints")
            {
                int? frame=args.Length>1 && int.TryParse(args[1],out int id)?id:null;
                foreach(var joint in world.Conflicts)
                {
                    int x=joint.X,y=joint.Y;
                    var a=world.At(x,y);
                    var b=world.At(x+(joint.South?0:1),y+(joint.South?1:0));
                    if(frame!=null && a.Asset!.Key.Id!=frame && b.Asset!.Key.Id!=frame)continue;
                    Monitor.Log($"({x},{y}) {(joint.South?"south":"east")} {a.Asset!.Key} at {a.Z} to {b.Asset!.Key} at {b.Z} · step {joint.Gap:0.###} · covered 0x{joint.Covered:x4}",LogLevel.Info);
                }
                return;
            }
            foreach(var row in world.Inventory)
            {
                var stamp=row.Sprite;
                Monitor.Log($"{stamp.Family} #{stamp.Id} {stamp.Layer} {stamp.Role} · {row.Function} × {row.Count}",
                    row.Function=="unassigned"?LogLevel.Warn:LogLevel.Info);
            }
        });
        var review=new ReviewYard(helper,Monitor,live,live.Notes,config);
        live.ReviewNote=review.CreateOrbitNote;
        live.ReviewNotePosition=review.NotePosition;
        live.ReviewApprove=review.Approve;
        live.ReviewEditing=()=>review.Editing;
        OrbitToolInput.Hook(inputHarmony,Monitor);
        TerrainEditorInput.Hook(inputHarmony,live);
        aperture = new Aperture(helper,Monitor,live);
        new ViewBrightness(Monitor).Bind(helper,live);
        menuLighting = new MenuLighting(helper,Monitor,new Harmony(ModManifest.UniqueID),live,aperture,panel);
        startup?.Open(helper,Monitor);
        helper.Events.Display.RenderedWorld += review.ObserveWorld;
        helper.Events.Display.RenderedWorld += live.DrawCursor;
        helper.Events.Display.RenderedHud += live.DrawHudCursor;
        helper.Events.Display.Rendered += live.DrawOverlayCursor;
        panel.Bind(live,review);
        (OrbitDrag Press,Point Hit,GameLocation Location,bool Dragged,Point? Release)? grab=null;
        helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(DeveloperPanel.Consumed==e.Button || live.Orbiting || review.Editing || !Context.IsPlayerFree)return;
            if(e.Button==SButton.MouseLeft && live.CanStartOrbit && OrbitToolInput.CanReplay)
            {
                var (x,y)=LiveLighting.OrbitPointer(e.Cursor);
                if(Game1.onScreenMenus.OfType<Toolbar>().Any(toolbar=>toolbar.isWithinBounds(x,y)))return;
                helper.Input.Suppress(e.Button);
                grab=(new(default,x,y),(e.Cursor.AbsolutePixels/4f).ToPoint(),Game1.currentLocation,false,null);
                return;
            }
        };
        helper.Events.GameLoop.UpdateTicked+=(_,_)=>{
            if(live.Orbiting || review.Editing || !Context.IsPlayerFree)
            {
                grab=null;
                return;
            }
            var cursor=helper.Input.GetCursorPosition();
            var (x,y)=LiveLighting.OrbitPointer(cursor);
            if(grab is not { } g)return;
            if(g.Location!=Game1.currentLocation || !Game1.game1.IsActive)
            {
                grab=null;
                return;
            }
            // SMAPI reports a release as soon as suppression hides the
            // gameplay click. Track the physical button for the gesture.
            bool moved=g.Press.Moved(x,y);
            if(g.Release==null && Mouse.GetState().LeftButton!=ButtonState.Pressed)
            {
                g.Release=new Point(x,y);
                if(!g.Dragged && !moved)
                {
                    // The last cursor sample can arrive on the update
                    // after the button comes up. Resolve the click then.
                    grab=g;
                    return;
                }
            }
            if(g.Release is Point end && (g.Dragged || g.Press.Moved(end.X,end.Y)))
            {
                x=end.X;y=end.Y;
            }
            else if(g.Release.HasValue && moved)g.Release=new Point(x,y);
            g.Dragged|=g.Press.Moved(x,y);
            if(g.Dragged)
                grab=live.BeginOrbit(g.Press,g.Hit,x,y,dragging:!g.Release.HasValue)?null:g;
            else if(g.Release.HasValue)
            {
                grab=null;
                OrbitToolInput.Click(cursor.AbsolutePixels.ToPoint());
            }
        };
    }
}
