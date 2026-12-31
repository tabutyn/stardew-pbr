using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.BellsAndWhistles;

namespace StardewPBR;

internal sealed partial class Capture
{
    static void HookCalderaActors(Harmony harmony)
    {
        var draw=AccessTools.Method(typeof(CalderaMonkey),nameof(CalderaMonkey.draw),new[]{typeof(SpriteBatch)});
        if(draw!=null && AccessTools.Field(typeof(CalderaMonkey),"texture")?.FieldType==typeof(Texture2D) &&
            AccessTools.Field(typeof(CalderaMonkey),"buddies")?.FieldType==typeof(List<Vector2>))
            harmony.Patch(draw,prefix:new HarmonyMethod(typeof(Capture),nameof(KeepCalderaMonkey)));
    }

    static bool KeepCalderaMonkey(CalderaMonkey __instance,Texture2D? ___texture,List<Vector2>? ___buddies)
    {
        if(backgroundOnly)return false;
        actorPass?.TrackCalderaMonkey(__instance,___texture,___buddies);
        return true;
    }

    internal sealed partial class ActorPass
    {
        readonly List<Anchor> calderaAnchors=new();

        internal void TrackCalderaMonkey(CalderaMonkey monkey,Texture2D? texture,List<Vector2>? buddies)
        {
            if(monkey.sprite?.Texture is { } body)
            {
                var pos=monkey.position;
                var frame=monkey.sprite.SourceRect;
                float drawn=pos.Y-20+monkey.yJumpOffset+monkey.yOffset+frame.Height*4;
                Add(body,pos.X+frame.Width*2,pos.Y+frame.Height*4-20,drawn);
            }
            if(texture==null || buddies==null)return;
            for(int i=0;i<buddies.Count;i++)
            {
                var p=buddies[i];
                float bob=CalderaArt.BuddyBob((float)Game1.currentGameTime.TotalGameTime.TotalMilliseconds,i);
                // The waterline stays attached to the native ripple.
                // The visible bust bobs and is cropped independently.
                Add(texture,p.X+28,p.Y+48,p.Y+CalderaArt.BuddyBottom(bob));
            }

            void Add(Texture2D atlas,float x,float y,float drawn)
            {
                if(float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(drawn))
                    calderaAnchors.Add(new(atlas,(int)MathF.Round(x*.25f)-Area.X,
                        (int)MathF.Round(y*.25f)-Area.Y,(int)MathF.Round(drawn*.25f)-Area.Y,Swimming:true));
            }
        }
    }
}
