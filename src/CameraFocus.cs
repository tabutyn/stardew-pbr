using System.Numerics;

namespace StardewPBR;

// Project onto the plane through the farmer perpendicular to the central
// ray (0,1,1). In screen coordinates y = Y-Z, depth = (Y+Z)/sqrt(2).
// Build the aperture in lens space before the art camera's sqrt(2)
// vertical stretch.
// Off-axis parallel projection keeps the entire focal plane registered.
internal static class CameraFocus
{
    public const int Side = 4;
    public const int Views = Side * Side;
    public const float RadiusDegrees = .45f;
    static readonly float Radius = MathF.Tan(RadiusDegrees * MathF.PI / 180f);
    static readonly Vector2[] ring = MakeSamples(false), grid = MakeSamples(true);

    static Vector2[] MakeSamples(bool square)
    {
        var result = new Vector2[Views];
        for (int i = 0; i < Views; i++)
        {
            // A quarter-step rotation gives sixteen distinct shifts along
            // each screen axis, even for perfectly horizontal fences.
            float angle = MathF.Tau * (i + .25f) / Views;
            // The four grid coordinates -3,-1,1,3 have mean square 5.
            // Match mean squared radius so the comparison isolates layout.
            Vector2 offset = square
                ? new Vector2(2*(i%Side)-3, 2*(i/Side)-3) / MathF.Sqrt(10)
                : new Vector2(MathF.Cos(angle),MathF.Sin(angle));
            result[i] = offset * new Vector2(Radius / MathF.Sqrt(2),Radius);
        }
        return result;
    }

    public static Vector2 Slope(int index, bool square = false) => (square ? grid : ring)[index];

    // For displacements smaller than one source sample (two game pixels),
    // mix in the full-resolution centre pixel. Carry this amount with the
    // projecting surface so even a focused background can receive a soft edge.
    public static uint Coverage(float depth)
    {
        float t = MathF.Min(1,MathF.Abs(depth) * (Radius / 2f));
        return (uint)(255f * t + .5f) * 0x01010101u;
    }
    public static float Depth(Vector3 p) => 4 * (p.Y + p.Z);
}

// View origin in game pixels relative to the captured map section. Keep
// sub-texel camera movement instead of snapping the viewport to a tile.
internal readonly record struct FocusView(int X, int Y, Vector3 Subject, Cutout? Farmer=null)
{
    // Some pickup and transition poses emit no farmer quad. Continue to
    // focus on the actual feet, without inventing an opaque silhouette.
    public static bool TryAnchor(Scene scene,int x,int y,int fx,int fy,out FocusView view)
    {
        view=default;
        if((uint)fx>=scene.W || fy<1 || fy>scene.H)return false;
        float z=scene.Terrain?.Support(fx,fy)??0;
        view=new(x,y,new Vector3(fx,fy+z,z+14));
        return true;
    }

    public static bool TryTrack(Scene scene, Cutout[] actors, int x, int y, int width, int height, out FocusView view)
    {
        view=default;
        foreach(var actor in actors)
        {
            if(!actor.IsFarmer || actor.Top==0)continue;
            int fx=actor.AnchorX, fy=actor.AnchorY;
            if((uint)fx>=scene.W || fy<1 || fy>scene.H || fx*4<x || fx*4>=x+width ||
                actor.Y*4<=y || (actor.Y-actor.Top)*4>=y+height)continue;
            if(!TryAnchor(scene,x,y,fx,fy,out view))continue;
            view=view with { Farmer=actor };
            return true;
        }
        return false;
    }
}

// Interleaved position and UV, shared by the GPU and headless camera tests.
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
internal readonly record struct LensVertex(Vector3 Position, Vector2 UV, uint Tint);

internal sealed class ApertureMap
{
    readonly int width, height;
    readonly float u, v;
    readonly record struct Run(int End, float Depth);
    Run[] previous, current;
    Scene? lastScene;
    Cutout[]? lastActors;
    FocusView lastView;
    LensVertex[] vertices = new LensVertex[16384];
    public int Count { get; private set; }
    public LensVertex[] Vertices => vertices;
    public float Range { get; private set; }

    public ApertureMap(int width, int height)
    {
        this.width = width;
        this.height = height;
        u = 1f / width;
        v = 1f / height;
        previous = new Run[width + 1];
        current = new Run[width + 1];
    }

