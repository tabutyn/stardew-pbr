using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

// SMAPI Rendered runs after PopUIMode. With independent world zoom and UI
// scale the bound surface can still be the world buffer. Keep all menus,
// picks and note handles in UI units and convert once at the batch boundary.
internal readonly struct ReviewOverlay : IDisposable
{
    readonly SpriteBatch? active;

    internal ReviewOverlay(SpriteBatch batch)
    {
        active=null;
        var target=batch.GraphicsDevice.Viewport;
        var ui=Game1.uiViewport;
        var scale=ReviewCoordinates.Ratio(target.Width,target.Height,ui.Width,ui.Height);
        if(scale==System.Numerics.Vector2.One)return;
        active=batch;
        batch.End();
        batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,
            transformMatrix:Matrix.CreateScale(scale.X,scale.Y,1));
    }

    public void Dispose()
    {
        if(active==null)return;
        active.End();
        active.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);
    }

    internal static Vector2 WorldToUI(int width,int height)
    {
        var ui=Game1.uiViewport;
        var ratio=ReviewCoordinates.Ratio(ui.Width,ui.Height,width,height);
        return new(ratio.X,ratio.Y);
    }
}
