using System.Numerics;
using System.Text.Json;

namespace StardewPBR;

// Coordinates are native map pixels (16 per tile), before any view crop.
// Distinct house upgrades own distinct layouts. No file means no panels.
internal sealed record LightPin(int X,int Y,int Size);

internal sealed class RoomLightStore
{
    internal readonly string FilePath;
    internal Dictionary<string,LightPin[]> Layouts {get;private set;}=new();
    (long,long)? stamp;
    internal RoomLightStore(string? path=null)=>FilePath=path??Path.ChangeExtension(SpriteAssignments.DefaultPath,"lights.json");

    internal static void Check(Dictionary<string,LightPin[]> book)
    {
        if(book==null || book.Count>4096)throw new InvalidDataException("Invalid light library");
        foreach(var (key,pins) in book)
        {
            if(string.IsNullOrWhiteSpace(key) || key.Length>256 || key!=IndoorWall.AtlasKey(key) ||
               pins==null || pins.Length is <1 or >24 ||
               pins.Any(p=>p==null || p.X is <0 or >65535 || p.Y is <0 or >65535 ||
                   p.Size is <4 or >CeilingLamp.MaxSize || p.Size%2!=0) ||
               pins.DistinctBy(p=>(p.X,p.Y)).Count()!=pins.Length)
                throw new InvalidDataException("Invalid ceiling panel positions or sizes");
        }
    }

    internal CeilingRoom[] Place(string map,Vector2 origin)=>
        Layouts.TryGetValue(IndoorWall.AtlasKey(map),out var pins)
            ?pins.Select(p=>new CeilingRoom(new Vector2(p.X,p.Y)-origin,default){ManualSize=p.Size}).ToArray()
            :Array.Empty<CeilingRoom>();

    internal bool Refresh(bool force=false)
    {
        var file=new FileInfo(FilePath);
        var next=file.Exists?(file.LastWriteTimeUtc.Ticks,file.Length):(0L,0L);
        if(!force && next==stamp)return false;
        if(next.Item2>8388608)throw new InvalidDataException("Oversized light library");
        var book=file.Exists?JsonSerializer.Deserialize<Dictionary<string,LightPin[]>>(File.ReadAllBytes(FilePath),TerrainSculpt.Json)
            ??throw new InvalidDataException("Missing light library"):new();
        Check(book);
        bool changed=Layouts.Count!=book.Count || book.Any(kv=>!Layouts.TryGetValue(kv.Key,out var old) || !old.SequenceEqual(kv.Value));
        Layouts=book;
        stamp=next;
        return changed;
    }
}
