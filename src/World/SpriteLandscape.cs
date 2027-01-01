namespace StardewPBR;

// Levels depend on the structural layout. Permanent foreground alpha
// affects only the exposed joins. Captures select a window of this assembly.
internal sealed partial class SpriteLandscape
{
    internal readonly record struct Placement(SpriteTile? Asset,int Level)
    {
        internal int Seat {get;init;}=0;
        internal bool Connected {get;init;}=false;
        internal int Z=>Level*SpriteTile.Rise+Seat;
        // A clipped course can stack in either direction from the known
        // landing. Preserve the fractional socket shift in both Y and Z.
        internal float Infill {get;init;}=0;
        internal float Mount=>Z+Infill;
        internal Terrain.BankCell Cell(int u,int v)=>Asset!.Cell(u,v);
    }
    // The exact same socket is used for the height field and for joining
    // adjacent measured terrain. A split tile can expose a different layer
    // on each side of the edge, so the placement alone is insufficient.
    internal Terrain.BankCell Socket(int x,int y)
    {
        var p=At(x/16,y/16);
        int u=x&15,v=y&15;
        Terrain.BankCell c;
        float z;
        if(Layers(x/16,y/16) is { } split)
        {
            if(!split.Covered(v*16+u))return default;
            ref readonly var part=ref split.At(v*16+u);
            c=part.Mesh.Cell(u,v);
            z=part.Z+(part.Layer.Tile.Barrier?p.Infill:0);
        }
        else
        {
            if(p.Asset==null)
            {
                // Cover the full tread and the part of the first tile
                // below its approach with the same profile publication uses.
                foreach(var run in flights)
                    if(y>=run.Top && y<run.Bottom && x>=run.X && x<run.X+run.Width)
                        return run.Surface(x,y);
                if(Approach(x/16,y/16) is { } approach && v*16+u<approach.Length)return approach[v*16+u];
                if(Grade(x/16,y/16,out var g))
                    return new(g.Z(u,y),g.Z(u+1,y),g.Z(u+1,y+1),g.Z(u,y+1));
                return new(p.Z,p.Z,p.Z,p.Z);
            }
            c=p.Cell(u,v);
            z=p.Mount;
        }
        return new(c.A+z,c.B+z,c.C+z,c.D+z);
    }

    // The connection to the next cliff fixes the width of this side.
    // The stair head includes the two open pixels on each cheek.
    internal readonly record struct Shoulder(int Tiles,int Lip=0)
    {
        internal bool Closed=>Lip>0;
        internal int Span=>Tiles*16-(Closed?CliffBoundary.Left:0);
        internal int Radius=>Math.Max(1,Span-CliffBoundary.Left);
        internal int SideTiles {get;init;}=0;
        internal int SouthRun=>Closed?(1+SideTiles)*16-Lip%16:0;
        internal bool Apron {get;init;}=false;
        internal int Columns=>Tiles+(Apron?1:0);
        internal int Outside=>Columns*16-Span;
    }

    // One lower surface in world coordinates. Open slopes fade with distance
    // to the top step. At a closed return the connected edge also controls
    // the height at the last corner and along its south-facing continuation.
    internal readonly record struct Stair(int X,int Top,int Bottom,int Low,int Width=32)
    {
        internal float Rise=>Reconstruction.Game.StairRise(Bottom-Top);
        internal float Board=>Low+Rise;
        internal int EntranceDrop {get;init;}=0;
        internal int Course {get;init;}=SpriteTile.Rise;
        internal float Shelf=>Low+Course+EntranceDrop;
        internal float Radius {get;init;}=Width+16;
        internal int Reach=>(int)MathF.Ceiling(Radius+(Shelf-Board));
        internal Shoulder West {get;init;}=default;
        internal Shoulder East {get;init;}=default;
        internal ReadOnlyMemory<SpriteTile?> Frames {get;init;}=default;
        internal float Profile(int row)
        {
            if(row<Top)return Approach(X,row);
            if(row>=Bottom)return Low;
            var tile=Frames.IsEmpty?null:Frames.Span[row/16-Top/16];
            float projected=tile?.Kind==ReliefKind.Flight
                ?(row&~15)+StairTreads.Row(tile.Key,row&15):row;
            return Low+Reconstruction.Game.StairRise(Bottom-projected);
        }

        float Across(float x)=>Math.Max(0,Math.Max(X-x,x-X-Width)-CliffBoundary.Left);

        StairLanding Landing=>new(Shelf,Board,Radius);
        StairLanding.Side Side(float x)
        {
            var side=x<X?West:East;
            return new(side.Radius,side.Lip-Top,side.SouthRun,side.Outside);
        }

        internal float Ground(float x,float worldY)=>
            Landing.Ground(worldY-(Top+Board),Across(x),Side(x));

        internal float Approach(int x,int row)=>Landing.Height(row-Top,Across(x),Side(x));

        // Sprite masks can expose a tread beyond the nominal stair width.
        // The tread itself is rigid. Its hidden neighbour uses Approach.
        float Vertex(int x,int row)=>row>=Top?Profile(row):Approach(x,row);
        internal Terrain.BankCell Surface(int x,int row,float seat=0)=>new(
            Vertex(x,row)-seat,Vertex(x+1,row)-seat,Vertex(x+1,row+1)-seat,Vertex(x,row+1)-seat);
    }

    // Solid ground behind a tall retaining wall has two constraints.
    // Meet the incoming slope at the outside of the cut and the walkable
    // approach on the inside. Only the buried soil is graded.
    internal sealed record BankSlope(int Edge,int Start,float[] Levels)
    {
        internal float At(int x,int y,float floor)
        {
            int row=y-Start;
            if((uint)row>=Levels.Length || Levels[row]<=floor)return floor;
            return floor+(Levels[row]-floor)*(1-Math.Abs(x-Edge)/(float)CliffBoundary.Right);
        }
    }

    internal BankSlope? LandingBank(int x,int y,Placement p,CliffBoundary lip,Stair? run)
    {
        if(!lip.Turn || run is not { } s)return null;
        int width=(int)(p.Mount+p.Asset!.Maximum-s.Shelf);
        int dir=lip.South==CliffBoundary.Right?1:-1;
        if(width<=0 || (uint)(x-dir)>=Width || At(x-dir,y).Asset!=null)return null;
        int edge=16*x+(dir>0?0:16),line=y*16+lip.Exit(-dir);
        int start=line+(int)s.Shelf;
        var heights=new float[width+1];
        Array.Fill(heights,float.NegativeInfinity);
        for(int row=line;row<line+width && row<Height*16;row++)
        {
            var bank=Socket(edge-(dir>0?1:0),row);
            float a=dir>0?bank.B:bank.A,b=dir>0?bank.C:bank.D;
            float begin=row+a,end=row+1+b;
            if(end<=begin)continue;
            for(int v=Math.Max(start,(int)MathF.Ceiling(begin));v<=Math.Min(start+width,end);v++)
                heights[v-start]=a+(b-a)*(v-begin)/(end-begin);
            if(end>=start+width)break;
        }
        return new(edge,start,heights);
    }

