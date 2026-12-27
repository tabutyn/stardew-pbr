using System.Numerics;

namespace StardewPBR;

internal readonly record struct TerrainGuidePart(CliffEdge Edge,CliffLine Line);
internal readonly record struct TerrainGuideSegment(TerrainGuidePart Part,Vector2 A,Vector2 B,bool Exact=false);
internal readonly record struct TerrainGuidePoint(TerrainGuidePart Part,Vector2 Point,TerrainGuideSegment? InsertOn=null)
{
    internal TerrainGuidePoint At(Vector2 point)=>new(Part,point);
}
internal readonly record struct TerrainGuideRefit(GuideStencil[] Pieces,TerrainGuidePoint Point);
internal readonly record struct TerrainGuidePin((int X,int Y) Cell,Vector2 Point,float Height);
internal readonly record struct TerrainCrestAnchor(CliffEdge Source,(int X,int Y) Vertex,Vector2 Point)
{
    internal float Height=>Vertex.Y*ElevationEdits.Cell-Point.Y;
}

internal sealed class TerrainGuideInk
{
    internal readonly TerrainGuideSegment[] Segments;
    internal readonly CliffNetwork Connections;
    internal readonly TerrainGuidePin[] Pins;
    internal readonly TerrainCrestAnchor[] CrestAnchors;
    readonly ILookup<int,TerrainCrestAnchor> anchorsByColumn;
    readonly Dictionary<TerrainGuidePart,List<CliffEdge>> fittedParts=new();
    readonly CliffLayout layout;
    readonly HashSet<CliffEdge> crests;

    internal CliffLine Line(TerrainGuidePart part)=>
        part.Line==CliffLine.Single && crests.Contains(part.Edge)?CliffLine.Crest:part.Line;

