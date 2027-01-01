namespace StardewPBR;

// Only unpaired installs without local choices use the published labels.
// Never replay the fallback as a local edit when a device joins the cloud.
internal static class AtlasDefaults
{
    internal static string DirectoryPath=>Path.Combine(Path.GetDirectoryName(SpriteAssignments.DefaultPath)!,"AtlasCloud");
    internal static bool Isolated=>Environment.GetEnvironmentVariable("PBR_SPRITE_ASSIGNMENTS") is {Length:>0} path &&
        Path.IsPathFullyQualified(path);

    internal static readonly Lazy<string> Published=new(()=>{
        using var stream=typeof(AtlasDefaults).Assembly.GetManifestResourceStream("StardewPBR.AtlasRoles")
            ??throw new InvalidDataException("Missing Atlas roles");
        using var input=new StreamReader(stream);
        return input.ReadToEnd();
    });

    internal static string Fallback(string file)=>!Isolated && file==SpriteAssignments.DefaultPath &&
        !File.Exists(Path.Combine(DirectoryPath,"HOST_TOKEN")) && !File.Exists(Path.Combine(DirectoryPath,"last-sync.json"))
        ?Published.Value:"{}";
}
