namespace StardewPBR;

// Solve in plan coordinates. Cuts remove an adjacency, so heights on one
// side can't pull on the other. A bounded local solve ties back into the
// native survey at its perimeter. Heights are in the art-camera Z basis.
internal sealed class ElevationField
{
    internal const int Cell=ElevationEdits.Cell;
    internal const int Reach=24;
    readonly int width,height;
    internal readonly int X,Y;
    readonly float[] heights;
    readonly byte[] distance;
    readonly HashSet<CliffEdge> cuts;
    readonly float[] corners;
    internal bool HasChanges {get;}

    internal ElevationField(int x,int y,int width,int height,float[] native,bool[] locked,
        ElevationEdits edits,float zScale,Func<CliffEdge,float?> visibleRise,
        Func<CliffEdge,float?>? paintedToe=null,Func<CliffEdge,float?>? paintedCrest=null,
        IReadOnlyDictionary<CliffEdge,CliffLayout.Side>? returns=null,Func<CliffEdge,float?>? selectedCrest=null,
        IReadOnlyDictionary<CliffEdge,(bool RaisedPositive,float Height)>? perimeterCrests=null,
        IReadOnlySet<CliffEdge>? openFaces=null,IReadOnlyDictionary<CliffEdge,CliffLayout.Levels>? courses=null,
        Func<CliffEdge,bool,CliffLayout.Levels>? courseEnd=null)
    {
        X=x;Y=y;this.width=width;this.height=height;
        heights=(float[])native.Clone();
        distance=new byte[heights.Length];
        Array.Fill(distance,byte.MaxValue);
        var fixedHeights=new bool[heights.Length];
        var queue=new Queue<int>();
        int Index(int col,int row)=>IndexAt(col+x,row+y);
        void Seed(int i)
        {
            if(i<0 || locked[i] || distance[i]==0)return;
            distance[i]=0;
            queue.Enqueue(i);
        }
        cuts=new HashSet<CliffEdge>(edits.Edges.Where(edge=>Contains(edge.X,edge.Y) &&
            Contains(edge.Across.X,edge.Across.Y)));
        var manual=new Dictionary<int,float>();
        foreach(var pin in edits.Pins)
        {
            int i=IndexAt(pin.X,pin.Y);
            if(i<0 || locked[i])continue;
            Seed(i);
            fixedHeights[i]=true;
            heights[i]=manual[i]=pin.Height/zScale;
        }
        var selected=new List<(int Upper,int Lower)>();
        var ordered=cuts.OrderBy(e=>e.Y).ThenBy(e=>e.X).ThenBy(e=>e.AlongX).ToArray();
        foreach(var edge in ordered.OrderByDescending(edge=>courses?.ContainsKey(edge)==true))
        {
            int a=IndexAt(edge.Across.X,edge.Across.Y),b=IndexAt(edge.X,edge.Y);
            if(courses?.TryGetValue(edge,out var level)==true)
            {
                float shift=manual.TryGetValue(b,out float basePin)?basePin-level.Base:
                    manual.TryGetValue(a,out float crestPin)?crestPin-level.Crest:0;
                Hold(a,level.Crest+shift);
                Hold(b,level.Base+shift);
                continue;
            }
            if(perimeterCrests?.TryGetValue(edge,out var perimeter)==true)
            {
                int upper=perimeter.RaisedPositive?b:a,lower=perimeter.RaisedPositive?a:b;
                if(perimeter.Height>native[lower])
                {
                    Hold(upper,perimeter.Height);
                    Hold(lower,native[lower]);
                }
                continue;
            }
            if(returns?.ContainsKey(edge)==true)continue;
            float? crest=paintedCrest?.Invoke(edge),baseHeight=paintedToe?.Invoke(edge);
            if(selectedCrest?.Invoke(edge) is float target)
            {
                if(locked[a])continue;
                if(locked[b])
                {
                    // Keep the drawn upper shelf even when the map has
                    // no editable sample on the lower side of this cut.
                    Hold(a,target);
                    continue;
                }
                float toe=baseHeight??native[b];
                if(target<=toe)continue;
                Seed(a);Seed(b);
                heights[a]=target;
                heights[b]=toe;
                fixedHeights[a]=fixedHeights[b]=true;
                selected.Add((a,b));
                if(!baseHeight.HasValue)
                {
                    for(int row=edge.Y+1;row<=edge.Y+Reach && !cuts.Contains(new(edge.X,row,true));row++)
                    {
                        int i=IndexAt(edge.X,row);
                        if(i<0 || locked[i] || manual.ContainsKey(i))break;
                        // Keep the lower surface native right up to the
                        // next cliff instead of smoothing the crest into it.
                        fixedHeights[i]=true;
                    }
                }
            }
            else if(!locked[a] && !locked[b] && visibleRise(edge) is float rise && rise>0)
            {
                Seed(a);Seed(b);
                // An explicit base pin can shift a paired front without
                // changing the drop measured between the two strokes.
                float toe=manual.TryGetValue(b,out float lower)?lower:
                    manual.TryGetValue(a,out float upper)?upper-rise:baseHeight??native[b];
                fixedHeights[a]=fixedHeights[b]=true;
                heights[b]=toe;
                heights[a]=toe+rise;
                if(openFaces?.Contains(edge)==true)selected.Add((a,b));
            }
            else if(crest.HasValue!=baseHeight.HasValue || (locked[a] || locked[b]) && crest.HasValue && baseHeight.HasValue)
            {
                // One guide fixes its own height. Keep the other side
                // on its existing terrain, including any explicit pin.
                Hold(a,crest??native[a]);
                Hold(b,baseHeight??native[b]);
            }
            else if(!locked[a] && !locked[b])
            {
                Seed(a);Seed(b);
            }

        }
        if(returns is {Count:>0})
        {
            foreach(var edge in ordered)
            {
                if(!returns.TryGetValue(edge,out var side))continue;
                int a=IndexAt(edge.Across.X,edge.Across.Y),b=IndexAt(edge.X,edge.Y);
                var front=side.Front;
                int upper=IndexAt(front.Across.X,front.Across.Y),lower=IndexAt(front.X,front.Y);
                if(upper<0 || lower<0 || !fixedHeights[upper])continue;
                float upperHeight=side.StartHeight is float start && side.EndHeight is float end?
                    (start+end)*.5f:heights[upper];
                Hold(side.RaisedPositive?b:a,upperHeight);
                Hold(side.RaisedPositive?a:b,heights[lower]);
            }

            // Seat the raised ground just inside an authored side/back.
            // A neighboring cut or explicit height holds its own boundary.
            foreach(var edge in ordered)
            {
                if(!returns.TryGetValue(edge,out var side) || !side.LevelGround)continue;
                var cell=side.RaisedPositive?(edge.X,edge.Y):edge.Across;
                int first=IndexAt(cell.Item1,cell.Item2);
                if(first<0 || locked[first] || !fixedHeights[first])continue;
                float level=heights[first];
                int direction=side.RaisedPositive?1:-1;
                int dx=edge.AlongX?0:direction,dy=edge.AlongX?direction:0;
                for(int step=1;step<4;step++)
                {
                    var next=(cell.Item1+dx,cell.Item2+dy);
                    var between=new CliffEdge(Math.Max(cell.Item1,next.Item1),Math.Max(cell.Item2,next.Item2),edge.AlongX);
                    int i=IndexAt(next.Item1,next.Item2);
                    if(i<0 || locked[i] || cuts.Contains(between) ||
                        fixedHeights[i] && Math.Abs(heights[i]-level)>.001f)break;
                    Hold(i,level);
                    cell=next;
                }
            }
        }

        // A measured open wall needs a seated lip and toe. Keep the
        // immediately adjacent floor level before blending into stock.
        foreach(var edge in ordered)
        {
            bool fitted=courses?.ContainsKey(edge)==true;
            if(!fitted && openFaces?.Contains(edge)!=true)continue;
            int upper=IndexAt(edge.X,edge.Y-1),lower=IndexAt(edge.X,edge.Y);
            if(!fixedHeights[upper] || !fixedHeights[lower] || heights[upper]<heights[lower])continue;
            for(int step=1;step<=3;step++)
            {
                int row=edge.Y-1-step;
                int i=IndexAt(edge.X,row);
                if(i<0 || locked[i] || fixedHeights[i] && Math.Abs(heights[i]-heights[upper])>.001f ||
                    cuts.Contains(new(edge.X,row+1,true)))break;
                Hold(i,heights[upper]);
            }
            if(!fitted)continue;
            for(int step=1;step<=3;step++)
            {
                int row=edge.Y+step,i=IndexAt(edge.X,row);
                if(i<0 || locked[i] || fixedHeights[i] && Math.Abs(heights[i]-heights[lower])>.001f ||
                    cuts.Contains(new(edge.X,row,true)))break;
                Hold(i,heights[lower]);
            }
        }

        void Hold(int i,float z)
        {
            if(locked[i] || fixedHeights[i])return;
            Seed(i);
            fixedHeights[i]=true;
            heights[i]=z;
        }
        HasChanges=queue.Count!=0;
        if(!HasChanges){corners=Array.Empty<float>();return;}

        var active=new List<int>();
        var links=new int[heights.Length*4];
        while(queue.TryDequeue(out int i))
        {
            if(distance[i]>=Reach)continue;
            active.Add(i);
            var neighbors=links.AsSpan(i*4,4);
            Links(i,neighbors);
            foreach(int n in neighbors)
            {
                if(n<0 || locked[n] || distance[n]!=byte.MaxValue)continue;
                distance[n]=(byte)(distance[i]+1);
                queue.Enqueue(n);
            }
        }

        // Alternate passes to keep the relaxation symmetric. The outer
        // four rings favour the measured terrain as they approach the seam.
        for(int pass=0;pass<140;pass++)
        {
            float changed=0;
            for(int k=0;k<active.Count;k++)
            {
                int i=active[(pass&1)==0?k:active.Count-1-k];
                if(fixedHeights[i])continue;
                var neighbors=links.AsSpan(i*4,4);
                float bias=Math.Max(0,distance[i]-(Reach-5))*.22f+.025f;
                float total=native[i]*bias,weight=bias;
                foreach(int n in neighbors)
                {
                    if(n<0)continue;
                    total+=heights[n];
                    weight++;
                }
                float value=total/weight;
                changed=Math.Max(changed,Math.Abs(value-heights[i]));
                heights[i]=value;
            }
            if(changed<.003f && pass>8)break;
        }
        corners=new float[4*heights.Length];
        for(int row=0;row<=height;row++)
        for(int col=0;col<=width;col++)
            Vertex(col,row);

        // Retain the chosen altitude along the lip, including at the
        // end of an open stroke where the relaxation can wrap around.
        foreach(var (upper,lower) in selected)
        {
            corners[upper*4+2]=corners[upper*4+3]=heights[upper];
            corners[lower*4]=corners[lower*4+1]=heights[lower];
        }
        foreach(var edge in ordered)
        {
            int a=IndexAt(edge.Across.X,edge.Across.Y),b=IndexAt(edge.X,edge.Y);
            if(courses?.TryGetValue(edge,out var course)==true && fixedHeights[a] && fixedHeights[b])
            {
                var start=courseEnd?.Invoke(edge,false)??course;
                var end=courseEnd?.Invoke(edge,true)??course;
                corners[a*4+3]=start.Crest+heights[a]-course.Crest;
                corners[a*4+2]=end.Crest+heights[a]-course.Crest;
                corners[b*4]=start.Base+heights[b]-course.Base;
                corners[b*4+1]=end.Base+heights[b]-course.Base;
            }
            else if(returns?.TryGetValue(edge,out var side)==true &&
                side.StartHeight is float first && side.EndHeight is float last)
            {
                int upper=side.RaisedPositive?b:a;
                if(!fixedHeights[upper])continue;
                var (start,end)=edge.AlongX?(side.RaisedPositive?(0,1):(3,2)):
                    (side.RaisedPositive?(0,3):(1,2));
                corners[upper*4+start]=first;
                corners[upper*4+end]=last;
            }
        }

        bool Contains(int cx,int cy)=>IndexAt(cx,cy)>=0;

        void Vertex(int col,int row)
        {
            int a=Index(col-1,row-1),b=Index(col,row-1),c=Index(col,row),d=Index(col-1,row);
            Span<int> around=stackalloc int[]{a,b,c,d};
            Span<int> groups=stackalloc int[]{0,1,2,3};
            int cx=col+X,cy=row+Y;
            Join(0,1,new(cx,cy-1,false),around,groups);
            Join(1,2,new(cx,cy,true),around,groups);
            Join(2,3,new(cx,cy,false),around,groups);
            Join(3,0,new(cx-1,cy,true),around,groups);
            for(int k=0;k<4;k++)
            {
                if(around[k]<0)continue;
                float total=0;
                int n=0;
                for(int j=0;j<4;j++)
                    if(around[j]>=0 && groups[j]==groups[k]){total+=heights[around[j]];n++;}
                corners[around[k]*4+(k+2)%4]=total/n;
            }
        }

        void Join(int a,int b,CliffEdge edge,Span<int> around,Span<int> groups)
        {
            if(around[a]<0 || around[b]<0 || cuts.Contains(edge))return;
            int previous=groups[b],next=groups[a];
            for(int j=0;j<groups.Length;j++)if(groups[j]==previous)groups[j]=next;
        }
    }

