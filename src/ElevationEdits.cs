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
    public MapSurfaceEdits? Surfaces {get;init;}
    public CliffEdge[] SingleEdges {get;init;}=Array.Empty<CliffEdge>();
    internal float? GuideHeight(int edge)=>CliffGuideHeights is { } guides &&
        (uint)edge<guides.Length?guides[edge]:null;

    internal ElevationEdits WithCliffStroke(IEnumerable<CliffEdge> stroke,float height,
        IReadOnlyDictionary<CliffEdge,CliffFront>? observations=null,bool single=false,float zScale=1)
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
                if(mark.CrestDrawn || !guides.ContainsKey(target))guides[target]=height;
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
            // A second trace along the same painted crest revises that
            // course even when its height puts it on another plan row.
            if(mark.CrestDrawn && mark.CrestGuide is float newCrest)
            {
                foreach(var candidate in Fronts)
                {
                    if(candidate.Edge.X!=edge.X || candidate.CrestGuide is not float oldCrest)continue;
                    float delta=Math.Abs(newCrest-oldCrest);
                    if(delta>CliffContours.SnapRadius || delta>=best)continue;
                    best=delta;
                    edge=candidate.Edge;
                }
                return edge;
            }
            // A base can be added later, even if the native surface put
            // its rough stroke on a different plan row from the crest.
            if(mark.ToeGuide is not float newToe)return edge;
            foreach(var candidate in Fronts)
            {
                if(candidate.Edge.X!=edge.X || !candidate.Edge.AlongX ||
                    !candidate.CrestDrawn || candidate.ToeGuide is float oldToe &&
                    MathF.Abs(oldToe-newToe)>CliffContours.SnapRadius+2)continue;
                var pair=candidate.Add(mark);
                if(pair.Rise is not float rise || rise>192)continue;
                float row=candidate.TargetHeight is float z && candidate.CrestGuide is float crest
                    ?(crest+z/zScale)/Cell:candidate.Edge.Y;
                float distance=Math.Abs(row-mark.Edge.Y);
                if(distance*Cell>rise+16 || distance>=best)continue;
                best=distance;
                edge=candidate.Edge;
            }
            return edge;
        }
    }

    internal ElevationEdits RetargetCrests(IReadOnlySet<CliffEdge> selected,float height)=>this with {
        Fronts=Fronts.Select(front=>selected.Contains(front.Edge) && front.CrestDrawn
            ?front with {TargetHeight=height}:front).ToArray()
    };

    internal bool SameGeometry(ElevationEdits other)=>ReferenceEquals(this,other) ||
        Pins.AsSpan().SequenceEqual(other.Pins) && Edges.AsSpan().SequenceEqual(other.Edges) &&
        (CliffGuideHeights??Array.Empty<float?>()).AsSpan()
            .SequenceEqual(other.CliffGuideHeights??Array.Empty<float?>()) &&
        Fronts.AsSpan().SequenceEqual(other.Fronts) && SingleEdges.AsSpan().SequenceEqual(other.SingleEdges) &&
        (Surfaces==null?other.Surfaces==null:Surfaces.SameGeometry(other.Surfaces));

    internal ElevationEdits Nudge(IReadOnlySet<CliffEdge> selection,CliffLine line,int step,CliffLayout? layout=null)
    {
        var brush=layout?.Brush(selection,line,step);
        return this with {Fronts=Fronts.Select(front=>{
            int move=brush?.GetValueOrDefault(front.Edge)??(selection.Contains(front.Edge)?step:0);
            return move==0?front:front.Nudge(line,move);
        }).ToArray()};
    }

    internal ElevationEdits MoveSides(IReadOnlySet<CliffEdge> selection,int dx,int dy)
    {
        if(dx==0 && dy==0)return this;
        var moving=SingleEdges.Where(selection.Contains).ToHashSet();
        if(moving.Count==0)return this;
        var singles=SingleEdges.Where(e=>!moving.Contains(e)).ToHashSet();
        var guards=new HashSet<(int,int)>();
        var guides=new Dictionary<CliffEdge,float?>();
        for(int i=0;i<Edges.Length;i++)
        {
            var edge=Edges[i];
            if(moving.Contains(edge))continue;
            guides[edge]=GuideHeight(i);
            guards.Add((edge.X,edge.Y));guards.Add(edge.Next);
        }
        for(int i=0;i<Edges.Length;i++)
        {
            var edge=Edges[i];
            if(!moving.Contains(edge))continue;
            float? z=GuideHeight(i);
            Add(edge with {X=edge.X+dx,Y=edge.Y+dy},z);
            foreach(var endpoint in new[]{(edge.X,edge.Y),edge.Next})
            {
                if(!guards.Contains(endpoint))continue;
                foreach(var join in CliffEdge.Trace(endpoint,(endpoint.Item1+dx,endpoint.Item2+dy)))Add(join,z);
            }
        }
        return this with {Edges=guides.Keys.ToArray(),CliffGuideHeights=guides.Values.ToArray(),SingleEdges=singles.ToArray()};

        void Add(CliffEdge edge,float? height)
        {
            if(guides.TryAdd(edge,height))singles.Add(edge);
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
