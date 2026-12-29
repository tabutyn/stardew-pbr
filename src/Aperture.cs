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
    bool enabled = true;
    internal bool Enabled=>enabled && RenderSettings.Current is {CameraCount:>1,ApertureRadius:>0};

    internal Aperture(IModHelper helper, IMonitor log, LiveLighting lighting)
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
            enabled = !enabled;
            if (!enabled) ReleaseRenderer();
            if(Context.IsWorldReady)
                Game1.addHUDMessage(new HUDMessage(enabled ? "Aperture on" : "Aperture off", 2));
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
        if(!ReferenceEquals(Game1.currentLocation,focusLocation))
        {
            focusLocation=Game1.currentLocation;
            distance=default;
        }
        // Hold the target in map coordinates so a recapture at another
        // viewport origin doesn't look like a sudden change in distance.
        var calibration=scene.Frame.Reconstruction;
        float origin=CameraFocus.SourceDepth(area.Y,0,calibration);
        float focus=distance.Approach(view.Depth(calibration)+origin,Game1.currentGameTime.TotalGameTime.TotalSeconds);
        return view with {Distance=focus-origin};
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
        if (!lighting.Enabled)
        {
            if (renderer != null) ReleaseRenderer();
            return;
        }
        if (!Enabled || lighting.Inspecting || !Available()
            || Game1.game1.takingMapScreenshot || Game1.activeClickableMenu is PreviewMenu or OrbitMenu) return;
        try
        {
            if(failed!=null)throw new InvalidOperationException("Aperture preparation failed.",failed);
            var scene = lighting.FocusScene(out var actors);
            if (scene == null || lighting.Strength<=0) return;
            var batch = e.SpriteBatch;
            var device = batch.GraphicsDevice;
            if (device.RenderTargetCount != 1) return;
            device.GetRenderTargets(binding);
            if (binding[0].RenderTarget is not RenderTarget2D world
                || world.RenderTargetUsage != RenderTargetUsage.PreserveContents
                || world.Bounds != device.Viewport.Bounds) return;

            var view=Focus(scene,actors);
            if (renderer == null || !renderer.Matches(world))
            {
                ReleaseRenderer();
                renderer = new ApertureRenderer(device, world.Width, world.Height);
            }
            batch.End();
            try { renderer.Apply(world, scene, actors, view, strength: lighting.Strength, coverage: lighting.Coverage); }
            finally { batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp); }
        }
        catch (Exception ex)
        {
            enabled = false;
            Reset();
            log.Log($"Aperture disabled. Press F7 to retry. {ex}", LogLevel.Error);
        }
    }
}
