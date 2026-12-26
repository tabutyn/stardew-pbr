using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace StardewPBR;

internal sealed class Aperture
{
    readonly IMonitor log;
    readonly IInputHelper input;
    readonly LiveLighting lighting;
    readonly RenderTargetBinding[] binding = new RenderTargetBinding[1];
    ApertureRenderer? renderer;
    bool enabled = true;

    internal Aperture(IModHelper helper, IMonitor log, LiveLighting lighting)
    {
        this.lighting=lighting;
        lighting.LensWork=LensWork;
        input=helper.Input;
        this.log = log;
        var events = helper.Events;
        events.Display.RenderedWorld += Draw;
        events.GameLoop.ReturnedToTitle += (_, _) => Reset();
        events.Input.ButtonPressed += (_, e) =>
        {
            if (e.Button != SButton.F7 || !Context.IsPlayerFree || !Available()) return;
            helper.Input.Suppress(e.Button);
            enabled = !enabled;
            if (!enabled) Reset();
            Game1.addHUDMessage(new HUDMessage(enabled ? "Aperture on" : "Aperture off", 2));
        };
    }

    static bool Available() => Context.IsWorldReady && Game1.currentLocation?.Map!=null
        && !Context.IsMultiplayer && !Context.IsSplitScreen;

    Exception? failed;
    FocusView Focus(Scene scene,Cutout[] actors)
    {
        var area=scene.Frame.Area;
        var mouse=input.GetCursorPosition().ScreenPixels;
        return FocusView.AtCursor(scene,actors,Game1.viewport.X-area.X*4,Game1.viewport.Y-area.Y*4,
            (int)mouse.X,(int)mouse.Y);
    }

    // Snapshot input here on the game thread. An aperture error must
    // disable only the lens and leave the lighting and controls intact.
    Action? LensWork(Scene scene,Cutout[] actors,ActorCoverage coverage)
    {
        if(!enabled || failed!=null || renderer is not { } target)return null;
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
            if (renderer != null) Reset();
            return;
        }
        if (!enabled || lighting.Inspecting || !Available()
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
                Reset();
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
