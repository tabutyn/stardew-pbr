using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using System.Reflection;

namespace StardewPBR;

// DesktopGL owns the textures, including disposal and reset. Attach them
// only for the duration of the pass, never mutate MonoGame's GL state.
internal static class GameComposite
{
    static readonly FieldInfo? name=typeof(Texture).GetField("glTexture",
        BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
    static uint TextureName(Texture2D? texture)
    {
        if(texture==null)return 0;
        if(name?.GetValue(texture) is int id && id>0)return (uint)id;
        throw new InvalidOperationException("MonoGame did not supply a DesktopGL texture");
    }
    static bool ready;
    internal static bool Draw(IMonitor log,GpuFrame? frame,Texture2D color,
        Texture2D? emit=null,Texture2D? patchColor=null,Texture2D? patchEmit=null)
    {
        if(frame==null || GpuComposite.Device is not { } gpu)return false;
        if(frame.Fixtures.Count>64)
        {
            log.LogOnce("More than 64 fixture lights in view. Using software lighting for this view.",LogLevel.Warn);
            return false;
        }
        try
        {
            gpu.Composite(frame,new(TextureName(color),TextureName(emit),TextureName(patchColor),TextureName(patchEmit)));
            if(!ready && frame.Menu==null)
            {
                ready=true;
                log.Log($"GPU composition ready at {frame.Width} x {frame.Height} with {frame.Settings.Samples} cursor samples, {frame.Fixtures.Count} fixtures and {gpu.Uploads} mesh uploads.",LogLevel.Info);
            }
            return true;
        }
        catch(Exception error)
        {
            log.Log($"GPU composition failed. Restoring software lighting. {error}",LogLevel.Warn);
            GpuComposite.Stop();
            return false;
        }
    }
}
