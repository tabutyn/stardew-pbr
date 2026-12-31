using System.Numerics;

namespace StardewPBR;

// Topology lives in source pixels. A single drawn crest may move between
// many old grid cuts (and switch between front and perimeter storage).
internal sealed class CliffNetwork
{
    internal sealed record Face(Vector2[] Crest,Vector2[] Ground,Vector2[] Left,Vector2[] Right,
        Vector2[] LeftRim,Vector2[] RightRim,HashSet<CliffEdge> Owners,Vector2[][] Openings,
        Vector2[]? WestContinuation=null);
    internal readonly List<TerrainGuideSegment> Links=new();
    internal readonly List<Vector2> Dots=new();
    readonly Dictionary<Vector2,List<Arm>> nodes=new();
    internal readonly ElevationEdits Drawing;
    readonly record struct Arm(Vector2 To,CliffLine Role,TerrainGuidePart Part);

    internal CliffNetwork(ElevationEdits draft)
    {
        Drawing=draft=BaseContacts.Resolve(draft);
        var crests=draft.CrestEdges.ToHashSet();
        foreach(var span in draft.Stencils)
        {
            if(span.A==span.B)continue;
            var role=span.Line==CliffLine.Single && crests.Contains(span.Edge)?CliffLine.Crest:span.Line;
            Add(span.A,span.B,role,span.Part);
        }

        // A short straight shortcut can survive under a retraced pixel
        // edge in older drawings. At a jamb this produces a false fork
        // and hides the whole wall. Keep the recorded drawing untouched.
        foreach(var (p,arms) in nodes)
        {
            if(arms.Count<2)continue;
            for(int i=arms.Count-1;i>=0;i--)
            {
                var arm=arms[i];
                var q=arm.To;
                if(arm.Role!=CliffLine.Single || Vector2.DistanceSquared(p,q) is <=2 or >16 ||
                    !Traced(p,q))continue;
                arms.RemoveAt(i);
                nodes[q].RemoveAll(a=>a.To==p && a.Role==CliffLine.Single);
            }
        }

        bool Traced(Vector2 p,Vector2 q)
        {
            foreach(var a in nodes[p])
            {
                if(a.Role!=CliffLine.Single || Vector2.DistanceSquared(p,a.To)>2)continue;
                if(a.To==q)return true;
                // Every step must advance in the bounding box of the chord.
                var delta=Vector2.Abs(q-a.To);
                if(delta.X<=Math.Abs(q.X-p.X) && delta.Y<=Math.Abs(q.Y-p.Y) &&
                    a.To!=p && Traced(a.To,q))return true;
            }
            return false;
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
        RepairCornerFragments(tips);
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

    // A previous side snap could strand one pixel of a sloping crest
    // between its incoming arm and an existing crest/edge junction.
    // Require all three pieces, in order, rather than welding every
    // short gap (an eraser stroke must still open a line).
    void RepairCornerFragments(HashSet<Vector2> tips)
    {
        var corners=nodes.Where(n=>n.Value.Count==2 && Has(n.Key,CliffLine.Single) &&
            Has(n.Key,CliffLine.Crest)).Select(n=>n.Key).ToArray();
        foreach(var a in tips)
        {
            if(!IsTip(a))continue;
            var span=nodes[a][0];
            var b=span.To;
            if(span.Role!=CliffLine.Crest || !IsTip(b) || Vector2.DistanceSquared(a,b)>2)continue;
            bool Ahead(Vector2 delta)=>Vector2.Dot(delta,b-a)>.8f*delta.Length()*(b-a).Length() &&
                delta.LengthSquared()<=16;
            var ends=corners.Where(p=>Ahead(p-b)).Take(2).ToArray();
            if(ends.Length!=1)continue;
            var prior=tips.Where(p=>IsTip(p) && Has(p,CliffLine.Crest) &&
                Ahead(a-p) && Vector2.Dot(p-nodes[p][0].To,a-p)>0).Take(2).ToArray();
            if(prior.Length!=1)continue;
            Links.Add(new(span.Part,prior[0],a,true));
            Links.Add(new(span.Part,b,ends[0],true));
            Add(prior[0],a,span.Role,span.Part);
            Add(b,ends[0],span.Role,span.Part);
        }
    }

    // Commit only joins made by this drag. Opening old maps, erasing
    // and changing a distant stroke must not rewrite existing guides.
    internal static ElevationEdits CommitLinks(ElevationEdits before,ElevationEdits after)
    {
        var network=new CliffNetwork(after);
        after=network.Drawing;
        if(network.Links.Count==0)return after;
        var touched=after.Stencils.Except(before.Stencils).Where(s=>s.A!=s.B)
            .SelectMany(s=>new[]{s.A,s.B}).ToHashSet();
        // A corner repair can consist of two links on either side of
        // one stranded pixel. Committing half loses the other on reload.
        var joined=network.Links.Where(s=>touched.Contains(s.A) || touched.Contains(s.B))
            .Select(s=>s.Part).ToHashSet();
        var links=network.Links.Where(s=>joined.Contains(s.Part))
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

    // A drawn arch joins two pieces of the same floor. Keep the arch
    // itself as a cutout and measure the wall against the sill behind it.
    // The sill is only used for heights and never becomes editable ink.
    internal IEnumerable<Face> Faces()
    {
        var doors=new Dictionary<Vector2,(Vector2[] Frame,HashSet<CliffEdge> Parts)>();
        foreach(var foot in Dots)
        {
            if(!Has(foot,CliffLine.Toe) || !Has(foot,CliffLine.Single) || Has(foot,CliffLine.Crest))continue;
            var parts=new HashSet<CliffEdge>();
            var frame=Walk(foot,CliffLine.Single,parts);
            var other=frame[^1];
            if(other.X-foot.X<ElevationEdits.Cell || !Has(other,CliffLine.Toe) || Has(other,CliffLine.Crest) ||
                frame.Min(v=>v.Y)>Math.Min(foot.Y,other.Y)-ElevationEdits.Cell ||
                frame.Any(v=>v.Y>Math.Max(foot.Y,other.Y)+1))continue;
            doors[foot]=(frame,parts);
        }

        // Two aligned open guides can already describe the wall between
        // them. Require both measured ends to match, so a short fragment
        // cannot seize a crest from a neighboring cliff.
        var free=nodes.Where(n=>n.Value.Count==1 && n.Value[0].Role==CliffLine.Crest)
            .Select(n=>n.Key).ToLookup(p=>p.X);
        var jambs=doors.Values.SelectMany(d=>new[]{d.Frame[0],d.Frame[^1]}).ToHashSet();
        foreach(var (p,arms) in nodes)
        {
            if(arms.Count==2 && arms[0].Role==arms[1].Role || !Has(p,CliffLine.Toe) || jambs.Contains(p))continue;
            var owners=new HashSet<CliffEdge>();
            var bottom=Walk(p,CliffLine.Toe,owners).ToList();
            var frames=new List<Vector2[]>();
            for(int i=0;i<bottom.Count;i++)
            {
                if(!doors.TryGetValue(bottom[i],out var door))continue;
                var end=door.Frame[^1];
                if(i+1==bottom.Count)
                {
                    if(bottom.Contains(end))break;
                    bottom.AddRange(Walk(end,CliffLine.Toe,owners));
                }
                else if(!bottom.Contains(end))continue;
                owners.UnionWith(door.Parts);
                frames.Add(door.Frame);
            }
            var q=bottom[^1];
            if(q.X-p.X<ElevationEdits.Cell)continue;
            var left=Side(p,owners,1);
            var right=Side(q,owners,-1);
            Vector2[] top;
            if(Has(left[^1],CliffLine.Crest) && Has(right[^1],CliffLine.Crest))
                top=CrestBetween(left[^1],right[^1],owners);
            else if(frames.Count!=0)
            {
                // A doorway is useful before the artist has finished
                // the ends of the wall. Use only the continuous crest
                // directly above the arch, within the drawn floor span.
                top=Above(frames[0],left[^1].X,right[^1].X,owners);
                if(top.Length<2)continue;
                if(top[0]!=left[^1])left=new[]{new Vector2(top[0].X,p.Y),top[0]};
                if(top[^1]!=right[^1])right=new[]{new Vector2(top[^1].X,q.Y),top[^1]};
            }
            else if(IsTip(p) && IsTip(q) && q.X-p.X>=2*ElevationEdits.Cell)
            {
                var starts=free[p.X].Where(v=>p.Y-v.Y is >=2 and <=192).Take(2).ToArray();
                if(starts.Length!=1)continue;
                top=Walk(starts[0],CliffLine.Crest,owners);
                if(top[^1].X!=q.X || !IsTip(top[^1]) || q.Y-top[^1].Y is <2 or >192)continue;
                left=new[]{p,top[0]};
                right=new[]{q,top[^1]};
            }
            else continue;
            if(top.Length<2 || top[^1].X-top[0].X<ElevationEdits.Cell ||
                frames.Any(f=>f.Min(v=>v.X)<top[0].X || f.Max(v=>v.X)>top[^1].X))continue;
            var a=Has(left[^1],CliffLine.Single)?Walk(top[0],CliffLine.Crest,owners,skip:top[1]):new[]{top[0]};
            var b=Has(right[^1],CliffLine.Single)?Walk(top[^1],CliffLine.Crest,owners,skip:top[^2]):new[]{top[^1]};
            // A Base can meet the middle of a continuing side Crest.
            // Peel its nearly vertical part off the front profile for
            // the solve only. Its ink and tool type remain unchanged.
            Vector2[]? west=null;
            if(left.Length==1 && Has(p,CliffLine.Crest) && nodes[p].Count>2)
            {
                SplitReturn(ref top,ref left,false);
                if(left.Length>1)
                    west=Walk(p,CliffLine.Crest,owners,left[1],p.X-6,p.X+6);
            }
            if(right.Length==1 && Has(q,CliffLine.Crest) && nodes[q].Count>2)
                SplitReturn(ref top,ref right,true);
            if(a.Length==1)a[0]=top[0];
            if(b.Length==1)b[0]=top[^1];
            yield return new(top,bottom.ToArray(),left,right,a,b,owners,frames.ToArray(),west);
        }
    }

    static void SplitReturn(ref Vector2[] top,ref Vector2[] side,bool reverse)
    {
        var path=reverse?top.Reverse().ToArray():top;
        int end=0;
        for(int i=1;i<path.Length-1;i++)
        {
            var d=path[i]-path[0];
            if(MathF.Abs(d.X)>ElevationEdits.Cell || d.Y>1)break;
            // The last point before the diagonal turns into the front.
            if(d.Y<=-8 && MathF.Abs(d.X)<=1)end=i;
        }
        if(end==0)return;
        side=path[..(end+1)];
        top=reverse?top[..^end]:top[end..];
    }

    Vector2[] Above(Vector2[] frame,float left,float right,HashSet<CliffEdge> owners)
    {
        float x=MathF.Floor((frame[0].X+frame[^1].X)*.5f),y=frame.Min(v=>v.Y);
        Arm? across=null;
        Vector2 start=default;
        float nearest=192;
        foreach(var (p,links) in nodes)
        foreach(var link in links)
        {
            if(link.Role!=CliffLine.Crest || p.X>x || link.To.X<=x)continue;
            float gap=y-(p.Y+(link.To.Y-p.Y)*(x-p.X)/(link.To.X-p.X));
            if(gap<=0 || gap>=nearest)continue;
            nearest=gap;
            start=p;
            across=link;
        }
        if(across is not { } middle)return Array.Empty<Vector2>();
        owners.Add(middle.Part.Edge);
        // Stop at the measured sides before claiming grid cuts. A long
        // crest can continue over another independent wall.
        var path=Walk(start,CliffLine.Crest,owners,middle.To,left,right).Reverse()
            .Concat(Walk(middle.To,CliffLine.Crest,owners,start,left,right)).ToArray();
        if(path[0].X>path[^1].X)Array.Reverse(path);
        // The other end of the crest may still be the original unsplit
        // survey. Follow contiguous matching front cells up to the foot.
        var result=path.Where(v=>v.X>=left && v.X<=right).ToList();
        if(result.Count<2)return Array.Empty<Vector2>();
        var exact=Drawing.Stencils.Where(s=>s.Line==CliffLine.Crest).Select(s=>s.Edge).ToHashSet();
        var survey=Drawing.Fronts.Where(f=>f.CrestGuide.HasValue && !exact.Contains(f.Edge)).ToLookup(f=>f.Edge.X);
        Extend(-1,left);
        Extend(1,right);
        return result.ToArray();

        void Extend(int direction,float limit)
        {
            const int cell=ElevationEdits.Cell;
            var tip=direction<0?result[0]:result[^1];
            while((limit-tip.X)*direction>=cell && tip.X%cell==0)
            {
                int column=(int)tip.X/cell+(direction<0?-1:0);
                var matches=survey[column].Where(f=>MathF.Abs(f.CrestGuide!.Value-tip.Y)<=2).Take(2).ToArray();
                if(matches.Length!=1)break;
                owners.Add(matches[0].Edge);
                tip=new(tip.X+cell*direction,matches[0].CrestGuide!.Value);
                if(direction<0)result.Insert(0,tip);
                else result.Add(tip);
            }
        }
    }

    // Measure the local course over several pixels. A one-pixel stair
    // step in a parallel crest isn't an invitation to snap across it.
    internal bool AcrossCrest(Vector2 at,Vector2 tip,Vector2 approach)
    {
        if(!nodes.TryGetValue(at,out var arms))return false;
        var crest=arms.Where(a=>a.Role==CliffLine.Crest).ToArray();
        if(crest.Length!=2)return false;
        var tangent=Follow(crest[0])-Follow(crest[1]);
        if(tangent.LengthSquared()<1 || approach==Vector2.Zero)return false;
        var direction=Vector2.Normalize(approach);
        if(MathF.Abs(Vector2.Dot(direction,Vector2.Normalize(tangent)))>.88f)return false;
        var shift=at-tip;
        float forward=Vector2.Dot(shift,direction);
        return forward>=-1.5f && (shift-direction*forward).LengthSquared()<=2.25f;

        Vector2 Follow(Arm arm)
        {
            var prior=at;
            var p=arm.To;
            for(int n=1;n<5 && Vector2.DistanceSquared(at,p)<16;n++)
            {
                var next=nodes[p].Where(a=>a.Role==CliffLine.Crest && a.To!=prior).Take(2).ToArray();
                if(next.Length!=1)break;
                prior=p;
                p=next[0].To;
            }
            return p;
        }
    }

    internal bool EdgeJoint(Vector2 p)=>Has(p,CliffLine.Single) &&
        (Has(p,CliffLine.Crest) || Has(p,CliffLine.Toe));

    internal bool IsTip(Vector2 p)=>nodes.TryGetValue(p,out var arms) && arms.Count==1;

    bool Has(Vector2 p,CliffLine role)=>nodes.TryGetValue(p,out var arms) && arms.Any(arm=>arm.Role==role);

    Vector2[] Side(Vector2 foot,HashSet<CliffEdge> owners,int inward)
    {
        // A second, lower crest can start at the foot of this wall.
        // Follow the drawn side up to its lip before treating the toe
        // as a tapered tip. A doorway has no crest at its other foot.
        // A shared vertical edge may carry several shorter courses on
        // one side. Start upward at a T and pass lips facing away from
        // this wall until its own crest branches into the interior.
        var side=Walk(foot,CliffLine.Single,owners,inward:inward);
        return Has(foot,CliffLine.Crest) && !Has(side[^1],CliffLine.Crest)?new[]{foot}:side;
    }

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

    Vector2[] Walk(Vector2 start,CliffLine role,HashSet<CliffEdge> owners,Vector2? skip=null,
        float left=float.NegativeInfinity,float right=float.PositiveInfinity,int inward=0)
    {
        var path=new List<Vector2>{start};
        var seen=new HashSet<Vector2>{start};
        var p=start;
        while(true)
        {
            var next=nodes[p].Where(arm=>arm.Role==role && arm.To!=skip).ToArray();
            if(p==start && next.Length==2 && nodes[p].Count>2)
            {
                if(inward!=0)next=next.Where(a=>a.To.Y<p.Y).ToArray();
                else if(role==CliffLine.Toe)next=next.Where(a=>a.To.X>p.X).ToArray();
            }
            if(next.Length!=1)break;
            var arm=next[0];
            if(arm.To.X<left || arm.To.X>right || !seen.Add(arm.To))break;
            owners.Add(arm.Part.Edge);
            skip=p;
            p=arm.To;
            path.Add(p);
            if(role==CliffLine.Toe && nodes[p].Count>2 && Has(p,CliffLine.Single))break;
            if(role==CliffLine.Single && Has(p,CliffLine.Crest) &&
                (inward==0 || nodes[p].Count(a=>a.Role==role)<2 ||
                 nodes[p].Any(a=>a.Role==CliffLine.Crest && (a.To.X-p.X)*inward>=0)))break;
            if(role==CliffLine.Crest && nodes[p].Count!=2)break;
        }
        return path.ToArray();
    }
}
