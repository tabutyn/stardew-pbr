using System.Numerics;

namespace StardewPBR;

// Stardew projects (X,Y,Z) to (X,Y-Z). Its orthographic camera has a
// direction but no finite position. Put a virtual lens on the centre ray
// (0,1,1), one view height up, for focus only. This leaves projection alone.
internal readonly record struct CameraFocus(Vector3 Eye, float Distance, float Limit)
{
    public static float MaxBlur(int height) => Math.Clamp(height / 64f, 4f, 24f);

    public static CameraFocus At(float centerX, float centerY, int height, Vector3 subject, float groundZ=0)
    {
        float lift = groundZ + Math.Max(128, height / 4f);
        var eye = new Vector3(centerX, centerY + lift, lift);
        return new(eye, Math.Max(1, Vector3.Distance(eye, subject)), MaxBlur(height));
    }

    // A softened circle of confusion. Relative distance error is larger
    // on the near side. The squared response eases in from a sharp subject
    // and approaches a finite maximum without a hard focus boundary.
    public float Blur(Vector3 point)
    {
        float d = Vector3.Distance(Eye, point);
        float error = 4.5f * (d - Distance) / (.6f * d + .4f * Distance);
        return Limit * (error * error / (1 + error * error));
    }

    // Each level blends into the next finer image. A width of 3 uses
    // all of the 2-pixel pass and half of the 4-pixel pass.
    public static byte Weight(float width, int scale)
    {
        float lower = scale == 2 ? 0 : scale / 2;
        float amount = Math.Clamp((width - lower) / (scale - lower), 0, 1);
        return (byte)(amount * 255 + .5f);
    }
}

// View origin in game pixels relative to the captured map section. Keep
// sub-texel camera movement instead of snapping the viewport to a tile.
internal readonly record struct FocusView(int X, int Y, Vector3 Subject, Cutout? Farmer=null)
{
    public static bool TryTrack(Scene scene, Cutout[] actors, int x, int y, int width, int height, out FocusView view)
    {
        view=default;
        foreach(var actor in actors)
        {
            if(!actor.IsFarmer || actor.Top==0)continue;
            int fx=actor.AnchorX, fy=actor.AnchorY;
            if((uint)fx>=scene.W || fy<1 || fy>scene.H || fx*4<x || fx*4>=x+width ||
                actor.Y*4<=y || (actor.Y-actor.Top)*4>=y+height)continue;
            float z=scene.Terrain?.Support(fx,fy)??0;
            view=new(x,y,new Vector3(fx,fy+z,z+14),actor);
            return true;
        }
        return false;
    }
}

internal sealed class ApertureMap
{
    readonly int width, height;
    readonly int stride;
    readonly float[] heights;
    const int Steps = 256;
    readonly int[] widths;
    readonly uint[][] weights;
    Scene? lastScene;
    Cutout[]? lastActors;
    FocusView lastView;
    float focus;

    public int Columns { get; }
    public int Rows { get; }
    public int Levels { get; }
    public int Pitch { get; }
    public uint[] Mask { get; }
    public float OffsetX { get; private set; }
    public float OffsetY { get; private set; }

    public ApertureMap(int width, int height)
    {
        this.width = width;
        this.height = height;
        // Keep one mask sample per source pixel through 1440p. At 4K
        // combine 2x2 footprints, keeping the frontmost visible surface.
        Pitch = (long)width * height > 2560 * 1440 ? 2 : 1;
        int pixels = 4 * Pitch;
        Columns = (width + pixels - 1) / pixels + 3;
        Rows = (height + pixels - 1) / pixels + 3;
        stride = Columns * Pitch;
        int levels = 1;
        while ((1 << levels) < CameraFocus.MaxBlur(height)) levels++;
        Levels = levels;
        heights = new float[stride * Rows * Pitch];
        widths = new int[Columns * Rows];
        Mask = new uint[widths.Length * Levels];
        // One table per level avoids several divisions per source pixel
        // on every scroll. The table spacing is below one filter substep.
        weights = new uint[Levels][];
        for (int level = 0; level < Levels; level++)
        {
            var table = weights[level] = new uint[(int)MathF.Ceiling(CameraFocus.MaxBlur(height) * Steps) + 1];
            for (int i = 0; i < table.Length; i++)
                table[i] = (uint)CameraFocus.Weight(i / (float)Steps, 2 << level) << 24;
        }
    }

