namespace StardewPBR;

internal static class CliffTracing
{
    const int Cell=ElevationEdits.Cell;
    const int GuideRadius=18;
    internal readonly record struct Sample(int Column,float Row,bool Fitted);
    readonly record struct Choice(float Row,bool Fitted,float Cost,int Previous);

    // Follow a continuous sprite boundary near the rough stroke. The
    // cursor gives the search a region and direction, not a final row.
    internal static Sample[] Fit(IReadOnlyDictionary<int,float> guide,CliffLine role,
        Func<int,int,bool> stone,bool snap,int radius=GuideRadius)
    {
        var columns=guide.Keys.OrderBy(x=>x).ToArray();
        if(!snap)return columns.Select(x=>new Sample(x,guide[x],false)).ToArray();
        var choices=new Choice[columns.Length][];
        int direction=role==CliffLine.Crest?1:-1;
        for(int i=0;i<columns.Length;i++)
        {
            int col=columns[i],x=col*Cell+Cell/2;
            float row=guide[col];
            int y=(int)MathF.Round(row);
            var candidates=new List<Choice>();
            for(int v=y-radius;v<=y+radius;v++)
            {
                if(!Boundary(stone,x,v,direction))continue;
                int support=0;
                for(int u=x-2;u<=x+2;u++)
                    if(Boundary(stone,u,v,direction) || Boundary(stone,u,v-1,direction) ||
                        Boundary(stone,u,v+1,direction))support++;
                candidates.Add(new(v,true,Math.Abs(v-row)*.3f+(5-support)*1.65f,0));
            }
            candidates.Add(new(row,false,candidates.Count==0?0:13,0));
            if(i>0)
            {
                var before=choices[i-1];
                for(int j=0;j<candidates.Count;j++)
                {
                    var candidate=candidates[j];
                    float delta=guide[col]-guide[columns[i-1]];
                    float best=float.PositiveInfinity;
                    int prior=0;
                    for(int k=0;k<before.Length;k++)
                    {
                        float step=candidate.Row-before[k].Row;
                        float penalty=Math.Abs(step-delta)*.46f+Math.Max(0,Math.Abs(step)-6)*1.4f;
                        float cost=before[k].Cost+penalty;
                        if(cost<best){best=cost;prior=k;}
                    }
                    candidates[j]=candidate with {Cost=candidate.Cost+best,Previous=prior};
                }
            }
            choices[i]=candidates.ToArray();
        }

        var result=new Sample[columns.Length];
        if(result.Length==0)return result;
        int winner=0;
        var last=choices[^1];
        for(int j=1;j<last.Length;j++)if(last[j].Cost<last[winner].Cost)winner=j;
        for(int i=result.Length-1;i>=0;i--)
        {
            var selected=choices[i][winner];
            result[i]=new(columns[i],selected.Row,selected.Fitted);
            winner=selected.Previous;
        }
        for(int i=0;i<result.Length;)
        {
            if(result[i].Fitted){i++;continue;}
            int first=i;
            while(i<result.Length && !result[i].Fitted)i++;
            if(first==0 && i==result.Length)break;
            float left=first>0?result[first-1].Row-guide[result[first-1].Column]:
                result[i].Row-guide[result[i].Column];
            float right=i<result.Length?result[i].Row-guide[result[i].Column]:left;
            for(int j=first;j<i;j++)
                result[j]=result[j] with {Row=result[j].Row+left+(right-left)*(j-first+1)/(i-first+1)};
        }
        return result;
    }

    static bool Boundary(Func<int,int,bool> stone,int x,int row,int direction)
    {
        int inside=direction>0?row:row-1;
        if(stone(x,inside-direction) || stone(x,inside-2*direction))return false;
        int hits=0;
        for(int i=0;i<6;i++)if(stone(x,inside+i*direction))hits++;
        return stone(x,inside) && hits>=4;
    }

