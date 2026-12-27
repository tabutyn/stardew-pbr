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

    internal static ElevationEdits DrawStencil(ElevationEdits draft,IReadOnlyList<Vector2> points,float height,
        TerrainGuideInk guides,IReadOnlySet<CliffEdge> existing,CliffLine role)
    {
        if(points.Count<2)return draft;
        var added=role==CliffLine.Toe?new Dictionary<CliffEdge,float>():Trace(points,height,guides,existing);
        if(added.Count==0 && role!=CliffLine.Toe)
        {
            var start=points[0];var delta=points[^1]-start;
            if(delta!=Vector2.Zero)
            {
                const int cell=ElevationEdits.Cell;
                var edge=new CliffEdge((int)MathF.Round(start.X/cell),
                    (int)MathF.Round((start.Y+height)/cell),Math.Abs(delta.X)>=Math.Abs(delta.Y));
                if(!existing.Contains(edge))added[edge]=height;
            }
        }
        var newPaths=added.Select(pair=>Path(pair.Key,pair.Value)).ToArray();
        var nearby=guides.Segments.ToLookup(path=>Bucket((path.A.X+path.B.X)*.5f));
        var pieces=new List<GuideStencil>();
        bool needsNew=false;
        for(int i=1;i<points.Count;i++)
        {
            var a=points[i-1];var b=points[i];
            if(a==b)continue;
            var mid=(a+b)*.5f;
            int bucket=Bucket(mid.X);
            var candidates=nearby[bucket-1].Concat(nearby[bucket]).Concat(nearby[bucket+1]);
            var picked=Nearby(candidates,a,b,role);
            if(picked==null && newPaths.Length!=0)
            {
                picked=newPaths.MinBy(path=>TerrainGuideInk.DistanceSquared(mid,path.A,path.B));
                needsNew=true;
            }
            // Two ink ends can have a visible gap even when they share
            // one terrain vertex. Give the bridging ink to an existing
            // part in that case so it stays editable on the same outline.
            if(picked==null && role!=CliffLine.Toe)
                picked=NearEnd(candidates,mid,role);
            if(picked is { } part)
            {
                var piece=GuideStencil.At(part.Part,a,b);
                if(piece.A!=piece.B)pieces.Add(piece);
            }
        }
        if(pieces.Count==0)return draft;
        if(pieces[0].A!=pieces[^1].B)
        {
            var old=guides.Segments.ToLookup(path=>path.Part);
            var first=pieces[0];
            var last=pieces[^1];
            KeepTail(old[first.Part],first.A,first.A-first.B);
            KeepTail(old[last.Part],last.B,last.B-last.A);
        }

        if(needsNew)
        {
            draft=draft.JoinCrest(added,role==CliffLine.Crest);
            var drawn=pieces.Select(piece=>piece.Part).ToHashSet();
            foreach(var path in newPaths)
                if(!drawn.Contains(path.Part))pieces.Add(GuideStencil.At(path.Part,path.A,path.A));
        }
        return draft.WithStencil(pieces);

        // A retouch replaces the covered section of a guide. Clip its
        // untouched ends to the stroke so they still meet the new ink.
        void KeepTail(IEnumerable<TerrainGuideSegment> paths,Vector2 end,Vector2 outward)
        {
            foreach(var path in paths)
            {
                float a=Vector2.Dot(path.A-end,outward);
                float b=Vector2.Dot(path.B-end,outward);
                if(a<=0 && b<=0)continue;
                var tail=GuideStencil.At(path.Part,a>0?path.A:end,b>0?path.B:end);
                if(tail.A!=tail.B)pieces.Add(tail);
            }
        }

        static int Bucket(float x)=>(int)MathF.Floor(x/8);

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
            float distance=9;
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
        var crossings=outline.Edges.Where(edge=>!edge.AlongX).ToLookup(edge=>edge.Y,edge=>edge.X);
        foreach(var edge in outline.CrestEdges)
        {
            var (x,y)=edge.Across;
            bool other=Inside(x,y),positive=Inside(edge.X,edge.Y);
            if(other!=positive)result[edge]=positive;
        }
        return result;

        bool Inside(int x,int y)=>(crossings[y].Count(wall=>wall<=x)&1)!=0;
    }
}
