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
    bool enabled = true;

    internal Aperture(IModHelper helper, IMonitor log, LiveLighting lighting)
    {
        this.lighting=lighting;
        this.log = log;
        var events = helper.Events;
        events.Display.RenderedWorld += Draw;
        events.GameLoop.ReturnedToTitle += (_, _) => Reset();
        events.Player.Warped += (_, e) => { if (e.IsLocalPlayer) Reset(); };
        events.Input.ButtonPressed += (_, e) =>
        {
            if (e.Button != SButton.F7 || !Context.IsPlayerFree || !Available()) return;
            helper.Input.Suppress(e.Button);
            enabled = !enabled;
            if (!enabled) Reset();
            Game1.addHUDMessage(new HUDMessage(enabled ? "Aperture on" : "Aperture off", 2));
        };
    }

    static bool Available() => Context.IsWorldReady && Game1.currentLocation?.IsOutdoors==true
        && !Context.IsMultiplayer && !Context.IsSplitScreen;

    void Reset()
    {
        renderer?.Dispose();
        renderer = null;
        binding[0] = default;
    }

    // After the live lighting passes, before the cursor and HUD. Rebinding
    // a discard target would erase the world, so require preserved contents.
    [EventPriority(EventPriority.Low)]
    void Draw(object? sender, RenderedWorldEventArgs e)
    {
        if (!enabled || lighting.Inspecting || !Available() || Game1.eventUp || Game1.fadeToBlack
            || Game1.game1.takingMapScreenshot || Game1.activeClickableMenu != null) return;
        try
        {
            var scene = lighting.FocusScene(out var actors);
            if (scene == null)
            {
                if (renderer != null) Reset();
                return;
            }
            var batch = e.SpriteBatch;
            var device = batch.GraphicsDevice;
            if (device.RenderTargetCount != 1) return;
            device.GetRenderTargets(binding);
            if (binding[0].RenderTarget is not RenderTarget2D world
                || world.RenderTargetUsage != RenderTargetUsage.PreserveContents
                || world.Bounds != device.Viewport.Bounds) return;

            var area=scene.Frame.Area;
            if(!FocusView.TryTrack(scene,actors,Game1.viewport.X-area.X*4,Game1.viewport.Y-area.Y*4,
                world.Width,world.Height,out var view))return;
            if (renderer == null || !renderer.Matches(world))
            {
                Reset();
                renderer = new ApertureRenderer(device, world.Width, world.Height);
            }
            batch.End();
            try { renderer.Apply(world, scene, actors, view, (float)Game1.currentGameTime.ElapsedGameTime.TotalSeconds); }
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
