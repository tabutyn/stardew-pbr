using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using StardewPBR;
using Camera=StardewPBR.Survey;

internal partial class Survey
{
    sealed record ViewRequest(string Map,int Season,Dictionary<string,string> Changes,
        int Width,int Height,float X,float Y,float? Z,float AnchorX,float AnchorY,
        float Zoom,float Yaw,float Pitch,bool Plain,bool Rebuild,int? TileX,int? TileY);
    sealed record PickRequest(long Frame,int X,int Y);
    static readonly JsonSerializerOptions web=new(JsonSerializerDefaults.Web);

    // Accept only existing catalog bodies. An edit supplies no filename,
    // map coordinates, model bytes, executable code or mutable game data.
    static Dictionary<SpriteKey,SpriteTile> Bind(Dictionary<string,string> changes)
    {
        static SpriteKey Key(string value)
        {
            int split=value.LastIndexOf('#');
            if(split<=0 || !int.TryParse(value[(split+1)..],out int id) || (uint)id>65535)
                throw new InvalidDataException();
            return new(value[..split],id);
        }
        var result=new Dictionary<SpriteKey,SpriteTile>();
        foreach(var (identity,replacement) in changes)
        {
            var from=Key(identity);
            var to=replacement=="plane"?new SpriteKey("terrain",0):Key(replacement);
            if(from.Family!=to.Family && replacement!="plane" || SpriteTile.Profile(from).Kind==ReliefKind.Floor ||
                replacement!="plane" && SpriteTile.Profile(to).Kind==ReliefKind.Floor)
                throw new InvalidDataException();
            result.Add(from,SpriteTile.Get(to));
        }
        return result;
    }

    sealed class Session
    {
        Preview? scene;
        string? signature;
        Camera? camera;
        long frame,build;

        internal byte[] Render(ViewRequest v,HttpListenerResponse response)
        {
            string path="Maps/"+v.Map;
            if(!maps.ContainsKey(path) || v.Season is <0 or >3 || v.Changes==null ||
                v.Width is <1 or >2048 || v.Height is <1 or >2048 || v.Width*v.Height>2200000 ||
                v.Pitch is <5 or >90 || v.Zoom is <=0 or >128 ||
                Math.Abs(v.X)>65536 || Math.Abs(v.Y)>65536 || Math.Abs(v.Z??0)>65536 ||
                Math.Abs(v.AnchorX)>100000 || Math.Abs(v.AnchorY)>100000 ||
                !float.IsFinite(v.X+v.Y+(v.Z??0)+v.AnchorX+v.AnchorY+v.Zoom+v.Yaw+v.Pitch))
                throw new InvalidDataException();
            string next=JsonSerializer.Serialize(new {path,v.Season,v.Changes});
            if(scene==null || v.Rebuild || signature!=next)
            {
                var watch=Stopwatch.StartNew();
                var assignments=Bind(v.Changes);
                scene=null;
                camera=null;
                scene=new Preview(path,v.Season,assignments);
                signature=next;
                build++;
                Console.WriteLine($"Built {path} #{build} in {watch.ElapsedMilliseconds} ms, {scene.Mesh.Ground.Count} patches");
            }
            var pixels=new uint[v.Width*v.Height];
            camera=scene.Render(v,pixels);
            response.Headers["X-Frame"]=(++frame).ToString();
            response.Headers["X-Build"]=build.ToString();
            response.Headers["X-Patches"]=scene.Mesh.Ground.Count.ToString();
            int x=Math.Clamp((int)v.X,0,scene.Scene.W-1),y=Math.Clamp((int)v.Y,0,scene.Scene.H-1);
            response.Headers["X-Z"]=(v.Z??scene.Scene.Height[y*scene.Scene.W+x]).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray();
        }

        // The connected solve can change neighbors too. Return its actual
        // owners so the placement filters needn't rely on the initial scan.
        internal byte[] Placements(long version)
        {
            if(build!=version || scene?.Scene.Frame.TerrainSprites?.Landscape is not { } land)
                return "null"u8.ToArray();
            var output=new List<(int,string)>();
            for(int y=0;y<land.Height;y++)
            for(int x=0;x<land.Width;x++)
                if(land.At(x,y).Asset is {Barrier:true} && land.Source(x,y) is { } layer)
                    output.Add((y*land.Width+x,layer.Source.Layer));
            return JsonSerializer.SerializeToUtf8Bytes(output.Select(t=>new {p=t.Item1,layer=t.Item2}));
        }

        internal byte[] Pick(PickRequest p)
        {
            // A second tab or delayed request cannot pick through a different camera.
            if(p.Frame==frame && camera?.SurfaceAt(p.X,p.Y) is {} point)
                return JsonSerializer.SerializeToUtf8Bytes(new {x=point.X,y=point.Y-point.Z,z=point.Z,
                    layer=scene?.Layer((int)MathF.Floor(point.X),(int)MathF.Floor(point.Y-point.Z))});
            return "null"u8.ToArray();
        }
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
        var session=new Session();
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
                    request.ContentType!="application/json" || request.ContentLength64 is <1 or >65536)
                {response.StatusCode=403;continue;}
                T Read<T>()=>JsonSerializer.Deserialize<T>(request.InputStream,web)??throw new InvalidDataException();
                byte[] data;
                if(request.Url?.AbsolutePath=="/render")
                {
                    response.ContentType="application/octet-stream";
                    data=session.Render(Read<ViewRequest>(),response);
                }
                else if(request.Url?.AbsolutePath=="/placements")
                {
                    response.ContentType="application/json";
                    data=session.Placements(Read<long>());
                }
                else if(request.Url?.AbsolutePath=="/pick")
                {
                    response.ContentType="application/json";
                    data=session.Pick(Read<PickRequest>());
                }
                else {response.StatusCode=404;continue;}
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
