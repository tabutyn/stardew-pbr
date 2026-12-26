using System.Numerics;

namespace StardewPBR;

internal static class ContinuityTests
{
    public static void Run(Action<bool,string> check)
    {
        const int w=64,h=64;
        var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),
            Area:new MapWindow(0,0,w,h));
        var actor=new Cutout(20,46,8,24){IsFarmer=true};
        actor.Paint(20,33);
        var actors=new[]{actor};
        var view=new View(0,0,w,h,36,24);
        var sky=Sky.At(780,1100,1200,0,0);
        LiveScene Make(Frame f,Sky illumination)=>LiveScene.Prepare(f,view,illumination,1,false,actors);
        var queue=new SceneSwap();
        var a=Make(frame,sky);
        queue.Stage(Task.FromResult(a));
        check(queue.Present() && !queue.Building && queue.Active==a &&
            a.First.Source==a.Renderer.Scene.Pick(36,24,actors).Light && a.First.Lamp.Max()>0,
            "first destination scene arrives with the lantern already lit");
        a.Renderer.ComposeLive(a.First,actors);
        var previous=(uint[])a.First.Scale.Clone();
        var refresh=new TaskCompletionSource<LiveScene>();
        queue.Stage(refresh.Task);
        var lens=new ApertureMap(4*w,4*h);
        bool continuous=true;
        for(int i=0;i<12;i++)
        {
            if(queue.Present() || queue.Active!=a){continuous=false;break;}
            var scene=queue.Active.Renderer.Scene;
            var pose=i%2==0?actors:Array.Empty<Cutout>();
            if(!FocusView.TryTrack(scene,pose,0,0,w*4,h*4,out var focus) &&
                !FocusView.TryAnchor(scene,0,0,20,46,out focus))continuous=false;
            lens.Update(scene,pose,focus);
            a.Renderer.ComposeLive(a.First,pose);
            continuous &= lens.Count>0 && focus.Subject==new Vector3(20,46,14) &&
                (focus.Farmer==null)==(pose.Length==0) && a.First.Lamp.Max()>0;
        }
        check(continuous && queue.Building,"a pickup can hide and restore the farmer without losing lens depth or the live lamp");
        check(!FocusView.TryAnchor(a.Renderer.Scene,0,0,-1,46,out _) &&
              !FocusView.TryAnchor(a.Renderer.Scene,0,0,20,h+1,out _),
            "a missing pose cannot focus on an invalid location in the previous map");
        var b=Make(frame with {Torches=new[]{new Vector2(10,34)}},sky);
        refresh.SetResult(b);
        check(queue.Active==a && queue.Present() && queue.Active==b && !queue.Present(),
            "item refresh publishes the complete replacement exactly once at the next frame");
        b.Renderer.ComposeLive(b.First,actors);
        check(!b.First.Scale.SequenceEqual(previous) && b.First.Lamp.Max()>0,
            "changing a torch updates illumination without an intermediate unlit window");
        queue.Stage(Task.FromException<LiveScene>(new ArgumentException("bad replacement")));
        bool reported=false;
        try {queue.Present();}catch(ArgumentException){reported=true;}
        check(reported && queue.Active==b && !queue.Building,"failed refresh keeps the last playable scene");
        var late=new TaskCompletionSource<LiveScene>();
        queue.Stage(late.Task);
        var old=queue.Clear();
        var room=Make(frame with {Area=new MapWindow(16,32,w,h)},Sky.Interior);
        queue.Stage(Task.FromResult(room));
        late.SetResult(a);
        check(old==late.Task && queue.Active==null && queue.Present() && queue.Active==room &&
            room.Renderer.Scene.Frame.Area.X==16 && !queue.Present(),
            "late outdoor work cannot replace the indoor scene after a warp");
        room.Renderer.ComposeLive(room.First,actors);
        check(room.First.Lamp.Max()>0 && room.First.Ambient==Sky.Interior.Ambient &&
            Sky.Interior.Beam==Vector3.Zero && Sky.Interior.Rain==0,
            "a room keeps local illumination without outdoor weather or sunlight");
    }
}
