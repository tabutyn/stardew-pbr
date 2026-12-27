using System.Numerics;

namespace StardewPBR;

internal readonly record struct TerrainGuidePart(CliffEdge Edge,CliffLine Line);
internal readonly record struct TerrainGuideSegment(TerrainGuidePart Part,Vector2 A,Vector2 B,bool Exact=false);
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

    internal TerrainGuideInk(CliffLayout layout,Func<CliffEdge,float?,(Vector2 A,Vector2 B)> edgePoints,
        Func<HeightPin,Vector2> pinPoint)
    {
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
        anchorsByColumn=CrestAnchors.ToLookup(anchor=>anchor.Vertex.X);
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
            var middle=new Vector2(left+ElevationEdits.Cell*.5f,mid);
            result.Add(new(part,new(left,a),middle));
            result.Add(new(part,middle,new(left+ElevationEdits.Cell,b)));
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

    internal static bool SameLine(CliffLine a,CliffLine b)=>(a==CliffLine.Toe)==(b==CliffLine.Toe);

    internal GuideStencil[] Nudge(IReadOnlySet<CliffEdge> selected,CliffLine line,int dx,int dy)
    {
        if(dx==0 && dy==0)return Array.Empty<GuideStencil>();
        var paths=Segments.Where(path=>SameLine(path.Part.Line,line))
            .Select(path=>GuideStencil.At(path.Part,path.A,path.B)).ToArray();
        var joints=new HashSet<Vector2>();
        foreach(var path in paths)
        {
            if(path.A==path.B || !selected.Contains(path.Edge))continue;
            joints.Add(path.A);
            joints.Add(path.B);
        }

        // Replace all the ink for a touched part, including any stationary
        // pieces. Neighboring parts follow only at their shared vertices.
        var changed=paths.Where(path=>joints.Contains(path.A) || joints.Contains(path.B))
            .Select(path=>path.Part).ToHashSet();
        var move=new Vector2(dx,dy);
        return paths.Where(path=>changed.Contains(path.Part)).Select(path=>GuideStencil.At(path.Part,
            joints.Contains(path.A)?path.A+move:path.A,joints.Contains(path.B)?path.B+move:path.B)).ToArray();
    }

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

    internal static float DistanceSquared(Vector2 point,Vector2 start,Vector2 end)
    {
        var delta=end-start;
        float length=delta.LengthSquared();
        if(length==0)return Vector2.DistanceSquared(point,start);
        float t=Math.Clamp(Vector2.Dot(point-start,delta)/length,0,1);
        return Vector2.DistanceSquared(point,start+delta*t);
    }
}
