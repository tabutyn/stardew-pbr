using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;

namespace StardewPBR;

internal static class OrbitToolInput
{
    static Func<Point?>? aim;
    static Point? world;

    internal static void Hook(Harmony harmony,Func<Point?> getAim,IMonitor log)
    {
        var use=AccessTools.Method(typeof(Game1),"pressUseToolButton",Type.EmptyTypes);
        var x=AccessTools.Method(typeof(Game1),"getOldMouseX",Type.EmptyTypes);
        var y=AccessTools.Method(typeof(Game1),"getOldMouseY",Type.EmptyTypes);
        if(use==null || x==null || y==null)
        {
            log.Log("The orbit uses standard tool targeting on this game version.",LogLevel.Trace);
            return;
        }
        aim=getAim;
        harmony.Patch(use,prefix:Method(nameof(Begin)),finalizer:Method(nameof(End)));
        harmony.Patch(x,postfix:Method(nameof(MouseX)));
        harmony.Patch(y,postfix:Method(nameof(MouseY)));
    }

    static HarmonyMethod Method(string method)=>new(typeof(OrbitToolInput),method);
    static void Begin(out Point? __state)
    {
        __state=world;
        world=Mouse.GetState().LeftButton==ButtonState.Pressed?aim?.Invoke():null;
    }
    static void End(Point? __state)=>world=__state;
    static void MouseX(ref int __result){if(world is Point p)__result=p.X-Game1.viewport.X;}
    static void MouseY(ref int __result){if(world is Point p)__result=p.Y-Game1.viewport.Y;}
}
