using System.Numerics;

namespace StardewPBR;

// Project onto the plane through the cursor hit perpendicular to the
// central ray. Use lens space before the art camera's vertical stretch.
// Off-axis parallel projection keeps the entire focal plane registered.
internal static class CameraFocus
{
    public const int Side = 4;
    public const int Views = Side * Side;
    public const float RadiusDegrees = .35f;
    static readonly float Radius = MathF.Tan(RadiusDegrees*MathF.PI/180);
    internal static readonly float FullCoverage = 2/Radius;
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
            result[i] = offset * new Vector2(1 / MathF.Sqrt(2),1);
        }
        return result;
    }

    public static Vector2 Slope(int index, bool square = false, Reconstruction calibration=default)
    {
        var slope=(square?grid:ring)[index]*Radius;
        if(calibration.Calibrated)slope.Y*=MathF.Sqrt(2);
        return slope;
    }

    // For displacements smaller than one source sample (two game pixels),
    // mix in the full-resolution centre pixel. Carry this amount with the
    // projecting surface so even a focused background can receive a soft edge.
    public static uint Coverage(float depth)
    {
        float t = MathF.Min(1,MathF.Abs(depth) * (Radius / 2f));
        return (uint)(255f * t + .5f) * 0x01010101u;
    }
    public static float Depth(Vector3 p,Reconstruction calibration=default)=>calibration.Calibrated
        ?4*1.22474487139f*(p.Y+p.Z/3):4*(p.Y+p.Z);

    internal static float SourceDepth(float row,float height,Reconstruction calibration)=>
        calibration.Calibrated?4*1.22474487139f*(row+height*(4f/3)):4*((row+height)+height);

    // Use one depth when the source surfaces project to virtually
    // the same place in every camera. Compare to the original run,
    // never the preceding texel, so long slopes cannot accumulate error.
    internal static bool SameRun(float a,float b)
    {
        if(a*b<=0)return false;
        float diff=MathF.Abs(a-b);
        if(diff<3.5f)return true;
        if(diff>=28)return false;
        float near=MathF.Min(MathF.Abs(a),MathF.Abs(b));
        return near>=FullCoverage || (near>=16 && diff<14);
    }
}

internal struct FocusDistance
{
    const double HalfLife=.12;
    double? previousTime;
    float current;
    internal float Target {get;private set;}

    internal float Approach(float target,double time)
    {
        Target=target;
        if(previousTime is not double previous)
        {
            previousTime=time;
            return current=target;
        }
        // World preparation and drawing can both sample the same frame.
        // Only spend elapsed time once, and don't jump after a long pause.
        double elapsed=time-previous;
        if(elapsed<=0)return current;
        previousTime=time;
        float remaining=target-current;
        if(Math.Abs(remaining)<=.05f)return current=target;
        float step=(float)(1-Math.Pow(.5,Math.Min(elapsed,.1)/HalfLife));
        return current+=remaining*step;
    }
}