    internal TerrainGuideInk(CliffLayout layout,Func<CliffEdge,float?,(Vector2 A,Vector2 B)> edgePoints,
        Func<HeightPin,Vector2> pinPoint,Func<Vector2,bool>? nativeObscured=null)
    {
        this.layout=layout;
        var raw=layout.SourceEdits;
        crests=raw.CrestEdges.ToHashSet();
        Connections=new(raw);
        raw=Connections.Drawing;
        var endpointInk=raw.Stencils.Where(s=>s.A!=s.B)
            .SelectMany(s=>new[]{(s.Part,s.A),(s.Part,s.B)}).ToLookup(v=>v.Part,v=>v.Item2);
        var result=new List<TerrainGuideSegment>();
        var anchors=new List<TerrainCrestAnchor>();
        var frontTips=new Dictionary<(int X,int Y),Vector2>();
        var displayed=layout.Edits;
        var fronts=displayed.Fronts.Select(front=>front.Edge).ToHashSet();
        foreach(var front in displayed.Fronts)
        {
            AddFront(front,CliffLine.Crest);
            AddFront(front,CliffLine.Toe);
        }

        var sides=new Dictionary<CliffEdge,(Vector2 A,Vector2 B)>();
        var nodes=new Dictionary<(int X,int Y),List<CliffEdge>>();
        for(int i=0;i<displayed.Edges.Length;i++)
        {
            var edge=displayed.Edges[i];
            // A vertical connector across two front grid rows is an
            // implementation detail of one sloped wall, not a third guide.
            if(fronts.Contains(edge) || layout.Returns.TryGetValue(edge,out var join) && !join.LevelGround)continue;
            var points=edgePoints(edge,displayed.GuideHeight(i));
            if(frontTips.TryGetValue((edge.X,edge.Y),out var start) &&
                Vector2.DistanceSquared(start,points.A)<=16)points.A=start;
            if(frontTips.TryGetValue(edge.Next,out var end) &&
                Vector2.DistanceSquared(end,points.B)<=16)points.B=end;
            sides.Add(edge,points);
            var source=layout.Source(edge);
            anchors.Add(new(source,(edge.X,edge.Y),points.A));
            anchors.Add(new(source,edge.Next,points.B));
            Link((edge.X,edge.Y),edge);
            Link(edge.Next,edge);
        }
        foreach(var (edge,points) in sides)
        {
            var part=new TerrainGuidePart(layout.Source(edge),CliffLine.Single);
            Remember(part,edge);
            var middle=(points.A+points.B)*.5f;
            var first=Corner(edge,(edge.X,edge.Y),points.A,middle);
            var last=Corner(edge,edge.Next,points.B,middle);
            if(first==points.A && last==points.B)result.Add(new(part,first,last));
            else
            {
                result.Add(new(part,first,middle));
                result.Add(new(part,middle,last));
            }
        }
        var visibleParts=result.Select(segment=>segment.Part).ToHashSet();
        // A measured side can cross a grid connector that the fitted
        // front uses internally. Keep the source stencil editable there.
        var native=displayed.NativeGuides.ToHashSet();
        var sourceEdges=raw.Edges.ToHashSet();
        bool tracedOnly=sourceEdges.Count>0 && sourceEdges.SetEquals(raw.Stencils.Select(s=>s.Edge));
        var stencils=raw.Stencils.Where(piece=>tracedOnly || visibleParts.Contains(piece.Part) ||
            piece.Line==CliffLine.Single && native.Contains(piece.Edge) ||
            sourceEdges.Contains(piece.Edge) && !native.Contains(piece.Edge) && !layout.IsAlias(piece.Edge))
            .ToLookup(piece=>piece.Part);
        foreach(var group in stencils)
            if(!visibleParts.Contains(group.Key))Remember(group.Key,group.Key.Edge);
        // With an entirely traced drawing the extra plan-grid returns
        // have no editable owner and would double the visible Edge.
        Segments=result.Where(segment=>!stencils.Contains(segment.Part) &&
                (!tracedOnly || sourceEdges.Contains(segment.Part.Edge)))
            .Concat(stencils.SelectMany(group=>group.Select(piece=>new TerrainGuideSegment(piece.Part,piece.A,piece.B,true))))
            .Where(Visible).ToArray();
        CrestAnchors=anchors.Select(anchor=>
        {
            var group=stencils[new(anchor.Source,CliffLine.Crest)].Concat(stencils[new(anchor.Source,CliffLine.Single)]);
            var point=anchor.Point;
            float nearest=64;
            foreach(var stroke in group)
            {
                if(stroke.A==stroke.B)continue;
                Consider(stroke.A);
                Consider(stroke.B);
            }
            return anchor with {Point=point};

            void Consider(Vector2 candidate)
            {
                float distance=Vector2.DistanceSquared(candidate,anchor.Point);
                if(distance>=nearest)return;
                nearest=distance;
                point=candidate;
            }
        }).Where(anchor=>nativeObscured==null || !native.Contains(anchor.Source) || !nativeObscured(anchor.Point))
            .Distinct().ToArray();
        var visibleCrests=Segments.Where(path=>path.A!=path.B && path.Part.Line!=CliffLine.Toe)
            .Select(path=>path.Part.Edge).ToHashSet();
        anchorsByColumn=CrestAnchors.Where(anchor=>visibleCrests.Contains(anchor.Source))
            .ToLookup(anchor=>anchor.Vertex.X);
        Pins=displayed.Pins.Select(pin=>new TerrainGuidePin((pin.X,pin.Y),pinPoint(pin),pin.Height)).ToArray();

        bool Visible(TerrainGuideSegment path)
        {
            if(nativeObscured==null || !native.Contains(path.Part.Edge))return true;
            var delta=Vector2.Abs(path.B-path.A);
            int steps=Math.Max(1,(int)MathF.Ceiling(Math.Max(delta.X,delta.Y)));
            for(int i=0;i<steps;i++)
                if(!nativeObscured(Vector2.Lerp(path.A,path.B,(i+.5f)/steps)))return true;
            return false;
        }

        void AddFront(CliffFront front,CliffLine line)
        {
            if(front.Anchor(line)==null)return;
            int left=front.Edge.X*ElevationEdits.Cell;
            float mid=layout.FrontRow(front,line,.5f)!.Value;
            float a=Contact(false,left,layout.FrontRow(front,line,0)!.Value);
            float b=Contact(true,left+ElevationEdits.Cell,layout.FrontRow(front,line,1)!.Value);
            // A fitted half-cell must finish at the actual neighboring
            // stroke, not its interpolated center (often a pixel off).
            float Contact(bool end,int x,float fallback)
            {
                if(layout.NextGuide(front.Edge,end) is not { } adjacent)return fallback;
                var neighbor=new TerrainGuidePart(layout.Source(adjacent.Edge),line);
                float distance=ElevationEdits.Cell+.001f,match=fallback;
                foreach(var tip in endpointInk[neighbor])
                {
                    float d=MathF.Abs(tip.Y-fallback);
                    if(tip.X!=x || d>=distance)continue;
                    distance=d;
                    match=tip.Y;
                }
                return match;
            }
            if(line==CliffLine.Crest)
            {
                var source=layout.Source(front.Edge);
                var start=(front.Edge.X,front.Edge.Y);
                var end=front.Edge.Next;
                var first=new Vector2(left,a);
                var last=new Vector2(left+ElevationEdits.Cell,b);
                anchors.Add(new(source,start,first));
                anchors.Add(new(source,end,last));
                frontTips.TryAdd(start,first);
                frontTips.TryAdd(end,last);
            }
            var part=new TerrainGuidePart(layout.Source(front.Edge),line);
            Remember(part,front.Edge);
            var middle=new Vector2(left+ElevationEdits.Cell*.5f,mid);
            result.Add(new(part,new(left,a),middle));
            result.Add(new(part,middle,new(left+ElevationEdits.Cell,b)));
        }

        void Remember(TerrainGuidePart part,CliffEdge edge)
        {
            if(!fittedParts.TryGetValue(part,out var fitted))fittedParts[part]=fitted=new(1);
            fitted.Add(edge);
        }

        void Link((int X,int Y) key,CliffEdge edge)
        {
            if(!nodes.TryGetValue(key,out var incident))nodes[key]=incident=new(2);
            incident.Add(edge);
        }

        Vector2 Corner(CliffEdge edge,(int X,int Y) vertex,Vector2 point,Vector2 middle)
        {
            var incident=nodes[vertex];
            if(incident.Count!=2)return point;
            var other=incident[0]==edge?incident[1]:incident[0];
            if(other.AlongX==edge.AlongX)return point;
            var path=sides[other];
            var end=(other.X,other.Y)==vertex?path.A:path.B;
            if(Vector2.DistanceSquared(point,end)>1)return point;
            return (middle+(path.A+path.B)*.5f)*.5f;
        }
    }

