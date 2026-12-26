using System.Numerics;

namespace StardewPBR;

internal static class WaterSurface
{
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
