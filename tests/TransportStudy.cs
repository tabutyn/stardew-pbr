using System.Diagnostics;
using System.Numerics;

namespace StardewPBR;

// A repeatable photometric measurement with a native-size floor and a
// full-height one-texel partition. Uses the production submission path.
// --transport-study <output directory> <face>x<width>x<levels> ...
internal static unsafe class TransportStudy
{
    internal static void Run(ShadowDevice gpu,uint target,ShadowContext host,Func<uint,uint[]> read,string[] args)
    {
        if(args.Length<2)throw new ArgumentException("Specify output folder and one or more grids, e.g. 4x128x7");
        Directory.CreateDirectory(args[0]);
        if(args[1].StartsWith("sky",StringComparison.Ordinal)){SkyStudy.Run(gpu,target,host,args);return;}
        const int w=320,h=180;
        var saved=RenderSettings.Current;
        var sync=(delegate* unmanaged<void>)host.Get("Finish");
        try
        {
            RenderSettings.Current=new(){IsolateCeiling=true,Fixtures=false,Ceiling=new(){Power=140,Size=44}};
            var world=new WorldGeometry {CeilingRooms=new[]{new CeilingRoom(new(166,92),new(124,160))}};
            var ink=new byte[3*w*h];
            for(int i=0;i<w*h;i++)
            {
                bool rug=i%w is >=154 and <181 && i/w is >=79 and <103;
                ink[i*3]=(byte)(rug?230:155);ink[i*3+1]=(byte)(rug?26:130);ink[i*3+2]=(byte)(rug?12:112);
            }
            var scene=new Scene(new Frame(w,h,ink,new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
                Array.Empty<Vector2>()){Indoors=true,Reconstruction=Reconstruction.Game,World=world});
            var packet=new Lighting(scene).Snapshot(16,130,Sky.At(720,1140,1200,0,0).Inside(),0,Options.Default);
            var barrier=new MeshBuilder();
            barrier.Quad(new(117,0,0),new(117,h,0),new(117,h,72),new(117,0,72));
            var upright=new MeshBuilder();
            upright.Quad(new(197,88,0),new(197,97,0),new(197,97,24),new(197,88,24));
            packet.Landscape=packet.Landscape.Append(new ModelInstance(barrier.Finish(),default))
                .Append(new ModelInstance(upright.Finish(),default)).ToArray();
            if(packet.Fixtures.Count==0 || !packet.Isolated)throw new InvalidOperationException("No isolated panel");
            gpu.SetAir(AirMode.Off);
            void Draw()=>gpu.Composite(packet,new(target));
            gpu.Watch(LightImage.Off);
            Draw();
            foreach(string name in args.Skip(1))
            {
                int[] code=name.Split('x').Select(int.Parse).ToArray();
                var q=new ProbeQuality(code[0],code[1],code[2]);
                gpu.RequestGrid(q);
                if(gpu.GridMessage!=null){Console.WriteLine($"SKIP {name} {gpu.GridMessage}");continue;}
                Draw();sync();
                if(gpu.Quality!=q)throw new Exception("Rejected grid "+name+" "+gpu.GridMessage);
                int warm=gpu.VolumeIterations+1;
                for(int i=0;(gpu.VolumeIterations<warm || gpu.ReturnPending) && i<q.Steps*3;i++)Draw();
                sync();
                var times=new List<double>();
                int goal=gpu.VolumeIterations+3;
                while((gpu.VolumeIterations<goal || gpu.ReturnPending) && times.Count<4*q.Steps)
                {
                    long start=Stopwatch.GetTimestamp();
                    Draw();sync();
                    times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                }
                if(gpu.VolumeIterations<goal || gpu.ReturnPending)throw new Exception("Field stopped updating "+name);
                times.Sort();
                double Percentile(double p)=>times[(int)(p*(times.Count-1))];
                gpu.AuditCamera=true;
                gpu.Watch(LightImage.Sites);
                gpu.SelectSheet(SiteLayer.Floor,SiteValue.Incoming,0);
                Draw();
                var image=gpu.Picture??throw new Exception("missing surface sheet");
                var pixels=read(target);
                if(gpu.AuditCamera || gpu.CameraHits!=gpu.CameraTotal || gpu.CameraTotal!=w*h)
                    throw new Exception($"Only {gpu.CameraHits} of {gpu.CameraTotal} receivers matched their surfaces");
                var match=gpu.CameraAudit!;
                gpu.SelectSheet(SiteLayer.Floor,SiteValue.Outgoing,0);
                gpu.PinSurface(142,80);
                Draw();
                var outgoing=gpu.Picture??throw new Exception("missing outgoing radiance");
                var point=outgoing.Sites?.Reading??throw new Exception("missing contact");
                float closure=Vector3.Distance(point.Radiance,point.Sun+point.Panel+point.Other+point.Reflected);
                float drift=0;
                int maximum=0,over=0;
                for(int i=0;i<match.Length;i++)
                {
                    var v=match[i];
                    var b=outgoing.Pixels[i];
                    drift=Math.Max(drift,Math.Max(Math.Abs(v.X-b.X),Math.Max(Math.Abs(v.Y-b.Y),Math.Abs(v.Z-b.Z))));
                    // Exclude the footprint of the isolated lamp drawn in
                    // front of the camera. It is not part of the floor.
                    if(i%w>=141 && i%w<=191)continue;
                    int error=0;
                    for(int k=0;k<3;k++)
                    {
                        int expected=(int)MathF.Round(255*SurfaceRadiometry.Display(gpu.ProjectedAudit![i][k]));
                        error=Math.Max(error,Math.Abs(expected-(int)(pixels[i]>>(8*k)&255)));
                    }
                    maximum=Math.Max(error,maximum);if(error>1)over++;
                }
                Console.WriteLine($"MATCH {gpu.CameraHits} raw={drift:G3} pin={closure:G3} display={over}/{maximum}");
                if(image.Width!=w || image.Height!=h || image.Pixels.Any(p=>!float.IsFinite(p.LengthSquared())))
                    throw new Exception("invalid floor");
                double Mean(int x0,int x1)=>image.Pixels.Where((_,i)=>i%w>=x0 && i%w<x1).Average(v=>v.X);
                double blocked=Mean(10,107),lit=Mean(135,198);
                double rough=0;
                for(int y=35;y<140;y++)for(int x=135;x<194;x++)
                {
                    int i=x+y*w;
                    rough+=Math.Abs(image.Pixels[i-1].X-2*image.Pixels[i].X+image.Pixels[i+1].X);
                }
                Console.WriteLine(FormattableString.Invariant($"GRID {name} p50={Percentile(.50):F3} p95={Percentile(.95):F3} max={times[^1]:F3} sweep={times.Sum()/3:F2} gpu={gpu.VolumeGpuMs:F2} mem={gpu.VolumeBytes/1048576.0:F2} leak={blocked/Math.Max(.0000001,lit):G5} mean={lit:G5} curvature={rough/(59*105):G5} layers={string.Join(',',gpu.VolumeLayerMs.Take(q.Levels).Select(v=>v.ToString("F1")))}"));
                using var f=new BinaryWriter(File.Create(Path.Combine(args[0],name+".bin")));
                f.Write(w);f.Write(h);
                for(int i=0;i<w*h;i++)
                {
                    var v=image.Pixels[i];
                    f.Write(v.X);f.Write(v.Y);f.Write(v.Z);f.Write(pixels[i]);
                }
                gpu.Watch(LightImage.Off);
                if(!(lit>0))throw new Exception("No light returned from ceiling "+name);
            }
        }
        finally{RenderSettings.Current=saved;}
    }
}
