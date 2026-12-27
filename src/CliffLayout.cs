using Vertex=System.ValueTuple<int,int>;

namespace StardewPBR;

// Fit the plan to the paired art guides. Keep the original strokes for
// saving and undo, since their screen rows are the authored measurements.
internal sealed class CliffLayout
{
    internal readonly record struct Side(CliffEdge Front,bool RaisedPositive,bool LevelGround=false);
    readonly record struct Anchor(Vertex Point,CliffFront Front,bool LeftEnd);
    internal ElevationEdits Edits {get;}
    internal ElevationEdits SourceEdits {get;}
    internal ElevationEdits Geometry {get;}
    internal IReadOnlySet<CliffEdge> Pending {get;}
    internal IReadOnlySet<CliffEdge> OpenMeasuredFaces {get;}
    internal IReadOnlySet<(int X,int Y)> OpenEnds {get;}
    internal IReadOnlyDictionary<CliffEdge,Side> Returns {get;}
    readonly Dictionary<(CliffEdge Edge,bool End),CliffFront> neighbors;
    readonly Dictionary<CliffEdge,CliffEdge> source;
    readonly Dictionary<CliffEdge,List<CliffEdge>> coincident;
    readonly HashSet<CliffEdge> aliases;
    readonly ILookup<TerrainGuidePart,GuideStencil> stencils;
    internal CliffEdge Source(CliffEdge edge)=>source.GetValueOrDefault(edge,edge);
    internal IReadOnlyList<CliffEdge> Coincident(CliffEdge edge)=>
        coincident.TryGetValue(edge,out var aliases)?aliases:Array.Empty<CliffEdge>();
    internal bool IsAlias(CliffEdge edge)=>aliases.Contains(edge);

    internal float? FrontRow(CliffFront front,CliffLine line,float u)
    {
        float? Row(CliffFront mark)=>line==CliffLine.Crest?mark.CrestGuide:mark.ToeGuide;
        if(Row(front) is not float row)return null;
        if(StencilRow(front,line,u) is float traced)return traced;
        bool end=u>.5f;
        return NextGuide(front.Edge,end) is CliffFront adjacent && Row(adjacent) is float other
            ?row+(other-row)*Math.Abs(u-.5f):row;
    }

    internal float? StencilRow(CliffFront front,CliffLine line,float u)
    {
        float x=(front.Edge.X+u)*Cell;
        return ExactRow(stencils[new(Source(front.Edge),line)],x);
    }

    internal static float? ExactRow(IEnumerable<GuideStencil> pieces,float x)
    {
        // One contour owner can retain several independent pieces after
        // a redraw. A remote piece shouldn't set this column's height.
        float distance=2.001f;
        float? traced=null;
        foreach(var piece in pieces)
        {
            int span=piece.BX-piece.AX;
            if(span==0)continue;
            float t=Math.Clamp((x-piece.AX)/span,0,1);
            float d=Math.Abs(piece.AX+span*t-x);
            if(d>=distance)continue;
            distance=d;
            traced=piece.AY+(piece.BY-piece.AY)*t;
        }
        return traced;
    }
    internal CliffFront? NextGuide(CliffEdge edge,bool end)=>
        neighbors.TryGetValue((edge,end),out var front)?front:null;
    const int Cell=ElevationEdits.Cell;