    internal readonly record struct Use(TerrainSprite Sprite,string Function,int Count);
    // A taper continues its top rail back across the supporting ground.
    // A conflict between two floors is absorbed in the approach on the
    // high side, never by rescaling the stone.
    internal readonly record struct Landing(float Left,float Right,float Plateau,int Crest,int Start)
    {
        internal float? EastPlateau {get;init;}=null;
        internal float Z(int u,int y)
        {
            float rail=Left+(Right-Left)*u/16;
            if(Start==Crest)return rail;
            float t=Math.Clamp((y-Start)/(float)(Crest-Start),0,1);
            float back=EastPlateau is float east?Plateau+(east-Plateau)*u/16:Plateau;
            return back+(rail-back)*t*t*(3-2*t);
        }
    }
    readonly Dictionary<int,Landing> grades=new();
    internal bool Grade(int x,int y,out Landing grade)=>grades.TryGetValue(y*Width+x,out grade);
    readonly Placement[] grid;
    readonly SpriteTile?[] surfaces;
    internal SpriteTile? Surface(int x,int y)=>surfaces[y*Width+x];
    readonly Stair[] flights;
    readonly Use[] uses;
    internal ReadOnlySpan<Stair> Flights=>flights;
    internal Stair? ReturnAt(int x,int y)=>stairReturns.TryGetValue(y*Width+x,out int j)?flights[j]:null;
    internal ReadOnlySpan<Use> Inventory=>uses;
    internal readonly int Width,Height,RegionCount;
    readonly bool seaBelowField;
    internal Placement At(int x,int y)=>(uint)x<Width && (uint)y<Height?grid[y*Width+x]:default;

