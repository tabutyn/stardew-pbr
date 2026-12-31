namespace StardewPBR;

internal static class CliffTracing
{
    const int Cell=ElevationEdits.Cell;
    // Reject one-cell rings and tiny branches in fitted geometry. Bigger
    // closed outlines still describe a plateau; saved guides stay editable.
    internal static void Trim(HashSet<CliffEdge> cuts,Func<CliffEdge,int> priority)
    {
        foreach(var edge in cuts.Where(e=>e.AlongX).OrderBy(e=>e.Y).ThenBy(e=>e.X).ToArray())
        {
            var square=new[]{edge,new CliffEdge(edge.X+1,edge.Y,false),
                new CliffEdge(edge.X,edge.Y+1,true),new CliffEdge(edge.X,edge.Y,false)};
            if(square.All(cuts.Contains))
                cuts.Remove(square.OrderBy(priority).ThenBy(e=>e.Y).ThenBy(e=>e.X).First());
        }
        var incident=new Dictionary<(int,int),List<CliffEdge>>();
        foreach(var edge in cuts)
        {
            Link((edge.X,edge.Y),edge);
            Link(edge.Next,edge);
        }
        foreach(var (tip,neighbors) in incident.OrderBy(p=>p.Key))
        {
            if(neighbors.Count!=1)continue;
            var stem=neighbors[0];
            if(priority(stem)>=3)continue;
            var joint=Other(stem,tip);
            var links=incident[joint];
            if(links.Count>=3){cuts.Remove(stem);continue;}
            if(links.Count!=2)continue;
            var second=links[0]==stem?links[1]:links[0];
            if(priority(second)>=2 || incident[Other(second,joint)].Count<3)continue;
            cuts.Remove(stem);cuts.Remove(second);
        }
        void Link((int,int) point,CliffEdge edge)
        {
            if(!incident.TryGetValue(point,out var group))incident[point]=group=new();
            group.Add(edge);
        }
        static (int,int) Other(CliffEdge edge,(int,int) point)=>(edge.X,edge.Y)==point?edge.Next:(edge.X,edge.Y);
    }

    // A grid edge can cut the surface only when it belongs to a circuit.
    // Run depth-first iteratively so long imported outlines are safe too.
    internal static HashSet<CliffEdge> ClosedOutlines(IEnumerable<CliffEdge> edges)
    {
        var solid=edges.ToHashSet();
        var graph=new Dictionary<(int X,int Y),List<CliffEdge>>();
        foreach(var edge in solid)
        {
            Link((edge.X,edge.Y),edge);
            Link(edge.Next,edge);
        }
        var depth=new Dictionary<(int,int),int>();
        var low=new Dictionary<(int,int),int>();
        var stack=new Stack<((int X,int Y) At,CliffEdge? From,int Next)>();
        int clock=0;
        foreach(var root in graph.Keys)
        {
            if(depth.ContainsKey(root))continue;
            Visit(root,null);
            while(stack.TryPop(out var visit))
            {
                var (point,from,next)=visit;
                if(next==graph[point].Count)
                {
                    if(from is not CliffEdge parentEdge)continue;
                    var parent=Other(parentEdge,point);
                    if(low[point]>depth[parent])solid.Remove(parentEdge);
                    low[parent]=Math.Min(low[parent],low[point]);
                    continue;
                }
                var edge=graph[point][next];
                stack.Push((point,from,next+1));
                if(edge==from)continue;
                var other=Other(edge,point);
                if(depth.TryGetValue(other,out int prior))low[point]=Math.Min(low[point],prior);
                else Visit(other,edge);
            }
        }
        return solid;

        void Visit((int,int) point,CliffEdge? from)
        {
            depth[point]=low[point]=clock++;
            stack.Push((point,from,0));
        }
        void Link((int,int) point,CliffEdge edge)
        {
            if(!graph.TryGetValue(point,out var incident))graph[point]=incident=new();
            incident.Add(edge);
        }
        static (int,int) Other(CliffEdge edge,(int,int) point)=>(edge.X,edge.Y)==point?edge.Next:(edge.X,edge.Y);
    }
}
