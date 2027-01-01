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
            return Path.Combine(root,"StardewPBR","terrain-roles.json");
        }
    }

    internal readonly string FilePath;
    string? last;
    internal IReadOnlyDictionary<string,string> Choices {get;private set;}=new Dictionary<string,string>();
    internal IReadOnlyDictionary<SpriteKey,TerrainRole> Roles {get;private set;}=new Dictionary<SpriteKey,TerrainRole>();

    internal SpriteAssignments(string path)=>FilePath=Path.GetFullPath(path);

    // Keep the retired mesh assignments file separate. Neither old body
    // IDs nor numeric enum values are legal inputs to the role solver.
    internal static Dictionary<SpriteKey,TerrainRole> Bind(IReadOnlyDictionary<string,string> changes)
    {
        var roles=new Dictionary<SpriteKey,TerrainRole>();
        foreach(var (identity,name) in changes)
        {
            int split=identity.LastIndexOf('#');
            if(split<=0 || !int.TryParse(identity[(split+1)..],out int id) ||
                (uint)id>=(identity.StartsWith("room/",StringComparison.Ordinal)?65536:4096) || id.ToString(System.Globalization.CultureInfo.InvariantCulture)!=identity[(split+1)..])
                throw new InvalidDataException("Invalid terrain sprite ID.");
            if(identity.StartsWith("room/",StringComparison.Ordinal))
            {
                var parts=identity[..split].Split('/',4);
                if(parts.Length!=4 || !int.TryParse(parts[1],out int columns) || name is not ("Wall" or "Floor" or "Surface" or "Trim" or "Fixture" or "Overlay" or "Empty") ||
                    !(parts[2].StartsWith("Buildings") || TerrainSpriteMap.Foreground(parts[2]) ||
                        parts[2].StartsWith("Back") && parts[2].Length>=4 && parts[2][4..].All(char.IsDigit)) ||
                    RoomSprite.Find(new(parts[3],columns,id)) is not { } asset ||
                    asset.Key.Assignment(parts[2])!=identity)
                    throw new InvalidDataException("Expected a registered interior sprite and its source layer.");
                continue;
            }
            var key=new SpriteKey(identity[..split],id);
            if(key.Family is not ("outdoorsTileSheet" or "outdoorsTileSheet2") ||
                SpriteTile.NativeRole(key)==TerrainRole.Ground)
                throw new InvalidDataException("Expected a registered cliff sprite.");
            if(!Enum.TryParse<TerrainRole>(name,out var role) || !Enum.IsDefined(typeof(TerrainRole),role) ||
                role.ToString()!=name)throw new InvalidDataException("Expected Ground, Base, Wall or Crest.");
            roles.Add(key,role);
        }
        return roles;
    }

    // Swap only after every entry validates. Existing captures retain their
    // previous snapshot until the replacement scene is ready to present.
    internal bool Refresh()
    {
        string text;
        if(!File.Exists(FilePath))text=AtlasDefaults.Fallback(FilePath);
        else try
        {
            using var file=new FileStream(FilePath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(file.Length>65536)throw new InvalidDataException("Oversized terrain roles.");
            using var input=new StreamReader(file);
            text=input.ReadToEnd();
        }
        catch(FileNotFoundException){text=AtlasDefaults.Fallback(FilePath);}
        catch(DirectoryNotFoundException){text=AtlasDefaults.Fallback(FilePath);}
        if(text==last)return false;
        var choices=JsonSerializer.Deserialize<Dictionary<string,string>>(text)
            ??throw new InvalidDataException("Invalid terrain roles.");
        if(choices.Count==Choices.Count && choices.All(e=>Choices.GetValueOrDefault(e.Key)==e.Value &&
            Choices.ContainsKey(e.Key)))
        {last=text;return false;}
        Roles=Bind(choices);
        Choices=choices;
        last=text;
        return true;
    }
}
