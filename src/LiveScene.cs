namespace StardewPBR;

// Publish geometry, capture coordinates and the first light field together.
// Only the main thread advances this queue. Workers own isolated CPU data.
internal sealed record LiveScene(Lighting Renderer,LightWindow First)
{
    public static LiveScene Prepare(Frame frame,View view,Sky sky,float seconds,bool fishing,Cutout[] actors)
    {
        return PrepareField(new Lighting(new Scene(frame)),view,sky,seconds,fishing,actors);
    }

    internal static LiveScene PrepareField(Lighting renderer,View view,Sky sky,float seconds,bool fishing,Cutout[] actors)
    {
        var window=new LightWindow(view.Width,view.Height)
            { View=view,Sky=sky,Seconds=seconds,Fishing=fishing,Actors=actors };
        if(view.CursorLight)
        {
            var contact=renderer.Scene.Pick(view.LampX,view.LampY,actors);
            window.RequestedLantern=LanternMotion.FindSpace(renderer.Scene,renderer.Scene.LanternTarget(contact));
        }
        renderer.PrepareLive(window);
        return new(renderer,window);
    }
}

// Keep the lamp and lens on a single world pixel when a menu takes
// over the pointer. A new location gets its own target. A camera cut
// must never carry a point outside the visible scene into the lens.
internal struct WorldPointer
{
    (int X,int Y)? held;

    public (int X,int Y) Read(int left,int top,int width,int height,int mouseX,int mouseY,bool menu)
    {
        if(!menu)held=(left+mouseX,top+mouseY);
        else if(held is not { } p || (uint)(p.X-left)>=width || (uint)(p.Y-top)>=height)
            held=(left+width/2,top+height/2);
        var target=held.Value;
        return (target.X-left,target.Y-top);
    }
}

// A reversible comparison. Native artwork remains live under the two
// blend passes. Repeated Q presses change direction at the current mix.
internal struct GraphicsFade
{
    internal const double Duration=.32;
    double last,original;
    bool started,diagnostic;
    internal float Strength=>1-(float)(original*original*(3-2*original));
    internal void Snap(DisplayMode mode,double now)
    {
        original=mode==DisplayMode.Original?1:0;
        started=true;
        last=now;
    }
    internal DisplayMode Advance(DisplayMode target,double now)
    {
        double step=started?Math.Clamp(now-last,0,.05)/Duration:0;
        last=now;
        started=true;
        // A diagnostic is replaced directly. Avoid a flash of the RGB
        // pass between a material channel and the Original endpoint.
        bool wasDiagnostic=diagnostic;
        diagnostic=target is not (DisplayMode.Original or DisplayMode.Lit);
        if(wasDiagnostic || diagnostic)original=target==DisplayMode.Original?1:0;
        else original=Math.Clamp(original+(target==DisplayMode.Original?step:-step),0,1);
        return target==DisplayMode.Original && original<1?DisplayMode.Lit:target;
    }
}

// Match both GPU passes to the same monotonic exposure. Start with the
// native image at a new destination or after an uncovered camera jump.
// A normal refresh never drops the old view and must not restart the fade.
internal struct SceneExposure
{
    // The event director controls input and camera movement, but its map
    // still passes through the normal world renderer. Exclude standalone
    // minigame and overnight screens that have no world to light.
    public static bool WorldCamera(bool minigame,bool overnight,bool scripted)=>
        !minigame && (!overnight || scripted);

    public static bool Directed(bool scripted,bool playerControl)=>scripted && !playerControl;

    const double Duration=.20;
    double elapsed,last;
    bool started;

    public void Prime() => elapsed=Duration;

    public float Advance(double now)
    {
        if(started)elapsed+=Math.Clamp(now-last,0,.05);
        started=true;
        last=now;
        float t=(float)Math.Min(1,elapsed/Duration);
        return t*t*(3-2*t);
    }

    // The source light field carries a border for movement between frames.
    // Only the part of the viewport inside the map needs coverage.
    public static bool Covers(View field,MapWindow area,int mapWidth,int mapHeight,
        int x,int y,int width,int height)
    {
        int l=Math.Max(0,x),r=Math.Min(mapWidth,x+width);
        int t=Math.Max(0,y),b=Math.Min(mapHeight,y+height);
        int ax=(area.X+field.X)*4,ay=(area.Y+field.Y)*4;
        return l<r && t<b && ax<=l && ay<=t && ax+field.Width*4>=r && ay+field.Height*4>=b;
    }
}

internal sealed class SceneSwap
{
    Task<LiveScene>? next;
    public LiveScene? Active { get; private set; }
    public bool Building=>next!=null;
    public bool Ready=>next is {IsCompleted:true};
    public void Stage(Task<LiveScene> replacement)
    {
        if(Building)throw new InvalidOperationException("Scene refresh already pending.");
        next=replacement;
    }
    public void AwaitFirst()
    {
        if(Active==null && next is {IsCompleted:false} first)
        {
            // Present owns result validation and publishes the matching
            // object snapshot. This only synchronizes the first draw.
            try {first.GetAwaiter().GetResult();}
            catch when(first.IsCompleted){ }
        }
    }
    // A completed worker can be many camera steps behind. Keep the
    // current renderer, actor bindings and lens until the new field is
    // usable. A cut beyond the captured map needs a fresh capture.
    internal bool Cover(int width,int height,int x,int y,int w,int h,DisplayMode mode,
        Func<MapWindow,View> current)
    {
        if(next is not {IsCompleted:true} task)return false;
        // A failed refresh must release its slot before the caller retries.
        if(!task.IsCompletedSuccessfully)next=null;
        var live=task.GetAwaiter().GetResult();
        var first=live.First;
        var area=live.Renderer.Scene.Frame.Area;
        bool Covers(View v)=>SceneExposure.Covers(v,area,width,height,x,y,w,h);
        if(first.View.Mode==mode && Covers(first.View))return true;
        var view=current(area);
        if(!Covers(view))
        {
            next=null;
            return false;
        }
        // Reuse the unpublished scene. No game reads on the worker.
        next=Task.Run(()=>LiveScene.PrepareField(live.Renderer,view,first.Sky!.Value,
            first.Seconds,first.Fishing,first.Actors));
        return false;
    }

    public bool Present(Action<Frame>? bind=null)
    {
        if(next is not {IsCompleted:true} task)return false;
        next=null;
        var replacement=task.GetAwaiter().GetResult();
        bind?.Invoke(replacement.Renderer.Scene.Frame);
        Active=replacement;
        return true;
    }
    public Task? Clear()
    {
        var old=next;
        next=null;
        Active=null;
        return old;
    }
}
