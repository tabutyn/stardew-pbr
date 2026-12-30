using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace StardewPBR;

// Substitute only the time read by the native HUD. Schedules, network
// state, day rollover and other mods always see the actual game clock.
internal static class LightingClock
{
    static LiveLighting? world;

    internal static void Hook(Harmony harmony,LiveLighting live)
    {
        world=live;
        harmony.Patch(AccessTools.Method(typeof(DayTimeMoneyBox),"draw",new[]{typeof(SpriteBatch)}),
            transpiler:new HarmonyMethod(typeof(LightingClock),nameof(Draw)));
    }

    static int Minute()=>world?.HudMinutes??-1;
    static int Time(int native,int minute)=>minute<0?native:RenderSettings.HudTime(minute);
    static int Interval(int native,int minute)=>minute<0?native:
        Game1.realMilliSecondsPerGameTenMinutes*(minute%10)/10;

    // The game appends a trailing zero at :00 and otherwise expects two
    // digits. Auto can also stop five minutes past the hour.
    static StringBuilder Pad(StringBuilder text,int minute)=>minute%60==5?text.Append('0'):text;

    static IEnumerable<CodeInstruction> Draw(IEnumerable<CodeInstruction> instructions,ILGenerator generator)
    {
        var time=AccessTools.Field(typeof(Game1),nameof(Game1.timeOfDay));
        var interval=AccessTools.Field(typeof(Game1),nameof(Game1.gameTimeInterval));
        var text=AccessTools.Field(typeof(DayTimeMoneyBox),"_timeText");
        var minute=generator.DeclareLocal(typeof(int));
        yield return CodeInstruction.Call(typeof(LightingClock),nameof(Minute));
        yield return new CodeInstruction(OpCodes.Stloc,minute);
        var code=instructions.ToList();
        for(int i=0;i<code.Count;i++)
        {
            var op=code[i];
            bool clock=op.LoadsField(time);
            // Only the native minute append needs padding. Custom languages
            // can replace the whole string with their own clock format.
            if(clock && i>0 && i+2<code.Count && code[i-1].LoadsField(text) &&
                code[i+1].LoadsConstant(100) && code[i+2].opcode==OpCodes.Rem)
            {
                yield return new CodeInstruction(OpCodes.Ldloc,minute);
                yield return CodeInstruction.Call(typeof(LightingClock),nameof(Pad));
            }
            yield return op;
            if(clock || op.LoadsField(interval))
            {
                yield return new CodeInstruction(OpCodes.Ldloc,minute);
                yield return CodeInstruction.Call(typeof(LightingClock),clock?nameof(Time):nameof(Interval));
            }
        }
    }
}
