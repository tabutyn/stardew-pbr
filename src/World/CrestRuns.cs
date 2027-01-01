namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    // Matching native ports connect a horizontal rim to the side wall,
    // independent of map, draw layer or iteration order. The whole run
    // shares a seat. Each pair names the cells on either side of its cut.
    sealed class CrestRun
    {
        internal readonly List<int> Cells=new();
        internal readonly List<(int Lower,int Upper)> Contacts=new();
        internal void Constrain(int[] region,int width,Action<int,int,int,Evidence> connect)
        {
            var lows=new HashSet<int>();
            var highs=new HashSet<int>();
            for(int i=0;i<Contacts.Count;i++)
            {
                var (a,b)=Contacts[i];
                int low=a<0?-1:region[a],high=b<0?-1:region[b];
                if(low>=0)lows.Add(low);
                if(high>=0)highs.Add(high);
                if(low>=0 && high>=0)
                {
                    int dx=Math.Abs(b-a)==2?(b-a)/2:0;
                    connect(high,low,1,new(Cells[i]%width,Cells[i]/width,dx==0?"rear crest":"side crest",2,Dx:dx));
                }
            }
            // A field may touch just one arm of a bend. Only infer a
            // cross-arm pair when the landing on each side is unambiguous.
            if(lows.Count==1 && highs.Count==1)
                connect(highs.Single(),lows.Single(),1,new(Cells[0]%width,Cells[0]/width,"cross-arm",1));
        }

        // A descending cap can supply a complete, rigid landing. Only
        // use it when the whole edge fits and all terminals agree.
        internal int? Terminal(SpriteLandscape land,TerrainSpriteMap map,TerrainSprite?[] owners,int levels)
        {
            int? seat=null;
            int width=land.Width;
            var grid=land.grid;
            foreach(int i in Cells)
            {
                if(i+width>=grid.Length || grid[i+width] is not {Asset:{Kind:ReliefKind.Cap,Boundary:{North:>=0} port}} cap ||
                    grid[i].Asset!.Boundary?.LowerPort!=port.North || cap.Mount!=MathF.Round(cap.Mount))continue;
                int height=(int)cap.Mount;
                // Compare against the selected body. A standard cap
                // cannot move both levels of a double-height return.
                var model=grid[i].Asset!;
                model=Body(model,levels);
                if(VerticalGap(new(model,0){Seat=height},cap)>.001f)continue;
                if(seat!=null && seat!=height)return null;
                seat=height;
            }
            if(seat==null)return null;
            // A cap can anchor a free end. It cannot move a stacked
            // layer or a second, independently seated wall with it.
            foreach(int i in Cells)
            {
                int x=i%width,y=i/width;
                if(map.TerrainStack(x,y,owners[i]).Skip(1).Any(piece=>piece.Tile.Barrier) ||
                    Other(x-1,y) || Other(x+1,y) || Other(x,y-1) || Other(x,y+1))return null;
                bool Other(int u,int v)
                {
                    var p=land.At(u,v);
                    if(p.Asset==null || Cells.Contains(v*width+u))return false;
                    return v!=y+1 || p.Asset.Kind!=ReliefKind.Cap ||
                        grid[i].Asset!.Boundary?.LowerPort!=p.Asset.Boundary?.North || p.Mount!=seat;
                }
            }
            return seat;
        }

        // A rear or side edge can expose several storeys. Select a rigid
        // profile only if every pair of distinct terraces agrees.
        internal int RiseLevels(int[] region,Placement[] floor)
        {
            int levels=0;
            foreach(var (a,b) in Contacts)
            {
                if(a<0 || b<0 || region[a]<0 || region[b]<0 || region[a]==region[b])continue;
                int delta=floor[b].Level-floor[a].Level;
                if(delta is not (2 or 3) || levels!=0 && levels!=delta)return 1;
                levels=delta;
            }
            return Math.Max(1,levels);
        }

        internal static SpriteTile Body(SpriteTile model,int levels)=>levels switch
        {
            2=>SpriteTile.Get(new(SpriteTile.TallRim,model.Key.Id)),
            3=>SpriteTile.Get(CliffSpan.RimKey(4+2*SpriteTile.Rise/16,model.Key.Id)),
            _=>model
        };

        internal int Base(int[] region,Placement[] floor,int rise)
        {
            var seats=new Dictionary<int,int>();
            void Vote(int cell,int offset)
            {
                if(cell<0 || region[cell]<0)return;
                int z=floor[cell].Level-offset;
                seats[z]=seats.GetValueOrDefault(z)+1;
            }
            foreach(var (a,b) in Contacts){Vote(a,0);Vote(b,rise);}
            return seats.OrderByDescending(k=>k.Value).ThenByDescending(k=>k.Key).FirstOrDefault().Key;
        }
    }

    // Resolve a measured side return once for the whole loop. A path
    // outside the bend is one field even when it touches several arms.
    // Don't change an independently anchored field or cross an opening.
    void LevelConnectedRims(List<CrestRun> runs,int[] region,TerrainSpriteMap map)
    {
        foreach(var run in runs)
        {
            var heads=run.Cells.Where(i=>i>=Width && spans.Contains(i-Width) &&
                grid[i-Width].Asset!.Key.Family is CliffSpan.West or CliffSpan.East).Select(i=>i-Width).ToArray();
            if(heads.Length==0)continue;
            int length=grid[heads[0]].Asset!.Key.Id/CliffSpan.Stride;
            int low=grid[heads[0]].Z;
            int high=low+(int)CliffSpan.Rise(length);
            if(heads.Any(i=>grid[i].Z!=low || grid[i].Asset!.Key.Id/CliffSpan.Stride!=length) ||
                run.Cells.Any(i=>stairReturns.ContainsKey(i) || map.HasAssignment(i%Width,i/Width) ||
                !spans.Contains(i) && (!SpriteTile.Rim(grid[i].Asset!.Key) || grid[i].Z!=low) ||
                spans.Contains(i) && (grid[i].Asset!.Key.Family is not (CliffSpan.West or CliffSpan.East) ||
                    grid[i].Z!=low || grid[i].Asset!.Key.Id/CliffSpan.Stride!=length)))continue;
            var fields=new HashSet<int>();
            foreach(var (_,b) in run.Contacts)
                if(b>=0 && region[b]>=0 && grid[b].Z==low+SpriteTile.Rise)fields.Add(region[b]);
            if(fields.Count==0)continue;
            var cells=run.Cells.ToHashSet();
            bool blocked=false;
            var ground=new List<int>();
            for(int i=0;i<region.Length && !blocked;i++)
            {
                if(!fields.Contains(region[i]))continue;
                ground.Add(i);
                blocked=grid[i].Asset!=null || grid[i].Z!=low+SpriteTile.Rise ||
                    grades.ContainsKey(i) || approaches.ContainsKey(i) || map.HasAssignment(i%Width,i/Width) ||
                    map.Tracks.Contains(i%Width,i/Width) || Surface(i%Width,i/Width)?.Kind==ReliefKind.Flight ||
                    i%Width>0 && Other(i-1) || i%Width+1<Width && Other(i+1) ||
                    i>=Width && Other(i-Width) || i+Width<region.Length && Other(i+Width);
            }
            bool Other(int i)=>!fields.Contains(region[i]) && !cells.Contains(i);
            if(blocked)continue;
            foreach(int i in ground)grid[i]=new(null,0){Seat=high};
            foreach(int i in run.Cells)
            {
                if(spans.Contains(i))continue;
                grid[i]=grid[i] with {Asset=SpriteTile.Get(CliffSpan.RimKey(length,grid[i].Asset!.Key.Id))};
            }
        }
    }

    void ConnectRearDiagonals(TerrainSpriteMap map)
    {
        for(int i=0;i<grid.Length;i++)
        {
            var p=grid[i];
            if(p.Asset is not { Boundary:{ } edge } a || a.Maximum>2*SpriteTile.Rise ||
                !CliffBoundary.CanSweep(SpriteTile.RimSource(a.Key)) ||
                map.HasAssignment(i%Width,i/Width))continue;
            if(i+Width<grid.Length && grid[i+Width].Asset?.Boundary?.North==edge.LowerPort)continue;
            int dx=edge.LowerPort==CliffBoundary.Right?1:-1;
            if(!edge.Sweeps && (At(i%Width+dx,i/Width+1).Asset?.Boundary is not { } next ||
                !edge.Continues(next,dx)))continue;
            grid[i]=p with {Asset=SpriteTile.Get(SpriteTile.Across(a.Key,(int)a.Maximum))};
        }
    }

    List<CrestRun> CrestRuns()
    {
        var runs=new List<CrestRun>();
        var seen=new bool[grid.Length];
        for(int start=0;start<grid.Length;start++)
        {
            if(seen[start] || grid[start].Asset is not {Front:false})continue;
            var run=new CrestRun();
            runs.Add(run);
            run.Cells.Add(start);
            seen[start]=true;
            for(int h=0;h<run.Cells.Count;h++)
            {
                int i=run.Cells[h],x=i%Width,y=i/Width;
                var tile=grid[i].Asset!;
                int west=x>0?i-1:-1,east=x+1<Width?i+1:-1;
                int north=y>0?i-Width:-1,south=y+1<Height?i+Width:-1;
                run.Contacts.Add(tile.Kind switch {
                    ReliefKind.WestHigh=>(east,west),
                    ReliefKind.EastHigh=>(west,east),
                    _=>(north,south)
                });
                if(tile.Boundary is not { } edge)continue;
                Add(west,edge.West,At(x-1,y).Asset?.Boundary?.East);
                Add(east,edge.East,At(x+1,y).Asset?.Boundary?.West);
                Add(north,edge.North,At(x,y-1).Asset?.Boundary?.LowerPort);
                Add(south,edge.LowerPort,At(x,y+1).Asset?.Boundary?.North);

                // A rear lip ending at a corner meets the start of the
                // next lip one column AND one row away. A straight side
                // can enter the first diagonal at its outside shoulder.
                foreach(int dx in new[]{-1,1})
                {
                    if((uint)(x+dx)>=Width)continue;
                    if(At(x+dx,y+1).Asset?.Boundary is {} down && edge.Continues(down,dx))
                        Add(i+Width+dx,0,0);
                    if(At(x+dx,y-1).Asset?.Boundary is {} up && up.Continues(edge,-dx))
                        Add(i-Width+dx,0,0);
                }
            }
            void Add(int j,int port,int? other)
            {
                if(j<0 || seen[j] || port<0 || port!=other || grid[j].Asset!.Front)return;
                seen[j]=true;
                run.Cells.Add(j);
            }
        }
        return runs;
    }
}
