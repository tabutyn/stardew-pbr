using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace StardewPBR;

internal sealed class Aperture
{
    readonly IMonitor log;
    readonly LiveLighting lighting;
    readonly RenderTargetBinding[] binding = new RenderTargetBinding[1];
    ApertureRenderer? renderer;
    FocusDistance distance;
    GameLocation? focusLocation;
    bool plane;
    internal bool Enabled=>RenderSettings.Current.ApertureCamera;

    internal Aperture(IModHelper helper, IMonitor log, LiveLighting lighting, RenderPanel panel)
    {
        this.lighting=lighting;
        lighting.LensWork=LensWork;
        this.log = log;
        var events = helper.Events;
        events.Display.RenderedWorld += Draw;
        events.GameLoop.ReturnedToTitle += (_, _) => Reset();
        events.Input.ButtonPressed += (_, e) =>
        {
            if (e.Button != SButton.F7 || lighting.EditingNote ||
                !MenuLighting.Active && (!Context.IsPlayerFree || !Available())) return;
            helper.Input.Suppress(e.Button);
            panel.ToggleAperture();
            if (!Enabled) Reset();
            if(Context.IsWorldReady)
                Game1.addHUDMessage(new HUDMessage(Enabled ? "Aperture on" : "Aperture off", 2));
        };
    }

    static bool Available() => LiveLighting.Available();

    Exception? failed;
    FocusView Focus(Scene scene,Cutout[] actors)
    {
        var area=scene.Frame.Area;
        var mouse=lighting.Aim;
        var view=FocusView.AtCursor(scene,actors,Game1.viewport.X-area.X*4,Game1.viewport.Y-area.Y*4,
            mouse.X,mouse.Y);
        var calibration=scene.Frame.Reconstruction;
        float origin=CameraFocus.SourceDepth(area.Y,0,calibration);
        return view with {Distance=Approach(view.Depth(calibration),origin,false)};
    }

    float Approach(float target,float origin,bool flat)
    {
        if(!ReferenceEquals(Game1.currentLocation,focusLocation) || plane!=flat)
        {
            focusLocation=Game1.currentLocation;
            plane=flat;
            distance=default;
        }
        // Keep the easing in map coordinates through recaptures and scrolling.
        return distance.Approach(target+origin,Game1.currentGameTime.TotalGameTime.TotalSeconds)-origin;
    }

    // Snapshot input here on the game thread. An aperture error must
    // disable only the lens and leave the lighting and controls intact.
    Action? LensWork(Scene scene,Cutout[] actors,ActorCoverage coverage)
    {
        if(!Enabled || failed!=null || renderer is not { } target)return null;
        try
        {
            var view=Focus(scene,actors);
            return ()=>{
                try { target.Prepare(scene,actors,view,coverage); }
                catch(Exception error){failed=error;}
            };
        }
        catch(Exception error){failed=error;return null;}
    }

    void Reset()
    {
        distance=default;
        focusLocation=null;
        ReleaseRenderer();
    }

    void ReleaseRenderer()
    {
        failed=null;
        renderer?.Dispose();
        renderer = null;
        binding[0] = default;
    }

    // After the live lighting passes, before the cursor and HUD. Rebinding
    // a discard target would erase the world, so require preserved contents.
    [EventPriority(EventPriority.Low)]
    void Draw(object? sender, RenderedWorldEventArgs e)
    {
        if (!lighting.Enabled || !Enabled)
        {
            if (renderer != null) Reset();
            return;
        }
        if (lighting.Inspecting || !Available()
            || Game1.game1.takingMapScreenshot || Game1.activeClickableMenu is PreviewMenu or OrbitMenu) return;
        try
        {
            if(failed!=null)throw new InvalidOperationException("Aperture preparation failed.",failed);
            bool flat=!RenderSettings.Current.Geometry3D;
            var actors=Array.Empty<Cutout>();
            var scene=flat?null:lighting.FocusScene(out actors);
            if (!flat && (scene==null || lighting.Strength<=0)) return;
            var batch = e.SpriteBatch;
            var device = batch.GraphicsDevice;
            if (device.RenderTargetCount != 1) return;
            device.GetRenderTargets(binding);
            if (binding[0].RenderTarget is not RenderTarget2D world
                || world.RenderTargetUsage != RenderTargetUsage.PreserveContents
                || world.Bounds != device.Viewport.Bounds) return;

            if (renderer == null || !renderer.Matches(world))
            {
                ReleaseRenderer();
                renderer = new ApertureRenderer(device, world.Width, world.Height);
            }
            batch.End();
            try
            {
                if(flat)
                {
                    var aim=lighting.ReadAim();
                    float origin=CameraFocus.SourceDepth(Game1.viewport.Y*.25f,0,Reconstruction.Game);
                    float target=CameraFocus.SourceDepth((Math.Clamp(aim.Y,0,world.Height-1)+.5f)*.25f,0,Reconstruction.Game);
                    renderer.ApplyPlane(world,Approach(target,origin,true));
                }
                else if(scene!=null)
                    renderer.Apply(world,scene,actors,Focus(scene,actors),strength:lighting.Strength,coverage:lighting.Coverage);
            }
            finally { batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp); }
        }
        catch (Exception ex)
        {
            RenderSettings.Current=RenderSettings.Current with {ApertureCamera=false};
            Reset();
            log.Log($"Aperture disabled. Press F7 to retry. {ex}", LogLevel.Error);
        }
    }
}
