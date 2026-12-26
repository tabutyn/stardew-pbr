namespace StardewPBR;

internal static class IslandApron
{
    const int Tile = 16;
    internal const int Left = 55 * Tile, Right = 64 * Tile;
    internal const int Top = 48 * Tile, Bottom = 72 * Tile;
    internal const int Rise = WalkLevels.Rise;
    const int WestToe = 71 * Tile - 4, EastToe = 57 * Tile - 4;

    // The continuous upper course sits above one sandy landing. The
    // landing then descends between two lower returns with different toes.
    // Require both stacks and the intact, matching sand at the upper foot.
    internal static bool Matches(Func<int,int,int> stone, Func<int,int,int> sand)
    {
        for (int x = 54; x <= 59; x++)
        {
            int foot = x % 2 == 0 ? 542 : 543;
            if (stone(x,49) != foot || sand(x,50) != (x == 59 ? 239 : 173) ||
                !Terrain.CliffStack(foot,stone(x,48),stone(x,47))) return false;
        }
        return (stone(54,67),stone(54,68),stone(54,69),stone(54,70)) ==
            (469,494,519,544) &&
            (stone(64,52),stone(64,53),stone(64,54),stone(64,55),stone(64,56)) ==
            (441,466,491,516,541) &&
            (stone(64,48),stone(64,49),stone(64,50),stone(64,51)) == (291,316,341,366);
    }

    internal static bool Covers(int tileX, int tileY) =>
        tileX >= Left / Tile && tileX < Right / Tile &&
        tileY >= Top / Tile && tileY < Bottom / Tile;

    // Keep the two ends on their original rock and round the grades away
    // from them. A rounded ramp never falls more than one unit per source
    // row, so the game projection retains its order at both outlets.
    internal static float Height(int x, int y)
    {
        float t = Math.Clamp((x - Left) / (float)(Right - Left), 0, 1);
        float weight = t * t * (3 - 2 * t);
        float west = Fall(WestToe - y, 16 * t);
        float east = Fall(EastToe - y, 16 * (1 - t));
        return west + (east - west) * weight;
    }

    static float Fall(float run, float radius)
    {
        if (radius <= 0) return Math.Clamp(run, 0, Rise);
        float Round(float value)
        {
            if (value <= -radius) return 0;
            if (value >= radius) return value;
            float edge = value + radius;
            return edge * edge / (4 * radius);
        }
        return Math.Clamp(Round(run) - Round(run - Rise), 0, Rise);
    }
}

internal sealed partial class Terrain
{
    // Fit the underlying landing before tracing the cliffs above it.
    // Full courses that cross the grade keep their artwork and pick depth.
    void FitIslandApron(MapWindow area)
    {
        int left = Math.Max(0, IslandApron.Left - area.X);
        int right = Math.Min(w, IslandApron.Right - area.X);
        int top = Math.Max(0, IslandApron.Top - area.Y);
        int bottom = Math.Min(h, IslandApron.Bottom - area.Y);
        for (int y = top; y < bottom; y++)
        for (int x = left; x < right; x++)
        {
            if (Tile(x,y) is not {EastApron:true,Water:false,Deck:false,SurfaceZ:null,Material:null}) continue;
            int u = x + area.X, v = y + area.Y;
            var cell = new BankCell(IslandApron.Height(u,v), IslandApron.Height(u+1,v),
                IslandApron.Height(u+1,v+1), IslandApron.Height(u,v+1));
            int i = y * w + x;
            elevation[i] = (short)MathF.Floor(cell.Center);
            if (cell.A == cell.B && cell.B == cell.C && cell.C == cell.D) continue;
            crossGrades[i] = cell;
            face[i] = 15;
        }
    }
}
