using StardewPBR;

internal static class WorldNotesChecks
{
    internal static void Run(Action<bool, string> check)
    {
        string directory = Path.Combine(Path.GetTempPath(), "stardew-pbr-notes-" + Guid.NewGuid().ToString("N"));
        try
        {
            CheckEvidence(Path.Combine(directory,"evidence"),check);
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

    static void CheckEvidence(string folder,Action<bool,string> check)
    {
        var store=new WorldNotes(Path.Combine(folder,"world-notes.json"));
        var actor=new Cutout(7,20,5,10){ReviewId="(BC)12"};
        actor.Paint(7,18,0xff102030);
        var area=new MapWindow(100,400,32,32);
        var body=NoteSurface.Actor(actor,area,1);
        var savedPose=body.Pose;
        var moved=NoteSurface.Actor(actor,area,4);
        actor.Paint(8,18,0xff506070);
        check(body.X==105 && body.Y==410 && body.Owner!=moved.Owner &&
            body.Id==moved.Id && savedPose==moved.Pose && NoteSurface.Actor(actor,area,1).Pose!=savedPose,
            "a moving model keeps a stable ID and records the pinned pose and world bounds");
        var tile=new GroundSprite(419,"Maps/spring_outdoorsTileSheet","Buildings");
        var note=new WorldNote{Text="moving object over a tile",GroundSprite=tile,Map="Farm",Save="31"};
        note.Attach(body,"Orbit","Lit","abcdef0",30,42,1.25f);
        check(note.ModelId=="(BC)12" && note.Positional && note.GroundSprite==null,
            "an actor in front of a ground tile wins the pin without becoming a movable review station");
        var exhibit=new WorldNote{ModelId="building:Barn",ModelRevision="v1",ModelX=4};
        exhibit.Attach(body,"Game","Original","v2");
        check(exhibit.ModelId=="building:Barn" && exhibit.ModelRevision=="v1" && exhibit.ModelX==4 &&
            exhibit.Evidence?.Surface.Id==body.Id && !exhibit.Positional,
            "an exhibit keeps its catalog revision and local coordinates alongside the exact picked part");
        var terrain=new WorldNote{GroundSprite=tile};
        terrain.Attach(new("surface:Bank","Terrain","Bank",-1,0,0,32,32),"Game","Lit","abcdef0",zoom:.75f);
        check(terrain.ModelId!.EndsWith(":Buildings:419") && terrain.GroundSprite==tile && terrain.Positional,
            "terrain IDs name the painted layer and native frame without changing location scope");

        var fade=new[]{0xff0000ffu};
        NotePicture.Crossfade(fade,new[]{0xffff0000u},128);
        check(fade[0]==0xff7f0080u,"a comment during Q retains the mixed comparison colors");
        check(new SpriteOrigin("/local/user/content/object",4,8,16,32).ToString()=="object@4,8,16,32" &&
            SpriteOrigin.LocalName(@"C:\Private\Tileset")=="Tileset" &&
            SpriteOrigin.LocalName("Maps/spring_objects")=="Maps/spring_objects",
            "sprite evidence retains native source rectangles without machine paths");
        uint[] pixels=Enumerable.Repeat(0xff322110u,40*30).ToArray();
        var picture=NotePicture.Mark(40,30,19.92,10.1,pixels);
        var edge=NotePicture.Mark(4,4,-1,4,new uint[16]);
        check(!Directory.Exists(folder) && edge.X==0 && edge.Y==3 && picture.X==19 && picture.Y==10 &&
            pixels[419]==0xff322110u && pixels[424]!=pixels[419],
            "opening or cancelling allocates no file and the hollow cross leaves the hit pixel intact");
        store.Save(note,false,picture);
        var read=store.Load().Single();
        var file=Path.Combine(folder,"world-note-images",note.Id+".png");
        check(read.Evidence==note.Evidence && read.Positional && read.Screenshot==new NoteImage(
            "world-note-images/"+note.Id+".png",40,30,19,10) && File.Exists(file),
            "a saved comment links the local marked PNG, source, camera and exact pixel");
        var png=File.ReadAllBytes(file);
        using var data=new MemoryStream(png,41,png.Length-57);
        using var decompress=new System.IO.Compression.ZLibStream(data,System.IO.Compression.CompressionMode.Decompress);
        using var decoded=new MemoryStream();
        decompress.CopyTo(decoded);
        var rgb=decoded.ToArray();
        int center=10*121+19*3+1;
        check(png[0]==137 && png[1]==80 && rgb.Length==30*121 &&
            rgb[center]==16 && rgb[center+1]==33 && rgb[center+2]==50 && rgb[center+15]==255,
            "PNG decodes in top-down RGB order including the mark and the untouched center");
        read.Text="edit";
        store.Save(read,false,edge);
        check(store.Load().Single().Screenshot==note.Screenshot && File.ReadAllBytes(file).SequenceEqual(png),
            "editing a note cannot replace the initial evidence with another frame");
        store.Save(read,true);
        check(!File.Exists(file) && !store.Save(note,false,picture) && !File.Exists(file),
            "deletion cleans its image and stale writers cannot restore the note or the PNG");
        var blocked=Path.Combine(folder,"blocked");
        Directory.CreateDirectory(blocked);
        File.WriteAllText(Path.Combine(blocked,"world-note-images"),"unavailable");
        var denied=new WorldNotes(Path.Combine(blocked,"notes.json"));
        bool failed=false;
        try {denied.Save(terrain,false,picture);}
        catch(IOException){failed=true;}
        check(failed && terrain.Screenshot==null && denied.Load().Count==0 &&
            denied.Save(terrain,false) && denied.Load().Single().Evidence==terrain.Evidence,
            "a blocked screenshot folder allows an explicit text-only retry without a dangling image reference");
        string other=Path.Combine(folder,"other.png");
        File.WriteAllText(other,"unrelated file");
        var imported=new WorldNote{Id="../other",Screenshot=new("other.png",1,1,0,0)};
        store.Save(imported,true);
        check(File.Exists(other),"paths from imported comments cannot delete arbitrary files");
    }
}
