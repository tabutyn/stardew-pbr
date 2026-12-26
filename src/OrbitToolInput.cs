using HarmonyLib;
using Microsoft.Xna.Framework;
using System.Reflection;
using StardewModdingAPI;
using StardewValley;

namespace StardewPBR;

internal static class OrbitToolInput
{
    static MethodInfo? useTool;
    static Point? world;

    internal static void Hook(Harmony harmony,IMonitor log)
    {
        var use=AccessTools.Method(typeof(Game1),"pressUseToolButton",Type.EmptyTypes);
        var x=AccessTools.Method(typeof(Game1),"getOldMouseX",Type.EmptyTypes);
        var y=AccessTools.Method(typeof(Game1),"getOldMouseY",Type.EmptyTypes);
        if(use==null || x==null || y==null)
        {
            log.Log("The orbit uses standard tool targeting on this game version.",LogLevel.Trace);
            return;
        }
        useTool=use;
        harmony.Patch(x,postfix:Method(nameof(MouseX)));
        harmony.Patch(y,postfix:Method(nameof(MouseY)));
    }

    static HarmonyMethod Method(string method)=>new(typeof(OrbitToolInput),method);
    internal static void Click(Point target)
    {
        if(useTool==null)return;
        world=target;
        try {useTool.Invoke(useTool.IsStatic?null:Game1.game1,null);}
        finally {world=null;}
    }

    static void MouseX(ref int __result){if(world is Point p)__result=p.X-Game1.viewport.X;}
    static void MouseY(ref int __result){if(world is Point p)__result=p.Y-Game1.viewport.Y;}
}
