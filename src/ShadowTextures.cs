using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

// World and capture batches share the same private copy as the geometry
// readers. The game, item registry and menus always keep the native atlas.
internal static class ShadowTextures
{
    sealed record Source(string Name);
    sealed record Entry(string Name,Color[]? Art,Texture2D? Filtered);
    static readonly ConditionalWeakTable<Texture2D,Source> painted=new();
    static readonly Dictionary<Texture2D,Entry> cache=new();
    internal static Action<string>? Warn;

    // BuildingPainter returns a new unnamed texture. Carry only the source
    // identity across the paint operation, never change the result or its name.
    internal static void Painted(Texture2D __0,Texture2D? __result)
    {
        if(__result==null || __result==__0 || string.IsNullOrEmpty(__0?.Name))return;
        painted.GetValue(__result,_=>new(__0.Name));
    }

    internal static void Reload(SceneArt? changed=null)
    {
        foreach(var (texture,entry) in cache.ToArray())
        {
            if(changed!=null && !texture.IsDisposed && !changed.Contains(entry.Name) &&
                !changed.Contains(entry.Name+"_PaintMask"))continue;
            cache.Remove(texture);
            entry.Filtered?.Dispose();
        }
    }

    internal static Color[]? Art(Texture2D texture)=>Read(texture)?.Art;
    internal static Color[] Pixels(Texture2D texture)
    {
        if(Art(texture) is { } clean)return clean;
        var data=new Color[texture.Width*texture.Height];
        texture.GetData(data);
        return data;
    }

    // Moving objects often request only a single source rectangle. Read
    // exactly the same cleaned pixels as the world draw and static capture.
    internal static void Crop(Texture2D texture,Rectangle frame,Color[] pixels)
    {
        if(Art(texture) is not { } atlas)
        {
            texture.GetData(0,frame,pixels,0,pixels.Length);
            return;
        }
        for(int row=0;row<frame.Height;row++)
            Array.Copy(atlas,(frame.Y+row)*texture.Width+frame.X,pixels,row*frame.Width,frame.Width);
    }

    internal static Texture2D? Filtered(Texture2D texture)=>Read(texture)?.Filtered;

    internal static ShadowSheet Identify(Texture2D texture)=>Identify(texture,out _);
    static ShadowSheet Identify(Texture2D texture,out string name)
    {
        name=texture.Name??"";
        if(texture==Game1.bigCraftableSpriteSheet)name="TileSheets/Craftables";
        else if(texture==Game1.objectSpriteSheet)name="Maps/springobjects";
        else if(texture==Game1.objectSpriteSheet_2)name="TileSheets/Objects_2";
        else if(string.IsNullOrEmpty(name) && painted.TryGetValue(texture,out var original))name=original.Name;
        if(!name.StartsWith("Buildings",StringComparison.OrdinalIgnoreCase) &&
            !name.StartsWith("TileSheets",StringComparison.OrdinalIgnoreCase) &&
            !name.StartsWith("LooseSprites",StringComparison.OrdinalIgnoreCase) &&
            !name.StartsWith("TerrainFeatures",StringComparison.OrdinalIgnoreCase) &&
            !name.StartsWith("Maps/springobjects",StringComparison.OrdinalIgnoreCase) &&
            !name.StartsWith(@"Maps\springobjects",StringComparison.OrdinalIgnoreCase))return ShadowSheet.None;
        return NativeShadowInk.Sheet(name,texture.Width,texture.Height);
    }

    static Entry? Read(Texture2D texture)
    {
        if(cache.TryGetValue(texture,out var found))return found;
        var sheet=Identify(texture,out var name);
        if(sheet is ShadowSheet.None or ShadowSheet.Greenhouse || texture.IsDisposed ||
            texture.Format!=SurfaceFormat.Color || (long)texture.Width*texture.Height>4_194_304)return null;
        Texture2D? copy=null;
        try
        {
            var pixels=new Color[texture.Width*texture.Height];
            texture.GetData(pixels);
            if(NativeShadowInk.Clear(sheet,texture.Width,MemoryMarshal.Cast<Color,uint>(pixels))>0)
            {
                copy=new Texture2D(texture.GraphicsDevice,texture.Width,texture.Height);
                copy.SetData(pixels);
            }
            return cache[texture]=new(name,pixels,copy);
        }
        catch(Exception error)
        {
            copy?.Dispose();
            Warn?.Invoke($"Using native artwork for {name}. {error.Message}");
            return cache[texture]=new(name,null,null);
        }
    }
}
