using System.Text.Json;

namespace StardewPBR;

internal readonly record struct HeightPin(int X,int Y,float Height);
internal readonly record struct CliffEdge(int X,int Y,bool AlongX)
{
    internal (int X,int Y) Next=>(X+(AlongX?1:0),Y+(AlongX?0:1));
    internal (int X,int Y) Across=>(X-(AlongX?0:1),Y-(AlongX?1:0));

    // Project the whole gesture onto the plane picked on press. The small
    // dead band prevents adjacent rows alternating near a grid boundary.
    internal static (int X,int Y) StrokeVertex(float artX,float artY,float guideHeight,(int X,int Y)? previous)
    {
        static int Snap(float value,int? prior)
        {
            float cell=value/ElevationEdits.Cell;
            return prior is int row && MathF.Abs(cell-row)<.75f?row:(int)MathF.Round(cell);
        }
        return (Snap(artX,previous?.X),Snap(artY+guideHeight,previous?.Y));
    }

    // Snap a freehand stroke to connected quarter-tile boundaries. Repeated
    // points and reversed strokes produce the same undirected edges.
    internal static IEnumerable<CliffEdge> Trace((int X,int Y) start,(int X,int Y) end)
    {
        if(start.X>end.X || start.X==end.X && start.Y>end.Y)(start,end)=(end,start);
        int dx=Math.Abs(end.X-start.X),dy=Math.Abs(end.Y-start.Y);
        int sx=Math.Sign(end.X-start.X),sy=Math.Sign(end.Y-start.Y);
        int x=start.X,y=start.Y,ix=0,iy=0;
        while(ix<dx || iy<dy)
        {
            if(iy==dy || ix<dx && (2*ix+1)*dy<=(2*iy+1)*dx)
            {
                yield return new(Math.Min(x,x+sx),y,true);
                x+=sx;
                ix++;
            }
            else
            {
                yield return new(x,Math.Min(y,y+sy),false);
                y+=sy;
                iy++;
            }
        }
    }
}

internal sealed record ElevationEdits(HeightPin[] Pins,CliffEdge[] Edges)
{
    internal const int Cell=4;
    internal const float Lowest=-24,Highest=144;
    internal static readonly ElevationEdits Empty=new(Array.Empty<HeightPin>(),Array.Empty<CliffEdge>());
    internal bool HasEdits=>Pins.Length!=0 || Edges.Length!=0;

    // The optional guide is only for the game-angle drawing. Edges remain
    // plan coordinates and the terrain still fits their height from the art.
    public float?[]? CliffGuideHeights {get;init;}
    public CliffFront[] Fronts {get;init;}=Array.Empty<CliffFront>();
    public CliffEdge[] SingleEdges {get;init;}=Array.Empty<CliffEdge>();
    internal float? GuideHeight(int edge)=>CliffGuideHeights is { } guides &&
        (uint)edge<guides.Length?guides[edge]:null;

