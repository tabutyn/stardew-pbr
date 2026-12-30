using System.Diagnostics;
using System.Numerics;
using StardewPBR;

internal static class AirChecks
{
    // Compare one-pixel glass stripes, a solid crossbar and the real
    // vertical correction against a dense, independent CPU ray integral.
    internal static void Panes(ShadowDevice gpu,uint target,Func<uint,uint[]> read,
        Action<bool,string> check,GpuFrame frame)
    {
        var saved=(frame.Sky,frame.Scale,frame.Shadows,frame.Eye,frame.Windows);
        try
        {
            frame.Scale=Reconstruction.Game;
            frame.Shadows=false;
            var stencil=new Vector4[WindowLight.Stride];
            stencil[0]=new(152,80,32,3);
            for(int y=1;y<31;y++)for(int x=1;x<15;x++)
                if(x!=6 && y%3==1)stencil[1+x+y*16]=Vector4.One;
            frame.Windows=new(stencil);
            foreach(var eye in new[]{Vector3.UnitZ,frame.Scale.Eye,Vector3.Normalize(new Vector3(-.45f,.6f,.55f))})
            {
                frame.Eye=eye;
                var sun=Vector3.Normalize(new Vector3(0,-1,frame.Scale.ZScale));
                frame.Sky=frame.Sky with {Beam=new(3),Direction=sun};
                gpu.Composite(frame,new(target));
                var image=read(target);
                var axis=frame.Scale.Stored(eye);
                float reach=Math.Min(64,48/axis.Z);
                float s=Math.Clamp((.45f-Vector3.Dot(eye,sun))/1.3f,0,1);
                float gain=3*4*255*(.58f+1.05f*s*s*(3-2*s))*(1-MathF.Exp(-.121f*reach/48));
                const int steps=4096;
                int peak=0,litPixels=0;
                for(int y=81;y<=112;y++)for(int x=151;x<=174;x++)
                {
                    int lit=0;
                    for(int i=0;i<steps;i++)
                    {
                        float d=(i+.5f)*reach/steps;
                        float dy=y+.5f-80+d*axis.Y;
                        int u=(int)MathF.Floor(x+.5f-152+d*axis.X);
                        int v=(int)MathF.Floor(32-d*axis.Z-dy);
                        if(dy>3.01f && (uint)u<16 && (uint)v<32 && stencil[1+u+16*v].X!=0)lit++;
                    }
                    int expected=Math.Clamp((int)MathF.Round(gain*lit/steps),0,255);
                    if(expected>0)litPixels++;
                    peak=Math.Max(peak,Math.Abs(expected-(int)(image[y*frame.Width+x]&255)));
                }
                check(litPixels>80 && peak<=2,$"thin glass matches 4096 reference samples at {eye} (peak error {peak}, {litPixels} lit)");
            }
        }
        finally{(frame.Sky,frame.Scale,frame.Shadows,frame.Eye,frame.Windows)=saved;}
    }

