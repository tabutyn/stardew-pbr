using System.Numerics;

namespace StardewPBR;

internal readonly record struct TerrainGuidePart(CliffEdge Edge,CliffLine Line);
internal readonly record struct TerrainGuideSegment(TerrainGuidePart Part,Vector2 A,Vector2 B,bool Exact=false);
internal readonly record struct TerrainGuidePoint(TerrainGuidePart Part,Vector2 Point,TerrainGuideSegment? InsertOn=null)
{
    internal TerrainGuidePoint At(Vector2 point)=>new(Part,point);
}
internal readonly record struct TerrainGuidePin((int X,int Y) Cell,Vector2 Point,float Height);
internal readonly record struct TerrainCrestAnchor(CliffEdge Source,(int X,int Y) Vertex,Vector2 Point)
{
    internal float Height=>Vertex.Y*ElevationEdits.Cell-Point.Y;
}

internal sealed class TerrainGuideInk
{
    internal readonly TerrainGuideSegment[] Segments;
    internal readonly TerrainGuidePin[] Pins;
    internal readonly TerrainCrestAnchor[] CrestAnchors;
    readonly ILookup<int,TerrainCrestAnchor> anchorsByColumn;
    readonly Dictionary<TerrainGuidePart,List<CliffEdge>> fittedParts=new();
    readonly CliffLayout layout;

