namespace StardewPBR;

internal static class DesertPond
{
    // The southern pond paints its blue tiles on Buildings while the
    // northern pond puts its wet footprint on Back. Both use the same
    // source courses. The extended sheet carries the translucent edges.
    internal static bool Tile(string asset,int tile)
    {
        asset=asset.Replace((char)92,'/');
        if(asset.Equals("Maps/DesertTiles",StringComparison.OrdinalIgnoreCase))
            return tile is >=91 and <=95 or >=107 and <=111 or >=123 and <=127 or
                >=139 and <=141 or 155 or 156 or >=162 and <=164 or 171 or 172 or >=178 and <=181;
        return asset.Equals("Maps/DesertTiles_Extended",StringComparison.OrdinalIgnoreCase) &&
            tile is >=18 and <=31;
    }

    internal static bool Draw(string asset,float u,float v)
    {
        int x=(int)MathF.Round(u/16),y=(int)MathF.Round(v/16);
        int columns=asset.EndsWith("_extended",StringComparison.OrdinalIgnoreCase)?3:16;
        return u>=0 && v>=0 && x<columns && MathF.Abs(x*16-u)<.004f &&
            MathF.Abs(y*16-v)<.004f && Tile(asset,x+columns*y);
    }
}