    // Keep the ordered path when reversing direction. A cursor that
    // retraces or closes a small loop unrolls that portion of the stroke.
    internal static void ExtendPath(List<(int X,int Y)> path,(int X,int Y) to)
    {
        if(path.Count==0){path.Add(to);return;}
        var from=path[^1];
        var trace=CliffEdge.Trace(from,to);
        if(from.CompareTo(to)>0)trace=trace.Reverse();
        foreach(var edge in trace)
        {
            var next=path[^1]==(edge.X,edge.Y)?edge.Next:(edge.X,edge.Y);
            int previous=path.IndexOf(next);
            if(previous>=0)path.RemoveRange(previous+1,path.Count-previous-1);
            else path.Add(next);
        }
    }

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

    internal static ElevationEdits Refit(ElevationEdits draft,CliffLayout layout,MapRegion view,
        Func<int,int,bool> stone)
    {
        var source=draft.Fronts.ToDictionary(f=>f.Edge);
        bool changed=false;
        foreach(var role in new[]{CliffLine.Crest,CliffLine.Toe})
        {
            var visited=new HashSet<CliffEdge>();
            foreach(var front in layout.Edits.Fronts.OrderBy(f=>f.Edge.X))
            {
                var course=new List<CliffFront>();
                CliffFront? next=front;
                while(next is CliffFront f && InView(f) && visited.Add(f.Edge))
                {
                    course.Add(f);
                    next=layout.NextGuide(f.Edge,true);
                }
                if(course.Count==0)continue;
                var rough=course.ToDictionary(f=>f.Edge.X,f=>f.Anchor(role)!.Value);
                var result=Fit(rough,role,stone,true,8);
                for(int i=0;i<result.Length;i++)
                {
                    var sample=result[i];
                    if(!sample.Fitted)continue;
                    var old=source[layout.Source(course[i].Edge)];
                    var fitted=role==CliffLine.Crest?old with {Crest=sample.Row,CrestSnap=true}:
                        old with {Toe=sample.Row,ToeSnap=true};
                    if(fitted==old || old.Rise.HasValue && !fitted.Rise.HasValue)continue;
                    source[old.Edge]=fitted;
                    changed=true;
                }
            }
            bool InView(CliffFront f)=>f.Anchor(role) is float row &&
                view.Contains(f.Edge.X*Cell+Cell/2,(int)MathF.Round(row+f.Offset(role)));
        }
        return changed?draft with {Fronts=draft.Fronts.Select(f=>source[f.Edge]).ToArray()}:draft;
    }

    readonly record struct Face(int Column,int Crest,int Toe,bool CrestVisible,bool ToeVisible);

    internal static ElevationEdits SurveyCapture(ElevationEdits draft,Scene scene,Terrain land)
    {
        if(scene.Frame.Profiles is not { } profiles)return draft;
        var area=scene.Frame.Area;
        var view=new MapRegion(area.X,area.Y,scene.W,scene.H);
        var survey=Survey(draft,view,Stone,
            (x,y)=>TerrainOverlay.Pick(scene,x-area.X,y-area.Y,land)?.Z,
            (x,y)=>NativePlan(scene,land,x,y),land.DungeonWallField);
        return land.DungeonWallField?CaveSides(survey,view,Wall,Floor,Height):survey;

        int Index(int x,int y)=>(y-area.Y)*scene.W+x-area.X;
        bool Wall(int x,int y)=>land.IsFace(Index(x,y)) && Stone(x,y);
        bool Floor(int x,int y)
        {
            if(!DryFloor(x,y))return false;
            return Walkable(x,y) || ReachesFloor(x,y,1,0) || ReachesFloor(x,y,-1,0) ||
                ReachesFloor(x,y,0,1) || ReachesFloor(x,y,0,-1);
        }

        bool DryFloor(int x,int y)
        {
            if(!view.Contains(x,y))return false;
            int i=Index(x,y);
            return scene.Ground[i] && !land.IsFace(i) && !land.OrbitBackdropAt(x-area.X,y-area.Y) &&
                !land.Visible(i) && !land.Plank(i) && !land.Tile(x-area.X,y-area.Y).Molten;
        }

        bool Walkable(int x,int y)=>land.Tile(x-area.X,y-area.Y).Walkable;

        bool ReachesFloor(int x,int y,int dx,int dy)
        {
            // A partial tile at the floor lip can be blocked by the map.
            // Let it join nearby floor, but do not trace a plaque enclosed
            // by real stone as if it were a second chamber.
            for(int i=0;i<16;i++)
            {
                x+=dx;
                y+=dy;
                if(!DryFloor(x,y))return false;
                if(Walkable(x,y))return true;
            }
            return false;
        }
        float Height(int x,int y)=>land.Height(Index(x,y));

        bool Stone(int x,int y)
        {
            int px=x-area.X,py=y-area.Y;
            if((uint)px>=scene.W || (uint)py>=scene.H ||
                profiles.Sample(px,py)==0 || profiles.Turf(px,py))return false;
            int i=py*scene.W+px;
            return !land.IsRamp(i) && !land.Bank(i) && !land.Visible(i) && !land.Plank(i);
        }
    }

