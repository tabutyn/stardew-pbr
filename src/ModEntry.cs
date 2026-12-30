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
            Monitor.Log($"Loaded Stardew PBR build {revision[..12]}.",LogLevel.Info);
        try
        {
            var harmony=new Harmony(ModManifest.UniqueID);
            ShadowTextures.Warn=message=>Monitor.Log(message,LogLevel.Warn);
            Capture.Hook(harmony);
            LiveGrass.Hook(harmony,Monitor);
            ChestArt.Hook(harmony,Monitor);
            LiveResources.Hook(harmony,Monitor);
            LiveSaplings.Log=Monitor;
            LiveCrops.Hook(harmony,Monitor);
            SurfaceCursor.Hook(harmony);
        }
        catch(Exception e)
        {
            Monitor.Log($"Outdoor preview unavailable with this version of MonoGame. {e}",LogLevel.Error);
            return;
        }
        var config=helper.ReadConfig<WorldNotesConfig>();
        var inputHarmony=new Harmony(ModManifest.UniqueID);
        var panel=new RenderPanel(helper,Monitor,config.UnderwaterFish,inputHarmony);
        if(Environment.GetEnvironmentVariable("PBR_LAUNCH_NOTES") is string notes &&
            Path.IsPathFullyQualified(notes))config.NotesFile=notes;
        if(Environment.GetEnvironmentVariable("PBR_LAUNCH_TERRAIN_EDITS") is string terrainEdits &&
            Path.IsPathFullyQualified(terrainEdits))config.TerrainEditsDirectory=terrainEdits;
        var startup=ReviewStartup.Read(Monitor);
        if(startup!=null)
        {
            config.StandardFarmTerrainReview=startup.Terrain;
            config.ReviewYardStartQueue=startup.Objects;
            config.ReviewYardStartSection=null;
        }
        live=new LiveLighting(helper,Monitor,config);
        try{ReviewWeather.Hook(inputHarmony,live);}
        catch(Exception error){Monitor.Log($"Review weather override unavailable. {error}",LogLevel.Warn);}
        try{LightingClock.Hook(inputHarmony,live);}
        catch(Exception error){Monitor.Log($"Lighting preview clock unavailable. {error}",LogLevel.Warn);}
        helper.ConsoleCommands.Add("pbr_air","pbr_air [off|soft|strong|only] [all|sun|cursor|fixtures]",(_,args)=>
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
                    Monitor.Log("pbr_air [off|soft|strong|only] [all|sun|cursor|fixtures]",LogLevel.Info);
                    return;
                }
                gpu.AirScope=source;
                gpu.SetAir(selected);
            }
            Monitor.Log($"Light in air · {gpu.AirLabel} · {gpu.AirScope}",LogLevel.Info);
        });
        helper.ConsoleCommands.Add("pbr_probe_atlas",LiveLighting.AtlasHelp,
            (_,args)=>Monitor.Log(live.RequestAtlas(args),LogLevel.Info));
        const string probeHelp="pbr_probes [status|direct|send|bounce|combined|exact|single|twogrid|projected|volume|cascades]";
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
                case "exact":gpu.Grids=ProbeMode.Exact;break;
                case "single":gpu.Grids=ProbeMode.Single;break;
                case "twogrid":gpu.Grids=ProbeMode.TwoGrid;break;
                case "projected":gpu.Grids=ProbeMode.Cascades;break;
                case "cascades":case "volume":gpu.Grids=ProbeMode.Volume;break;
                case "status":case null:break;
                default:Monitor.Log(probeHelp,LogLevel.Info);return;
            }
            gpu.RepaintLighting();
            Monitor.Log($"{gpu.Renderer} · {gpu.Grids} {gpu.VolumeStatus} / {gpu.Inspect} · {gpu.SubmittedLights} lights submitted, "+
                $"{gpu.CapturedLights} in capture · {gpu.FixtureUpdates} static updates · {gpu.MovingLights} moving shadow lights {gpu.CasterPositions} · "+
                $"{gpu.QueuedProbes} waiting patches, oldest {gpu.OldestProbe} draws · {gpu.ProbeSubmitMs:F2} ms CPU submission · "+
                $"{(gpu.FixtureBytes+gpu.ProbeBytes)/1048576f:F1} MiB light textures",LogLevel.Info);
        });
        helper.ConsoleCommands.Add("pbr_terrain_inventory","List the current map’s terrain sprites. Use joints [frame] to inspect exposed steps.",(_,args)=>
        {
            if(live.ReviewScene?.Terrain?.Landscape is not { } world)
            {
                Monitor.Log("Open the Standard Farm, Backwoods, Town or Forest with PBR active to inspect the terrain inventory.",LogLevel.Info);
                return;
            }
            Monitor.Log($"{world.RegionCount} terrain regions · {world.Flights.Length} stairways · {world.UnmetGrades} unresolved terrain grades",LogLevel.Info);
            Monitor.Log($"{world.SplitTiles} layered tiles, {world.Connections} fitted ends, {world.HiddenSteps} steps behind foreground, {world.Conflicts.Length} exposed steps including intentional cuts.",LogLevel.Info);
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
        live.ReviewNote=review.CreateNote;
        live.ReviewNotePosition=review.NotePosition;
        live.ReviewApprove=review.Approve;
        live.ReviewEditing=()=>review.Editing;
        OrbitToolInput.Hook(inputHarmony,Monitor);
        TerrainReviewInput.Hook(inputHarmony,live);
        aperture = new Aperture(helper,Monitor,live,panel);
        menuLighting = new MenuLighting(helper,Monitor,new Harmony(ModManifest.UniqueID),live,aperture);
        startup?.Open(helper,Monitor,live,review);
        helper.Events.Display.RenderedWorld += live.DrawCursor;
        helper.Events.Display.Rendered += live.DrawIndoorCursor;
        (OrbitDrag Press,Point Hit,GameLocation Location,bool Dragged,Point? Release)? grab=null;
        helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(live.Orbiting || review.Editing || review.DraggingGain || !Context.IsPlayerFree)return;
            if(e.Button==SButton.MouseLeft && live.CanStartOrbit && OrbitToolInput.CanReplay)
            {
                var (x,y)=LiveLighting.OrbitPointer(e.Cursor);
                if(Game1.onScreenMenus.OfType<Toolbar>().Any(toolbar=>toolbar.isWithinBounds(x,y)))return;
                helper.Input.Suppress(e.Button);
                grab=(new(default,x,y),(e.Cursor.AbsolutePixels/4f).ToPoint(),Game1.currentLocation,false,null);
                return;
            }
            if(e.Button!=SButton.F9 || !RenderSettings.Current.Geometry3D || !Context.IsPlayerFree || !LiveLighting.WorldCamera())return;
            if(Game1.currentLocation?.IsOutdoors!=true || Context.IsMultiplayer || Context.IsSplitScreen)
            {
                Game1.showRedMessage("Open the lighting preview outdoors in single-player.");
                return;
            }
            helper.Input.Suppress(e.Button);
            Open();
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
        helper.Events.Display.MenuChanged+=(_,e)=>{
            if(e.OldMenu is PreviewMenu previous)previous.Dispose();
            if(e.OldMenu is OrbitMenu orbit)orbit.Dispose();
        };
    }

    internal void Open()
    {
        try
        {
            var location=Game1.currentLocation;
            var frame=Capture.Take(location,false,m=>Monitor.Log(m,LogLevel.Warn),live?.ElevationFor(location));
            Monitor.Log($"Captured {frame.Width} x {frame.Height} map with {frame.Torches.Length} torches.",LogLevel.Trace);
            Game1.activeClickableMenu=new PreviewMenu(frame,Monitor,live);
        }
        catch(Exception e)
        {
            Monitor.Log($"Could not capture this location. {e}",LogLevel.Error);
            Game1.showRedMessage("Outdoor preview unavailable. See the SMAPI log.");
        }
    }
}

