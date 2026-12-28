using System.IO.Compression;
using System.Text.Json;

namespace StardewPBR;

// An asset identity is independent of the save, season and capture window.
// Instanced locations can share an asset while keeping separate model files.
internal readonly record struct TerrainMapKey(string Value)
{
    internal static TerrainMapKey From(string? asset,string location,string? instance=null)
    {
        var map=Normalize(string.IsNullOrWhiteSpace(asset)?"location/"+location:asset);
        if(!string.IsNullOrWhiteSpace(instance))map+="#"+Normalize(instance);
        return new(map);
    }

    static string Normalize(string value)=>value.Trim().Replace('\\','/').Trim('/').ToLowerInvariant();

    internal string FileName=>"map-"+Uri.EscapeDataString(Value)+".json";
}

internal sealed class ElevationFiles
{
    const int Version=1;
    sealed record MapFile(int Version,string Map,HeightPin[] Pins,CliffEdge[] Edges,
        float?[]? CliffGuideHeights=null,CliffFront[]? Fronts=null,CliffEdge[]? SingleEdges=null,MapSurfaceEdits? Surfaces=null,CliffEdge[]? NativeGuides=null,
        CliffEdge[]? CrestEdges=null,GuideStencil[]? Stencils=null,CliffEdge[]? ErasedJoins=null,StairGuide[]? Stairs=null);
    readonly record struct EdgeEdit(float? Guide,CliffFront? Front,bool Single,bool NativeGuide,bool Crest,GuideStencil[] Ink)
    {
        internal static bool Same(EdgeEdit? a,EdgeEdit? b)
        {
            if(!a.HasValue || !b.HasValue)return a.HasValue==b.HasValue;
            var x=a.Value;var y=b.Value;
            return x.Guide==y.Guide && x.Front==y.Front && x.Single==y.Single &&
                x.NativeGuide==y.NativeGuide && x.Crest==y.Crest && x.Ink.AsSpan().SequenceEqual(y.Ink);
        }
    }

