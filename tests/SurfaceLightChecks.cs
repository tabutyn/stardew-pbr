using System.Numerics;

namespace StardewPBR;

// A physical reference independent of the panel sampler and of the cascade
// hierarchy. The blocker is a thin upright rectangle, not a depth-map tap.
internal static class SurfaceLightChecks
{
    internal static void Run(ShadowDevice gpu,uint target,Func<uint,uint[]> read,Action<bool,string> check)
    {
        const int w=320,h=180,row=90;
        var saved=RenderSettings.Current;
        var prior=gpu.Inspect;
        try
        {
            var lamp=new CeilingLamp{Size=44,Power=140,Tint=CeilingTint.Neutral};
            var zone=new CeilingRoom(new(166,90),new(124,152));
            RenderSettings.Current=new(){IsolateCeiling=true,Fixtures=false,NormalMaps=false,Ceiling=lamp};
            var scene=new Scene(new Frame(w,h,Enumerable.Repeat((byte)155,3*w*h).ToArray(),
                new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()){
                Indoors=true,Reconstruction=Reconstruction.Game,World=new(){CeilingRooms=new[]{zone}}});
            var frame=new Lighting(scene).Snapshot(0,0,Sky.At(720,1140,1200,0,0).Inside(),0,Options.Default);
            var blocker=new MeshBuilder();
            blocker.Quad(new(195,55,0),new(195,125,0),new(195,125,24),new(195,55,24));
            frame.Landscape=frame.Landscape.Append(new ModelInstance(blocker.Finish(),default)).ToArray();
            gpu.Inspect=LightInspection.Combined;
            gpu.SetAir(AirMode.Off);
            gpu.Watch(LightImage.Off);
            gpu.RequestGrid(new(4,32,4));
            void Draw()=>gpu.Composite(frame,new(target));
            Draw();
            // Check the handoff itself. An end-state comparison alone
            // misses a one-frame flash, or a camera-only screen fade.
            int step=0;
            while(!gpu.ReturnPending && step++<3*gpu.GridSteps)Draw();
            int pendingFrames=0;
            float transferDrift=0,smallestStep=float.MaxValue;
            double lastPower=0,peakChange=0,startPower=0;
            gpu.Watch(LightImage.Sites);
            gpu.SelectSheet(SiteLayer.Floor,SiteValue.Outgoing,0);
            gpu.PinSurface(166,row);
            while(gpu.ReturnPending && pendingFrames<gpu.GridSteps)
            {
                gpu.AuditCamera=true;
                Draw();
                var sent=gpu.Picture!.Pixels;
                var r=gpu.Picture.Sites!.Reading!;
                transferDrift=MathF.Max(transferDrift,Vector3.Distance(r.Radiance,r.Sun+r.Panel+r.Other+r.Reflected));
                double power=0;
                for(int i=0;i<w*h;i+=37)
                {
                    power+=sent[i].X;
                    transferDrift=MathF.Max(transferDrift,MathF.Abs(sent[i].X-gpu.CameraAudit![i].X));
                }
                if(pendingFrames>0)
                {
                    smallestStep=MathF.Min(smallestStep,(float)(power-lastPower));
                    peakChange=Math.Max(peakChange,power-lastPower);
                }
                else startPower=power;
                lastPower=power;pendingFrames++;
            }
            check(!gpu.ReturnPending && pendingFrames>2 && smallestStep>=0 &&
                peakChange<.6*(lastPower-startPower) && transferDrift<.0003f,
                $"same monotone reflected-light handoff on surface, pin and eye over {pendingFrames} draws, residual {transferDrift:G3}, step {peakChange:G3}/{lastPower-startPower:G3}");
            gpu.Watch(LightImage.Off);
            for(int i=0;gpu.PendingLights && i<25*gpu.GridSteps;i++)Draw();
            check(!gpu.PendingLights && gpu.VolumeIterations>=4,$"native shell reaches a completed multi-bounce solution ({gpu.VolumeIterations} on {gpu.Quality}, pending {gpu.PendingLights}, waiting {gpu.QueuedProbes})");
            gpu.Watch(LightImage.Sites);
            gpu.SelectSheet(SiteLayer.Floor,SiteValue.Outgoing,0);
            gpu.PinSurface(166,row);
            gpu.AuditCamera=true;
            Draw();
            var total=gpu.Picture!.Pixels;
            var pin=gpu.Picture.Sites!.Reading!;
            var projected=gpu.ProjectedAudit!;
            var combined=read(target);
            float drift=0;
            for(int i=0;i<w*h;i++)
                for(int k=0;k<3;k++)drift=MathF.Max(drift,MathF.Abs(gpu.CameraAudit![i][k]-total[i][k]));
            check(gpu.CameraHits==w*h && drift<1e-6f,$"camera and all {w*h} floor senders agree before view terms, max {drift:G3}");

            gpu.SelectSheet(SiteLayer.Floor,SiteValue.Direct,0);
            Draw();
            var direct=gpu.Picture!.Pixels;
            var center=zone.Place(lamp).Single();
            double z=scene.PanelHeight*scene.Frame.Reconstruction.ZScale;
            double Expected(double x)
            {
                const int n=192;
                double sum=0;
                for(int j=0;j<n;j++)
                for(int i=0;i<n;i++)
                {
                    double sx=center.Center.X+center.Size*((i+.5)/n-.5);
                    double sy=center.Center.Y+center.Size*((j+.5)/n-.5);
                    double zHit=(x-195)*scene.PanelHeight/(x-sx);
                    if(x>195 && zHit<24)continue;
                    double d2=(x-sx)*(x-sx)+(row+.5-sy)*(row+.5-sy)+z*z;
                    sum+=z*z/(d2*d2);
                }
                return sum/(n*n)*lamp.Color.X*MountedPanel.ReferenceFlux*lamp.Power/100*
                    CeilingPanel.Gain(frame.Sky)*SurfaceRadiometry.Reflectance(155f/255,0)/Math.PI;
            }
            double peak=Expected(166.5),clear=0,edge=0;
            int falling=0;
            for(int x=122;x<=238;x++)
            {
                double sample=direct[row*w+x].X;
                double error=Math.Abs(sample-Expected(x+.5))/peak;
                if(x<195)clear=Math.Max(clear,error);
                else edge=Math.Max(edge,error);
                if(x>=196 && x<214 && sample<direct[row*w+x-1].X-peak*.02)falling++;
            }
            check(clear<.01 && edge<.05 && falling==0,
                $"one continuous penumbra agrees with dense area quadrature, open {clear:P2}, penumbra {edge:P2}, reversals {falling}");
            float closure=Vector3.Distance(pin.Radiance,pin.Sun+pin.Panel+pin.Other+pin.Reflected);
            check(closure<.0003 && pin.Panel.X>0 && pin.Reflected.X>0 && pin.Sun==default,
                $"the isolated panel and reflected radiance close the energy ledger within {closure:G3}");

            uint[] Present(LightInspection view){gpu.Inspect=view;Draw();return read(target);}
            var sends=Present(LightInspection.Send);
            var local=Present(LightInspection.Direct);
            var reflected=Present(LightInspection.Bounce);
            int max=0;
            void Compare(uint pixel,float expected)
            {
                int value=(int)MathF.Round(255*SurfaceRadiometry.Display(expected));
                max=Math.Max(max,Math.Abs((int)(pixel&255)-value));
            }
            for(int i=0;i<w*h;i++)
            {
                Compare(sends[i],total[i].X);
                Compare(local[i],direct[i].X);
                Compare(reflected[i],MathF.Max(0,total[i].X-direct[i].X));
                if(i%w<143 || i%w>189)Compare(combined[i],projected[i].X);
            }
            check(max<=1,$"outgoing, direct, reflected and projected channels share the display transform, max error {max} byte");
            StackedSurfaces(gpu,target,check);
            Daylight(gpu,target,check);
        }
        finally
        {
            gpu.Inspect=prior;
            gpu.Watch(LightImage.Off);
            RenderSettings.Current=saved;
        }
    }

