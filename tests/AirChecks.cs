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
            foreach(int side in new[]{1,-1})
            foreach(var eye in new[]{Vector3.UnitZ,frame.Scale.Eye,Vector3.Normalize(new Vector3(-.45f,.6f,.55f))})
            {
                stencil[0].Y=side>0?80:113;
                frame.Windows=new(stencil.ToArray());
                frame.Eye=eye;
                var sun=Vector3.Normalize(new Vector3(0,-side,frame.Scale.ZScale));
                frame.Sky=frame.Sky with {Beam=new(3),Direction=sun};
                gpu.Composite(frame,new(target));
                var image=read(target);
                var axis=frame.Scale.Stored(eye);
                float reach=Math.Min(64,48/axis.Z);
                float s=Math.Clamp((.45f-Vector3.Dot(eye,sun))/1.3f,0,1);
                float gain=3*2.5f*255*(.58f+1.05f*s*s*(3-2*s))*(1-MathF.Exp(-.19f*reach/48));
                const int steps=4096;
                int peak=0,litPixels=0;
                for(int y=81;y<=112;y++)for(int x=151;x<=174;x++)
                {
                    int lit=0;
                    for(int i=0;i<steps;i++)
                    {
                        float d=(i+.5f)*reach/steps;
                        float dy=side*(y+.5f-stencil[0].Y+d*axis.Y);
                        int u=(int)MathF.Floor(x+.5f-152+d*axis.X);
                        int v=(int)MathF.Floor(32-d*axis.Z-dy);
                        if(dy>3.01f && (uint)u<16 && (uint)v<32 && stencil[1+u+16*v].X!=0)lit++;
                    }
                    int expected=Math.Clamp((int)MathF.Round(gain*lit/steps),0,255);
                    if(expected>0)litPixels++;
                    peak=Math.Max(peak,Math.Abs(expected-(int)(image[y*frame.Width+x]&255)));
                }
                check(litPixels>80 && peak<=2,$"glass side {side} matches 4096 reference samples at {eye} (peak error {peak}, {litPixels} lit)");
            }
        }
        finally{(frame.Sky,frame.Scale,frame.Shadows,frame.Eye,frame.Windows)=saved;}
    }

    internal static unsafe void Hardware(ShadowDevice gpu,uint target,Func<uint,uint[]> read,
        Action<bool,string> check,bool benchmark,ShadowContext host,GpuFrame frame)
    {
        var savedWorld=frame.World;
        var savedInspection=gpu.Inspect;
        var savedAir=gpu.Air;
        var savedScope=gpu.AirScope;
        gpu.AirScope=AirSource.All;
        frame.World=null; // Isolate air from the surface lighting cache.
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
            // With vertical sunlight, each roof stops lighting in the
            // portion of the view ray below its physical height. Integrate
            // exponential density analytically, including oblique exits.
            (int Left,int Right,int Height)[] paired={(32,72,96),(86,128,43)};
            static float RoofTransmission(float x,Vector3 eye,float scale,float densityHeight,
                (int Left,int Right,int Height)[] blockers)
            {
                float end=eye.Z==0?72:Math.Min(72,48/eye.Z);
                float Mass(float d)=>eye.Z==0?d:1-MathF.Exp(-eye.Z*d/densityHeight);
                float Covered(float left,float right,float h)
                {
                    float bottom=0,top=eye.Z==0?end:Math.Min(end,h*scale/eye.Z);
                    if(MathF.Abs(eye.X)>.00001f)
                    {
                        float a=(left-x)/eye.X,b=(right-x)/eye.X;
                        bottom=Math.Max(0,Math.Min(a,b));top=Math.Min(top,Math.Max(a,b));
                    }
                    else if(x<left || x>=right)return 0;
                    return bottom<top?Mass(top)-Mass(bottom):0;
                }
                float shadow=0;
                foreach(var (left,right,height) in blockers)shadow+=Covered(left,right,height);
                return 1-shadow/Mass(end);
            }
            float expected=RoofTransmission(102.5f,frame.Eye,frame.Scale.ZScale,28,paired);
            check(full>30 && dark==0 && MathF.Abs(half-expected*full)<3,
                $"air under two canopies tracks integrated density above the lower roof ({dark}, {half}, {full}, expected {expected*full:F2})");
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
            int peakError=0,compared=0;
            double totalError=0;
            foreach(float yaw in new[]{0f,-.6f,.6f})
            foreach(float elevation in new[]{.5f,.70710678f,.9f})
            {
                float speed=MathF.Sqrt(1-elevation*elevation);
                frame.Eye=new(MathF.Sin(yaw)*speed,MathF.Cos(yaw)*speed,elevation);
                var exposure=Image();
                int clear=Red(exposure,208,66);
                for(int x=19;x<151;x++)
                {
                    float mass=RoofTransmission(x+.5f,frame.Eye,frame.Scale.ZScale,28,paired);
                    int error=Math.Abs(Red(exposure,x,66)-(int)MathF.Round(clear*mass));
                    totalError+=error;compared++;
                    peakError=Math.Max(peakError,error);
                }
            }
            check(peakError<=5 && totalError/compared<=.95,
                $"oblique air behind and in front of roof edges follows the physical ray at {compared} points, peak {peakError}, mean {totalError/compared:F3}");
            frame.Eye=frame.Scale.Eye;
            var registered=Image();
            check(Red(registered,60,66)==0 && Red(registered,102,66)>0 &&
                  Red(registered,102,66)<Red(registered,80,66),
                "the physical 30 degree ray clears a lower roof but stays under a tall one");
            // At a low angle, alternate narrow gaps and leaves. The slats
            // have known widths and heights, independent of the GPU atlas.
            var roofs=frame.Landscape;
            var canopy=new MeshBuilder();
            (int Left,int Right,int Height)[] strips={
                (44,48,80),(49,53,96),(56,57,56),(62,63,88),(67,75,78),
                (78,86,68),(87,89,64),(100,112,64),(115,116,92)
            };
            foreach(var (left,right,height) in strips)
                canopy.Quad(new(left,0,height),new(right,0,height),new(right,h,height),new(left,h,height));
            frame.Landscape=new[]{floor[0],new ModelInstance(canopy.Finish(),default)};
            int largest=0,rays=0;
            double square=0;
            foreach(float pitch in new[]{0f,.1f,.259f,.31f,.36f,.41f,.5f,.65f})
            foreach(float turn in new[]{-.55f,.55f,.95f})
            {
                float speed=MathF.Sqrt(1-pitch*pitch);
                frame.Eye=new(MathF.Sin(turn)*speed,MathF.Cos(turn)*speed,pitch);
                var image=Image();
                int lit=Red(image,208,66);
                for(int x=20;x<130;x++)
                {
                    float expectedAir=RoofTransmission(x+.5f,frame.Eye,frame.Scale.ZScale,28,strips);
                    int error=Math.Abs(Red(image,x,66)-(int)MathF.Round(lit*expectedAir));
                    largest=Math.Max(largest,error);square+=error*error;rays++;
                }
            }
            check(largest<=9 && Math.Sqrt(square/rays)<=2.5,
                $"sun shafts cross thin leaves and one-pixel gaps, {rays} rays, peak {largest}, RMS {Math.Sqrt(square/rays):F2}");
            frame.Landscape=roofs;
            frame.Eye=Vector3.UnitZ;
            gpu.SetAir(AirMode.Off);
            var original=Image();
            gpu.SetAir(AirMode.Soft);var soft=Image();
            gpu.SetAir(AirMode.Strong);var strong=Image();
            check(Red(original,102)==0 && Red(soft,102)>0 && Red(strong,102)>Red(soft,102),
                "only the lit part of the air column adds light over a shadowed floor");
            gpu.SetAir(AirMode.Shafts);
            var shafts=Image();
            check(shafts[96*w+208]==original[96*w+208] && shafts[96*w+60]==original[96*w+60] &&
                Red(shafts,80)-Red(original,80) is >=5 and <=8,
                $"shafts isolate the roof gap and preserve open sky and full shade (gap {Red(original,80)} to {Red(shafts,80)})");
            frame.Moving=new[]{new ModelInstance(leaves,new(38,0,0))};
            var closed=Image();
            gpu.SetAir(AirMode.Off);
            check(Red(closed,80)==Red(Image(),80),"a moving caster closes the gap without residual haze");
            frame.Moving=Array.Empty<ModelInstance>();
            var noon=frame.Sky;
            frame.Eye=frame.Scale.Eye;
            frame.Sky=Sky.At(1080,1120,1200,0,0);
            var evening=Image();
            gpu.SetAir(AirMode.Shafts);
            var filtered=Image();
            check(Red(evening,222)==Red(filtered,222),
                $"low sun over open ground has no veil from below-ground samples ({Red(evening,222)}, {Red(filtered,222)})");
            // Same geometry and view direction. Compare light added above
            // each sky's own direct-only reference, not raw floor brightness.
            (int Gap,int Edge,int Open) MorningLight(int minutes)
            {
                frame.Sky=Sky.At(minutes,1120,1200,0,0);
                gpu.SetAir(AirMode.Off);var off=Image();
                gpu.SetAir(AirMode.Strong);var air=Image();
                gpu.SetAir(AirMode.Shafts);var gaps=Image();
                int gap=0,edge=0;
                for(int y=32;y<120;y+=4)
                for(int x=8;x<160;x++)
                {
                    gap=Math.Max(gap,Red(gaps,x,y)-Red(off,x,y));
                    edge=Math.Max(edge,Red(air,x,y)-Red(off,x,y));
                }
                return (gap,edge,Red(gaps,222)-Red(off,222));
            }
            var dawn=MorningLight(360);var dusk=MorningLight(1120);
            // The reference gap added 44 and 42 red levels at full gain.
            // Allow a small margin for shadow-map sampling and quantization.
            check(dawn.Gap is >=9 and <=13 && dusk.Gap is >=9 and <=13 &&
                dawn.Gap>=.75f*dusk.Gap && dawn.Open==0 && dusk.Open==0,
                $"shafts through the dawn gap approach dusk without brightening clear ground ({dawn.Gap}, {dusk.Gap}, open {dawn.Open})");
            check(dawn.Edge>=40 && dawn.Edge>=.55f*dusk.Edge,
                $"Strong brings out partially sunlit columns at dawn ({dawn.Edge}, dusk {dusk.Edge})");
            frame.Sky=noon;
            frame.Eye=Vector3.UnitZ;
            gpu.SetAir(AirMode.Strong);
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
            frame.CursorGain=0;
            check(Red(Image(),168)==0,"muting the cursor clears the shaft at the old pointer");
            frame.CursorGain=1;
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
            gpu.SetAir(savedAir);gpu.Inspect=savedInspection;frame.World=savedWorld;
        }
    }
}
