using StardewPBR;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

internal static class ArchitectureChecks
{
    static string Source([CallerFilePath]string path="")=>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"..","src"));

    internal static void Run(Action<bool,string> check)
    {
        var shared=typeof(Scene).Assembly;
        check(shared!=typeof(ArchitectureChecks).Assembly && shared==typeof(WorldAssembly).Assembly &&
            shared==typeof(GpuFrame).Assembly && shared==typeof(DeveloperSettings).Assembly,
            "offline tools and tests reference the same production core");
        check(shared.GetReferencedAssemblies().All(a=>a.Name is not
            ("Stardew Valley" or "StardewModdingAPI" or "MonoGame.Framework" or "xTile" or "Tests")),
            "the shared core has no game or test dependencies");
        // Architecture rules apply to a source checkout. Packaged test
        // binaries can run the two assembly checks without source files.
        string root=Source();
        if(!File.Exists(Path.Combine(root,"StardewPBR.csproj")))return;
        string Code(string file)=>Regex.Replace(File.ReadAllText(Path.Combine(root,file+".cs")),@"//[^\r\n]*","");
        foreach(string path in new[]{"World/WorldAssembly","World/WorldModels","World/WorldPrimitives","World/WorldBuilder"})
            check(!Regex.IsMatch(Code(path),@"\b(Survey|Orbit|OrbitMenu|GpuComposite|DeveloperPanel|Game1)\b"),
                path+" constructs geometry without camera or UI dispatch");
        foreach(string path in new[]{"Rendering/GpuFrame","Rendering/GpuComposite","Rendering/GpuShader"})
            check(!Regex.IsMatch(Code(path),@"\b(Design|Game1|TerrainLayout|TileIndex|MapTerrain)\b"),
                path+" consumes surfaces without selecting a location or model");
    }
}
