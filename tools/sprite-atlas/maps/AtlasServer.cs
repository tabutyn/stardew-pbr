using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using StardewPBR;
using Camera=StardewPBR.Survey;

internal partial class Survey
{
    sealed record Lamp(float X,float Y);
    sealed record ViewRequest(string Map,int Season,Dictionary<string,string> Changes,
        int Width,int Height,float X,float Y,float? Z,float AnchorX,float AnchorY,
        float Zoom,float Yaw,float Pitch,bool Plain,bool Rebuild,int? TileX,int? TileY,string? Layer=null,bool TerrainOnly=false,
        TerrainSculpt? Draft=null,bool Solo=false,SpritePattern? Pattern=null,bool Thumbnail=false,bool OutlineUV=false,bool Lights=false,
        Lamp? KeyLight=null,Lamp? FillLight=null,bool Profile=false);
    sealed record PickRequest(long Frame,int X,int Y);
    static readonly JsonSerializerOptions web=new(JsonSerializerDefaults.Web);

    sealed partial class Session
    {
        Preview? scene;
        string? signature,drawingContext;
        Camera? camera;
        long frame,build;

        // The HTTP loop finishes its write before the next request. WebKit
        // copies the reply before releasing its queue. Keep one small drag
        // frame and one settled frame per session, independent of map count.
        sealed class Buffers(int count,int stride)
        {
            internal readonly uint[] Pixels=new uint[count];
            internal readonly float[] Depth=new float[count];
            internal readonly byte[] Packet=new byte[count*stride];
        }
        Buffers? drag,settled,thumbnail;
        Buffers Acquire(int count,int stride,bool preview)
        {
            ref var slot=ref (preview?ref thumbnail:ref (count<=560*560?ref drag:ref settled));
            if(slot==null || slot.Pixels.Length!=count || slot.Packet.Length!=count*stride)
                slot=new(count,stride);
            return slot;
        }

