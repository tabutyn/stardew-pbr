using System.Numerics;
using StardewPBR;

internal static class AreaChecks
{
    internal static void Controls(Action<bool,string> check)
    {
        var light=new AreaLight{Enabled=true,Width=16,Height=32};
        Vector4[] Table(AreaShape shape)=>new AreaEmitter(light with {Shape=shape},new(0,0,20),
            Vector3.One,WindowLight.Empty,0).Atlas();
        var source=Table(AreaShape.Rectangle);
        var grid=new HashSet<Vector4>();
        for(int j=0;j<AreaEmitter.Samples;j++)
            grid.Add(source[(5+j/16)*64+(j%16)*2]);
        check(grid.Count==256 && grid.All(p=>MathF.Abs(p.X)<8 && MathF.Abs(p.Z-20)<16) &&
            grid.Aggregate(Vector4.Zero,(a,b)=>a+b)/256==new Vector4(0,0,20,1),
            "stationary reference covers 256 unique centered strata of the same panel");
        for(int i=0;i<4;i++)
        {
            int rays=AreaEmitter.Rays(i);
            check(AreaEmitter.Pitch(i)*4==rays && (i==0?0:AreaEmitter.End(i-1))==AreaEmitter.Start(i) &&
                Enumerable.Range(0,rays).All(j=>source[i*64+2*j+1].X==1 &&
                (i==3 || source[i*64+2*j]==(source[i*64+64+4*j]+source[i*64+66+4*j])*.5f)),
                $"interval {i} subdivides each source stratum while preserving total power");
        }
        var ring=Table(AreaShape.Ring);
        var disk=Table(AreaShape.Disk);
        var twin=Table(AreaShape.Twin);
        static float Radius(Vector4 q)=>new Vector2(q.X/8,(q.Z-20)/16).Length();
        check(Enumerable.Range(0,16).All(j=>Math.Abs(Radius(ring[128+2*j])-1)<1e-5 &&
            Radius(disk[128+2*j])<1 && Math.Abs(twin[128+2*j].X) is >=8 and <=24),
            "ring, disk and the red and blue panels emit inside their displayed outlines");
        var prefs=new DeveloperSettings{Favorites=new[]{Inspection.RGB,Inspection.Visibility,Inspection.Normal}};
        check(prefs.Next(Inspection.RGB,true)==Inspection.Normal &&
            prefs.Next(Inspection.RGB,true,lab:true)==Inspection.Visibility &&
            Enum.GetValues<Inspection>().Where(v=>v.StudyOnly()).All(v=>InspectionViews.Current(v.Surface(),v.Light())==v),
            "area diagnostics round trip and C skips them outside the lab");
        var tree=new AreaGeometry();
        var wall=new MeshBuilder();
        wall.Quad(new(1,2,3),new(4,2,3),new(4,2,8),new(1,2,8));
        var objects=new[]{new ModelInstance(wall.Finish(),default)};
        bool fitted=tree.Fit(objects) && tree.Triangles==2 && !tree.Fit(objects);
        objects[0]=objects[0] with {Offset=new(5,0,0)};
        check(fitted && tree.Fit(objects) && tree.Data[0].X>5.9f && tree.Uploads==2,
            "a changed transform refits actual caster triangles even in a reused array");
    }