    internal ElevationEdits WithCliffStroke(IEnumerable<CliffEdge> stroke,float height,
        IReadOnlyDictionary<CliffEdge,CliffFront>? observations=null,bool single=false)
    {
        var guides=new Dictionary<CliffEdge,float?>();
        for(int i=0;i<Edges.Length;i++)guides[Edges[i]]=GuideHeight(i);
        var fronts=new Dictionary<CliffEdge,CliffFront>();
        foreach(var front in Fronts)fronts[front.Edge]=front;
        var singles=SingleEdges.ToHashSet();
        bool newFront=false;
        foreach(var edge in stroke)
        {
            if(observations?.TryGetValue(edge,out var mark)==true)
            {
                var target=Pair(mark);
                if(target==edge)newFront|=!fronts.ContainsKey(edge);
                guides[target]=height;
                singles.Remove(target);
                fronts[target]=fronts.TryGetValue(target,out var existing)
                    ?existing.Add(mark):mark with {Edge=target};
            }
            else if(single)
            {
                guides[edge]=height;
                if(!fronts.ContainsKey(edge))singles.Add(edge);
            }
        }
        if(observations==null || newFront)
            foreach(var edge in stroke)
                if(observations?.ContainsKey(edge)!=true && !guides.ContainsKey(edge))guides.Add(edge,height);
        return this with {Edges=guides.Keys.ToArray(),CliffGuideHeights=guides.Values.ToArray(),
            Fronts=fronts.Values.ToArray(),SingleEdges=singles.ToArray()};

        CliffEdge Pair(CliffFront mark)
        {
            if(fronts.ContainsKey(mark.Edge))return mark.Edge;
            float best=float.PositiveInfinity;
            var edge=mark.Edge;
            foreach(var candidate in Fronts)
            {
                if(candidate.Edge.X!=mark.Edge.X || !candidate.Edge.AlongX ||
                    mark.CrestDrawn && !candidate.ToeDrawn || mark.ToeDrawn && !candidate.CrestDrawn)continue;
                var pair=candidate.Add(mark);
                if(pair.Rise is not float rise || rise>192)continue;
                float distance=Math.Abs(candidate.Edge.Y-mark.Edge.Y);
                float common=mark.CrestDrawn && mark.Toe is float toe && candidate.Toe is float oldToe
                    ?Math.Abs(toe-oldToe):mark.ToeDrawn && mark.Crest is float crest && candidate.Crest is float oldCrest
                    ?Math.Abs(crest-oldCrest):float.PositiveInfinity;
                // Matching painted contours can pair even when the stock
                // fit put the two input strokes on different plan rows.
                float score=common<=CliffContours.SnapRadius*2?common*.15f:distance+4;
                bool manualPair=!float.IsFinite(common) && distance*Cell<=rise+16;
                if(distance>6 && common>CliffContours.SnapRadius*2 && !manualPair || score>=best)continue;
                best=score;
                edge=candidate.Edge;
            }
            return edge;
        }
    }

    internal ElevationEdits Erase(Func<int,int,bool> hit)
    {
        var pins=Pins.Where(p=>!hit(p.X,p.Y)).ToArray();
        var keep=Enumerable.Range(0,Edges.Length).Where(i=>{
            var edge=Edges[i];var next=edge.Next;
            return !hit(edge.X,edge.Y) && !hit(next.X,next.Y);
        }).ToArray();
        var remaining=keep.Select(i=>Edges[i]).ToArray();
        var set=remaining.ToHashSet();
        return this with {Pins=pins,Edges=remaining,
            CliffGuideHeights=CliffGuideHeights==null?null:keep.Select(GuideHeight).ToArray(),
            Fronts=Fronts.Where(mark=>set.Contains(mark.Edge)).ToArray(),
            SingleEdges=SingleEdges.Where(set.Contains).ToArray()};
    }
}

internal sealed class ElevationFiles
{
    readonly string root;
    internal ElevationFiles(string root)=>this.root=root;
    static readonly JsonSerializerOptions Json=new(){WriteIndented=true};

    string PathFor(string save,string location)=>Path.Combine(root,Uri.EscapeDataString(save),
        Uri.EscapeDataString(location)+".json");

    internal ElevationEdits Read(string save,string location)
    {
        var path=PathFor(save,location);
        if(!File.Exists(path))return ElevationEdits.Empty;
        var data=JsonSerializer.Deserialize<ElevationEdits>(File.ReadAllText(path));
        if(data?.Pins==null || data.Edges==null ||
            data.Pins.Any(p=>!float.IsFinite(p.Height) || p.Height<ElevationEdits.Lowest || p.Height>ElevationEdits.Highest))
            throw new InvalidDataException("An elevation edit file contains an invalid height or is missing its pins or edges.");
        return data;
    }

    internal void Write(string save,string location,ElevationEdits edits)
    {
        var path=PathFor(save,location);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temporary,JsonSerializer.Serialize(edits,Json));
            File.Move(temporary,path,true);
        }
        finally {if(File.Exists(temporary))File.Delete(temporary);}
    }
}
