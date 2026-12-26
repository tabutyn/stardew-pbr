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
        var transition=new SceneExposure();
        var gains=Enumerable.Range(0,20).Select(i=>transition.Advance(60+i/60d)).ToArray();
        check(gains[0]==0 && Math.Abs(gains[6]-.5f)<.0001f && gains[^1]==1 &&
              gains.SequenceEqual(gains.OrderBy(x=>x)),
            "the lens and light fade in together from the first presented frame");
        transition=default;
        check(transition.Advance(5)==0 && transition.Advance(20)<.2f && transition.Advance(20.2)<.51f,
            "a loading pause cannot skip the exposure ramp");
        bool Visible(int x,int y,int width,int height)=>
            SceneExposure.Covers(view,new MapWindow(32,64,96,96),1024,1024,x,y,width,height);
        check(Visible(128,256,256,256) && Visible(140,264,244,248) &&
            !Visible(141,264,244,248) && !Visible(140,265,244,248) && !Visible(800,800,64,64),
            "a camera jump or partial stale window cannot display a detached light patch");
        check(SceneExposure.Covers(view,frame.Area,w*4,h*4,-96,-48,512,512),
            "an interior smaller than the screen still has a complete light field");
        check(!SceneExposure.Covers(view,frame.Area,512,512,32,0,w*4,h*4),
            "the edge of a cropped section is not the edge of the world");
        bool blend=true;
        foreach(var factor in new[]{Vector3.Zero,Vector3.One,new Vector3(.35f,.56f,.04f),new Vector3(2,1.25f,1.75f)})
        {
            Lighting.Encode(factor,Vector3.Zero,false,out uint rgba,out uint emission);
            float common=Math.Min(1,Math.Min(factor.X,Math.Min(factor.Y,factor.Z)));
            foreach(float opacity in gains)
            for(int c=0;c<3;c++)
            {
                float gain=1-opacity*(rgba>>24)/255f+opacity*((rgba>>(c*8))&255)/255f;
                float color=c==0?factor.X:c==1?factor.Y:factor.Z;
                float before=((int)(common*255)+(int)((color-common)*255))/255f;
                blend &= Math.Abs(gain-(1-opacity+opacity*before))<.00001f && (emission&0xffffff)==0;
            }
        }
        check(blend,"inverted gain keeps identity at zero, interpolates shadows and preserves full highlights");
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
            var focus=FocusView.AtCursor(scene,pose,0,0,36*4,24*4);
            lens.Update(scene,pose,focus);
            a.Renderer.ComposeLive(a.First,pose);
            continuous &= lens.Count>0 && focus.Subject==scene.Pick(36,24).Point && a.First.Lamp.Max()>0;
        }
        check(continuous && queue.Building,"a pickup can hide and restore the farmer without losing lens depth or the live lamp");
        check(FocusView.AtCursor(a.Renderer.Scene,actors,-12,24,1,999).Subject==
              a.Renderer.Scene.Pick(0,h-1).Point,
            "during a transition an off-map cursor stays on the current scene boundary");
        var b=Make(frame with {Torches=new[]{new Vector2(10,34)}},sky);
        refresh.SetResult(b);
        bool bound=false;
        check(queue.Active==a && queue.Present(updated=>{
                bound=ReferenceEquals(updated,b.Renderer.Scene.Frame) && queue.Active==a;
            }) && queue.Active==b && !queue.Present(),
            "item refresh publishes the complete replacement exactly once at the next frame");
        check(bound,"live items attach to the newly prepared frame before it becomes visible");
        queue.Stage(Task.FromResult(a));
        bool rejected=false;
        try {queue.Present(_=>throw new InvalidOperationException("could not bind"));}
        catch(InvalidOperationException){rejected=true;}
        check(rejected && queue.Active==b && !queue.Building,
            "a failed attachment leaves the entire active scene in place");
        b.Renderer.ComposeLive(b.First,actors);
        check(!b.First.Scale.SequenceEqual(previous) && b.First.Lamp.Max()>0,
            "changing a torch updates illumination without an intermediate unlit window");
        queue.Stage(Task.FromException<LiveScene>(new ArgumentException("bad replacement")));
        bool reported=false;
        try {queue.Present();}catch(ArgumentException){reported=true;}
        check(reported && queue.Active==b && !queue.Building,"failed refresh keeps the last playable scene");
        var late=new TaskCompletionSource<LiveScene>();
        queue.Stage(late.Task);
        int binds=0;
        check(!queue.Present(_=>binds++) && binds==0,
            "a background map never reads live objects before it has finished");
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
