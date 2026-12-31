namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    readonly record struct Evidence(int X,int Y,string Kind,int Weight);
    internal readonly record struct RejectedLink(int Upper,int Lower,int Requested,int Actual,int Weight,
        int X,int Y,string Source,string Reason);
    readonly List<RejectedLink> rejected=new();
    internal IReadOnlyList<RejectedLink> Rejected=>rejected;
    internal int LinkCount {get;private set;}

    // Anchor sockets first. Stable tie order follows the authored scan.
    int[] SolveLevels(List<int> areas,Dictionary<(int High,int Low,int Courses),Evidence> edges,
        bool seaBelow,HashSet<int> anchors)
    {
        LinkCount=edges.Count;
        int root=areas.Count;
        var graph=new FieldConstraints(root+1);
        var rise=graph.Rise;
        int Find(int i)=>graph.Find(i);
        foreach(int a in anchors)graph.Link(a,root,0);
        foreach(var (key,source) in edges.OrderByDescending(e=>e.Value.Weight))
        {
            var (hi,lo,count)=key;
            if(graph.Link(hi,lo,count))continue;
            rejected.Add(new(hi,lo,count,rise[hi]-rise[lo],source.Weight,source.X,source.Y,source.Kind,
                Find(hi)==Find(root)?"anchored levels":"conflicting cycle"));
        }

        var offsets=new Dictionary<int,int>();
        int fixedRoot=Find(root);
        offsets[fixedRoot]=-rise[root];
        int main=areas.Count==0?-1:areas.IndexOf(areas.Max());
        if(seaBelow && main>=0)offsets.TryAdd(Find(main),-rise[main]);
        for(int i=0;i<root;i++)
        {
            int r=Find(i);
            if(r==fixedRoot || seaBelow)continue;
            offsets[r]=Math.Max(offsets.GetValueOrDefault(r,int.MinValue),-rise[i]);
        }
        var levels=new int[root];
        for(int i=0;i<root;i++)
        {
            int r=Find(i);
            offsets.TryAdd(r,-rise[i]);
            levels[i]=rise[i]+offsets[r];
        }
        return levels;
    }
}

// Weighted union with potentials for both connected floors and walking
// routes. Reject a contradictory cycle before moving either landing.
internal sealed class FieldConstraints
{
    readonly int[] parent,size,rise;
    internal int[] Rise=>rise;

    internal FieldConstraints(int count)
    {
        parent=Enumerable.Range(0,count).ToArray();
        rise=new int[count];
        size=Enumerable.Repeat(1,count).ToArray();
    }
    internal int Find(int i)
    {
        int p=parent[i];
        if(p==i)return i;
        parent[i]=Find(p);
        rise[i]+=rise[p];
        return parent[i];
    }
    internal bool Link(int a,int b,int separation)
    {
        int hi=Find(a),lo=Find(b);
        int delta=separation-rise[a]+rise[b];
        if(hi==lo)return delta==0;
        if(size[hi]>size[lo]){(hi,lo)=(lo,hi);delta=-delta;}
        parent[hi]=lo;
        rise[hi]=delta;
        size[lo]+=size[hi];
        return true;
    }
}