    internal IEnumerable<TerrainCrestAnchor> OpenCrests()
    {
        var paths=Segments.Where(path=>path.A!=path.B && path.Part.Line!=CliffLine.Toe)
            .ToLookup(path=>path.Part.Edge);
        foreach(var anchor in CrestAnchors)
        {
            if(!layout.OpenEnds.Contains(anchor.Vertex) || !paths.Contains(anchor.Source))continue;
            var guide=paths[anchor.Source];
            bool start=guide.Select(path=>path.Part).Distinct().SelectMany(part=>fittedParts[part])
                .Any(edge=>(edge.X,edge.Y)==anchor.Vertex);
            // Use the actual tip of the ink. Nearest-point snapping alone
            // can pick the same ink point for both ends of a shifted guide.
            var tip=guide.SelectMany(path=>new[]{path.A,path.B}).MinBy(point=>
                (start?1:-1)*(anchor.Source.AlongX?point.X:point.Y));
            yield return anchor with {Point=tip};
        }
    }

    internal TerrainCrestAnchor? NearestCrest(Vector2 point)
    {
        int column=(int)MathF.Floor(point.X/ElevationEdits.Cell);
        float best=16;
        TerrainCrestAnchor? result=null;
        for(int x=column-1;x<=column+2;x++)
        foreach(var anchor in anchorsByColumn[x])
        {
            float distance=Vector2.DistanceSquared(anchor.Point,point);
            if(distance>=best)continue;
            result=anchor;best=distance;
        }
        return result;
    }