        internal byte[] Render(ViewRequest v,WebHeaderCollection headers,bool owners=false)
        {
            string path="Maps/"+v.Map;
            if(!maps.ContainsKey(path) || v.Season is <0 or >3 || v.Changes==null ||
                v.Width is <1 or >2048 || v.Height is <1 or >2048 || v.Width*v.Height>2200000 ||
                v.Pitch is <5 or >90 || v.Zoom is <=0 or >128 ||
                Math.Abs(v.X)>65536 || Math.Abs(v.Y)>65536 || Math.Abs(v.Z??0)>65536 ||
                Math.Abs(v.AnchorX)>100000 || Math.Abs(v.AnchorY)>100000 ||
                !float.IsFinite(v.X+v.Y+(v.Z??0)+v.AnchorX+v.AnchorY+v.Zoom+v.Yaw+v.Pitch))
                throw new InvalidDataException();
            if(v.Thumbnail && (!v.Solo || v.Pattern!=null || v.Draft!=null || v.TileX==null || v.TileY==null || v.Layer==null))
                throw new InvalidDataException("Invalid thumbnail");
            sculpts.Refresh();
            patterns.Refresh();
            string next=JsonSerializer.Serialize(new {path,v.Season,v.Changes,sculpts.Version,v.Draft,library=patterns.Version,v.Pattern});
            if(scene==null || v.Rebuild || signature!=next)
            {
                var watch=Stopwatch.StartNew();
                // While scrubbing a face, layer ownership and terrain support
                // remain unchanged. Only reuse a scene for the exact same stamps.
                string? context=v.Pattern is { } edit ? JsonSerializer.Serialize(new {
                    path,v.Season,v.Changes,sculpts.Version,library=patterns.Version,
                    edit.Id,edit.Map,edit.Floor,edit.Members
                }):null;
                var prior=scene;
#if IOS
                inspector=displayed=null;
#endif
                scene=null;
                camera=null;
                var book=patterns.Drawings;
                if(v.Pattern is { } draft)
                {
                    draft.Validate();
                    book=book.Where(d=>d.Id!=draft.Id).Prepend(draft).ToArray();
                }
                if(!v.Rebuild && v.Draft==null && context!=null && context==drawingContext &&
                    prior!=null && prior.Redraw(v.Pattern!))scene=prior;
                else scene=new Preview(path,v.Season,SpriteAssignments.Bind(v.Changes),v.Draft?.Compile()??sculpts.Models,v.Changes,book);
                drawingContext=v.Draft==null?context:null;
                headers["X-Build-Ms"]=watch.ElapsedMilliseconds.ToString();
                signature=next;
                build++;
                Console.WriteLine($"Built {path} #{build} in {watch.ElapsedMilliseconds} ms, {scene.Mesh.Ground.Count} patches");
            }
            if(scene.Room!=null)headers["X-Room"]=JsonSerializer.Serialize(scene.Room);
            if(owners)return JsonSerializer.SerializeToUtf8Bytes(new {build,layers=scene.Owners()});
            if(v.TileX is int tx && v.TileY is int ty && v.Layer!=null &&
               scene.Scene.Frame.World.PatternAt.TryGetValue((tx,ty,v.Layer),out var match) &&
               scene.Mesh.Patterns.TryGetValue(match,out var range))
            {
                headers["X-Pattern"]=Uri.EscapeDataString(match.Stamp.Drawing.Id);
                headers["X-Triangles"]=((range.End-range.Start)*2).ToString();
            }
            bool outline=v.OutlineUV && v.Pattern!=null && v.Draft==null;
            var targets=Acquire(v.Width*v.Height,outline?8:v.Draft==null?4:6,v.Thumbnail);
            var pixels=targets.Pixels;
            // The inspector uses the published map, never a second solve of
            // the same library. Leave the main view and its pick depth intact.
            if(v.Thumbnail)
            {
                var model=scene.Render(v,pixels,targets.Depth);
#if IOS
                inspector=new(scene,model,v,headers);
#endif
                return scene.BrushFrame(model,v,pixels,headers,targets.Packet);
            }
            // A failed render must never leave a pick pointing at reused depth.
            camera=null;
#if IOS
            var renderTimer=Stopwatch.StartNew();
#endif
            camera=scene.Render(v,pixels,targets.Depth);
#if IOS
            displayed=new(scene,camera,v,headers);
#endif
            var center=camera.CenterPoint();
            headers["X-Center"]=JsonSerializer.Serialize(new[]{center.X,center.Y-center.Z,center.Z});
            headers["X-Frame"]=(++frame).ToString();
            headers["X-Build"]=build.ToString();
            headers["X-Patches"]=scene.Mesh.Ground.Count.ToString();
            int x=Math.Clamp((int)v.X,0,scene.Scene.W-1),y=Math.Clamp((int)v.Y,0,scene.Scene.H-1);
            headers["X-Z"]=(v.Z??scene.Scene.Height[y*scene.Scene.W+x]).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if(v.Draft!=null)return scene.BrushFrame(camera,v,pixels,headers,targets.Packet);
            // Retain only source coordinates of the visible selected
            // placement. Occluding objects and repeated copies cannot pick.
            if(outline)
            {
                headers["X-Scale"]=camera.Scale.ToString(System.Globalization.CultureInfo.InvariantCulture);
#if IOS
                long raster=renderTimer.ElapsedMilliseconds;
#endif
                DrawWorkshop(v,camera,pixels,targets.Packet);
#if IOS
                if(Environment.GetEnvironmentVariable("ATLAS_CHECK")=="workshop")
                    Console.WriteLine($"Workshop yaw {v.Yaw} raster {raster} ms, pick and lights {renderTimer.ElapsedMilliseconds-raster} ms");
#endif
            }
            MemoryMarshal.AsBytes(pixels.AsSpan()).CopyTo(targets.Packet);
            return targets.Packet;
        }

