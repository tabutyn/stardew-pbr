using System.Text.Json;
using StardewPBR;

internal partial class Survey
{
    static readonly RoomLightStore lights=new();
    sealed record LightEdit(string Map,LightPin[] Before,LightPin[] After);

    // Compare only this map. A save from a different tab or another device
    // never overwrites a layout that changed while this editor was open.
    static byte[] LightLibrary(LightEdit? change)
    {
        if(change==null)
        {
            lights.Refresh(true);
            return JsonSerializer.SerializeToUtf8Bytes(lights.Layouts,web);
        }
        var file=lights.FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var writer=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        lights.Refresh(true);
        var next=new Dictionary<string,LightPin[]>(lights.Layouts);
        if(string.IsNullOrWhiteSpace(change.Map) || change.Before==null || change.After==null)
            throw new InvalidDataException("Invalid room");
        if(!(next.GetValueOrDefault(change.Map)??[]).SequenceEqual(change.Before))
            return JsonSerializer.SerializeToUtf8Bytes(new {conflict=true},web);
        if(change.After.Length==0)next.Remove(change.Map);
        else next[change.Map]=change.After;
        RoomLightStore.Check(next);
        Sync.Write(file,JsonSerializer.SerializeToUtf8Bytes(next,web),8388608);
        lights.Refresh(true);
        return JsonSerializer.SerializeToUtf8Bytes(new {saved=true},web);
    }
}