// View origin in game pixels relative to the captured map section. Keep
// sub-texel camera movement instead of snapping the viewport to a tile.
internal readonly record struct FocusView(int X, int Y, Vector3 Subject,float? Distance=null)
{
    internal float Depth(Reconstruction calibration)=>Distance??CameraFocus.Depth(Subject,calibration);

    // Reuse the exact sprite offsets, occlusion and height at the lens sample.
    // The cursor is in game pixels. X and Y already include the capture origin.
    public static FocusView AtCursor(Scene scene,Cutout[] actors,int x,int y,int mouseX,int mouseY,ActorCoverage? coverage=null)
    {
        int px=Math.Clamp(x+mouseX,0,scene.W*4-1),py=Math.Clamp(y+mouseY,0,scene.H*4-1);
        int end=4;
        var (z,row)=Sample(scene,actors,px,py,ref end,coverage);
        return new(x,y,new Vector3((px>>2)+.5f,row+z,z));
    }

    // Scripted shots can pan away from the player. Work in the captured
    // map's coordinates, independent of the cursor, viewport and occluders.
    internal static FocusView AtFarmer(Scene scene,ReadOnlySpan<Cutout> actors,int x,int y,float footX,float footY)
    {
        Cutout? player=null;
        float nearest=float.PositiveInfinity;
        foreach(var pose in actors)
        {
            if(!pose.IsFarmer || pose.IsHeldTool || pose.IsCarried || pose.Top==0)continue;
            float d=Vector2.DistanceSquared(new(footX,footY),new(pose.AnchorX,pose.AnchorY));
            if(d>=nearest)continue;
            nearest=d;
            player=pose;
        }
        if(player!=null)
        {
            // Choose a painted torso texel, even when the center falls in
            // a hole in the animation. Use the same depth as the lens map.
            int cx=player.X,cy=player.Y-(player.Top+1)/2;
            int best=int.MaxValue;
            Vector3 subject=default;
            for(int row=player.Y-player.Top;row<player.Y;row++)
            for(int col=player.Left;col<player.Left+player.Width;col++)
            {
                int d=(col-cx)*(col-cx)+(row-cy)*(row-cy);
                if(d>=best || !player.Covers(col,row))continue;
                float z=scene.ActorHeight(player,col,row);
                subject=new(col+.5f+player.OffsetX*.25f,row+.5f+player.OffsetY*.25f+z,z);
                best=d;
            }
            if(best!=int.MaxValue)return new(x,y,subject);
        }
        // A hidden or off-camera actor has no draw packet. Keep their actual
        // map position and estimate chest height above the supporting floor.
        float floor=scene.FootSupport(Math.Clamp((int)footX,0,scene.W-1),Math.Clamp((int)footY,1,scene.H));
        return new(x,y,new(footX,footY+floor,floor+14));
    }

    // Also return the distance to the next actor texel boundary. A single
    // source pixel can straddle two frame pixels as an actor moves.
    internal static (float Height,float Row) Sample(Scene scene,ReadOnlySpan<Cutout> actors,int px,int py,ref int span,ActorCoverage? coverage=null)
    {
        int index=(py>>2)*scene.W+(px>>2);
        float z=coverage?.CameraHeight(index)??scene.Height[index], row=(py>>2)+.5f;
        foreach(var actor in actors)
        {
            int ay=(py-actor.OffsetY)>>2;
            if((uint)(actor.Y-ay-1)>=actor.Top)continue;
            int ax=px-actor.OffsetX;
            span=Math.Min(span,4-(ax&3));
            if(!actor.Covers(ax>>2,ay))continue;
            float height=scene.ActorHeight(actor,ax>>2,ay);
            if(height<=z)continue;
            z=height;
            row=ay+.5f+actor.OffsetY*.25f;
        }
        return (z,row);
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
    MenuRelief? lastMenu;
    int menuVersion;
    float menuFocus;
    // A four-pixel sprite texel can split a terrain texel as the farmer
    // walks. Rasterize just the active row in game pixels. Preserve draw
    // order on ties, then compare to terrain as in FocusView.Sample.
    internal sealed class SpriteRow
    {
        readonly float[] heights, rows;
        int first,last;
        public SpriteRow(int width)
        {
            heights=new float[width];
            rows=new float[width];
        }

        public int Build(Scene scene,ReadOnlySpan<Cutout> actors,int x,int y,int step)
        {
            first=heights.Length;
            last=0;
            foreach(var a in actors)
            {
                int local=y-a.OffsetY-(a.Y-a.Top)*4;
                if(local>=4*a.Top || local<=-4)continue;
                step=Math.Min(step,4-(local&3));
                if(local<0)continue;
                int left=a.Left*4+a.OffsetX-x;
                int right=left+4*a.Width;
                if(right<=0 || left>=heights.Length)continue;
                if(first>=last)Array.Fill(heights,float.NegativeInfinity);
                first=Math.Min(first,Math.Max(0,left));
                last=Math.Max(last,Math.Min(heights.Length,right));
                int ay=(y-a.OffsetY)>>2;
                float row=ay+.5f+a.OffsetY*.25f;
                float support=scene.ActorSupport(a);
                for(int start=left,ax=a.Left;start<right;start+=4,ax++)
                {
                    if(!a.Covers(ax,ay))continue;
                    float z=a.LocalHeight(ax,ay)+support;
                    int end=Math.Min(start+4,heights.Length);
                    for(int px=Math.Max(0,start);px<end;px++)
                    {
                        if(z<=heights[px])continue;
                        heights[px]=z;
                        rows[px]=row;
                    }
                }
            }
            return step;
        }

        // A flat floor or shelf can span hundreds of equal samples.
        // Skip only identical heights, stopping at a subpixel sprite edge
        // or the map edge before merging any approximate depth spans.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal (float Height,float Row) Surface(Scene scene,int x,int y,int origin,int left,ref int right,ActorCoverage? faded=null)
        {
            int index=y*scene.W+x;
            float z=faded?.CameraHeight(index)??scene.Height[index];
            float row=y+.5f;
            if(left<first || left>=last)
            {
                int limit=Math.Min(left<first?first:heights.Length,scene.W*4-origin);
                int end=x+1;
                while(end*4-origin<limit && (faded?.CameraHeight(index+1)??scene.Height[index+1])==z){end++;index++;}
                right=Math.Min(limit,end*4-origin);
                return (z,row);
            }
            float top=heights[left];
            if(top>z){z=top;row=rows[left];}
            for(int px=left+1;px<right;px++)
            {
                if(heights[px]==top && (top==float.NegativeInfinity || rows[px]==rows[left]))continue;
                right=px;
                break;
            }
            return (z,row);
        }
    }

    readonly SpriteRow sprites;
    FocusView lastView;
    int lastFade;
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
        sprites = new SpriteRow(width);
        previous = new Run[width + 1];
        current = new Run[width + 1];
    }

    // A lit world is rendered only once. Compress the visible depth field
    // into horizontal spans on the source pixel grid. Split rows and columns
    // at moving sprite edges, even between two of the 4x4 source pixels.
    public bool Update(Scene scene, Cutout[] actors, FocusView view, ActorCoverage? coverage=null)
    {
        var calibration=scene.Frame.Reconstruction;
        int fade=coverage?.FadeVersion??0;
        var faded=coverage?.Fading==true?coverage:null;
        if (lastFade==fade && ReferenceEquals(scene,lastScene) && PoseSnapshot.Same(lastActors,actors) && lastView.X==view.X && lastView.Y==view.Y &&
            lastView.Depth(calibration)==view.Depth(calibration))
            return false;
        BeginMesh();
        float focus = view.Depth(calibration);
        for (int top = 0; top < height;)
        {
            int screenY = top + view.Y;
            int y = screenY >> 2;
            int bottom = Math.Min(height, top + 4 - (screenY & 3));
            int start = view.X>>2;
            var aligned = coverage==null ? default :
                coverage.AlignedRow(scene,actors,start,y,(view.X+width+3)>>2);
            if(aligned.IsEmpty)bottom = top + sprites.Build(scene,actors,view.X,screenY,bottom-top);
            int n = 0;
            for (int left = 0; left < width;)
            {
                int screenX = left + view.X;
                int x = screenX >> 2;
                int right = Math.Min(width, left + 4 - (screenX & 3));
                float d = 0;
                if(!aligned.IsEmpty)
                {
                    float z=aligned[x-start];
                    int end=x-start+1;
                    while(end<aligned.Length && aligned[end]==z)end++;
                    right=Math.Min(width,(end+start)*4-view.X);
                    d=CameraFocus.SourceDepth(y+.5f,z,calibration)-focus;
                }
                else if ((uint)x < scene.W && (uint)y < scene.H)
                {
                    var (z,row) = sprites.Surface(scene,x,y,view.X,left,ref right,faded);
                    d = CameraFocus.SourceDepth(row,z,calibration)-focus;
                }
                // Keep focus and depth discontinuities. At full blur the
                // ring offsets may differ by under 1/4 of a game pixel.
                if (n != 0)
                {
                    float prior = current[n-1].Depth;
                    if (CameraFocus.SameRun(d,prior)) d = prior;
                }
                if (n == 0 || d != current[n-1].Depth) n++;
                current[n-1] = new Run(right,d);
                left = right;
            }
            MeshRow(top,bottom,n);
            top = bottom;
        }
        EndMesh();
        lastFade=fade;
        lastScene = scene;
        PoseSnapshot.Store(ref lastActors,actors);
        lastView = view;
        lastMenu=null;
        return true;
    }

    internal bool UpdateMenu(MenuRelief menu,float focus)
    {
        if(lastMenu==menu && menuVersion==menu.Version && menuFocus==focus)return false;
        lastMenu=menu;
        menuVersion=menu.Version;
        menuFocus=focus;
        lastScene=null;
        BeginMesh();
        for(int row=0;row<menu.Height;row++)
        {
            int n=0;
            for(int col=0;col<menu.Width;col++)
            {
                float depth=menu.DepthAt(col,row,focus);
                if(n!=0 && CameraFocus.SameRun(depth,current[n-1].Depth))depth=current[n-1].Depth;
                if(n==0 || depth!=current[n-1].Depth)n++;
                current[n-1]=new(Math.Min(width,(col+1)*menu.Step),depth);
            }
            MeshRow(row*menu.Step,Math.Min(height,(row+1)*menu.Step),n);
        }
        EndMesh();
        return true;
    }

    void BeginMesh()
    {
        Count=0;
        Range=1;
        previous[0]=new(width,0);
    }

    void EndMesh()
    {
        current[0]=new(width,0);
        Join(previous,current,height);
    }

    void MeshRow(int top,int bottom,int count)
    {
        Join(previous,current,top);
        float prior=0;
        for(int i=0,left=0;i<count;i++)
        {
            var (right,depth)=current[i];
            Range=MathF.Max(Range,MathF.Abs(depth));
            Side(left,top,bottom,prior,depth);
            Quad(new(left,top,depth),new(right,top,depth),new(left,bottom,depth),new(right,bottom,depth),
                new(left*u,top*v),new(right*u,bottom*v));
            prior=depth;
            left=right;
        }
        Side(width,top,bottom,prior,0);
        (previous,current)=(current,previous);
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
