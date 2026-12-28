using System.Numerics;

namespace StardewPBR;

internal static class CrestSketch
{
    const float RedrawReach=6;
    internal static Dictionary<CliffEdge,float> Trace(IReadOnlyList<Vector2> points,float height,
        TerrainGuideInk guides,IReadOnlySet<CliffEdge> existing)
    {
        var added=new Dictionary<CliffEdge,float>();
        if(points.Count<2)return added;
        const int cell=ElevationEdits.Cell;
        var anchors=new TerrainCrestAnchor?[points.Count];
        for(int i=0;i<points.Count;i++)anchors[i]=guides.NearestCrest(points[i]);

        // A bridge takes its datum from the outlines it touches. An
        // unattached stroke uses the selected height through its length.
        var levels=new float[points.Count];
        int last=-1;
        for(int i=0;i<anchors.Length;i++)
        {
            if(anchors[i] is not { } anchor)continue;
            if(last<0)
            {
                for(int j=0;j<=i;j++)
                {
                    float t=i==0?1:j/(float)i;
                    levels[j]=height+(anchor.Height-height)*t;
                }
            }
            else
                for(int j=last+1;j<=i;j++)
                    levels[j]=levels[last]+(anchor.Height-levels[last])*(j-last)/(i-last);
            last=i;
        }
        if(last<0)Array.Fill(levels,height);
        else
            for(int j=last+1;j<levels.Length;j++)
                levels[j]=levels[last]+(height-levels[last])*(j-last)/(levels.Length-1-last);

        var prior=Vertex(0);
        for(int i=1;i<points.Count;i++)
        {
            var next=Vertex(i);
            foreach(var edge in CliffEdge.Trace(prior,next))
                if(!existing.Contains(edge))added.TryAdd(edge,(levels[i-1]+levels[i])*.5f);
            prior=next;
        }
        return added;

        (int X,int Y) Vertex(int i)=>anchors[i]?.Vertex??
            ((int)MathF.Round(points[i].X/cell),(int)MathF.Round((points[i].Y+levels[i])/cell));
    }

    internal static ElevationEdits DrawGesture(ElevationEdits draft,List<Vector2> points,
        Func<ElevationEdits,IReadOnlyList<Vector2>,ElevationEdits> draw)
    {
        if(points.Count<2)return draft;
        // Only split after a sustained, deliberate return along the same
        // corridor. A one-pixel wobble cannot finalize an earlier preview.
        var corners=CliffStroke.Corners(points);
        int start=0;
        for(int i=1;i+1<corners.Count;i++)
        {
            int turn=corners[i],end=corners[i+1];
            var delta=points[end]-points[turn];
            if(delta.LengthSquared()<9)continue;
            var step=Vector2.Normalize(delta);
            // A short jog at a corner can contain individual opposing
            // steps. Check the incoming course before examining raw pixels.
            int prior=i-1;
            while(prior>0 && Vector2.DistanceSquared(points[turn],points[corners[prior]])<=16)prior--;
            var incoming=points[turn]-points[corners[prior]];
            if(Vector2.Dot(step,incoming)>=-.55f*incoming.Length())continue;
            var leg=points.GetRange(start,turn-start+1);
            if(!DoublesBack(leg,points[turn]+step*3))continue;
            draft=draw(draft,leg);
            start=turn;
        }
        return draw(draft,start==0?points:points.GetRange(start,points.Count-start));
    }

    internal static bool DoublesBack(IReadOnlyList<Vector2> stroke,Vector2 point)
    {
        if(stroke.Count<3)return false;
        var step=point-stroke[^1];
        float length=step.Length();
        if(length==0)return false;
        float reach=0;
        const int cell=ElevationEdits.Cell;
        for(int i=stroke.Count-1;i>0 && reach<=3*cell;i--)
        {
            var a=stroke[i-1];
            var b=stroke[i];
            var run=b-a;
            float span=run.Length();
            reach+=span;
            if(Vector2.Dot(step,run)>=-.65f*length*span)continue;
            float along=Vector2.Dot(point-a,run);
            if(along<0 || along>run.LengthSquared())continue;
            if(TerrainGuideInk.DistanceSquared(point,a,b)<=cell*cell)
            {
                // Sideways jitter on a straight drag is not a return pass.
                // The pointer must backtrack along the run itself.
                return !CliffContours.NarrowRun(stroke,point,out _);
            }
        }
        return false;
    }

