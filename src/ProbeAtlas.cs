using System.IO.Compression;
using System.Numerics;
using System.Text.Json;

namespace StardewPBR;

// Deliberately opt-in. The live solver does not allocate, read back or
// iterate over the inspection volumes during normal gameplay.
internal sealed unsafe partial class ShadowDevice
{
    internal sealed record AtlasRequest(string Directory,Scene Scene,Vector3? Center,Action<string> Report,bool Live=false);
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
        if(request.Scene==data.World && Directional && QueuedProbes!=0 && ++atlasWait<180)
        {
            PendingLights=true;
            return;
        }
        if(request.Scene!=data.World || !Directional || QueuedProbes!=0 ||
            request.Live && (Grids!=ProbeMode.Volume || !volumeReady || displayPlan!=volumePlan) ||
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
            var live=request.Live?displayPlan:null;
            var corner=live?.Corner??ProbeVolume.Corner(center);
            var tree=request.Live?null:new ProbeVolume.Tree(data.Landscape,data.Scale,corner,request.Scene);
            var raw=TraceAtlas(data,tree,corner,live);
            var area=request.Scene.Frame.Area;
            var meta=JsonSerializer.Serialize(new {
                x=corner.X+area.X,y=corner.Y+area.Y,z=corner.Z,scale=data.Scale.ZScale,
                minutes=data.Sky.PreviewMinutes,live=request.Live,triangles=tree?.Triangles??volumeTriangles,gpu=Renderer,ms=watch.ElapsedMilliseconds,
                width=live?.Width??ProbeVolume.Width,height=live?.Height??ProbeVolume.Height,
                levels=Enumerable.Range(0,ProbeVolume.Levels).Select(i=>new ProbeVolume(i,live)).Select(g=>new {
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

    // One transport program for live and diagnostic rays. All temporary
    // bindings use the same private context as the native triangle shadows.
    uint volumeProgram;
    PaneLocations volumePanes;
    readonly Dictionary<string,int> volumeUniforms=new();
    int V(string name)
    {
        if(!volumeUniforms.TryGetValue(name,out int loc))volumeUniforms[name]=loc=Location(volumeProgram,name);
        return loc;
    }
    void VolumeSampler(string name,int slot,Image image)
    {
        number(V(name),slot);Unit(slot);bindTexture(Texture,image.Id);
    }
    void UploadVolume(Image nodes,Image heights,ProbeVolume.Tree tree,Vector4[]? paint,Scene scene)
    {
        var send=(delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D");
        Unit(0);
        Allocate(nodes,ProbeVolume.Tree.Row,tree.Stream.Length/ProbeVolume.Tree.Row,false);
        fixed(Vector4* p=tree.Stream)send(Texture,0,0,0,nodes.W,nodes.H,RGBA,Float,p);
        if(paint==null)return; // camera move within the same landscape
        Allocate(heights,scene.W,scene.H,false);
        fixed(Vector4* p=paint)send(Texture,0,0,0,scene.W,scene.H,RGBA,Float,p);
    }
    void BindVolume(GpuFrame data,Image nodes,Image heights,int words,Vector3 corner,int operation)
    {
        if(volumeProgram==0)
        {
            string outputs=gl.Legacy?
                "#define MULT gl_FragData[0]\n#define ADD gl_FragData[1]\n#define SCATTER gl_FragData[2]\n#define REFERENCE gl_FragData[3]\n#define SAMPLE texture2D\n":
                "out vec4 results[4];\n#define MULT results[0]\n#define ADD results[1]\n#define SCATTER results[2]\n#define REFERENCE results[3]\n#define SAMPLE texture\n";
            volumeProgram=Link(GpuShader.Vertex,outputs+GpuShader.VolumeTrace);
            volumePanes=PaneUniforms(volumeProgram);
        }
        use(volumeProgram);
        number(V("operation"),operation);
        number(V("cutaway"),roomReturn && nodes==volumeNodes?1:0);
        BindEnvironment(data,V);
        BindWindows(data,volumePanes);
        four(V("tileGrid"),tiles.Left,tiles.Top,tiles.Width,tiles.Height);
        triple(V("tableSize"),listMap.W,listMap.H,FixtureTiles.Side);
        triple(V("atlas"),geometry.W,geometry.H,data.Scale.ZScale);
        four(V("localGrid"),columns,rows,side,data.Sky.OutdoorExposure);
        VolumeSampler("nodes",0,nodes);VolumeSampler("sunDepth",1,sunLand.Depth);
        VolumeSampler("surfaceZ",2,heights);VolumeSampler("cursorDepth",3,lampLand.Depth);
        VolumeSampler("coarser",4,field);VolumeSampler("fixtures",5,fixedLamps.Depth);
        VolumeSampler("cached",6,field);VolumeSampler("lightTable",7,listMap);
        VolumeSampler("finishMap",15,finishes);
        VolumeSampler("parentHits",10,field);
        bool ceiling=roomReturn && ceilingKey.HasValue && (operation==2 || operation==0 && nodes==volumeNodes);
        var key=ceilingKey.GetValueOrDefault();
        VolumeSampler("roomLight",12,ceiling?ceilingMap:field);
        four(V("roomArea"),key.X,key.Y,ceiling?ceilingMap.W:0,ceiling?ceilingMap.H:0);
        four(V("treeSize"),nodes.W,nodes.H,words,data.Scale.ZScale);
        four(V("space"),heights.W,heights.H,geometry.W,geometry.H);
        triple(V("corner"),corner.X,corner.Y,corner.Z);
    }
    void RestoreVolumeBindings()
    {
        use(composite);
        Unit(2);bindTexture(Texture,sunPose.Depth.Id);
        Unit(4);bindTexture(Texture,lampPose.Depth.Id);
        Unit(0);bindTexture(Texture,field.Id);
    }
    void VolumeUniforms(ProbeVolume level,int width,int height,int face)
    {
        four(V("counts"),level.Columns,level.Rows,level.Layers,level.Resolution);
        four(V("limits"),level.Start,level.End,level.Reach,face);
        triple(V("image"),width,height,level.Pitch);
    }
    byte[][] TraceAtlas(GpuFrame data,ProbeVolume.Tree? tree,Vector3 corner,ProbeBox? live)
    {
        var map=data.World!;
        var nodes=new Image();var heights=new Image();
        var first=new Image();var local=new Image();var child=new Image();var parent=new Image();
        var reference=new Image();var previous=new Image();
        var packets=new byte[6*ProbeVolume.Levels][];
        try
        {
            if(tree!=null)
            {
                UploadVolume(nodes,heights,tree,ProbeVolume.Paint(map),map);
                BindVolume(data,nodes,heights,tree.Size,corner,0);
            }
            else BindVolume(data,volumeNodes,volumePaint,volumeWords,corner,0);
            Unit(8);
            foreach(var buffer in new[]{parent,child,previous,reference})
            {
                Allocate(buffer,1,1,false);
            }
            int w=live?.Width??ProbeVolume.Width,h=live?.Height??ProbeVolume.Height;
            for(int face=0;face<6;face++)
            for(int i=ProbeVolume.Levels-1;i>=0;i--)
            {
                var level=new ProbeVolume(i,live);
                int rows=h*level.Layers;
                VolumeSampler("coarser",4,parent);
                VolumeSampler("parentHits",10,previous);
                Unit(8);
                Allocate(first,w,rows,false);Allocate(local,w,rows,false);Allocate(child,w,rows,false);
                Allocate(reference,w,rows,false);
                VolumeUniforms(level,w,h,face);
                DrawProbe(0,0,w,rows,-1,first,local,child,reference);
                // Reference follows the same [near, reach) interval as
                // merged, including when a closer surface hides that band.
                int stride=w*rows*8;
                var bytes=packets[6*i+face]=new byte[stride*4];
                fixed(byte* p=bytes)
                {
                    int offset=0;
                    foreach(var image in new[]{first,local,child,reference})
                    {
                        if(!live.HasValue || image!=child)
                        {
                            bindTexture(Texture,image.Id);
                            ((delegate* unmanaged<uint,int,uint,uint,void*,void>)gl.Get("GetTexImage"))
                                (Texture,0,RGBA,0x140B,p+offset);
                        }
                        offset+=stride;
                    }
                }
                (previous,reference)=(reference,previous);
                CheckError();
                (parent,child)=(child,parent);
            }
            // Read each of the four real game textures once. Full rays
            // and isolated intervals above use the same probe origins.
            if(live.HasValue)
            {
                Unit(8);
                var saved=new byte[6*w*h*live.Value.Z*8];
                for(int i=0;i<ProbeVolume.Levels;i++)
                {
                    int rows=h*(live.Value.Z>>i);
                    bindTexture(Texture,bands[i].Id);
                    fixed(byte* p=saved)
                        ((delegate* unmanaged<uint,int,uint,uint,void*,void>)gl.Get("GetTexImage"))
                            (Texture,0,RGBA,0x140B,p);
                    CheckError();
                    for(int face=0;face<6;face++)
                    for(int row=0;row<rows;row++)
                        System.Buffer.BlockCopy(saved,(row*6+face)*w*8,packets[6*i+face],(2*rows+row)*w*8,w*8);
                }
            }
            return packets;
        }
        finally
        {
            RestoreVolumeBindings();
            Unit(8);bindTexture(Texture,fixturePose.Depth.Id);
            foreach(var texture in new[]{nodes,heights,first,local,child,parent,previous,reference})
            {
                uint id=texture.Id;
                if(id!=0)((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteTextures"))(1,&id);
            }
            Unit(0);
        }
    }
}
