using System.Diagnostics;
using System.Numerics;
using StardewPBR;

internal static class TriangleChecks
{
    static IndexedModel Arch()
    {
        var b=new MeshBuilder();
        void Panel(float x,float z,float right,float top)=>
            b.Quad(new(x,0,z),new(right,0,z),new(right,0,top),new(x,0,top));
        Panel(0,0,2,12);Panel(10,0,12,12);Panel(2,9,10,12);Panel(2,0,10,2);
        return b.Finish();
    }

    internal static void Run(Action<bool,string> check)
    {
        var arch=Arch();
        var placements=new[]{new ModelInstance(arch,new(0,32,0)),new ModelInstance(arch,new(16,32,0))};
        // Changing an unrelated caster must not sweep a shadow texel
        // across the same world point, including very broad outdoor crops.
        var angle=Vector3.Normalize(new Vector3(.7f,-.35f,.65f));
        var receiver=new Vector4(12,35,9,1);
        Vector2 Grid(ModelInstance[] set)
        {
            var sun=DepthField.Sun(Reconstruction.Game,set,angle,cpu:false,shadowLimit:4096);
            var v=sun.Views[0];
            return new((Vector4.Dot(receiver,v.X)+1)*sun.W*.5f,(Vector4.Dot(receiver,v.Y)+1)*sun.H*.5f);
        }
        var origin=Grid(placements);
        bool aligned=true;
        for(int x=1;x<1320;x+=13)
        {
            var p=Grid(placements.Append(new ModelInstance(arch,new(x+.3f,2+x*.11f,3))).ToArray())-origin;
            aligned&=Math.Abs(p.X-MathF.Round(p.X))<.0005f && Math.Abs(p.Y-MathF.Round(p.Y))<.0005f;
        }
        check(aligned,"moving caster bounds crop whole sun texels and preserve the world-space shadow phase");
        var renderer=new TriangleLights(Reconstruction.Game);
        var sky=new Sky(-Vector3.UnitY,Vector3.Zero,Vector3.One,Vector3.Zero,0);
        var lamp=new Vector3(6,-12,5);
        var frame=renderer.Get(placements,sky,lamp);
        bool Both(int x,int z,bool blocked)
        {
            var p=new Vector3(x,36,z);
            return frame.Sun(p)==blocked && frame.Lamp(p)==blocked;
        }
        check(Both(6,5,false) && Both(6,1,true) && Both(6,11,true) && Both(1,5,true),
            "sun and lantern see the opening between the sill and lintel of one mesh");
        check(frame.Sun(new(17,36,5)) && !frame.Sun(new(22,36,5)),
            "repeated instance preserves an independent light opening");
        check(ReferenceEquals(frame,renderer.Get(placements.ToArray(),sky,lamp)),
            "unchanged geometry and lighting reuse both shadow maps");
        var moved=renderer.Get(placements,sky,lamp+Vector3.UnitX);
        check(moved.SunMap==frame.SunMap && moved.Lantern!=frame.Lantern,
            "lantern movement keeps the sun map");
        var turn=renderer.Get(placements,sky with {Direction=Vector3.Normalize(new Vector3(1,-2,.4f))},lamp+Vector3.UnitX);
        check(turn.SunMap!=moved.SunMap && turn.Lantern==moved.Lantern,
            "sun rotation keeps the local map");
        var gone=renderer.Get(Array.Empty<ModelInstance>(),sky,lamp);
        check(!gone.Sun(new(1,36,5)) && !gone.Lamp(new(1,36,5)) && frame.Sun(new(1,36,5)),
            "removed instances clear both maps while the previous snapshot remains valid");

        const int size=96;
        var scene=new Scene(new Frame(size,size,new byte[size*size*3],new int[size*size],
            new[]{new Sprite(Kind.Ground,0,0,size,size)},Array.Empty<Vector2>()){Reconstruction=Reconstruction.Game});
        // Test the real world light maps. The older projected sprite mask
        // cannot detect an absent mesh or self-shadowing on flat ground.
        var dawn=Sky.At(360,1140,1200,0,0);
        var evening=Sky.At(1080,1140,1200,0,0);
        var farLamp=new Vector3(-300,0,24);
        var floor=scene.World.Fixed(dawn,farLamp);
        int falseHits=0;
        for(int y=4;y<size-4;y++)
        for(int x=4;x<size-4;x++)
            if(floor.Sun(new(x+.5f,y+.5f,0)))falseHits++;
        check(floor.SunMap!=null && falseHits==0,"a clear floor never shadows itself in grazing morning sun");
        bool unbroken=true;
        Vector3? lastAxis=null;
        for(int m=360;m<=1140;m+=5)
        {
            var sun=Sky.At(m,1140,1200,0,0);
            var layer=scene.World.Fixed(sun,farLamp);
            var axis=Vector3.Normalize(layer.SunMap!.SunStepX);
            if(lastAxis.HasValue)unbroken&=Vector3.Dot(lastAxis.Value,axis)>.99f;
            lastAxis=axis;
            for(int y=4;y<size-4;y+=7)
            for(int x=4;x<size-4;x+=7)
                unbroken&=layer.Visibility(new(x+.5f,y+.5f,0),Vector3.UnitZ,sun.Direction)==1;
        }
        check(unbroken,"the sun grid turns continuously and keeps open terrain clear throughout Auto");
        float Through(float x)=>frame.Visibility(new(x,36,5),-Vector3.UnitY,sky.Direction);
        check(Through(1)<.03f && Through(2) is >.1f and <.9f && Through(6)>.99f,
            $"filtered arch keeps a dark post, soft edge and clear opening ({Through(1):F3}, {Through(2):F3}, {Through(6):F3})");
        var drop=new DropGeometry.Art(PropChecks.Pixels(),ForageForm.Wood).Fit(1,0,0,false)!;
        var pickup=drop.PlacePickup(40,32);
        var subjects=new[]{pickup};
        var morning=scene.World.Moving(dawn,farLamp,subjects);
        var afternoon=scene.World.Moving(evening,farLamp,subjects);
        var goneDrop=scene.World.Moving(evening,farLamp,Array.Empty<Cutout>());
        int Count(LightMaps maps,int side)
        {
            int hits=0;
            for(int y=32;y<70;y++)
            for(int x=18;x<78;x++)
                if((side==0 || (x-48)*side>0) && maps.Sun(new(x+.5f,y+.5f,0)))hits++;
            return hits;
        }
        check(Count(morning,-1)>Count(morning,1) && Count(afternoon,1)>Count(afternoon,-1) && Count(goneDrop,0)==0,
            "a hovering pickup casts away from the sun, reverses during the day and clears when collected");
        var ink=new uint[16*32];
        for(int y=4;y<32;y++)for(int x=0;x<16;x++)
            if(x is 7 or 8 || y is 5 or 6 || x is 1 or 14 && y<19)ink[y*16+x]=0xff659523;
        var crop=PropShape.Make(Kind.Plant,ink,false)!;
        var poses=new[]{crop.Place(28,22),crop.Place(52,22)};
        var a=scene.World.Panel(poses[0]);var b=scene.World.Panel(poses[1]);
        var faces=crop.At(poses[0]).Mesh!.WorldFaces;
        check(a.Model==b.Model && b.Offset-a.Offset==new Vector3(24,0,0) &&
            a.Model.Indices.Length==3*faces.Count(f=>f.CastsShadow && f.A!=f.B && f.A!=f.C && f.B!=f.C),
            "the crop caster reuses every physical facet and translates the same asset");
        Cutout Actor(int left,int foot,int extra)
        {
            var pose=new Cutout(left+3,foot,6,10);
            for(int y=foot-10;y<foot;y++)
            for(int x=left;x<left+6;x++)
                if(x>left || y<foot-2+extra)pose.Paint(x,y);
            pose.Volume=ActorVolume.FromSprite(pose,.2f,ActorProfile.Default);
            return pose;
        }
        var first=scene.World.Panel(Actor(8,24,0));
        var second=scene.World.Panel(Actor(36,40,0));
        var third=scene.World.Panel(Actor(36,40,1));
        check(first.Model==second.Model && second.Offset-first.Offset==new Vector3(28,16,0) && third.Model!=second.Model,
            "moving the same body reuses its volume while a changed silhouette selects another asset");
        var fixture=scene.World.Fixture(lamp,int.MinValue,scene.World.Moving(sky,lamp,poses));
        var cleared=scene.World.Fixture(lamp,int.MinValue,LightMaps.Empty);
        check(fixture.Moving.Lantern!=null && cleared.Moving.Lantern==null && fixture.Stationary==cleared.Stationary,
            "fixed emitters keep stationary depth and discard removed crops");
        var window=new LightWindow(size,size){View=new(0,0,size,size,32,62),Actors=poses,
            Sky=sky,RequestedLantern=lamp};
        var engine=new Lighting(scene);
        engine.RenderLive(window);
        var preview=new OrbitLight(scene,sky,lamp,poses);
        var common=scene.World.Lights(sky,lamp,poses);
        int hits=0,matched=0;
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            var p=new Vector3(x+.5f,y+.5f,2);
            bool blocked=preview.Blocked(p,lamp-p,-1,lantern:true);
            if(blocked)hits++;
            if(blocked==common.Lamp(p))matched++;
        }
        check(hits>0 && matched==size*size && window.Fixed==common.Stationary &&
            Survey.Prepare(scene)==scene.World.Ground.Value,"gameplay and preview use the same crop scene and lantern visibility");
    }

    internal static void Hardware(Action<bool,string> check,bool benchmark=false)
    {
        ShadowBackend.Start(Console.WriteLine);
        try
        {
            var gpu=ShadowBackend.Device??throw new Exception("A native GL context is required");
            Console.WriteLine("GL renderer "+gpu.Renderer);
            if(new[]{"llvmpipe","softpipe","software rasterizer","swiftshader","gdi generic"}.Any(
                s=>gpu.Renderer.Contains(s,StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Software graphics driver detected");
            if(benchmark)
            {
                RenderBench.Run();
                check(ShadowBackend.Device==gpu,"the benchmark kept the GPU context");
                Console.WriteLine($"Passes {gpu.Passes}, draws {gpu.Draws}, instanced {gpu.InstancedDraws}, uploads {gpu.Uploads}.");
                return;
            }
            var arch=Arch();
            var objects=Enumerable.Range(0,150).Select(i=>new ModelInstance(arch,new(i%15*16,i/15*16,0))).ToArray();
            var lamp=new Vector3(30,37,5);
            var dir=Vector3.Normalize(new Vector3(.4f,-1,.56f));
            foreach(var map in new[]{DepthField.Sun(Reconstruction.Game,objects,dir),DepthField.Lamp(Reconstruction.Game,lamp)})
            {
                ShadowBackend.Draw(map,objects);
                var depths=map.Values.ToArray();
                map.Software(objects);
                int mismatch=depths.Zip(map.Values).Count(t=>MathF.Abs(t.First-t.Second)>.0001f);
                int samples=map.Values.Count(v=>v<1);
                check(samples>100 && mismatch<samples*.01f,$"GPU depth comparison {mismatch} mismatches over {samples} covered samples");
            }
            check(gpu.Uploads==1 && gpu.InstancedDraws>=2,"one vertex/index upload across batched sun and cube passes");
            Run(check);
            var clock=Stopwatch.StartNew();
            for(int i=0;i<12;i++)
                ShadowBackend.Draw(DepthField.Lamp(Reconstruction.Game,lamp+Vector3.UnitX*i),objects);
            check(ShadowBackend.Device==gpu,"all passes used the GPU");
            Console.WriteLine($"Moving lantern mean {clock.Elapsed.TotalMilliseconds/12:F2} ms including readback. Passes {gpu.Passes}, draws {gpu.Draws}, instanced {gpu.InstancedDraws}, uploads {gpu.Uploads}.");
        }
        finally{ShadowBackend.Stop();}
    }
}