    internal ElevationEdits Erase(ElevationEdits draft,Vector2 from,Vector2 to,float guideRadius,float pinRadius,
        bool detachEdge=false)
    {
        bool Editable(TerrainGuideSegment s)=>!detachEdge || Line(s.Part)==CliffLine.Single;
        var hit=Segments.Where(path=>path.A!=path.B && Editable(path) &&
            Touches(from,to,guideRadius,path.A,path.B)).ToHashSet();
        foreach(var link in Connections.Links)
            if(Editable(link) && Touches(from,to,guideRadius,link.A,link.B))
                foreach(var span in Segments)
                    if(Editable(span) && (span.A==link.A || span.B==link.A || span.A==link.B || span.B==link.B))hit.Add(span);
        var marks=new HashSet<TerrainGuidePart>();
        var keep=new List<GuideStencil>();
        if(hit.Count!=0)
        {
            var parts=Segments.ToLookup(path=>path.Part);
            foreach(var part in hit.Select(path=>path.Part).Distinct())
            {
                var remaining=parts[part].Where(path=>path.Exact && path.A!=path.B && !hit.Contains(path)).ToArray();
                if(remaining.Length!=0)
                {
                    keep.AddRange(remaining.Select(path=>GuideStencil.At(path.Part,path.A,path.B)));
                    continue;
                }

                marks.Add(part);
                foreach(var alias in layout.Coincident(part.Edge))marks.Add(part with {Edge=alias});
            }
        }
        var pins=Pins.Where(pin=>!detachEdge && Touches(from,to,pinRadius,pin.Point,pin.Point)).Select(pin=>pin.Cell).ToHashSet();
        return draft.EraseInk(marks,pins).WithStencil(keep.Where(piece=>!marks.Contains(piece.Part)));
    }

    internal static bool SameLine(CliffLine a,CliffLine b)=>(a==CliffLine.Toe)==(b==CliffLine.Toe);

    internal TerrainGuidePoint? PickPoint(Vector2 pointer,float radius,IReadOnlySet<CliffEdge> editable)
    {
        float best=radius*radius;
        TerrainGuideSegment? nearest=null;
        Vector2 foot=default;
        foreach(var path in Segments)
        {
            if(path.A==path.B || pointer.X+radius<Math.Min(path.A.X,path.B.X) ||
                pointer.X-radius>Math.Max(path.A.X,path.B.X) ||
                pointer.Y+radius<Math.Min(path.A.Y,path.B.Y) ||
                pointer.Y-radius>Math.Max(path.A.Y,path.B.Y) || !editable.Contains(path.Part.Edge))continue;
            var projected=ClosestPoint(pointer,path.A,path.B);
            float distance=Vector2.DistanceSquared(pointer,projected);
            if(distance>=best)continue;
            nearest=path;
            foot=projected;
            best=distance;
        }
        if(nearest is not TerrainGuideSegment segment)return null;
        var ink=GuideStencil.At(segment.Part,segment.A,segment.B);
        var point=Snap(foot);
        return new(segment.Part,point,point==ink.A || point==ink.B?null:segment);
    }

    internal IReadOnlyList<Vector2> ExtendBase(IReadOnlyList<Vector2> trace,Func<int,int,bool> stone)
    {
        if(trace.Count<2 || trace[0]==trace[^1])return trace;
        var first=TryBaseBridge(trace[0],Direction(true),stone,Outside);
        var last=TryBaseBridge(trace[^1],Direction(false),stone,
            point=>Outside(point) && (first==null || point!=first[^1]));
        if(first==null && last==null)return trace;
        var result=new List<Vector2>();
        if(first!=null)result.AddRange(first.Skip(1).Reverse());
        result.AddRange(trace);
        if(last!=null)result.AddRange(last.Skip(1));
        return result;

        bool Outside(Vector2 point)
        {
            for(int i=1;i<trace.Count;i++)
                if(DistanceSquared(point,trace[i-1],trace[i])<1)return false;
            return true;
        }

        Vector2 Direction(bool start)
        {
            var tip=start?trace[0]:trace[^1];
            int i=start?1:trace.Count-2;
            int step=start?1:-1;
            while(i>0 && i<trace.Count-1 && Vector2.DistanceSquared(tip,trace[i])<16)i+=step;
            return tip-trace[i];
        }
    }