    internal static unsafe void Hardware(ShadowDevice gpu,uint target,Func<uint,uint[]> read,
        Action<bool,string> check,bool benchmark,ShadowContext host,GpuFrame frame)
    {
        var savedMode=gpu.Grids;
        var savedInspection=gpu.Inspect;
        var savedAir=gpu.Air;
        var savedScope=gpu.AirScope;
        gpu.AirScope=AirSource.All;
        gpu.Grids=ProbeMode.Exact;
        gpu.SetAir(AirMode.Only);
        frame.Fixtures.Clear();
        frame.Sky=Sky.Interior with {Beam=new(1,.8f,.5f)};
        int w=frame.Width,h=frame.Height;
        var floor=frame.Landscape;
        var screen=new MeshBuilder();
        void Cover(int left,int right,int z)=>screen.Quad(new(left,0,z),new(right,0,z),new(right,h,z),new(left,h,z));
        Cover(32,72,96);
        Cover(86,128,43);
        var leaves=screen.Finish();
        frame.Landscape=new[]{floor[0],new ModelInstance(leaves,default)};
        void Draw()=>gpu.Composite(frame,new(target));
        uint[] Image(){Draw();return read(target);}
        int Red(uint[] image,int x,int y=96)=>(int)(image[y*w+x]&255);
        try
        {
            var only=Image();
            int full=Red(only,80),half=Red(only,102),dark=Red(only,60);
            check(full>30 && dark==0 && half>full*.37f && half<full*.61f,
                $"illuminated air follows the visible ray length under two canopies and their opening ({dark}, {half}, {full})");
            int depths=gpu.DepthPasses;
            check(Image().SequenceEqual(only) && gpu.DepthPasses==depths,
                "stationary air reuses the surface shadow maps exactly without shimmer");
            frame.Moving=new[]{new ModelInstance(leaves,new(38,0,0))};
            check(Red(Image(),80)==0,"a posed mesh can close the beam between two roofs");
            frame.Moving=Array.Empty<ModelInstance>();
            check(Red(Image(),80)==full,"removing a moving caster uncovers the beam immediately");
            var cell=frame.Data[w*96+80];
            void Surface(int x,float z, bool actor=false,float baseZ=0)
            {
                frame.Store(w*96+x,cell with {
                    Position=new(x+.5f,96.5f,z,actor?3:1),
                    SkyReflection=new(0,0,0,z-baseZ),Glow=new(0,0,0,baseZ)
                });
            }
            Surface(74,36);Surface(75,120,false,120);Surface(76,120,true,120);
            Surface(77,36,true);Surface(78,96);
            var altitude=Image();
            check(Red(altitude,74)>0 && Red(altitude,74)<full*.6f &&
                  Red(altitude,74)==Red(altitude,77) && Red(altitude,78)==0,
                "the air layer fades over tall roofs and moving canopies with identical local height");
            check(Red(altitude,75)==full && Red(altitude,76)==full,
                "raising the whole foundation leaves mist at ground level");
            for(int x=74;x<=78;x++)Surface(x,0);
            frame.Eye=frame.Scale.Eye;
            check(Red(Image(),60,66)==0 && Red(Image(),102,66)==0,
                "stored vertical correction places the 30 degree camera ray below the overhang");
            frame.Eye=Vector3.UnitZ;
            gpu.SetAir(AirMode.Off);
            var original=Image();
            gpu.SetAir(AirMode.Soft);var soft=Image();
            gpu.SetAir(AirMode.Strong);var strong=Image();
            check(Red(original,102)==0 && Red(soft,102)>0 && Red(strong,102)>Red(soft,102),
                "only the lit part of the air column adds light over a shadowed floor");
            gpu.Inspect=LightInspection.Direct;
            check(Image().SequenceEqual(original),"the isolated direct channel contains no air");
            gpu.SetAir(AirMode.Off);
            check(Image().SequenceEqual(original),"disabling air reproduces the original compositor output");
            frame.Sky=Sky.Interior;
            gpu.SetAir(AirMode.Only);
            check(Image().All(p=>(p&0xffffff)==0),"the sun emits no shafts after nightfall");
            var shadeWall=new MeshBuilder();
            shadeWall.Quad(new(180,32,0),new(180,157,0),new(180,157,100),new(180,32,100));
            var divider=new ModelInstance(shadeWall.Finish(),default);
            frame.Landscape=new[]{floor[0],divider};
            frame.Source=new(172.5f,96.5f,32f);
            var cursor=Image();
            check(Red(cursor,168)>20 && Red(cursor,187)==0,
                $"the cursor lights visible air at night and stops at a real wall ({Red(cursor,168)}, {Red(cursor,187)})");
            frame.Source=new(194.5f,96.5f,32f);
            var other=Image();
            check(Red(other,168)==0 && Red(other,187)>20,
                "the cursor shaft changes sides without a stale column");
            frame.Landscape=new[]{floor[0]};
            frame.Moving=new[]{divider};
            check(Red(Image(),168)==0,"the cursor air column respects moving shadow cubes");
            frame.Moving=Array.Empty<ModelInstance>();
            check(Red(Image(),168)>0,"an exposed column lights again after removing a moving object");
            frame.Landscape=new[]{floor[0],divider};
            frame.Fixtures.Add(new(new(173,96,19),new(1,.4f,.1f),96));
            gpu.AirScope=AirSource.Fixtures;
            var hearth=Image();
            check(Red(hearth,166)>20 && Red(hearth,187)==0 &&
                  Red(hearth,166)>3*(hearth[96*w+166]>>16&255),
                "warm fixture air reuses the static occluder and excludes the cursor");
            frame.Fixtures[0]=frame.Fixtures[0] with {Color=new(.04f,.35f,1f)};
            var tv=Image();
            check((tv[96*w+166]>>16&255)>3*Red(tv,166) && Red(tv,187)==0,
                "the next television color reaches the same air without seeping through the wall");
            gpu.AirScope=AirSource.Sun;
            check(Image().All(p=>(p&0xffffff)==0),"solar inspection excludes the live TV and lamp");
            gpu.AirScope=AirSource.Cursor;
            check(Red(Image(),187)>20 && Red(Image(),166)==0,"cursor inspection excludes fixture lighting");
            gpu.AirScope=AirSource.All;
            frame.Fixtures.Clear();
            frame.Source=new(-500,0,0);
            frame.Landscape=new[]{floor[0],new ModelInstance(leaves,default)};
            if(!benchmark)return;

            // The on/off comparison shares the same real triangle buffers
            // and includes moving-caster rebuilds in both modes.
            frame.Sky=Sky.Review;
            frame.Eye=frame.Scale.Eye;
            var sync=(delegate* unmanaged<void>)host.Get("Finish");
            foreach(bool moving in new[]{false,true})
            foreach(var mode in new[]{AirMode.Off,AirMode.Strong,AirMode.Strong,AirMode.Off})
            {
                gpu.SetAir(mode);
                var ms=new double[120];
                for(int n=-20;n<ms.Length;n++)
                {
                    if(moving)frame.Moving=new[]{new ModelInstance(leaves,new(95+65*MathF.Sin(.05f*n),0,0))};
                    sync();
                    long before=Stopwatch.GetTimestamp();
                    Draw();
                    sync();
                    if(n>=0)ms[n]=Stopwatch.GetElapsedTime(before).TotalMilliseconds;
                }
                Array.Sort(ms);
                Console.WriteLine($"Air {mode} motion {moving} median {ms[60]:F2} p95 {ms[114]:F2} max {ms[119]:F2} ms");
            }
        }
        finally
        {
            gpu.AirScope=savedScope;
            gpu.SetAir(savedAir);gpu.Inspect=savedInspection;gpu.Grids=savedMode;
        }
    }
}
