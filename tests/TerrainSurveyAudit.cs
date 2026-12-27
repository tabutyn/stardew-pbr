using System.Numerics;

namespace StardewPBR;

internal static class TerrainSurveyAudit
{
    internal static void Run()
    {
        const string prefix="StardewPBR.TerrainSeeds.map-";
        var assembly=typeof(ElevationFiles).Assembly;
        var resources=assembly.GetManifestResourceNames().Where(name=>name.StartsWith(prefix,StringComparison.Ordinal))
            .OrderBy(name=>name,StringComparer.Ordinal).ToArray();
        if(resources.Length==0)throw new InvalidDataException("The build has no terrain surveys.");
        var invalid=new List<string>();
        Console.WriteLine("Map\tFronts\tSide and back edges\tExpected ink parts\tHidden parts\tRepeated spans");
        foreach(var name in resources)
        {
            var key=new TerrainMapKey(Uri.UnescapeDataString(name[prefix.Length..^5]));
            var edits=ElevationFiles.Seed(key);
            var layout=CliffLayout.Fit(edits,Reconstruction.Game.ZScale);
            var ink=Ink(layout);
            var visible=ink.Segments.Where(segment=>segment.A!=segment.B).ToArray();
            var drawn=visible.Where(segment=>segment.Exact).Select(segment=>segment.Part).ToHashSet();
            var expected=edits.Stencils.Select(stroke=>stroke.Part).ToHashSet();
            var hidden=expected.Except(drawn).ToArray();
            var duplicates=visible.Select(s=>Canonical(s.A,s.B,s.Part.Line)).GroupBy(s=>s).Count(group=>group.Count()>1);
            if(edits.Surfaces!=null || edits.NativeGuides.Length!=edits.Edges.Length || edits.Authored().HasEdits ||
                edits.Fronts.Any(mark=>mark.CrestGuide==null && mark.ToeGuide==null ||
                    mark.CrestGuide.HasValue && mark.ToeGuide.HasValue && mark.Rise==null) ||
                edits.Stencils.Any(stroke=>stroke.A==stroke.B) ||
                visible.Length==0)
                throw new InvalidDataException($"Invalid surveyed contour in {key.Value}.");
            Console.WriteLine($"{key.Value}\t{edits.Fronts.Length}\t{edits.SingleEdges.Length}\t{expected.Count}\t{hidden.Length}\t{duplicates}");
            if(hidden.Length!=0 || duplicates!=0)invalid.Add(key.Value);
            foreach(var part in hidden)
                Console.WriteLine($"hidden\t{key.Value}\t{part.Edge.X}\t{part.Edge.Y}\t{part.Edge.AlongX}\t{part.Line}");
        }
        if(invalid.Count!=0)
            throw new InvalidDataException($"Surveyed strokes are hidden or repeated on {string.Join(", ",invalid)}.");
    }

    internal static void Draft(string folder,string asset)
    {
        var key=TerrainMapKey.From(asset,asset);
        string path=Path.Combine(folder,key.FileName);
        if(!File.Exists(path))throw new FileNotFoundException("The map draft does not exist.",path);
        var file=new ElevationFiles(folder);
        var draft=file.Read(key,"draft",asset);
        var survey=ElevationFiles.Seed(key);
        var preview=draft.AddSurvey(survey);
        int added=preview.Edges.Length-draft.Edges.Length;
        var before=Exact(draft);
        var after=Exact(preview);
        var lost=before.Keys.Except(after.Keys).ToArray();
        int repeated=after.Count(pair=>pair.Value>Math.Max(1,before.GetValueOrDefault(pair.Key)));
        if(!preview.Pins.SequenceEqual(draft.Pins) || !ReferenceEquals(preview.Surfaces,draft.Surfaces) ||
            !preview.ErasedJoins.SequenceEqual(draft.ErasedJoins) || !preview.AddSurvey(survey).SameGeometry(preview) ||
            !preview.Stencils.Take(draft.Stencils.Length).SequenceEqual(draft.Stencils))
            throw new InvalidDataException("Adding a survey changed the existing stored draft.");
        Console.WriteLine($"{key.Value}: {draft.Edges.Length} saved edges, {added} proposed, {before.Count-lost.Length}/{before.Count} existing exact spans displayed, {repeated} new repeated spans.");
        foreach(var lostSpan in lost.Take(12))Console.WriteLine($"missing from preview: {lostSpan}");
        if(lost.Length!=0 || repeated!=0)
            throw new InvalidDataException("The proposed survey obscures or repeats an existing stroke.");

        static Dictionary<(Vector2,Vector2,CliffLine),int> Exact(ElevationEdits edits)=>
            Ink(CliffLayout.Fit(edits,Reconstruction.Game.ZScale)).Segments
                .Where(span=>span.Exact && span.A!=span.B)
                .GroupBy(span=>Canonical(span.A,span.B,span.Part.Line)).ToDictionary(group=>group.Key,group=>group.Count());
    }

    static TerrainGuideInk Ink(CliffLayout layout)=>new(layout,(edge,z)=>(
        new Vector2(edge.X*ElevationEdits.Cell,edge.Y*ElevationEdits.Cell-(z??0)),
        new Vector2(edge.Next.X*ElevationEdits.Cell,edge.Next.Y*ElevationEdits.Cell-(z??0))),_=>default);

    static (Vector2,Vector2,CliffLine) Canonical(Vector2 a,Vector2 b,CliffLine line)=>
        a.X<b.X || a.X==b.X && a.Y<b.Y?(a,b,line):(b,a,line);
}