    internal static ElevationEdits DrawStencil(ElevationEdits draft,IReadOnlyList<Vector2> points,float height,
        TerrainGuideInk guides,IReadOnlySet<CliffEdge> existing,CliffLine role,Func<int,int,bool>? rock=null)
    {
        if(points.Count<2)return draft;
        var axis=CliffContours.RunAxis(points);
        var nearby=guides.Segments.Where(path=>path.A!=path.B && TerrainGuideInk.SameLine(role,path.Part.Line))
            .ToLookup(path=>Bucket((path.A+path.B)*.5f));
        // Crest and Edge can share the same kind of plan cut. Only a
        // deliberate trace directly along the other line can retype it.
        // A last pixel parallel to a corner is still an attachment.
        bool retrace=Vector2.DistanceSquared(points[0],points[^1])>=9 &&
            Enumerable.Range(0,points.Count-1).All(i=>
                Candidates(i).Any(g=>g.Part.Line==CliffLine.Single && guides.Line(g.Part)!=role &&
                    TerrainGuideInk.DistanceSquared(points[i],g.A,g.B)<.01f &&
                    TerrainGuideInk.DistanceSquared(points[i+1],g.A,g.B)<.01f));
        var original=draft;
        var stroke=points;
        var (firstJoint,lastJoint)=retrace?default:Junctions(points,guides,role,axis);
        points=SnapEnds(points,axis,firstJoint,lastJoint);
        var owners=new TerrainGuideSegment?[points.Count-1];
        for(int i=0;i<owners.Length;i++)
            if(points[i]!=points[i+1])owners[i]=Nearby(Candidates(i),points[i],points[i+1]);

        // A fitted cut may have moved away from its source cell. Both
        // coordinates remain occupied, including the saved ink at the source.
        existing=existing.Union(draft.Edges).ToHashSet();
        var added=new Dictionary<CliffEdge,float>();
        if(role!=CliffLine.Toe)
        {
            // Trace into the plan only where the stroke leaves existing ink.
            // Reusing an existing cut must not leave a second grid cut.
            for(int first=0;first<owners.Length;)
            {
                if(owners[first].HasValue){first++;continue;}
                int end=first+1;
                while(end<owners.Length && !owners[end].HasValue)end++;
                var gap=points.Skip(first).Take(end-first+1).ToArray();
                var edges=Trace(gap,height,guides,existing);
                // Previous edits can leave an entire run masked out with
                // zero-length stencils. They still own the underlying cuts.
                // Reclaim those cuts if there is no visible ink to trace.
                if(edges.Count==0 && first==0 && end==owners.Length)
                {
                    var hidden=draft.Stencils.Where(p=>p.Line==CliffLine.Single && p.A==p.B &&
                        guides.Line(p.Part)==role).Select(p=>p.Edge).ToHashSet();
                    hidden.ExceptWith(draft.Stencils.Where(p=>p.A!=p.B).Select(p=>p.Edge));
                    if(hidden.Count>0)
                        edges=Trace(gap,height,guides,existing.Except(hidden).ToHashSet());
                }
                if(edges.Count==0 && first==0 && end==owners.Length)
                {
                    var delta=gap[^1]-gap[0];
                    if(delta!=Vector2.Zero && NearEnd(Candidates(first),gap[0])==null)
                    {
                        const int cell=ElevationEdits.Cell;
                        var edge=new CliffEdge((int)MathF.Round(gap[0].X/cell),
                            (int)MathF.Round((gap[0].Y+height)/cell),Math.Abs(delta.X)>=Math.Abs(delta.Y));
                        // A tip can land on an occupied plan cut at a
                        // different height. Give this independent segment
                        // its own handle instead of dropping the gesture.
                        for(int offset=0;offset<=cell;offset++)
                        {
                            var free=edge with {Y=edge.Y+offset};
                            if(existing.Contains(free))continue;
                            edges.Add(free,height+offset*cell);
                            break;
                        }
                    }
                }
                var fresh=edges.Select(pair=>Path(pair.Key,pair.Value)).ToArray();
                var neighbor=first>0?owners[first-1]:end<owners.Length?owners[end]:null;
                for(int i=first;i<end;i++)
                {
                    var mid=(points[i]+points[i+1])*.5f;
                    owners[i]=fresh.Length!=0?fresh.MinBy(path=>TerrainGuideInk.DistanceSquared(mid,path.A,path.B)):
                        NearEnd(Candidates(i),mid)??neighbor;
                }
                foreach(var (edge,level) in edges)added.TryAdd(edge,level);
                first=end;
            }
            JoinOpenEnds();
        }

        var pieces=new List<GuideStencil>();
        for(int i=0;i<owners.Length;i++)
        {
            if(owners[i] is not { } owner)continue;
            var piece=GuideStencil.At(owner.Part,points[i],points[i+1]);
            if(piece.A!=piece.B)pieces.Add(piece);
        }
        if(pieces.Count==0)return draft;

        // Splicing can add the untouched tails of old guides. Only the
        // parts receiving the new stroke take the selected outline type.
        var painted=pieces.Where(piece=>piece.Line==CliffLine.Single).Select(piece=>piece.Edge).ToHashSet();
        var replaced=pieces.Select(piece=>piece.Part).ToHashSet();
        if(role!=CliffLine.Toe)
        {
            var obsolete=role==CliffLine.Crest?guides.Segments.Where(path=>path.A!=path.B &&
                guides.Line(path.Part)==CliffLine.Single && !replaced.Contains(path.Part)).ToArray():null;
            // The height fit hides some grid connectors. Capture those
            // as blank ink where we trace, so refitting the wall cannot
            // expose the connector as a spur next to the new contour.
            var visible=guides.Segments.Select(s=>s.Part.Edge).ToHashSet();
            var hiddenCuts=draft.CrestEdges.Where(edge=>!visible.Contains(edge)).ToHashSet();
            hiddenCuts.ExceptWith(draft.Stencils.Select(s=>s.Edge));
            var hiddenPaths=Enumerable.Range(0,draft.Edges.Length)
                .Where(i=>role==CliffLine.Crest && hiddenCuts.Contains(draft.Edges[i]))
                .Select(i=>Path(draft.Edges[i],draft.GuideHeight(i)??0));
            var removed=Splice(pieces,guides.Segments.Where(path=>!AtJunction(path) &&
                (guides.Line(path.Part)==role || replaced.Contains(path.Part))),axis,obsolete,AtJunction,hiddenPaths);
            if(removed.Count!=0)draft=draft.EraseInk(removed,new HashSet<(int,int)>());
        }
        if(role==CliffLine.Crest)
            draft=DropReplacedFronts(draft,pieces,CliffLine.Crest);
        var drawn=pieces.Select(piece=>piece.Part).ToHashSet();
        foreach(var (edge,level) in added)
        {
            var path=Path(edge,level);
            if(!drawn.Contains(path.Part))pieces.Add(GuideStencil.At(path.Part,path.A,path.A));
        }
        var edited=draft.JoinCrest(added,role==CliffLine.Crest,painted).WithStencil(pieces);
        // An exact stroke over a surveyed crest now supplies that section's
        // contour to the height solver. Survey imports themselves stay neutral.
        if(role==CliffLine.Crest)
        {
            var latest=edited.Stencils.Where(piece=>piece.Line==CliffLine.Crest && piece.AX!=piece.BX)
                .ToLookup(piece=>piece.Edge);
            edited=edited with {
                NativeGuides=edited.NativeGuides.Where(edge=>
                    !replaced.Contains(new(edge,CliffLine.Crest)) && !painted.Contains(edge)).ToArray(),
                Fronts=edited.Fronts.Select(front=>UpdateRow(front)).ToArray()
            };

            CliffFront UpdateRow(CliffFront front)
            {
                if(!replaced.Contains(new(front.Edge,CliffLine.Crest)) || !latest.Contains(front.Edge))return front;
                float x=(front.Edge.X+.5f)*ElevationEdits.Cell;
                return CliffLayout.ExactRow(latest[front.Edge],x) is float row?
                    front with {Crest=row,CrestDrawn=true,CrestSnap=false,CrestNudge=0}:front;
            }
        }
        var joined=FollowJunctions(original,AddJunctions(edited,guides,firstJoint,lastJoint),guides,stroke,role);
        return role==CliffLine.Single?joined.StepNewEdges(original,rock):joined;

        bool AtJunction(TerrainGuideSegment path)=>firstJoint?.Guide.Part==path.Part || lastJoint?.Guide.Part==path.Part;

        void JoinOpenEnds()
        {
            var tips=guides.OpenCrests().ToLookup(anchor=>anchor.Source);
            for(int i=1;i<owners.Length;i++)
            {
                if(owners[i-1] is not { } head || owners[i] is not { } tail || head.Part.Edge==tail.Part.Edge)continue;
                var joint=points[i];
                foreach(var a in tips[head.Part.Edge])
                foreach(var b in tips[tail.Part.Edge])
                {
                    int cells=Math.Abs(a.Vertex.X-b.Vertex.X)+Math.Abs(a.Vertex.Y-b.Vertex.Y);
                    if(cells is <1 or >2 ||
                        Vector2.DistanceSquared(a.Point,joint)>4 || Vector2.DistanceSquared(b.Point,joint)>4 ||
                        Vector2.Dot(a.Point-points[i-1],joint-points[i-1])<=0 ||
                        Vector2.Dot(points[i+1]-b.Point,points[i+1]-joint)<=0)continue;
                    foreach(var edge in CliffEdge.Trace(a.Vertex,b.Vertex))
                        if(!existing.Contains(edge))added.TryAdd(edge,(a.Height+b.Height)*.5f);
                }
            }
        }

        IEnumerable<TerrainGuideSegment> Candidates(int i)
        {
            var (x,y)=Bucket((points[i]+points[i+1])*.5f);
            for(int row=y-1;row<=y+1;row++)
            for(int column=x-1;column<=x+1;column++)
            foreach(var guide in nearby[(column,row)])yield return guide;
        }

        static (int X,int Y) Bucket(Vector2 point)=>((int)MathF.Floor(point.X/8),(int)MathF.Floor(point.Y/8));

        static TerrainGuideSegment Path(CliffEdge edge,float level)
        {
            const int cell=ElevationEdits.Cell;
            var start=new Vector2(edge.X*cell,edge.Y*cell-level);
            return new(new(edge,CliffLine.Single),start,new(edge.Next.X*cell,edge.Next.Y*cell-level));
        }

        TerrainGuideSegment? NearEnd(IEnumerable<TerrainGuideSegment> paths,Vector2 point)
        {
            TerrainGuideSegment? closest=null;
            float distance=RedrawReach*RedrawReach;
            foreach(var path in paths)
            {
                if(guides.Line(path.Part)!=role || AtJunction(path) || path.A==path.B)continue;
                float d=Math.Min(Vector2.DistanceSquared(point,path.A),Vector2.DistanceSquared(point,path.B));
                if(d>=distance)continue;
                distance=d;
                closest=path;
            }
            return closest;
        }

        TerrainGuideSegment? Nearby(IEnumerable<TerrainGuideSegment> paths,Vector2 a,Vector2 b)
        {
            var direction=Vector2.Normalize(b-a);
            var middle=(a+b)*.5f;
            TerrainGuideSegment? best=null;
            float distance=RedrawReach*RedrawReach;
            foreach(var candidate in paths)
            {
                if(AtJunction(candidate))continue;
                bool same=guides.Line(candidate.Part)==role;
                if(!same && (!retrace || candidate.Part.Line!=CliffLine.Single))continue;
                var segment=candidate.B-candidate.A;
                if(segment==Vector2.Zero || Math.Abs(Vector2.Dot(direction,Vector2.Normalize(segment)))<(same?.65f:.9f))continue;
                // Stay on the existing stroke when the new gesture follows
                // it. End-on contact is left to the outline join.
                float t=Vector2.Dot(middle-candidate.A,segment)/segment.LengthSquared();
                if(t<0 || t>1)continue;
                float d=Vector2.DistanceSquared(middle,candidate.A+segment*t);
                if(d>=distance)continue;
                distance=d;
                best=candidate;
            }
            return best;
        }
    }

