namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    readonly record struct Evidence(int X,int Y,string Kind,int Weight,int End=0,int Dx=0);
    readonly List<Evidence> localContacts=new();
    internal IEnumerable<(int Link,Port High,Port Low)> LandingPorts()
    {
        int start=0;
        for(int j=0;j<rejected.Count;j++)
        {
            var link=rejected[j];
            for(int k=0;k<link.Count;k++)
            {
                var e=localContacts[start++];
                // A cross-arm vote has no single pair of opposing tile edges.
                if(e.Kind is "stairs" or "cross-arm")continue;
                var (high,low)=Ports(e);
                yield return (j,high,low);
            }
        }
    }

    // Direction is from the structural frame into the adjacent ground.
    // Use both vertices of each of its 16 texels, including bevels.
    internal readonly record struct Port(int X,int Y,int Dx,int Dy)
    {
        internal int Px=>16*(X+Math.Max(0,Dx));
        internal int Py=>16*(Y+Math.Max(0,Dy));
        internal (int X,int Y) Vertex(int u)=>(Px+(Dx==0?u:0),Py+(Dy==0?u:0));
        internal (float A,float B) Edge(SpriteLandscape land,int u,bool outside)
        {
            var (x,y)=Vertex(u);
            int dx=outside?-Dx:Dx,dy=outside?-Dy:Dy;
            var c=land.Socket(x-Math.Max(0,dx),y-Math.Max(0,dy));
            return dx>0?(c.B,c.C):dx<0?(c.A,c.D):dy>0?(c.D,c.C):(c.A,c.B);
        }
        internal (float A,float B) Landing(SpriteLandscape land,int u,TerrainSpriteMap map)
        {
            var surface=Edge(land,u,false);
            var p=land.At(X,Y);
            // The last column of a diagonal can show the bed while the
            // field beside it sits on the stone above. Honor the same
            // return as PlaceReturn, including edited or recessed tiles.
            if(p.Asset is {Boundary:not null} tile && surface.A==surface.B &&
                surface.A<p.Mount+tile.Maximum && (Dx!=0 || land.ReturnAt(X,Y)==null) &&
                !map.HasAssignment(X,Y) && TerrainCatalog.UpperRail(tile,Dx,Dy,u))
            {
                float high=p.Mount+tile.Maximum;
                return (high,high);
            }
            return surface;
        }
        internal float Gap(SpriteLandscape land)
        {
            float gap=0;
            for(int u=0;u<16;u++)
            {
                var a=Edge(land,u,false);
                var b=Edge(land,u,true);
                gap=Math.Max(gap,Math.Max(Math.Abs(a.A-b.A),Math.Abs(a.B-b.B)));
            }
            return gap;
        }
    }
    static (Port High,Port Low) Ports(Evidence e)=>e.End!=0?
        (new(e.X,e.Y,0,-1),new(e.X,e.End-1,0,1)):
        e.Dx!=0?(new(e.X,e.Y,e.Dx,0),new(e.X,e.Y,-e.Dx,0)):
        (new(e.X,e.Y,0,1),new(e.X,e.Y,0,-1));
    internal readonly record struct RejectedLink(int Upper,int Lower,int Requested,int Actual,int Weight,
        int X,int Y,string Source,string Reason,int Count);
    readonly List<RejectedLink> rejected=new();
    internal IReadOnlyList<RejectedLink> Rejected=>rejected;
    internal int LinkCount {get;private set;}

    // Anchor sockets first. Stable tie order follows the authored scan.
    int[] SolveLevels(List<int> areas,Dictionary<(int High,int Low,int Courses),List<Evidence>> edges,
        bool seaBelow,HashSet<int> anchors)
    {
        LinkCount=edges.Count;
        int root=areas.Count;
        var graph=new FieldConstraints(root+1);
        var rise=graph.Rise;
        int Find(int i)=>graph.Find(i);
        foreach(int a in anchors)graph.Link(a,root,0);
        // When two fields meet at different elevations, prefer a rise
        // corroborated by a complete intervening landing. A long stretch
        // of lower wall may meet the sloped end of the same ground.
        bool ViaLanding((int High,int Low,int Courses) edge)=>
            edge.Courses>1 && edges.Keys.Any(other=>other.High==edge.High && other.Low==edge.Low &&
                other.Courses!=edge.Courses) && edges.Any(first=>first.Key.High==edge.High &&
                first.Value.Any(p=>p.End!=0) &&
                edges.TryGetValue((first.Key.Low,edge.Low,edge.Courses-first.Key.Courses),out var second) &&
                second.Any(p=>p.End!=0));
        // A side sprite has both one- and two-storey profiles. Repeating
        // that same flexible rim cannot outvote a measured double wall.
        bool FlexibleRim((int High,int Low,int Courses) key,List<Evidence> samples)=>
            key.Courses==1 && samples.All(s=>s.End==0 && s.Kind!="stairs") &&
            edges.TryGetValue((key.High,key.Low,2),out var doubleWall) && doubleWall.Any(s=>s.End!=0);
        var ranked=edges.Select(e=>(e.Key,Sources:e.Value,Weight:e.Value.Sum(s=>s.Weight)))
            .OrderByDescending(e=>e.Sources.Any(s=>s.Kind=="stairs"))
            .ThenByDescending(e=>ViaLanding(e.Key))
            .ThenBy(e=>FlexibleRim(e.Key,e.Sources)).ThenByDescending(e=>e.Weight);
        foreach(var (key,sources,weight) in ranked)
        {
            var (hi,lo,count)=key;
            if(graph.Link(hi,lo,count))continue;
            var source=sources[0];
            localContacts.AddRange(sources);
            rejected.Add(new(hi,lo,count,rise[hi]-rise[lo],weight,source.X,source.Y,source.Kind,
                Find(hi)==Find(root)?"anchored levels":"conflicting cycle",sources.Count));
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