    Vector2[]? TryBaseBridge(Vector2 from,Vector2 outward,Func<int,int,bool> stone,Func<Vector2,bool> accept)
    {
        if(outward==Vector2.Zero)return null;
        var forward=Vector2.Normalize(outward);
        const float limit=64.001f;
        var ends=new Dictionary<Vector2,(Vector2 Other,int Order,bool Joined)>();
        foreach(var path in Segments)
        {
            if(path.Part.Line!=CliffLine.Toe || path.A==path.B)continue;
            Count(path.A,path.B);
            Count(path.B,path.A);
        }
        Vector2[]? best=null;
        float nearest=limit;
        int bestOrder=int.MaxValue;
        foreach(var (point,end) in ends)
        {
            if(end.Joined || !accept(point))continue;
            var delta=point-from;
            float distance=delta.LengthSquared();
            if(distance==0 || distance>nearest || distance==nearest && end.Order>=bestOrder)continue;
            var step=Vector2.Normalize(delta);
            if(Vector2.Dot(step,forward)<.42f ||
                Vector2.Dot(step,Vector2.Normalize(end.Other-point))<-.2f)continue;

            int count=Math.Max(2,(int)MathF.Ceiling(MathF.Sqrt(distance)));
            var trial=Enumerable.Range(0,count+1).Select(i=>Snap(from+delta*(i/(float)count))).Distinct().ToArray();
            var bridge=CliffContours.FitToe(trial,stone);
            bool vertical=MathF.Abs(delta.Y)>MathF.Abs(delta.X);
            int supported=bridge.Skip(1).SkipLast(1).Count(point=>CliffContours.ToeBoundary(stone,point,vertical,-1) ||
                vertical && CliffContours.ToeBoundary(stone,point,true,1));
            if(distance>4 && supported<Math.Max(1,(bridge.Length-1)/2))continue;
            nearest=distance;
            bestOrder=end.Order;
            best=bridge.Distinct().ToArray();
        }
        return best;

        void Count(Vector2 point,Vector2 other)
        {
            // Count every incident span at a nearby point, even when
            // its other end is outside the gap search.
            if(MathF.Abs(point.X-from.X)>8.5f || MathF.Abs(point.Y-from.Y)>8.5f)return;
            point=Snap(point);
            if(Vector2.DistanceSquared(point,from)>=limit)return;
            if(ends.TryGetValue(point,out var prior))
                ends[point]=(prior.Other,prior.Order,true);
            else ends.Add(point,(Snap(other),ends.Count,false));
        }
    }