    internal static ElevationEdits TraceBase(ElevationEdits original,IReadOnlyList<Vector2> points,
        float height,float zScale,TerrainGuideInk ink,Func<int,int,bool> stone,bool snap)
    {
        if(points.Count<2)return original;
        points=ink.ExtendBase(points,stone);
        var stroke=points;
        var axis=CliffContours.RunAxis(points);
        var (firstJoint,lastJoint)=Junctions(points,ink,CliffLine.Toe,axis);
        points=SnapEnds(points,axis,firstJoint,lastJoint);
        const int cell=ElevationEdits.Cell;
        var rows=new Dictionary<int,float>();
        for(int i=1;i<points.Count;i++)
        {
            var from=points[i-1];
            var to=points[i];
            float left=Math.Min(from.X,to.X),right=Math.Max(from.X,to.X);
            int first=(int)MathF.Floor(left/cell);
            // The contact at an exact column boundary belongs to the
            // segment reaching it. Do not invent a base past that tip.
            int last=Math.Max(first,(int)MathF.Ceiling(right/cell)-1);
            for(int col=first;col<=last;col++)
            {
                float x=(col+.5f)*cell;
                float t=from.X==to.X?1:Math.Clamp((x-from.X)/(to.X-from.X),0,1);
                rows[col]=from.Y+(to.Y-from.Y)*t;
            }
        }

        var course=CliffTracing.Fit(rows,CliffLine.Toe,stone,snap,radius:CliffContours.SnapRadius);
        var marks=new Dictionary<CliffEdge,CliffFront>();
        int? priorRow=null;
        foreach(var sample in course)
        {
            var key=CliffEdge.StrokeVertex(sample.Column*cell,sample.Row,height,
                priorRow.HasValue?(sample.Column,priorRow.Value):null);
            var edge=new CliffEdge(sample.Column,key.Y,true);
            marks.Add(edge,CliffFront.Trace(edge,CliffLine.Toe,sample.Row,
                sample.Fitted?(int)MathF.Round(sample.Row):null));
            priorRow=key.Y;
        }

        var edited=new HashSet<CliffEdge>();
        var draft=original.WithCliffStroke(marks.Keys,height,marks,zScale:zScale,editedFronts:edited);
        var drawn=DrawBase(draft,points,ink,CliffLayout.Fit(draft,zScale),edited);
        // Vertical drags along a column boundary sometimes reserve a
        // neighboring front without painting any of its pixels. Do not
        // let that unused cell draw a new default Base on rebuild.
        var old=original.Fronts.Where(f=>f.ToeDrawn).Select(f=>f.Edge).ToHashSet();
        var exact=drawn.Stencils.Where(s=>s.Line==CliffLine.Toe && s.A!=s.B).Select(s=>s.Edge).ToHashSet();
        var unused=edited.Where(e=>!old.Contains(e) && !exact.Contains(e))
            .Select(e=>new TerrainGuidePart(e,CliffLine.Toe)).ToHashSet();
        if(unused.Count!=0)drawn=drawn.EraseInk(unused,new HashSet<(int,int)>());
        return BaseContacts.Resolve(FollowJunctions(original,AddJunctions(drawn,ink,firstJoint,lastJoint),
            ink,stroke,CliffLine.Toe));
    }