internal sealed class PreviewMenu : IClickableMenu, IDisposable
{
    WaterView waterMode;
    readonly record struct Request(int X,int Y,Layer Layer,Options Options,Orbit View,WaterView Water);
    readonly int w,h;
    Sky sky;
    float seconds;
    readonly LiveLighting? live;
    Texture2D screen;
    readonly PreviewFade comparison=new();
    readonly IMonitor log;
    readonly uint[] buffer;
    readonly Task<Lighting> renderer;
    Task? render;
    Request? submitted,displayed;
    Options options=Options.Default;
    Layer layer;
    Orbit orbit;
    System.Numerics.Vector3 focus;
    float zoom=1;
    Vector2 center;
    Point lamp,last;
    bool pinned,drag,disposed,shiftPan;
    static bool CanRotate(Layer value,bool rotated)=>value is Layer.Geometry or Layer.SurfaceNormals ||
        rotated && value is (Layer.Lit or Layer.Original or Layer.Metalness or Layer.Roughness or Layer.Occlusion);
    bool Reviewing=>CanRotate(layer,orbit.Active);
    OrbitDrag? press;
    bool rotating;
    Point pressedPixel;
    Survey? visibleCamera,renderCamera;
    GpuFrame? snapshot;
    float[]? spareDepth;
    float beforeOrbitZoom;
    bool resolveFocus;

