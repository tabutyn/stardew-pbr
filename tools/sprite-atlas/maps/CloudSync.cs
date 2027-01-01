using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using StardewPBR;

internal partial class Survey
{
    // The ordinary Atlas files are the durable working copy. The last
    // acknowledged cloud snapshot is the merge base, never the source of
    // unsaved local work. Network waits do not hold the world builder lock.
    internal sealed record Revision(int Schema,Dictionary<string,string> Roles,TerrainSculpt Meshes,SpritePattern[] Patterns)
    {
        public Dictionary<string,LightPin[]> Lights {get;init;}=new();
        internal static Revision Empty=>new(1,new(),TerrainSculpt.Empty,[]);
        static bool Same<T>(T a,T b)=>JsonSerializer.Serialize(a,web)==JsonSerializer.Serialize(b,web);
        internal bool Matches(Revision other)=>Same(this,other);
        internal void Validate()
        {
            if(Schema!=1)throw new InvalidDataException("Unsupported Atlas library");
            SpriteAssignments.Bind(Roles);
            Meshes.Compile();
            PatternStore.Check(Patterns);
            RoomLightStore.Check(Lights);
            foreach(var drawing in Patterns)drawing.Compile();
            if(JsonSerializer.SerializeToUtf8Bytes(Roles,web).Length>65536 ||
               JsonSerializer.SerializeToUtf8Bytes(Meshes,web).Length>8388608 ||
               JsonSerializer.SerializeToUtf8Bytes(Lights,web).Length>8388608 ||
               JsonSerializer.SerializeToUtf8Bytes(Patterns,web).Length>8388608)
                throw new InvalidDataException("Library too large");
        }

        // File identities are stable across map occurrences and do not
        // depend on the order of members in a shared contact.
        internal static string Drawing(SpritePattern d)
        {
            var m=d.Members[0];
            return d.Floor?$"floor/{m.Sheet}/{m.Columns}/{m.Layer}/{m.Tile}":"drawing/"+d.Id;
        }
        internal static string Contact(string[] members)=>string.Join("|",members.Order(StringComparer.Ordinal));

        internal Dictionary<string,string> Files()
        {
            var files=new Dictionary<string,string>();
            void Add<T>(string name,T item)=>files.Add(name,JsonSerializer.Serialize(item,web));
            foreach(var (key,role) in Roles)Add("role/"+key,role);
            foreach(var (key,tile) in Meshes.Tiles)Add("mesh/"+key,tile);
            foreach(var edge in Meshes.Edges)Add("edge/"+Contact(edge.Members),edge);
            foreach(var corner in Meshes.Corners)Add("corner/"+Contact(corner.Members),corner);
            foreach(var d in Patterns)Add(Drawing(d),d);
            // One map per edit, using the worker's drawing namespace.
            foreach(var (key,pins) in Lights)Add("drawing/lights/"+key,pins);
            return files;
        }

        internal static Revision Assemble(Dictionary<string,string> files)
        {
            var roles=new Dictionary<string,string>();
            var tiles=new Dictionary<string,TerrainSculpt.Interior>();
            var edges=new List<TerrainSculpt.Border>();
            var corners=new List<TerrainSculpt.Junction>();
            var drawings=new List<SpritePattern>();
            var placements=new Dictionary<string,LightPin[]>();
            foreach(var (name,text) in files.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                T Read<T>()=>JsonSerializer.Deserialize<T>(text,web)??throw new InvalidDataException("Missing edit");
                int i=name.IndexOf('/');
                if(i<=0)throw new InvalidDataException("Invalid file name");
                var key=name[(i+1)..];
                switch(name[..i])
                {
                    case "role": roles.Add(key,Read<string>());break;
                    case "mesh": tiles.Add(key,Read<TerrainSculpt.Interior>());break;
                    case "edge": edges.Add(Read<TerrainSculpt.Border>());break;
                    case "corner": corners.Add(Read<TerrainSculpt.Junction>());break;
                    case "drawing" when key.StartsWith("lights/",StringComparison.Ordinal): placements.Add(key[7..],Read<LightPin[]>());break;
                    case "floor": case "drawing": drawings.Add(Read<SpritePattern>());break;
                    default:throw new InvalidDataException("Unexpected edit type");
                }
            }
            var result=new Revision(1,roles,new(1,tiles,edges.ToArray(),corners.ToArray()),drawings.ToArray()){Lights=placements};
            result.Validate();
            var check=result.Files();
            if(check.Count!=files.Count || files.Keys.Any(name=>!check.ContainsKey(name)))
                throw new InvalidDataException("Incorrect edit identity");
            return result;
        }
    }