    internal static ElevationEdits DrawBase(ElevationEdits draft,IReadOnlyList<Vector2> points,
        TerrainGuideInk guides,CliffLayout layout,IReadOnlySet<CliffEdge> edited)
    {
        if(points.Count<2)return draft;
        var sections=layout.Edits.Fronts.Where(front=>front.ToeGuide.HasValue)
            .Select(front=>(Front:front,Source:layout.Source(front.Edge)))
            .Where(section=>edited.Contains(section.Source) || layout.Coincident(section.Source).Any(edited.Contains))
            .ToArray();
        if(sections.Length==0)return draft;
        var columns=sections.ToLookup(section=>section.Front.Edge.X);
        var pieces=new List<GuideStencil>();
        for(int i=1;i<points.Count;i++)
        {
            if(points[i-1]==points[i])continue;
            var mid=(points[i-1]+points[i])*.5f;
            int column=(int)MathF.Floor(mid.X/ElevationEdits.Cell);
            var options=columns.Contains(column)?columns[column]:sections;
            // Each segment belongs to the base section this gesture
            // edited. Vertical and steep pieces use the same rule.
            var section=options.MinBy(item=>Math.Abs(item.Front.Edge.X-column)*ElevationEdits.Cell+
                MathF.Abs(item.Front.ToeGuide!.Value-mid.Y));
            var piece=GuideStencil.At(new(section.Source,CliffLine.Toe),points[i-1],points[i]);
            if(piece.A!=piece.B)pieces.Add(piece);
        }
        if(pieces.Count==0)return draft;
        Splice(pieces,guides.Segments.Where(path=>path.Part.Line==CliffLine.Toe),CliffContours.RunAxis(points),
            protectedTips:guides.Connections.Dots);
        return DropReplacedFronts(draft,pieces,CliffLine.Toe).WithStencil(pieces);
    }

    static ElevationEdits DropReplacedFronts(ElevationEdits draft,List<GuideStencil> pieces,CliffLine role)
    {
        // A fully replaced front guide needs to disappear from the wall
        // fit too. Keep the other guide of a pair.
        var removed=pieces.Where(piece=>piece.Line==role && piece.A==piece.B).Select(piece=>piece.Part).ToHashSet();
        if(removed.Count==0)return draft;
        pieces.RemoveAll(piece=>removed.Contains(piece.Part));
        return draft.EraseInk(removed,new HashSet<(int,int)>());
    }

    static IReadOnlyList<Vector2> SnapEnds(IReadOnlyList<Vector2> points,Vector2? axis,Junction? firstJoint,Junction? lastJoint)
    {
        if(firstJoint.HasValue || lastJoint.HasValue)
        {
            // A contact may lie a few samples inside the stroke. Trim
            // the overshoot instead of folding the end back over itself.
            int first=0,last=points.Count-1;
            if(firstJoint is { } start)
                while(first+1<last && Passed(start.Point,first,1))first++;
            if(lastJoint is { } end)
                while(last-1>first && Passed(end.Point,last,-1))last--;
            var snapped=points.Skip(first).Take(last-first+1).ToArray();
            if(firstJoint is { } a)Approach(0,1,a.Point);
            if(lastJoint is { } b)Approach(snapped.Length-1,-1,b.Point);
            return snapped;

            // Spread a sideways snap over the final few samples. A jump
            // only at the last vertex can double back or cross the branch
            // that this arm is supposed to meet at the dot.
            void Approach(int end,int step,Vector2 target)
            {
                var original=snapped[end];
                snapped[end]=target;
                if(original==target || snapped.Length<4)return;
                int count=Math.Min(4,(snapped.Length-1)/2);
                var anchor=snapped[end+step*count];
                if(Vector2.DistanceSquared(anchor,target)>36)return;
                for(int n=1;n<count;n++)
                {
                    float t=n/(float)count;
                    var at=Vector2.Lerp(target,anchor,t);
                    // Keep the last steps aligned with the approach axis.
                    // The lateral correction has to finish before reaching
                    // the other arm at a tight inside corner.
                    var delta=Vector2.Abs(anchor-target);
                    if(delta.Y>delta.X)at.X=target.X+(at.X-target.X)*t;
                    if(delta.X>delta.Y)at.Y=target.Y+(at.Y-target.Y)*t;
                    snapped[end+step*n]=new(MathF.Round(at.X),MathF.Round(at.Y));
                }
            }

            bool Passed(Vector2 joint,int i,int step)
            {
                var next=points[i+step];
                return Vector2.DistanceSquared(next,joint)<=ElevationEdits.Cell*ElevationEdits.Cell &&
                    Vector2.Dot(next-joint,axis*step??(next-points[i]))<=0;
            }
        }
        return points;
    }

