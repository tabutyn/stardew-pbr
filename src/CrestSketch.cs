using System.Numerics;

namespace StardewPBR;

internal static class CrestSketch
{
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

    internal static ElevationEdits AppendPoint(ElevationEdits draft,List<Vector2> points,Vector2 point,
        Func<ElevationEdits,IReadOnlyList<Vector2>,ElevationEdits> drawLeg)
    {
        if(points.Count!=0 && points[^1]==point)return draft;
        if(DoublesBack(points,point))
        {
            draft=drawLeg(draft,points);
            var turn=points[^1];
            points.Clear();
            points.Add(turn);
        }
        points.Add(point);
        return draft;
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
            if(TerrainGuideInk.DistanceSquared(point,a,b)<=cell*cell)return true;
        }
        return false;
    }

    internal static ElevationEdits DrawStencil(ElevationEdits draft,IReadOnlyList<Vector2> points,float height,
        TerrainGuideInk guides,IReadOnlySet<CliffEdge> existing,CliffLine role)
    {
        if(points.Count<2)return draft;
        var nearby=guides.Segments.Where(path=>path.A!=path.B && TerrainGuideInk.SameLine(role,path.Part.Line))
            .ToLookup(path=>Bucket((path.A+path.B)*.5f));
        var owners=new TerrainGuideSegment?[points.Count-1];
        for(int i=0;i<owners.Length;i++)
            if(points[i]!=points[i+1])owners[i]=Nearby(Candidates(i),points[i],points[i+1],role);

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
                if(edges.Count==0 && first==0 && end==owners.Length)
                {
                    var delta=gap[^1]-gap[0];
                    if(delta!=Vector2.Zero && NearEnd(Candidates(first),gap[0],role)==null)
                    {
                        const int cell=ElevationEdits.Cell;
                        var edge=new CliffEdge((int)MathF.Round(gap[0].X/cell),
                            (int)MathF.Round((gap[0].Y+height)/cell),Math.Abs(delta.X)>=Math.Abs(delta.Y));
                        if(!existing.Contains(edge))edges.Add(edge,height);
                    }
                }
                var fresh=edges.Select(pair=>Path(pair.Key,pair.Value)).ToArray();
                var neighbor=first>0?owners[first-1]:end<owners.Length?owners[end]:null;
                for(int i=first;i<end;i++)
                {
                    var mid=(points[i]+points[i+1])*.5f;
                    owners[i]=fresh.Length!=0?fresh.MinBy(path=>TerrainGuideInk.DistanceSquared(mid,path.A,path.B)):
                        NearEnd(Candidates(i),mid,role)??neighbor;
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
        if(role!=CliffLine.Toe)Splice(pieces,guides.Segments,role);
        var drawn=pieces.Select(piece=>piece.Part).ToHashSet();
        foreach(var (edge,level) in added)
        {
            var path=Path(edge,level);
            if(!drawn.Contains(path.Part))pieces.Add(GuideStencil.At(path.Part,path.A,path.A));
        }
        return draft.JoinCrest(added,role==CliffLine.Crest,painted).WithStencil(pieces);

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

        static TerrainGuideSegment? NearEnd(IEnumerable<TerrainGuideSegment> paths,Vector2 point,CliffLine role)
        {
            TerrainGuideSegment? closest=null;
            float distance=ElevationEdits.Cell*ElevationEdits.Cell;
            foreach(var path in paths)
            {
                if(!TerrainGuideInk.SameLine(path.Part.Line,role) || path.A==path.B)continue;
                float d=Math.Min(Vector2.DistanceSquared(point,path.A),Vector2.DistanceSquared(point,path.B));
                if(d>=distance)continue;
                distance=d;
                closest=path;
            }
            return closest;
        }

        static TerrainGuideSegment? Nearby(IEnumerable<TerrainGuideSegment> paths,Vector2 a,Vector2 b,CliffLine role)
        {
            var direction=Vector2.Normalize(b-a);
            var middle=(a+b)*.5f;
            TerrainGuideSegment? best=null;
            float distance=ElevationEdits.Cell*ElevationEdits.Cell;
            foreach(var candidate in paths)
            {
                if(!TerrainGuideInk.SameLine(role,candidate.Part.Line))continue;
                var segment=candidate.B-candidate.A;
                if(segment==Vector2.Zero || Math.Abs(Vector2.Dot(direction,Vector2.Normalize(segment)))<.65f)continue;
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
        Splice(pieces,guides.Segments,CliffLine.Toe);
        return draft.WithStencil(pieces);
    }

    static void Splice(List<GuideStencil> pieces,IEnumerable<TerrainGuideSegment> guides,CliffLine role)
    {
        const float radius=ElevationEdits.Cell;
        var start=pieces[0];
        var end=pieces[^1];
        bool closed=start.A==end.B;
        var sweep=new Dictionary<(int X,int Y),List<GuideStencil>>();
        foreach(var piece in pieces)
        foreach(var bin in Bins(piece.A,piece.B,radius))
        {
            if(!sweep.TryGetValue(bin,out var strokes))sweep[bin]=strokes=new();
            strokes.Add(piece);
        }

        var touched=new Dictionary<TerrainGuidePart,Vector2>();
        var untouched=new List<TerrainGuideSegment>();
        var tails=new List<(TerrainGuidePart Part,Vector2 Free,Vector2 Cut,bool AtStart)>();
        foreach(var guide in guides)
        {
            if(guide.A==guide.B || !TerrainGuideInk.SameLine(guide.Part.Line,role))continue;
            bool covered=Bins(guide.A,guide.B,0).Any(bin=>sweep.TryGetValue(bin,out var strokes) &&
                strokes.Any(piece=>TerrainGuideInk.Touches(piece.A,piece.B,radius,guide.A,guide.B)));
            if(!covered || !closed && (KeepOutside(guide,start.A,start.A-start.B,true) ||
                    KeepOutside(guide,end.B,end.B-end.A,false)))untouched.Add(guide);
            else touched.TryAdd(guide.Part,guide.A);
        }

        // Parts may have multiple fragments in an older draft. Replace all
        // their covered fragments, even if the new stroke uses another part.
        foreach(var guide in untouched)
            if(touched.ContainsKey(guide.Part))pieces.Add(GuideStencil.At(guide.Part,guide.A,guide.B));
        JoinEnd(start,true);
        JoinEnd(end,false);
        var retained=pieces.Select(piece=>piece.Part).ToHashSet();
        foreach(var (part,point) in touched)
            if(!retained.Contains(part))pieces.Add(GuideStencil.At(part,point,point));

        bool KeepOutside(TerrainGuideSegment guide,Vector2 endpoint,Vector2 outward,bool atStart)
        {
            if(TerrainGuideInk.DistanceSquared(endpoint,guide.A,guide.B)>radius*radius)return false;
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
            float bestDistance=radius*radius;
            Vector2? join=null;
            foreach(var group in ends)
            {
                if(group.Count()!=1)continue;
                var point=group.Key;
                var outward=atStart?piece.A-piece.B:piece.B-piece.A;
                if(Vector2.Dot(point-tip,outward)<0)continue;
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
