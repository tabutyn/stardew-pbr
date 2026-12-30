using System.Text.Json;

namespace StardewPBR;

internal static class ReviewCoordinates
{
    internal static System.Numerics.Vector2 Ratio(int toWidth,int toHeight,int fromWidth,int fromHeight)=>
        Math.Min(Math.Min(toWidth,toHeight),Math.Min(fromWidth,fromHeight))<=0
            ?System.Numerics.Vector2.One:new(toWidth/(float)fromWidth,toHeight/(float)fromHeight);
}

// Keep the native (zero-based) tile number and its source, independent
// of inventory and approval IDs. A cell can have several painted layers.
public sealed record GroundSprite(int Number,string Sheet,string Layer)
{
    internal static bool At(Scene? scene,float x,float y,float z)
    {
        if(scene==null)return false;
        int u=(int)MathF.Floor(x)-scene.Frame.Area.X,v=(int)MathF.Floor(y-z)-scene.Frame.Area.Y;
        if((uint)u>=scene.W || (uint)v>=scene.H)return false;
        int i=v*scene.W+u;
        int id=scene.Frame.Owner[i];
        return (uint)id<scene.Frame.Sprites.Length &&
            scene.Frame.Sprites[id].Kind is Kind.Ground or Kind.Paving or Kind.Wood or Kind.Water or Kind.Ridge &&
            (Math.Abs(scene.Height[i]-z)<1.5f || scene.Terrain?.IsFace(i)==true);
    }

    internal static GroundSprite? Visible(float x,float y,float z,
        Func<int,int,IEnumerable<GroundSprite>> layers,Func<GroundSprite,int,int,bool> painted)
    {
        int u=(int)MathF.Floor(x),v=(int)MathF.Floor(y-z);
        if(u<0 || v<0)return null;
        foreach(var sprite in layers(u/16,v/16))
            if(sprite.Number>=0 && (sprite.Layer=="Back" || painted(sprite,u%16,v%16)))return sprite;
        return null;
    }
}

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
    public NoteEvidence? Evidence { get; set; }
    public NoteImage? Screenshot { get; set; }
    internal bool Positional=>ModelId==null || Evidence?.Positional==true;
    public GroundSprite? GroundSprite { get; set; }
    internal string Header(float width,Func<string,float> measure)
    {
        string status=Resolved?"Fixed":"Open";
        string position=$"({ModelX??X:F1}, {ModelY??Y:F1}, {ModelZ??Z:F1})";
        if(GroundSprite is not { } tile)return $"{ModelName??"World note"} · {status}  {position}";
        string number=$"Sprite #{tile.Number}";
        string title=$"{number} · {tile.Layer} · {Path.GetFileNameWithoutExtension(tile.Sheet.Replace((char)92,'/'))} · {status}";
        if(measure($"{title}  {position}")<=width)return $"{title}  {position}";
        if(measure(title)<=width)return title;
        return measure($"{number} · {status}")<=width?$"{number} · {status}":number;
    }
    // Review stations can move when more objects are added to the yard.
    public string? ModelId { get; set; }
    public string? ModelName { get; set; }
    public string? ModelRevision { get; set; }
    public float? ModelX { get; set; }
    public float? ModelY { get; set; }
    public float? ModelZ { get; set; }
    internal void Attach(NoteSurface surface,string camera,string channel,string? build,
        float? yaw=null,float? elevation=null,float? zoom=null)
    {
        // A position with a runtime ID is still a location in this save.
        // Only catalog exhibits have movable model-relative coordinates.
        bool positional=ModelId==null;
        if(positional)
        {
            if(surface.Owner<0 && surface.Kind!="Terrain")GroundSprite=null;
            ModelId=GroundSprite is { } tile
                ?$"tile:{ShoreCatalog.Family(tile.Sheet)}:{tile.Layer}:{tile.Number}"
                :surface.Id;
            ModelName=surface.Design??surface.Kind;
            ModelRevision=build;
        }
        Evidence=new(camera,channel,build,surface,positional,yaw,elevation,zoom);
    }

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
    public bool UnderwaterFish { get; set; } = true;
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

    // Derive paths only from generated IDs. Never use an imported
    // screenshot path as a filesystem instruction.
    static string? ImageName(string id)=>Guid.TryParseExact(id,"N",out _)?
        $"world-note-images/{id}.png":null;

    internal bool Save(WorldNote note,bool delete,NotePicture? picture=null)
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
            string? name=ImageName(note.Id);
            string? file=name==null?null:Path.Combine(Path.GetDirectoryName(path)!,name);
            var previous=note.Screenshot;
            bool created=false;
            try
            {
                if(!delete && picture!=null && file!=null && previous==null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try
                    {
                        using(var output=File.Create(temp))picture.Write(output);
                        File.Move(temp,file);
                        created=true;
                        note.Screenshot=new(name!,picture.Width,picture.Height,picture.X,picture.Y);
                    }
                    finally {if(File.Exists(temp))File.Delete(temp);}
                }
                Write(path,notes);
            }
            catch
            {
                note.Screenshot=previous;
                if(created)File.Delete(file!);
                throw;
            }
            if(delete && file!=null && previous?.File==name)File.Delete(file);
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