    static Vector2 EndDirection(IReadOnlyList<Vector2> points,int end,int step)
    {
        int i=end+step;
        while(i>0 && i<points.Count-1 && Vector2.DistanceSquared(points[i],points[end])<16)i+=step;
        return points[end]-points[i];
    }

    readonly record struct Junction(TerrainGuideSegment Guide,Vector2 Point);

    static (Junction? First,Junction? Last) Junctions(IReadOnlyList<Vector2> points,TerrainGuideInk ink,CliffLine line,Vector2? axis)
    {
        if(points[0]==points[^1])return default;
        var first=Find(points[0],-axis??EndDirection(points,0,1));
        var last=Find(points[^1],axis??EndDirection(points,points.Count-1,-1));
        if(first is { } a && last is { } b && a.Point==b.Point)
        {
            if(Vector2.DistanceSquared(a.Point,points[0])<=Vector2.DistanceSquared(a.Point,points[^1]))last=null;
            else first=null;
        }
        return (first,last);

        Junction? Find(Vector2 tip,Vector2 approach)
        {
            if(approach==Vector2.Zero)return null;
            float best=ElevationEdits.Cell*ElevationEdits.Cell+.001f;
            Junction? result=null;
            // Prefer the existing junction of two tools over a new split
            // one pixel down the adjoining arm.
            var contacts=new HashSet<Vector2>();
            foreach(var span in ink.Segments)
            {
                if(span.A==span.B || ink.Line(span.Part)!=line)continue;
                if(Vector2.DistanceSquared(tip,span.A)<best)contacts.Add(span.A);
                if(Vector2.DistanceSquared(tip,span.B)<best)contacts.Add(span.B);
            }
            foreach(var other in ink.Segments)
            {
                var role=ink.Line(other.Part);
                var delta=other.B-other.A;
                if(role==line || delta==Vector2.Zero)continue;
                var at=TerrainGuideInk.ClosestPoint(tip,other.A,other.B);
                bool baseContact=role==CliffLine.Toe || line==CliffLine.Toe;
                bool crossing=false;
                if(baseContact)
                {
                    // A base can end on a side or converge to a crest.
                    // Keep closely spaced parallel runs independent.
                    if(!other.Exact || Vector2.DistanceSquared(tip,at)>9)continue;
                    if(line==CliffLine.Toe && role==CliffLine.Crest)
                        crossing=ink.Connections.AcrossCrest(other.A,tip,approach) ||
                            ink.Connections.AcrossCrest(other.B,tip,approach);
                    if(!crossing && role!=CliffLine.Single && line!=CliffLine.Single &&
                        !ink.Connections.IsTip(other.A) && !ink.Connections.IsTip(other.B))continue;
                }
                bool tipContact=ink.Connections.IsTip(other.A) || ink.Connections.IsTip(other.B);
                bool corner=contacts.Contains(other.A) || contacts.Contains(other.B);
                if(Math.Abs(Vector2.Dot(Vector2.Normalize(approach),Vector2.Normalize(delta)))>.75f &&
                    !crossing && !(baseContact && tipContact) && !corner &&
                    !(ink.Connections.IsTip(at) && Vector2.DistanceSquared(at,tip)<=2 && Vector2.Dot(at-tip,approach)>=0 &&
                        Vector2.Dot((other.A+other.B)*.5f-at,approach)>0))continue;
                float da=Vector2.DistanceSquared(at,other.A),db=Vector2.DistanceSquared(at,other.B);
                if(contacts.Contains(other.A) || contacts.Contains(other.B))
                    at=contacts.Contains(other.A) && (!contacts.Contains(other.B) || da<=db)?other.A:other.B;
                else if(Math.Min(da,db)<=1)at=da<=db?other.A:other.B;
                float d=Vector2.DistanceSquared(tip,at);
                if(d>ElevationEdits.Cell*ElevationEdits.Cell)continue;
                if(contacts.Contains(at))d-=ElevationEdits.Cell*ElevationEdits.Cell;
                else if(ink.Connections.IsTip(at))d-=3;
                if(d>=best)continue;
                best=d;
                result=new(other,new(MathF.Round(at.X),MathF.Round(at.Y)));
            }
            return result;
        }
    }

    static ElevationEdits AddJunctions(ElevationEdits draft,TerrainGuideInk ink,Junction? first,Junction? last)
    {
        var contacts=new[]{first,last}.OfType<Junction>()
            .Where(j=>j.Point!=j.Guide.A && j.Point!=j.Guide.B).ToLookup(j=>j.Guide.Part);
        return draft.WithStencil(ink.Segments.Where(path=>contacts.Contains(path.Part)).SelectMany(path=>
        {
            var points=contacts[path.Part].Where(j=>j.Guide==path).Select(j=>j.Point).Distinct()
                .OrderBy(point=>Vector2.DistanceSquared(path.A,point)).Prepend(path.A).Append(path.B).ToArray();
            return points.Zip(points.Skip(1),(a,b)=>GuideStencil.At(path.Part,a,b));
        }));
    }

