using System.Numerics;

namespace StardewPBR;

// Residency is quantized in map space. The view determines demand only.
// Positions and pitches come from the map lattice, including in orbit.
internal readonly record struct ProbeRegion(int Left,int Top,int Right,int Bottom)
{
    internal int Width=>Right-Left;
    internal int Height=>Bottom-Top;
    internal bool Contains(int x,int y)=>x>=Left && x<Right && y>=Top && y<Bottom;
    internal Vector4 Bounds=>new(Left,Top,Right,Bottom);
    // Native art covers four display pixels per game pixel. Reserve
    // daylight and reflection contacts for the widest normal zoom even
    // while the final camera is displaying a smaller crop. Keep the same
    // 32-pixel guard (plus rounding) used by LiveLighting.Current.
    internal const int ViewPadding=66;
    internal static View Widest(View current,int mapW,int mapH,int viewportW,int viewportH,float zoom)
    {
        int Extent(int screen,int drawn,int limit)
        {
            // Round away subpixel jitter in the native viewport at fractional zoom.
            int display=(int)MathF.Round(screen*zoom/8)*8;
            int wide=(display+2)/3+ViewPadding; // 4 * 0.75
            return Math.Clamp(wide,drawn,limit);
        }
        int w=Extent(viewportW,current.Width,mapW),h=Extent(viewportH,current.Height,mapH);
        return current with {
            X=Math.Clamp(current.X-(w-current.Width)/2,0,mapW-w),
            Y=Math.Clamp(current.Y-(h-current.Height)/2,0,mapH-h),Width=w,Height=h};
    }
    internal static ProbeRegion For(ProbeLattice grid,View v)
    {
        const int block=64,reach=144;
        int Edge(int value,int origin,int extent,bool upper)
        {
            int x=value+origin+(upper?reach+block-1:-reach);
            return Math.Clamp((int)Math.Floor(x/(double)block)*block-origin,0,extent);
        }
        int w=(int)grid.Span.X,h=(int)grid.Span.Y,x=(int)grid.MapOrigin.X,y=(int)grid.MapOrigin.Y;
        var rect=new ProbeRegion(Edge(v.X,x,w,false),Edge(v.Y,y,h,false),
            Edge(v.X+v.Width,x,w,true),Edge(v.Y+v.Height,y,h,true));
        return rect.Width>0 && rect.Height>0?rect:new(0,0,w,h);
    }
    // A sweep sees the sites pinned at its beginning. Just before its
    // successor completes, that footprint can be nearly two sweeps old.
    // Prefetch only residency. Origins and every node remain map-fixed.
    internal static ProbeRegion Ahead(ProbeLattice grid,View v,Vector2 direction,int reserve)
    {
        int steps=grid.Planes.Length;
        int still=Math.Min(reserve,Math.Max(144,2*steps+52));
        int forward=Math.Min(reserve,3*steps+144);
        // A turn can expose the old trailing edge while its return is
        // still fading. Keep one additional residency page on that edge
        // for large budgets, without growing the two cross-track sides.
        int trailing=reserve>288?144+64:144;
        bool stationary=direction==Vector2.Zero;
        int Pad(float d)=>Math.Max(0,(stationary?still:d>0?forward:d<0?trailing:144)-144);
        int left=Pad(-direction.X),top=Pad(-direction.Y);
        return For(grid,v with {X=v.X-left,Y=v.Y-top,Width=v.Width+left+Pad(direction.X),
            Height=v.Height+top+Pad(direction.Y)});
    }

    internal static ProbeRegion Demand(ProbeLattice grid,GpuFrame data)
    {
        if(data.ProbeView is {} v)return For(grid,v);
        if(data.Window is {} view)return For(grid,view);
        // Orbit and zoom already reconstructed the winning geometry. Bound
        // the footprint of those actual receivers, including rotated views.
        Vector2 lo=new(float.PositiveInfinity),hi=new(float.NegativeInfinity);
        if(data.Preview)
        for(int y=0;y<data.Height;y+=Math.Max(1,data.Height/40))
        for(int x=0;x<data.Width;x+=Math.Max(1,data.Width/40))
        {
            var p=data.Data[x+y*data.Width].Position;
            if(p.W==0)continue;
            Vector2 q=new(p.X,p.Y);
            lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);
        }
        if(hi.X>lo.X && hi.Y>lo.Y)
            return For(grid,new((int)lo.X,(int)lo.Y,(int)(hi.X-lo.X)+1,(int)(hi.Y-lo.Y)+1,0,0));
        return new(0,0,(int)grid.Span.X,(int)grid.Span.Y);
    }
    internal Vector4 Nodes(ProbeLattice g,int level)
    {
        var layer=g.Layers[level];
        var shift=g.Phase(level);
        Vector2 scale=new(layer.X/g.Span.X,layer.Y/g.Span.Y);
        var a=(new Vector2(Left,Top)-shift)*scale;
        var b=(new Vector2(Right,Bottom)-shift)*scale;
        // Include the parent taps needed to interpolate the last active row.
        return new(Math.Max(0,MathF.Floor(a.X)-1),Math.Max(0,MathF.Floor(a.Y)-1),
            Math.Min(layer.X,MathF.Ceiling(b.X)+1),Math.Min(layer.Y,MathF.Ceiling(b.Y)+1));
    }
}
