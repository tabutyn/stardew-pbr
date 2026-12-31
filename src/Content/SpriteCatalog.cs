using System.Text.Json;
using System.Text.Json.Serialization;

namespace StardewPBR;

internal sealed record SpriteEntry(string Name,string Category,string? Asset=null,int? Frame=null,
    string? GeometryRevision=null,string? ReviewedRevision=null,DateTime? ReviewedUtc=null,string? ShoreJoin=null,
    int[]? ShoreWidths=null,DateTime? RevokedUtc=null);

internal static class SpriteCatalog
{
    internal const string ResourceName="StardewPBR.SpriteInventory";
    internal static readonly JsonSerializerOptions Json=new()
    {
        PropertyNamingPolicy=JsonNamingPolicy.CamelCase,
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull
    };

    sealed record Document(int SchemaVersion,Dictionary<string,SpriteEntry> Sprites);

    internal static Dictionary<string,SpriteEntry> Read(Stream data)
    {
        var document=JsonSerializer.Deserialize<Document>(data,Json);
        if(document is not {SchemaVersion:1,Sprites:not null})
            throw new InvalidDataException("Unsupported sprite inventory format.");
        return document.Sprites;
    }

    internal static Dictionary<string,SpriteEntry> Packaged()
    {
        using var data=typeof(SpriteCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException("The packaged sprite inventory is missing.");
        return Read(data);
    }
}
