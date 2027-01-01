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
    internal bool Enabled=>RenderSettings.Current.ApertureCamera;

    internal Aperture(IModHelper helper, IMonitor log, LiveLighting lighting)
    {
        this.lighting=lighting;
        lighting.LensWork=LensWork;
        this.log = log;
        var events = helper.Events;
        events.Display.RenderedWorld += Draw;
        events.GameLoop.ReturnedToTitle += (_, _) => Reset();
    }

    static bool Available() => LiveLighting.Available();

    Exception? failed;
    FocusView Focus(Scene scene,Cutout[] actors)
    {
        var area=scene.Frame.Area;
        int x=Game1.viewport.X-area.X*4,y=Game1.viewport.Y-area.Y*4;
        if(LiveLighting.Directed)
        {
            // A cut must lock immediately. Discard pre-event easing so the
            // first ordinary frame starts a fresh cursor focus as well.
            distance=default;
            var feet=Game1.player.GetBoundingBox();
            return FocusView.AtFarmer(scene,actors,x,y,feet.Center.X*.25f-area.X,feet.Bottom*.25f-area.Y);
        }
        var mouse=lighting.Aim;
        var view=FocusView.AtCursor(scene,actors,x,y,mouse.X,mouse.Y,lighting.Coverage);
        var calibration=scene.Frame.Reconstruction;
        float origin=CameraFocus.SourceDepth(area.Y,0,calibration);
        return view with {Distance=Approach(view.Depth(calibration),origin)};
    }

    float Approach(float target,float origin)
    {
        if(!ReferenceEquals(Game1.currentLocation,focusLocation))
        {
            focusLocation=Game1.currentLocation;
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
        if (!Enabled)
        {
            if (renderer != null) Reset();
            return;
        }
        if (lighting.Inspecting || !Available()
            || Game1.game1.takingMapScreenshot || Game1.activeClickableMenu is OrbitMenu) return;
        try
        {
            if(failed!=null)throw new InvalidOperationException("Aperture preparation failed.",failed);
            var scene=lighting.FocusScene(out var actors);
            if (scene==null || lighting.Strength<=0) return;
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
                renderer.Apply(world,scene,actors,Focus(scene,actors),strength:lighting.Strength,coverage:lighting.Coverage);
            }
            finally { batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp); }
        }
        catch (Exception ex)
        {
            RenderSettings.Current=RenderSettings.Current with {ApertureCamera=false};
            Reset();
            log.Log($"Aperture disabled. Use X > Graphics > Aperture camera to retry. {ex}", LogLevel.Error);
        }
    }
}
