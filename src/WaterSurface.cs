using System.Numerics;

namespace StardewPBR;

internal static class WaterSurface
{
    internal enum Bed:byte { Unknown, Land, Shallows, Lake }

    internal static Bed Reference(uint ink)=>ink>>24<128?Bed.Unknown:
        PaintedWater(ink)?Bed.Lake:UnderWave(ink)?Bed.Shallows:Bed.Land;
    internal static bool Wave(Bed bed,uint ink)=>bed==Bed.Unknown?UnderWave(ink):bed!=Bed.Land;
    internal static bool Still(Bed bed,uint ink)=>bed==Bed.Unknown?PaintedWater(ink):bed==Bed.Lake;

    // Inspect map ink before the screen is tinted for dusk, rain or a fade.
    // A native animated wave can cross ochre soil on a mixed shore tile.
    // Its darker green and grey shallows still belong to the water.
    internal static bool UnderWave(uint ink)
    {
        int r=(byte)ink,g=(byte)(ink>>8),b=(byte)(ink>>16);
        return r-b<80 || r-g<28;
    }

    // Some atlases paint still ponds without a separate wave draw.
    internal static bool PaintedWater(uint ink)
    {
        int r=(byte)ink,g=(byte)(ink>>8),b=(byte)(ink>>16);
        return b>r+12 && b>g;
    }

    // A translucent layer of foam is painted after the shore. Its frame
    // can change on each visit. Keep the opaque floor or water below it.
    internal static bool Foam(byte alpha,Kind below,TileInfo tile)=>
        alpha<255 && below is Kind.Ground or Kind.Water &&
        tile is {Water:true,Deck:false,Material:null};

    // Mirror the source point through the water plane before projection
    // (x, y - z). Keep subpixel positions until the final sample.
    internal static bool TryMirror(Vector3 point, float waterZ, out float row)
    {
        row = 0;
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) ||
            !float.IsFinite(point.Z) || !float.IsFinite(waterZ) || point.Z < waterZ)
            return false;
        double projection = point.Y + (double)point.Z - 2d * waterZ;
        if (Math.Abs(projection) > float.MaxValue) return false;
        row = (float)projection;
        return true;
    }

    internal static bool Receives(bool water, bool deck, bool foreground) =>
        water && !deck && !foreground;
}
