using System.Numerics;

namespace StardewPBR;

// Topology lives in source pixels. A single drawn crest may move between
// many old grid cuts (and switch between front and perimeter storage).
internal sealed class CliffNetwork
{
    internal sealed record Face(Vector2[] Crest,Vector2[] Ground,Vector2[] Left,Vector2[] Right,
        Vector2[] LeftRim,Vector2[] RightRim,HashSet<CliffEdge> Owners);
    internal readonly List<TerrainGuideSegment> Links=new();
    internal readonly List<Vector2> Dots=new();
    readonly Dictionary<Vector2,List<Arm>> nodes=new();
    readonly record struct Arm(Vector2 To,CliffLine Role,TerrainGuidePart Part);

    internal CliffNetwork(ElevationEdits draft)
    {
        var crests=draft.CrestEdges.ToHashSet();
        foreach(var span in draft.Stencils)
        {
            if(span.A==span.B)continue;
            var role=span.Line==CliffLine.Single && crests.Contains(span.Edge)?CliffLine.Crest:span.Line;
            Add(span.A,span.B,role,span.Part);
        }

        // Older drafts sometimes stop one pixel short at a change of tool.
        // Bridge only mutually closest open tips. Do not move a saved vertex
        // or connect two lines merely because they pass close together.
        var tips=nodes.Where(pair=>pair.Value.Count==1).Select(pair=>pair.Key).ToHashSet();
        foreach(var p in tips.OrderBy(v=>v.X).ThenBy(v=>v.Y))
        {
            if(nodes[p].Count!=1 || Nearest(p) is not Vector2 q || Nearest(q)!=p)continue;
            var a=nodes[p][0];
            var b=nodes[q][0];
            // Keep the crest fixed at the lip, and the base at the foot.
            var owner=a.Role>b.Role?a:b;
            Links.Add(new(owner.Part,p,q,true));
            Add(p,q,owner.Role,owner.Part);
        }
        // Drawing a crest *after* its vertical side can leave a T one
        // sample short. Extend only a free side tip in its forward cone.
        foreach(var p in tips)
        {
            if(nodes[p].Count!=1 || nodes[p][0].Role!=CliffLine.Single)continue;
            var side=nodes[p][0];
            float best=0;
            Vector2 contact=default;
            for(int dx=-1;dx<=1;dx++)
            for(int dy=-1;dy<=1;dy++)
            {
                var q=p+new Vector2(dx,dy);
                if(!nodes.TryGetValue(q,out var arms) || arms.Count!=2 ||
                    arms[0].Role==CliffLine.Single || arms[0].Role!=arms[1].Role)continue;
                float score=Vector2.Dot(p-side.To,q-p)/(dx*dx+dy*dy);
                if(score<=best)continue;
                best=score;
                contact=q;
            }
            if(best<=0)continue;
            Links.Add(new(side.Part,p,contact,true));
            Add(p,contact,side.Role,side.Part);
        }
        foreach(var (p,arms) in nodes)
            if(arms.Count>2 || arms.Count==2 && arms[0].Role!=arms[1].Role)Dots.Add(p);

        Vector2? Nearest(Vector2 p)
        {
            Vector2? found=null;
            float best=3;
            var a=nodes[p][0];
            for(int dx=-1;dx<=1;dx++)
            for(int dy=-1;dy<=1;dy++)
            {
                var q=p+new Vector2(dx,dy);
                if(q==p || q==a.To || !tips.Contains(q) || nodes[q].Count!=1)continue;
                var b=nodes[q][0];
                if(a.Role==b.Role && (Vector2.Dot(p-a.To,q-p)<0 || Vector2.Dot(q-b.To,p-q)<0))continue;
                float d=dx*dx+dy*dy;
                if(d>best)continue;
                found=d==best?null:q;
                best=d;
            }
            return found;
        }
    }

