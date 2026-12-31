namespace StardewPBR;

// Asset identity is independent of season and capture window.
internal readonly record struct TerrainMapKey(string Value)
{
    internal static TerrainMapKey From(string? asset,string location)
    {
        var map=Normalize(string.IsNullOrWhiteSpace(asset)?"location/"+location:asset);
        return new(map);
    }

    static string Normalize(string value)=>value.Trim().Replace('\\','/').Trim('/').ToLowerInvariant();
}
