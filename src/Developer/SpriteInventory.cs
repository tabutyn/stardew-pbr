using System.Text.Json;
using System.Text.Json.Serialization;

namespace StardewPBR;

internal enum SpriteReview { NewRevision, ReadyToReview, NeedsWork, Approved }

internal sealed record SpriteEntry(string Name,string Category,string? Asset=null,int? Frame=null,
    string? GeometryRevision=null,string? ReviewedRevision=null,DateTime? ReviewedUtc=null,string? ShoreJoin=null,
    int[]? ShoreWidths=null,DateTime? RevokedUtc=null)
{
    // Take only the decision. A launcher can be reading an older checkout
    // while displaying a newer DLL, or the reverse. An absent decision is
    // different from an explicit undo. At equal times the undo wins.
    internal SpriteEntry MergeReview(SpriteEntry other)
    {
        if(other.ReviewedRevision==null && other.RevokedUtc==null)return this;
        var current=RevokedUtc??ReviewedUtc??DateTime.MinValue;
        var incoming=other.RevokedUtc??other.ReviewedUtc??DateTime.MinValue;
        if(incoming<current || incoming==current && (RevokedUtc!=null ||
            ReviewedRevision!=null && other.RevokedUtc==null))return this;
        return this with {ReviewedRevision=other.ReviewedRevision,ReviewedUtc=other.ReviewedUtc,RevokedUtc=other.RevokedUtc};
    }

    internal SpriteReview Status(bool openComment,bool resolvedComment)
    {
        if(openComment || string.IsNullOrWhiteSpace(GeometryRevision))return SpriteReview.NeedsWork;
        if(GeometryRevision==ReviewedRevision)return SpriteReview.Approved;
        return ReviewedRevision!=null || resolvedComment?SpriteReview.NewRevision:SpriteReview.ReadyToReview;
    }
}

internal sealed class SpriteInventory
{
    internal const string FileName="sprite-inventory.json";
    internal const string ResourceName="StardewPBR.SpriteInventory";
    readonly string path;
    internal string FilePath=>path;
    readonly Dictionary<string,SpriteEntry> stock;
    static readonly JsonSerializerOptions Json=new()
    {
        PropertyNamingPolicy=JsonNamingPolicy.CamelCase,
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull
    };

    sealed record Document(int SchemaVersion,Dictionary<string,SpriteEntry> Sprites);

    internal SpriteInventory(string path,Dictionary<string,SpriteEntry> stock)
    {
        this.path=Path.GetFullPath(path);
        this.stock=stock;
    }

    internal static SpriteInventory Open(string directory,string notesFile,string? inventoryFile)
    {
        bool shared=!string.IsNullOrWhiteSpace(inventoryFile) || Path.IsPathFullyQualified(notesFile);
        string path=!string.IsNullOrWhiteSpace(inventoryFile)?Path.Combine(directory,inventoryFile):
            Path.Combine(shared?Path.GetDirectoryName(notesFile)!:directory,FileName);
        using var data=typeof(SpriteInventory).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException("The packaged sprite inventory is missing.");
        return new(path,Read(data));
    }

    internal static Dictionary<string,SpriteEntry> Read(Stream data)
    {
        var document=JsonSerializer.Deserialize<Document>(data,Json);
        if(document is not {SchemaVersion:1,Sprites:not null})
            throw new InvalidDataException("Unsupported sprite inventory format.");
        return document.Sprites;
    }

    Dictionary<string,SpriteEntry> ReadSaved()
    {
        if(!File.Exists(path))return new(StringComparer.Ordinal);
        using var data=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        return Read(data);
    }

    internal Dictionary<string,SpriteEntry> Load()
    {
        var current=new Dictionary<string,SpriteEntry>(stock,StringComparer.Ordinal);
        // Label the geometry in the loaded build, even when the checkout used
        // to store decisions is at a different revision from the game.
        foreach(var (id,entry) in ReadSaved())
            if(current.TryGetValue(id,out var shipped))
                current[id]=shipped.MergeReview(entry);
        return current;
    }

