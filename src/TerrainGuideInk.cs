using System.Numerics;

namespace StardewPBR;

internal readonly record struct TerrainGuidePart(CliffEdge Edge,CliffLine Line);
internal readonly record struct TerrainGuideSegment(TerrainGuidePart Part,Vector2 A,Vector2 B);
internal readonly record struct TerrainGuidePin((int X,int Y) Cell,Vector2 Point,float Height);

internal sealed class TerrainGuideInk
{
    internal readonly TerrainGuideSegment[] Segments;
    internal readonly TerrainGuidePin[] Pins;

    internal TerrainGuideInk(CliffLayout layout,Func<CliffEdge,float?,(Vector2 A,Vector2 B)> edgePoints,
        Func<HeightPin,Vector2> pinPoint)
    {
        var result=new List<TerrainGuideSegment>();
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
            sides.Add(edge,edgePoints(edge,displayed.GuideHeight(i)));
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
        Segments=result.ToArray();
        Pins=displayed.Pins.Select(pin=>new TerrainGuidePin((pin.X,pin.Y),pinPoint(pin),pin.Height)).ToArray();

        void AddFront(CliffFront front,CliffLine line)
        {
            if(front.Anchor(line)==null)return;
            int left=front.Edge.X*ElevationEdits.Cell;
            float mid=layout.FrontRow(front,line,.5f)!.Value;
            float a=layout.FrontRow(front,line,0)!.Value;
            float b=layout.FrontRow(front,line,1)!.Value;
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