    // Interior walls can be entirely grade surfaces with a level plan
    // floor. Trace the exposed side and back contacts in the source art.
    internal static ElevationEdits CaveSides(ElevationEdits draft,MapRegion view,Func<int,int,bool> wall,
        Func<int,int,bool> floor,Func<int,int,float> height)
    {
        var samples=new List<(GuideStencil Ink,float Height)>();
        var links=new Dictionary<(int X,int Y),List<int>>();
        int right=view.X+view.Width-1,bottom=view.Y+view.Height-1;
        for(int y=view.Y+1;y<bottom;y++)
        for(int x=view.X+1;x<right;x++)
        {
            if(!wall(x,y))continue;
            float z=height(x,y);
            if(floor(x-1,y))Add(x,y,x,y+1,z);
            if(floor(x+1,y))Add(x+1,y,x+1,y+1,z);
            if(floor(x,y-1))Add(x,y,x+1,y,z);
        }

        var visited=new bool[samples.Count];
        var strokes=new List<GuideStencil>();
        var guides=new Dictionary<CliffEdge,float?>();
        var run=new List<int>();
        for(int index=0;index<samples.Count;index++)
        {
            if(visited[index])continue;
            run.Clear();
            Enqueue(index);
            for(int i=0;i<run.Count;i++)
            {
                var ink=samples[run[i]].Ink;
                foreach(int neighbor in links[(ink.AX,ink.AY)])Enqueue(neighbor);
                foreach(int neighbor in links[(ink.BX,ink.BY)])Enqueue(neighbor);
            }
            if(run.Count<12)continue;
            foreach(int i in run)
            {
                var sample=samples[i];
                guides.TryAdd(sample.Ink.Edge,sample.Height);
                strokes.Add(sample.Ink);
            }
        }
        if(guides.Count==0)return draft;

        var edges=guides.Keys.OrderBy(edge=>edge.Y).ThenBy(edge=>edge.X).ThenBy(edge=>edge.AlongX).ToArray();
        var sides=ElevationEdits.Empty with {Edges=edges,NativeGuides=edges,SingleEdges=edges,
            CliffGuideHeights=edges.Select(edge=>guides[edge]).ToArray(),Stencils=strokes.ToArray()};
        return draft.AddSurvey(sides);

        void Add(int ax,int ay,int bx,int by,float z)
        {
            if(!float.IsFinite(z))return;
            bool along=ax!=bx;
            int x=along?ax/Cell:(int)MathF.Round(ax/(float)Cell);
            int y=along?(int)MathF.Round((ay+z)/Cell):(int)MathF.Floor((ay+z)/Cell);
            var edge=new CliffEdge(x,y,along);
            int index=samples.Count;
            samples.Add((new(edge,CliffLine.Single,ax,ay,bx,by),z));
            Link((ax,ay),index);
            Link((bx,by),index);
        }

        void Link((int X,int Y) point,int index)
        {
            if(!links.TryGetValue(point,out var group))links[point]=group=new();
            group.Add(index);
        }

        void Enqueue(int index)
        {
            if(visited[index])return;
            visited[index]=true;
            run.Add(index);
        }
    }

