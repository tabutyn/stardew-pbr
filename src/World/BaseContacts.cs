using System.Numerics;

namespace StardewPBR;

// Work in source pixels, not fitted grid cells. Two cells may own the
// same painted segment. Only one path should participate in the solve.
internal static class BaseContacts
{
    internal static ElevationEdits Resolve(ElevationEdits drawing)
    {
        var spans=drawing.Stencils;
        if(!spans.Any(s=>s.Line==CliffLine.Toe))return drawing;
        var sides=drawing.CrestEdges.ToHashSet();
        var crest=new Dictionary<Vector2,List<Vector2>>();
        var graph=new Dictionary<Vector2,List<int>>();
        var edges=new HashSet<Vector2>();
        var seen=new HashSet<(Vector2,Vector2)>();
        var removed=new HashSet<int>();
        Dictionary<int,GuideStencil>? replacements=null;
        for(int i=0;i<spans.Length;i++)
        {
            var s=spans[i];
            if(s.A==s.B)continue;
            if(s.Line==CliffLine.Toe)
            {
                var key=(s.AX,s.AY).CompareTo((s.BX,s.BY))<0?(s.A,s.B):(s.B,s.A);
                if(!seen.Add(key)){removed.Add(i);continue;}
                Index(graph,s.A,i);
                Index(graph,s.B,i);
            }
            else if(s.Line==CliffLine.Single && !sides.Contains(s.Edge))
            {
                edges.Add(s.A);
                edges.Add(s.B);
            }
            else
            {
                Index(crest,s.A,s.B);
                Index(crest,s.B,s.A);
            }
        }

        // Two short branches leaving the same fork and immediately
        // rejoining are one retrace, not two independent feet. Never
        // cross a real branch or a doorway to get to the other end.
        foreach(var (p,arms) in graph)
        {
            if(arms.Count<3)continue;
            var routes=new Dictionary<Vector2,List<int>>();
            foreach(int first in arms)
            {
                if(removed.Contains(first))continue;
                int i=first;
                var q=p;
                float length=0;
                var path=new List<int>();
                while(!removed.Contains(i))
                {
                    var next=Other(i,q);
                    length+=Vector2.Distance(q,next);
                    if(length>ElevationEdits.Cell*2 || next==p)break;
                    path.Add(i);
                    q=next;
                    var links=graph[q];
                    if(links.Count>2)
                    {
                        if(!routes.TryAdd(q,path))
                        {
                            var prior=routes[q];
                            bool shorter=path.Count<prior.Count;
                            removed.UnionWith(shorter?prior:path);
                            if(shorter)routes[q]=path;
                        }
                        break;
                    }
                    if(links.Count!=2 || crest.ContainsKey(q) || edges.Contains(q))break;
                    i=links[0]==i?links[1]:links[0];
                }
            }
        }

        foreach(var (p,arms) in graph)
        {
            if(arms.Count!=1 || removed.Contains(arms[0]) || edges.Contains(p))continue;
            int i=arms[0];
            var q=Other(i,p);
            // Trim the one-pixel tail past an existing contact. Keep
            // both arms of the Crest, even when it turns at the dot.
            if(crest.ContainsKey(q) && graph[q].Count==2 && Vector2.DistanceSquared(p,q)<=2)
            {
                removed.Add(i);
                continue;
            }
            if(crest.ContainsKey(p))continue;
            // Opposite pixel diagonals cross midway between their four
            // vertices. Land on the existing Crest without changing it.
            var delta=p-q;
            if(MathF.Abs(delta.X)!=1 || MathF.Abs(delta.Y)!=1)continue;
            var a=new Vector2(p.X,q.Y);
            var b=new Vector2(q.X,p.Y);
            if(!crest.TryGetValue(a,out var across) || !across.Contains(b))continue;
            var hit=across.Any(v=>v.X==a.X)?a:b;
            var s=spans[i];
            (replacements??=new())[i]=s.A==p?GuideStencil.At(s.Part,hit,q):GuideStencil.At(s.Part,q,hit);
        }
        if(removed.Count==0 && replacements==null)return drawing;
        var result=new List<GuideStencil>(spans.Length);
        for(int i=0;i<spans.Length;i++)
            if(!removed.Contains(i))result.Add(replacements?.GetValueOrDefault(i,spans[i])??spans[i]);
        // Mask empty owners, otherwise the plan grid resurrects a
        // second automatic Base in the hole left by the deleted arc.
        var owners=result.Select(s=>s.Part).ToHashSet();
        foreach(int i in removed)
            if(owners.Add(spans[i].Part))result.Add(GuideStencil.At(spans[i].Part,spans[i].A,spans[i].A));
        return drawing with {Stencils=result.ToArray()};

        Vector2 Other(int i,Vector2 p)=>spans[i].A==p?spans[i].B:spans[i].A;
        static void Index<T>(Dictionary<Vector2,List<T>> map,Vector2 p,T v)
        {
            if(!map.TryGetValue(p,out var arms))map[p]=arms=new(2);
            arms.Add(v);
        }
    }
}
