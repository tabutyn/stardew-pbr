using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

// Both inspectors produce complete images asynchronously. Keep the old
// texture until the matching camera's other image has actually arrived.
internal sealed class PreviewFade : IDisposable
{
    Texture2D? previous;
    GraphicsFade fade;
    bool blending;
    DisplayMode channel;
    static double Now=>Game1.currentGameTime.TotalGameTime.TotalSeconds;

    internal void Present(ref Texture2D screen,DisplayMode from,DisplayMode to,bool sameView)
    {
        if(!sameView || from is not (DisplayMode.Original or DisplayMode.Lit) ||
            to is not (DisplayMode.Original or DisplayMode.Lit))
        {
            blending=false;
            return;
        }
        if(from==to)return;
        if(!blending)fade.Snap(from,Now);
        previous??=new Texture2D(screen.GraphicsDevice,screen.Width,screen.Height);
        (previous,screen)=(screen,previous);
        channel=to;
        blending=true;
    }

    internal void Draw(SpriteBatch batch,Texture2D screen,Vector2 at,Vector2 scale)
    {
        float amount=1;
        if(blending)
        {
            fade.Advance(channel,Now);
            amount=channel==DisplayMode.Original?1-fade.Strength:fade.Strength;
            if(amount>=1)blending=false;
            else batch.Draw(previous!,at,null,Color.White,0,Vector2.Zero,scale,SpriteEffects.None,0);
        }
        batch.Draw(screen,at,null,Color.White*amount,0,Vector2.Zero,scale,SpriteEffects.None,0);
    }

    public void Dispose()=>previous?.Dispose();
}