    internal static float? NativePlan(Scene scene,Terrain land,int x,int y)
    {
        var area=scene.Frame.Area;
        int px=x*Cell+Cell/2-area.X,py=y*Cell+Cell/2-area.Y;
        if((uint)px>=scene.W || (uint)py>=scene.H)return null;
        var tile=land.Tile(px,py);
        if(tile.Water || tile.Molten || tile.Deck || land.OrbitBackdropAt(px,py))return null;
        return land.PlanHeight(px+.5f,py+.5f);
    }

    // Two neighboring guides evaluate their shared endpoint against the
    // same painted row. Use the coarse path only across missing ink.
    static void TraceFront(List<GuideStencil> strokes,CliffEdge edge,CliffLine role,
        int before,int center,int after,MapRegion view,Func<int,int,bool> stone)
    {
        int direction=role==CliffLine.Crest?1:-1;
        int left=edge.X*Cell;
        Span<int> rows=stackalloc int[Cell+1];
        for(int i=0;i<=Cell;i++)
        {
            float t=2f*i/Cell-1;
            float coarse=center+(t<0?center-before:after-center)*t*.5f;
            int row=(int)MathF.Round(coarse);
            rows[i]=row;
            if(!view.Contains(left+i,row))continue;
            if(Boundary(stone,left+i,row,direction))continue;
            for(int shift=1;shift<=4;shift++)
            {
                int low=row-shift,high=row+shift;
                int first=coarse<row?low:high,second=coarse<row?high:low;
                if(view.Contains(left+i,first) && Boundary(stone,left+i,first,direction))
                {rows[i]=first;break;}
                if(view.Contains(left+i,second) && Boundary(stone,left+i,second,direction))
                {rows[i]=second;break;}
            }
        }
        int start=0;
        for(int i=1;i<Cell;i++)
        {
            if(rows[i]-rows[i-1]==rows[i+1]-rows[i])continue;
            strokes.Add(new(edge,role,left+start,rows[start],left+i,rows[i]));
            start=i;
        }
        strokes.Add(new(edge,role,left+start,rows[start],left+Cell,rows[Cell]));
    }

    internal static ElevationEdits Survey(ElevationEdits draft,MapRegion view,Func<int,int,bool> stone,
        Func<int,int,float?> floor,Func<int,int,float?> plan,bool detail=false)
    {
        var found=Initialize(draft,view,stone,floor,plan,survey:true,detail:detail);
        if(ReferenceEquals(found,draft))return draft;
        var discovered=found.Edges.Except(draft.Edges).ToArray();
        return draft.AddSurvey(found with {NativeGuides=discovered});
    }