    internal TerrainGuideInk(CliffLayout layout,Func<CliffEdge,float?,(Vector2 A,Vector2 B)> edgePoints,
        Func<HeightPin,Vector2> pinPoint)
    {
        this.layout=layout;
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
        var stencils=displayed.Stencils.Where(piece=>visibleParts.Contains(piece.Part)).ToLookup(piece=>piece.Part);
        Segments=result.Where(segment=>!stencils.Contains(segment.Part))
            .Concat(stencils.SelectMany(group=>group.Select(piece=>new TerrainGuideSegment(piece.Part,piece.A,piece.B,true))))
            .ToArray();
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
        }).Distinct().ToArray();
        var visibleCrests=Segments.Where(path=>path.A!=path.B && path.Part.Line!=CliffLine.Toe)
            .Select(path=>path.Part.Edge).ToHashSet();
        anchorsByColumn=CrestAnchors.Where(anchor=>visibleCrests.Contains(anchor.Source))
            .ToLookup(anchor=>anchor.Vertex.X);
        Pins=displayed.Pins.Select(pin=>new TerrainGuidePin((pin.X,pin.Y),pinPoint(pin),pin.Height)).ToArray();

        void AddFront(CliffFront front,CliffLine line)
        {
            if(front.Anchor(line)==null)return;
            int left=front.Edge.X*ElevationEdits.Cell;
            float mid=layout.FrontRow(front,line,.5f)!.Value;
            float a=layout.FrontRow(front,line,0)!.Value;
            float b=layout.FrontRow(front,line,1)!.Value;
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

    internal ElevationEdits Erase(ElevationEdits draft,Vector2 from,Vector2 to,float guideRadius,float pinRadius)
    {
        var hit=Segments.Where(path=>path.A!=path.B && Touches(from,to,guideRadius,path.A,path.B)).ToHashSet();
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
        var pins=Pins.Where(pin=>Touches(from,to,pinRadius,pin.Point,pin.Point)).Select(pin=>pin.Cell).ToHashSet();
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

    internal GuideStencil[] MovePoint(TerrainGuidePoint selected,Vector2 destination,IReadOnlySet<CliffEdge> editable)
    {
        if(destination==selected.Point && selected.InsertOn==null)return Array.Empty<GuideStencil>();
        var paths=Segments.Where(segment=>editable.Contains(segment.Part.Edge) &&
            SameLine(segment.Part.Line,selected.Part.Line)).ToArray();
        if(selected.InsertOn==null && !paths.Any(path=>path.Part==selected.Part &&
            (Snap(path.A)==selected.Point || Snap(path.B)==selected.Point)))return Array.Empty<GuideStencil>();
        var changed=new HashSet<TerrainGuidePart>();
        var neighbors=new HashSet<Vector2>();
        var replacements=new GuideStencil[]?[paths.Length];
        for(int i=0;i<paths.Length;i++)
        {
            var path=paths[i];
            var ink=GuideStencil.At(path.Part,path.A,path.B);
            if(ink.A==ink.B)continue;
            if(selected.InsertOn is TerrainGuideSegment split)
            {
                if(path!=split)continue;
                if(destination==ink.A || destination==ink.B)return Array.Empty<GuideStencil>();
                replacements[i]=Rewrite(ink,before:true,after:true);
            }
            else
            {
                if(!Joins(selected.Part,path.Part))continue;
                bool a=ink.A==selected.Point,b=ink.B==selected.Point;
                if(!a && !b)continue;
                if(destination==(a?ink.B:ink.A))return Array.Empty<GuideStencil>();
                replacements[i]=Rewrite(ink,before:b,after:a);
            }
            if(replacements[i]!.Length==0 ||
                replacements[i]!.Any(piece=>Math.Abs(piece.BX-piece.AX)>256 || Math.Abs(piece.BY-piece.AY)>256))
                return Array.Empty<GuideStencil>();
            changed.Add(path.Part);
        }

        if(destination!=selected.Point && (neighbors.Contains(destination) || Folds(neighbors)))
            return Array.Empty<GuideStencil>();

        // Only rewrite parts whose selected vertex moved. Keep the rest of
        // their ink so adjacent points and untouched contours stay fixed.
        var result=new List<GuideStencil>();
        for(int i=0;i<paths.Length;i++)
        {
            var path=paths[i];
            if(!changed.Contains(path.Part))continue;
            if(replacements[i] is { } pieces)result.AddRange(pieces);
            else result.Add(GuideStencil.At(path.Part,path.A,path.B));
        }
        return result.ToArray();

        GuideStencil[] Rewrite(GuideStencil ink,bool before,bool after)
        {
            var pieces=new List<GuideStencil>(4);
            var left=before?Support(ink.A):destination;
            var right=after?Support(ink.B):destination;
            if(before)
            {
                Add(ink.A,left);
                Add(left,destination);
            }
            if(after)
            {
                Add(destination,right);
                Add(right,ink.B);
            }
            return pieces.ToArray();

            void Add(Vector2 a,Vector2 b)
            {
                if(a!=b)pieces.Add(GuideStencil.At(ink.Part,a,b));
            }
        }

        Vector2 Support(Vector2 far)
        {
            var offset=far-selected.Point;
            float length=offset.Length();
            // Anchor the unchanged part of a long stroke close to the
            // grab. A sideways nudge then bends just the local section.
            var fixedPoint=destination!=selected.Point && length>ElevationEdits.Cell
                ?Snap(selected.Point+offset*(ElevationEdits.Cell/length)):far;
            neighbors.Add(fixedPoint);
            return fixedPoint;
        }

        bool Folds(HashSet<Vector2> fixedPoints)
        {
            if(fixedPoints.Count!=2 || destination==selected.Point)return false;
            var pair=fixedPoints.ToArray();
            var first=pair[0]-selected.Point;
            var second=pair[1]-selected.Point;
            // Keep the order of points along a straight course. Corners
            // can still pivot without moving either of the neighboring pins.
            if(Vector2.Dot(first,second)>-.9f*first.Length()*second.Length())return false;
            var axis=pair[1]-pair[0];
            float along=Vector2.Dot(destination-pair[0],axis);
            return along<0 || along>axis.LengthSquared();
        }

        bool Joins(TerrainGuidePart first,TerrainGuidePart second)
        {
            if(first==second)return true;
            if(TouchesVertex(first.Edge,second.Edge))return true;
            foreach(var a in fittedParts[first])
            foreach(var b in fittedParts[second])
                if(TouchesVertex(a,b) || layout.NextGuide(a,true)?.Edge==b || layout.NextGuide(a,false)?.Edge==b)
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

    static Vector2 ClosestPoint(Vector2 point,Vector2 start,Vector2 end)
    {
        var delta=end-start;
        float length=delta.LengthSquared();
        if(length==0)return start;
        float t=Math.Clamp(Vector2.Dot(point-start,delta)/length,0,1);
        return start+delta*t;
    }
}
