using System.Text.Json;

namespace StardewPBR;

// Coordinates are source pixels in the game's world space, with Z as height.
public sealed class WorldNote
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Save { get; set; } = "";
    public string Map { get; set; } = "";
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public string Text { get; set; } = "";
    // Review stations can move when more objects are added to the yard.
    public string? ModelId { get; set; }
    public string? ModelName { get; set; }
    public string? ModelRevision { get; set; }
    public float? ModelX { get; set; }
    public float? ModelY { get; set; }
    public float? ModelZ { get; set; }
    internal WorldNote Copy()=>(WorldNote)MemberwiseClone();
    public DateTime UpdatedUtc { get; set; }
    // Keep completed notes in the viewer for inspection. Removing a note
    // remains an explicit action, and old files default to open.
    public bool Resolved { get; set; }
    public string Resolution { get; set; } = "";
    public string ResolutionCommit { get; set; } = "";
    public DateTime? ResolvedUtc { get; set; }
}

public sealed class WorldNotesConfig
{
    // Set an absolute path to share notes with a source checkout.
    public string NotesFile { get; set; } = "world-notes.json";
    public string? TerrainEditsDirectory { get; set; }
    public bool StandardFarmTerrainReview { get; set; }
    public int? ReviewYardStartSection { get; set; }
    public bool ReviewYardStartQueue { get; set; }
    public string? SpriteInventoryFile { get; set; }
}

internal sealed class WorldNotes
{
    internal const string DeletionsFile="world-note-deletions.json";
    internal const string DeletionsResource="StardewPBR.WorldNoteDeletions";
    readonly string path,deletionsPath;
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
    static readonly Lazy<string[]> shippedDeletions=new(()=>{
        using var file=typeof(WorldNotes).Assembly.GetManifestResourceStream(DeletionsResource);
        return file==null?Array.Empty<string>():JsonSerializer.Deserialize<string[]>(file,Json)
            ?? throw new InvalidDataException("The packaged note deletions must be a JSON array.");
    });
    ((long Size,DateTime Modified) Notes,(long Size,DateTime Modified) Deletions) observed;

    internal event Action? Changed;

    internal WorldNotes(string path,string? sharedDirectory=null)
    {
        this.path=Path.GetFullPath(path);
        deletionsPath=Path.Combine(sharedDirectory??Path.GetDirectoryName(this.path)!,DeletionsFile);
        observed=Snapshot();
    }

    static (long,DateTime) Version(string path)
    {
        var file=new FileInfo(path);
        return file.Exists?(file.Length,file.LastWriteTimeUtc):default;
    }

    ((long,DateTime),(long,DateTime)) Snapshot()=>(Version(path),Version(deletionsPath));

    internal void Refresh()
    {
        var current=Snapshot();
        if(current==observed)return;
        observed=current;
        Changed?.Invoke();
    }

    static List<T> Read<T>(string path)
    {
        if(!File.Exists(path))return new();
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        return JsonSerializer.Deserialize<List<T>>(file,Json)
            ?? throw new InvalidDataException($"The {Path.GetFileName(path)} file must contain a JSON array.");
    }

    internal List<WorldNote> Load()
    {
        var deleted=new HashSet<string>(shippedDeletions.Value,StringComparer.Ordinal);
        deleted.UnionWith(Read<string>(deletionsPath));
        var notes=Read<WorldNote>(path);
        notes.RemoveAll(note=>deleted.Contains(note.Id));
        return notes;
    }

    internal bool Save(WorldNote note,bool delete)
    {
        using var mutex=new Mutex(false,"StardewPBR.WorldNotes");
        bool locked;
        try {locked=mutex.WaitOne(TimeSpan.FromSeconds(2));}
        catch(AbandonedMutexException){locked=true;}
        if(!locked)throw new IOException("The world notes are busy.");

        try
        {
            var recorded=new HashSet<string>(Read<string>(deletionsPath),StringComparer.Ordinal);
            var deleted=new HashSet<string>(recorded,StringComparer.Ordinal);
            deleted.UnionWith(shippedDeletions.Value);
            if(!delete && deleted.Contains(note.Id))return false;
            if(delete)
            {
                deleted.Add(note.Id);
                // Write the deletion first. Even an interrupted save cannot
                // bring back the note when another reader sees its old copy.
                if(recorded.Add(note.Id))Write(deletionsPath,recorded.OrderBy(id=>id,StringComparer.Ordinal));
            }
            var notes=Read<WorldNote>(path);
            notes.RemoveAll(entry=>deleted.Contains(entry.Id));
            if(!delete)
            {
                int index=notes.FindIndex(entry=>entry.Id==note.Id);
                if(index<0)notes.Add(note);
                else notes[index]=note;
            }
            Write(path,notes);
            observed=Snapshot();
        }
        finally {mutex.ReleaseMutex();}

        Changed?.Invoke();
        return true;
    }

    static void Write<T>(string path,IEnumerable<T> items)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temporary,JsonSerializer.Serialize(items,Json));
            File.Move(temporary,path,true);
        }
        finally {if(File.Exists(temporary))File.Delete(temporary);}
    }
}
