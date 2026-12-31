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
        return GuideGeometry.DistanceSquared((A+B)/2,old.A,old.B)<=radius*radius &&
            GuideGeometry.DistanceSquared((old.A+old.B)/2,A,B)<=radius*radius;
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
    public CliffEdge[] ErasedJoins {get;init;}=Array.Empty<CliffEdge>();
    internal float? GuideHeight(int edge)=>CliffGuideHeights is { } guides &&
        (uint)edge<guides.Length?guides[edge]:null;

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
