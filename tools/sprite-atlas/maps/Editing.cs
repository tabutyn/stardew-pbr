using System.Text.Json;
using StardewPBR;

internal partial class Survey
{
    static readonly SculptStore sculpts=new(SculptStore.DefaultPath);
    sealed record SaveMeshes(string Version,TerrainSculpt Book,TerrainSculpt? Before=null);

    // Open drafts can outlive an incoming sync. Rebase only the files
    // touched by this save under the same lock as ordinary local writes.
    static Dictionary<string,T> Rebase<T>(Dictionary<string,T> current,Dictionary<string,T> before,Dictionary<string,T> after)
        where T:class
    {
        foreach(var key in before.Keys.Union(after.Keys))
        {
            var value=current.GetValueOrDefault(key);
            var desired=after.GetValueOrDefault(key);
            var actual=JsonSerializer.Serialize(value,web);
            if(actual==JsonSerializer.Serialize(desired,web))continue;
            if(actual!=JsonSerializer.Serialize(before.GetValueOrDefault(key),web))
                throw new InvalidDataException("Newer edit to "+key);
            if(desired==null)current.Remove(key);
            else current[key]=desired;
        }
        return current;
    }

    static TerrainSculpt RebaseMeshes(TerrainSculpt current,TerrainSculpt before,TerrainSculpt after)
    {
        static string Edge(TerrainSculpt.Border e)=>Revision.Contact(e.Members);
        static string Corner(TerrainSculpt.Junction c)=>Revision.Contact(c.Members);
        return new(1,Rebase(new(current.Tiles),before.Tiles,after.Tiles),
            Rebase(current.Edges.ToDictionary(Edge),before.Edges.ToDictionary(Edge),after.Edges.ToDictionary(Edge)).Values.ToArray(),
            Rebase(current.Corners.ToDictionary(Corner),before.Corners.ToDictionary(Corner),after.Corners.ToDictionary(Corner)).Values.ToArray());
    }
    static byte[] MeshLibrary(SaveMeshes? change)
    {
        string path=sculpts.FilePath;
        if(change!=null)Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var writer=change==null?null:new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        sculpts.Refresh(true);
        if(change!=null)
        {
            if(change.Before!=null)
                change=change with {Book=RebaseMeshes(sculpts.Book,change.Before,change.Book)};
            else if(change.Book==null || change.Version!=sculpts.Version)
                throw new InvalidDataException("Stale edit. Reload the library.");
            change.Book.Compile();
            byte[] data=JsonSerializer.SerializeToUtf8Bytes(change.Book,web);
            if(data.Length>8388608)throw new InvalidDataException("Mesh library too large.");
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllBytes(temp,data);
                File.Move(temp,path,true);
            }
            finally{File.Delete(temp);}
            sculpts.Refresh(true);
        }
        return JsonSerializer.SerializeToUtf8Bytes(new SaveMeshes(sculpts.Version,sculpts.Book),web);
    }
}