    CliffLayout(ElevationEdits edits,Dictionary<CliffEdge,Side> returns,
        Dictionary<(CliffEdge,bool),CliffFront> neighbors,Dictionary<CliffEdge,CliffEdge> source,
        Dictionary<CliffEdge,List<CliffEdge>> coincident,bool requireClosed,ElevationEdits raw)
    {
        Edits=edits;
        SourceEdits=raw;
        aliases=coincident.Values.SelectMany(edges=>edges).ToHashSet();
        Returns=returns;
        // A base left after erasing its crest is reference ink only.
        // Keeping it in the cut graph can invent a new patch of ground.
        var basesOnly=edits.Fronts.Where(front=>!front.CrestDrawn).Select(front=>front.Edge).ToHashSet();
        var cuts=edits.Edges.Where(edge=>!basesOnly.Contains(edge));
        var closed=requireClosed?CliffTracing.ClosedOutlines(cuts):cuts.ToHashSet();
        // A paired lip and toe gives the wall a measured height even
        // when its rear outline is outside the edited area. Single
        // unfinished guides still need the rest of their outline.
        OpenMeasuredFaces=edits.Fronts.Where(front=>front.Rise.HasValue && !closed.Contains(front.Edge))
            .Select(front=>front.Edge).ToHashSet();
        closed.UnionWith(OpenMeasuredFaces);
        foreach(var (edge,side) in returns)
            if(OpenMeasuredFaces.Contains(side.Front))closed.Add(edge);
        Pending=edits.Edges.Where(e=>!closed.Contains(e)).ToHashSet();
        var degree=new Dictionary<(int,int),int>();
        foreach(var edge in edits.Edges)
        foreach(var point in new[]{(edge.X,edge.Y),edge.Next})
            degree[point]=degree.GetValueOrDefault(point)+1;
        OpenEnds=degree.Where(p=>p.Value==1).Select(p=>p.Key).ToHashSet();
        if(Pending.Count==0)Geometry=edits;
        else
        {
            var keep=Enumerable.Range(0,edits.Edges.Length).Where(i=>closed.Contains(edits.Edges[i])).ToArray();
            Geometry=edits with {Edges=keep.Select(i=>edits.Edges[i]).ToArray(),
                CliffGuideHeights=keep.Select(edits.GuideHeight).ToArray(),
                Fronts=edits.Fronts.Where(f=>closed.Contains(f.Edge)).ToArray(),
                SingleEdges=edits.SingleEdges.Where(closed.Contains).ToArray(),
                CrestEdges=edits.CrestEdges.Where(closed.Contains).ToArray()};
        }
        this.neighbors=neighbors;
        this.source=source;
        this.coincident=coincident;
        stencils=edits.Stencils.ToLookup(piece=>piece.Part);
    }

