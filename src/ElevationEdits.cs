using System.Numerics;

namespace StardewPBR;

// Stair labels lie across a landing in the same source coordinates as
// cliff stencils. They never participate in cliff pairing or wall shading.
internal readonly record struct StairGuide(bool Top,int AX,int AY,int BX,int BY)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Free {get;init;}=false;
    internal Vector2 A=>new(AX,AY);
    internal Vector2 B=>new(BX,BY);
    internal static StairGuide? Across(bool top,Vector2 a,Vector2 b,bool snap)
    {
        a=new(MathF.Round(a.X),MathF.Round(a.Y));
        b=new(MathF.Round(b.X),MathF.Round(b.Y));
        if(snap)
        {
            var d=Vector2.Abs(a-b);
            if(d.Y<=Math.Min(4,d.X*.15f))b.Y=a.Y;
            else if(d.X<=Math.Min(4,d.Y*.15f))b.X=a.X;
        }
        if(Vector2.DistanceSquared(a,b)<4)return null;
        if(b.X<a.X || b.X==a.X && b.Y<a.Y)(a,b)=(b,a);
        return new StairGuide(top,(int)a.X,(int)a.Y,(int)b.X,(int)b.Y){Free=!snap};
    }

    // Extend or trim along the landing itself. Snapping to the nearest
    // junction instead can pull an endpoint onto a different tread.
    internal StairGuide Latch(GuideStencil[] lines)
    {
        if(Free || lines.Length==0 || A==B)return this;
        var axis=Vector2.Normalize(B-A);
        var left=Contact(A);
        var right=Contact(B);
        if(Vector2.Dot(right-left,axis)<2)return this;
        return new(Top,(int)left.X,(int)left.Y,(int)right.X,(int)right.Y);

        Vector2 Contact(Vector2 point)
        {
            var result=point;
            float best=10;
            foreach(var s in lines)
            {
                if(point.X<Math.Min(s.AX,s.BX)-best || point.X>Math.Max(s.AX,s.BX)+best ||
                   point.Y<Math.Min(s.AY,s.BY)-best || point.Y>Math.Max(s.AY,s.BY)+best)continue;
                var side=s.B-s.A;
                float cross=Cross(axis,side);
                if(cross==0 || cross*cross<.20f*side.LengthSquared())continue;
                var offset=s.A-point;
                float t=Cross(offset,axis)/cross;
                if(t<0 || t>1)continue;
                float distance=Cross(offset,side)/cross;
                if(Math.Abs(distance)>best)continue;
                best=Math.Abs(distance);
                var hit=s.A+t*side;
                result=new(MathF.Round(hit.X),MathF.Round(hit.Y));
                if(best==0)break;
            }
            return result;
        }
        static float Cross(Vector2 a,Vector2 b)=>a.X*b.Y-a.Y*b.X;
    }

    // A second pass over the same landing replaces its mark. Parallel
    // flights and opposite ends of the flight remain independent.
    internal bool Replaces(StairGuide old)
    {
        if(Top!=old.Top)return false;
        var axis=Vector2.Normalize(B-A);
        if(Math.Abs(Vector2.Dot(axis,Vector2.Normalize(old.B-old.A)))<.9f)return false;
        float radius=Math.Clamp(Math.Min(Vector2.Distance(A,B),Vector2.Distance(old.A,old.B))*.15f,3,8);
        return TerrainGuideInk.DistanceSquared((A+B)/2,old.A,old.B)<=radius*radius &&
            TerrainGuideInk.DistanceSquared((old.A+old.B)/2,A,B)<=radius*radius;
    }
}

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
    public CliffEdge[] NativeGuides {get;init;}=Array.Empty<CliffEdge>();
    public CliffEdge[] CrestEdges {get;init;}=Array.Empty<CliffEdge>();
    public GuideStencil[] Stencils {get;init;}=Array.Empty<GuideStencil>();
    public StairGuide[] Stairs {get;init;}=Array.Empty<StairGuide>();
    internal ElevationEdits MarkStair(StairGuide mark)
    {
        mark=mark.Latch(Stencils);
        return this with {Stairs=Stairs.Where(s=>!mark.Replaces(s)).Append(mark).ToArray()};
    }
    internal bool SameDrawing(ElevationEdits other)=>SameGeometry(other);
    public CliffEdge[] ErasedJoins {get;init;}=Array.Empty<CliffEdge>();
    internal float? GuideHeight(int edge)=>CliffGuideHeights is { } guides &&
        (uint)edge<guides.Length?guides[edge]:null;

    internal ElevationEdits WithCliffStroke(IEnumerable<CliffEdge> stroke,float height,
        IReadOnlyDictionary<CliffEdge,CliffFront>? observations=null,bool single=false,float zScale=1,
        ISet<CliffEdge>? editedFronts=null)
    {
        var guides=new Dictionary<CliffEdge,float?>();
        for(int i=0;i<Edges.Length;i++)guides[Edges[i]]=GuideHeight(i);
        var fronts=new Dictionary<CliffEdge,CliffFront>();
        foreach(var front in Fronts)fronts[front.Edge]=front;
        var singles=SingleEdges.ToHashSet();
        var native=NativeGuides.ToHashSet();
        var crests=CrestEdges.ToHashSet();
        var promoted=new HashSet<CliffEdge>();
        bool newFront=false;
        foreach(var edge in stroke)
        {
            if(observations?.TryGetValue(edge,out var mark)==true)
            {
                var target=Pair(mark);
                editedFronts?.Add(target);
                native.Remove(target);
                if(target==edge)newFront|=!fronts.ContainsKey(edge);
                bool existingFront=fronts.TryGetValue(target,out var existing);
                if(mark.ToeDrawn && !existingFront && crests.Remove(target) && guides[target] is float level)
                {
                    existing=CliffFront.Trace(target,CliffLine.Crest,target.Y*Cell-level,null,level*zScale);
                    promoted.Add(target);
                    existingFront=true;
                }
                if(mark.CrestDrawn || !guides.ContainsKey(target))guides[target]=height;
                singles.Remove(target);
                fronts[target]=existingFront?existing.Add(mark):mark with {Edge=target};
            }
            else if(single)
            {
                guides[edge]=height;
                native.Remove(edge);
                if(!fronts.ContainsKey(edge))singles.Add(edge);
            }
        }
        if(observations==null || newFront)
            foreach(var edge in stroke)
                if(observations?.ContainsKey(edge)!=true && !guides.ContainsKey(edge))guides.Add(edge,height);
        return this with {Edges=guides.Keys.ToArray(),CliffGuideHeights=guides.Values.ToArray(),
            Fronts=fronts.Values.ToArray(),SingleEdges=singles.ToArray(),CrestEdges=CrestEdges.Where(crests.Contains).ToArray(),
            NativeGuides=NativeGuides.Where(native.Contains).ToArray(),
            Stencils=promoted.Count==0?Stencils:Stencils.Select(piece=>piece.Line==CliffLine.Single &&
                promoted.Contains(piece.Edge)?piece with {Line=CliffLine.Crest}:piece).ToArray(),
            ErasedJoins=ErasedJoins.Where(edge=>!guides.ContainsKey(edge)).ToArray()};

        CliffEdge Pair(CliffFront mark)
        {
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
            if(fronts.TryGetValue(edge,out var anchor) && anchor.Add(mark).Rise.HasValue &&
                (anchor.ToeGuide is not float oldBase || Math.Abs(oldBase-newToe)<=CliffContours.SnapRadius))
                return edge;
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
            if(!float.IsPositiveInfinity(best))return edge;
            foreach(var candidate in CrestEdges)
            {
                if(!candidate.AlongX || candidate.X!=mark.Edge.X ||
                    guides.GetValueOrDefault(candidate) is not float level ||
                    newToe-(candidate.Y*Cell-level) is <2 or >192)continue;
                float distance=Math.Abs(candidate.Y*Cell-mark.Edge.Y*Cell);
                if(distance>24 || distance>=best)continue;
                best=distance;edge=candidate;
            }
            return edge;
        }
    }

    internal ElevationEdits JoinCrest(IReadOnlyDictionary<CliffEdge,float> added,bool crest=true,
        IReadOnlySet<CliffEdge>? painted=null)
    {
        if(added.Count==0 && painted is not {Count:>0})return this;
        var guides=new Dictionary<CliffEdge,float?>();
        for(int i=0;i<Edges.Length;i++)guides[Edges[i]]=GuideHeight(i);
        var crests=CrestEdges.ToHashSet();
        var sides=SingleEdges.ToHashSet();
        foreach(var (edge,height) in added)
        {
            if(!guides.TryAdd(edge,height))continue;
            if(crest)crests.Add(edge);
            sides.Add(edge);
        }
        if(painted is {Count:>0})
        {
            var fronts=Fronts.Select(front=>front.Edge).ToHashSet();
            foreach(var edge in painted)
            {
                if(!guides.ContainsKey(edge) || fronts.Contains(edge))continue;
                // Reusing an outline position keeps its datum but takes
                // the type of the stroke the user just drew over it.
                sides.Add(edge);
                if(crest)crests.Add(edge);
                else crests.Remove(edge);
            }
        }
        return this with {Edges=guides.Keys.ToArray(),CliffGuideHeights=guides.Values.ToArray(),
            SingleEdges=sides.ToArray(),CrestEdges=crests.ToArray(),
            ErasedJoins=ErasedJoins.Where(edge=>!guides.ContainsKey(edge)).ToArray()};
    }

    internal ElevationEdits WithStencil(IEnumerable<GuideStencil> trace)
    {
        var added=trace.DistinctBy(piece=>(piece.Part,
            (piece.AX,piece.AY).CompareTo((piece.BX,piece.BY))<=0?(piece.AX,piece.AY,piece.BX,piece.BY):
                (piece.BX,piece.BY,piece.AX,piece.AY))).ToArray();
        if(added.Length==0)return this;
        var parts=added.Select(piece=>piece.Part).ToHashSet();
        return this with {Stencils=Stencils.Where(piece=>!parts.Contains(piece.Part)).Concat(added).ToArray()};
    }

    internal ElevationEdits StepNewEdges(ElevationEdits before,Func<int,int,bool>? rock=null)
    {
        var old=before.Stencils.ToHashSet();
        var crests=CrestEdges.ToHashSet();
        bool DiagonalEdge(GuideStencil piece)=>piece.Line==CliffLine.Single &&
            piece.AX!=piece.BX && piece.AY!=piece.BY && !crests.Contains(piece.Edge) && !old.Contains(piece);
        if(!Stencils.Any(DiagonalEdge))return this;
        var stepped=new List<GuideStencil>(Stencils.Length);
        foreach(var piece in Stencils)
        {
            if(DiagonalEdge(piece))stepped.AddRange(piece.PixelSteps(rock));
            else stepped.Add(piece);
        }
        return this with {Stencils=stepped.ToArray()};
    }

    internal ElevationEdits RetargetCrests(IReadOnlySet<CliffEdge> selected,float height)=>this with {
        Fronts=Fronts.Select(front=>selected.Contains(front.Edge) && front.CrestDrawn
            ?front with {TargetHeight=height}:front).ToArray(),
        NativeGuides=NativeGuides.Where(edge=>!selected.Contains(edge)).ToArray()
    };

    internal bool SameGeometry(ElevationEdits other)=>ReferenceEquals(this,other) ||
        Stairs.AsSpan().SequenceEqual(other.Stairs) && SameCliffs(other);

    internal bool SameCliffs(ElevationEdits other)=>ReferenceEquals(this,other) ||
        Pins.AsSpan().SequenceEqual(other.Pins) && Edges.AsSpan().SequenceEqual(other.Edges) &&
        (CliffGuideHeights??Array.Empty<float?>()).AsSpan()
            .SequenceEqual(other.CliffGuideHeights??Array.Empty<float?>()) &&
        Fronts.AsSpan().SequenceEqual(other.Fronts) && SingleEdges.AsSpan().SequenceEqual(other.SingleEdges) &&
        NativeGuides.AsSpan().SequenceEqual(other.NativeGuides) && CrestEdges.AsSpan().SequenceEqual(other.CrestEdges) &&
        Stencils.AsSpan().SequenceEqual(other.Stencils) &&
        ErasedJoins.AsSpan().SequenceEqual(other.ErasedJoins) &&
        (Surfaces==null?other.Surfaces==null:Surfaces.SameGeometry(other.Surfaces));

    internal ElevationEdits Nudge(IReadOnlySet<CliffEdge> selection,CliffLine line,int step,CliffLayout? layout=null)
    {
        var brush=layout?.Brush(selection,line,step);
        var nudged=new HashSet<CliffEdge>();
        var fronts=Fronts.Select(front=>
        {
            int move=brush?.GetValueOrDefault(front.Edge)??(selection.Contains(front.Edge)?step:0);
            if(move==0)return front;
            var next=front.Nudge(line,move);
            if(next!=front)nudged.Add(front.Edge);
            return next;
        }).ToArray();
        return this with {Fronts=fronts,NativeGuides=NativeGuides.Where(edge=>!nudged.Contains(edge)).ToArray()};
    }

    internal ElevationEdits AddSurvey(ElevationEdits survey,bool matchPaint=true)
    {
        if(survey.NativeGuides.Length==0)return this;
        var blocked=Edges.Concat(ErasedJoins).ToHashSet();
        var native=survey.NativeGuides.ToHashSet();

        // A hand trace can describe the same sprite seam from a slightly
        // different plan cell. Compare in the painted image as well.
        const float tolerance=4;
        var near=new Dictionary<(int X,int Y),List<(Vector2 A,Vector2 B)>>();
        if(matchPaint)
            foreach(var piece in Stencils)Protect(piece.A,piece.B);
        var stenciled=Stencils.Select(piece=>piece.Part).ToHashSet();
        var fronts=Fronts.ToDictionary(front=>front.Edge);
        for(int i=0;matchPaint && i<Edges.Length;i++)
        {
            var edge=Edges[i];
            int x=edge.X*Cell;
            if(fronts.TryGetValue(edge,out var front))
            {
                if(front.CrestGuide is float crest && !stenciled.Contains(new(edge,CliffLine.Crest)))
                    Protect(new(x,crest),new(x+Cell,crest));
                if(front.ToeGuide is float toe && !stenciled.Contains(new(edge,CliffLine.Toe)))
                    Protect(new(x,toe),new(x+Cell,toe));
            }
            else if(GuideHeight(i) is float guide && !stenciled.Contains(new(edge,CliffLine.Single)))
                Protect(new(x,edge.Y*Cell-guide),new(edge.Next.X*Cell,edge.Next.Y*Cell-guide));
        }

        var surveyInk=survey.Stencils.ToLookup(piece=>piece.Edge);
        var add=new List<int>();
        for(int i=0;i<survey.Edges.Length;i++)
        {
            var edge=survey.Edges[i];
            if(!native.Contains(edge) || blocked.Contains(edge))continue;
            if(matchPaint && surveyInk[edge].Any(piece=>Covered(piece.A,piece.B)))continue;
            add.Add(i);
        }
        if(add.Count==0)return this;

        var edges=add.Select(i=>survey.Edges[i]).ToHashSet();
        return this with {
            Edges=Edges.Concat(add.Select(i=>survey.Edges[i])).ToArray(),
            CliffGuideHeights=Enumerable.Range(0,Edges.Length).Select(GuideHeight)
                .Concat(add.Select(survey.GuideHeight)).ToArray(),
            Fronts=Fronts.Concat(survey.Fronts.Where(front=>edges.Contains(front.Edge))).ToArray(),
            SingleEdges=SingleEdges.Concat(survey.SingleEdges.Where(edges.Contains)).ToArray(),
            NativeGuides=NativeGuides.Concat(add.Select(i=>survey.Edges[i])).ToArray(),
            CrestEdges=CrestEdges.Concat(survey.CrestEdges.Where(edges.Contains)).ToArray(),
            Stencils=Stencils.Concat(survey.Stencils.Where(piece=>edges.Contains(piece.Edge))).ToArray()
        };

        void Protect(Vector2 a,Vector2 b)
        {
            var lower=Key(Vector2.Min(a,b)-new Vector2(tolerance));
            var upper=Key(Vector2.Max(a,b)+new Vector2(tolerance));
            for(int y=lower.Y;y<=upper.Y;y++)
            for(int x=lower.X;x<=upper.X;x++)
            {
                if(!near.TryGetValue((x,y),out var group))near[(x,y)]=group=new();
                group.Add((a,b));
            }
        }

        bool Covered(Vector2 a,Vector2 b)
        {
            // Inspect the middle of a piece, allowing endpoints of
            // adjacent guides to meet without ruling out either piece.
            var mid=(a+b)*.5f;
            if(!near.TryGetValue(Key(mid),out var group))return false;
            foreach(var (start,end) in group)
            {
                var span=end-start;
                if(span.LengthSquared()==0)continue;
                var relative=mid-start;
                float along=Vector2.Dot(span,relative)/span.LengthSquared();
                if(along<-.01f || along>1.01f)continue;
                if((relative-along*span).LengthSquared()<=tolerance*tolerance)return true;
            }
            return false;
        }

        static (int X,int Y) Key(Vector2 point)=>
            ((int)MathF.Floor(point.X/8),(int)MathF.Floor(point.Y/8));
    }

    // The first survey records the native edges as editable guides.
    // Only locally altered guides need to override that geometry.
    internal ElevationEdits Authored()
    {
        if(NativeGuides.Length==0)return this;
        var native=NativeGuides.ToHashSet();
        return Keep(Pins,Enumerable.Range(0,Edges.Length).Where(i=>!native.Contains(Edges[i])).ToArray());
    }

    internal ElevationEdits MoveSides(IReadOnlySet<CliffEdge> selection,int dx,int dy)
    {
        if(dx==0 && dy==0)return this;
        var moving=SingleEdges.Where(selection.Contains).ToHashSet();
        if(moving.Count==0)return this;
        var singles=SingleEdges.Where(e=>!moving.Contains(e)).ToHashSet();
        var crests=CrestEdges.Where(e=>!moving.Contains(e)).ToHashSet();
        var originalCrests=CrestEdges.ToHashSet();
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
            bool crest=originalCrests.Contains(edge);
            Add(edge with {X=edge.X+dx,Y=edge.Y+dy},z,crest);
            foreach(var endpoint in new[]{(edge.X,edge.Y),edge.Next})
            {
                if(!guards.Contains(endpoint))continue;
                foreach(var join in CliffEdge.Trace(endpoint,(endpoint.Item1+dx,endpoint.Item2+dy)))Add(join,z,crest);
            }
        }
        return this with {Edges=guides.Keys.ToArray(),CliffGuideHeights=guides.Values.ToArray(),
            SingleEdges=singles.ToArray(),CrestEdges=crests.ToArray(),
            NativeGuides=NativeGuides.Where(e=>!moving.Contains(e)).ToArray()};

        void Add(CliffEdge edge,float? height,bool crest)
        {
            if(!guides.TryAdd(edge,height))return;
            singles.Add(edge);
            if(crest)crests.Add(edge);
        }
    }

    internal ElevationEdits EraseInk(IReadOnlySet<TerrainGuidePart> marks,IReadOnlySet<(int X,int Y)> points)
    {
        if(marks.Count==0 && points.Count==0)return this;
        var remaining=new List<CliffFront>(Fronts.Length);
        var removed=new HashSet<CliffEdge>();
        foreach(var part in marks)
            if(part.Line==CliffLine.Single)removed.Add(part.Edge);
        foreach(var front in Fronts)
        {
            bool crest=marks.Contains(new(front.Edge,CliffLine.Crest));
            bool toe=marks.Contains(new(front.Edge,CliffLine.Toe));
            var kept=front;
            if(crest)kept=kept with {Crest=null,CrestDrawn=false,CrestSnap=false,CrestNudge=0,TargetHeight=null};
            if(toe)kept=kept with {Toe=null,ToeDrawn=false,ToeSnap=false,ToeNudge=0};
            if(!crest && !toe || kept.CrestDrawn || kept.ToeDrawn)remaining.Add(kept);
            else removed.Add(front.Edge);
        }
        return Keep(Pins.Where(pin=>!points.Contains((pin.X,pin.Y))).ToArray(),
            Enumerable.Range(0,Edges.Length).Where(i=>!removed.Contains(Edges[i])).ToArray())
            with {Fronts=remaining.ToArray(),
                Stencils=Stencils.Where(piece=>!removed.Contains(piece.Edge) && !marks.Contains(piece.Part)).ToArray(),
                ErasedJoins=ErasedJoins.Union(removed).ToArray()};
    }

    internal ElevationEdits Erase(Func<int,int,bool> hit)
    {
        var pins=Pins.Where(p=>!hit(p.X,p.Y)).ToArray();
        var keep=Enumerable.Range(0,Edges.Length).Where(i=>{
            var edge=Edges[i];var next=edge.Next;
            return !hit(edge.X,edge.Y) && !hit(next.X,next.Y);
        }).ToArray();
        return Keep(pins,keep);
    }

    internal ElevationEdits Keep(HeightPin[] pins,int[] keep)
    {
        var remaining=keep.Select(i=>Edges[i]).ToArray();
        var set=remaining.ToHashSet();
        return this with {Pins=pins,Edges=remaining,
            CliffGuideHeights=CliffGuideHeights==null?null:keep.Select(GuideHeight).ToArray(),
            Fronts=Fronts.Where(mark=>set.Contains(mark.Edge)).ToArray(),
            SingleEdges=SingleEdges.Where(set.Contains).ToArray(),NativeGuides=NativeGuides.Where(set.Contains).ToArray(),
            CrestEdges=CrestEdges.Where(set.Contains).ToArray(),Stencils=Stencils.Where(piece=>set.Contains(piece.Edge)).ToArray()};
    }
}