    internal sealed record Conflict(string Id,string Name,string? Local,string? Cloud)
    {
        internal string Description=>Name.StartsWith("role/",StringComparison.Ordinal)?
            $"{Name[5..]} · local {Local??"automatic"} · cloud {Cloud??"automatic"}":Name;
    }

    internal sealed class Sync(string endpoint,string token,string directory,Action<string> status,Action refreshed)
    {
        readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(30)};
        readonly SemaphoreSlim wake=new(0,1);
        readonly string marker=Path.Combine(directory,"last-sync.json");
        // Book is the last agreed value of EACH item. An unresolved conflict
        // retains its own older ancestor and is rechecked on every exchange.
        sealed record Baseline(string Version,Revision Book,Dictionary<string,string>? Refs=null,bool Pending=false);
        sealed record Item(string Name,string Value);
        volatile bool paused;
        volatile Conflict[] conflicts=[];
        public Conflict? Current=>conflicts.FirstOrDefault();
        readonly System.Collections.Concurrent.ConcurrentDictionary<string,bool> decisions=new();
        public void Resume(){paused=false;Notify();}
        public void Pause()=>paused=true;
        public void Notify()
        {
            try{wake.Release();}catch(SemaphoreFullException){}
        }
        public void Resolve(string id,bool useLocal)
        {
            if(Current?.Id!=id)return;
            decisions[id]=useLocal;
            Notify();
        }

        internal static Revision ReadLocal()
        {
            var roles=new SpriteAssignments(SpriteAssignments.DefaultPath);
            roles.Refresh();sculpts.Refresh(true);patterns.Refresh(true);lights.Refresh(true);
            return new(1,new(roles.Choices),sculpts.Book,patterns.Drawings){Lights=lights.Layouts};
        }

        internal static void Write(string path,byte[] data,int limit=18*1024*1024)
        {
            if(data.Length>limit)throw new InvalidDataException("Library too large");
            string temp=path+"."+Guid.NewGuid().ToString("N")+".incoming";
            try{File.WriteAllBytes(temp,data);File.Move(temp,path,true);}
            finally{File.Delete(temp);}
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
            byte[] ReadLocalFile(string file)
            {
                var copy=ReadLocal();
                return file==path?JsonSerializer.SerializeToUtf8Bytes(copy.Roles,web):
                    file==lights.FilePath?JsonSerializer.SerializeToUtf8Bytes(copy.Lights,web):
                    file==sculpts.FilePath?JsonSerializer.SerializeToUtf8Bytes(copy.Meshes,web):
                    JsonSerializer.SerializeToUtf8Bytes(copy.Patterns,web);
            }
            void Save(string file,byte[] data,byte[] prior){
                if(data.AsSpan().SequenceEqual(prior))return;
                using var writer=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
                if(!ReadLocalFile(file).AsSpan().SequenceEqual(prior))
                    throw new IOException("Another reviewer just saved this item");
                Write(file,data);
            }
            Save(path,roles,JsonSerializer.SerializeToUtf8Bytes(current.Roles,web));
            Save(sculpts.FilePath,meshes,JsonSerializer.SerializeToUtf8Bytes(current.Meshes,web));
            Save(lights.FilePath,JsonSerializer.SerializeToUtf8Bytes(next.Lights,web),JsonSerializer.SerializeToUtf8Bytes(current.Lights,web));
            Save(patterns.FilePath,drawings,JsonSerializer.SerializeToUtf8Bytes(current.Patterns,web));
        }

