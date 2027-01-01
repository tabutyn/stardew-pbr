using System.Diagnostics;
using System.Numerics;

namespace StardewPBR;

// An independent cosine integral. The floor, wall and sky are black,
// black and unit white, respectively. Only the open sky contributes.
// For a vertical rectangle at distance d, integrate
// d*z/(d*d+y*y+z*z)^2 over the rectangle and divide by pi.
internal static unsafe class SkyStudy
{
    internal static double Expected(double d,double height,double y,double length)
    {
        double a=Math.Sqrt(d*d+height*height);
        double F(double s)=>Math.Atan(s/d)-d/a*Math.Atan(s/a);
        return 1-(F(length-y)-F(-y))/(2*Math.PI);
    }

    // Cosine-weighted solid angle of a parallel rectangle at elevation z.
    // Integrate z² / (x²+y²+z²)² over its footprint independently of
    // the ray traversal, spatial filter and aperture quadrature.
    static double Roof(double x,double y,double z)
    {
        double F(double a,double b)
        {
            double r=Math.Sqrt(z*z+a*a);
            return a/r*Math.Atan(b/r);
        }
        double Corner(double a,double b)=>(F(a,b)+F(b,a))/(2*Math.PI);
        return 1-(Corner(192-x,140-y)-Corner(128-x,140-y)-Corner(192-x,40-y)+Corner(128-x,40-y));
    }

    internal static void Run(ShadowDevice gpu,uint target,ShadowContext host,string[] args,Action<bool,string>? check=null)
    {
        bool wide=args[1].Contains("wide"),tilt=args[1].Contains("tilt");
        int w=wide?640:320,h=wide?448:180;
        string? roof=args[1].Split('-').FirstOrDefault(s=>s.StartsWith("roof",StringComparison.Ordinal));
        int rise=roof==null?36:int.Parse(roof[4..]);
        bool across=args[1].Contains("across"),shift=args[1].Contains("shift");
        int wall=(across?h:w)/2-(shift?3:0),length=across?w:h;
        var saved=RenderSettings.Current;
        try
        {
            RenderSettings.Current=new(){Fixtures=false,NormalMaps=tilt,AmbientOcclusionPercent=args[1].Contains("-ao")?200:0};
            var scene=new Scene(new Frame(w,h,new byte[3*w*h],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()){Reconstruction=Reconstruction.Game,Area=shift?new(113,176,w,h):default});
            // A height-neutral normal map tilts a flat floor from 0 to 60
            // degrees in alternating directions. Its open sky integral is
            // (1+cosine)/2, including the horizon clipped by the plane.
            double Tilt(int x)=>Math.PI/3*x/(w-1.0);
            if(tilt)
                for(int i=0;i<w*h;i++)
                {
                    float angle=(float)Tilt(i%w)*(i/w%2==0?1:-1);
                    scene.Normal[i]=scene.Frame.Reconstruction.Physical(new(MathF.Sin(angle),0,MathF.Cos(angle)));
                }
            var packet=new Lighting(scene).Snapshot(1,1,Sky.Interior with {DiffuseSky=Vector3.One},0,
                Options.Default with {CursorGain=0,Normals=tilt,Torches=false});
            var mesh=new MeshBuilder();
            if(tilt)mesh.Quad(new(0,0,0),new(1,0,0),new(1,0,1),new(0,0,1));
            else if(roof!=null)mesh.Quad(new(w/2-32,h/2-50,rise),new(w/2+32,h/2-50,rise),
                new(w/2+32,h/2+50,rise),new(w/2-32,h/2+50,rise));
            else if(across)mesh.Quad(new(0,wall,0),new(w,wall,0),new(w,wall,rise),new(0,wall,rise));
            else mesh.Quad(new(wall,0,0),new(wall,h,0),new(wall,h,rise),new(wall,0,rise));
            packet.Landscape=packet.Landscape.Append(new ModelInstance(mesh.Finish(),default,0)).ToArray();
            var sync=(delegate* unmanaged<void>)host.Get("Finish");
            gpu.SetAir(AirMode.Off);
            void Draw()=>gpu.Composite(packet,new(target));
            Draw();
            double height=rise*scene.Frame.Reconstruction.ZScale;
            foreach(string name in args.Skip(2))
            {
                gpu.Watch(LightImage.Off);
                int[] code=name.Split('x').Select(int.Parse).ToArray();
                var quality=new ProbeQuality(code[0],code[1],code[2]);
                gpu.RequestGrid(quality);
                if(gpu.GridMessage!=null){Console.WriteLine($"SKIP {name} {gpu.GridMessage}");continue;}
                Draw();sync();
                if(gpu.Quality!=quality)throw new Exception("Rejected grid "+name+" "+gpu.GridMessage);
                int goal=gpu.VolumeIterations+1;
                var watch=Stopwatch.StartNew();
                for(int i=0;(gpu.VolumeIterations<goal || gpu.ReturnPending) && i<quality.Steps*3;i++)Draw();
                sync();watch.Stop();
                if(gpu.VolumeIterations<goal || gpu.ReturnPending)throw new Exception("No completed sweep for "+name);
                gpu.Watch(LightImage.Sites);
                gpu.SelectSheet(SiteLayer.Floor,SiteValue.Incoming,0);
                Draw();
                var image=gpu.Picture??throw new Exception("missing surface inspection");
                if(image.Width!=w || image.Height!=h)throw new Exception("missing floor");
                if(wide && check==null)
                {
                    using var values=new BinaryWriter(File.Create(Path.Combine(args[0],name+".f32")));
                    foreach(var p in image.Pixels)values.Write(p.X);
                }
                double bias=0,rmse=0,max=0,near=0,far=0;
                int count=0,n=0,m=0;
                using var file=check!=null?null:new StreamWriter(Path.Combine(args[0],name+".csv"));
                file?.WriteLine("position,d,expected,measured");
                for(int a=0;a<(across?h:w);a++)
                {
                    double d=Math.Abs(a+.5-wall);
                    for(int b=0;b<length;b++)
                    {
                        double expected=tilt?.5+.5*Math.Cos(Tilt(a)):roof!=null?Roof(a+.5-(w-320)/2,b+.5-(h-180)/2,height):Expected(d,height,b+.5,length);
                        double value=image.Pixels[across?a*w+b:b*w+a].X;
                        if(b==length/2)file?.WriteLine(FormattableString.Invariant($"{a},{d},{expected:G9},{value:G9}"));
                        if(Math.Abs(b-length/2+.5)>38)continue;
                        if(!double.IsFinite(value))throw new Exception("nonfinite sky");
                        double e=value-expected;
                        bias+=e;rmse+=e*e;max=Math.Max(max,Math.Abs(e));count++;
                        if((roof==null?d:Math.Abs(d-32))<20){near+=e*e;n++;}
                        if(d>(across?64:100)){far+=e*e;m++;}
                    }
                }
                check?.Invoke(Math.Sqrt(rmse/count)<.029 && max<.15,
                    $"projected sky visibility matches the finite rectangular cosine integral, {args[1]}");
                Console.WriteLine(FormattableString.Invariant($"SKY {name} rmse={Math.Sqrt(rmse/count):F5} near={Math.Sqrt(near/n):F5} far={Math.Sqrt(far/m):F5} max={max:F5} bias={bias/count:F5} sweep={watch.Elapsed.TotalMilliseconds:F0} mem={gpu.VolumeBytes/1048576.0:F2}"));
            }
        }
        finally
        {
            gpu.Watch(LightImage.Off);
            RenderSettings.Current=saved;
        }
    }
}