    internal SpriteLandscape(TerrainSpriteMap map,Dictionary<int,int>? floors=null)
    {
        Width=map.Width;Height=map.Height;
        int n=Width*Height;
        grid=new Placement[n];
        layers=new LayerTile?[n];
        sources=new SpriteLayer?[n];
        surfaces=new SpriteTile?[n];
        var owners=new TerrainSprite?[n];
        Dictionary<int,SpriteTile>? shortStones=null;
        var region=new int[n];
        bool[]? water=null;
        Array.Fill(region,-1);
        // Resolve the stack in draw order. Keep a record of hidden and
        // decorative layers so missing geometry can be distinguished from
        // intentional paint. Animated inputs use their first authored frame.
        foreach(var (x,y,s) in map.Stamps())
        {
            int i=y*Width+x;
            var asset=map.Asset(s);
            if(s.Layer=="Back")surfaces[i]??=asset;
            if(s.Water)(water??=new bool[n])[i]=true;
            if(owners[i]!=null || !asset.Barrier)continue;
            owners[i]=s;
            // The generic grass cap appears above both families. The
            // toe directly below it identifies the socket it closes.
            if(asset.Key is {Family:"outdoorsTileSheet",Id:441 or 444 or 445 or 446} && y+1<Height &&
                !map.Assigned(s) && map.ShortFoot(x,y+1,asset.Key.Id))
                asset=SpriteTile.Get(new(LowCourse.Cap,asset.Key.Id));
            if(LowCourse.Is(asset.Key))
            {
                (shortStones??=new())[i]=asset;
                continue;
            }
            grid[i]=new(asset,0);
            region[i]=-2;
        }

        // Every classified stamp is structural. Connect the crest before
        // discovering ground fields, including turns at layer changes.
        var crests=CrestRuns();
        if(shortStones!=null)CollectLowRims(shortStones,crests,region,map);
        // A gap between aligned side sockets separates the two fields.
        // Keep the native floor here. There is no additional rock stamp.
        var saddles=new List<int>();
        for(int i=Width;i<n-Width;i++)
            if(region[i]==-1 && grid[i-Width].Asset is {EndsCourse:true,Side:true} toe &&
                grid[i+Width].Asset?.Kind==(toe.ShelfDirection<0?ReliefKind.WestHigh:ReliefKind.EastHigh) &&
                i%Width>0 && i%Width<Width-1 && region[i-1]==-1 && region[i+1]==-1 &&
                map.Wall(i%Width,i/Width)>=0)
            {
                region[i]=-2;
                saddles.Add(i);
            }

        var stairs=RegisterStairs(map,region);
        // A run-out is a ramp between two regions, just like a staircase.
        // Do not flood through the ramp and then raise individual columns
        // of what was supposed to be a single connected field.
        var cuts=SeparateTapers(region);
        var areas=FindFields(region,water,stairs);
        foreach(int i in cuts)region[i]=region[i+1];
        TraceStairReturns(stairs,region);
        RegionCount=areas.Count;
        int Region(int x,int y)=>(uint)x<Width && (uint)y<Height?region[y*Width+x]:-1;
        var edges=new Dictionary<(int High,int Low,int Courses),List<Evidence>>();
        void Connect(int high,int low,int courses,Evidence source)
        {
            if(high<0 || low<0 || high==low)return;
            var edge=(high,low,courses);
            if(!edges.TryGetValue(edge,out var group))edges.Add(edge,group=new());
            group.Add(source);
        }
        foreach(var flight in stairs)
            Connect(Region(flight.X,flight.Y-1),Region(flight.X,flight.Y+flight.Rows),1,
                new(flight.X,flight.Y,"stairs",n));
        // A field with stairs arriving from above and leaving below is a
        // middle landing. Keep its datum at zero, including on festival maps.
        int central=areas.Count==0?-1:areas.IndexOf(areas.Max());
        seaBelowField=central>=0 && edges.Keys.Any(e=>e.High==central) && edges.Keys.Any(e=>e.Low==central);
        var stacks=new List<(int X,int Start,int End,int Courses)>();
        for(int x=0;x<Width;x++)
        for(int y=0;y<Height;y++)
        {
            var tile=At(x,y).Asset;
            if(tile==null)continue;
            if(!tile.Front)continue;
            int first=y;
            float fall=0;
            do
            {
                var stone=At(x,y).Asset!;
                fall+=stone.Top-stone.Bottom;
                y++;
            }while(At(x,y).Asset?.Front==true);
            // A shelf can run four frames down the side without dropping
            // through the middle. Use the baked contacts, including the
            // flat foot, rather than counting every row as vertical stone.
            bool continuous=SelectDoubleCourse(x,first,y);
            int courses=continuous?2:Math.Max(1,(int)MathF.Ceiling(
                (fall+CliffSpan.Foot)/(SpriteTile.Rise+CliffSpan.Foot)-.5f));
            stacks.Add((x,first,y,courses));
            // Keep incomplete art in the assembly. Without both sockets
            // it cannot establish the difference between two landings.
            if(tile.StartsCourse && At(x,y-1).Asset!.EndsCourse)
                Connect(Region(x,first-1),Region(x,y),courses,new(x,first,
                    continuous?"continuous wall":"course",continuous?DoubleCourse.Rows*courses:y-first>=4?4:1,y));
            y--;
        }

        foreach(var run in crests)
            run.Constrain(region,Width,Connect);

        // Without stairs, a native open bed at the foot of the main field
        // also establishes a lower datum. A dry toe alone cannot do so.
        if(!seaBelowField && central>=0 && stairs.Count==0)
            seaBelowField=stacks.Any(s=>Region(s.X,s.Start-1)==central && Region(s.X,s.End)>=0 &&
                Region(s.X,s.End)!=central && ShoreFit.OpenBed("outdoorsTileSheet",25,
                    map.Tile(s.X,s.End,"Back"),map.Wall(s.X,s.End)>=0));
        // Place absolute supports in the graph before accepting any
        // relative height. Never overwrite a solved component afterwards.
        var anchors=new HashSet<int>();
        foreach(var run in map.Tracks.Runs)
        for(int x=run.Left;x<run.End;x++)
        for(int y=run.Row;y<run.Row+2;y++)
            if(Region(x,y) is int track && track>=0)anchors.Add(track);
        var datums=SolveLevels(areas,edges,seaBelowField,anchors);
        int Level(int r)=>r<0?0:datums[r];
        for(int i=0;i<n;i++)
            if(region[i]>=0)grid[i]=new(null,Level(region[i]));

        var graded=GradeCompoundFields(region,datums,edges);

        foreach(int i in saddles)
        {
            int a=grid[i-1].Z,b=grid[i+1].Z;
            grid[i]=new(null,Math.Min(a,b)/SpriteTile.Rise);
            if(a!=b)grades[i]=new(a,b,0,0,0);
        }

        var flexible=PlaceCourses(stacks,region,datums);
        // A grass return carries its field on its own upper surface.
        // A second wall below it must never lift it an extra storey.
        // Read the horizontal contact after all the shelves are seated.
        foreach(var (x,start,end,_) in stacks)
        for(int y=start;y<end;y++)
        {
            int i=y*Width+x;
            var stone=grid[i].Asset!;
            if(!stone.Side)continue;
            int field=x+stone.ShelfDirection;
            if(Region(field,y)<0)continue;
            int high=At(field,y).Level;
            // At a break in the map a return can see low, unclassified
            // fill on the inside, even though its outside socket is
            // physically joined to a complete rising course.
            var facing=At(x-stone.ShelfDirection,y);
            // A turn ending immediately in a new crest shares the
            // actual cap of its neighbour, not the nominal field level.
            if(y==start && end-start>=6 && At(x,y+1).Asset is {StartsCourse:true,Side:false} &&
                facing.Asset is {StartsCourse:true,Side:false} cap && !map.HasAssignment(x,y))
            {
                float delta=facing.Mount+cap.Top-stone.Top;
                grid[i]=new(stone,0){Infill=delta};
                spans.Add(i);
                continue;
            }
            grid[i]=new(stone,high-1);
        }
        foreach(var run in crests)
        {
            // Select a baked multi-storey return for the whole run or
            // none of it. Never stretch a model or split a connected seat.
            int levels=run.RiseLevels(region,grid);
            if(levels>1 && !run.Cells.All(i=>
                SpriteTile.Rim(grid[i].Asset!.Key) && !stairReturns.ContainsKey(i) &&
                owners[i] is { } source && !map.Assigned(source)))levels=1;
            int level=run.Base(region,grid,levels),seat=0;
            if(run.Terminal(this,map,owners,levels) is int terminal)
            {
                level=terminal/SpriteTile.Rise;
                seat=terminal%SpriteTile.Rise;
            }
            else foreach(int i in run.Cells)
                if(stairReturns.TryGetValue(i,out int index))
                {
                    var flight=stairs[index];
                    level=At(flight.X,flight.Y+flight.Rows).Level;
                    seat=0;
                    break;
                }
            if(!seaBelowField)level=Math.Max(0,level);
            foreach(int i in run.Cells)
            {
                var tile=CrestRun.Body(grid[i].Asset!,levels);
                grid[i]=new(tile,level){Seat=seat,Connected=run.Cells.Count>1};
            }
        }
        flights=stairs.Select(s=>new Stair(s.X*16,s.Y*16+s.Head,
            s.Bottom,
            At(s.X,s.Y+s.Rows).Z,s.Columns*16) {
                Frames=Enumerable.Range(s.Y,s.Rows).Select(y=>Surface(s.X,y)).ToArray()
            }).ToArray();
        foreach(var flight in flights)
            for(int y=flight.Top/16;y*16<flight.Bottom;y++)
            for(int x=flight.X/16;x<(flight.X+flight.Width)/16;x++)
                if(grid[y*Width+x].Asset==null)grid[y*Width+x]=new(null,flight.Low/SpriteTile.Rise);

        var lifted=AlignReturns();
        LockStairSides(stairs);
        StackInfill(stacks);
        TieTaperHeads(stacks,region);
        FitTrailEntrance();
        if(seaBelowField)SeatStackedReturns();
        if(graded!=null)flexible.ExceptWith(graded);
        if(flexible.Count!=0)GradeFields(flexible,region,stacks,stairs);
        BuildApproaches(region);
        JoinOpenShelves(region,stacks,lifted,floors);
        ConnectLandings();
        ConnectSpans(map,owners,crests,region);
        SelectCourseTurns(map);
        ConnectDiagonals(map,owners);
        if(shortStones!=null)flights=PlaceLowCourses(shortStones,map);
        ConnectRearDiagonals(map);
        SeatTerraces(map);
        SeatTimber(map);
        AssembleLayers(map,owners);
        // Painted openings and selected turn variants can expose different
        // sockets from the full stone. Grade only against the resolved layer.
        GradeSpanLandings(map);
        AssembleCliffEnds(map);
        if(water!=null)
        {
            SeatRearBanks(map,water);
            SeatCoveredWater(map,water);
        }
        // Measure after layer selection so the inventory sees the exposed pieces.
        conflicts=MeasureContacts(map,owners);
        uses=InventoryCounts(map,region,owners);
    }

    // Trace the stair opening before sampling any terrain. The two ends
    // can lie on different rows. A diagonal can leave through the top of
    // one sprite and enter through the bottom of the next. Do not stop
    // the lowering at that tile seam or move the adjacent upper field.
    readonly Dictionary<int,Terrain.BankCell[]> approaches=new();
    readonly HashSet<int> shelfFill=new();
    internal bool ShelfFill(int x,int y)=>shelfFill.Contains(y*Width+x);
    internal Terrain.BankCell[]? Approach(int x,int y)=>approaches.GetValueOrDefault(y*Width+x);