    // Commit only joins made by this drag. Opening old maps, erasing
    // and changing a distant stroke must not rewrite existing guides.
    internal static ElevationEdits CommitLinks(ElevationEdits before,ElevationEdits after)
    {
        var network=new CliffNetwork(after);
        if(network.Links.Count==0)return after;
        var touched=after.Stencils.Except(before.Stencils).Where(s=>s.A!=s.B)
            .SelectMany(s=>new[]{s.A,s.B}).ToHashSet();
        var links=network.Links.Where(s=>touched.Contains(s.A) || touched.Contains(s.B))
            .Select(s=>GuideStencil.At(s.Part,s.A,s.B)).ToArray();
        return links.Length==0?after:after with {Stencils=after.Stencils.Concat(links).ToArray()};
    }

    void Add(Vector2 a,Vector2 b,CliffLine role,TerrainGuidePart part)
    {
        Link(a,b);Link(b,a);
        void Link(Vector2 p,Vector2 q)
        {
            if(!nodes.TryGetValue(p,out var arms))nodes[p]=arms=new(2);
            if(!arms.Any(arm=>arm.To==q && arm.Role==role))arms.Add(new(q,role,part));
        }
    }

    // Follow the base to its opposite end. Each end either meets the
    // crest directly (zero rise) or reaches it along a drawn side.
    internal IEnumerable<Face> Faces()
    {
        foreach(var p in Dots)
        {
            if(!Has(p,CliffLine.Toe))continue;
            var owners=new HashSet<CliffEdge>();
            var bottom=Walk(p,CliffLine.Toe,owners);
            var q=bottom[^1];
            if(q.X-p.X<ElevationEdits.Cell)continue;
            var left=Side(p,owners);
            var right=Side(q,owners);
            if(!Has(left[^1],CliffLine.Crest) || !Has(right[^1],CliffLine.Crest) ||
                right[^1].X-left[^1].X<ElevationEdits.Cell)continue;
            var top=CrestBetween(left[^1],right[^1],owners);
            if(top.Length==0)continue;
            var a=Walk(left[^1],CliffLine.Crest,owners,skip:top[1]);
            var b=Walk(right[^1],CliffLine.Crest,owners,skip:top[^2]);
            yield return new(top,bottom,left,right,a,b,owners);
        }
    }

    internal bool IsTip(Vector2 p)=>nodes.TryGetValue(p,out var arms) && arms.Count==1;

    bool Has(Vector2 p,CliffLine role)=>nodes[p].Any(arm=>arm.Role==role);

    Vector2[] Side(Vector2 foot,HashSet<CliffEdge> owners)=>Has(foot,CliffLine.Crest)?
        new[]{foot}:Walk(foot,CliffLine.Single,owners);

    // Follow connectivity rather than guessing which arm of a T is
    // the front from the direction of its first (often noisy) pixel.
    Vector2[] CrestBetween(Vector2 start,Vector2 end,HashSet<CliffEdge> owners)
    {
        var parent=new Dictionary<Vector2,(Vector2 From,CliffEdge Edge)>();
        var queue=new Queue<Vector2>();
        queue.Enqueue(start);
        while(queue.TryDequeue(out var p))
        {
            if(p==end)
            {
                var path=new List<Vector2>{end};
                while(p!=start)
                {
                    var link=parent[p];
                    owners.Add(link.Edge);
                    path.Add(p=link.From);
                }
                path.Reverse();
                return path.ToArray();
            }
            foreach(var arm in nodes[p])
                if(arm.Role==CliffLine.Crest && arm.To!=start && parent.TryAdd(arm.To,(p,arm.Part.Edge)))
                    queue.Enqueue(arm.To);
        }
        return Array.Empty<Vector2>();
    }

    Vector2[] Walk(Vector2 start,CliffLine role,HashSet<CliffEdge> owners,Vector2? skip=null)
    {
        var path=new List<Vector2>{start};
        var seen=new HashSet<Vector2>{start};
        var p=start;
        while(true)
        {
            var next=nodes[p].Where(arm=>arm.Role==role && arm.To!=skip).ToArray();
            if(next.Length!=1)break;
            var arm=next[0];
            if(!seen.Add(arm.To))break;
            owners.Add(arm.Part.Edge);
            skip=p;
            p=arm.To;
            path.Add(p);
            if(role==CliffLine.Single && Has(p,CliffLine.Crest))break;
            if(role==CliffLine.Crest && nodes[p].Count!=2)break;
        }
        return path.ToArray();
    }
}
