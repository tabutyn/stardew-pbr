using System.Text.Json;
using StardewPBR;

internal partial class Survey
{
    static readonly SculptStore sculpts=new(SculptStore.DefaultPath);
    sealed record SaveMeshes(string Version,TerrainSculpt Book);
    static byte[] MeshLibrary(SaveMeshes? change)
    {
        string path=sculpts.FilePath;
        if(change!=null)Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var writer=change==null?null:new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        sculpts.Refresh(true);
        if(change!=null)
        {
            if(change.Book==null || change.Version!=sculpts.Version)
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
