using System.Diagnostics;
using System.Numerics;
using StardewPBR;

// Opt-in. Machine-dependent timings are observations, never CI gates.
// Use narrow, overlapping opaque shapes, with some missing pixels. The
// near field contains many more objects than a typical view of the farm.
internal static class RenderBench
{
    public static void Run()
    {
        const int w=480,h=320;
        var tiles=new TileInfo[w*h/256];
        var frame=new Frame(w,h,Enumerable.Range(0,w*h*3).Select(i=>(byte)(80+i*13%150)).ToArray(),new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},new Vector2[]{new(205,159),new(280,205)},Tiles:tiles);
        var scene=new Scene(frame);
        var lighting=new Lighting(scene);
        var sky=Sky.At(570,1080,1200,0,0);
        var view=new View(80,70,320,180,240,160);
        var window=new LightWindow(view.Width,view.Height){View=view,Sky=sky};
        var lens=OrbitLens.FromGame(view.Width,view.Height,new(view.X,view.Y),new(240,160,0));
        var mesh=Survey.Prepare(scene);
        var scratch=new OrbitBuffers(view.Width*view.Height);
        var pixels=new uint[view.Width*view.Height];
        var depth=new float[pixels.Length];
        var sun=new OrbitLight(scene,sky,new(240,160,12));

        Cutout Sheet(int i,int phase)
        {
            int cell=(i*257)%(30*19);
            int cx=8+cell%30*16+phase,bottom=16+cell/30*16;
            var actor=new Cutout(cx,bottom,16,20);
            for(int y=0;y<20;y++)
            for(int x=-7;x<=7;x++)
                if((y+x+9)%7!=0 && x*x<(20-y)*6)
                    actor.Paint(cx+x,bottom-1-y,0xff53a894);
            return actor;
        }
        foreach(int count in new[]{1,64,256,512})
        {
            var active=Enumerable.Range(0,count).Select(i=>Sheet(i,0)).ToArray();
            var changed=active.Select((a,i)=>i%4==0?Sheet(i,3):a).ToArray();
            Cutout[] Pose(int i)=>i%2==0?active:changed;
            window.View=view;
            window.Actors=active;
            lighting.RenderLive(window);
            void Measure(string name,Action<int> render,uint[] colors)
            {
                const int runs=24;
                for(int i=0;i<6;i++)render(i);
                var samples=new double[runs];
                var bytes=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<runs;i++)
                {
                    long t=Stopwatch.GetTimestamp();
                    render(i);
                    samples[i]=(Stopwatch.GetTimestamp()-t)*1000d/Stopwatch.Frequency;
                }
                long delta=GC.GetAllocatedBytesForCurrentThread()-bytes;
                Array.Sort(samples);
                uint digest=2166136261u;
                foreach(uint color in colors)digest=unchecked((digest^color)*16777619);
                Console.WriteLine(FormattableString.Invariant(
                    $"{count,4} {name,-9} median {samples[11],8:F2} ms  p95 {samples[22],8:F2} ms  caller {delta/runs,7} B  {digest:x8}"));
            }
            if(count==1)
            {
                void Prepare(int i,View v,Sky daylight)
                {
                    window.View=v;
                    window.Sky=daylight;
                    window.Seconds=i/20f;
                    lighting.PrepareLive(window);
                    lighting.ComposeLive(window,active);
                }
                Measure("repeat",i=>Prepare(i,view,sky),window.Scale);
                Measure("pan",i=>Prepare(i,view with { X=view.X+i },
                    Sky.At(570+i/14f,1080,1200,0,0)),window.Scale);
                Measure("cursor",i=>Prepare(i,view with { LampX=view.LampX+i*3 },sky),window.Scale);
                Measure("time",i=>Prepare(i,view,Sky.At(570+25*i,1080,1200,0,0)),window.Scale);
                Prepare(0,view,sky);
            }
            Measure("compose",i=>lighting.ComposeLive(window,Pose(i)),window.Scale);
            window.View=view with {Mode=DisplayMode.Geometry};
            Measure("geometry",i=>lighting.ComposeLive(window,Pose(i)),window.Emit);
            var focus=new ApertureMap(view.Width*4,view.Height*4);
            var subject=new FocusView(4*view.X,4*view.Y,new(240,160,16));
            var lensStats=new uint[2];
            Measure("aperture",i=>{
                focus.Update(scene,Pose(i),subject);
                lensStats[0]=(uint)focus.Count;
                lensStats[1]=BitConverter.SingleToUInt32Bits(focus.Range);
            },lensStats);
            Measure("orbit",i=>{
                var camera=new Survey(w,h,new(25,45),false,pixels,depth,lens,mesh);
                camera.Reuse(scratch);
                camera.Draw(scene,Pose(i),sun.WithActors(Pose(i)));
            },pixels);
        }
        Resources(scene);
    }

    // Cycle 96 placements on a 1080p view independently of game item creation.
    // Keep reference timings and hashes for individual rendering stages.
    static void Resources(Scene scene)
    {
        const int w=480,h=270;
        var ink=PropChecks.Pixels();
        var shapes=new[]{Kind.Rock,Kind.Twig,Kind.Brush}.Select(k=>PropShape.Make(k,ink,false)!).ToArray();
        var poses=Enumerable.Range(0,3).Select(phase=>Enumerable.Range(0,96).Select(i=>
            shapes[(i+phase)%3].Place(144+i%12*16,96+i/12*16)).ToArray()).ToArray();
        var sky=Sky.At(498,1080,1200,0,0);
        var field=new LightWindow(w,h){View=new View(0,25,w,h,240,162),Sky=sky,Actors=poses[0]};
        var camera=new FocusView(0,100,new(145,165,8));
        var lens=new ApertureMap(w*4,h*4);
        var lighting=new Lighting(scene);
        lighting.RenderLive(field);
        // Keep the local light outside the fixture so this stage measures
        // the production sun pass alone, including instance collection.
        var outside=new Vector3(-1024);
        var moving=LightMaps.Empty;
        void Time(string name,Action<Cutout[]> draw,Func<uint> result)
        {
            for(int i=0;i<9;i++)draw(poses[i%3]);
            var samples=new double[60];
            var bytes=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<samples.Length;i++)
            {
                long start=Stopwatch.GetTimestamp();
                draw(poses[i%3]);
                samples[i]=1000d*(Stopwatch.GetTimestamp()-start)/Stopwatch.Frequency;
            }
            long delta=GC.GetAllocatedBytesForCurrentThread()-bytes;
            Array.Sort(samples);
            Console.WriteLine(FormattableString.Invariant(
                $"  96 {name,-9} median {samples[29],8:F2} ms  p95 {samples[56],8:F2} ms  caller {delta/samples.Length,7} B  {result():x8}"));
        }
        static uint Hash(IEnumerable<uint> data)
        {
            uint h=2166136261u;
            foreach(uint bits in data)h=unchecked((h^bits)*16777619);
            return h;
        }
        Time("sun",a=>moving=scene.World.Moving(sky,outside,a),
            ()=>Hash(moving.SunMap!.Values.Select(BitConverter.SingleToUInt32Bits)));
        Time("resources",a=>lighting.ComposeLive(field,a),()=>Hash(field.Scale.Concat(field.Emit)));
        Time("lens",a=>lens.Update(scene,a,camera),()=>Hash(lens.Vertices.Take(lens.Count)
            .SelectMany(v=>new[]{BitConverter.SingleToUInt32Bits(v.Position.X),
                BitConverter.SingleToUInt32Bits(v.Position.Y),BitConverter.SingleToUInt32Bits(v.Position.Z),v.Tint})));
    }
}
