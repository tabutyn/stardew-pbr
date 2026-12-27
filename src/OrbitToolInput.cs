using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System.Reflection;
using StardewModdingAPI;
using StardewValley;

namespace StardewPBR;

internal static class OrbitToolInput
{
    static MethodInfo? useTool;
    static Point? world;

    internal static bool CanReplay=>useTool!=null;

    internal static void Hook(Harmony harmony,IMonitor log)
    {
        var use=AccessTools.Method(typeof(Game1),"pressUseToolButton",Type.EmptyTypes);
        var x=AccessTools.Method(typeof(Game1),"getOldMouseX",Type.EmptyTypes);
        var y=AccessTools.Method(typeof(Game1),"getOldMouseY",Type.EmptyTypes);
        var click=AccessTools.Method(typeof(Game1),"didPlayerJustLeftClick",new[]{typeof(bool)});
        if(use==null || x==null || y==null || click==null)
        {
            log.Log("Mouse input stays with the game because the orbit click binding is unavailable.",LogLevel.Trace);
            return;
        }
        harmony.Patch(x,postfix:Method(nameof(MouseX)));
        harmony.Patch(y,postfix:Method(nameof(MouseY)));
        harmony.Patch(click,postfix:Method(nameof(ReplayClick)));
        useTool=use;
    }

    static HarmonyMethod Method(string method)=>new(typeof(OrbitToolInput),method);
    internal static void Click(Point target)
    {
        if(useTool==null)return;
        world=target;
        try {useTool.Invoke(useTool.IsStatic?null:Game1.game1,null);}
        finally {world=null;}
    }

    // Melee tools check for a new press even when invoked by the tool
    // handler. Confirm the click that the orbit just resolved on release.
    static void ReplayClick(ref bool __result){if(world.HasValue)__result=true;}

    static void MouseX(ref int __result){if(world is Point p)__result=p.X-Game1.viewport.X;}
    static void MouseY(ref int __result){if(world is Point p)__result=p.Y-Game1.viewport.Y;}
}

internal static class TerrainReviewInput
{
    static LiveLighting? view;

    internal static void Hook(Harmony harmony,LiveLighting live)
    {
        view=live;
        Patch("drawMouseCursor",nameof(DrawCursor),Type.EmptyTypes);
        Patch("pressUseToolButton",nameof(Interact),Type.EmptyTypes);
        Patch("pressActionButton",nameof(Interact),new[]{typeof(KeyboardState),typeof(MouseState),typeof(GamePadState)});
        Patch("shouldTimePass",nameof(Clock),new[]{typeof(bool)});

        void Patch(string native,string prefix,Type[] signature)
        {
            if(AccessTools.Method(typeof(Game1),native,signature) is { } method)
                harmony.Patch(method,prefix:new HarmonyMethod(typeof(TerrainReviewInput),prefix));
        }
    }

    static bool DrawCursor()=>view?.TerrainEditorOpen!=true || Game1.activeClickableMenu!=null;

    static bool Interact(ref bool __result)
    {
        if(view?.TerrainEditorOpen!=true && view?.TerrainClockPaused!=true)return true;
        __result=false;
        return false;
    }

    static bool Clock(ref bool __result)
    {
        if(view?.TerrainClockPaused!=true)return true;
        __result=false;
        return false;
    }
}
