namespace StardewPBR;

internal sealed partial class Terrain
{
    // Diagnostic only. Work backwards from the draw list, including
    // clipped pieces. The landscape's proposed owner is not a draw receipt.
    internal readonly record struct RockPlacement(int X,int Y,SpriteLayer Layer,TileInstance? Draw,string? Exclusion);

    internal IEnumerable<RockPlacement> PublishedRocks()
    {
        if(Landscape is not { } land)yield break;
        var draws=Instances.Where(i=>i.Source.HasValue && i.Asset.Barrier)
            .ToLookup(i=>((int)i.Offset.X,(int)MathF.Round(i.Offset.Y-i.Offset.Z)));
        for(int y=0;y<h;y+=16)
        for(int x=0;x<w;x+=16)
        {
            int tx=(x+layerX)/16,ty=(y+layerY)/16;
            if(land.At(tx,ty).Asset is not {Barrier:true})continue;
            var layers=land.Layers(tx,ty);
            if(layers!=null)
            {
                foreach(var part in layers.Parts)
                    if(part.Layer.Tile.Barrier)yield return Report(part.Layer,part.Mesh,part.Z+land.At(tx,ty).Infill);
            }
            else if(land.Source(tx,ty) is { } layer)
                yield return Report(layer,layer.Tile.Body,land.At(tx,ty).Mount);

            RockPlacement Report(SpriteLayer source,SpriteTile.Piece mesh,float z)
            {
                foreach(var draw in draws[(x,y)])
                    if(draw.Source?.Source==source.Source && draw.Asset==source.Tile &&
                        draw.Part.Model.Vertices==mesh.Model.Vertices && Math.Abs(draw.Offset.Z-z)<.001f)
                        return new(tx,ty,source,draw,null);
                return new(tx,ty,source,null,Exclusion(x,y));
            }
        }
    }

    internal string? Exclusion(int x,int y)
    {
        var t=Tile(x,y);
        if(x+16>w || y+16>h || ((layerX|layerY)&15)!=0)return "partial capture";
        if(t.CliffOpening || t.MineCeiling)return "opening";
        if(t.FixedHeight)return "explicit height";
        for(int b=y;b<y+16;b++)
        for(int a=x;a<x+16;a++)
        {
            int i=b*w+a;
            if(SourceAt(i)==SurfaceInput.Waterfall)return "waterfall";
            if(PortalSurface(a,b))return "portal";
            if(Plank(i) || t.Deck)return "deck";
            if(Bank(i) || distance[i]!=0 || CoastAt(a,b)!=null || t.Water)return "shore";
        }
        return null;
    }
}
