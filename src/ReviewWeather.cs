using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Network;

namespace StardewPBR;

// A review location normally shares the farm's weather context. Give only
// the transient copies their own weather, without updating any network fields
// on the save. Returning to a real location automatically uses its forecast.
internal static class ReviewWeather
{
    static readonly ConditionalWeakTable<GameLocation,LocationWeather> locations=new();
    internal static void Attach(GameLocation location)=>
        locations.GetValue(location,static _=>new LocationWeather{Weather="Sun"});
    internal static bool Active(GameLocation? location)=>location!=null && locations.TryGetValue(location,out _);

    // Only suppress the precipitation sprites in an active lighting
    // preview. Keep native weather, watering and schedules untouched.
    internal static bool ClearPreview=>LocalSky.PreviewTime.HasValue && world?.SkyWeight>0;
    static LiveLighting? world;
    internal static void Hook(Harmony harmony,LiveLighting live)
    {
        world=live;
        harmony.Patch(AccessTools.Method(typeof(GameLocation),nameof(GameLocation.GetWeather)),
            prefix:new HarmonyMethod(typeof(ReviewWeather),nameof(Weather)));
        harmony.Patch(AccessTools.Method(typeof(Game1),"DrawLighting",new[]{typeof(GameTime),typeof(RenderTarget2D)}),
            transpiler:new HarmonyMethod(typeof(ReviewWeather),nameof(Daylight)));
    }

    static bool Weather(GameLocation __instance,ref LocationWeather __result)
    {
        if(!locations.TryGetValue(__instance,out var sun))return true;
        __result=sun;
        return false;
    }

    // Stardew submits a subtractive lightmap even in a dry review yard.
    // Use opaque black to subtract zero and preserve alpha. White is a
    // daytime sentinel before the draw, but would darken every pixel here.
    // Keep individual light sources and the native render callbacks.
    static IEnumerable<CodeInstruction> Daylight(IEnumerable<CodeInstruction> instructions)
    {
        var ambient=AccessTools.Field(typeof(Game1),nameof(Game1.ambientLight));
        var outdoor=AccessTools.Field(typeof(Game1),nameof(Game1.outdoorLight));
        foreach(var op in instructions)
        {
            yield return op;
            if(op.opcode==System.Reflection.Emit.OpCodes.Ldsfld && (Equals(op.operand,ambient) || Equals(op.operand,outdoor)))
                yield return CodeInstruction.Call(typeof(ReviewWeather),nameof(Tint));
        }
    }

    static Color Tint(Color native)
    {
        var location=Game1.currentLocation;
        if(location==null)return native;
        if(LocalSky.Cave(location))return Color.Lerp(native,Color.Black,world?.SkyWeight??0);
        if(!location.IsOutdoors)return native;
        if(Active(location))return Color.Black;
        // Outdoors the common sky supplies dusk and night. Retain the native
        // lightmap in Original and blend its tint back as Q fades out.
        return Color.Lerp(native,Color.Black,world?.SkyWeight??0);
    }
}