    static ElevationEdits FollowJunctions(ElevationEdits before,ElevationEdits after,TerrainGuideInk ink,
        IReadOnlyList<Vector2> stroke,CliffLine role)
    {
        // Only an existing shared vertex can pull a neighboring line.
        // A stroke near two unrelated guides should never weld them.
        if(ink.Connections.Dots.Count==0)return after;
        const float reach=RedrawReach*RedrawReach;
        var trace=stroke.Zip(stroke.Skip(1)).Where(pair=>pair.First!=pair.Second).ToArray();
        var min=stroke.Aggregate(Vector2.Min)-new Vector2(RedrawReach);
        var max=stroke.Aggregate(Vector2.Max)+new Vector2(RedrawReach);
        var joints=ink.Connections.Dots.Where(p=>p==Vector2.Clamp(p,min,max)).ToArray();
        if(joints.Length==0)return after;

        var old=ink.Segments.Where(s=>s.Exact && s.A!=s.B)
            .SelectMany(s=>new[]{(s.A,s),(s.B,s)}).ToLookup(entry=>entry.Item1,entry=>entry.s);
        var pieces=after.Stencils.ToList();
        var ends=pieces.Select((part,i)=>(part,i)).Where(x=>x.part.A!=x.part.B)
            .SelectMany(x=>new[]{(x.part.A,x.i),(x.part.B,x.i)}).ToLookup(x=>x.Item1,x=>x.i);
        var crests=after.CrestEdges.ToHashSet();
        var fresh=pieces.Except(before.Stencils).Where(s=>Role(s.Part)==role && s.A!=s.B).ToArray();
        var targets=new HashSet<Vector2>();
        var modified=new HashSet<int>();
        foreach(var joint in joints)
        {
            var drawn=old[joint].Where(s=>ink.Line(s.Part)==role).ToArray();
            if(drawn.Length==0 || !old[joint].Any(s=>ink.Line(s.Part)!=role))continue;

            float best=reach;
            Vector2? hand=null;
            foreach(var (a,b) in trace)
            {
                if(!drawn.Any(s=>MathF.Abs(Vector2.Dot(Vector2.Normalize(b-a),Vector2.Normalize(s.B-s.A)))>=.82f))
                    continue;
                var at=TerrainGuideInk.ClosestPoint(joint,a,b);
                float distance=Vector2.DistanceSquared(joint,at);
                if(distance>=best)continue;
                best=distance;
                hand=at;
            }
            if(hand is not Vector2 point || best<.25f)continue;
            var contact=fresh.Where(s=>TerrainGuideInk.DistanceSquared(point,s.A,s.B)<=2 &&
                TerrainGuideInk.DistanceSquared(joint,s.A,s.B)<=reach)
                .OrderBy(s=>TerrainGuideInk.DistanceSquared(point,s.A,s.B)).FirstOrDefault();
            if(contact==default)continue;
            var atContact=TerrainGuideInk.ClosestPoint(point,contact.A,contact.B);
            var target=new Vector2(MathF.Round(atContact.X),MathF.Round(atContact.Y));
            if(target==joint || !targets.Add(target) || ends.Contains(target) &&
               target!=contact.A && target!=contact.B)continue;

            // Ease the attachment into short, unbranched neighboring ink.
            // Keep the next corner and the rest of each line fixed.
            var moves=new Dictionary<Vector2,Vector2>{{joint,target}};
            var trimmed=new Dictionary<int,GuideStencil>();
            var shift=target-joint;
            float blend=Math.Max(10,shift.Length()*3);
            foreach(int index in ends[joint])
            {
                if(TrimToContact(index,joint,target,trimmed))continue;
                var node=joint;
                int current=index;
                float run=0;
                while(!modified.Contains(current))
                {
                    var part=pieces[current];
                    var next=part.A==node?part.B:part.A;
                    run+=Vector2.Distance(node,next);
                    if(run>=blend || next==joint || ends[next].Count()!=2 ||
                        ends[next].Any(i=>Role(pieces[i].Part)!=Role(part.Part)))break;
                    var p=next+shift*MathF.Pow(1-run/blend,2);
                    moves.TryAdd(next,new(MathF.Round(p.X),MathF.Round(p.Y)));
                    current=ends[next].First(i=>i!=current);
                    node=next;
                }
            }
            var connected=moves.Keys.SelectMany(p=>ends[p]).Distinct().Where(i=>!trimmed.ContainsKey(i)).ToArray();
            if(connected.Length==0 && trimmed.Count==0 || connected.Any(modified.Contains))continue;
            int branch=pieces.IndexOf(contact);
            if(branch<0 || modified.Contains(branch))continue;
            GuideStencil Moved(GuideStencil s)=>GuideStencil.At(s.Part,moves.GetValueOrDefault(s.A,s.A),
                moves.GetValueOrDefault(s.B,s.B));
            if(connected.Any(i=>
            {
                var old=pieces[i];var next=Moved(old);
                return Vector2.Dot(old.B-old.A,next.B-next.A)<0;
            }))continue;
            foreach(int i in connected)
            {
                pieces[i]=Moved(pieces[i]);
                modified.Add(i);
            }
            foreach(var (index,part) in trimmed)
            {
                pieces[index]=part;
                modified.Add(index);
            }
            var attached=pieces[branch];
            if(target!=attached.A && target!=attached.B)
            {
                pieces[branch]=GuideStencil.At(attached.Part,attached.A,target);
                pieces.Add(GuideStencil.At(attached.Part,target,attached.B));
                modified.Add(branch);
            }
        }
        return modified.Count==0?after:after with {Stencils=pieces.ToArray()};

        bool TrimToContact(int current,Vector2 node,Vector2 target,Dictionary<int,GuideStencil> trimmed)
        {
            // The new contour may already cross its adjoining arm. Retire
            // the short overshoot so it cannot become a second branch.
            var old=new List<(int Index,GuideStencil Piece)>();
            float distance=0;
            while(!modified.Contains(current))
            {
                var part=pieces[current];
                var next=part.A==node?part.B:part.A;
                if(TerrainGuideInk.DistanceSquared(target,node,next)<.01f)
                {
                    old.Add((current,part.A==node?GuideStencil.At(part.Part,target,next):
                        GuideStencil.At(part.Part,next,target)));
                    foreach(var change in old)trimmed[change.Index]=change.Piece;
                    return true;
                }
                distance+=Vector2.Distance(node,next);
                if(distance>RedrawReach || ends[next].Count()!=2 ||
                    Vector2.DistanceSquared(next,target)>=Vector2.DistanceSquared(node,target))return false;
                int nextIndex=ends[next].First(i=>i!=current);
                if(Role(part.Part)!=Role(pieces[nextIndex].Part))return false;
                old.Add((current,GuideStencil.At(part.Part,target,target)));
                node=next;
                current=nextIndex;
            }
            return false;
        }

        CliffLine Role(TerrainGuidePart part)=>part.Line==CliffLine.Single && crests.Contains(part.Edge)
            ?CliffLine.Crest:part.Line;
    }