    // A path around the end of a bluff can put both contacts in the
    // same field. The height difference is local to the stone. Interpolate
    // a single surface over shared field vertices, stopping at other
    // courses, stair landings and the actual low-side contact.
    void JoinOpenShelves(int[] region,List<(int X,int Start,int End,int Courses)> stacks,
        HashSet<int> lifted,Dictionary<int,int>? floors)
    {
        var fields=new Dictionary<int,List<(int X,int Y)>>();
        foreach(var (x,start,end,_) in stacks)
        {
            if(start==0 || end==Height || end-start<3)continue;
            int field=region[(start-1)*Width+x];
            var head=At(x,start);
            if(field<0 || field!=region[end*Width+x] && !grades.ContainsKey(end*Width+x) || !head.Asset!.StartsCourse ||
                head.Asset.Side || !At(x,end-1).Asset!.EndsCourse || Grade(x,start-1,out _) ||
                head.Z!=At(x,start-1).Z)continue;
            if(!fields.TryGetValue(field,out var pins))fields.Add(field,pins=new());
            pins.Add((x,start));
        }
        // The high rail of the rigid return is also a crest constraint
        // on the open field. Carry both ends into the same grade solver.
        foreach(int i in lifted)
        {
            int j=i+grid[i].Asset!.ShelfDirection;
            int field=region[j];
            if(field<0)continue;
            if(!fields.TryGetValue(field,out var pins))fields.Add(field,pins=new());
            pins.Add((j%Width,j/Width+1));
        }
        foreach(var (field,pins) in fields)
        {
            int stride=Width+1;
            var distance=new Dictionary<int,int>();
            var tiles=new HashSet<int>();
            var queue=new Queue<int>();
            bool Open(int x,int y)
            {
                int i=y*Width+x;
                return (uint)x<Width && (uint)y<Height && region[i]==field &&
                    !grades.ContainsKey(i) && !approaches.ContainsKey(i);
            }
            void Visit(int x,int y,int d)
            {
                int p=y*stride+x;
                if(distance.TryAdd(p,d))queue.Enqueue(p);
            }
            foreach(var (x,y) in pins)
                if(Open(x,y-1)){Visit(x,y,0);Visit(x+1,y,0);}
            // A graded side can end a row before the main face. Its
            // cap is a high contact too, but the open ground on the
            // other side of a rear turn must keep its own grade.
            foreach(var (x,y) in pins)
            for(int dx=-1;dx<=1;dx+=2)
            {
                if(y<2 || (uint)(x+2*dx)>=Width || !Open(x,y-2) ||
                    At(x+dx,y-1).Asset?.Kind!=ReliefKind.Cap ||
                    !Grade(x+2*dx,y-2,out _))continue;
                Visit(x,y-1,0);Visit(x+1,y-1,0);
            }
            // Allow more room behind a long crest to return to level while
            // keeping the outermost row of the field at its original datum.
            const int shoulder=7;
            int length=Math.Clamp(pins.Min(pin=>pin.Y)-1,shoulder,10);
            // Extend uphill behind the crest, without extending sideways
            // into a level field or building foundation. Taper the extra
            // reach by a tile per vertex past each end of a run.
            var reach=new int[stride];
            Array.Fill(reach,shoulder);
            foreach(var (crest,_) in pins)
            for(int d=0;d<length-shoulder;d++)
            {
                int l=Math.Max(0,crest-d),r=Math.Min(Width,crest+1+d);
                reach[l]=Math.Max(reach[l],length-d);
                reach[r]=Math.Max(reach[r],length-d);
            }
            while(queue.TryDequeue(out int p))
            {
                int x=p%stride,y=p/stride,d=distance[p];
                if(d==length)continue;
                for(int j=y-1;j<=y;j++)
                for(int i=x-1;i<=x;i++)
                {
                    if(!Open(i,j))continue;
                    tiles.Add(j*Width+i);
                    Visit(2*i+1-x,y,d+1);
                    Visit(x,2*j+1-y,d+1);
                    Visit(2*i+1-x,2*j+1-y,d+1);
                }
            }
            // A side looks flush when its fields connect around the open
            // end. A continuous wall back to the map cut still fixes the
            // high side at the crest. A missing piece or turn is an exit.
            bool BoundaryReturn(int x,int y,int dx)
            {
                int side=x-dx;
                if(y<2 || (uint)side>=Width || At(side,y-1).Asset?.Kind!=ReliefKind.Cap)return false;
                var kind=dx==1?ReliefKind.EastHigh:ReliefKind.WestHigh;
                for(int row=0;row<y-1;row++)
                    if(grid[row*Width+side].Asset is not { } wall ||
                        wall.Kind!=kind || wall.Boundary is {Turn:true})return false;
                return true;
            }
            foreach(var (x,y) in pins)
            for(int dx=-1;dx<=1;dx+=2)
            {
                if(!BoundaryReturn(x,y,dx))continue;
                // Keep only uninterrupted turf behind this front level.
                // Constrain existing vertices after the flood so the lift
                // cannot spread around the end. Low contacts still win.
                int front=y;
                for(int u=x;(uint)u<Width && tiles.Contains(u);u+=dx)
                {
                    int row=0;
                    while(Open(u,row))row++;
                    if(Math.Abs(row-front)>1 || !pins.Contains((u,row)))break;
                    front=row;
                    for(int v=0;v<row;v++)
                    {
                        distance[v*stride+u]=0;
                        distance[v*stride+u+1]=0;
                    }
                }
            }
            // A side rock already owns the strip of turf on its high
            // side. This is a fixed horizontal rail, not another crest
            // to extend uphill. Protect both ends of the adjoining tile.
            var fixedRails=new HashSet<int>();
            var crests=new HashSet<int>();
            // An interior knot on an exposed crest sits against rock
            // on both sides. A low contact around a turn is not a
            // reason to pull this knot off its two bearing surfaces.
            foreach(var (x,y) in pins)
            for(int u=x;u<=x+1;u++)
            {
                var a=At(u-1,y);var b=At(u,y);
                if(a.Asset is {StartsCourse:true,Front:true} && b.Asset is {StartsCourse:true,Front:true}
                    && a.Mount==b.Mount && a.Mount==At(x,y-1).Z)crests.Add(y*stride+u);
            }
            foreach(int i in tiles)
            {
                int x=i%Width,y=i/Width;
                if(lifted.Contains(i-1) && At(x-1,y).Asset?.ShelfDirection==1 ||
                    lifted.Contains(i+1) && At(x+1,y).Asset?.ShelfDirection==-1)
                {
                    int corner=y*stride+x;
                    crests.Add(corner);crests.Add(corner+1);
                    crests.Add(corner+stride);crests.Add(corner+stride+1);
                }
                if((At(x-1,y).Asset?.ShelfDirection!=1 || lifted.Contains(i-1)) &&
                    (At(x+1,y).Asset?.ShelfDirection!=-1 || lifted.Contains(i+1)))continue;
                int vertex=y*stride+x;
                fixedRails.Add(vertex);fixedRails.Add(vertex+1);
                fixedRails.Add(vertex+stride);fixedRails.Add(vertex+stride+1);
            }
            // Keep the base of the facing course on its lower field.
            // Four projected rows of tiles can accommodate a full rise
            // even where the route around a corner is very short.
            var toes=new HashSet<int>();
            foreach(int i in tiles)
            {
                int x=i%Width,y=i/Width;
                // A fixed floor at the field datum is another low socket.
                // Share its four corners before propagating the grade limit.
                if(floors!=null && floors.TryGetValue(i,out int z) && grid[i].Z==z)
                {
                    int p=y*stride+x;
                    toes.Add(p);toes.Add(p+1);
                    toes.Add(p+stride);toes.Add(p+stride+1);
                }
                if(At(x,y-1).Asset is not {EndsCourse:true})continue;
                toes.Add(y*stride+x);toes.Add(y*stride+x+1);
            }
            // Propagate the same maximum grade from fixed low contacts.
            // These are low constraints, just like toes. Propagating a
            // second full shoulder from the side would lower the front
            // even where four tiles already suffice to recover the rise.
            toes.UnionWith(fixedRails);
            var limit=new Dictionary<int,int>();
            foreach(int p in toes){limit[p]=0;queue.Enqueue(p);}
            while(queue.TryDequeue(out int p))
            {
                int next=limit[p]+1;
                if(next>=4)continue;
                int x=p%stride,y=p/stride;
                for(int j=y-1;j<=y;j++)
                for(int i=x-1;i<=x;i++)
                {
                    if(!Open(i,j))continue;
                    for(int k=0;k<4;k++)
                    {
                        int adjacent=(j+k/2)*stride+i+k%2;
                        if(limit.TryAdd(adjacent,next))queue.Enqueue(adjacent);
                    }
                }
            }
            // Limit fall toward the viewer. At a bend, the low edge
            // may be nearer across the face than down the field.
            // Only a drop along projected Y can fold a dry triangle.
            var minimum=new Dictionary<int,int>();
            foreach(int pin in crests)
            {
                int x=pin%stride,y=pin/stride;
                for(int j=1;j<4;j++)
                {
                    if(!Open(x,y+j-1) && !Open(x-1,y+j-1))break;
                    int p=pin+j*stride;
                    if(toes.Contains(p))break;
                    minimum[p]=Math.Max(4-j,minimum.GetValueOrDefault(p));
                }
            }
            float Lift(int x,int y)
            {
                int p=y*stride+x;
                if(crests.Contains(p))return SpriteTile.Rise;
                float t=Math.Min(1,Math.Max(0,distance.GetValueOrDefault(p,length)-1)/(reach[x]-1f));
                float slope=Math.Min(limit.GetValueOrDefault(p,4)*.25f,(1-t)*(1-t)*(1+2*t));
                return SpriteTile.Rise*Math.Max(minimum.GetValueOrDefault(p)*.25f,slope);
            }
            // Buried corners still occupy a cell in the original barrier
            // mask. Skin them over the same shared vertices without using
            // them as shortcuts through a cliff when tracing the slope.
            foreach(int i in tiles.ToArray())
            {
                int x=i%Width,y=i/Width;
                for(int v=Math.Max(0,y-1);v<=Math.Min(Height-1,y+1);v++)
                for(int u=Math.Max(0,x-1);u<=Math.Min(Width-1,x+1);u++)
                {
                    int j=v*Width+u;
                    if(region[j]==-2 && grid[j].Asset==null &&
                        grid[j].Z==grid[i].Z && !grades.ContainsKey(j) && !approaches.ContainsKey(j))tiles.Add(j);
                }
            }
            foreach(int i in tiles)
            {
                int x=i%Width,y=i/Width;
                float nw=Lift(x,y),ne=Lift(x+1,y),sw=Lift(x,y+1),se=Lift(x+1,y+1);
                if(nw==0 && ne==0 && sw==0 && se==0)continue;
                var cells=new Terrain.BankCell[256];
                float Z(int u,int v)=>grid[i].Z+
                    ((nw*(16-u)+ne*u)*(16-v)+(sw*(16-u)+se*u)*v)/256f;
                for(int v=0;v<16;v++)
                for(int u=0;u<16;u++)
                    cells[v*16+u]=new(Z(u,v),Z(u+1,v),Z(u+1,v+1),Z(u,v+1));
                approaches.Add(i,cells);
                shelfFill.Add(i);
            }
        }
    }