    internal TerrainGuideRefit? RefitPoint(TerrainGuidePoint selected,Vector2 destination,IReadOnlySet<CliffEdge> editable,
        Func<int,int,bool>? baseStone=null)
    {
        // The drag always starts from this immutable ink. Only vertices
        // within a walk's reach can participate in the live reshaping.
        float reach=Math.Clamp(10+Vector2.Distance(selected.Point,destination)*1.25f,12,40);
        float margin=reach+12;
        bool Nearby(TerrainGuideSegment path)=>
            Math.Min(path.A.X,path.B.X)<=selected.Point.X+margin &&
            Math.Max(path.A.X,path.B.X)>=selected.Point.X-margin &&
            Math.Min(path.A.Y,path.B.Y)<=selected.Point.Y+margin &&
            Math.Max(path.A.Y,path.B.Y)>=selected.Point.Y-margin;
        bool Editable(TerrainGuideSegment path)=>SameLine(path.Part.Line,selected.Part.Line) &&
            editable.Contains(path.Part.Edge) && Snap(path.A)!=Snap(path.B);

        var source=new List<(TerrainGuideSegment Segment,int Order)>();
        for(int i=0;i<Segments.Length;i++)
        {
            var path=Segments[i];
            if(Nearby(path) && Editable(path))source.Add((path,i));
        }
        var paths=source.Select(item=>GuideStencil.At(item.Segment.Part,item.Segment.A,item.Segment.B)).ToList();
        int chosen=source.FindIndex(item=>selected.InsertOn is { } split?item.Segment==split:
            item.Segment.Part==selected.Part && (Snap(item.Segment.A)==selected.Point || Snap(item.Segment.B)==selected.Point));
        if(chosen<0)return null;
        var grabbed=paths[chosen];
        if(selected.InsertOn.HasValue)
        {
            paths[chosen]=GuideStencil.At(grabbed.Part,grabbed.A,selected.Point);
            paths.Add(GuideStencil.At(grabbed.Part,selected.Point,grabbed.B));
        }
        if(destination==selected.Point)
            return selected.InsertOn.HasValue
                ?new(SplitPieces(),selected.At(destination)):null;

        var links=Enumerable.Range(0,paths.Count)
            .SelectMany(i=>new[]{(Point:paths[i].A,Index:i),(Point:paths[i].B,Index:i)})
            .ToLookup(link=>link.Point,link=>link.Index);
        var consumed=new HashSet<int>();
        var outside=new List<GuideStencil>();
        if(selected.Part.Line!=CliffLine.Toe)baseStone=null;
        var left=Walk(chosen,selected.Point).Reverse<GuideStencil>()
            .Select(path=>GuideStencil.At(path.Part,path.B,path.A)).ToArray();
        var opposite=Continue(selected.Point,left[^1].A,selected.Part,-1.01f);
        var right=new List<GuideStencil>();
        if(opposite>=0)right=Walk(opposite,selected.Point);
        else if(baseStone!=null && Bridge(selected.Point,selected.Point-left[^1].A,selected.Part) is { } joined)
        {
            right.AddRange(joined.Pieces);
            right.AddRange(Walk(joined.Next,joined.End));
        }
        var window=left.Concat(right).ToArray();
        var a=window[0].A;
        var b=window[^1].B;
        if(right.Count==0)b=destination;
        if(Vector2.DistanceSquared(a,b)<1)return null;

        float length=Vector2.Distance(a,b);
        var axis=(b-a)/length;
        var normal=new Vector2(-axis.Y,axis.X);
        float endMargin=Math.Min(1.5f,length*.25f);
        bool holdEnd=right.Count!=0;
        float at=holdEnd?Math.Clamp(Along(destination),endMargin,length-endMargin):length;
        float rise=holdEnd?Vector2.Dot(destination-a,normal):0;
        var handle=Snap(a+axis*at+normal*rise);
        var sections=new List<(float End,TerrainGuidePart Part)>();
        bool followsAxis=holdEnd && window.All(path=>Along(path.B)>=Along(path.A));
        float total=window.Sum(path=>Vector2.Distance(path.A,path.B));
        float walked=0;
        foreach(var path in window)
        {
            walked+=Vector2.Distance(path.A,path.B);
            float end=followsAxis?Math.Clamp(Along(path.B),0,length):walked/total*length;
            if(sections.Count!=0 && sections[^1].Part==path.Part)sections[^1]=(end,path.Part);
            else sections.Add((end,path.Part));
        }
        sections[^1]=(length,sections[^1].Part);

        var affected=window.Select(path=>path.Part).ToHashSet();
        var refit=new List<GuideStencil>();
        var samples=new SortedSet<float>{at,length};
        foreach(var section in sections)samples.Add(section.End);
        int steps=Math.Clamp((int)MathF.Ceiling((length+2*Math.Abs(rise))/(baseStone==null?2.5f:1f)),1,256);
        for(int i=1;i<steps;i++)samples.Add(length*i/steps);
        var stations=samples.Where(x=>x>0).Prepend(0).ToArray();
        var sketch=stations.Select(x=>x==0?a:x==at?handle:x==length?b:Snap(a+axis*x+normal*Height(x))).ToArray();
        if(baseStone!=null)
        {
            sketch=CliffContours.FitToe(sketch,baseStone,keepEnd:holdEnd);
            handle=sketch[Array.IndexOf(stations,at)];
            b=sketch[^1];
        }
        float last=0;
        var previous=a;
        int sectionIndex=0;
        TerrainGuidePart? owner=null;
        for(int i=1;i<stations.Length;i++)
        {
            float x=stations[i];
            var point=sketch[i];
            if(point==previous)continue;
            if(x!=at && x!=length && (Along(point)<=Along(previous) ||
                x<at && Along(point)>=Along(handle) || x>at && Along(point)>=length))continue;
            while(sectionIndex<sections.Count-1 && sections[sectionIndex].End<=(last+x)*.5f)sectionIndex++;
            var part=sections[sectionIndex].Part;
            refit.Add(GuideStencil.At(part,previous,point));
            if(point==handle)owner=part;
            last=x;
            previous=point;
        }
        if(refit.Count==0 || owner==null)return null;

        // Remove obsolete overlapping spans within this same contour.
        // Close lines belonging to a different surface keep their ink.
        var nearbyUnchanged=new List<(int Order,GuideStencil Piece)>();
        for(int i=0;i<paths.Count;i++)
        {
            if(consumed.Contains(i))continue;
            var path=paths[i];
            bool inside=Along(path.A)>0 && Along(path.A)<length && Along(path.B)>0 && Along(path.B)<length;
            if(inside && window.Any(old=>Joins(old.Part,path.Part)) &&
                window.Min(old=>DistanceSquared(path.A,old.A,old.B))<=4 &&
                window.Min(old=>DistanceSquared(path.B,old.A,old.B))<=4)
            {
                affected.Add(path.Part);
                continue;
            }
            nearbyUnchanged.Add((i<source.Count?source[i].Order:Segments.Length,path));
        }

        // An exact guide can have painted pieces well outside the drag
        // window. Keep every untouched piece of the affected guides.
        for(int i=0;i<Segments.Length;i++)
        {
            var path=Segments[i];
            if(affected.Contains(path.Part) && !Nearby(path) && Editable(path))
                nearbyUnchanged.Add((i,GuideStencil.At(path.Part,path.A,path.B)));
        }
        refit.AddRange(outside.Where(path=>affected.Contains(path.Part)));
        refit.AddRange(nearbyUnchanged.Where(item=>affected.Contains(item.Piece.Part))
            .OrderBy(item=>item.Order).Select(item=>item.Piece));
        var written=refit.Select(path=>path.Part).ToHashSet();
        foreach(var part in affected)
            if(!written.Contains(part))refit.Add(GuideStencil.At(part,a,a));
        return new(refit.ToArray(),new(owner.Value,handle));

        GuideStencil[] SplitPieces()
        {
            var result=new List<GuideStencil>();
            for(int i=0;i<Segments.Length;i++)
            {
                var path=Segments[i];
                if(path.Part!=selected.Part || !Editable(path))continue;
                result.Add(i==source[chosen].Order?paths[chosen]:GuideStencil.At(path.Part,path.A,path.B));
            }
            result.Add(paths[^1]);
            return result.ToArray();
        }

        float Along(Vector2 point)=>Vector2.Dot(point-a,axis);

        float Height(float x)
        {
            if(!holdEnd)return 0;
            if(x<at)return Blend(x/at,0,rise,Slope(window[0],rise,at)*at,0);
            float width=length-at;
            return Blend((x-at)/width,rise,0,0,Slope(window[^1],-rise,width)*width);
        }

        float Slope(GuideStencil path,float delta,float width)
        {
            var tangent=path.B-path.A;
            float dx=Vector2.Dot(tangent,axis);
            if(dx<=0 || delta==0)return 0;
            float sign=MathF.Sign(delta);
            return sign*Math.Clamp(sign*Vector2.Dot(tangent,normal)/dx,0,3*MathF.Abs(delta)/width);
        }

        static float Blend(float t,float start,float end,float m0,float m1)
        {
            float smooth=t*t*(3-2*t),back=1-t;
            return start+(end-start)*smooth+t*back*(back*m0-t*m1);
        }

        List<GuideStencil> Walk(int index,Vector2 point)
        {
            var leg=new List<GuideStencil>();
            float remaining=reach;
            while(index>=0 && remaining>0 && consumed.Add(index))
            {
                var span=paths[index];
                var next=span.A==point?span.B:span.A;
                var delta=next-point;
                float distance=delta.Length();
                if(distance==0)break;
                if(distance>remaining)
                {
                    var end=Snap(point+delta*(remaining/distance));
                    if(end!=point && end!=next)
                    {
                        leg.Add(GuideStencil.At(span.Part,point,end));
                        outside.Add(span.A==point?GuideStencil.At(span.Part,end,next):
                            GuideStencil.At(span.Part,next,end));
                        break;
                    }
                }
                leg.Add(GuideStencil.At(span.Part,point,next));
                remaining-=distance;
                index=Continue(next,point,span.Part);
                var tangentFrom=point;
                for(int i=leg.Count-1;i>=0 && Vector2.DistanceSquared(next,tangentFrom)<16;i--)
                    tangentFrom=leg[i].A;
                if(index<0 && remaining>0 && baseStone!=null && Bridge(next,next-tangentFrom,span.Part) is { } joined)
                {
                    leg.AddRange(joined.Pieces);
                    remaining-=Vector2.Distance(next,joined.End);
                    index=joined.Next;
                    next=joined.End;
                }
                point=next;
            }
            return leg;
        }

        (Vector2 End,int Next,GuideStencil[] Pieces)? Bridge(Vector2 point,Vector2 outward,TerrainGuidePart part)
        {
            if(baseStone==null || links[point].Count()!=1)return null;
            var bridge=TryBaseBridge(point,outward,baseStone,
                candidate=>candidate!=selected.Point && links[candidate].Count()==1 && !consumed.Contains(links[candidate].First()));
            if(bridge==null)return null;
            return (bridge[^1],links[bridge[^1]].First(),bridge.Zip(bridge.Skip(1))
                .Select(pair=>GuideStencil.At(part,pair.First,pair.Second)).ToArray());
        }

        int Continue(Vector2 atPoint,Vector2 from,TerrainGuidePart part,float alignment=-.2f)
        {
            int best=-1;
            var direction=Vector2.Normalize(atPoint-from);
            foreach(int index in links[atPoint])
            {
                if(consumed.Contains(index))continue;
                var path=paths[index];
                if(!Joins(part,path.Part))continue;
                var end=path.A==atPoint?path.B:path.A;
                float angle=Vector2.Dot(direction,Vector2.Normalize(end-atPoint));
                if(angle<=alignment)continue;
                alignment=angle;
                best=index;
            }
            return best;
        }

        bool Joins(TerrainGuidePart first,TerrainGuidePart second)
        {
            if(first==second || TouchesVertex(first.Edge,second.Edge))return true;
            foreach(var x in fittedParts[first])
            foreach(var y in fittedParts[second])
                if(TouchesVertex(x,y) || layout.NextGuide(x,true)?.Edge==y || layout.NextGuide(x,false)?.Edge==y)
                    return true;
            return false;
        }

        static bool TouchesVertex(CliffEdge a,CliffEdge b)
        {
            var start=(a.X,a.Y);
            var other=(b.X,b.Y);
            return start==other || start==b.Next || a.Next==other || a.Next==b.Next;
        }
    }