        // The connected solve can change neighbors too. Return its actual
        // owners so the placement filters needn't rely on the initial scan.
        internal byte[] Placements(long version)
        {
            if(build!=version || scene?.Scene.Frame.TerrainSprites?.Landscape is not { } land)
                return "null"u8.ToArray();
            return JsonSerializer.SerializeToUtf8Bytes(scene.Rocks.Select(r=>
            {
                var draw=r.Draw;
                var asset=draw?.Asset;
                return new {p=r.Y*land.Width+r.X,layer=r.Layer.Source.Layer,source=r.Layer.Source.Id,
                    body=asset?.Key.Id,family=asset?.Key.Family,kind=asset?.Kind.ToString(),
                    panels=draw?.Part.Panels.Length??0,exclusion=r.Exclusion,
                    top=draw?.Offset.Z+asset?.Top,bottom=draw?.Offset.Z+asset?.Bottom};
            }));
        }

        internal byte[] Pick(PickRequest p)
        {
            // A second tab or delayed request cannot pick through a different camera.
            if(p.Frame==frame && camera?.SurfaceAt(p.X,p.Y) is {} point)
                return JsonSerializer.SerializeToUtf8Bytes(new {x=point.X,y=point.Y-point.Z,z=point.Z,
                    detail=scene?.Inspect((int)MathF.Floor(point.X),(int)MathF.Floor(point.Y-point.Z)),
                    layer=scene?.Layer((int)MathF.Floor(point.X),(int)MathF.Floor(point.Y-point.Z))});
            return "null"u8.ToArray();
        }
    }

    // The desktop HTTP server and the iPad's local WebKit controller share
    // this entry point, including live drafts, published geometry and picks.
    internal sealed partial class Builder
    {
        readonly Session session=new(),studio=new();
        readonly AssignmentStore assignments=new();
        internal byte[] Run(string path,Stream input,WebHeaderCollection headers)
        {
            T Read<T>()=>JsonSerializer.Deserialize<T>(input,web)??throw new InvalidDataException();
            lock(EditLock)
            {
                switch(path)
                {
                    case "/lights": return LightLibrary(null);
                    case "/save-lights": return LightLibrary(Read<LightEdit>());
                    case "/patterns": return Library(null);
                    case "/save-patterns": return Library(Read<PatternEdit>());
                    case "/meshes": return MeshLibrary(null);
                    case "/save-meshes": return MeshLibrary(Read<SaveMeshes>());
                    case "/roles": return assignments.Read();
                    case "/role": return assignments.Save(Read<Edit>());
                    case "/terrain": return session.Render(Read<ViewRequest>(),headers,true);
                    case "/render":
                        var view=Read<ViewRequest>();
                        return (view.Draft==null && view.Pattern==null?session:studio).Render(view,headers);
                    case "/placements": return session.Placements(Read<long>());
                    case "/pick": return session.Pick(Read<PickRequest>());
                    case "/pick-face": return studio.Pick(Read<PickRequest>());
                    default: throw new InvalidDataException("Unknown Atlas operation");
                }
            }
        }
    }
    internal static readonly object EditLock=new();

    // Share the login agent's connection when starting a reviewer from the
    // source tree. A test profile must opt in with its own explicit settings.
    static Sync? DesktopSync(Action<string> status,Action refreshed)
    {
        string? endpoint=Environment.GetEnvironmentVariable("ATLAS_WORKER");
        string? directory=Environment.GetEnvironmentVariable("ATLAS_SYNC_DIR");
        if(string.IsNullOrEmpty(endpoint) && string.IsNullOrEmpty(directory))
        {
            if(AtlasDefaults.Isolated)return null;
            directory=AtlasDefaults.DirectoryPath;
            if(!File.Exists(Path.Combine(directory,"HOST_TOKEN")))return null;
            endpoint="https://pbr-sprite-atlas.thomas-butyn.workers.dev";
        }
        if(string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(endpoint))
            throw new InvalidDataException("Set ATLAS_WORKER and ATLAS_SYNC_DIR together.");
        string token=File.ReadAllText(Path.Combine(directory,"HOST_TOKEN")).Trim();
        return new(endpoint,token,directory,status,refreshed);
    }