        async Task<HttpResponseMessage> Send(string path,object? body=null,string? version=null)
        {
            var address=new Uri(new Uri(endpoint),path);
            if(address.Scheme!="https" && !address.IsLoopback)throw new InvalidDataException();
            using var request=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,address);
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            if(body!=null)
            {
                request.Content=new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body,web));
                request.Content.Headers.ContentType=new("application/json");
            }
            if(path is "/stage" or "/commit")
            {
                if(version==null)request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Any);
                else request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(version));
            }
            else if(version!=null)request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(version));
            return await client.SendAsync(request);
        }

        static async Task<T> Decode<T>(HttpResponseMessage response)
        {
            response.EnsureSuccessStatusCode();
            return JsonSerializer.Deserialize<T>(await response.Content.ReadAsByteArrayAsync(),web)
                ??throw new InvalidDataException("Missing cloud data");
        }

        static string Tag(HttpResponseMessage response)=>response.Headers.ETag?.Tag??
            throw new InvalidDataException("Missing revision");
        Baseline? Prior()=>File.Exists(marker)?JsonSerializer.Deserialize<Baseline>(File.ReadAllBytes(marker),web):null;

        internal async Task ExportRoles(string file)
        {
            var prior=Prior();
            using var response=await Send("/index");
            response.EnsureSuccessStatusCode();
            if(prior?.Refs==null || prior.Pending || Tag(response)!=prior.Version ||
                !prior.Book.Matches(ReadLocal()))
                throw new InvalidOperationException("Wait for Cloud synced and resolve pending changes before exporting.");
            prior.Book.Validate();
            var labels=new SortedDictionary<string,string>(prior.Book.Roles,StringComparer.Ordinal);
            var text=JsonSerializer.Serialize(labels,new JsonSerializerOptions(web){WriteIndented=true})
                .ReplaceLineEndings("\n")+"\n";
            Write(file,System.Text.Encoding.UTF8.GetBytes(text),80*1024);
            Console.WriteLine($"Exported {labels.Count} roles to {file}");
        }

        async Task Check()
        {
            Directory.CreateDirectory(directory);
            using var session=new FileStream(Path.Combine(directory,"exchange.lock"),
                FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            var prior=Prior();
            var original=prior?.Book??Revision.Empty;
            using var index=await Send("/index",version:prior is {Refs:not null,Pending:false}?prior.Version:null);
            bool same=index.StatusCode==HttpStatusCode.NotModified;
            Revision local;
            lock(EditLock)local=ReadLocal();
            if(same && local.Matches(original))
            {conflicts=[];status("Cloud synced");return;}
            var ancestor=original.Files();
            var here=local.Files();
            var remote=new Dictionary<string,string>();
            Dictionary<string,string> refs;
            string? version;
            if(index.StatusCode==HttpStatusCode.NotFound && prior?.Refs==null)
            {
                // One-time import. The Worker has frozen the old endpoint
                // before any client can create the new index.
                using var old=await Send("/state");
                if(old.StatusCode!=HttpStatusCode.NotFound || prior!=null)
                {
                    var legacy=await Decode<Revision>(old);
                    legacy.Validate();
                    remote=legacy.Files();
                }
                refs=new();version=null;
            }
            else
            {
                refs=same?prior!.Refs!:await Decode<Dictionary<string,string>>(index);
                version=same?prior!.Version:Tag(index);
                var missing=new List<string>();
                foreach(var (name,revision) in refs)
                    if(prior?.Refs?.GetValueOrDefault(name)==revision && ancestor.TryGetValue(name,out var saved))
                        remote[name]=saved;
                    else missing.Add(revision);
                foreach(var ids in missing.Chunk(28))
                {
                    using var response=await Send("/read",ids);
                    var files=await Decode<Item[]>(response);
                    if(files.Length!=ids.Length)throw new InvalidDataException("Incomplete edit batch");
                    for(int i=0;i<ids.Length;i++)
                    {
                        var f=files[i];
                        if(refs.GetValueOrDefault(f.Name)!=ids[i])throw new InvalidDataException("Incorrect revision");
                        remote.Add(f.Name,f.Value);
                    }
                }
            }

            var next=new Dictionary<string,string>();
            var agreed=new Dictionary<string,string>();
            var outgoing=new Dictionary<string,string?>();
            var pending=new List<Conflict>();
            foreach(string name in here.Keys.Union(remote.Keys).Order(StringComparer.Ordinal))
            {
                string? a=ancestor.GetValueOrDefault(name),l=here.GetValueOrDefault(name),r=remote.GetValueOrDefault(name);
                string? value=l==r || r==a?l:r;
                if(l!=r && l!=a && r!=a)
                {
                    var conflict=conflicts.FirstOrDefault(c=>c.Name==name && c.Local==l && c.Cloud==r)
                        ??new Conflict(Guid.NewGuid().ToString("N"),name,l,r);
                    if(!decisions.TryGetValue(conflict.Id,out bool keepLocal))
                    {
                        pending.Add(conflict);
                        if(a!=null)agreed[name]=a;
                        if(l!=null)next[name]=l;
                        if(version==null && r!=null)outgoing[name]=r;
                        continue;
                    }
                    Write(Path.Combine(directory,"before-merge-"+conflict.Id+".json"),
                        JsonSerializer.SerializeToUtf8Bytes(conflict,web));
                    value=keepLocal?l:r;
                }
                if(value!=null)next[name]=agreed[name]=value;
                if(value!=(version==null?null:r))outgoing[name]=value;
            }
            var working=Revision.Assemble(next);
            var baseline=pending.Count==0?working:Revision.Assemble(agreed);
            if(version==null || outgoing.Count!=0)
            {
                var published=new Dictionary<string,string>(remote);
                foreach(var (key,item) in outgoing)
                    if(item==null)published.Remove(key);else published[key]=item;
                Revision.Assemble(published);
                var batches=new List<string>();
                foreach(var batch in outgoing.Chunk(28))
                {
                    using var response=await Send("/stage",new Dictionary<string,string?>(batch),version);
                    batches.Add(await Decode<string>(response));
                }
                using var result=await Send("/commit",batches,version);
                refs=await Decode<Dictionary<string,string>>(result);
                version=Tag(result);
            }
            // Unresolved files must be fetched again even when their remote
            // revision stays fixed. Deletions are represented by absence.
            foreach(var c in pending)refs.Remove(c.Name);
            lock(EditLock)
            {
                // Keep later local saves (even undo back to the old value).
                // Advance only the ancestors actually uploaded by this client.
                // Incoming edits will be merged against the new local state.
                if(!ReadLocal().Matches(local))
                {
                    if(outgoing.Count>0)
                    {
                        var confirmed=new Dictionary<string,string>();
                        foreach(var (key,item) in outgoing)
                        {
                            if(here.GetValueOrDefault(key)!=item)continue;
                            if(item==null)ancestor.Remove(key);
                            else {ancestor[key]=item;confirmed[key]=refs[key];}
                        }
                        Write(marker,JsonSerializer.SerializeToUtf8Bytes(
                            new Baseline(version,Revision.Assemble(ancestor),confirmed,true),web),32*1024*1024);
                    }
                    Notify();return;
                }
                Apply(local,working);
                Write(marker,JsonSerializer.SerializeToUtf8Bytes(new Baseline(version,baseline,refs,pending.Count>0),web),32*1024*1024);
            }
            foreach(var c in conflicts)
                if(!pending.Contains(c))decisions.TryRemove(c.Id,out _);
            conflicts=pending.ToArray();
            if(!working.Matches(local))refreshed();
            status(pending.Count==0?"Cloud synced":$"{pending.Count} conflict{(pending.Count>1?"s":"")} · {pending[0].Description}");
        }

        internal async Task Run()
        {
            while(true)
            {
                if(!paused)
                {
                    try{await Check();}
                    catch(HttpRequestException e) when(e.StatusCode==HttpStatusCode.PreconditionFailed)
                    {status("Receiving concurrent edits…");Notify();}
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
