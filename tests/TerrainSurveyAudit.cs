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
            var ink=new TerrainGuideInk(layout,(edge,z)=>(
                new Vector2(edge.X*ElevationEdits.Cell,edge.Y*ElevationEdits.Cell-(z??0)),
                new Vector2(edge.Next.X*ElevationEdits.Cell,edge.Next.Y*ElevationEdits.Cell-(z??0))),_=>default);
            var visible=ink.Segments.Where(segment=>segment.A!=segment.B).ToArray();
            var drawn=visible.Where(segment=>segment.Exact).Select(segment=>segment.Part).ToHashSet();
            var expected=edits.Stencils.Select(stroke=>stroke.Part).ToHashSet();
            var hidden=expected.Except(drawn).ToArray();
            var duplicates=visible.Select(s=>Canonical(s.A,s.B,s.Part.Line)).GroupBy(s=>s).Count(group=>group.Count()>1);
            if(edits.NativeGuides.Length!=edits.Edges.Length || edits.Authored().HasEdits ||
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

    static (Vector2,Vector2,CliffLine) Canonical(Vector2 a,Vector2 b,CliffLine line)=>
        a.X<b.X || a.X==b.X && a.Y<b.Y?(a,b,line):(b,a,line);
}