    internal static CliffLayout Fit(ElevationEdits raw,float zScale=1,IReadOnlyDictionary<CliffEdge,float>? toePlanes=null)
    {
        var returns=new Dictionary<CliffEdge,Side>();
        var neighbors=new Dictionary<(CliffEdge,bool),CliffFront>();
        var source=new Dictionary<CliffEdge,CliffEdge>();
        var coincident=new Dictionary<CliffEdge,List<CliffEdge>>();
        bool requireClosed=raw.Fronts.Length!=0 || raw.SingleEdges.Length!=0;
        var crests=raw.CrestEdges.ToHashSet();
        if(raw.Fronts.Length==0)
        {
            if(raw.Edges.Length<4)return new(raw,returns,neighbors,source,coincident,requireClosed,raw);
            var keep=raw.Edges.ToHashSet();
            var sides=raw.SingleEdges.ToHashSet();
            CliffTracing.Trim(keep,e=>crests.Contains(e)?3:sides.Contains(e)?1:0);
            // A sampled silhouette can cross several quarter-cell edges
            // within one art pixel. Keep its editable path even if the
            // plan graph simplifies a corner. Native guides leave the
            // underlying surface untouched until edited.
            keep.UnionWith(raw.NativeGuides);
            var indices=Enumerable.Range(0,raw.Edges.Length).Where(i=>keep.Contains(raw.Edges[i])).ToArray();
            if(indices.Length==raw.Edges.Length)return new(raw,returns,neighbors,source,coincident,requireClosed,raw);
            return new(raw with {Edges=indices.Select(i=>raw.Edges[i]).ToArray(),
                CliffGuideHeights=indices.Select(raw.GuideHeight).ToArray(),
                SingleEdges=raw.SingleEdges.Where(keep.Contains).ToArray(),
                CrestEdges=raw.CrestEdges.Where(keep.Contains).ToArray()},returns,neighbors,source,coincident,requireClosed,raw);
        }

        var guides=new Dictionary<CliffEdge,float?>();
        for(int i=0;i<raw.Edges.Length;i++)guides[raw.Edges[i]]=raw.GuideHeight(i);
        var single=raw.SingleEdges.ToHashSet();
        var native=raw.NativeGuides.ToHashSet();
        var sourceInk=raw.Stencils.ToLookup(piece=>piece.Part);
        var courses=new List<CliffFront>();
        foreach(var column in raw.Fronts.Select(Measure).GroupBy(f=>f.Edge.X))
        {
            var keep=new List<CliffFront>();
            foreach(var mark in column.OrderBy(f=>native.Contains(f.Edge))
                .ThenByDescending(f=>f.CrestDrawn && f.ToeDrawn))
            {
                int same=keep.FindIndex(other=>SameContour(mark,other));
                if(same<0){keep.Add(mark);continue;}
                var edge=keep[same].Edge;
                if(!coincident.TryGetValue(edge,out var group))coincident[edge]=group=new();
                group.Add(mark.Edge);
                guides.Remove(mark.Edge);
            }
            courses.AddRange(keep);
        }
        var drawnEdges=guides.Keys.ToHashSet();
        var input=courses.ToDictionary(f=>f.Edge);
        var columns=courses.ToLookup(f=>f.Edge.X);
        var fitted=new Dictionary<CliffEdge,CliffFront>();
        var anchors=new Dictionary<Vertex,Anchor>();
        var seen=new HashSet<CliffEdge>();
        foreach(var head in courses.OrderBy(f=>f.Edge.X).ThenBy(f=>f.Edge.Y))
        {
            if(!seen.Add(head.Edge))continue;
            var run=new List<CliffFront>{head};
            while(Neighbor(run[^1],1) is CliffFront next && Neighbor(next,-1)==run[^1] && seen.Add(next.Edge))
                run.Add(next);

            var proposed=FitRun(run,zScale,toePlanes);
            var original=run.Select(f=>f.Edge).ToHashSet();
            if(proposed.Any(f=>fitted.ContainsKey(f.Edge) || input.ContainsKey(f.Edge) && !original.Contains(f.Edge)))
                proposed=run.ToArray();

            for(int i=1;i<run.Count;i++)
                foreach(var old in CliffEdge.Trace(run[i-1].Edge.Next,Start(run[i].Edge)))
                    if(!single.Contains(old))guides.Remove(old);
            for(int i=0;i<run.Count;i++)guides.Remove(run[i].Edge);
            for(int i=0;i<proposed.Length;i++)
            {
                var front=proposed[i];
                fitted[front.Edge]=front;
                source[front.Edge]=run[i].Edge;
                guides[front.Edge]=Height(front);
                if(i==0)continue;
                var previous=proposed[i-1];
                neighbors[(previous.Edge,true)]=front;
                neighbors[(front.Edge,false)]=previous;
                var end=previous.Edge.Next;
                foreach(var join in CliffEdge.Trace(end,Start(front.Edge)))
                {
                    guides[join]=Height(previous);
                    returns[join]=new(previous.Edge,end.Y<front.Edge.Y);
                }
            }
            anchors.TryAdd(Start(head.Edge),new(Start(proposed[0].Edge),proposed[0],true));
            anchors.TryAdd(run[^1].Edge.Next,new(proposed[^1].Edge.Next,proposed[^1],false));
        }

        // Follow the existing side/back stroke from its front endpoint.
        // A one-cell break is enough to lose an entire rear edge, so close
        // that break between unambiguous neighboring ends of single strokes.
        var sideEdges=raw.Edges.Where(e=>!e.AlongX || single.Contains(e))
            .Where(e=>guides.ContainsKey(e) && !native.Contains(e) && !crests.Contains(e) && !returns.ContainsKey(e)).ToHashSet();
        var links=new Dictionary<Vertex,List<CliffEdge>>();
        var erasedJoins=raw.ErasedJoins.ToHashSet();
        foreach(var edge in sideEdges)Link(edge);
        foreach(var (point,edges) in links.ToArray())
        {
            if(edges.Count!=1 || anchors.ContainsKey(point) || !single.Contains(edges[0]))continue;
            var (x,y)=point;
            var adjacent=new Vertex[]{(x-1,y),(x+1,y),(x,y-1),(x,y+1)};
            var matches=adjacent.Where(p=>anchors.ContainsKey(p) || links.TryGetValue(p,out var ends) &&
                ends.Count==1 && single.Contains(ends[0])).ToArray();
            if(matches.Length!=1)continue;
            var tip=matches[0];
            var edge=CliffEdge.Trace(point,tip).Single();
            if(guides.ContainsKey(edge) || erasedJoins.Contains(edge))continue;
            guides[edge]=guides[edges[0]];
            single.Add(edge);
            Link(edge);
        }

        // An endpoint drawn against the crest can inherit a different
        // native depth on the same painted row. Join those ends in the
        // source image before transferring them to the fitted plan.
        foreach(var (end,anchor) in anchors.ToArray())
        {
            if(links.ContainsKey(end) || anchor.Front.Anchor(CliffLine.Crest) is not float row)continue;
            Vertex? nearest=null;
            float distance=CliffContours.SnapRadius*CliffContours.SnapRadius+1;
            foreach(var (point,ends) in links)
            {
                if(ends.Count!=1 || !single.Contains(ends[0]) || anchors.ContainsKey(point) ||
                    Math.Abs(end.Item2-point.Item2)>8 || guides[ends[0]] is not float level)continue;
                float dx=(point.Item1-end.Item1)*Cell,dy=point.Item2*Cell-level-row;
                float d=dx*dx+dy*dy;
                if(d>=distance)continue;
                nearest=point;distance=d;
            }
            if(nearest is Vertex candidate)anchors.TryAdd(candidate,anchor);
        }

        var walked=new HashSet<CliffEdge>();
        var replace=new List<(CliffEdge Edge,Side Side,float Height,CliffEdge Drawn)>();
        foreach(var (point,anchor) in anchors)
        {
            if(!links.TryGetValue(point,out var first) || first.Count!=1)continue;
            var path=new List<(Vertex Start,Vertex End,CliffEdge Edge)>();
            var vertex=point;
            var edge=first[0];
            while(!walked.Contains(edge))
            {
                var next=Start(edge)==vertex?edge.Next:Start(edge);
                path.Add((vertex,next,edge));
                if(anchors.ContainsKey(next) || !links.TryGetValue(next,out var turns) || turns.Count!=2)break;
                vertex=next;
                edge=turns[0]==edge?turns[1]:turns[0];
                if(edge==first[0])break;
            }
            if(!path.Any(p=>single.Contains(p.Edge)) || Height(anchor.Front) is not float upper)continue;

            var previous=anchor.Point;
            for(int i=0;i<path.Count;i++)
            {
                var segment=path[i];
                // Translate its plan row by the change in upper height so
                // the reprojected line stays where the user painted it.
                float? before=guides[segment.Edge];
                float? after=i+1<path.Count?guides[path[i+1].Edge]:before;
                float drawn=before is float a && after is float b?(a+b)*.5f:before??after??upper;
                Vertex next;
                if(anchors.TryGetValue(segment.End,out var other))next=other.Point;
                else
                {
                    int row=segment.End.Item2+(int)MathF.Round(Math.Clamp((upper-drawn)/Cell,-16,16));
                    // A datum change along one side must never make the
                    // edge double back over part of the same stroke.
                    if(!segment.Edge.AlongX)
                        row=segment.End.Item2<segment.Start.Item2?Math.Min(row,previous.Item2):Math.Max(row,previous.Item2);
                    next=(segment.End.Item1,row);
                }
                foreach(var fittedEdge in CliffEdge.Trace(previous,next))
                {
                    if(fitted.ContainsKey(fittedEdge))continue;
                    bool forward=fittedEdge.AlongX?previous.Item1<next.Item1:previous.Item2<next.Item2;
                    replace.Add((fittedEdge,new(anchor.Front.Edge,fittedEdge.AlongX^(forward!=anchor.LeftEnd),LevelGround:true),upper,segment.Edge));
                }
                walked.Add(segment.Edge);
                previous=next;
            }
        }
        foreach(var old in walked){guides.Remove(old);single.Remove(old);}
        foreach(var side in replace)
        {
            guides[side.Edge]=side.Height;
            returns[side.Edge]=side.Side;
            source[side.Edge]=side.Drawn;
            single.Add(side.Edge);
        }
        var usable=guides.Keys.ToHashSet();
        CliffTracing.Trim(usable,e=>fitted.ContainsKey(e) || crests.Contains(e)?3:returns.ContainsKey(e)?2:single.Contains(e)?1:0);
        foreach(var stray in guides.Keys.Where(e=>!usable.Contains(e)).ToArray())
        {
            guides.Remove(stray);single.Remove(stray);returns.Remove(stray);
        }
        return new(raw with {Edges=guides.Keys.ToArray(),CliffGuideHeights=guides.Values.ToArray(),
            Fronts=fitted.Values.ToArray(),SingleEdges=single.ToArray(),
            CrestEdges=raw.CrestEdges.Where(usable.Contains).ToArray()},returns,neighbors,source,coincident,requireClosed,raw);

        CliffFront Measure(CliffFront front)
        {
            if(native.Contains(front.Edge))return front;
            // The saved pixel line drives both the drawing and the wall
            // fit, including drafts from the older editor.
            float x=(front.Edge.X+.5f)*Cell;
            if(front.CrestDrawn && ExactRow(sourceInk[new(front.Edge,CliffLine.Crest)],x) is float crest)
                front=front with {Crest=crest,CrestNudge=0,CrestSnap=false};
            if(front.ToeDrawn && ExactRow(sourceInk[new(front.Edge,CliffLine.Toe)],x) is float toe)
                front=front with {Toe=toe,ToeNudge=0,ToeSnap=false};
            return front;
        }

        static bool SameContour(CliffFront a,CliffFront b)
        {
            float? crest=Difference(a.CrestGuide,b.CrestGuide),toe=Difference(a.ToeGuide,b.ToeGuide);
            return (crest.HasValue || toe.HasValue) && crest is not >2.5f && toe is not >2.5f;
        }

        float? Height(CliffFront front)=>front.TargetHeight is float target?target/zScale:DrawnHeight(front);

        void Link(CliffEdge edge)
        {
            foreach(var point in new[]{Start(edge),edge.Next})
            {
                if(!links.TryGetValue(point,out var list))links[point]=list=new();
                list.Add(edge);
            }
        }

        CliffFront? Neighbor(CliffFront front,int step)
        {
            CliffFront? best=null;
            float score=float.PositiveInfinity;
            foreach(var next in columns[front.Edge.X+step])
            {
                int plan=Math.Abs(front.Edge.Y-next.Edge.Y);
                if(plan>4)continue;
                float? crest=Difference(front.Anchor(CliffLine.Crest),next.Anchor(CliffLine.Crest));
                float? toe=Difference(front.Anchor(CliffLine.Toe),next.Anchor(CliffLine.Toe));
                if(crest==null && toe==null)continue;
                var left=step>0?front:next;
                var right=step>0?next:front;
                bool joins=CliffEdge.Trace(left.Edge.Next,Start(right.Edge)).All(e=>drawnEdges.Contains(e) && !single.Contains(e));
                float difference=Math.Max(crest??0,toe??0);
                if(difference>(joins?20:9))continue;
                float distance=difference+plan*(joins?.2f:1);
                if(distance>=score)continue;
                best=next;score=distance;
            }
            return best;
        }
    }

