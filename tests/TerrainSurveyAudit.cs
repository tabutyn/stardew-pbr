using System.Numerics;

namespace StardewPBR;

internal static class TerrainSurveyAudit
{
    internal static void Run()
    {
        const string prefix="StardewPBR.TerrainSeeds.";
        var assembly=typeof(ElevationFiles).Assembly;
        var resources=assembly.GetManifestResourceNames().Where(name=>name.StartsWith(prefix,StringComparison.Ordinal))
            .OrderBy(name=>name,StringComparer.Ordinal).ToArray();
        if(resources.Length==0)throw new InvalidDataException("The build has no terrain surveys.");
        var invalid=new List<string>();
        Console.WriteLine("Map\tFronts\tSide and back edges\tExpected ink parts\tHidden parts\tRepeated spans");
        foreach(var name in resources)
        {
            string file=name[prefix.Length..];
            const string suffix=".json.gz";
            int start=file.IndexOf("map-",StringComparison.Ordinal);
            if(start<0 || !file.EndsWith(suffix,StringComparison.Ordinal))throw new InvalidDataException(file);
            string? season=start==0?null:file[..(start-1)];
            var key=new TerrainMapKey(Uri.UnescapeDataString(file[(start+4)..^suffix.Length]));
            string label=season==null?key.Value:$"{key.Value} ({season})";
            var edits=ElevationFiles.Seed(key,season);
            var layout=CliffLayout.Fit(edits,Reconstruction.Game.ZScale);
            var ink=Ink(layout);
            var visible=ink.Segments.Where(segment=>segment.A!=segment.B).ToArray();
            var drawn=visible.Where(segment=>segment.Exact)
                .Select(segment=>(segment.Part,Canonical(segment.A,segment.B,segment.Part.Line))).ToHashSet();
            var expected=edits.Stencils.Select(stroke=>stroke.Part).ToHashSet();
            var sides=expected.Where(part=>part.Line==CliffLine.Single).Select(part=>part.Edge).ToHashSet();
            if(!sides.SetEquals(edits.SingleEdges))
                throw new InvalidDataException($"Surveyed side strokes and their saved roles disagree in {label}.");
            var hidden=edits.Stencils.Where(stroke=>!drawn.Contains((stroke.Part,Canonical(stroke.A,stroke.B,stroke.Line))))
                .Select(stroke=>stroke.Part).Distinct().ToArray();
            int repeatedSpans=visible.Select(s=>Canonical(s.A,s.B,s.Part.Line)).GroupBy(s=>s).Count(group=>group.Count()>1);
            int duplicates=Math.Max(repeatedSpans,RepeatedParts(edits.Stencils));
            if(edits.Surfaces!=null || edits.NativeGuides.Length!=edits.Edges.Length || edits.Authored().HasEdits ||
                edits.Fronts.Any(mark=>mark.CrestGuide==null && mark.ToeGuide==null ||
                    mark.CrestGuide.HasValue && mark.ToeGuide.HasValue && mark.Rise==null) ||
                edits.Stencils.Any(stroke=>stroke.A==stroke.B) ||
                edits.Stairs.Any(stair=>stair.AX==stair.BX && stair.AY==stair.BY) ||
                visible.Length==0 && (edits.Edges.Length!=0 || edits.Stairs.Length==0))
                throw new InvalidDataException($"Invalid surveyed contour in {label}.");
            Console.WriteLine($"{label}\t{edits.Fronts.Length}\t{edits.SingleEdges.Length}\t{expected.Count}\t{hidden.Length}\t{duplicates}");
            if(hidden.Length!=0 || duplicates!=0)invalid.Add(label);
            foreach(var part in hidden)
                Console.WriteLine($"hidden\t{label}\t{part.Edge.X}\t{part.Edge.Y}\t{part.Edge.AlongX}\t{part.Line}");
        }
        if(invalid.Count!=0)
            throw new InvalidDataException($"Surveyed strokes are hidden or repeated on {string.Join(", ",invalid)}.");
    }

    internal static void Draft(string folder,string asset,string? season=null)
    {
        var key=TerrainMapKey.From(asset,asset);
        string path=Path.Combine(folder,key.FileName);
        if(!File.Exists(path))throw new FileNotFoundException("The map draft does not exist.",path);
        var file=new ElevationFiles(folder);
        var draft=file.Read(key,"draft",asset,season);
        var survey=ElevationFiles.Seed(key,season);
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

    static int RepeatedParts(IEnumerable<GuideStencil> stencils)
    {
        var used=new HashSet<(int X,int Y,int EndX,int EndY,CliffLine Line)>();
        int repeated=0;
        foreach(var stroke in stencils)
        {
            int x=Math.Min(stroke.AX,stroke.BX);
            bool forward=stroke.AX==x && (stroke.AX!=stroke.BX || stroke.AY<=stroke.BY);
            int y=forward?stroke.AY:stroke.BY;
            int dx=Math.Abs(stroke.BX-stroke.AX),dy=forward?stroke.BY-stroke.AY:stroke.AY-stroke.BY;
            int a=dx,b=Math.Abs(dy);
            while(b!=0)(a,b)=(b,a%b);
            if(a==0)continue;
            int stepX=dx/a,stepY=dy/a;
            for(int i=0;i<a;i++)
            {
                int nextX=x+stepX,nextY=y+stepY;
                if(!used.Add((x,y,nextX,nextY,stroke.Line)))repeated++;
                (x,y)=(nextX,nextY);
            }
        }
        return repeated;
    }

    static TerrainGuideInk Ink(CliffLayout layout)=>new(layout,(edge,z)=>(
        new Vector2(edge.X*ElevationEdits.Cell,edge.Y*ElevationEdits.Cell-(z??0)),
        new Vector2(edge.Next.X*ElevationEdits.Cell,edge.Next.Y*ElevationEdits.Cell-(z??0))),_=>default);

    static (Vector2,Vector2,CliffLine) Canonical(Vector2 a,Vector2 b,CliffLine line)=>
        a.X<b.X || a.X==b.X && a.Y<b.Y?(a,b,line):(b,a,line);
}
