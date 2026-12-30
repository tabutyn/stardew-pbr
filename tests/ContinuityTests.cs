using System.Numerics;

namespace StardewPBR;

internal static class ContinuityTests
{
    static void Raster(Action<bool,string> check)
    {
        const int w=453,h=297;
        var owners=new int[w*h];
        var rgb=new byte[3*owners.Length];
        var random=new Random(121);
        random.NextBytes(rgb);
        var kinds=new[]{Kind.Ground,Kind.Wood,Kind.Paving,Kind.Decor,Kind.Prop,Kind.Rock};
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
            owners[y*w+x]=x>=w-2 && y>=h-1?3:
                x>23 && x<56 && y>=131 && y<187 && x%9!=0?4:
                x<3 || y==0?0:y%31==0?2:x>99 && x%37<7?1:0;
        var sprites=WorldGeometry.Bounds(w,h,owners,kinds);
        check(sprites[0]==new Sprite(Kind.Ground,0,0,w,h) &&
            sprites[3]==new Sprite(Kind.Decor,w-2,h-1,2,1) &&
            sprites[4]==new Sprite(Kind.Prop,24,131,32,56) &&
            sprites[5]==new Sprite(Kind.Rock,w,h,0,0),
            "disconnected sprite spans, final edge runs and empty owners retain exact bounds");

        var scene=new Scene(new Frame(w,h,rgb,owners,sprites,Array.Empty<Vector2>()));
        var sheet=scene.Sheets.Single(p=>p.Width==32 && p.Height==56);
        bool ink=true,normal=true;
        float L(int i)=>(.213f*rgb[3*i]+.715f*rgb[3*i+1]+.072f*rgb[3*i+2])/255;
        float D(int i,int j)=>(uint)j<owners.Length && owners[i]==owners[j]?L(j)-L(i):0;
        for(int i=0;i<owners.Length;i++)
        {
            int x=i%w,y=i/w;
            ink&=sheet.Covers(x,y)==(owners[i]==4);
            if(owners[i]!=0)continue;
            float dx=(x>0?D(i,i-1):0)-(x+1<w?D(i,i+1):0);
            float dy=D(i,i-w)-D(i,i+w);
            var expected=Vector3.Normalize(Vector3.UnitZ+(dx*Vector3.UnitX+dy*Vector3.UnitY)*1.55f);
            normal&=scene.Normal[i]==expected;
        }
        check(ink && sheet.Top==56,"a cutout across worker rows keeps all holes and its tallest pixel");
        check(normal,"ground normals sample adjacent owner-matched pixels across row boundaries");
        bool clear=true;
        foreach(var (width,height) in new[]{(1,1),(137,1),(1,237),(27,42),(41,33),(600,3)})
        {
            var ids=new int[width*height];
            int px=width/3,py=height/3;
            ids[py*width+px]=1;
            var mask=new Scene(new Frame(width,height,new byte[ids.Length*3],ids,
                new[]{new Sprite(Kind.Ground,0,0,width,height),new Sprite(Kind.Box,px,py,1,1)},
                Array.Empty<Vector2>()));
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
                clear&=mask.Clearance[y*width+x]==Math.Min(254,Math.Max(Math.Abs(y-py),Math.Abs(x-px)));
        }
        check(clear,"clearance reaches both row ends on narrow, odd and truncated-distance maps");
    }

    public static void Run(Action<bool,string> check)
    {
        Raster(check);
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
        var aim=new WorldPointer();
        check(aim.Read(100,200,512,320,65,26,false)==(65,26) &&
            aim.Read(100,200,512,320,12,271,true)==(65,26) &&
            aim.Read(109,194,512,320,486,75,true)==(56,32),
            "a menu holds the same exact world pixel through cursor motions and small viewport shifts");
        check(aim.Read(2000,3000,512,320,129,37,true)==(256,160) &&
            aim.Read(2000,3000,512,320,242,64,false)==(242,64),
            "a camera cut puts a held target in view and closing the menu resumes mouse control");
        aim=default;
        check(aim.Read(-15,-79,417,221,123,201,true)==(208,110),
            "a menu opened before the first world draw starts at the new viewport center");

        check(SceneExposure.WorldCamera(false,false,true) && SceneExposure.Directed(true,false),
            "a scripted map keeps PBR and follows the camera without a mouse lantern");
        check(SceneExposure.WorldCamera(false,false,false) && !SceneExposure.Directed(true,true) &&
            !SceneExposure.Directed(false,false),"a playable festival and ordinary play retain cursor lighting");
        check(!SceneExposure.WorldCamera(true,false,true) && !SceneExposure.WorldCamera(true,false,false) &&
              !SceneExposure.WorldCamera(false,true,false) && SceneExposure.WorldCamera(false,true,true),
            "minigames and standalone overnight screens are separate from world cutscenes");

        var transition=new SceneExposure();
        var gains=Enumerable.Range(0,20).Select(i=>transition.Advance(60+i/60d)).ToArray();
        check(gains[0]==0 && Math.Abs(gains[6]-.5f)<.0001f && gains[^1]==1 &&
              gains.SequenceEqual(gains.OrderBy(x=>x)),
            "the lens and light fade in together from the first presented frame");
        transition=default;
        check(transition.Advance(5)==0 && transition.Advance(20)<.2f && transition.Advance(20.2)<.51f,
            "a loading pause cannot skip the exposure ramp");
        transition.Prime();
        check(transition.Advance(30)==1 && transition.Advance(30.01)==1,
            "the first destination field can be fully lit beneath the native loading fade");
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
        var replacement=new SceneSwap();
        replacement.Stage(Task.FromResult(a));
        replacement.Present();
        var shifted=frame with {Area=new MapWindow(16,0,w,h)};
        var stale=LiveScene.Prepare(shifted,view with {Width=40},sky,1,false,actors);
        replacement.Stage(Task.FromResult(stale));
        bool Cover(int x)=>replacement.Cover(640,256,x,0,160,200,view.Mode,
            _=>view with {X=16,Width=48});
        check(!Cover(128) && replacement.Active==a && replacement.Building,
            "a moving camera retains the old renderer while the incoming field is recentered");
        bool complete=SpinWait.SpinUntil(()=>replacement.Ready,5000);
        check(complete && Cover(128) && replacement.Present() &&
            replacement.Active!.Renderer==stale.Renderer && replacement.Active.First.View.X==16 &&
            replacement.Active.First.Lamp.Max()>0,
            "a recentered field publishes with its own coordinates, scene and illumination");
        replacement.Stage(Task.FromResult(stale));
        check(!Cover(400) && !replacement.Building && replacement.Active!.Renderer==stale.Renderer,
            "a camera cut outside a staged capture rejects the stale scene without binding its objects");
        var failure=new InvalidOperationException("test field failure");
        replacement.Stage(Task.FromException<LiveScene>(failure));
        bool coverageFailed=false;
        try { Cover(128); } catch(InvalidOperationException e) when(e==failure){coverageFailed=true;}
        check(coverageFailed && !replacement.Building && replacement.Active!.Renderer==stale.Renderer,
            "a failed coverage job leaves the active field visible and releases the refresh slot");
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
