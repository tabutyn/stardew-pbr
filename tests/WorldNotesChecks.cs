using StardewPBR;

internal static class WorldNotesChecks
{
    internal static void Run(Action<bool, string> check)
    {
        string directory = Path.Combine(Path.GetTempPath(), "stardew-pbr-notes-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new WorldNotes(Path.Combine(directory, "notes.json"));
            check(store.Load().Count == 0, "missing notes file starts empty");
            var first = new WorldNote { Save = "42", Map = "Farm", X = 12.5f, Y = 91, Z = 60, Text = "Raise this bank" };
            var second = new WorldNote { Save = "43", Map = "Farm", X = 12.5f, Y = 91, Z = -8, Text = "Check water" };
            var grass=new GroundSprite(419,"Maps/spring_outdoorsTileSheet","Buildings");
            var under=new GroundSprite(0,grass.Sheet,"Back");
            GroundSprite? Pick(float x)=>GroundSprite.Visible(x,91,60,
                (tx,ty)=>tx==0 && ty==1?new[]{grass,under}:Array.Empty<GroundSprite>(),
                (t,u,v)=>u==12 && v==15);
            first.GroundSprite=Pick(first.X);
            check(first.GroundSprite==grass && Pick(15)==under && Pick(-.2f)==null &&
                Pick(16)==null && first.ModelId==null,
                "a raised pin resolves the visible layer at Y minus Z and keeps Back frame zero through transparent pixels");
            check(first.Header(80,s=>s.Length).StartsWith("Sprite #419 · Buildings · spring_outdoorsTileSheet") &&
                first.Header(12,s=>s.Length)=="Sprite #419" &&
                second.Header(80,s=>s.Length).StartsWith("World note · Open"),
                "note headers keep the sprite number first in narrow windows and support old notes");
            store.Save(first, false);
            store.Save(second, false);
            var restored = store.Load();
            check(restored.Count == 2 && restored.Any(n => n.Id == first.Id && n.X == 12.5f &&
                n.Y == 91 && n.Z == 60 && n.Save == "42" && n.Text == first.Text && n.GroundSprite==grass),
                "notes retain coordinates, save, map and text");
            first.Text = "Fix the cliff";
            store.Save(first, false);
            check(store.Load().Count == 2 && store.Load().Any(n => n.Id == first.Id && n.Text == first.Text),
                "editing a note preserves other notes");
            first.Resolved=true;
            first.Resolution="Raised the cliff.";
            first.ResolutionCommit="abc123";
            first.ResolvedUtc=DateTime.UtcNow;
            store.Save(first,false);
            var fixedNote=store.Load().Single(n=>n.Id==first.Id);
            check(fixedNote.Resolved && fixedNote.Resolution=="Raised the cliff." &&
                fixedNote.ResolutionCommit=="abc123" && fixedNote.ResolvedUtc!=null &&
                fixedNote.Text==first.Text && store.Load().Count==2,
                "fixed notes retain the original comment, location and resolution");
            fixedNote.Resolved=false;
            fixedNote.ResolvedUtc=null;
            fixedNote.Resolution=fixedNote.ResolutionCommit="";
            store.Save(fixedNote,false);
            check(!store.Load().Single(n=>n.Id==first.Id).Resolved,
                "a fixed note can be reopened without deleting it");
            var editor=new NoteText("one two\nthree");
            float Measure(string s)=>s.Length;
            var lines=editor.Lines(4,Measure);
            check(lines.Select(l=>editor.Text.Substring(l.Start,l.Length)).SequenceEqual(
                new[]{"one ","two","thre","e"}) && editor.Row(lines,8)==2,
                "notes wrap words, long words and explicit newlines");
            editor.SelectAll();editor.Insert("first\r\nsecond");
            editor.Move(5);editor.Delete();editor.Backspace();
            check(editor.Text=="firssecond" && editor.Caret==4,
                "multiline editing normalizes newlines and preserves caret positions");
            var words=new NoteText("check wet cliff  ");
            words.Backspace(word:true);
            check(words.Text=="check wet " && words.Caret==10,
                "word backspace removes the previous word and trailing spaces");
            words.Move(0);
            words.Move(5,select:true);
            words.Backspace(word:true);
            check(words.Text==" wet " && words.Caret==0,
                "word backspace deletes the selection before looking for a whole word");
            var letters=new NoteText("Amé");
            letters.Backspace();
            check(letters.Text=="Am","backspace removes a combining character together with its base");
            var repeat=new NoteBackspaceRepeat();
            check(repeat.Press(100) && !repeat.Press(160) && !repeat.Update(true,449) &&
                repeat.Update(true,450) && !repeat.Update(true,494) && repeat.Update(true,495) &&
                !repeat.Update(false,540) && !repeat.Update(true,720) && repeat.Press(721),
                "held Backspace delays, repeats steadily and resets on release or lost focus");
            store.Save(first, true);
            check(store.Load().Count == 1 && store.Load()[0].Id == second.Id, "deleting removes only the selected note");
            var model = new WorldNote { Save = "42", Map = "Review", Text = "Check this eave",
                ModelId = "building:Barn", ModelName = "Barn",
                ModelX = 7.5f, ModelY = -14.875f, ModelZ = 33.5f };
            store.Save(model.Copy(), false);
            var loaded = store.Load().Single(n => n.Id == model.Id);
            check(loaded.ModelId == model.ModelId && loaded.ModelName == "Barn" && loaded.ModelX == 7.5f &&
                loaded.ModelY == -14.875f && loaded.ModelZ == 33.5f && store.Load()[0].ModelId == null,
                "review notes persist native IDs and exact model coordinates alongside older world notes");
            int refreshes=0;
            store.Changed+=()=>refreshes++;
            string oldCopy=System.Text.Json.JsonSerializer.Serialize(new[]{second,model,first});
            string otherCopy=Path.Combine(directory,"other-machine","notes.json");
            Directory.CreateDirectory(Path.GetDirectoryName(otherCopy)!);
            File.WriteAllText(otherCopy,oldCopy);
            var other=new WorldNotes(otherCopy,directory);
            check(other.Load().All(note=>note.Id!=first.Id) && !other.Save(first,false) &&
                other.Load().Select(note=>note.Id).SequenceEqual(new[]{second.Id,model.Id}),
                "a shared deletion hides the same note in a stale copy and rejects a stale editor save");
            File.WriteAllText(Path.Combine(directory,"notes.json"),oldCopy);
            store.Refresh();
            store.Refresh();
            check(refreshes==1 && store.Load().All(note=>note.Id!=first.Id),
                "external file changes refresh markers once and cannot resurrect deleted notes");

            using var packaged=typeof(WorldNotes).Assembly.GetManifestResourceStream(WorldNotes.DeletionsResource)!;
            var deleted=System.Text.Json.JsonSerializer.Deserialize<string[]>(packaged)!;
            string standalone=Path.Combine(directory,"old-build-notes","notes.json");
            Directory.CreateDirectory(Path.GetDirectoryName(standalone)!);
            File.WriteAllText(standalone,System.Text.Json.JsonSerializer.Serialize(new[]
            {
                new WorldNote{Id=deleted[0],Resolved=true,Text="Already deleted"},second
            }));
            check(new WorldNotes(standalone).Load().Single().Id==second.Id,
                "packaged deletion history protects older local notes on a fresh build");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
