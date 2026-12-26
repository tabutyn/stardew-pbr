namespace StardewPBR;

// Publish geometry, capture coordinates and the first light field together.
// Only the main thread advances this queue. Workers own isolated CPU data.
internal sealed record LiveScene(Lighting Renderer,LightWindow First)
{
    public static LiveScene Prepare(Frame frame,View view,Sky sky,float seconds,bool fishing,Cutout[] actors)
    {
        var renderer=new Lighting(new Scene(frame));
        var window=new LightWindow(view.Width,view.Height)
            { View=view,Sky=sky,Seconds=seconds,Fishing=fishing,Actors=actors };
        renderer.PrepareLive(window);
        return new(renderer,window);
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
    public bool Present()
    {
        if(next is not {IsCompleted:true} task)return false;
        next=null;
        Active=task.GetAwaiter().GetResult();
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