    // A graded path or the short piece immediately above the first tread
    // can border a separately solved shelf. Match the shared edge before
    // fitting the adjoining stone. Leave the treads and side walls rigid.
    void ConnectLandings()
    {
        foreach(var (i,field) in approaches)
        {
            if(field.Length!=256 || grid[i].Asset!=null)continue;
            int x=i%Width,y=i/Width;
            bool west=x>0 && grades.ContainsKey(i-1);
            bool east=x+1<Width && grades.ContainsKey(i+1);
            var head=approaches.GetValueOrDefault(i+Width);
            bool stair=head is {Length:>0 and <256} && Surface(x,y+1)?.Kind==ReliefKind.Flight;
            if(!west && !east && !stair)continue;
            float Old(int u,int v)
            {
                var c=field[Math.Min(v,15)*16+Math.Min(u,15)];
                return v<16?u<16?c.A:c.B:u<16?c.D:c.C;
            }
            float Row(int u,int v)
            {
                float z=Old(u,v),t=u/16f;
                if(west)z+=(grades[i-1].Z(16,y*16+v)-Old(0,v))*(1-t);
                if(east)z+=(grades[i+1].Z(0,y*16+v)-Old(16,v))*t;
                return z;
            }
            float Vertex(int u,int v)
            {
                float z=Row(u,v);
                if(!stair)return z;
                float end=u==16?head![15].B:head![u].A;
                return z+(end-Row(u,16))*(v/16f);
            }
            var cells=new Terrain.BankCell[256];
            bool folded=false;
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)
            {
                var c=new Terrain.BankCell(Vertex(u,v),Vertex(u+1,v),Vertex(u+1,v+1),Vertex(u,v+1));
                folded|=c.A-c.D>=1 || c.B-c.C>=1;
                cells[v*16+u]=c;
            }
            if(!folded)cells.CopyTo(field,0);
        }
    }

    void BuildApproaches(int[] region)
    {
        for(int j=0;j<flights.Length;j++)
        {
            var run=flights[j];
            int left=run.X/16,right=(run.X+run.Width)/16,head=run.Top/16;
            int field=head==0?-1:region[(head-1)*Width+left];
            var limit=new Dictionary<int,int>();
            foreach(var (i,owner) in stairReturns)
                if(owner==j && grid[i].Asset?.Boundary is {Rear:true})
                    limit[i%Width]=i/Width;

            Shoulder Measure(int first,int dx)
            {
                int span=0;
                for(int x=first;limit.TryGetValue(x,out int y);x+=dx)
                {
                    var edge=grid[y*Width+x].Asset!.Boundary!.Value;
                    span++;
                    if(span>1 && edge.Turn)
                    {
                        // The final two columns of the corner and the
                        // adjacent dry tile are the outside of the turn.
                        int outer=x+dx;
                        bool apron=(uint)outer<Width && Clear(y*Width+outer);
                        int south=y+1;
                        while(south<head && stairReturns.GetValueOrDefault(south*Width+x,-1)==j &&
                            grid[south*Width+x].Asset?.Boundary is { Rear:false } linkDown &&
                            linkDown.North==edge.South && linkDown.South==edge.South)south++;
                        if(apron)limit[outer]=south;
                        return new(span,y*16+edge.Exit(-dx)){Apron=apron,SideTiles=south-y-1};
                    }
                    // A diagonal may continue one row north or south.
                    // Keep the seated upper rail and claim only its lower floor.
                    int port=edge.Exit(dx);
                    int adjacent=port switch {0=>y-1,16=>y+1,_=>-1};
                    if((uint)adjacent>=Height || adjacent>=head || (uint)(x+dx)>=Width)continue;
                    int next=adjacent*Width+x+dx;
                    var tile=grid[next];
                    if(tile.Z==run.Shelf &&
                        tile.Asset?.Boundary is {Rear:true,Turn:false} link && link.Exit(-dx)==16-port &&
                        stairReturns.TryAdd(next,j))
                        limit[x+dx]=adjacent;
                }
                return new(span);
            }

            var west=Measure(left-1,-1);
            var east=Measure(right,1);
            // A closed return gives a measured radius in plan, from the
            // board center to the far connection. Open flights use their
            // width and available uphill run. A cross-wall ends the field.
            float Distance(Shoulder side)
            {
                if(!side.Closed)return 0;
                float dx=run.Width*.5f+side.Span;
                float dy=side.Lip+run.Shelf-(run.Top+run.Board);
                return MathF.Sqrt(dx*dx+dy*dy);
            }
            float radius=Math.Max(Distance(west),Distance(east));
            if(radius==0)radius=run.Radius;
            // Bound the steepest derivative of the Gaussian on the
            // short continuation south of the board so it cannot fold.
            radius=Math.Max(radius,1.75f*Math.Abs(run.Shelf-run.Board));
            // A small height difference from the turf belongs in the apron of the
            // head sprite. Letting it fan out behind the rim extrudes a
            // spike at each corner. Measure the apron in world coordinates.
            if(Math.Abs(run.Board-run.Shelf) is >0 and <=2)
                radius=Math.Min(radius,1+((run.Top-1)&15)+(run.Board-run.Shelf));
            for(int y=head-1;y>=0 && run.Top-(y+1)*16<radius+run.Shelf-run.Board;y--)
            {
                bool blocked=false;
                for(int x=left;x<right;x++)blocked|=region[y*Width+x]!=field || field<0;
                if(blocked){radius=Math.Max(1,run.Top+run.Board-((y+1)*16+run.Shelf));break;}
            }
            run=flights[j]=run with {Radius=radius,West=west,East=east};

            // Collect connected dry ground. Stop independently at each
            // actual rim column, even on a diagonal. Only the lower part
            // of the boundary tiles joins this surface in AssembleLayers.
            var open=new HashSet<int>();
            var pending=new Queue<int>();
            bool Clear(int i)=>field>=0 && region[i]==field && grid[i].Asset==null &&
                grid[i].Z==run.Shelf && !grades.ContainsKey(i);
            void Add(int x,int y)
            {
                if((uint)x>=Width || y<0 || y>head || x<left-west.Columns || x>=right+east.Columns ||
                    (y+1)*16<=run.Top-run.Reach || y>=limit.GetValueOrDefault(x,head+1))return;
                int i=y*Width+x;
                if(!(y==head && x>=left && x<right) && !Clear(i))return;
                if(open.Add(i))pending.Enqueue(i);
            }
            for(int x=left;x<right;x++)Add(x,head);
            while(pending.TryDequeue(out int i))
            {
                int x=i%Width,y=i/Width;
                Add(x-1,y);Add(x+1,y);Add(x,y-1);Add(x,y+1);
            }
            foreach(int i in open)
            {
                int x=i%Width*16,y=i/Width*16;
                int rows=Math.Min(16,run.Top-y);
                var cells=new Terrain.BankCell[16*rows];
                bool shaped=false;
                for(int v=0;v<rows;v++)
                for(int u=0;u<16;u++)
                {
                    var c=run.Surface(x+u,y+v);
                    cells[v*16+u]=c;
                    shaped|=c.A!=run.Shelf || c.B!=c.A || c.C!=c.A || c.D!=c.A;
                }
                if(shaped)approaches[i]=cells;
            }
        }
    }

    // Rows counts only sprites containing treads. The next Back row
    // supplies the lower field, even when it is paved like the foot.
    readonly record struct Flight(int X,int Y,int Rows,int Head,int Columns=2)
    {
        internal int EndRow {get;init;}=16;
        internal int Bottom=>(Y+Rows-1)*16+EndRow;
        // A mixed foot ends partway through a tile. The rock opening
        // continues past the riser through the first full paving tile.
        internal int SideEnd=>Y+Rows+(EndRow<16?1:0);
    }
    List<Flight> RegisterStairs(TerrainSpriteMap map,int[] region)
    {
        var stairs=new List<Flight>();
        for(int y=0;y+2<Height;y++)
        for(int x=0;x+1<Width;x++)
        {
            int Back(int dx,int dy,string atlas)=>map.ModelId(x+dx,y+dy,"Back",atlas);
            const string wood="outdoorsTileSheet2",stone="town";
            int start=Back(0,0,wood);
            const string stoneSheet="outdoorsTileSheet";
            // Some flights consist entirely of alternating timber rows.
            // Use both stone cheeks and the entire rectangle as evidence.
            // The first tread can start at the north edge of the map.
            static bool Plank(int id)=>id is 312 or 337 or 338 or 339;
            if(Back(0,0,stoneSheet) is 338 or 339 && Back(0,3,wood)!=752 && region[y*Width+x]==-1 &&
                x>0 && At(x-1,y).Asset!=null)
            {
                bool Board(int dx,int dy)=>Plank(Back(dx,dy,stoneSheet)) &&
                    region[(y+dy)*Width+x+dx]==-1;
                int span=0,depth=0;
                while(x+span<Width && Board(span,0))span++;
                if(span<2 || x+span>=Width || At(x+span,y).Asset==null)continue;
                while(y+depth<Height && At(x-1,y+depth).Asset!=null &&
                    At(x+span,y+depth).Asset!=null && Enumerable.Range(0,span).All(j=>Board(j,depth)))
                    depth++;
                if(depth>=2 && y+depth<Height && Enumerable.Range(0,span).All(j=>
                    region[(y+depth)*Width+x+j]==-1 && !Plank(Back(j,depth,stoneSheet)) &&
                    Back(j,depth,wood) is not (752 or 753 or 768)))
                    Register(new(x,y,depth,0,span));
                continue;
            }
            if(y+4>=Height)continue;
            // Count complete columns and rows between the two end caps.
            // A two-wide staircase follows exactly the same rule as a wide one.
            if(start==736)
            {
                int columns=1;
                while(x+columns<Width && Back(columns,0,wood)==769)columns++;
                columns++;
                if(x+columns>Width || Back(columns-1,0,wood)!=737)continue;
                // A dry strip between matching full-width boards is
                // exposed grade. A missing half-board is not a strip.
                int rows=1,boards=0;
                while(y+rows+1<Height && Back(0,rows,wood)!=752)
                {
                    bool board=Back(0,rows,stoneSheet) is 338 or 339;
                    bool row=true;
                    for(int j=0;j<columns;j++)
                    {
                        int id=Back(j,rows,stoneSheet);
                        row&=board?id is 338 or 339:id is 175 or 176 or 177 or 226 or 227;
                    }
                    if(!row)break;
                    if(board)boards++;
                    rows++;
                }
                if(boards==0 || y+rows+1>=Height)continue;
                bool complete=true;
                for(int j=0;j<columns;j++)
                {
                    complete&=Back(j,rows,wood)==(j==0?752:j==columns-1?753:768);
                    for(int k=0;k<=rows;k++)
                        complete&=region[(y+k)*Width+x+j]==-1;
                }
                if(complete)Register(new(x,y,rows+1,GroundRamp.CapInset,columns));
                continue;
            }
            // A restored shortcut has a different top, body and foot.
            if(Back(0,0,stoneSheet)==288 && Back(1,0,stoneSheet)==289 && y+5<Height &&
                Back(0,4,stoneSheet)==338 && Back(1,4,stoneSheet)==339 &&
                map.ModelId(x-1,y,"Buildings")==444 && map.ModelId(x+2,y,"Buildings")==441 &&
                map.ModelId(x-1,y+4,"Buildings")==544 && map.ModelId(x+2,y+4,"Buildings")==541)
            {
                bool complete=true;
                for(int k=0;k<5;k++)
                    complete&=region[(y+k)*Width+x]==-1 && region[(y+k)*Width+x+1]==-1 &&
                        (k==0 || k==4 || Back(0,k,stoneSheet)==337 && Back(1,k,stoneSheet)==339);
                if(complete)Register(new(x,y,5,8));
                continue;
            }
            if(start!=790)
            {
                // Open head with paired stone cheeks. Check the whole
                // tread run and both toe caps before reserving the cut.
                if(Back(0,3,wood)!=752 || Back(1,3,wood)!=753 ||
                    map.ModelId(x-1,y+3,"Buildings")!=544 || map.ModelId(x+2,y+3,"Buildings")!=541)continue;
                bool open=true;
                for(int j=0;j<2;j++)
                for(int k=0;k<4;k++)
                    open&=region[(y+k)*Width+x+j]==-1 && (k==3 || Back(j,k,"outdoorsTileSheet") is 338 or 339);
                if(open)Register(new(x,y,4,0));
                continue;
            }
            if(Back(1,0,wood)!=790)continue;
            bool match=true;
            for(int j=0;j<2;j++)
            {
                match&=Back(j,1,stone)==932 && Back(j,2,stone) is 963 or 964 &&
                    Back(j,3,stone) is 998 or 999;
                for(int k=0;k<4;k++)match&=region[(y+k)*Width+x+j]==-1;
            }
            if(match)Register(new(x,y,4,12));
        }
        return stairs;

        void Register(Flight f)
        {
            int end=Surface(f.X,f.Y+f.Rows-1)!.TreadEnd;
            stairs.Add(f with {EndRow=end});
            for(int k=0;k<f.Rows;k++)
            for(int j=0;j<f.Columns;j++)region[(f.Y+k)*Width+f.X+j]=-3;
        }
    }

    List<int> SeparateTapers(int[] region)
    {
        var cuts=new List<int>();
        for(int y=4;y<Height;y++)
        for(int x=1;x+3<Width;x++)
        {
            if(At(x,y).Asset?.Key is not {Family:"outdoorsTileSheet",Id:545} ||
                At(x,y-3).Asset?.Key.Id!=470 ||
                At(x+1,y).Asset?.Key.Id!=546 || At(x+2,y).Asset?.Key.Id!=547 ||
                At(x+3,y).Asset?.Key.Id!=548)continue;
            int first=(y-4)*Width+x,stop=first;
            while(stop>=0 && region[stop]==-1 && region[stop+1]==-1)stop-=Width;
            // An open, unpaired taper has no authority to divide a field.
            if(stop<0 || grid[stop].Asset is not {Barrier:true})continue;
            for(int i=first;i>stop;i-=Width){region[i]=-4;cuts.Add(i);}
        }
        return cuts;
    }

    List<int> FindFields(int[] region,bool[]? water=null,List<Flight>? stairs=null)
    {
        int n=region.Length;
        // Four-connected fill stops at side and rear pieces as well as at
        // frontal courses. A corner contact cannot join two terraces.
        var areas=new List<int>();
        var queue=new int[n];
        // The top of a staircase can be enclosed by a rim that ends
        // against water. A path around the rim through the water would
        // identify a dry upper landing with a lower beach. Separate only
        // the closed upland. Leave the submerged bed with its own banks.
        if(water!=null && stairs!=null)
        foreach(var stair in stairs)
        {
            if(stair.Y==0)continue;
            int start=(stair.Y-1)*Width+stair.X;
            if(region[start]==-1 && !water[start])Flood(start,stair.Y+stair.Rows);
        }
        for(int i=0;i<n;i++)
            if(region[i]==-1)Flood(i,0);
        return areas;

        void Flood(int i,int toe)
        {
            bool bounded=true,shore=false;
            int count=1,r=areas.Count;
            region[i]=r;
            queue[0]=i;
            for(int head=0;head<count;head++)
            {
                int p=queue[head];
                if(toe!=0 && (p/Width>=toe || p<Width || p%Width==0 || p%Width==Width-1))
                {
                    bounded=false;
                    break;
                }
                if(p%Width>0)Add(p-1);
                if(p%Width<Width-1)Add(p+1);
                if(p>=Width)Add(p-Width);
                if(p<n-Width)Add(p+Width);
            }
            if(toe!=0 && (!bounded || !shore))
            {
                for(int k=0;k<count;k++)region[queue[k]]=-1;
                return;
            }
            areas.Add(count);
            void Add(int p)
            {
                if(region[p]!=-1)return;
                if(toe!=0 && water![p]){shore=true;return;}
                region[p]=r;
                queue[count++]=p;
            }
        }
    }

    HashSet<int> PlaceCourses(List<(int X,int Start,int End,int Courses)> stacks,int[] region,int[] datums)
    {
        var flexible=new HashSet<int>();
        int Region(int x,int y)=>(uint)x<Width && (uint)y<Height?region[y*Width+x]:-1;
        int Level(int r)=>r<0?0:datums[r];
        foreach(var (x,start,end,courses) in stacks)
        {
            int north=Region(x,start-1),south=Region(x,end);
            int low=south>=0?Level(south):north>=0?Level(north)-courses:0;
            // A side return following a frontal wall has a level high rail.
            // Its foot sits one storey below the rail. With only an upper
            // datum, do not count the flat rail as another frontal rise.
            if(south<0 && north>=0 && At(x,end-1).Asset is {Side:true,EndsCourse:true} &&
                At(x,start).Asset is {Side:false,StartsCourse:true})low--;
            if(south<0 && north<0)
            {
                // A column bounded by two turns inherits the adjoining foot.
                for(int d=1;d<=3;d++)
                {
                    int west=Region(x-d,end),east=Region(x+d,end);
                    if(west<0 && east<0)continue;
                    low=west<0?Level(east):east<0?Level(west):Math.Min(Level(west),Level(east));
                    break;
                }
            }
            if(end==Height && north>=0 && SeatFromCrest(x,start,end,Level(north)))continue;
            if(!seaBelowField)low=Math.Max(0,low);
            // Courses set the rise. A conflicting field may grade the soil,
            // but cannot insert another storey or stretch an interior row.
            bool rigid=RigidCourse(x,start,end);
            if(rigid && north>=0 && south>=0 && Level(north)>low+1)flexible.Add(north);
            RecordExtension(x,start,end);
            SeatStack(x,start,end,low,rigid?1:courses);
            // The native taper sometimes repeats its starter cap halfway
            // down the turn. Mount the same asset at the next socket.
            int index=start*Width+x;
            if(end-start==DoubleCourse.Rows && DoubleCourse.Variant(grid[index+2*Width].Asset!.Key))
                for(int j=start;j<end;j++)spans.Add(j*Width+x);
            var head=grid[index].Asset!;
            if(head.Key==new SpriteKey("outdoorsTileSheet",470) && At(x,end-1).Asset?.Key.Id==547)
                grid[index]=grid[index] with {Seat=-SpriteTile.Rise/2};
            if(north<0)continue;

            int rail=grid[index].Z,plateau=Level(north)*SpriteTile.Rise;
            float left=rail+head.Cell(0,0).A,right=rail+head.Cell(15,0).B;
            bool taper=At(x,end-1).Asset?.Key is {Family:"outdoorsTileSheet",Id:>=545 and <=548};
            if(taper)
            {
                // The staggered sprites share one crest row in plan.
                // Where the approach is already on the upper field,
                // ease back to it before crossing the next return. A
                // taper standing on the lower field carries on uphill.
                int crest=(end-4)*16,begin=crest;
                if(Level(north)==low+1)
                {
                    int column=At(x,end-1).Asset!.Key.Id-545;
                    int width=Math.Min(4,Width-x+column);
                    // Max smoothstep derivative is 1.5. Allow the whole
                    // drop in each column, including a clipped last turn.
                    begin-=1+(int)Math.Ceiling(1.5f*SpriteTile.Rise*width/4);
                }
                for(int y=start-1;y>=0 && Region(x,y)==north;y--)
                {
                    if(begin!=crest && (y+1)*16<=begin)break;
                    grades[y*Width+x]=new(left,right,plateau,crest,begin);
                }
            }
            // An isolated stack cannot grade an entire column of the
            // field behind it. Keep the connected ground datum. Actual
            // landing slopes are resolved per field or by a taper above.
        }
        return flexible;
    }

    // Every face keeps its own shape. A pile of identical infill
    // sprites cannot all sit at the default height for a single row.
    // Seat them in order by their actual upper and lower contacts.
    void SeatStack(int x,int start,int end,int low,int courses)
    {
        int count=end-start;
        var head=At(x,start).Asset!;
        var last=At(x,end-1).Asset!;
        bool taper=last.Key is {Family:"outdoorsTileSheet",Id:>=545 and <=548};
        // A turn followed by a new face is the corner of that face,
        // not a side shelf continuing through every repeated middle.
        bool turning=head.Side && count>=6 && At(x,start+1).Asset is {StartsCourse:true,Side:false};
        bool stack=!taper && (!head.Side || turning) && !last.Side && count>=4 && (count>=6 || courses>1);
        int baseLevel=low;
        if(!stack)
        {
            for(int y=end-1;y>=start;y--)
            {
                int i=y*Width+x;
                if(y<end-1 && grid[i].Asset!.EndsCourse && grid[i+Width].Asset is {EndsCourse:false})baseLevel++;
                grid[i]=grid[i] with {Level=baseLevel};
            }
            return;
        }

        SeatFromFoot(x,start,end,low,turning?head.ShelfDirection:0);
    }

    // A long run can cross the nominal storey boundary in a middle
    // stone. Count each physical socket, not the number of storeys.
    void SeatFromFoot(int x,int start,int end,int low,int turn=0)
    {
        float contact=low*SpriteTile.Rise;
        for(int y=end-1;y>=start;y--)
        {
            int i=y*Width+x;
            var tile=grid[i].Asset!;
            float mount=contact-(turn!=0 && y==start?tile.Cell(turn>0?0:15,15).D:tile.Bottom);
            grid[i]=new(tile,low){Infill=mount-low*SpriteTile.Rise};
            contact=mount+tile.Top;
        }
    }

    Use[] InventoryCounts(TerrainSpriteMap map,int[] region,TerrainSprite?[] owners)
    {
        var counts=new Dictionary<(TerrainSprite,string),int>();
        foreach(var (x,y,s) in map.Stamps())
        {
            int i=y*Width+x;
            bool visible=layers[i] is { } stack?stack.Parts.Any(p=>p.Layer.Source==s && p.Layer.Tile.Barrier):owners[i]==s;
            string function=visible?"instance":
                region[i]==-3 && s.Layer=="Back"?"flight":
                map.Asset(s).Barrier?"covered":
                s.Layer=="Back" && region[i]==-2?"underlay":
                s.Family=="outdoorsTileSheet" && s.Id is 265 or 266 or 269 or 270 or 343?"paint":
                // The second outdoor atlas has bridge and quarry overlays.
                // Mine portal, waterfall and rock trim use the site's own skin.
                map.Mixed && s.Family=="outdoorsTileSheet2" && s.Id is >=368 and <=455?"site-overlay":
                map.Mixed && s.Family=="outdoorsTileSheet" && s.Id is
                    483 or 484 or 485 or 508 or 510 or 533 or 535 or 605 or >=1742 and <=1820?"site-overlay":
                s.Role!=TerrainRole.Ground?"unassigned":
                s.Layer=="Back"?(grades.ContainsKey(i)?"landing":"floor"):"paint";
            var k=(s,function);
            counts[k]=counts.GetValueOrDefault(k)+1;
        }
        return counts.Select(pair=>new Use(pair.Key.Item1,pair.Key.Item2,pair.Value)).ToArray();
    }
}
