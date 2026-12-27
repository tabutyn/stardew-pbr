namespace StardewPBR;

internal static class TabletopPlacement
{
    // Furniture calls the native menu draw, which layers this glaze
    // over the parent fish before drawing separate animated smoke.
    internal const uint SmokeTint=0x99061230u;

    internal static string? SmokedParent(string? id)
    {
        if(string.IsNullOrEmpty(id))return null;
        string key=id[0]=='('?id:"(O)"+id;
        return ForageArt.Item(key) is >=ForageForm.NarrowFish and <=ForageForm.Stingray?key:null;
    }

    internal readonly record struct Placement(int Left,int Top,int AnchorY);

    // Furniture draws held items in game pixels. The contact plane is the
    // tabletop, expressed in the same source-pixel units as the proxy.
    internal static Placement At(int centerX,int centerY,bool low,int originX,int originY,float surface,
        int height=16,bool furniture=false)
    {
        int left=centerX/4-8-originX;
        int top=furniture?(int)MathF.Round(centerY/4f)-height+(low?4:-4)-originY:
            (int)MathF.Round((centerY-(low?32:85))/4f)-originY;
        int rise=Math.Max(1,(int)MathF.Round(surface));
        return new(left,top,top+height+rise);
    }
    // Vanilla either tints the full frame or draws a separately tinted
    // layer over its untinted base. Reuse the premultiplied icon blend.
    internal static void Tint(Span<uint> pixels,ReadOnlySpan<uint> overlay,uint tint)
    {
        if(overlay.IsEmpty)
            for(int i=0;i<pixels.Length;i++)pixels[i]=WorldGeometry.IconInk(0,pixels[i],tint);
        else
            for(int i=0;i<pixels.Length;i++)pixels[i]=WorldGeometry.IconInk(pixels[i],overlay[i],tint);
    }
}
