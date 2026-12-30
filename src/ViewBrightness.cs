using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace StardewPBR;

// One meter follows the player's eyes across cameras. Each view owns its
// output texture so that an idle orbit always reuses its original input.
internal sealed class ViewBrightness : IDisposable
{
    readonly IMonitor log;
    readonly RenderTargetBinding[] binding=new RenderTargetBinding[1];
    Texture2D? adjusted;
    bool failed;

    internal ViewBrightness(IMonitor log)=>this.log=log;

    internal void Bind(IModHelper helper,LiveLighting live)
    {
        helper.Events.Display.RenderedWorld+=World;
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>Dispose();
        GameRunner.instance.Exiting+=(_,_)=>Dispose();

        // Registered after aperture and before the surface cursor and HUD.
        [EventPriority(EventPriority.Low)]
        void World(object? sender,RenderedWorldEventArgs e)
        {
            if(!Ready || !live.Enabled || live.Inspecting || !LiveLighting.Available() ||
               Game1.activeClickableMenu is OrbitMenu || Game1.game1.takingMapScreenshot ||
               RenderSettings.Current.Geometry3D && live.Strength<=0)return;
            var batch=e.SpriteBatch;
            var device=batch.GraphicsDevice;
            if(device.RenderTargetCount!=1)return;
            device.GetRenderTargets(binding);
            if(binding[0].RenderTarget is not RenderTarget2D world || world.Bounds!=device.Viewport.Bounds)return;
            batch.End();
            try
            {
                var result=Apply(world);
                if(result==world)return;
                batch.Begin(SpriteSortMode.Immediate,BlendState.Opaque,SamplerState.PointClamp);
                batch.Draw(result,world.Bounds,Color.White);
                batch.End();
            }
            finally{batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);}
        }
    }

    bool Ready=>!failed && RenderSettings.Current.LevelView &&
        GpuComposite.Device is {Inspect:LightInspection.Combined,Air:not AirMode.Only};

    internal Texture2D Apply(Texture2D input)
    {
        if(!Ready || GpuComposite.Device is not { } gpu)return input;
        try
        {
            if(adjusted==null || adjusted.IsDisposed || adjusted.Bounds!=input.Bounds || adjusted.GraphicsDevice!=input.GraphicsDevice)
            {
                adjusted?.Dispose();
                adjusted=new Texture2D(input.GraphicsDevice,input.Width,input.Height);
            }
            gpu.LevelView(GameComposite.TextureName(input),GameComposite.TextureName(adjusted),input.Width,input.Height,
                RenderSettings.Current,Game1.currentGameTime.TotalGameTime.TotalSeconds);
            return adjusted;
        }
        catch(Exception ex)
        {
            failed=true;
            log.Log($"Auto brightness unavailable for this view. {ex}",LogLevel.Warn);
            return input;
        }
    }

    public void Dispose()
    {
        adjusted?.Dispose();adjusted=null;
        binding[0]=default;
        failed=false;
    }
}
