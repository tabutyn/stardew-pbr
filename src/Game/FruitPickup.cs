using StardewValley;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

internal sealed partial class Capture
{
    // The native harvest animation creates short-lived item sprites. Tag
    // those instances only. A held item, HUD icon or static crop must never
    // start a light just because it uses the same object atlas.
    sealed record Intake(Farmer Farmer,StardewValley.Object Item);
    static readonly ConditionalWeakTable<TemporaryAnimatedSprite,Intake> intakeSprites=new();

    static void BeforeIntake(Farmer __0,out int __state)
    {
        var item=__0.mostRecentlyGrabbedItem as StardewValley.Object??__0.ActiveObject;
        __state=item!=null && (item.Category==StardewValley.Object.FruitsCategory ||
            DropGeometry.Collectible(item.QualifiedItemId)) && __0.currentLocation is { } location &&
            location==Game1.currentLocation?location.temporarySprites.Count:-1;
    }

    static void AfterIntake(Farmer __0,int __state)
    {
        if(__state<0 || __0.currentLocation?.temporarySprites is not { } list || list.Count<=__state)return;
        var item=__0.mostRecentlyGrabbedItem as StardewValley.Object??__0.ActiveObject;
        if(item!=null)intakeSprites.GetValue(list[__state],_=>new(__0,item));
    }

    static bool ObserveIntake(TemporaryAnimatedSprite __instance,bool __1,int __2,int __3)
    {
        if(recording!=null)return false;
        if(actorPass is { } pass && !__1 && intakeSprites.TryGetValue(__instance,out var intake) &&
            !__instance.local && __instance.alpha>0 && __instance.delayBeforeAnimationStart<=0 &&
            __instance.ticksBeforeAnimationStart<=0)
        {
            if(intake.Item.Category==StardewValley.Object.FruitsCategory)
                pass.Fruit=(__instance,intake.Farmer,__2,__3);
            if(intake.Farmer==Game1.player && __instance.scale==4 && __instance.rotation==0 &&
                __instance.sourceRect is {Width:16,Height:16})
                pass.IntakeItem(intake.Item,__instance.Position+new Vector2(__2,__3));
        }
        return true;
    }

    internal sealed partial class ActorPass
    {
        internal (TemporaryAnimatedSprite Sprite,Farmer Farmer,int X,int Y)? Fruit;

        internal FruitLight? Pickup(Scene scene)
        {
            if(Fruit is not { } draw)return null;
            var sprite=draw.Sprite;
            var frame=sprite.sourceRect;
            if(sprite.Texture is not { IsDisposed:false } texture || frame.Width<=0 || frame.Height<=0 ||
                !texture.Bounds.Contains(frame) || sprite.scale<=0)return null;
            var center=sprite.Position+new Vector2(draw.X,draw.Y)+
                new Vector2(frame.Width/2,frame.Height/2)*sprite.scale;
            var view=Game1.viewport;
            if(center.X<view.X || center.X>=view.X+view.Width || center.Y<view.Y || center.Y>=view.Y+view.Height)return null;
            var ink=cache.GetValue(texture,Alpha);
            if(ink.Length==0)return null;
            var sum=V3.Zero;
            for(int row=frame.Top;row<frame.Bottom;row++)
            for(int col=frame.Left;col<frame.Right;col++)
                sum+=FruitLight.Chroma(ink[row*texture.Width+col].PackedValue);
            var color=FruitLight.Tint(sum);
            if(color==V3.Zero)return null;
            float x=center.X/4-Area.X,y=center.Y/4-Area.Y;
            var foot=draw.Farmer.GetBoundingBox();
            int fx=foot.Center.X/4-Area.X,fy=foot.Bottom/4-Area.Y;
            float z=scene.FootSupport(fx,fy)+Math.Clamp(fy-y+9,6,56);
            return new(new(x,y+z,z),color*Math.Clamp(sprite.alpha,0,1));
        }
    }
}
