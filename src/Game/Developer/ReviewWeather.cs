using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Network;

namespace StardewPBR;

internal static class ReviewWeather
{
    // Only suppress the precipitation sprites in an active lighting
    // preview. Keep native weather, watering and schedules untouched.
    internal static bool ClearPreview=>LocalSky.PreviewTime.HasValue && world?.SkyWeight>0;
    internal static float LightingWeight=>world?.SkyWeight??0;
    static LiveLighting? world;
    internal static void Hook(Harmony harmony,LiveLighting live)
    {
        world=live;
        harmony.Patch(AccessTools.Method(typeof(Game1),"DrawLighting",new[]{typeof(GameTime),typeof(RenderTarget2D)}),
            transpiler:new HarmonyMethod(typeof(ReviewWeather),nameof(Daylight)));
    }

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

        // Outdoors the common sky supplies dusk and night. Retain the native
        // lightmap in Original and blend its tint back as Q fades out.
        return Color.Lerp(native,Color.Black,world?.SkyWeight??0);
    }
}