    internal bool Approve(string id,string revision,DateTime now)=>SetApproval(id,revision,now);
    internal bool Revoke(string id,string revision)=>SetApproval(id,revision,null);

    static T WithLock<T>(Func<T> action)
    {
        using var mutex=new Mutex(false,"StardewPBR.SpriteInventory");
        bool locked;
        try {locked=mutex.WaitOne(TimeSpan.FromSeconds(2));}
        catch(AbandonedMutexException){locked=true;}
        if(!locked)throw new IOException("The sprite inventory is busy.");
        try {return action();}
        finally {mutex.ReleaseMutex();}
    }

    // Merge decisions from another checkout without copying its geometry,
    // adding retired IDs, or replacing the approval of an unrelated model.
    internal static int MergeApprovals(string source,string destination)=>WithLock(()=>
    {
        using var data=File.OpenRead(source);
        var incoming=Read(data);
        var target=new SpriteInventory(destination,new());
        if(!File.Exists(target.path))throw new FileNotFoundException("Missing destination inventory.",target.path);
        var entries=target.ReadSaved();
        int count=0;
        foreach(var (id,decision) in incoming)
        {
            if(!entries.TryGetValue(id,out var current))continue;
            var merged=current.MergeReview(decision);
            if(merged==current)continue;
            entries[id]=merged;
            count++;
        }
        if(count>0)target.Save(entries);
        return count;
    });

    bool SetApproval(string id,string revision,DateTime? now)
    {
        if(!stock.TryGetValue(id,out var shipped) || shipped.GeometryRevision!=revision)return false;
        return WithLock(()=>
        {
            var saved=ReadSaved();
            var entry=saved.TryGetValue(id,out var onDisk)?onDisk.MergeReview(shipped):shipped;
            // Check again under the lock. Another running build may already
            // have reviewed a different revision of the same model.
            if(now==null && entry.ReviewedRevision!=revision)return false;
            if(now!=null && entry.ReviewedRevision==revision)return true;
            // Keep metadata on disk so an older running game cannot undo
            // entries or revisions that were pulled after it was built.
            saved[id]=entry with {ReviewedRevision=now.HasValue?revision:null,ReviewedUtc=now,
                RevokedUtc=now.HasValue?null:DateTime.UtcNow};
            Save(saved);
            return true;
        });
    }

    void Save(Dictionary<string,SpriteEntry> sprites)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var writer=new StreamWriter(temporary))
            {
                writer.NewLine="\n";
                writer.WriteLine("{\n  \"schemaVersion\": 1,\n  \"sprites\": {");
                bool first=true;
                foreach(var (id,sprite) in sprites.OrderBy(pair=>pair.Key,StringComparer.Ordinal))
                {
                    if(!first)writer.WriteLine(",");
                    writer.Write($"    {JsonSerializer.Serialize(id,Json)}: {JsonSerializer.Serialize(sprite,Json)}");
                    first=false;
                }
                writer.WriteLine("\n  }\n}");
            }
            File.Move(temporary,path,true);
        }
        finally {if(File.Exists(temporary))File.Delete(temporary);}
    }

    internal static Dictionary<string,bool> Comments(IEnumerable<WorldNote> notes)
    {
        var byId=new Dictionary<string,bool>(StringComparer.Ordinal);
        foreach(var note in notes)
            if(note.ModelId is {Length:>0} id)
                byId[id]=!note.Resolved || byId.GetValueOrDefault(id);
        return byId;
    }

    internal static SpriteReview Status(string id,IReadOnlyDictionary<string,SpriteEntry> entries,
        IReadOnlyDictionary<string,bool> comments)
    {
        if(!entries.TryGetValue(id,out var entry))return SpriteReview.NeedsWork;
        bool hasComment=comments.TryGetValue(id,out bool open);
        return entry.Status(open,hasComment && !open);
    }

}