    readonly string root;
    readonly bool farmReview;
    readonly string[] legacyRoots;
    static readonly JsonSerializerOptions Json=new(){WriteIndented=true};
    const string SeedResourcePrefix="StardewPBR.TerrainSeeds.";
    static readonly System.Reflection.Assembly Assembly=typeof(ElevationFiles).Assembly;
    static readonly HashSet<string> SeedResources=Assembly.GetManifestResourceNames()
        .Where(name=>name.StartsWith(SeedResourcePrefix,StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
    static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Resource,bool Restored),ElevationEdits>
        Seeds=new();

    // Seeds are editable starting points. A saved map, including an
    // intentionally empty file, wins over the version bundled in the mod.
    internal static ElevationEdits Seed(TerrainMapKey map,string? season=null)=>ReadSeed(map,season,false);

    internal static ElevationEdits RestoredForest(string season)=>ReadSeed(new("maps/forest"),season,true);

    static ElevationEdits ReadSeed(TerrainMapKey map,string? season,bool restored)
    {
        if(string.IsNullOrEmpty(map.Value))return ElevationEdits.Empty;
        string standard=SeedResourcePrefix+map.FileName+".gz";
        string? seasonal=season is "spring" or "summer" or "fall" or "winter"?
            SeedResourcePrefix+season+"-"+map.FileName+".gz":null;
        bool fitted=seasonal!=null && SeedResources.Contains(seasonal);
        string name=fitted?seasonal!:standard;
        if(!SeedResources.Contains(name))return ElevationEdits.Empty;
        return Seeds.GetOrAdd((name,restored),key=>
        {
            using var stream=Assembly.GetManifestResourceStream(key.Resource)!;
            using var expanded=new GZipStream(stream,CompressionMode.Decompress);
            var survey=Decode(JsonSerializer.Deserialize<MapFile>(expanded),map);
            return map.Value switch
            {
                "maps/backwoods"=>Normalize(BackwoodsLines.Connect(survey)),
                "maps/forest"=>Normalize(ForestLines.Connect(survey,key.Restored)),
                "maps/farm_mining"=>Normalize(Terrain.HilltopStairGuides(survey)),
                "maps/farm_combat"=>Normalize(WildernessPerimeter.Guides(survey)),
                "maps/farm_ranching"=>Normalize(MeadowlandCliffs.Guides(survey)),
                "maps/farm_island"=>Normalize(BeachFarmWalk.Guides(survey)),
                "maps/farm_fishing"=>Normalize(RiverlandRims.Guides(survey)),
                "maps/farm_foraging"=>Normalize(WoodlandCliffEnd.Guides(survey)),
                "maps/farm_fourcorners"=>Normalize(FourCornersWestTerrace.Guides(FourCornersCenter.Guides(survey))),
                "maps/island_w"=>Normalize(IslandTimber.Guides(survey)),
                "maps/island_s"=>Normalize(IslandSouthSteps.Guides(survey)),
                "maps/island_se"=>Normalize(IslandSoutheastCliffs.Guides(survey)),
                "maps/railroad"=>Normalize(RailApproach.WestGuides(survey)),
                "maps/island_secret"=>Normalize(SecretGrove.Guides(survey)),
                "maps/mountain"=>Normalize(MountainTrailSteps.Guides(Terrain.GorgeSpurGuides(survey))),
                "maps/town"=>Normalize(TownTerraces.Guides(survey)),
                "maps/busstop"=>Normalize(BusStopBluffs.Guides(survey)),
                "maps/island_n"=>Normalize(survey with {Stairs=survey.Stairs.Concat(new StairGuide[]{
                    new(true,288,672,320,672),new(false,288,736,320,736)
                }).ToArray()}),
                _=>survey
            };
        });
    }

    internal ElevationFiles(string root,IEnumerable<string>? legacyRoots=null,bool farmReview=false)
    {
        this.farmReview=farmReview;
        this.root=Path.GetFullPath(root);
        this.legacyRoots=legacyRoots?.ToArray()??Array.Empty<string>();
    }

    internal static string StorageDirectory(string? configured,string? notesFile,string dataPath)
    {
        string stable=Path.Combine(dataPath,"StardewPBR");
        if(!string.IsNullOrWhiteSpace(configured))
            return Path.GetFullPath(Path.IsPathFullyQualified(configured)?configured:Path.Combine(stable,configured));
        if(!string.IsNullOrWhiteSpace(notesFile) && Path.IsPathFullyQualified(notesFile))
            return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(notesFile))!,"terrain-edits");
        return Path.Combine(stable,"terrain-edits");
    }

    internal static IEnumerable<string> LegacyInstallations(string modDirectory)
    {
        var install=new DirectoryInfo(modDirectory);
        yield return Path.Combine(install.FullName,"terrain-edits");
        if(install.Parent is not {Name:"Mods",Parent:{ } build} ||
            build.Parent is not {Name:"builds",Parent:{Name:"StardewPBRLauncher"}} ||
            !IsRevision(build.Name))yield break;

        foreach(var sibling in build.Parent.EnumerateDirectories())
        {
            if(sibling.FullName==build.FullName || !IsRevision(sibling.Name))continue;
            yield return Path.Combine(sibling.FullName,"Mods",install.Name,"terrain-edits");
        }

        static bool IsRevision(string name)=>name.Length==40 && name.All(Uri.IsHexDigit);
    }

    ElevationEdits Initial(TerrainMapKey map,string? season)=>
        farmReview && map.Value=="maps/farm"?Normalize(StandardFarmLines.Initial.Value):Seed(map,season);

    internal ElevationEdits Read(TerrainMapKey map,string save,string location,string? season=null)
    {
        string path=Path.Combine(root,map.FileName);
        if(ReadMap(path,map) is { } current)return current;
        if(ReadLegacy(save,location) is not { } legacy)return Initial(map,season);

        // Import only the active save's legacy map, and only if the shared
        // model has no file yet. An empty shared file also counts as authored.
        FileStream lease;
        try {lease=AcquireWriteLock();}
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){return legacy;}
        using(lease)
        {
            if(ReadMap(path,map) is { } imported)return imported;
            try {WriteMap(path,map,legacy);}
            catch(Exception error) when(error is IOException or UnauthorizedAccessException)
            {
                // A read-only checkout can still render its existing legacy data.
                return legacy;
            }
        }
        return legacy;
    }

    // Replay the user's stroke against the current file. Distinct changes
    // can be saved in either order. Conflicting pins require a fresh read.
    internal ElevationEdits Update(TerrainMapKey map,string save,string location,ElevationEdits before,
        ElevationEdits after,string? season=null)
    {
        string path=Path.Combine(root,map.FileName);
        using var lease=AcquireWriteLock();
        var latest=ReadMap(path,map)??ReadLegacy(save,location)??Initial(map,season);
        var merged=Merge(latest,Normalize(before),Normalize(after));
        WriteMap(path,map,merged);
        return merged;
    }

    FileStream AcquireWriteLock()
    {
        Directory.CreateDirectory(root);
        return new FileStream(Path.Combine(root,".terrain-model.lock"),FileMode.OpenOrCreate,
            FileAccess.ReadWrite,FileShare.None);
    }

    ElevationEdits? ReadMap(string path,TerrainMapKey map)
    {
        string? json=TryRead(path);
        if(json==null)return null;
        var data=JsonSerializer.Deserialize<MapFile>(json);
        var saved=Decode(data,map);
        // The bundled surface-only file predates editable contours.
        // A deliberately erased drawing has a saved Fronts array.
        if(farmReview && map.Value=="maps/farm" && !saved.HasEdits &&
           data is {Surfaces:not null,Fronts:null,ErasedJoins:null})
            return Initial(map,null) with {Surfaces=saved.Surfaces};
        return saved;
    }

    static ElevationEdits Decode(MapFile? data,TerrainMapKey map)
    {
        if(data==null || data.Version!=Version || !string.Equals(data.Map,map.Value,StringComparison.Ordinal))
            throw new InvalidDataException("The terrain model has an unsupported version or belongs to another map.");
        return Normalize(new ElevationEdits(data.Pins,data.Edges){
            CliffGuideHeights=data.CliffGuideHeights,Fronts=data.Fronts??Array.Empty<CliffFront>(),
            SingleEdges=data.SingleEdges??Array.Empty<CliffEdge>(),Surfaces=data.Surfaces,
            NativeGuides=data.NativeGuides??Array.Empty<CliffEdge>(),CrestEdges=data.CrestEdges??Array.Empty<CliffEdge>(),
            Stairs=data.Stairs??Array.Empty<StairGuide>(),
            Stencils=data.Stencils??Array.Empty<GuideStencil>(),ErasedJoins=data.ErasedJoins??Array.Empty<CliffEdge>()});
    }

    ElevationEdits? ReadLegacy(string save,string location)
    {
        string name=Uri.EscapeDataString(location)+".json";
        var newest=legacyRoots.Select(folder=>new FileInfo(Path.Combine(folder,Uri.EscapeDataString(save),name)))
            .Where(file=>file.Exists).OrderByDescending(file=>file.LastWriteTimeUtc);
        foreach(var file in newest)
        {
            string? json=TryRead(file.FullName);
            if(json==null)continue;
            var edits=JsonSerializer.Deserialize<ElevationEdits>(json)
                ??throw new InvalidDataException("The legacy terrain file contains no edits.");
            return Normalize(edits);
        }
        return null;
    }

    static string? TryRead(string path)
    {
        try
        {
            // An already open reader can finish the old snapshot while a
            // writer replaces the path with the complete next revision.
            using var reader=new StreamReader(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete));
            return reader.ReadToEnd();
        }
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }

    static void WriteMap(string path,TerrainMapKey map,ElevationEdits edits)
    {
        var data=new MapFile(Version,map.Value,edits.Pins,edits.Edges,
            edits.CliffGuideHeights,edits.Fronts,edits.SingleEdges,edits.Surfaces,
            edits.NativeGuides.Length==0?null:edits.NativeGuides,edits.CrestEdges.Length==0?null:edits.CrestEdges,
            edits.Stencils.Length==0?null:edits.Stencils,edits.ErasedJoins.Length==0?null:edits.ErasedJoins,
            edits.Stairs.Length==0?null:edits.Stairs);
        string temporary=Path.Combine(Path.GetDirectoryName(path)!,".terrain-model-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            File.WriteAllText(temporary,JsonSerializer.Serialize(data,Json)+"\n");
            File.Move(temporary,path,true);
        }
        finally {if(File.Exists(temporary))File.Delete(temporary);}
    }

    static ElevationEdits Normalize(ElevationEdits edits)
    {
        static bool Coordinate(int n)=>n>int.MinValue/16 && n<int.MaxValue/16;

        if(edits.Pins==null || edits.Edges==null || edits.Surfaces is {Valid:false} ||
           edits.Pins.Any(pin=>!Coordinate(pin.X) || !Coordinate(pin.Y) || !float.IsFinite(pin.Height) ||
               pin.Height<ElevationEdits.Lowest || pin.Height>ElevationEdits.Highest) ||
           edits.Edges.Concat(edits.ErasedJoins).Any(edge=>!Coordinate(edge.X) || !Coordinate(edge.Y)) ||
           edits.Stairs.Any(s=>!Coordinate(s.AX) || !Coordinate(s.AY) || !Coordinate(s.BX) ||
               !Coordinate(s.BY) || s.A==s.B) ||
           edits.Stencils.Any(piece=>!Coordinate(piece.AX) || !Coordinate(piece.AY) ||
               !Coordinate(piece.BX) || !Coordinate(piece.BY) || Math.Abs((long)piece.AX-piece.BX)>256 ||
               Math.Abs((long)piece.AY-piece.BY)>256 || piece.Line is <CliffLine.Crest or >CliffLine.Single) ||
           edits.CliffGuideHeights?.Any(value=>value is float z && !float.IsFinite(z))==true ||
           edits.Fronts?.Any(front=>!front.Edge.AlongX ||
               front.CrestNudge is < -CliffFront.MaxNudge or > CliffFront.MaxNudge ||
               front.ToeNudge is < -CliffFront.MaxNudge or > CliffFront.MaxNudge || front.Crest is float a && !float.IsFinite(a) ||
               front.Toe is float b && !float.IsFinite(b) ||
               front.TargetHeight is float z && (!float.IsFinite(z) || z<ElevationEdits.Lowest ||
                   z>ElevationEdits.Highest || !front.CrestGuide.HasValue))==true)
            throw new InvalidDataException("The terrain model contains invalid pins or cliff edges.");

        var pins=edits.Pins.GroupBy(pin=>(pin.X,pin.Y)).Select(group=>group.Last())
            .OrderBy(pin=>pin.Y).ThenBy(pin=>pin.X).ToArray();
        return WithEdges(pins,ReadEdges(edits)) with {
            Stairs=edits.Stairs.Select(s=>s.Latch(edits.Stencils)).Distinct().ToArray(),
            Surfaces=edits.Surfaces,ErasedJoins=OrderedJoins(edits.ErasedJoins.Except(edits.Edges))};
    }

    static Dictionary<CliffEdge,EdgeEdit> ReadEdges(ElevationEdits edits)
    {
        var fronts=(edits.Fronts??Array.Empty<CliffFront>()).GroupBy(front=>front.Edge)
            .ToDictionary(group=>group.Key,group=>group.Last());
        var single=(edits.SingleEdges??Array.Empty<CliffEdge>()).ToHashSet();
        var native=edits.NativeGuides.ToHashSet();
        var crests=edits.CrestEdges.ToHashSet();
        var strokes=edits.Stencils.ToLookup(piece=>piece.Edge);
        var edges=new Dictionary<CliffEdge,EdgeEdit>();
        for(int i=0;i<edits.Edges.Length;i++)
        {
            var edge=edits.Edges[i];
            CliffFront? front=fronts.TryGetValue(edge,out var value)?value:null;
            var ink=strokes[edge];
            // Older saves kept a traced crest under the side role after
            // pairing it with a base. Recover it unless newer crest ink exists.
            var savedInk=front is not { } mark?ink.ToArray():ink.Where(piece=>piece.Line!=CliffLine.Single)
                .Concat(mark.CrestDrawn && !ink.Any(piece=>piece.Line==CliffLine.Crest)
                    ?ink.Where(piece=>piece.Line==CliffLine.Single).Select(piece=>piece with {Line=CliffLine.Crest})
                    :Array.Empty<GuideStencil>()).ToArray();
            edges[edge]=new(edits.GuideHeight(i),front,front==null && single.Contains(edge),native.Contains(edge),
                front==null && single.Contains(edge) && crests.Contains(edge),savedInk);
        }
        return edges;
    }

    static CliffEdge[] OrderedJoins(IEnumerable<CliffEdge> joins)=>
        joins.OrderBy(edge=>edge.Y).ThenBy(edge=>edge.X).ThenBy(edge=>edge.AlongX).ToArray();

    static ElevationEdits WithEdges(HeightPin[] pins,Dictionary<CliffEdge,EdgeEdit> edits)
    {
        var ordered=edits.OrderBy(pair=>pair.Key.Y).ThenBy(pair=>pair.Key.X).ThenBy(pair=>pair.Key.AlongX).ToArray();
        var guides=ordered.Select(pair=>pair.Value.Guide).ToArray();
        return new ElevationEdits(pins,ordered.Select(pair=>pair.Key).ToArray()){
            CliffGuideHeights=guides.Any(guide=>guide.HasValue)?guides:null,
            Fronts=ordered.Where(pair=>pair.Value.Front.HasValue).Select(pair=>pair.Value.Front!.Value).ToArray(),
            SingleEdges=ordered.Where(pair=>pair.Value.Single).Select(pair=>pair.Key).ToArray(),
            NativeGuides=ordered.Where(pair=>pair.Value.NativeGuide).Select(pair=>pair.Key).ToArray(),
            CrestEdges=ordered.Where(pair=>pair.Value.Crest).Select(pair=>pair.Key).ToArray(),
            Stencils=ordered.SelectMany(pair=>pair.Value.Ink).ToArray()
        };
    }

    static ElevationEdits Merge(ElevationEdits latest,ElevationEdits before,ElevationEdits after)
    {
        var originalPins=before.Pins.ToDictionary(pin=>(pin.X,pin.Y),pin=>(float?)pin.Height);
        var desiredPins=after.Pins.ToDictionary(pin=>(pin.X,pin.Y),pin=>(float?)pin.Height);
        var currentPins=latest.Pins.ToDictionary(pin=>(pin.X,pin.Y),pin=>(float?)pin.Height);
        foreach(var coordinate in originalPins.Keys.Union(desiredPins.Keys))
        {
            float? old=originalPins.GetValueOrDefault(coordinate),next=desiredPins.GetValueOrDefault(coordinate);
            if(old==next)continue;
            float? current=currentPins.GetValueOrDefault(coordinate);
            if(current!=old && current!=next)
                throw new InvalidOperationException("A height pin changed on disk. Reopen the terrain editor to reload it.");
            if(next.HasValue)currentPins[coordinate]=next;
            else currentPins.Remove(coordinate);
        }

        var originalEdges=ReadEdges(before);
        var desiredEdges=ReadEdges(after);
        var edges=ReadEdges(latest);
        foreach(var edge in originalEdges.Keys.Union(desiredEdges.Keys))
        {
            EdgeEdit? old=originalEdges.TryGetValue(edge,out var was)?was:null,
                next=desiredEdges.TryGetValue(edge,out var wanted)?wanted:null;
            if(EdgeEdit.Same(old,next))continue;
            EdgeEdit? current=edges.TryGetValue(edge,out var now)?now:null;
            if(!EdgeEdit.Same(current,old) && !EdgeEdit.Same(current,next))
                throw new InvalidOperationException("A cliff guide changed on disk. Reopen the terrain editor to reload it.");
            if(next is EdgeEdit edit)edges[edge]=edit;
            else edges.Remove(edge);
        }
        var pins=currentPins.Select(pair=>new HeightPin(pair.Key.X,pair.Key.Y,pair.Value!.Value))
            .OrderBy(pin=>pin.Y).ThenBy(pin=>pin.X).ToArray();
        var erased=latest.ErasedJoins.ToHashSet();
        erased.UnionWith(after.ErasedJoins.Except(before.ErasedJoins));
        erased.ExceptWith(before.ErasedJoins.Except(after.ErasedJoins));
        erased.ExceptWith(edges.Keys);
        var stairs=latest.Stairs.Except(before.Stairs.Except(after.Stairs)).Union(after.Stairs.Except(before.Stairs));
        return WithEdges(pins,edges) with {
            Surfaces=latest.Surfaces,Stairs=stairs.ToArray(),ErasedJoins=OrderedJoins(erased)};
    }
}
