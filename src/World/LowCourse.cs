namespace StardewPBR;

// Two-frame stone courses use a 24-pixel step. Diagonal pairs advance
// one frame in plan across two columns. The long diagonal connects a
// tall course to the short one on the same lower landing.
internal static class LowCourse
{
    internal const int Rise=24;
    // Both windings are painted on the sheet. Construct their shared
    // vertices in the same orientation, reversing the horizontal axis.
    internal static int Forward(int id)=>id switch {
        471=>404,487=>420,503=>436,519=>452,
        486=>421,502=>437,518=>453,501=>438,517=>454,516=>455,
        _=>id
    };
    internal static int Row(int id)=>Forward(id) switch {
        368 or >=371 and <=377 or 380 or 381 or >=384 and <=387 or 394 or 395 or
            404 or 417 or 418 or 421 or 438 or 455=>0,
        392 or 393 or 396 or 397 or 420 or 436 or 437=>1,
        >=388 and <=391 or >=400 and <=403 or >=408 and <=413 or 433 or 434 or
            452 or 453 or 454=>3,
        _=>-1
    };
    internal static bool Rim(SpriteKey key)=>key.Family==CliffSpan.Rim && key.Id/4096==2;
    internal const string Cap="shortCap";
    internal static bool Is(SpriteKey key)=>key.Family==Cap ||
        key.Family=="outdoorsTileSheet2" && Row(key.Id)>=0;
    internal static int Profile(SpriteKey key)=>key.Family!=Cap?key.Id:key.Id switch {
        441=>368,444=>371,445=>384,446=>385,_=>throw new ArgumentOutOfRangeException(nameof(key))
    };
    internal static SpriteKey Original(SpriteKey key)=>key.Family==Cap?new("outdoorsTileSheet",key.Id):key;
}

internal sealed partial class SpriteLandscape
{
    HashSet<int>? lowLandings;
    readonly List<Port> lowPorts=new();
    internal bool LowLanding(int x,int y)=>lowLandings?.Contains(y*Width+x)==true;

    // The same grass edge can border a tall or a short front. Follow
    // matching ports around the turn before adding any field constraints.
    void CollectLowRims(Dictionary<int,SpriteTile> stones,List<CrestRun> runs,int[] region,TerrainSpriteMap map)
    {
        var shortRuns=new HashSet<CrestRun>();
        bool Native(CrestRun run)=>run.Cells.All(i=>SpriteTile.Rim(grid[i].Asset!.Key) &&
            !map.HasAssignment(i%Width,i/Width));
        foreach(var run in runs)
            if(Native(run) && run.Cells.Any(i=>grid[i].Asset!.Boundary is {LowerPort:>=0} &&
                stones.TryGetValue(i+Width,out var s) && s.Row==0))shortRuns.Add(run);
        if(shortRuns.Count==0)return;

        // An overlapping turn or one clear frame can interrupt a rear
        // strip. Require two independent short shoulders on opposite
        // sides, and leave the intervening ground in its own layer.
        var anchored=shortRuns.SelectMany(r=>r.Cells).ToHashSet();
        foreach(var run in runs)
        {
            if(shortRuns.Contains(run) || !Native(run) ||
                !run.Cells.All(i=>grid[i].Asset!.Boundary is {South:<0,North:<0}))continue;
            bool EndsAt(int i,int d)
            {
                int x=i%Width+d;
                if((uint)x>=Width)return false;
                int j=i+d;
                if(grid[j].Asset==null && (uint)(x+d)<Width)j+=d;
                if(!anchored.Contains(j) || grid[j].Asset!.Boundary is not {Rear:true} edge)return false;
                int lip=grid[i].Asset!.Boundary!.Value.Exit(d);
                return lip>=0 && (edge.Exit(-d)==lip || edge.Turn && edge.Exit(d)==lip);
            }
            if(EndsAt(run.Cells.Min(),-1) && EndsAt(run.Cells.Max(),1))shortRuns.Add(run);
        }
        foreach(var run in shortRuns)
        {
            runs.Remove(run);
            foreach(int i in run.Cells)
            {
                stones[i]=SpriteTile.Get(CliffSpan.RimKey(2,grid[i].Asset!.Key.Id));
                grid[i]=default;
                region[i]=-1;
            }
        }
    }

