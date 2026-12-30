using System.Text.Json;
using StardewPBR;

// Search the native layers, including occluded tiles. An occurrence is a
// candidate for a regression test, never evidence of a defect by itself.
internal static class PinSurvey
{
    const string Yard="StardewPBR_ReviewYard_";

    static string Signature(xTile.Map map,int x,int y,Action<string>? collect=null)
    {
        var layers=new List<string>();
        foreach(var l in map.Layers)
            if((uint)x<l.LayerWidth && (uint)y<l.LayerHeight && l.Tiles[x,y] is { } t)
            {
                var frame=$"{t.TileSheet.ImageSource}#{t.TileIndex}";
                collect?.Invoke(frame);
                layers.Add($"{l.Id}={frame}");
            }
        return string.Join(" ",layers);
    }

    internal static void Run(string file,SortedDictionary<string,xTile.Map> maps,SortedDictionary<string,Sheet> sheets,string[] revisions)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(file));
        var pins=new List<object>();
        var unknown=new List<string>();
        var frames=new SortedDictionary<string,SortedDictionary<string,List<string>>>(StringComparer.Ordinal);
        foreach(var pin in doc.RootElement.EnumerateArray())
        {
            if(revisions.Length==0)
            {
                if(pin.TryGetProperty("Resolved",out var closed) && closed.GetBoolean())continue;
            }
            else if(!pin.TryGetProperty("ResolutionCommit",out var revision) ||
                !revisions.Any(r=>r.Length>=7 && revision.GetString()?.StartsWith(r,StringComparison.OrdinalIgnoreCase)==true))
                continue;
            var id=pin.GetProperty("Id").GetString()!;
            var name=pin.GetProperty("Map").GetString()!;
            string? asset=name==Yard+TownStreet.Page?"Maps/Town":
                name.StartsWith(Yard,StringComparison.Ordinal)?
                    CliffVisit.Stops.FirstOrDefault(v=>Yard+v.MapKey==name)?.Asset:"Maps/"+name;
            int x=(int)Math.Floor(pin.GetProperty("X").GetDouble()/16);
            int y=(int)Math.Floor((pin.GetProperty("Y").GetDouble()-pin.GetProperty("Z").GetDouble())/16);
            if(asset==null || !maps.TryGetValue(asset,out var map) || Signature(map,x,y,k=>frames.TryAdd(k,new(StringComparer.Ordinal))) is not {Length:>0} stack)
            {
                unknown.Add(id);
                continue;
            }
            // The native layers are context. A foreground model can own
            // the pinned pixel even when every tile in the stack is flat.
            JsonElement? Field(string key)=>pin.TryGetProperty(key,out var value)?value:null;
            pins.Add(new{id,asset,x,y,stack,modelId=Field("ModelId"),revision=Field("ModelRevision"),
                evidence=Field("Evidence"),screenshot=Field("Screenshot")});
        }
        foreach(var (asset,map) in maps)
        foreach(var layer in map.Layers)
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
        {
            if(layer.Tiles[x,y] is not { } t ||
                !frames.TryGetValue($"{t.TileSheet.ImageSource}#{t.TileIndex}",out var contexts))continue;
            var key=Signature(map,x,y);
            if(!contexts.TryGetValue(key,out var sites))contexts.Add(key,sites=new());
            sites.Add($"{asset} {layer.Id} {x},{y}");
        }
        if(revisions.Length!=0 && pins.Count+unknown.Count==0)
            throw new InvalidDataException("No notes match the requested resolution commits");
        var selected=frames.Values.SelectMany(f=>f.Values).SelectMany(c=>c).ToHashSet();
        var report=new{pins,unknown,frames,assemblies=Assemblies.Check(maps,sheets),
            geometry=Replay.Check(maps,sheets,selected)};
        Console.WriteLine(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
    }
}
