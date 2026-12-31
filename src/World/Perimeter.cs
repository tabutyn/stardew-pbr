using System.Numerics;
namespace StardewPBR;

internal static class Perimeter
{
    internal static Dictionary<CliffEdge,(bool RaisedPositive,float Height)> PerimeterLevels(ElevationEdits outline)
    {
        var result=new Dictionary<CliffEdge,(bool RaisedPositive,float Height)>();
        if(outline.CrestEdges.Length==0)return result;
        var marks=outline.CrestEdges.ToHashSet();
        var sides=outline.SingleEdges.ToHashSet();
        var adjacent=sides.SelectMany(edge=>new[]{((edge.X,edge.Y),edge),(edge.Next,edge)})
            .ToLookup(pair=>pair.Item1,pair=>pair.edge);
        var levels=new Dictionary<CliffEdge,float>();
        var queue=new Queue<CliffEdge>();
        for(int i=0;i<outline.Edges.Length;i++)
        {
            var edge=outline.Edges[i];
            if(marks.Contains(edge) && outline.GuideHeight(i) is float level && levels.TryAdd(edge,level))
                queue.Enqueue(edge);
        }

        // A drawn side of a closed contour shares the nearest crest's
        // level. Separate outlines and junctions keep their own datum.
        while(queue.TryDequeue(out var edge))
        foreach(var vertex in new[]{(edge.X,edge.Y),edge.Next})
        {
            var links=adjacent[vertex];
            if(links.Count()!=2)continue;
            foreach(var next in links)
                if(levels.TryAdd(next,levels[edge]))queue.Enqueue(next);
        }
        foreach(var (edge,raised) in Orient(outline with {CrestEdges=levels.Keys.ToArray()}))
            result[edge]=(raised,levels[edge]);
        return result;
    }

    // Closed stitched outlines define the high side at every angle.
    // A ray along a cell row crosses one vertical edge per in/out change.
    internal static Dictionary<CliffEdge,bool> Orient(ElevationEdits outline)
    {
        var result=new Dictionary<CliffEdge,bool>();
        if(outline.CrestEdges.Length==0)return result;
        var closed=CliffTracing.ClosedOutlines(outline.Edges);
        var crossings=closed.Where(edge=>!edge.AlongX).ToLookup(edge=>edge.Y,edge=>edge.X);
        foreach(var edge in outline.CrestEdges.Where(closed.Contains))
        {
            var (x,y)=edge.Across;
            bool other=Inside(x,y),positive=Inside(edge.X,edge.Y);
            if(other!=positive)result[edge]=positive;
        }
        return result;

        bool Inside(int x,int y)=>(crossings[y].Count(wall=>wall<=x)&1)!=0;
    }
}
