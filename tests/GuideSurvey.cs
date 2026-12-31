using System.Numerics;

namespace StardewPBR;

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
    static Vector2 Snap(Vector2 point)=>new(MathF.Round(point.X),MathF.Round(point.Y));
}