    internal static ElevationEdits Initialize(ElevationEdits draft,MapRegion view,Func<int,int,bool> stone,
        Func<int,int,float?> floor,Func<int,int,float?> plan,bool survey=false,bool detail=false)
    {
        var fronts=new List<CliffFront>();
        var detailHints=detail?new Dictionary<CliffEdge,(Face Before,Face Current,Face After)>():null;
        var active=new List<List<Face>>();
        int from=(int)MathF.Ceiling(view.X/(float)Cell);
        int to=(view.X+view.Width)/Cell;
        for(int col=from;col<to;col++)
        {
            int x=col*Cell+Cell/2, bottom=view.Y+view.Height;
            const int margin=48;
            int start=survey?view.Y:view.Y-margin,limit=survey?bottom:bottom+margin;
            var next=new List<List<Face>>();
            for(int y=start;y<bottom;y++)
            {
                bool clippedCrest=survey && y==start && stone(x,y);
                if(!clippedCrest && !Boundary(stone,x,y,1))continue;
                int end=y+1,lastSolid=y;
                while(end<limit && end-lastSolid<=3)
                {
                    if(stone(x,end))lastSolid=end;
                    end++;
                }
                int toe=lastSolid+1;
                if(toe-y<9 || toe<view.Y)continue;
                bool crestVisible=!survey || y>=start+2;
                bool toeVisible=!survey || toe<=limit-2;
                if(!crestVisible && !toeVisible || toeVisible && (toe>=limit || !Boundary(stone,x,toe,-1)))
                {
                    if(survey)y=lastSolid;
                    continue;
                }
                var face=new Face(col,y,toe,crestVisible,toeVisible);
                var best=active.Where(run=>Math.Abs(run[^1].Crest-y)<=10 && Math.Abs(run[^1].Toe-toe)<=10)
                    .OrderBy(run=>Math.Abs(run[^1].Crest-y)+Math.Abs(run[^1].Toe-toe)).FirstOrDefault();
                if(best!=null)active.Remove(best);
                else best=new List<Face>();
                best.Add(face);next.Add(best);
                y=lastSolid;
            }
            foreach(var run in active)Finish(run);
            active=next;
        }
        foreach(var run in active)Finish(run);
        if(!survey && fronts.Count==0 && draft.Fronts.Length==0)return draft;

        var edges=draft.Edges.ToHashSet();
        var singles=draft.SingleEdges.ToHashSet();
        var guides=new Dictionary<CliffEdge,float?>();
        for(int i=0;i<draft.Edges.Length;i++)guides[draft.Edges[i]]=draft.GuideHeight(i);
        var added=new List<CliffFront>();
        foreach(var front in fronts.OrderBy(f=>f.Edge.Y).ThenBy(f=>f.Edge.X))
        {
            if(!edges.Add(front.Edge))continue;
            guides[front.Edge]=front.Edge.Y*Cell-front.CrestGuide;added.Add(front);
        }
        var edgeInk=new Dictionary<CliffEdge,float>();
        var separate=new HashSet<CliffEdge>();
        for(int y=Math.Max(0,view.Y/Cell-16);y<=(view.Y+view.Height)/Cell+64;y++)
        for(int x=from;x<to;x++)
        {
            TryEdge(new(x,y,true));TryEdge(new(x,y,false));
        }
        var outline=draft.Fronts.Concat(added).ToArray();
        var endpoints=new Dictionary<(int,int),int>();
        foreach(var f in outline)
        foreach(var vertex in new[]{(f.Edge.X,f.Edge.Y),f.Edge.Next})
            endpoints[vertex]=endpoints.GetValueOrDefault(vertex)+1;
        foreach(var front in outline)
        foreach(var end in new[]{(front.Edge.X,front.Edge.Y),front.Edge.Next})
        {
            if(endpoints[end]!=1 || front.CrestGuide is not float crest ||
                !view.Contains(end.Item1*Cell,(int)MathF.Round(crest)))continue;
            var point=end;
            while(true)
            {
                var choices=Incident(point).Where(edge=>edgeInk.ContainsKey(edge) && !edges.Contains(edge)).ToArray();
                if(choices.Length!=1)break;
                var edge=choices[0];
                AddSide(edge);
                point=(edge.X,edge.Y)==point?edge.Next:(edge.X,edge.Y);
            }
        }
        // A rear ledge or side return can be fully visible while its
        // front is outside the capture. Keep a measured course on its own.
        separate.ExceptWith(edges);
        foreach(var edge in separate.ToArray())
        {
            if(!separate.Remove(edge))continue;
            var course=new List<CliffEdge>{edge};
            for(int i=0;i<course.Count;i++)
            {
                var current=course[i];
                foreach(var neighbor in Incident((current.X,current.Y)).Concat(Incident(current.Next)))
                    if(separate.Contains(neighbor) && Math.Abs(edgeInk[neighbor]-edgeInk[current])<=5)
                    {
                        separate.Remove(neighbor);
                        course.Add(neighbor);
                    }
            }
            if(course.Count>=3)
                foreach(var side in course)AddSide(side);
        }
        if(edges.Count==draft.Edges.Length)return draft;
        var stencils=draft.Stencils;
        if(detailHints!=null)
        {
            var ink=new List<GuideStencil>();
            foreach(var front in added)
            {
                var (before,center,after)=detailHints[front.Edge];
                if(center.CrestVisible)
                    TraceFront(ink,front.Edge,CliffLine.Crest,before.Crest,center.Crest,after.Crest,view,stone);
                if(center.ToeVisible)
                    TraceFront(ink,front.Edge,CliffLine.Toe,before.Toe,center.Toe,after.Toe,view,stone);
            }
            stencils=stencils.Concat(ink).ToArray();
        }
        return draft with {Edges=edges.ToArray(),SingleEdges=singles.ToArray(),
            Fronts=draft.Fronts.Concat(added).ToArray(),CliffGuideHeights=edges.Select(e=>guides[e]).ToArray(),
            Stencils=stencils};

        static CliffEdge[] Incident((int X,int Y) point)=>new[]{
            new CliffEdge(point.X,point.Y,true),new CliffEdge(point.X-1,point.Y,true),
            new CliffEdge(point.X,point.Y,false),new CliffEdge(point.X,point.Y-1,false)};

        void AddSide(CliffEdge edge)
        {
            edges.Add(edge);
            singles.Add(edge);
            guides[edge]=edgeInk[edge];
        }

        void Finish(List<Face> run)
        {
            if(run.Count<3)return;
            var level=run.Where(f=>f.ToeVisible).Select(f=>floor(f.Column*Cell+Cell/2,f.Toe+1))
                .OfType<float>().Where(float.IsFinite).OrderBy(z=>z).ToArray();
            float? toeLevel=level.Length==0?null:level[level.Length/2];
            for(int j=0;j<run.Count;j++)
            {
                var f=run[j];
                if(draft.Fronts.Any(old=>old.Edge.X==f.Column &&
                    (f.CrestVisible && old.CrestGuide is float upper && Math.Abs(upper-f.Crest)<=10 ||
                     f.ToeVisible && old.ToeGuide is float lower && Math.Abs(lower-f.Toe)<=10)))continue;
                int sample=f.Crest+4;
                float? plane=f.ToeVisible?f.Toe+toeLevel:sample+floor(f.Column*Cell+Cell/2,sample);
                if(plane is not float depth || !float.IsFinite(depth))continue;
                var edge=new CliffEdge(f.Column,(int)MathF.Round(depth/Cell),true);
                fronts.Add(new(edge,f.CrestVisible?f.Crest:null,f.ToeVisible?f.Toe:null,
                    f.CrestVisible,f.ToeVisible,f.CrestVisible,f.ToeVisible));
                detailHints?.TryAdd(edge,(run[Math.Max(0,j-1)],f,run[Math.Min(run.Count-1,j+1)]));
            }
        }

        void TryEdge(CliffEdge edge)
        {
            if(edges.Contains(edge))return;
            var (u,v)=edge.Across;
            if(plan(u,v) is not float a || plan(edge.X,edge.Y) is not float b || Math.Abs(b-a)<11)return;
            float high=Math.Max(a,b);
            int sx=edge.X*Cell+(edge.AlongX?Cell/2:0),sy=(int)MathF.Round(edge.Y*Cell+(edge.AlongX?0:Cell/2)-high);
            if(!view.Contains(sx,sy))return;
            edgeInk[edge]=high;
            // The far side of a horizontal step is a rear edge only
            // when the lower plan height lies above it on the map.
            if(survey && (!edge.AlongX || b>a) &&
                (stone(sx,sy) || (edge.AlongX?stone(sx,sy-1):stone(sx-1,sy))))
                separate.Add(edge);
        }
    }
}
