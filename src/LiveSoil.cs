using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace StardewPBR;

internal sealed partial class Capture
{
    static bool KeepSoil(HoeDirt __instance)=>!backgroundOnly || detached?.Crops.OwnsPlot(__instance)!=true;
}

// Ordinary gameplay already renders the right ground in the world target.
// Only a rotated view needs a CPU copy. Ask the game's plot for its exact
// connected edges, paddy, moisture, snow and fertilizer layers there.
internal sealed partial class LiveCrops
{
    static bool soilAvailable;
    static IMonitor? soilLog;
    [ThreadStatic] static List<Coat>? reading;
    readonly List<Coat> coats=new(3);
    readonly record struct Coat(Texture2D? Texture,Rectangle Source,Color Tint);
    readonly record struct Finish(Coat Base,Coat Wet,Coat Top);
    readonly Dictionary<Coat,uint[]> frames=new();
    readonly Dictionary<Finish,uint[]> paints=new();
    SoilPaint? published,edits;

    internal static void Hook(Harmony harmony,IMonitor monitor)
    {
        try
        {
            soilLog=monitor;
            var native=AccessTools.Method(typeof(HoeDirt),nameof(HoeDirt.DrawOptimized),
                new[]{typeof(SpriteBatch),typeof(SpriteBatch),typeof(SpriteBatch)});
            Harmony.ReversePatch(native,new HarmonyMethod(typeof(LiveCrops),nameof(ReadPlot)),
                AccessTools.Method(typeof(LiveCrops),nameof(RoutePaint)));
            harmony.Patch(native,prefix:new HarmonyMethod(typeof(Capture),"KeepSoil"));
            soilAvailable=true;
        }
        catch(Exception ex)
        {
            monitor.Log($"Using captured soil for this game version. {ex.Message}",LogLevel.Warn);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void ReadPlot(HoeDirt soil,SpriteBatch earth,SpriteBatch fertilizer,SpriteBatch? crops)
        =>throw new NotSupportedException();

    // Replace only the three draws in our private reader. The null third
    // batch skips the crop, whose upright proxy already follows this plot.
    static IEnumerable<CodeInstruction> RoutePaint(IEnumerable<CodeInstruction> instructions)
    {
        var draw=AccessTools.Method(typeof(SpriteBatch),nameof(SpriteBatch.Draw),new[]{typeof(Texture2D),
            typeof(Vector2),typeof(Rectangle?),typeof(Color),typeof(float),typeof(Vector2),typeof(float),
            typeof(SpriteEffects),typeof(float)});
        var record=AccessTools.Method(typeof(LiveCrops),nameof(ReadCoat));
        int count=0;
        foreach(var op in instructions)
        {
            if(Equals(op.operand,draw))
            {
                op.opcode=OpCodes.Call;
                op.operand=record;
                count++;
            }
            else if(op.operand is System.Reflection.MethodInfo m && m.DeclaringType==typeof(SpriteBatch))
                throw new NotSupportedException("Unexpected soil draw method.");
            yield return op;
        }
        if(count!=3)throw new NotSupportedException("Unknown soil layers.");
    }

    static void ReadCoat(SpriteBatch batch,Texture2D texture,Vector2 at,Rectangle? source,Color tint,
        float rotation,Vector2 origin,float scale,SpriteEffects flip,float depth)
    {
        if(source is not {Width:16,Height:16} frame || rotation!=0 || origin!=Vector2.Zero ||
            scale!=4 || flip!=SpriteEffects.None || texture.IsDisposed || texture.Format!=SurfaceFormat.Color ||
            !texture.Bounds.Contains(frame))throw new NotSupportedException("Unsupported soil artwork.");
        reading!.Add(new(texture,frame,tint));
    }

    public bool OwnsPlot(HoeDirt dirt)=>slots.TryGetValue(dirt.Tile,out var entry) &&
        ReferenceEquals(dirt,entry.Soil) && entry.Dynamic && (entry.Crop==null || entry.Sheet!=null);

    void Paint(Vector2 tile,uint[]? swatch)
    {
        if(swatch==null && published==null)return;
        published??=new(area.Width,area.Height);
        edits??=published;
        SoilPaint.Edit(ref edits,published,(int)tile.X-area.X/16,(int)tile.Y-area.Y/16,swatch);
    }

    public SoilPaint? Snapshot(out bool fallback)
    {
        fallback=false;
        foreach(var (tile,entry) in slots)
        {
            if(!entry.Dynamic || entry.Crop!=null && entry.Sheet==null)continue;
            try
            {
                coats.Clear();
                reading=coats;
                ReadPlot(entry.Soil,Game1.spriteBatch,Game1.spriteBatch,null);
                Paint(tile,Swatch());
            }
            catch(Exception error)
            {
                entry.Dynamic=false;
                Paint(tile,null);
                fallback=true;
                soilLog?.LogOnce($"Falling back to captured soil. {error.Message}",LogLevel.Warn);
            }
            finally{reading=null;}
        }
        if(edits!=null)published=edits;
        return published;
    }

    uint[]? Swatch()
    {
        if(coats.Count==0)return null;
        var key=new Finish(coats[0],coats.Count>=2?coats[1]:default,coats.Count==3?coats[2]:default);
        if(paints.TryGetValue(key,out var paint))return paint;
        paint=new uint[256];
        foreach(var coat in coats)
        {
            if(!frames.TryGetValue(coat,out var ink))
            {
                var pixels=new Color[256];
                coat.Texture!.GetData(0,coat.Source,pixels,0,pixels.Length);
                Art.Track(coat.Texture.Name);
                ink=new uint[256];
                var t=coat.Tint;
                for(int i=0;i<256;i++)
                {
                    var c=pixels[i];
                    ink[i]=new Color((c.R*t.R+127)/255,(c.G*t.G+127)/255,
                        (c.B*t.B+127)/255,(c.A*t.A+127)/255).PackedValue;
                }
                if(frames.Count>=256)frames.Clear();
                frames.Add(coat,ink);
            }
            for(int i=0;i<256;i++)paint[i]=SoilPaint.Over(ink[i],paint[i]);
        }
        if(paints.Count>=1024)paints.Clear();
        paints.Add(key,paint);
        return paint;
    }
}