    public bool Update(Scene scene, Cutout[] actors, FocusView view, float seconds)
    {
        float left = view.X / 4f, top = view.Y / 4f;
        var lens = CameraFocus.At(left + width / 8f, top + height / 8f, height, view.Subject,
            view.Farmer==null ? 0 : view.Subject.Z-14);
        bool same = ReferenceEquals(scene, lastScene);
        float previous = focus;
        // Smooth changes in the focus distance at steps. Never blend depth
        // maps between frames or leave an old moving silhouette behind.
        if (view.Farmer!=null || !same || Math.Abs(lens.Distance - focus) < .02f) focus = lens.Distance;
        else focus += (lens.Distance - focus) * (1 - MathF.Exp(-14 * Math.Clamp(seconds, 0, .25f)));
        if (same && ReferenceEquals(lastActors, actors) && view == lastView && previous == focus)
            return false;
        lens = lens with { Distance = focus };
        int x0 = ((int)MathF.Floor(left / Pitch) - 1) * Pitch;
        int y0 = ((int)MathF.Floor(top / Pitch) - 1) * Pitch;
        OffsetX = (left - x0) / Pitch;
        OffsetY = (top - y0) / Pitch;
        ReadDepth(scene, actors, x0, y0);
        for (int y = 0, i = 0; y < Rows; y++)
        for (int x = 0; x < Columns; x++, i++)
        {
            int j = y * Pitch * stride + x * Pitch;
            float z = heights[j];
            if (Pitch == 2) z = MathF.Max(MathF.Max(z, heights[j+1]),
                MathF.Max(heights[j+stride], heights[j+stride+1]));
            float px = x0 + (x + .5f) * Pitch, py = y0 + (y + .5f) * Pitch;
            widths[i] = float.IsFinite(z)
                ? (int)(lens.Blur(new Vector3(px, py + z, z)) * Steps + .5f) : 0;
        }
        // Keep both sides of the bilinear filter sharp at the outline,
        // including hats and moving boots. Never sharpen a whole screen row.
        if(view.Farmer is { } farmer)
        {
            foreach(var (startX,right,v) in farmer.Rows())
            {
                int row=(farmer.Y-1-v-y0)/Pitch;
                int first=Math.Max(0,(startX-x0)/Pitch-1);
                int end=Math.Min(Columns,(right-1-x0)/Pitch+2);
                if(first>=end)continue;
                for(int j=Math.Max(0,row-1);j<=Math.Min(Rows-1,row+1);j++)
                    Array.Clear(widths,j*Columns+first,end-first);
            }
        }
        for (int level = 0; level < Levels; level++)
        {
            int start = level * widths.Length;
            var table = weights[level];
            for (int i = 0; i < widths.Length; i++)
                Mask[start + i] = table[widths[i]];
        }
        lastView = view;
        lastScene = scene;
        lastActors = actors;
        return true;
    }

    void ReadDepth(Scene scene, Cutout[] actors, int x0, int y0)
    {
        // The visible surface includes the cliff face, a plank, or the
        // water plane itself. The mirrored scenery is not a second surface.
        int x1 = Math.Max(0, x0), x2 = Math.Min(scene.W, x0 + stride);
        int y1 = Math.Max(0, y0), y2 = Math.Min(scene.H, y0 + Rows * Pitch);
        if (x1 != x0 || x2 != x0 + stride || y1 != y0 || y2 != y0 + Rows * Pitch)
            Array.Fill(heights, float.NegativeInfinity);
        if (x1 >= x2 || y1 >= y2) return;
        for (int y = y1; y < y2; y++)
            Array.Copy(scene.Height, y * scene.W + x1, heights, (y - y0) * stride + x1 - x0, x2 - x1);

        // Resolve the nearest opaque surface just as Scene.Pick does, but
        // visit each silhouette once even when a whole herd is on screen.
        foreach (var actor in actors)
        {
            int left = actor.X - actor.Width / 2;
            int right = Math.Min(left + actor.Width, x2), end = Math.Min(actor.Y, y2);
            for (int y = Math.Max(actor.Y - actor.Top, y1); y < end; y++)
            {
                float z = scene.ActorHeight(actor, y);
                int row = (y - y0) * stride - x0;
                for (int x = Math.Max(left, x1); x < right; x++)
                    if (z > heights[row+x] && actor.Covers(x,y)) heights[row+x] = z;
            }
        }
    }
}
