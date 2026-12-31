using System.Text.Json;

namespace StardewPBR;

// One shared snapshot per user, independent of a save, mod installation,
// launcher's temporary config directory or reviewer port. No map coordinates.
internal sealed class SpriteAssignments
{
    internal static string DefaultPath
    {
        get
        {
            if(Environment.GetEnvironmentVariable("PBR_SPRITE_ASSIGNMENTS") is {Length:>0} path &&
                Path.IsPathFullyQualified(path))return path;
            string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string root=OperatingSystem.IsWindows()?Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData):
                OperatingSystem.IsMacOS()?Path.Combine(home,"Library","Application Support"):Path.Combine(home,".local","share");
            return Path.Combine(root,"StardewPBR","sprite-assignments.json");
        }
    }

    internal readonly string FilePath;
    string? last;
    internal IReadOnlyDictionary<string,string> Choices {get;private set;}=new Dictionary<string,string>();
    internal IReadOnlyDictionary<SpriteKey,SpriteTile> Models {get;private set;}=new Dictionary<SpriteKey,SpriteTile>();

    internal SpriteAssignments(string path)=>FilePath=Path.GetFullPath(path);

    // Bind only direct, registered, same-sheet bodies. Preserve the original
    // key for picking and alpha. Choosing B for A never follows B's edits.
    internal static Dictionary<SpriteKey,SpriteTile> Bind(IReadOnlyDictionary<string,string> changes)
    {
        static SpriteKey Key(string? value)
        {
            int split=value?.LastIndexOf('#')??-1;
            if(value==null || split<=0 || !int.TryParse(value[(split+1)..],out int id) ||
                (uint)id>=4096 || id.ToString(System.Globalization.CultureInfo.InvariantCulture)!=value[(split+1)..])
                throw new InvalidDataException("Invalid terrain sprite ID.");
            var key=new SpriteKey(value[..split],id);
            if(key.Family is not ("outdoorsTileSheet" or "outdoorsTileSheet2" or "town") ||
                SpriteTile.Profile(key).Kind==ReliefKind.Floor)
                throw new InvalidDataException("Unknown terrain sprite.");
            return key;
        }
        var models=new Dictionary<SpriteKey,SpriteTile>();
        foreach(var (identity,replacement) in changes)
        {
            var from=Key(identity);
            var to=replacement=="plane"?TerrainCatalog.FloorGrid:Key(replacement);
            if(from==to || (replacement!="plane" && from.Family!=to.Family))
                throw new InvalidDataException("Invalid terrain model assignment.");
            models.Add(from,SpriteTile.Get(to));
        }
        return models;
    }

    // Swap only after every entry validates. Existing captures retain their
    // previous snapshot until the replacement scene is ready to present.
    internal bool Refresh()
    {
        if(last=="{}" && !File.Exists(FilePath))return false;
        string text;
        try
        {
            using var file=new FileStream(FilePath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(file.Length>65536)throw new InvalidDataException("Oversized terrain assignments.");
            using var input=new StreamReader(file);
            text=input.ReadToEnd();
        }
        catch(FileNotFoundException){text="{}";}
        catch(DirectoryNotFoundException){text="{}";}
        if(text==last)return false;
        var choices=JsonSerializer.Deserialize<Dictionary<string,string>>(text)
            ??throw new InvalidDataException("Invalid terrain assignments.");
        if(choices.Count==Choices.Count && choices.All(e=>Choices.GetValueOrDefault(e.Key)==e.Value &&
            Choices.ContainsKey(e.Key)))
        {last=text;return false;}
        Models=Bind(choices);
        Choices=choices;
        last=text;
        return true;
    }
}