    static void Serve(int port)
    {
        const string page="farm-sprite-review.html";
        if(!File.Exists(page))throw new FileNotFoundException(page);
        string origin=$"http://127.0.0.1:{port}";
        using var listener=new HttpListener();
        listener.Prefixes.Add(origin+"/");
        listener.Start();
        Console.WriteLine(origin+"/");
        var builder=new Builder();
        string status="Local library";
        // Include edits accepted by another tab or a separate desktop host.
        static string Generation()=>string.Join("/",new[]{SpriteAssignments.DefaultPath,sculpts.FilePath,patterns.FilePath,lights.FilePath}
            .Select(path=>File.GetLastWriteTimeUtc(path).Ticks));
        void Status(string message)
        {
            if(Interlocked.Exchange(ref status,message)!=message)Console.WriteLine(message);
        }
        var sync=DesktopSync(Status,()=>Console.WriteLine("Received cloud edits"));
        if(sync!=null){Status("Connecting…");_=Task.Run(sync.Run);}
        while(true)
        {
            var context=listener.GetContext();
            using var response=context.Response;
            var request=context.Request;
            try
            {
                response.Headers["Cache-Control"]="no-store";
                response.Headers["X-Frame-Options"]="DENY";
                response.Headers["Cross-Origin-Resource-Policy"]="same-origin";
                if(request.HttpMethod=="GET" && request.Url?.AbsolutePath=="/")
                {
                    response.ContentType="text/html; charset=utf-8";
                    using var stream=File.OpenRead(page);
                    response.ContentLength64=stream.Length;
                    stream.CopyTo(response.OutputStream);
                    continue;
                }
                if(request.HttpMethod=="GET" && request.Url?.AbsolutePath=="/favicon.ico")
                {response.StatusCode=204;continue;}
                if(request.HttpMethod!="POST" || request.Headers["Origin"]!=origin ||
                    request.ContentType!="application/json" || request.ContentLength64<1 || request.ContentLength64>(request.Url?.AbsolutePath is "/save-meshes" or "/save-patterns"?18*1024*1024:
                        request.Url?.AbsolutePath=="/render"?8388608:65536))
                {response.StatusCode=403;continue;}
                response.ContentType=request.Url!.AbsolutePath=="/render"?"application/octet-stream":"application/json";
                if(request.Url.AbsolutePath=="/sync")
                {
                    string? action=JsonSerializer.Deserialize<string>(request.InputStream,web);
                    if(action=="retry")sync?.Notify();
                    else if(action?.Split('/') is ["local" or "cloud",var id])sync?.Resolve(id,action.StartsWith("local/"));
                    var state=JsonSerializer.SerializeToUtf8Bytes(new {
                        paired=sync!=null,message=Volatile.Read(ref status),conflict=sync?.Current?.Id,
                        generation=Generation()
                    });
                    response.ContentLength64=state.Length;
                    response.OutputStream.Write(state);
                    continue;
                }
                byte[] data=builder.Run(request.Url.AbsolutePath,request.InputStream,response.Headers);
                if(request.Url.AbsolutePath is "/role" or "/save-lights" or "/save-patterns" or "/save-meshes")
                {
                    if(sync!=null){Status("Saved locally · syncing…");sync.Notify();}
                }
                response.ContentLength64=data.Length;
                response.OutputStream.Write(data);
            }
            catch(HttpListenerException) { } // a tab was closed while rendering
            catch(Exception ex)
            {
                Console.Error.WriteLine(ex);
                response.StatusCode=ex is JsonException or InvalidDataException?400:500;
            }
        }
    }
}