    static HashSet<TerrainGuidePart> Splice(List<GuideStencil> pieces,IEnumerable<TerrainGuideSegment> guides,
        Vector2? axis,TerrainGuideSegment[]? obsolete=null,Func<TerrainGuideSegment,bool>? junction=null,
        IEnumerable<TerrainGuideSegment>? hidden=null,IReadOnlyCollection<Vector2>? protectedTips=null)
    {
        const float radius=RedrawReach;
        var start=pieces[0];
        var end=pieces[^1];
        bool closed=start.A==end.B;
        var trace=pieces.Select(s=>s.A).Append(end.B).ToArray();
        var outwardStart=-axis??EndDirection(trace,0,1);
        var outwardEnd=axis??EndDirection(trace,trace.Length-1,-1);
        var sweep=new Dictionary<(int X,int Y),List<GuideStencil>>();
        foreach(var piece in pieces)
        foreach(var bin in Bins(piece.A,piece.B,radius))
        {
            if(!sweep.TryGetValue(bin,out var strokes))sweep[bin]=strokes=new();
            strokes.Add(piece);
        }

        var touched=new Dictionary<TerrainGuidePart,Vector2>();
        var untouched=new List<TerrainGuideSegment>();
        var cutPoints=new HashSet<Vector2>();
        var tails=new List<(TerrainGuidePart Part,Vector2 Free,Vector2 Cut,bool AtStart)>();
        foreach(var guide in guides)
        {
            if(guide.A==guide.B)continue;
            bool covered=Bins(guide.A,guide.B,0).Any(bin=>sweep.TryGetValue(bin,out var strokes) &&
                strokes.Any(piece=>TerrainGuideInk.Touches(piece.A,piece.B,
                    piece.Part==guide.Part?radius:ElevationEdits.Cell,guide.A,guide.B)));
            if(!covered || !closed && (KeepOutside(guide,start.A,outwardStart,true) ||
                    KeepOutside(guide,end.B,outwardEnd,false)))untouched.Add(guide);
            else
            {
                touched.TryAdd(guide.Part,guide.A);
                cutPoints.Add(guide.A);
                cutPoints.Add(guide.B);
            }
        }

        if(hidden!=null)
            foreach(var guide in hidden)
                if(Near(guide.A) || Near(guide.B))touched.TryAdd(guide.Part,guide.A);

        // Replace the whole old arc between contacts. A jagged old stroke
        // may briefly leave the brush radius and re-enter on the next tile.
        // Stop at open ends, distant paths and branches.
        if(cutPoints.Count!=0 && untouched.Count!=0)
        {
            var links=untouched.Where(s=>s.Exact).Distinct().SelectMany(s=>new[]{(s.A,s),(s.B,s)})
                .ToLookup(pair=>pair.Item1,pair=>pair.s);
            var discard=new HashSet<TerrainGuideSegment>();
            foreach(var point in cutPoints)
            {
                if(!links.Contains(point))continue;
                foreach(var startArc in links[point])
                {
                    if(discard.Contains(startArc))continue;
                    var arc=new List<TerrainGuideSegment>();
                    var node=point;
                    var current=startArc;
                    float length=0;
                    while((length+=Vector2.Distance(current.A,current.B))<=3*radius)
                    {
                        arc.Add(current);
                        node=node==current.A?current.B:current.A;
                        if(cutPoints.Contains(node)){discard.UnionWith(arc);break;}
                        if(links[node].Count()!=2)break;
                        current=links[node].First(s=>s!=current);
                    }
                }
            }
            foreach(var old in discard)touched.TryAdd(old.Part,old.A);
            untouched.RemoveAll(discard.Contains);
        }

        if(protectedTips!=null)
        {
            // Retire only isolated base crumbs inside the redraw. Never
            // chase an adjoining branch or an independent parallel run.
            var at=untouched.SelectMany(span=>new[]{(span.A,span),(span.B,span)})
                .ToLookup(link=>link.Item1,link=>link.span);
            var crumbs=new HashSet<TerrainGuideSegment>();
            foreach(var head in untouched)
            {
                if(at[head.A].Count()>1 && at[head.B].Count()>1)continue;
                var group=new HashSet<TerrainGuideSegment>{head};
                var stack=new Stack<TerrainGuideSegment>();
                stack.Push(head);
                float length=0;
                while(stack.TryPop(out var span))
                {
                    length+=Vector2.Distance(span.A,span.B);
                    if(length>radius)break;
                    foreach(var next in at[span.A].Concat(at[span.B]))
                        if(group.Add(next))stack.Push(next);
                }
                if(length>radius)continue;
                var points=group.SelectMany(s=>new[]{s.A,s.B}).Distinct().ToArray();
                if(points.Any(p=>cutPoints.Contains(p) || protectedTips.Contains(p)))continue;
                if(points.All(p=>pieces.Any(s=>Vector2.Dot(p-start.A,axis??(start.B-start.A))>=0 &&
                    Vector2.Dot(p-end.B,axis??(end.B-end.A))<=0 &&
                    TerrainGuideInk.DistanceSquared(p,s.A,s.B)<=4*radius*radius)))crumbs.UnionWith(group);
            }
            foreach(var old in crumbs)touched.TryAdd(old.Part,old.A);
            untouched.RemoveAll(crumbs.Contains);
        }

        // Parts may have multiple fragments in an older draft. Replace all
        // their covered fragments, even if the new stroke uses another part.
        var paintedParts=pieces.Select(p=>p.Part).ToHashSet();
        foreach(var guide in untouched)
            if(touched.ContainsKey(guide.Part) || paintedParts.Contains(guide.Part))
                pieces.Add(GuideStencil.At(guide.Part,guide.A,guide.B));
        JoinEnd(start,true);
        JoinEnd(end,false);
        var retained=pieces.Select(piece=>piece.Part).ToHashSet();
        foreach(var (part,point) in touched)
            if(!retained.Contains(part))pieces.Add(GuideStencil.At(part,point,point));

        // An abandoned Edge strand fully inside the crest stroke belongs
        // to the replaced ink. A strand that continues across the corridor
        // is a separate boundary, including real Crest/Edge junctions.
        var removed=new HashSet<TerrainGuidePart>();
        if(obsolete is {Length:>0})
        {
            var at=obsolete.SelectMany(span=>new[]{(span.A,span),(span.B,span)})
                .ToLookup(link=>link.Item1,link=>link.span);
            var seen=new HashSet<TerrainGuideSegment>();
            var discarded=new HashSet<TerrainGuideSegment>();
            foreach(var head in obsolete)
            {
                if(!Covered(head) || !seen.Add(head))continue;
                var branch=new List<TerrainGuideSegment>{head};
                for(int i=0;i<branch.Count;i++)
                {
                    var span=branch[i];
                    foreach(var next in at[span.A].Concat(at[span.B]))
                        if(seen.Add(next))branch.Add(next);
                }
                if(branch.All(Covered))discarded.UnionWith(branch);
            }
            foreach(var group in obsolete.GroupBy(span=>span.Part))
            {
                if(!group.Any(discarded.Contains))continue;
                var keep=group.Where(span=>!discarded.Contains(span)).ToArray();
                if(keep.Length==0)removed.Add(group.Key);
                else pieces.AddRange(keep.Select(span=>GuideStencil.At(span.Part,span.A,span.B)));
            }
        }
        return removed;

        bool Covered(TerrainGuideSegment guide)=>junction?.Invoke(guide)!=true &&
            Near(guide.A,ElevationEdits.Cell) && Near(guide.B,ElevationEdits.Cell) &&
            Near((guide.A+guide.B)*.5f,ElevationEdits.Cell);

        bool Near(Vector2 point,float reach=radius)=>Bins(point,point,0).Any(bin=>sweep.TryGetValue(bin,out var strokes) &&
            strokes.Any(piece=>TerrainGuideInk.DistanceSquared(point,piece.A,piece.B)<=reach*reach));

        bool KeepOutside(TerrainGuideSegment guide,Vector2 endpoint,Vector2 outward,bool atStart)
        {
            if(TerrainGuideInk.DistanceSquared(endpoint,guide.A,guide.B)>(radius+1)*(radius+1))return false;
            float a=Vector2.Dot(guide.A-endpoint,outward);
            float b=Vector2.Dot(guide.B-endpoint,outward);
            if(a<=0 && b<=0)return false;
            if(a>=0 && b>=0)return true;
            var cut=Vector2.Lerp(guide.A,guide.B,a/(a-b));
            if(Vector2.DistanceSquared(endpoint,cut)>radius*radius)return false;
            tails.Add((guide.Part,a>0?guide.A:guide.B,cut,atStart));
            return false;
        }

        void JoinEnd(GuideStencil piece,bool atStart)
        {
            if(closed)return;
            var tip=atStart?piece.A:piece.B;
            var candidates=tails.Where(tail=>tail.AtStart==atStart).ToArray();
            if(candidates.Length!=0)
            {
                var best=candidates.MinBy(tail=>Vector2.DistanceSquared(tail.Cut,tip));
                foreach(var tail in candidates)
                {
                    var kept=GuideStencil.At(tail.Part,tail.Free,tail==best?tip:tail.Cut);
                    if(atStart)pieces.Add(kept);
                    else pieces.Add(GuideStencil.At(kept.Part,kept.B,kept.A));
                }
                return;
            }

            // Connect to a nearby surviving open tip even when the mouse
            // stopped a source pixel short of the neighboring section.
            var ends=untouched.SelectMany(guide=>new[]{guide.A,guide.B}).ToLookup(point=>point);
            if(ends.Contains(tip))return;
            float bestDistance=radius*radius+.001f;
            Vector2? join=null;
            foreach(var group in ends)
            {
                if(group.Count()!=1)continue;
                var point=group.Key;
                var outward=atStart?outwardStart:outwardEnd;
                if(Vector2.Dot(point-tip,outward)<0 && !cutPoints.Contains(point))continue;
                float distance=Vector2.DistanceSquared(point,tip);
                if(distance>=bestDistance)continue;
                bestDistance=distance;
                join=point;
            }
            if(join is { } other && other!=tip)
                pieces.Add(atStart?GuideStencil.At(piece.Part,other,tip):GuideStencil.At(piece.Part,tip,other));
        }

        static IEnumerable<(int X,int Y)> Bins(Vector2 a,Vector2 b,float pad)
        {
            const int span=8;
            int left=(int)MathF.Floor((Math.Min(a.X,b.X)-pad)/span);
            int right=(int)MathF.Floor((Math.Max(a.X,b.X)+pad)/span);
            int top=(int)MathF.Floor((Math.Min(a.Y,b.Y)-pad)/span);
            int bottom=(int)MathF.Floor((Math.Max(a.Y,b.Y)+pad)/span);
            for(int y=top;y<=bottom;y++)
            for(int x=left;x<=right;x++)yield return (x,y);
        }
    }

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