    static void Daylight(ShadowDevice gpu,uint target,Action<bool,string> check)
    {
        const int w=320,h=180;
        RenderSettings.Current=new(){NormalMaps=false,Fixtures=false,IndirectPercent=0};
        var scene=new Scene(new Frame(w,h,Enumerable.Repeat((byte)188,3*w*h).ToArray(),
            new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()){
            Reconstruction=Reconstruction.Game});
        var frame=new Lighting(scene).Snapshot(0,0,new Sky(Vector3.UnitZ,default,Vector3.One,default,0),0,Options.Default);
        frame.CursorGain=0;
        var shade=new MeshBuilder();
        shade.Quad(new(139,74,16),new(181,74,16),new(181,108,16),new(139,108,16));
        var item=new ModelInstance(shade.Finish(),default);
        gpu.Watch(LightImage.Sites);
        gpu.SelectSheet(SiteLayer.Floor,SiteValue.Outgoing,0);
        gpu.Inspect=LightInspection.Combined;
        gpu.PinSurface(166,90);
        Vector3[] Sun(ModelInstance[] bodies)
        {
            frame.Moving=bodies;
            gpu.AuditCamera=true;
            gpu.Composite(frame,new(target));
            var pin=gpu.Picture!.Sites!.Reading!;
            var view=gpu.CameraAudit![90*w+166];
            var projected=gpu.ProjectedAudit![90*w+166];
            return new[]{pin.Radiance,pin.Sun,new Vector3(view.X,view.Y,view.Z),new Vector3(projected.X,projected.Y,projected.Z)};
        }
        var clear=Sun(Array.Empty<ModelInstance>());
        var transmission=new Vector3(.08f,.72f,.18f);
        var green=Sun(new[]{item with {Transmission=transmission}});
        var opaque=Sun(new[]{item});
        float error=green.Take(3).Max(v=>Vector3.Distance(v,clear[0]*transmission));
        float highlight=clear[3].X-clear[0].X;
        check(highlight>.0001f && Vector3.Distance(green[3],clear[3]*transmission)<.005f &&
            Vector3.Distance(clear[0],clear[2])<.00001f,
            $"solar reflection uses the sender's colored visibility without reinjecting the highlight ({highlight:G3})");
        check(clear[0].X>.4f && error<.005f && opaque.Max(v=>v.Length())<.001f,
            $"a colored moving caster filters sunlight equally for the camera, the sender and its sun readout ({clear[0]} to {green[0]}, opaque {opaque[0]}, residual {error:G3})");
    }

