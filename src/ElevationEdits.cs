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
            // A crest never searches for an existing base. A user can
            // explicitly add the base later, even if stock depth put it
            // on a slightly different plan row from the crest.
            if(!mark.ToeDrawn)return edge;
            foreach(var candidate in Fronts)
            {
                if(candidate.Edge.X!=edge.X || !candidate.Edge.AlongX ||
                    !candidate.CrestDrawn || candidate.ToeDrawn)continue;
                var pair=candidate.Add(mark);
                if(pair.Rise is not float rise || rise>192)continue;
                float distance=Math.Abs(candidate.Edge.Y-mark.Edge.Y);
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

    // Keep saved guides in source coordinates. An explicit height moves
    // the physical wall so its crest still falls on the same artwork.
    internal ElevationEdits ProjectCrests(float zScale)
    {
        if(!Fronts.Any(front=>front.TargetHeight.HasValue))return this;
        var projected=Fronts.Select(front=>front.TargetHeight is float height && front.CrestGuide is float row
            ?front with {Edge=front.Edge with {Y=(int)MathF.Round((row+height/zScale)/Cell)}}:front).ToArray();
        var edges=Edges.ToHashSet();
        foreach(var front in Fronts)
            if(front.TargetHeight.HasValue)edges.Remove(front.Edge);

        // A diagonal stroke also contains the short side cuts joining its
        // front segments. Move those joins with the front, leaving explicit
        // side/back guides in their original positions.
        var singles=SingleEdges.ToHashSet();
        var byColumn=Fronts.Select((front,i)=>(front,i)).ToLookup(entry=>entry.front.Edge.X);
        for(int i=0;i<Fronts.Length;i++)
        {
            var left=Fronts[i];
            if(left.CrestGuide is not float a)continue;
            int chosen=-1;
            float nearest=Cell*2;
            foreach(var (right,j) in byColumn[left.Edge.X+1])
            {
                if(right.CrestGuide is not float b || Math.Abs(right.Edge.Y-left.Edge.Y)>2)continue;
                float difference=Math.Abs(a-b);
                if(difference>=nearest)continue;
                nearest=difference;
                chosen=j;
            }
            if(chosen<0 || !(left.TargetHeight.HasValue || Fronts[chosen].TargetHeight.HasValue))continue;
            ChangeJoin(left.Edge,Fronts[chosen].Edge,adding:false);
            ChangeJoin(projected[i].Edge,projected[chosen].Edge,adding:true);
        }
        foreach(var front in projected)edges.Add(front.Edge);
        return this with {Edges=edges.OrderBy(e=>e.Y).ThenBy(e=>e.X).ThenBy(e=>e.AlongX).ToArray(),
            Fronts=projected,CliffGuideHeights=null};

        void ChangeJoin(CliffEdge left,CliffEdge right,bool adding)
        {
            // If adjoining traces were assigned different heights, leave
            // the join open so one shelf can't pull on the other.
            if(adding && Math.Abs(left.Y-right.Y)>2)return;
            for(int y=Math.Min(left.Y,right.Y);y<Math.Max(left.Y,right.Y);y++)
            {
                var edge=new CliffEdge(right.X,y,false);
                if(adding)edges.Add(edge);
                else if(!singles.Contains(edge))edges.Remove(edge);
            }
        }
    }

    internal bool SameGeometry(ElevationEdits other)=>ReferenceEquals(this,other) ||
        Pins.AsSpan().SequenceEqual(other.Pins) && Edges.AsSpan().SequenceEqual(other.Edges) &&
        Fronts.AsSpan().SequenceEqual(other.Fronts) && SingleEdges.AsSpan().SequenceEqual(other.SingleEdges) &&
        (Surfaces==null?other.Surfaces==null:Surfaces.SameGeometry(other.Surfaces));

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
