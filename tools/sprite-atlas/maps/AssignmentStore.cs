using StardewPBR;
using System.Text.Json;

internal partial class Survey
{
    // The server is the only writer. Each request changes one sprite. Reload
    // under the writer lock so another tab can't replace unrelated choices.
    sealed record Edit(string Sprite,string? Before,string? After);
    sealed class AssignmentStore
    {
        readonly SpriteAssignments state=new(SpriteAssignments.DefaultPath);

        internal byte[] Read()
        {
            state.Refresh();
            return JsonSerializer.SerializeToUtf8Bytes(state.Choices);
        }

        internal byte[] Save(Edit edit)
        {
            string file=state.FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var writer=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            state.Refresh();
            var choices=new Dictionary<string,string>(state.Choices);
            if(string.IsNullOrEmpty(edit.Sprite))throw new InvalidDataException();
            string? current=choices.GetValueOrDefault(edit.Sprite);
            if(current!=edit.Before || current==edit.After)return Read();
            if(edit.After==null)choices.Remove(edit.Sprite);
            else choices[edit.Sprite]=edit.After;
            SpriteAssignments.Bind(choices);
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                var data=JsonSerializer.SerializeToUtf8Bytes(choices,new JsonSerializerOptions {WriteIndented=true});
                if(data.Length>65536)throw new InvalidDataException("Too many role changes.");
                File.WriteAllBytes(temp,data);
                File.Move(temp,file,true);
            }
            finally{File.Delete(temp);}
            return Read();
        }
    }
}