    int IndexAt(int x,int y)
    {
        int u=x-X,v=y-Y;
        return (uint)u<width && (uint)v<height?v*width+u:-1;
    }
    void Links(int i,Span<int> next)
    {
        int x=i%width+X,y=i/width+Y;
        next[0]=cuts.Contains(new(x,y,false))?-1:IndexAt(x-1,y);
        next[1]=cuts.Contains(new(x+1,y,false))?-1:IndexAt(x+1,y);
        next[2]=cuts.Contains(new(x,y,true))?-1:IndexAt(x,y-1);
        next[3]=cuts.Contains(new(x,y+1,true))?-1:IndexAt(x,y+1);
    }
    internal bool Changed(int x,int y)
    {
        int i=IndexAt(x,y);
        return i>=0 && distance[i]<Reach;
    }

    internal bool Cuts(CliffEdge edge)=>cuts.Contains(edge);
    internal float Sample(int x,int y,float u,float v)
    {
        int i=IndexAt(x,y);
        if(i<0)return 0;
        var z=corners.AsSpan(i*4,4);
        float Lerp(float a,float b,float t)=>a+(b-a)*t;
        float top=Lerp(z[0],z[1],u),bottom=Lerp(z[3],z[2],u);
        float z0=(z[0]+z[1]+z[2]+z[3])*.25f;
        // A centre pin is exact while all uncut endpoints remain shared.
        return Lerp(top,bottom,v)+(heights[i]-z0)*16*u*(1-u)*v*(1-v);
    }
}
