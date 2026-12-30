using System.IO.Compression;
using System.Numerics;
using System.Text.Json;

namespace StardewPBR;

// Deliberately opt-in. The live solver does not allocate, read back or
// iterate over the inspection volumes during normal gameplay.
internal sealed unsafe partial class ShadowDevice
{
    internal sealed record AtlasRequest(string Directory,Scene Scene,Vector3? Center,Action<string> Report);
    internal AtlasRequest? Atlas;
    int atlasWait;
    internal void CancelAtlas()
    {
        var request=Atlas;
        Atlas=null;atlasWait=0;
        request?.Report("Atlas cancelled. Stand still in one location with Cascades enabled and retry.");
    }
    void PendingAtlas(GpuFrame data)
    {
        if(Atlas is not { } request)return;
        if(request.Scene==data.World && Grids==ProbeMode.Cascades && QueuedProbes!=0 && ++atlasWait<180)
        {
            PendingLights=true;
            return;
        }
        if(request.Scene!=data.World || Grids!=ProbeMode.Cascades || QueuedProbes!=0 ||
            chartScene==null || !chartScene.TryGetTarget(out var active) || active!=request.Scene)
        {
            CancelAtlas();
            return;
        }
        Atlas=null;atlasWait=0;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var location=data.Scale.Physical(data.Focus);
            var center=request.Center??new Vector3(location.X,location.Y,Math.Max(0,location.Z-16));
            var corner=ProbeVolume.Corner(center);
            var tree=new ProbeVolume.Tree(data.Landscape,data.Scale,corner);
            var raw=TraceAtlas(data,tree,corner);
            var area=request.Scene.Frame.Area;
            var meta=JsonSerializer.Serialize(new {
                x=corner.X+area.X,y=corner.Y+area.Y,z=corner.Z,scale=data.Scale.ZScale,
                minutes=data.Sky.PreviewMinutes,triangles=tree.Triangles,gpu=Renderer,ms=watch.ElapsedMilliseconds,
                width=ProbeVolume.Width,height=ProbeVolume.Height,
                levels=Enumerable.Range(0,ProbeVolume.Levels).Select(i=>new ProbeVolume(i)).Select(g=>new {
                    nx=g.Columns,ny=g.Rows,nz=g.Layers,side=g.Resolution,step=g.Pitch,start=g.Start,end=g.End
                })
            });
            var report=request.Report;
            var directory=request.Directory;
            // No scene references or GL work on the writer.
            _=Task.Run(()=>WriteAtlas(directory,meta,raw,report));
        }
        catch(Exception e){request.Report("Probe bake failed. "+e.Message);}
    }

    static void WriteAtlas(string directory,string metadata,byte[][] packets,Action<string> report)
    {
        try
        {
            Directory.CreateDirectory(directory);
            using var template=typeof(ShadowDevice).Assembly.GetManifestResourceStream("StardewPBR.ProbeAtlas")
                ??throw new InvalidDataException("Missing probe atlas template");
            using var reader=new StreamReader(template);
            var html=reader.ReadToEnd().Split("/*PACKETS*/");
            if(html.Length!=2)throw new InvalidDataException("Invalid probe atlas template");
            string path=Path.Combine(directory,$"ProbeAtlas-{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}.html");
            using(var file=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)))
            {
                file.Write(html[0].Replace("/*META*/",metadata));
                foreach(byte[] raw in packets)
                {
                    using var packet=new MemoryStream();
                    using(var gzip=new GZipStream(packet,CompressionLevel.Fastest,true))gzip.Write(raw);
                    file.Write('"');file.Write(Convert.ToBase64String(packet.GetBuffer(),0,(int)packet.Length));file.WriteLine("\",");
                }
                file.Write(html[1]);
            }
            report("Saved probe atlas "+path);
        }
        catch(Exception e){report("Could not save probe atlas. "+e.Message);}
    }

    // The production context already owns the world chart and the
    // material lobe. Trace the very same caster triangles, in physical XYZ.
    byte[][] TraceAtlas(GpuFrame data,ProbeVolume.Tree tree,Vector3 corner)
    {
        var map=data.World!;
        var nodes=new Image();var heights=new Image();
        var first=new Image();var local=new Image();var child=new Image();var parent=new Image();
        uint program=0;
        var packets=new byte[6*ProbeVolume.Levels][];
        var parameter=(delegate* unmanaged<uint,uint,int,void>)gl.Get("TexParameteri");
        var send=(delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D");
        try
        {
            string outputs=gl.Legacy?
                "#define MULT gl_FragData[0]\n#define ADD gl_FragData[1]\n#define SCATTER gl_FragData[2]\n#define SAMPLE texture2D\n":
                "out vec4 results[3];\n#define MULT results[0]\n#define ADD results[1]\n#define SCATTER results[2]\n#define SAMPLE texture\n";
            program=Link(GpuShader.Vertex,outputs+GpuShader.VolumeTrace);
            use(program);
            int At(string name)=>Location(program,name);
            void Sampler(string name,int slot,Image texture)
            {
                number(At(name),slot);Unit(slot);bindTexture(Texture,texture.Id);
            }
            Unit(0);
            Allocate(nodes,ProbeVolume.Tree.Row,tree.Stream.Length/ProbeVolume.Tree.Row,false);
            fixed(Vector4* p=tree.Stream)send(Texture,0,0,0,nodes.W,nodes.H,RGBA,Float,p);
            Allocate(heights,map.W,map.H,false);
            fixed(float* p=map.Height)send(Texture,0,0,0,map.W,map.H,0x1903,Float,p);
            Sampler("nodes",0,nodes);Sampler("senders",1,outgoing);Sampler("lobes",2,scattered);
            Sampler("cells",3,geometry);Sampler("surfaceZ",4,heights);
            four(At("treeSize"),nodes.W,nodes.H,tree.Size,data.Scale.ZScale);
            four(At("space"),map.W,map.H,geometry.W,geometry.H);
            triple(At("corner"),corner.X,corner.Y,corner.Z);
            Unit(6);
            foreach(var buffer in new[]{parent,child})
            {
                Allocate(buffer,1,1,false);
                parameter(Texture,0x2800,0x2601);parameter(Texture,0x2801,0x2601);
            }
            const int w=ProbeVolume.Width,h=ProbeVolume.Height;
            for(int face=0;face<6;face++)
            for(int i=ProbeVolume.Levels-1;i>=0;i--)
            {
                var level=new ProbeVolume(i);
                int rows=h*level.Layers;
                Sampler("coarser",5,parent);
                Unit(6);
                Allocate(first,w,rows,false);Allocate(local,w,rows,false);Allocate(child,w,rows,false);
                four(At("counts"),level.Columns,level.Rows,level.Layers,level.Resolution);
                four(At("limits"),level.Start,level.End,ProbeVolume.Reach,face);
                triple(At("image"),w,h,level.Pitch);
                DrawProbe(0,0,w,rows,-1,first,local,child);
                // Each channel has half-float linear RGB plus a signed
                // distance or transmittance. Keep full precision until export.
                int stride=w*rows*8;
                var bytes=packets[6*i+face]=new byte[stride*3];
                fixed(byte* p=bytes)
                {
                    int offset=0;
                    foreach(var image in new[]{first,local,child})
                    {
                        bindTexture(Texture,image.Id);
                        ((delegate* unmanaged<uint,int,uint,uint,void*,void>)gl.Get("GetTexImage"))
                            (Texture,0,RGBA,0x140B,p+offset);
                        offset+=stride;
                    }
                }
                CheckError();
                (parent,child)=(child,parent);
            }
            return packets;
        }
        finally
        {
            use(composite);
            if(program!=0)((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(program);
            foreach(var texture in new[]{nodes,heights,first,local,child,parent})
            {
                uint id=texture.Id;
                if(id!=0)((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteTextures"))(1,&id);
            }
            Unit(0);
        }
    }
}