    // A second course height cannot be expressed as a number of high
    // storeys. Solve the physical separation from the shared edge of two
    // stamps, before deciding how to fill the open ground between them.
    Stair[] PlaceLowCourses(Dictionary<int,SpriteTile> stones,TerrainSpriteMap map)
    {
        const int step=LowCourse.Rise;
        var graph=new FieldConstraints(grid.Length);
        var links=new List<(int A,int B,int Delta,int Score)>();

        foreach(var (i,tile) in stones)
        {
            grid[i]=new(tile,grid[i].Level){Connected=true};
        }
        var regions=grid.Select(p=>p.Asset==null?-1:-2).ToArray();
        // A missing stamp between opposed rim ports is a break in the
        // flood, not a flat route through the back of the shelf.
        foreach(var (i,tile) in stones)
            if(tile.Boundary is {East:>=0} edge && i%Width+2<Width && regions[i+1]==-1 &&
                stones.TryGetValue(i+2,out var next) && next.Boundary?.West==edge.East)
                regions[i+1]=-2;
        // Treads and opposed taper tips connect two landings. Leaving
        // this passage in the flood would level both benches together.
        var openings=new List<(int Top,int End,int Rail)>();
        foreach(var (i,tile) in stones)
        {
            if(!LowCourse.Is(tile.Key))continue;
            int x=i%Width,y=i/Width;
            if(tile.Key.Id==455 && x+2<Width && regions[i+1]==-1)
            {
                for(int j=i+2-Width;j<=i+2+Width;j+=Width)
                    if(stones.TryGetValue(j,out var tip) && tip.Key.Id==516)
                        regions[i+1]=-2;
            }
            if(LowCourse.Profile(tile.Key)!=371 || y==0 || y+2>=Height)continue;
            int end=x+1;
            while(end<Width && regions[y*Width+end]==-1 &&
                map.ModelId(end,y,"Back")==338 && map.ModelId(end,y+1,"Back")==339 &&
                regions[(y+1)*Width+end]==-1)end++;
            int right=y*Width+end;
            if(end==x+1 || end>=Width || !stones.TryGetValue(right,out var side) ||
                LowCourse.Profile(side.Key)!=368 ||
                !stones.TryGetValue(i+Width,out var left) || LowCourse.Profile(left.Key)!=387 ||
                !stones.TryGetValue(right+Width,out var foot) || LowCourse.Profile(foot.Key)!=384)continue;
            openings.Add((i+1,right,i));
            for(int j=i+1;j<right;j++)regions[j]=regions[j+Width]=-2;
        }
        var areas=FindFields(regions);
        var fields=new Dictionary<int,int>();
        for(int i=0;i<grid.Length;i++)
            if(regions[i]>=0)
            {
                if(!fields.TryAdd(regions[i],i))graph.Link(i,fields[regions[i]],0);
            }
        lowLandings=new();
        foreach(int i in stones.Keys)
        {
            lowLandings.Add(i);
            int x=i%Width,y=i/Width;
            Edge(i-1,-1,0);Edge(i+1,1,0);Edge(i-Width,0,-1);Edge(i+Width,0,1);
            void Edge(int j,int dx,int dy)
            {
                if((uint)(x+dx)>=Width || (uint)(y+dy)>=Height)return;
                var other=grid[j].Asset;
                if(other!=null && (j<i || !stones.ContainsKey(j)))return;
                var edge=new Port(x,y,dx,dy);
                if(other==null)
                {
                    lowPorts.Add(edge);
                    if(regions[j]<0)return;
                }
                Span<int> votes=stackalloc int[3];
                for(int u=0;u<16;u++)
                {
                    var a=edge.Edge(this,u,false);
                    var b=other==null?(A:0f,B:0f):edge.Edge(this,u,true);
                    float d=(b.A+b.B-a.A-a.B)*.5f+grid[i].Z-(other==null?0:grid[j].Z);
                    int k=(int)MathF.Round(d/step);
                    if(Math.Abs(k)<=1 && Math.Abs(d-k*step)<.01f)votes[k+1]++;
                }
                int best=votes[1];
                int delta=0;
                for(int k=-1;k<=1;k+=2)
                    if(votes[k+1]>best){best=votes[k+1];delta=k*step;}
                if(best>=4)links.Add((i,j,delta,best));
            }
        }
        // The body has precedence over a path that winds around its
        // exposed end. Group all landings of a field before voting.
        foreach(var (a,b,delta,_) in links.Where(e=>regions[e.B]<0).OrderByDescending(l=>l.Score))
            graph.Link(a,b,delta);
        foreach(var (top,end,rail) in openings)
        {
            graph.Link(rail,end,0);
            for(int j=top;j<end;j++)
            {
                if(regions[j-Width]>=0)graph.Link(j-Width,rail,step);
                if(regions[j+2*Width]>=0)graph.Link(j+2*Width,rail,0);
            }
        }
        var counts=new Dictionary<(int A,int B,int Separation),int>();
        foreach(var (a,b,delta,score) in links)
        {
            if(regions[b]<0)continue;
            int root=graph.Find(a);
            var key=(root,fields[regions[b]],delta-graph.Rise[a]);
            counts[key]=counts.GetValueOrDefault(key)+score;
        }
        foreach(var entry in counts.OrderByDescending(p=>p.Value))
            graph.Link(entry.Key.A,entry.Key.B,entry.Key.Separation);
        var anchors=new Dictionary<int,int>();
        foreach(var field in fields.OrderByDescending(kv=>areas[kv.Key]))
        {
            int root=graph.Find(field.Value);
            anchors.TryAdd(root,graph.Rise[field.Value]);
        }
        for(int i=0;i<grid.Length;i++)
        {
            int root=graph.Find(i);
            int rise=graph.Rise[i]-anchors.GetValueOrDefault(root);
            if(rise==0)continue;
            grid[i]=grid[i] with {Seat=grid[i].Seat+rise};
            lowLandings.Add(i);
        }
        var result=flights;
        foreach(var (top,end,rail) in openings)
        {
            int x=top%Width,y=top/Width,low=grid[rail].Z;
            int index=result.Length;
            Array.Resize(ref result,index+1);
            result[index]=new(x*16,y*16,(y+2)*16,low,(end-top)*16)
            {
                Course=step,Frames=new[]{Surface(x,y),Surface(x,y+1)}
            };
            for(int dy=0;dy<2;dy++)
            {
                stairReturns[rail+dy*Width]=stairReturns[end+dy*Width]=index;
                for(int i=top;i<end;i++)
                {
                    lowLandings.Add(i+dy*Width);
                    grid[i+dy*Width]=new(null,0){Seat=low};
                }
            }
        }
        foreach(var p in lowPorts)
        {
            int i=(p.Y+p.Dy)*Width+p.X+p.Dx;
            lowLandings.Add(i);
        }
        foreach(int i in lowLandings)
        {
            // A shifted landing can also reach a full-size shoulder.
            // The original rock still owns that edge, including its cap.
            if(grid[i].Asset==null)
            {
                int x=i%Width,y=i/Width;
                Tie(x-1,y,1,0);Tie(x+1,y,-1,0);
                Tie(x,y-1,0,1);Tie(x,y+1,0,-1);
                void Tie(int u,int v,int dx,int dy)
                {
                    if(At(u,v).Asset!=null && !stones.ContainsKey(v*Width+u))lowPorts.Add(new(u,v,dx,dy));
                }
            }
            grades.Remove(i);
            approaches.Remove(i);
        }
        return result;
    }
}