    internal PreviewMenu(Frame frame,IMonitor monitor,LiveLighting? live)
    {
        this.live=live;
        log=monitor;
        sky=LocalSky.Read(Game1.currentLocation);
        seconds=(float)Game1.currentGameTime.TotalGameTime.TotalSeconds;
        w=frame.Width; h=frame.Height;
        center=new(w/2,h/2);
        lamp=new(w/2,h/2);
        last=MousePoint();
        screen=new Texture2D(Game1.graphics.GraphicsDevice,w,h);
        buffer=new uint[w*h];
        renderer=Task.Run(()=>new Lighting(new Scene(frame)));
    }

    static Point MousePoint()=>new(Game1.getMouseX(),Game1.getMouseY());
    static bool Panning()=>Mouse.GetState().RightButton==ButtonState.Pressed;
    static int Width=>Game1.uiViewport.Width;
    static int Height=>Game1.uiViewport.Height;
    float Scale=>Math.Min((Width-16f)/w,(Height-92f)/h)*zoom;
    Vector2 Mid=>new(Width/2f,(Height-24)/2f);
    Vector2 World(Point mouse)=>center+(mouse.ToVector2()-Mid)/Scale;
    void Clamp()
    {
        var extent=new Vector2(w,h);
        var half=Vector2.Min(extent,new Vector2(Width-16,Height-92)/Scale)/2;
        if(visibleCamera!=null)
        {
            // Allow margins while rotating near a corner of the farm.
            center=Vector2.Clamp(center,-half*.8f,extent+half*.8f);
            return;
        }
        center=Vector2.Clamp(center,half,extent-half);
    }
    public override void receiveScrollWheelAction(int direction)
    {
        var p=MousePoint(); var anchor=World(p);
        zoom=Math.Clamp(zoom*MathF.Pow(1.3f,Math.Sign(direction)),1,32);
        center+=anchor-World(p);
        Clamp();
    }
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        if(press!=null || drag || y<31 || y>=Height-58)return;
        var keys=Keyboard.GetState();
        if(keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift))
        {
            shiftPan=true;
            drag=true;
            last=new(x,y);
            return;
        }
        var p=World(new(x,y));
        if(!orbit.Active && (p.X<0||p.Y<0||p.X>=w||p.Y>=h))return;
        if(!Reviewing){lamp=p.ToPoint();pinned=!pinned;return;}
        press=new(orbit.Active?orbit:new Orbit(0,renderer.IsCompletedSuccessfully
            ?renderer.Result.Scene.Frame.Reconstruction.Pitch:Reconstruction.Game.Pitch),x,y);
        pressedPixel=new((int)MathF.Floor(p.X),(int)MathF.Floor(p.Y));
        rotating=false;
    }

    void ContinueDrag(int x,int y)
    {
        if(press is not OrbitDrag start || !Reviewing)return;
        if(!rotating)
        {
            if(!start.Moved(x,y))return;
            rotating=true;
            if(visibleCamera!=null)
                focus=visibleCamera.SurfaceAt(pressedPixel.X,pressedPixel.Y)??focus;
            else
            {
                lamp=pressedPixel;
                resolveFocus=true;
            }
        }
        orbit=start.At(x,y);
    }

    public override void leftClickHeld(int x,int y)=>ContinueDrag(x,y);
    public override void releaseLeftClick(int x,int y)
    {
        if(shiftPan){shiftPan=false;drag=false;return;}
        if(press==null)return;
        ContinueDrag(x,y);
        if(!rotating && !orbit.Active){lamp=pressedPixel;pinned=!pinned;}
        press=null;
        rotating=false;
    }
    public override void receiveKeyPress(Keys key)
    {
        if(key is Keys.Escape or Keys.F9) { exitThisMenu(false); return; }
        if(key is >=Keys.D0 and <=Keys.D9 or Keys.Q or Keys.C or Keys.P or Keys.R or Keys.Home or Keys.Left or Keys.Right or Keys.Up or Keys.Down)
        {
            press=null;rotating=false;
        }
        if(key==Keys.U && orbit.Active)waterMode=OrbitMenu.NextWater(waterMode);
        if(key is Keys.Q or Keys.C)
        {
            var channel=InspectorLayers.Channel(layer);
            layer=InspectorLayers.Select(key==Keys.Q?ReviewLayers.ToggleGraphics(channel):ReviewLayers.NextWorldChannel(channel));
        }
        if(key is >=Keys.D1 and <=Keys.D8)layer=(Layer)(key-Keys.D1);
        if(key==Keys.P)layer=layer==Layer.Compare?Layer.Original:Layer.Compare;
        if(key==Keys.D9)layer=Layer.Geometry;
        if(key==Keys.D0)layer=Layer.SurfaceNormals;
        if(Reviewing &&
            key is Keys.Left or Keys.Right or Keys.Up or Keys.Down && renderer.IsCompletedSuccessfully)
        {
            if(!orbit.Active)
            {
                focus=renderer.Result.Scene.Pick(lamp.X,lamp.Y).Point;
                orbit=new(0,renderer.Result.Scene.Frame.Reconstruction.Pitch);
            }
            else if(visibleCamera!=null && zoom>1)
                focus=visibleCamera.SurfaceAt((int)center.X,(int)center.Y)??focus;
            orbit=orbit.Rotate(key==Keys.Left?-15:key==Keys.Right?15:0,key==Keys.Down?-10:key==Keys.Up?10:0);
        }
        if(orbit.Active && (key==Keys.R || !Reviewing))
        {
            orbit=default;
            resolveFocus=false;
        }
        if(key==Keys.Home){zoom=1;center=new(w*.5f,h*.5f);Clamp();}
        if(key==Keys.T)options=options with {Torches=!options.Torches};
        if(key==Keys.N)options=options with {Normals=!options.Normals};
        if(key==Keys.S)options=options with {Shadows=!options.Shadows};
        if(key==Keys.B)options=options with {Bounce=!options.Bounce};
        if(key==Keys.OemPlus)receiveScrollWheelAction(1);
        if(key==Keys.OemMinus)receiveScrollWheelAction(-1);
    }

    public override void update(GameTime time)
    {
        if(disposed)return;
        var p=MousePoint();
        if(press!=null)
        {
            if(!Game1.game1.IsActive){press=null;rotating=false;}
            else if(Mouse.GetState().LeftButton==ButtonState.Pressed)ContinueDrag(p.X,p.Y);
            else releaseLeftClick(p.X,p.Y);
        }
        if(!Game1.game1.IsActive || Mouse.GetState().LeftButton!=ButtonState.Pressed)shiftPan=false;
        bool pan=press==null && (Panning() || shiftPan);
        if(pan&&drag){center+=(last.ToVector2()-p.ToVector2())/Scale;Clamp();}
        if(!orbit.Active&&!pinned&&!pan&&press==null && visibleCamera==null)
        {
            var a=World(p);
            if(a.X>=0&&a.Y>=0&&a.X<w&&a.Y<h)lamp=a.ToPoint();
        }
        last=p;drag=pan;
        // Only one in-flight request. The next one always picks up the
        // latest cursor position, even if several input ticks passed.
        if(!renderer.IsCompleted || render is {IsCompleted:false})return;
        if((renderer.Exception??render?.Exception) is Exception error)
        {
            log.Log($"Preview rendering failed. {error}",LogLevel.Error);
            exitThisMenu(false);
            return;
        }
        if(render!=null)
        {
            // Present the image and its depth together. Reproject the grabbed
            // point even when a newer mouse event arrived during rendering.
            if(submitted is Request done && done.View!=displayed?.View &&
                (visibleCamera!=null || renderCamera!=null))
            {
                Vector2 Project(Survey? camera)
                {
                    if(camera==null)return new(focus.X,focus.Y-focus.Z);
                    var v=camera.Project(focus);
                    return new(v.X,v.Y);
                }
                var anchor=(Project(visibleCamera)-center)*Scale;
                if(visibleCamera==null && renderCamera!=null)
                {
                    beforeOrbitZoom=zoom;
                    zoom=Math.Min(32,zoom/renderCamera.Scale);
                }
                else if(renderCamera==null)zoom=beforeOrbitZoom;
                center=Project(renderCamera)-anchor/Scale;
            }
            if(visibleCamera!=null)spareDepth=visibleCamera.Depth;
            visibleCamera=renderCamera;
            renderCamera=null;
            Clamp();
            if(displayed is Request prior && submitted is Request arrived)
                comparison.Present(ref screen,InspectorLayers.Channel(prior.Layer),InspectorLayers.Channel(arrived.Layer),
                    prior.View==arrived.View && prior.Layer is (Layer.Original or Layer.Lit) &&
                    arrived.Layer is (Layer.Original or Layer.Lit));
            if(!GameComposite.Draw(log,visibleCamera?.Deferred??snapshot,screen))
            {
                if(snapshot!=null)renderer.Result.Render(buffer,submitted!.Value.X,submitted.Value.Y,Layer.Lit,submitted.Value.Options,sky,seconds);
                screen.SetData(buffer);
            }
            snapshot=null;
            displayed=submitted;
            render=null;
        }
        if(resolveFocus)
        {
            focus=renderer.Result.Scene.Pick(lamp.X,lamp.Y).Point;
            resolveFocus=false;
        }
        var next=new Request(lamp.X,lamp.Y,layer,options,orbit,waterMode);
        var scene=renderer.Result.Scene;
        float now=(float)time.TotalGameTime.TotalSeconds;
        bool swimming=layer is (Layer.Lit or Layer.SurfaceNormals or Layer.Normals or Layer.Metalness or Layer.Roughness) &&
            scene.Water is {Fish.Length:>0} && now-seconds>=.08f;
        bool flowing=scene.Frame.World.Fall is { } fall && waterMode!=WaterView.Hidden &&
            fall.Phase(now)!=fall.Phase(seconds);
        bool relight=layer==Layer.Lit && sky.PreviewMinutes!=LocalSky.PreviewTime;
        if(next==submitted && !swimming && !flowing && !relight)return;
        if(relight)sky=LocalSky.Read(Game1.currentLocation);
        seconds=now;
        live?.UpdateFish(scene,seconds);
        if(!swimming && !flowing && layer is (Layer.Geometry or Layer.SurfaceNormals or Layer.Original or Layer.Compare) &&
            displayed is Request old &&
            old.Layer==layer && old.View==orbit && old.Water==waterMode && (!orbit.Active || old.Options==options))
        {
            // The inspection texture is independent of the pointer.
            displayed=submitted=next;
            return;
        }
        submitted=next;
        var engine=renderer.Result;
        if(orbit.Active)
        {
            var map=engine.Scene;
            var camera=new Survey(w,h,orbit,layer==Layer.SurfaceNormals,buffer,spareDepth,mesh:Survey.Prepare(map),
                calibration:map.Frame.Reconstruction,channel:InspectorLayers.Channel(layer)){WaterMode=next.Water,
                AnimationTime=now,Rings=next.Water==WaterView.Hidden?default:default(CursorRipples.Field).WithImpact(map,now)};
            spareDepth=null;
            renderCamera=camera;
            render=Task.Run(()=>
            {
                var source=map.Pick(next.X,next.Y).Light;
                camera.Draw(map,null,new OrbitLight(map,sky,source,null,next.Options));
            });
        }
        else if(GpuComposite.Active && next.Layer is Layer.Lit or Layer.Occlusion)
            render=Task.Run(()=>{snapshot=engine.Snapshot(next.X,next.Y,sky,seconds,next.Options,InspectorLayers.Channel(next.Layer));});
        else render=Task.Run(()=>engine.Render(buffer,next.X,next.Y,next.Layer,next.Options,sky,seconds));
    }
    static void Label(SpriteBatch b,string text,int y,Color color)
    {
        var font=Game1.smallFont;
        float width=font.MeasureString(text).X;
        float scale=Math.Min(1,(Width-20)/width);
        b.DrawString(font,text,new Vector2((Width-width*scale)/2,y),color,0,Vector2.Zero,scale,SpriteEffects.None,1);
    }
    public override void draw(SpriteBatch b)
    {
        if(disposed)return;
        Color bg=new(15,20,32);
        void Bar(int start,int height)=>b.Draw(Game1.staminaRect,new Rectangle(0,start,Width,height),bg);
        Bar(0,Height);
        if(displayed is Request image)
        {
            Clamp();
            var pos=Mid-center*Scale;
            comparison.Draw(b,screen,pos,new Vector2(Scale));
            if(!image.View.Active && image.Layer is Layer.Lit or Layer.Geometry or Layer.SurfaceNormals)
            {
                SurfaceCursor.Draw(b,renderer.Result.Scene,image.X,image.Y,pos,Scale);
            }
        }
        Bar(0,31);Bar(Height-58,58);
        string state=displayed is Request view && view.View.Active?
            $"Yaw {view.View.Yaw:0.#}°   Elevation {view.View.Elevation:0.#}°":pinned?"Pinned":"Follow mouse";
        string mode=displayed==null?"Building surface maps...":$"{displayed.Value.Layer}   {zoom:0.0}x   {state}";
        Label(b,$"Stardew PBR    /    {mode}    /    Q Original/RGB    C Channel    1-8 Layers    9 Geometry    0 Normal    P Compare    Esc Close",3,Color.Wheat);
        bool reviewing=displayed is Request shown && CanRotate(shown.Layer,shown.View.Active);
        Label(b,reviewing?"Left drag Rotate / tilt     Right drag Pan     Wheel Zoom     R Game view     Home Fit":
            "Wheel Zoom     Right drag Pan     Click Pin / release     Home Fit",Height-56,Color.White);
        static string State(bool on)=>on?"on":"off";
        if(displayed?.Layer==Layer.Compare)
            Label(b,"Art fit    /    Cyan edges    Gold missing    Pink excess    P Original",Height-30,Color.Wheat);
        else if(displayed is Request rotated && rotated.View.Active)
            Label(b,rotated.Layer switch
            {
                Layer.Geometry=>"3D proxies   /   Upright silhouettes and solid footprints",
                Layer.SurfaceNormals=>"World normals   /   Red X     Green -Y     Blue Z",
                _=>ReviewLayers.Label(InspectorLayers.Channel(rotated.Layer))
            },Height-30,Color.Wheat);
        else if(displayed is Request r && r.Layer is Layer.Geometry or Layer.SurfaceNormals)
        {
            var hit=renderer.Result.Scene.Pick(r.X,r.Y);
            var calibration=renderer.Result.Scene.Frame.Reconstruction;
            var n=calibration.Normal(hit.Normal);
            float height=calibration.Physical(hit.Point).Z;
            var art=renderer.Result.Scene.Frame.Sprites[hit.Owner];
            var model=art.Design==Design.None?hit.Form.ToString():art.Design.ToString();
            Label(b,$"{renderer.Result.Scene.Frame.Sprites[hit.Owner].Kind}   /   {model}    Height {height:0.0} px    Normal ({n.X:0.00}, {n.Y:0.00}, {n.Z:0.00})    Gold mark = light",Height-30,Color.Wheat);
        }
        else Label(b,$"T Torches {State(options.Torches)}     N Normals {State(options.Normals)}     S Shadows {State(options.Shadows)}     B Bounce {State(options.Bounce)}",Height-30,Color.Wheat);
        var mouse=World(MousePoint());
        if((!reviewing && displayed?.Layer!=Layer.Lit) || pinned || drag || orbit.Active ||
            mouse.X<0 || mouse.X>=w || mouse.Y<0 || mouse.Y>=h)
            drawMouse(b);
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        comparison.Dispose();
        screen.Dispose();
    }
}
