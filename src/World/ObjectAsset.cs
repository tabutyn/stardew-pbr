namespace StardewPBR;

// A layer is draw order. A part belongs to a placement only if its atlas cell,
// sheet and expected map coordinate all agree with the same template origin.
internal readonly record struct ObjectPart(string Layer, int X, int Y, int Tile);

internal sealed record ObjectAsset(string Key, int TileX, int TileY, SpriteOrigin Source,
    IReadOnlyList<ObjectPart> Parts, Cutout Paint)
{
    internal static bool DrawLayer(string name)
    {
        foreach(string stem in new[]{"Buildings","Front","AlwaysFront"})
            if(name.StartsWith(stem,StringComparison.Ordinal) &&
                (name.Length==stem.Length || int.TryParse(name.AsSpan(stem.Length),out int n) && n>0))
                return true;
        return false;
    }

    internal static bool Log(string family,ObjectPart part)=>
        part.Tile is >=358 and <=361 or >=383 and <=386 or 409 or 411 or 434 or 436 &&
        family.Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) && DrawLayer(part.Layer);

    internal static MapTree? Plant(string family,int columns,ObjectPart part)
    {
        if(columns!=25 || !family.Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) ||
           !DrawLayer(part.Layer))return null;
        return MapTree.FromTile(part.Tile,part.X,part.Y) is { Width:>1 } plant?plant:null;
    }

    // The cells below the crown can contain other sprites on the same
    // sheet. Never copy the rectangle surrounding a narrow trunk wholesale.
    internal static IEnumerable<ObjectPart> Slots(MapTree plant)
    {
        for(int y=plant.Y;y<plant.Y+plant.Rows;y++)
        for(int x=plant.X;x<plant.X+plant.Width;x++)
        {
            int id=(plant.Row+y-plant.Y)*25+plant.Column+x-plant.X;
            if(MapTree.FromTile(id,x,y)==plant)yield return new("",x,y,id);
        }
    }

    internal static bool Rooted(MapTree plant,IEnumerable<ObjectPart> parts,int mapHeight)
    {
        // Don't promote an isolated, decorative strip to a tree in the
        // middle of the map. Lower rows may legitimately be off the map.
        int bottom=Math.Min(mapHeight,plant.Y+plant.Rows)-1;
        return parts.Any(p=>p.Y==bottom && MapTree.FromTile(p.Tile,p.X,p.Y)==plant);
    }

    internal static void PaintFrame(Cutout art,int x,int y,int w,int h,Func<int,int,uint> sample)
    {
        for(int v=0;v<h;v++)
        for(int u=0;u<w;u++)
        {
            uint ink=sample(u,v);
            if(ink>>24>=128)art.Paint(x+u,y+v,ink);
        }
    }

    internal static (int Left,int Top,int Width,int Height)? Bounds(Cutout art)
    {
        int left=int.MaxValue,top=int.MaxValue,right=int.MinValue,bottom=int.MinValue;
        foreach(var (x,end,row) in art.Rows())
        {
            left=Math.Min(left,x);right=Math.Max(right,end);
            top=Math.Min(top,art.Y-row-1);bottom=Math.Max(bottom,art.Y-row);
        }
        return right>left && bottom>top?(left,top,right-left,bottom-top):null;
    }
}
