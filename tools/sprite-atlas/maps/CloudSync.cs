using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using StardewPBR;

internal partial class Survey
{
    // The three ordinary Atlas files are the durable working copy. The last
    // acknowledged cloud snapshot is the merge base, never the source of
    // unsaved local work. Network waits do not hold the world builder lock.
    internal sealed record Revision(int Schema,Dictionary<string,string> Roles,TerrainSculpt Meshes,SpritePattern[] Patterns)
    {
        internal static Revision Empty=>new(1,new(),TerrainSculpt.Empty,[]);
        static bool Same<T>(T a,T b)=>JsonSerializer.Serialize(a,web)==JsonSerializer.Serialize(b,web);
        internal bool Matches(Revision other)=>Same(this,other);

        internal Revision Merge(Revision local,Revision remote,bool? preferLocal=null)
        {
            Dictionary<string,T> Join<T>(Dictionary<string,T> original,Dictionary<string,T> here,Dictionary<string,T> there)
                where T:class
            {
                var result=new Dictionary<string,T>();
                foreach(string key in here.Keys.Union(there.Keys))
                {
                    var a=original.GetValueOrDefault(key);
                    var l=here.GetValueOrDefault(key);
                    var r=there.GetValueOrDefault(key);
                    var next=Same(l,r)||Same(a,r)?l:Same(a,l)?r:preferLocal switch
                    {
                        true=>l,false=>r,_=>throw new Conflict(key)
                    };
                    if(next!=null)result.Add(key,next);
                }
                return result;
            }
            static string Group(string[] list)=>string.Join("|",list.Order(StringComparer.Ordinal));
            static string Edge(TerrainSculpt.Border b)=>Group(b.Members);
            static string Corner(TerrainSculpt.Junction c)=>Group(c.Members);
            static string Drawing(SpritePattern d)
            {
                var m=d.Members[0];
                return d.Floor?$"floor/{m.Sheet}/{m.Columns}/{m.Layer}/{m.Tile}":d.Id;
            }
            var m=local.Meshes;
            var n=remote.Meshes;
            var tiles=Join(Meshes.Tiles,m.Tiles,n.Tiles);
            var edges=Join(Meshes.Edges.ToDictionary(Edge),m.Edges.ToDictionary(Edge),n.Edges.ToDictionary(Edge));
            var corners=Join(Meshes.Corners.ToDictionary(Corner),m.Corners.ToDictionary(Corner),n.Corners.ToDictionary(Corner));
            var drawings=Join(Patterns.ToDictionary(Drawing),local.Patterns.ToDictionary(Drawing),remote.Patterns.ToDictionary(Drawing));
            var roles=Join(Roles,local.Roles,remote.Roles);
            // Canonical ordering avoids two peers endlessly republishing equivalent edits.
            return new Revision(1,new(roles.OrderBy(p=>p.Key,StringComparer.Ordinal)),
                new(1,new(tiles.OrderBy(p=>p.Key,StringComparer.Ordinal)),
                    edges.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Value).ToArray(),
                    corners.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Value).ToArray()),
                drawings.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Value).ToArray());
        }
    }

    internal sealed class Conflict(string id):Exception(id);
    internal sealed class Sync(string endpoint,string token,string directory,Action<string> status,Action refreshed)
    {
        readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(15)};
        readonly SemaphoreSlim wake=new(0,1);
        readonly string marker=Path.Combine(directory,"last-sync.json");
        readonly Uri address=new(new Uri(endpoint),"/state");
        sealed record Baseline(string Version,Revision Book);
        volatile bool paused;
        bool? resolution;
        public bool HasConflict {get;private set;}
        public void Resume(){paused=false;Notify();}
        public void Pause()=>paused=true;
        public void Notify()
        {
            try{wake.Release();}catch(SemaphoreFullException){}
        }
        public void Resolve(bool useLocal){resolution=useLocal;Notify();}

        internal static Revision ReadLocal()
        {
            var roles=new SpriteAssignments(SpriteAssignments.DefaultPath);
            roles.Refresh();sculpts.Refresh(true);patterns.Refresh(true);
            return new(1,new(roles.Choices),sculpts.Book,patterns.Drawings);
        }

        static void Write(string path,byte[] data,int limit=18*1024*1024)
        {
            if(data.Length>limit)throw new InvalidDataException("Library too large");
            string temp=path+".incoming";
            File.WriteAllBytes(temp,data);
            File.Move(temp,path,true);
        }

        static void Apply(Revision current,Revision next)
        {
            if(current.Matches(next))return;
            var roles=JsonSerializer.SerializeToUtf8Bytes(next.Roles,web);
            var meshes=JsonSerializer.SerializeToUtf8Bytes(next.Meshes,web);
            var drawings=JsonSerializer.SerializeToUtf8Bytes(next.Patterns,web);
            if(roles.Length>65536 || meshes.Length>8388608 || drawings.Length>8388608)
                throw new InvalidDataException("Library too large");
            string path=SpriteAssignments.DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            void Save(string file,byte[] data,byte[] prior){
                if(data.AsSpan().SequenceEqual(prior))return;
                using var writer=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
                Write(file,data);
            }
            Save(path,roles,JsonSerializer.SerializeToUtf8Bytes(current.Roles,web));
            Save(sculpts.FilePath,meshes,JsonSerializer.SerializeToUtf8Bytes(current.Meshes,web));
            Save(patterns.FilePath,drawings,JsonSerializer.SerializeToUtf8Bytes(current.Patterns,web));
        }

        HttpRequestMessage Request(HttpMethod method)
        {
            if(address.Scheme!="https" && !address.IsLoopback)throw new InvalidDataException();
            var request=new HttpRequestMessage(method,address);
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            return request;
        }

        internal async Task Check()
        {
            Directory.CreateDirectory(directory);
            var prior=File.Exists(marker)?JsonSerializer.Deserialize<Baseline>(File.ReadAllBytes(marker),web):null;
            using var get=Request(HttpMethod.Get);
            if(prior!=null)get.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(prior.Version));
            using var response=await client.SendAsync(get);
            var original=prior?.Book??Revision.Empty;
            string? version=response.Headers.ETag?.ToString();
            Revision remote;
            if(response.StatusCode==HttpStatusCode.NotModified && prior!=null)
            {remote=original;version=prior.Version;}
            else if(response.StatusCode==HttpStatusCode.NotFound && prior==null)remote=Revision.Empty;
            else
            {
                response.EnsureSuccessStatusCode();
                remote=JsonSerializer.Deserialize<Revision>(await response.Content.ReadAsByteArrayAsync(),web)!;
                if(remote?.Schema!=1 || version==null)throw new InvalidDataException();
                PatternStore.Check(remote.Patterns);
            }
            Revision local;
            lock(EditLock)local=ReadLocal();
            if(prior!=null && remote==original && local.Matches(original)){status("Cloud synced");return;}
            var choice=resolution;
            resolution=null;
            if(choice.HasValue)Write(Path.Combine(directory,"before-merge-"+Guid.NewGuid().ToString("N")+".json"),
                JsonSerializer.SerializeToUtf8Bytes(local,web));
            var merged=original.Merge(local,remote,choice);
            SpriteAssignments.Bind(merged.Roles);
            merged.Meshes.Compile();
            PatternStore.Check(merged.Patterns);
            foreach(var drawing in merged.Patterns)drawing.Compile();
            if(version==null || !merged.Matches(remote))
            {
                using var put=Request(HttpMethod.Put);
                if(version==null)put.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Any);
                else put.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(version));
                put.Content=new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(merged,web));
                put.Content.Headers.ContentType=new("application/json");
                using var saved=await client.SendAsync(put);
                saved.EnsureSuccessStatusCode();
                version=saved.Headers.ETag?.ToString()??throw new InvalidDataException();
            }
            lock(EditLock)
            {
                // A stroke saved during upload still belongs to the device.
                // Recompute against the new snapshot on the next iteration.
                if(!ReadLocal().Matches(local)){Notify();return;}
                Apply(local,merged);
                Write(marker,JsonSerializer.SerializeToUtf8Bytes(new Baseline(version,merged),web));
            }
            HasConflict=false;
            if(!merged.Matches(local))refreshed();
            status("Cloud synced");
        }

        internal async Task Run()
        {
            while(true)
            {
                if(!paused)
                {
                    try{await Check();}
                    catch(Conflict e){HasConflict=true;status("Conflicting edits · "+e.Message);}
                    catch(HttpRequestException e) when(e.StatusCode==HttpStatusCode.Forbidden)
                    {status("Access denied · saved locally");}
                    catch(Exception e) when(e is HttpRequestException or TaskCanceledException)
                    {status("Offline · saved locally");}
                    catch(Exception e){Console.Error.WriteLine(e.GetType().Name);status("Sync paused · saved locally");}
                }
                await wake.WaitAsync(TimeSpan.FromSeconds(18));
            }
        }
    }
}
