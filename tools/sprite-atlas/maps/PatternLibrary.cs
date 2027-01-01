using System.Text.Json;
using StardewPBR;

internal partial class Survey
{
    static readonly PatternStore patterns=new();
    sealed record PatternEdit(string Version,SpritePattern[] Drawings,SpritePattern[]? Before=null);

    static byte[] Library(PatternEdit? update)
    {
        string path=patterns.FilePath;
        if(update!=null)Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var writer=update==null?null:new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        patterns.Refresh(true);
        if(update!=null)
        {
            if(update.Before!=null)
                update=update with {Drawings=Rebase(patterns.Drawings.ToDictionary(Revision.Drawing),
                    update.Before.ToDictionary(Revision.Drawing),update.Drawings.ToDictionary(Revision.Drawing)).Values.ToArray()};
            else if(update.Version!=patterns.Version)throw new InvalidDataException("Stale drawing library");
            PatternStore.Check(update.Drawings);
            var original=patterns.Drawings.ToDictionary(d=>d.Id);
            foreach(var drawing in update.Drawings)
            {
                if(original.TryGetValue(drawing.Id,out var prior) &&
                    JsonSerializer.Serialize(prior,web)==JsonSerializer.Serialize(drawing,web))continue;
                if(!maps.TryGetValue("Maps/"+drawing.Map,out var map))throw new InvalidDataException("Unknown map");
                foreach(var m in drawing.Members)
                {
                    var layer=map.GetLayer(m.Layer);
                    if(layer==null || m.X>=layer.LayerWidth || m.Y>=layer.LayerHeight ||
                        layer.Tiles[m.X,m.Y] is not xTile.Tiles.StaticTile tile || tile.TileIndex!=m.Tile ||
                        tile.TileSheet.SheetWidth!=m.Columns || IndoorWall.AtlasKey(tile.TileSheet.ImageSource)!=m.Sheet)
                        throw new InvalidDataException("The source sprite has changed");
                }
                drawing.Compile();
            }
            var data=JsonSerializer.SerializeToUtf8Bytes(update.Drawings,web);
            if(data.Length>8388608)throw new InvalidDataException("Drawing library too large");
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllBytes(temp,data);File.Move(temp,path,true);}
            finally{File.Delete(temp);}
            patterns.Refresh(true);
        }
        return JsonSerializer.SerializeToUtf8Bytes(new PatternEdit(patterns.Version,patterns.Drawings),web);
    }
}
