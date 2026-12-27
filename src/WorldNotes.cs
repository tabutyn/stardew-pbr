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
    readonly string path;
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    internal event Action? Changed;

    internal WorldNotes(string path) => this.path = Path.GetFullPath(path);

    internal List<WorldNote> Load()
    {
        if (!File.Exists(path)) return new();
        return JsonSerializer.Deserialize<List<WorldNote>>(File.ReadAllText(path), Json)
            ?? throw new InvalidDataException("The notes file must contain a JSON array.");
    }

    internal void Save(WorldNote note, bool delete)
    {
        // Reload before each write so edits made in the repository are retained.
        var notes = Load();
        notes.RemoveAll(n => n.Id == note.Id);
        if (!delete) notes.Add(note);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(notes, Json));
            File.Move(temporary, path, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
        Changed?.Invoke();
    }
}