    static Vector2 Snap(Vector2 point)=>new(MathF.Round(point.X),MathF.Round(point.Y));

    // The same shape is used for a click and for the swept brush between
    // two input samples. Test the painted segment, not its world-grid cell.
    internal static bool Touches(Vector2 from,Vector2 to,float radius,Vector2 a,Vector2 b)
    {
        if(Math.Max(from.X,to.X)+radius<Math.Min(a.X,b.X) || Math.Min(from.X,to.X)-radius>Math.Max(a.X,b.X) ||
            Math.Max(from.Y,to.Y)+radius<Math.Min(a.Y,b.Y) || Math.Min(from.Y,to.Y)-radius>Math.Max(a.Y,b.Y))
            return false;
        var brush=to-from;
        var ink=b-a;
        float divisor=Cross(brush,ink);
        if(Math.Abs(divisor)>.00001f)
        {
            float t=Cross(a-from,ink)/divisor,u=Cross(a-from,brush)/divisor;
            if(t is >=0 and <=1 && u is >=0 and <=1)return true;
        }
        float squared=radius*radius;
        return DistanceSquared(from,a,b)<=squared || DistanceSquared(to,a,b)<=squared ||
            DistanceSquared(a,from,to)<=squared || DistanceSquared(b,from,to)<=squared;

        static float Cross(Vector2 x,Vector2 y)=>x.X*y.Y-x.Y*y.X;
    }

    internal static float DistanceSquared(Vector2 point,Vector2 start,Vector2 end)=>
        Vector2.DistanceSquared(point,ClosestPoint(point,start,end));

    internal static Vector2 ClosestPoint(Vector2 point,Vector2 start,Vector2 end)
    {
        var delta=end-start;
        float length=delta.LengthSquared();
        if(length==0)return start;
        float t=Math.Clamp(Vector2.Dot(point-start,delta)/length,0,1);
        return start+delta*t;
    }
}