    internal static void Hardware(ShadowDevice gpu,uint target,Func<uint,uint[]> read,Action<bool,string> check)
    {
        const int w=320,h=180;
        var scene=new Scene(new Frame(w,h,Enumerable.Repeat((byte)160,w*h*3).ToArray(),new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()){Reconstruction=Reconstruction.Game,Indoors=true});
        var light=new GpuFrame();
        light.Begin(scene,Array.Empty<Cutout>(),w,h,new(-500,0,0),Sky.Interior with {WindowStudy=true},
            default,Reconstruction.Game.Eye,true);
        var lamp=new AreaLight{Enabled=true,Width=24,Height=16};
        light.Settings=new(){AmbientOcclusionPercent=0,StudyCeiling=false,Lab=lamp};
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            light.Data[y*w+x]=new(new(x+.5f,y+.5f,0,1),new(Vector3.UnitZ,0),new(Vector3.UnitZ,.9f),
                new(200,200,200,-1),default,default);
        ModelInstance Wall(float x,float right)
        {
            var mesh=new MeshBuilder();
            mesh.Quad(new(x,94,0),new(right,94,0),new(right,94,52),new(x,94,52));
            return new(mesh.Finish(),default);
        }
        light.Landscape=Array.Empty<ModelInstance>();
        var post=Wall(84,92);
        light.Moving=new[]{post};
        var previous=gpu.Inspect;
        gpu.Inspect=LightInspection.Visibility;
        void Draw()=>gpu.Composite(light,new(target));
        uint[] Frame(AreaMethod method)
        {
            light.Settings=light.Settings with {Lab=lamp with {Method=method}};
            Draw();
            if(method==AreaMethod.Reference || gpu.Inspect==LightInspection.Error)
                for(int i=1;i<16;i++){light.Edit(true);Draw();}
            return read(target);
        }
        static int V(uint[] a,int x,int y)=>(int)(a[y*w+x]&255);
        var point=Frame(AreaMethod.Center);
        var sample=Frame(AreaMethod.Sampled);
        var cascade=Frame(AreaMethod.Cascades);
        var reference=Frame(AreaMethod.Reference);
        foreach(var (mode,a) in new[]{("16 samples",sample),("cascades",cascade),("256 samples",reference)})
            check(V(a,88,87)==255 && V(a,88,95)==0 && V(a,88,145) is >30 and <230 &&
                V(a,128,145)==255 && V(point,88,145)==0,
                $"{mode} gives a hard contact and growing penumbra ({V(a,88,87)}, {V(a,88,95)}, {V(a,88,145)}, {V(a,128,145)})");
        check(gpu.ReferenceCount==256 && V(reference,88,145) is >=110 and <=145,
            "stationary replay converges to analytic visibility behind the eight-pixel post");
        int draws=gpu.AreaDraws;
        light.Edit(true);Draw();
        check(gpu.ReferenceCount==256 && gpu.AreaDraws==draws,
            "an unchanged full receiver submission reuses the finished reference");
        light.Moving=new[]{post with {Offset=new(58,0,0)}};
        Draw();
        check(gpu.ReferenceCount==16 && V(read(target),88,95)==255 && gpu.PendingLights,
            "moving a blocker resets the reference and clears the old shadow on the very first frame");
        light.Moving=new[]{post};
        var returned=Frame(AreaMethod.Reference);
        check(returned.SequenceEqual(reference),"returning a posed blocker replays the complete visibility image exactly");
        light.Moving=Array.Empty<ModelInstance>();
        light.Landscape=new[]{Wall(0,320)};
        foreach(var m in new[]{AreaMethod.Cascades,AreaMethod.Sampled,AreaMethod.Reference})
        {
            var closed=Frame(m);
            check(Enumerable.Range(94,80).All(y=>V(closed,88,y)==0),m+" keeps the full partition opaque across interval boundaries");
        }
        light.Landscape=new[]{Wall(0,86),Wall(90,320)};
        var slit=Frame(AreaMethod.Reference);
        check(V(slit,88,96)>230 && V(slit,88,145) is >30 and <100 && V(slit,140,145)==0,
            "four-pixel opening admits a bounded strip of area light");
        gpu.Inspect=LightInspection.Error;
        var diff=Frame(AreaMethod.Cascades);
        check(gpu.ReferenceCount==256 && V(diff,88,85)<20 && V(diff,140,145)==0 &&
            Enumerable.Range(100,45).Any(y=>V(diff,88,y)>0),
            "absolute error highlights aperture disagreement while the umbra stays black");
        gpu.Inspect=LightInspection.Visibility;
        light.Sky=light.Sky with {Shutters=true};
        check(V(Frame(AreaMethod.Sampled),88,87)==0,"closing shutters removes the displayed source");
        light.Sky=light.Sky with {Shutters=false};
        lamp=lamp with {Shape=AreaShape.Hearth};
        light.Fixtures.Add(new Emitter(new(88,66,24),Vector3.One,88){Hearth=true});
        Frame(AreaMethod.Reference);
        light.Fixtures[0]=light.Fixtures[0] with {Color=new(.9f,.6f,.1f)};
        Draw();
        check(gpu.ReferenceCount==256 && light.Fixtures.Count==1 &&
            V(read(target),88,87)==255,"fire tint changes preserve the finished visibility and original fixture");
        light.Sky=light.Sky with {WindowStudy=false};
        int before=gpu.AreaDraws;
        gpu.Inspect=previous;
        Draw();
        check(gpu.AreaDraws==before && gpu.AreaBytes==0 && !light.StudyLight && light.CursorLight,
            "leaving the lab ends its transport passes and restores ordinary lights");
    }
}