    // A lit world is rendered only once. Compress the visible depth field
    // into horizontal spans on the source pixel grid. Split rows and columns
    // at moving sprite edges, even between two of the 4x4 source pixels.
    public bool Update(Scene scene, Cutout[] actors, FocusView view)
    {
        if (ReferenceEquals(scene,lastScene) && ReferenceEquals(actors,lastActors) && lastView==view)
            return false;
        Count = 0;
        Range = 1;
        float focus = CameraFocus.Depth(view.Subject);
        previous[0] = new Run(width,0);
        for (int top = 0; top < height;)
        {
            int screenY = top + view.Y;
            int y = screenY >> 2;
            int bottom = Math.Min(height, top + 4 - (screenY & 3));
            int first = width, last = 0;
            foreach (var a in actors)
            {
                int local = screenY - a.OffsetY - (a.Y - a.Top) * 4;
                if (local >= 4 * a.Top || local <= -4) continue;
                bottom = Math.Min(bottom,top + 4 - (local & 3));
                int left = (a.X - a.Width / 2) * 4 + a.OffsetX - view.X;
                first = Math.Min(first,left);
                last = Math.Max(last,left + 4*a.Width);
            }
            int n = 0;
            for (int left = 0; left < width;)
            {
                int screenX = left + view.X;
                int x = screenX >> 2;
                int right = Math.Min(width, left + 4 - (screenX & 3));
                float d = 0;
                if ((uint)x < scene.W && (uint)y < scene.H)
                {
                    float z = scene.Height[x + y * scene.W];
                    bool farmer = false;
                    if (left < first) right = Math.Min(right,first);
                    else if (left < last)
                    {
                        foreach (var a in actors)
                        {
                            int ay = (screenY - a.OffsetY) >> 2;
                            if ((uint)(a.Y - ay - 1) >= a.Top) continue;
                            int ax = screenX - a.OffsetX;
                            right = Math.Min(right, left + 4 - (ax & 3));
                            if (!a.Covers(ax >> 2,ay)) continue;
                            float h = scene.ActorHeight(a,ay);
                            if (h <= z) continue;
                            z = h;
                            farmer = a.IsFarmer;
                        }
                    }
                    // Keep only visible farmer pixels on the convergence
                    // plane. An intervening canopy still moves across them.
                    if (!farmer) d = y * 4 + 2 + 8 * z - focus;
                }
                // Merge adjacent samples whose projected edges would
                // differ by less than 1/16 of a screen pixel. Never widen
                // the focused silhouette or bridge the focal plane.
                if (n != 0)
                {
                    float prior = current[n-1].Depth;
                    if (MathF.Abs(d-prior) < 3.5f && d*prior > 0) d = prior;
                }
                if (n == 0 || d != current[n-1].Depth) n++;
                current[n-1] = new Run(right,d);
                left = right;
            }
            Join(previous,current,top);
            float prev = 0;
            for (int i = 0, left = 0; i < n; i++)
            {
                var (right,d) = current[i];
                Range = MathF.Max(Range,MathF.Abs(d));
                Side(left,top,bottom,prev,d);
                Quad(new(left,top,d), new(right,top,d), new(left,bottom,d), new(right,bottom,d),
                    new(left*u,top*v),new(right*u,bottom*v));
                prev = d;
                left = right;
            }
            Side(width,top,bottom,prev,0);
            (previous,current) = (current,previous);
            top = bottom;
        }
        current[0] = new Run(width,0);
        Join(previous,current,height);
        lastScene = scene;
        lastActors = actors;
        lastView = view;
        return true;
    }

    // Connect depth discontinuities with edge-on faces. They have zero
    // area in the central view. As a silhouette moves, fill newly exposed
    // pixels with the last visible texel on the far side of the edge.
    // At the viewport boundary the sampler clamps to the nearest texel.
    void Join(Run[] above, Run[] below, int y)
    {
        for (int a=0,b=0,left=0; left < width;)
        {
            var (endA,da) = above[a];
            var (endB,db) = below[b];
            int right = Math.Min(endA,endB);
            if (da != db)
            {
                float t = (y + (da < db ? -.5f : .5f)) * v;
                Quad(new(left,y,da), new(right,y,da), new(left,y,db), new(right,y,db),
                    new(left*u,t),new(right*u,t));
            }
            if (right == endA) a++;
            if (right == endB) b++;
            left = right;
        }
    }

    void Side(int x, int top, int bottom, float da, float db)
    {
        if (da == db) return;
        float s = (x + (da < db ? -.5f : .5f)) * u;
        Quad(new(x,top,da), new(x,top,db), new(x,bottom,da), new(x,bottom,db),
            new(s,top*v),new(s,bottom*v));
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 start, Vector2 end)
    {
        if (Count == vertices.Length) Array.Resize(ref vertices, Count*2);
        uint weight = CameraFocus.Coverage(MathF.Max(MathF.Abs(a.Z),MathF.Abs(d.Z)));
        vertices[Count++] = new(a,start,weight);
        vertices[Count++] = new(b,new(end.X,start.Y),weight);
        vertices[Count++] = new(c,new(start.X,end.Y),weight);
        vertices[Count++] = new(d,end,weight);
    }
}