    internal Dictionary<CliffEdge,int> Brush(IReadOnlySet<CliffEdge> selected,CliffLine role,int pixels)
    {
        const int reach=5;
        var distance=new Dictionary<CliffEdge,int>();
        var queue=new Queue<CliffEdge>();
        foreach(var front in Edits.Fronts)
        {
            if(front.Anchor(role)==null || !selected.Contains(Source(front.Edge)))continue;
            if(distance.TryAdd(front.Edge,0))queue.Enqueue(front.Edge);
        }
        var result=new Dictionary<CliffEdge,int>();
        while(queue.TryDequeue(out var edge))
        {
            int steps=distance[edge];
            float t=1-steps/(float)reach;
            int offset=(int)MathF.Round(pixels*t*t*(3-2*t));
            if(offset!=0)result[Source(edge)]=offset;
            if(steps+1>=reach)continue;
            foreach(bool after in new[]{false,true})
                if(NextGuide(edge,after) is CliffFront next && next.Anchor(role).HasValue &&
                    distance.TryAdd(next.Edge,steps+1))queue.Enqueue(next.Edge);
        }
        return result;
    }

    static CliffFront[] FitRun(List<CliffFront> run,float zScale,IReadOnlyDictionary<CliffEdge,float>? toePlanes)
    {
        // Crests and bases from a continuous course can start on different
        // native depths. Their sprite rows and one shared datum fit the
        // plan without accumulating a height jump at each new stroke.
        var result=run.ToArray();
        var top=run.Where(f=>f.CrestGuide.HasValue).Select(f=>DrawnHeight(f)!.Value).OrderBy(z=>z).ToArray();
        if(run.Count>=2 && top.Length>=2)
        {
            float datum=top[top.Length/2];
            int? previous=null;
            for(int i=0;i<result.Length;i++)
            {
                var front=result[i];
                if(DrawnHeight(front) is not float original)continue;
                float row=front.Edge.Y+Math.Clamp((datum-original)/Cell,-4,4);
                int y=previous is int prior && MathF.Abs(row-prior)<.75f?prior:(int)MathF.Round(row);
                result[i]=front with {Edge=front.Edge with {Y=y}};
                previous=y;
            }
        }
        // Giving one portion an explicit height leaves the rest of the
        // course on its previous fitted datum.
        for(int i=0;i<result.Length;i++)
        {
            var front=result[i];
            if(front.TargetHeight is float height && front.CrestGuide is float row)
                result[i]=front with {Edge=front.Edge with {Y=(int)MathF.Round((row+height/zScale)/Cell)}};
            else if(toePlanes?.TryGetValue(run[i].Edge,out float plane)==true)
                result[i]=front with {Edge=front.Edge with {Y=(int)MathF.Round(plane/Cell)}};
        }
        return result;
    }

    static Vertex Start(CliffEdge edge)=>(edge.X,edge.Y);
    static float? DrawnHeight(CliffFront front)=>front.CrestGuide is float row?front.Edge.Y*Cell-row:null;
    static float? Difference(float? a,float? b)=>a is float x && b is float y?Math.Abs(x-y):null;
}