    static void StackedSurfaces(ShadowDevice gpu,uint target,Action<bool,string> check)
    {
        const int w=320,h=180;
        // Floor (166,90,0) and shelf (166,110,20) coincide in the art.
        // A short suspended baffle shadows the shelf only.
        RenderSettings.Current=new(){NormalMaps=false,Fixtures=false,IndirectPercent=0};
        var scene=new Scene(new Frame(w,h,Enumerable.Repeat((byte)155,3*w*h).ToArray(),
            new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()){
            Indoors=true,Reconstruction=Reconstruction.Game});
        var frame=new Lighting(scene).Snapshot(0,0,default,0,Options.Default);
        frame.CursorGain=1;
        frame.Source=new(129,110,34);
        var shelf=new MeshBuilder();
        shelf.Quad(new(160,100,20),new(176,100,20),new(176,120,20),new(160,120,20));
        var baffle=new MeshBuilder();
        baffle.Quad(new(150,96,19),new(150,124,19),new(150,124,34),new(150,96,34));
        frame.Landscape=frame.Landscape.Append(new ModelInstance(shelf.Finish(),default)).ToArray();
        gpu.Watch(LightImage.Sites);
        gpu.Inspect=LightInspection.Direct;
        float Sample(int depth)
        {
            gpu.SelectSheet(SiteLayer.Room,SiteValue.Direct,depth);
            gpu.Composite(frame,new(target));
            return gpu.Picture!.Pixels[166+90*w].X;
        }
        float high=Sample(0),low=Sample(1);
        frame.Landscape=frame.Landscape.Append(new ModelInstance(baffle.Finish(),default)).ToArray();
        float blocked=Sample(0),clear=Sample(1);
        check(high>.01f && low>.01f && blocked<high*.2f && MathF.Abs(low-clear)<low*.06f,
            $"orb sees independent surfaces in one projected pixel, upper {high:G3} to {blocked:G3}, lower {low:G3} to {clear:G3}");
    }
}
