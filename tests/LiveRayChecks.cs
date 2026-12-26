using System.Numerics;

namespace StardewPBR;

internal static class LiveRayChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=112,h=96;
        var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},new[]{new Vector2(27,32),new Vector2(73,46)});
        var scene=new Scene(frame);
        // Two barriers separate the fixed and moving lights. The lower
        // one blocks rays starting at a rock but clears a farmer's head.
        Array.Clear(scene.Clearance);
        for(int y=5;y<84;y++)
        {
            scene.Blockers[y*w+38]=22;
            scene.Blockers[y*w+67]=7;
        }
        var rock=PropShape.Make(Kind.Rock,PropChecks.Pixels(),false)!.Place(48,32);
        var actor=new Cutout(56,56,12,32,dx:-1,dy:2);
        for(int x=50;x<62;x++)
        for(int y=29;y<56;y++)actor.Paint(x,y);
        var poses=new[]{new[]{rock},new[]{actor},new[]{rock,actor},new[]{actor,rock},Array.Empty<Cutout>()};
        var day=Sky.At(502,1100,1200,0,0);
        LightWindow Window(int i)=>new(88,80)
        {
            View=new View(i%3*8,i%2*8,88,80,i%2==0?21:82,40),
            Sky=i%4==0?Sky.Interior:day,
            Actors=poses[i%poses.Length]
        };
        var hot=new Lighting(scene);
        bool match=true;
        for(int k=0;k<12;k++)
        {
            var a=Window(k);
            hot.RenderLive(a);
            var cold=Window(k);
            new Lighting(scene).RenderLive(cold);
            match &= a.Scale.SequenceEqual(cold.Scale) && a.Emit.SequenceEqual(cold.Emit);
        }
        check(match,"switching lamps, clip windows and overlapping heights matches fresh lights at both torches");

        var shown=Window(1);
        hot.PrepareLive(shown);
        var worker=Task.Run(()=>{
            for(int i=2;i<12;i++)hot.PrepareLive(Window(i));
        });
        bool exact=true;
        foreach(var pose in poses)
        {
            hot.ComposeLive(shown,pose);
            var other=Window(1);
            other.Actors=pose;
            new Lighting(scene).RenderLive(other);
            exact &= shown.Scale.SequenceEqual(other.Scale) && shown.Emit.SequenceEqual(other.Emit);
            var a=shown.Patch;var b=other.Patch;
            int length=a.Width*a.Height;
            exact &= a.Width==b.Width && a.Height==b.Height &&
                a.Scale.AsSpan(0,length).SequenceEqual(b.Scale.AsSpan(0,length)) &&
                a.Emit.AsSpan(0,length).SequenceEqual(b.Emit.AsSpan(0,length));
        }
        worker.GetAwaiter().GetResult();
        check(exact,"background pans cannot overwrite a displayed pose, its subpixel patch or its cached terrain");
    }
}
