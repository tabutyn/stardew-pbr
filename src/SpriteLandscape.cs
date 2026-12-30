namespace StardewPBR;

// Levels depend on the structural layout. Permanent foreground alpha
// affects only the exposed joins. Captures select a window of this assembly.
internal sealed partial class SpriteLandscape
{
    internal readonly record struct Placement(SpriteTile? Asset,int Level)
    {
        internal int Seat {get;init;}=0;
        internal int Z=>Level*SpriteTile.Rise+Seat;
        internal SpriteTile.Piece? West {get;init;}=null;
        internal SpriteTile.Piece? East {get;init;}=null;
        internal SpriteTile.Piece? Transition {get;init;}=null;
        internal Terrain.BankCell Cell(int u,int v)
        {
            if(Transition!=null)return Transition.Cell(u,v);
            if(West!=null && u<SpriteTile.Inset)return West.Cell(u,v);
            if(East!=null && u>=16-SpriteTile.Inset)return East.Cell(u,v);
            return Asset!.Cell(u,v);
        }
    }
    // The connection to the next cliff fixes the width of this side.
    // The stair head includes the two open pixels on each cheek.
    internal readonly record struct Shoulder(int Tiles,int Lip=0)
    {
        internal bool Closed=>Lip>0;
        internal int Span=>Tiles*16-(Closed?CliffBoundary.Left:0);
        internal int Radius=>Math.Max(1,Span-CliffBoundary.Left);
        internal int SouthRun=>Closed?16-Lip%16:0;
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
        internal float Shelf=>Low+SpriteTile.Rise;
        internal float Radius {get;init;}=Width+16;
        internal int Reach=>(int)MathF.Ceiling(Radius+Shelf-Board);
        internal Shoulder West {get;init;}=default;
        internal Shoulder East {get;init;}=default;
        internal float Profile(int row)=>row<Top?Approach(X,row):
            Low+Rise*Math.Clamp((Bottom-row)/(float)(Bottom-Top),0,1);

        float Across(float x)=>Math.Max(0,Math.Max(X-x,x-X-Width)-CliffBoundary.Left);

        float Weight(float dx,float fromHead)
        {
            float dy=fromHead/Radius;
            float t=dx*dx+dy*dy;
            return t>=1?0:Math.Clamp(Terrain.StairBowl.Weight(t),0,1);
        }

        // Along the lip, keep a share of the descent for the remaining
        // length around the turn. A cubic eases to level at the last port.
        // Limit the rise to half the available run, so its steepest part
        // (1.5 times the average) still projects in the original row order.
        float Lowering(Shoulder side,float d,float fromHead)
        {
            if(d==0 || !side.Closed)return Weight(d/side.Radius,fromHead);
            float across=side.Radius,south=side.SouthRun;
            float depth=Math.Abs(Shelf-Board);
            float share=south/Math.Max(across+south,2*depth);
            float turn=side.Lip-Top+(Shelf-Board);
            float along=fromHead-turn;
            if(d>=across+side.Outside)return 0;
            float tip;
            if(along<=0)
            {
                // Reach the same northern boundary as the open path.
                float v=along/Math.Max(1,Radius+turn);
                tip=v<=-1?0:Math.Clamp(Terrain.StairBowl.Weight(v*v),0,1);
            }
            else
            {
                float v=Math.Min(1,along/south);
                tip=(1-v)*(1-v)*(1+2*v);
            }
            tip*=share;

            // Interpolate through the corner with a common tangent on
            // both sides. The grass beyond the apron stays level.
            float slope=2*tip/(across+side.Outside);
            if(d>=across)
            {
                float u=(d-across)/side.Outside;
                return (1-u)*(1-u)*(tip*(1+2*u)-slope*(d-across));
            }
            float t=d/across;
            float center=Weight(0,fromHead);
            return center+(tip-center)*(t*t*(3-2*t))+slope*d*t*(1-t);
        }

        internal float Ground(float x,float worldY)=>
            Shelf+(Board-Shelf)*Lowering(x<X?West:East,Across(x),worldY-(Top+Board));

        // The map stores row = Y - Z. Intersect that ray with the same
        // surface for ordinary tiles, split layers and concealed triangles.
        // Bracket in local elevation to keep adjacent vertices identical.
        internal float Approach(int x,int row)
        {
            var side=x<X?West:East;
            float dx=Across(x),drop=Shelf-Board;
            int r=row-Top;
            if(drop==0 || r+drop<=-Radius || dx>0 &&
                dx>=side.Radius+(side.Closed?side.Outside:0))return Shelf;
            if(r==0 && dx==0)return Board;
            float lo=Math.Min(0,drop),hi=Math.Max(0,drop);
            for(int j=0;j<23;j++)
            {
                float z=(lo+hi)*.5f;
                if(z<drop*(1-Lowering(side,dx,r+z)))lo=z;
                else hi=z;
            }
            float result=Board+(lo+hi)*.5f;
            return MathF.Abs(result-Shelf)<.00001f?Shelf:result;
        }

        // Sprite masks can expose a tread beyond the nominal stair width.
        // The tread itself is rigid. Its hidden neighbour uses Approach.
        float Vertex(int x,int row)=>row>=Top?Profile(row):Approach(x,row);
        internal Terrain.BankCell Surface(int x,int row,float seat=0)=>new(
            Vertex(x,row)-seat,Vertex(x+1,row)-seat,Vertex(x+1,row+1)-seat,Vertex(x,row+1)-seat);
    }

    internal readonly record struct Use(TerrainSprite Sprite,string Function,int Count);
    // A taper continues its top rail back across the supporting ground.
    // A conflict between two floors is absorbed in the approach on the
    // high side, never by rescaling the stone.
    internal readonly record struct Landing(float Left,float Right,float Plateau,int Crest,int Start)
    {
        internal float Z(int u,int y)
        {
            float rail=Left+(Right-Left)*u/16;
            if(Start==Crest)return rail;
            float t=Math.Clamp((y-Start)/(float)(Crest-Start),0,1);
            return Plateau+(rail-Plateau)*t*t*(3-2*t);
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

    internal SpriteLandscape(TerrainSpriteMap map)
    {
        Width=map.Width;Height=map.Height;
        seaBelowField=map.Layout==TerrainLayout.Forest;
        int n=Width*Height;
        grid=new Placement[n];
        layers=new LayerTile?[n];
        sources=new SpriteLayer?[n];
        surfaces=new SpriteTile?[n];
        var owners=new TerrainSprite?[n];
        var region=new int[n];
        Array.Fill(region,-1);
        // Resolve the stack in draw order. Keep a record of hidden and
        // decorative layers so missing geometry can be distinguished from
        // intentional paint. Animated inputs use their first authored frame.
        foreach(var (x,y,s) in map.Stamps())
        {
            int i=y*Width+x;
            var asset=SpriteTile.Get(new(s.Family,s.Id));
            if(s.Layer=="Back")surfaces[i]??=asset;
            if(owners[i]!=null || !asset.Barrier)continue;
            grid[i]=new(asset,0);
            owners[i]=s;
            region[i]=-2;
        }

        // A stray toe in otherwise open ground is decoration. Retain
        // one-row ends where a side or another course joins the toe.
        for(int i=0;i<n;i++)
        {
            if(grid[i].Asset?.Toe!=true)continue;
            int x=i%Width,y=i/Width;
            if(At(x,y-1).Asset!=null || At(x,y+1).Asset!=null ||
                At(x-1,y).Asset!=null || At(x+1,y).Asset!=null)continue;
            owners[i]=null;
            grid[i]=default;
            region[i]=-1;
        }
        var stairs=RegisterStairs(map,region);
        TraceStairReturns(stairs);
        var areas=FindFields(region);
        RegionCount=areas.Count;
        int Region(int x,int y)=>(uint)x<Width && (uint)y<Height?region[y*Width+x]:-1;
        var edges=new Dictionary<(int High,int Low,int Courses),int>();
        void Connect(int high,int low,int courses,int weight)
        {
            if(high<0 || low<0 || high==low)return;
            var edge=(high,low,courses);
            edges[edge]=edges.GetValueOrDefault(edge)+weight;
        }
        foreach(var flight in stairs)
            Connect(Region(flight.X,flight.Y-1),Region(flight.X,flight.Y+flight.Rows),1,n);
        var stacks=new List<(int X,int Start,int End,int Courses)>();
        for(int x=0;x<Width;x++)
        for(int y=0;y<Height;y++)
        {
            var tile=At(x,y).Asset;
            if(tile==null)continue;
            if(tile.Kind==ReliefKind.SouthHigh)Connect(Region(x,y+1),Region(x,y-1),1,2);
            if(tile.Kind is ReliefKind.EastHigh or ReliefKind.WestHigh)
            {
                int dx=tile.Kind==ReliefKind.EastHigh?1:-1;
                Connect(Region(x+dx,y),Region(x-dx,y),1,2);
            }
            if(!tile.Front)continue;
            int first=y,courses=0;
            do
            {
                if(At(x,y).Asset!.Toe && At(x,y+1).Asset is not {Toe:true})courses++;
                y++;
            }while(At(x,y).Asset?.Front==true);
            // A tall bluff can contain four infill tiles in place of a
            // second turf cap. Its two outer contacts span two rises.
            courses=seaBelowField?Math.Clamp((y-first+1)/4,1,2):Math.Max(1,courses);
            stacks.Add((x,first,y,courses));
            Connect(Region(x,first-1),Region(x,y),courses,y-first>=4?4:1);
            y--;
        }

        var datums=SolveLevels(areas,edges,seaBelowField);
        int Level(int r)=>r<0?0:datums[r];
        for(int i=0;i<n;i++)
            if(region[i]>=0)grid[i]=new(null,Level(region[i]));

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
            grid[i]=new(stone,high-1);
            if(y!=start)continue;
            // Carry the same flat shelf past the head of the return,
            // stopping at another boundary or a landing.
            for(int row=y-1;row>=0 && Region(x,row)>=0 && Region(field,row)==Region(x,row) &&
                At(field,row).Level==high && !grades.ContainsKey(row*Width+x);row--)
                grid[row*Width+x]=new(null,high);
        }
        for(int i=0;i<n;i++)
        {
            if(grid[i].Asset is not {Front:false} tile)continue;
            int x=i%Width,y=i/Width;
            int dx=tile.Kind switch { ReliefKind.EastHigh=>1,ReliefKind.WestHigh=>-1,_=>0 };
            int dy=dx==0?1:0;
            int low=Region(x-dx,y-dy),high=Region(x+dx,y+dy);
            int z=low>=0?At(x-dx,y-dy).Level:high>=0?At(x+dx,y+dy).Level-1:0;
            // Turn and trim tiles behind a stair may border the same
            // landing on both sides. Their paint is still present but
            // there is no exposed riser to instantiate there.
            bool flush=low>=0 && high>=0 && At(x-dx,y-dy).Level==At(x+dx,y+dy).Level;
            if(tile.Kind==ReliefKind.SouthHigh && low>=0)
            {
                // At a return only the front socket can expose this
                // lip. A turn against a stair cheek can be backed by
                // an already raised floor on both sides.
                var below=At(x,y+1);
                int front=below.Z;
                if(Grade(x,y+1,out var grade))front=(int)grade.Z(8,(y+1)*16);
                else if(below.Asset!=null)front+=SpriteTile.Rise;
                flush=front<=z*SpriteTile.Rise;
            }
            if(dx!=0 && low>=0 && high>=0 && Grade(x+dx,y,out var approach) &&
                approach.Z(8,y*16+8)<=z*SpriteTile.Rise)flush=true;
            if(seaBelowField && low<0 && high<0 && dx==0)
            {
                // A rear lip between two stacks opens onto the
                // adjoining landing, not a separate upper terrace.
                int adjacent=Region(x+1,y);
                if(adjacent<0)adjacent=Region(x-1,y);
                if(adjacent>=0){z=Level(adjacent);flush=true;}
            }
            if(stairReturns.TryGetValue(i,out int flightIndex))
            {
                var run=stairs[flightIndex];
                z=At(run.X,run.Y+run.Rows).Level;
                flush=false;
            }
            if(flush)
            {
                grid[i]=new(null,seaBelowField?z:Math.Max(0,z));
                owners[i]=null;
            }
            else grid[i]=grid[i] with {Level=seaBelowField?z:Math.Max(0,z)};
        }
        flights=stairs.Select(s=>new Stair(s.X*16,s.Y*16+s.Head,
            s.Bottom,
            At(s.X,s.Y+s.Rows).Z,s.Columns*16)).ToArray();
        foreach(var flight in flights)
            for(int y=flight.Top/16;y*16<flight.Bottom;y++)
            for(int x=flight.X/16;x<(flight.X+flight.Width)/16;x++)
                grid[y*Width+x]=new(null,flight.Low/SpriteTile.Rise);

        LockStairSides(stairs);
        if(flexible.Count!=0)GradeFields(flexible,region,stacks,stairs);
        BuildApproaches(region);
        conflicts=FitContacts(map,owners);
        AssembleLayers(map,owners);
        uses=InventoryCounts(map,region,owners);
    }

    // Trace the stair opening before sampling any terrain. The two ends
    // can lie on different rows. A diagonal can leave through the top of
    // one sprite and enter through the bottom of the next. Do not stop
    // the lowering at that tile seam or move the adjacent upper field.
    readonly Dictionary<int,Terrain.BankCell[]> approaches=new();
    internal Terrain.BankCell[]? Approach(int x,int y)=>approaches.GetValueOrDefault(y*Width+x);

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
                        if(apron)limit[outer]=y+1;
                        return new(span,y*16+edge.Exit(-dx)){Apron=apron};
                    }
                    // At a port on the top of a tile the lip continues
                    // one row north. This tile was already seated by the
                    // terrace solver. Only claim its lower surface.
                    if(edge.Exit(dx)!=0 || y==0 || (uint)(x+dx)>=Width)continue;
                    int next=(y-1)*Width+x+dx;
                    var tile=grid[next];
                    if(tile.Z==run.Shelf && tile.Transition!=null &&
                        tile.Asset?.Boundary is {Rear:true,Turn:false} link && link.Exit(-dx)==16 &&
                        stairReturns.TryAdd(next,j))
                        limit[x+dx]=y-1;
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
                grid[i].Transition==null && grid[i].Z==run.Shelf && !grades.ContainsKey(i);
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
        for(int y=0;y+4<Height;y++)
        for(int x=0;x+1<Width;x++)
        {
            int Back(int dx,int dy,string atlas)=>map.Tile(x+dx,y+dy,"Back",atlas);
            const string wood="outdoorsTileSheet2",stone="town";
            int start=Back(0,0,wood);
            const string stoneSheet="outdoorsTileSheet";
            // An extra center cap and foot extend the two outside boards
            // into a wider flight. Validate every tread before taking land.
            if(start==736 && Back(1,0,wood)==769)
            {
                int columns=2;
                while(x+columns<Width && Back(columns,0,wood)==769)columns++;
                columns++;
                if(x+columns>Width || Back(columns-1,0,wood)!=737)continue;
                int rows=1;
                while(y+rows<Height && Back(0,rows,stoneSheet) is 338 or 339)rows++;
                if(rows<2 || y+rows+1>=Height)continue;
                bool complete=true;
                for(int j=0;j<columns;j++)
                {
                    complete&=Back(j,rows,wood)==(j==0?752:j==columns-1?753:768);
                    for(int k=0;k<=rows;k++)
                        complete&=region[(y+k)*Width+x+j]==-1 &&
                            (k==0 || k==rows || Back(j,k,stoneSheet) is 338 or 339);
                }
                if(complete)Register(new(x,y,rows+1,9,columns));
                continue;
            }
            // A restored shortcut has a different top, body and foot.
            if(Back(0,0,stoneSheet)==288 && Back(1,0,stoneSheet)==289 && y+5<Height &&
                Back(0,4,stoneSheet)==338 && Back(1,4,stoneSheet)==339 &&
                map.Tile(x-1,y,"Buildings")==444 && map.Tile(x+2,y,"Buildings")==441 &&
                map.Tile(x-1,y+4,"Buildings")==544 && map.Tile(x+2,y+4,"Buildings")==541)
            {
                bool complete=true;
                for(int k=0;k<5;k++)
                    complete&=region[(y+k)*Width+x]==-1 && region[(y+k)*Width+x+1]==-1 &&
                        (k==0 || k==4 || Back(0,k,stoneSheet)==337 && Back(1,k,stoneSheet)==339);
                if(complete)Register(new(x,y,5,8));
                continue;
            }
            if(start is not (736 or 790))
            {
                // Open head with paired stone cheeks. Check the whole
                // tread run and both toe caps before reserving the cut.
                if(Back(0,3,wood)!=752 || Back(1,3,wood)!=753 ||
                    map.Tile(x-1,y+3,"Buildings")!=544 || map.Tile(x+2,y+3,"Buildings")!=541)continue;
                bool open=true;
                for(int j=0;j<2;j++)
                for(int k=0;k<4;k++)
                    open&=region[(y+k)*Width+x+j]==-1 && (k==3 || Back(j,k,"outdoorsTileSheet") is 338 or 339);
                if(open)Register(new(x,y,4,0));
                continue;
            }
            bool timber=start==736;
            int length=timber?5:4;
            if(y+length>=Height || Back(1,0,wood)!=(timber?737:790))continue;
            bool match=true;
            for(int j=0;j<2;j++)
            {
                if(timber)
                {
                    match&=Back(j,4,wood)==752+j;
                    for(int k=1;k<=3;k++)match&=Back(j,k,"outdoorsTileSheet") is 338 or 339;
                }
                else match&=Back(j,1,stone)==932 && Back(j,2,stone) is 963 or 964 &&
                    Back(j,3,stone) is 998 or 999;
                for(int k=0;k<length;k++)match&=region[(y+k)*Width+x+j]==-1;
            }
            if(!match)continue;
            Register(new(x,y,length,timber?9:12));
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

    List<int> FindFields(int[] region)
    {
        int n=region.Length;
        // Four-connected fill stops at side and rear pieces as well as at
        // frontal courses. A corner contact cannot join two terraces.
        var areas=new List<int>();
        var queue=new int[n];
        for(int i=0;i<n;i++)
        {
            if(region[i]!=-1)continue;
            int count=1,r=areas.Count;
            region[i]=r;
            queue[0]=i;
            for(int head=0;head<count;head++)
            {
                int p=queue[head];
                if(p%Width>0)Add(p-1);
                if(p%Width<Width-1)Add(p+1);
                if(p>=Width)Add(p-Width);
                if(p<n-Width)Add(p+Width);
            }
            areas.Add(count);
            void Add(int p)
            {
                if(region[p]!=-1)return;
                region[p]=r;
                queue[count++]=p;
            }
        }
        return areas;
    }

    static int[] SolveLevels(List<int> areas,Dictionary<(int High,int Low,int Courses),int> edges,bool seaBelowField)
    {
        // Anchor the largest open region. Prefer joined flights and long
        // runs of agreeing profiles to a single partly hidden corner.
        var levels=new int?[areas.Count];
        if(areas.Count!=0)levels[areas.IndexOf(areas.Max())]=0;
        var links=edges.OrderByDescending(e=>e.Value).Select(e=>e.Key).ToArray();
        while(true)
        {
            int unresolved=Array.IndexOf(levels,null);
            if(unresolved<0)break;
            bool assigned=false;
            foreach(var (high,low,count) in links)
            {
                if(levels[high].HasValue==levels[low].HasValue)continue;
                if(levels[high].HasValue)levels[low]=levels[high]-count;
                else levels[high]=levels[low]+count;
                assigned=true;
                break;
            }
            if(!assigned)levels[unresolved]=0;
        }
        int lowest=seaBelowField || levels.Length==0?0:levels.Min()!.Value;
        return Array.ConvertAll(levels,level=>level!.Value-lowest);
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
            if(!seaBelowField)low=Math.Max(0,low);
            int span=north>=0 && south>=0 && Level(north)>low?Level(north)-low:courses;
            // A complete face is a measurement. A conflicting field
            // datum cannot add height between the pieces of that face.
            bool rigid=RigidCourse(x,start,end);
            if(rigid)
            {
                if(north>=0 && south>=0 && span>1)flexible.Add(north);
                span=1;
            }
            SeatStack(x,start,end,low,span);
            // The native taper sometimes repeats its starter cap halfway
            // down the turn. Mount the same asset at the next socket.
            int index=start*Width+x;
            var head=grid[index].Asset!;
            if(head.Key==new SpriteKey("outdoorsTileSheet",470) && At(x,end-1).Asset?.Key.Id==547)
                grid[index]=grid[index] with {Seat=-SpriteTile.Rise/2};
            if(north<0)continue;

            int rail=grid[index].Z,plateau=Level(north)*SpriteTile.Rise;
            float left=rail+head.Cell(0,0).A,right=rail+head.Cell(15,0).B;
            bool taper=At(x,end-1).Asset?.Key is {Family:"outdoorsTileSheet",Id:>=545 and <=548};
            if(taper || north==south && !seaBelowField)
            {
                // The staggered sprites share one crest row in plan.
                // Where the approach is already on the upper field,
                // ease back to it before crossing the next return. A
                // taper standing on the lower field carries on uphill.
                int crest=(end-4)*16,begin=crest;
                if(taper && Level(north)==low+1)
                {
                    int column=At(x,end-1).Asset!.Key.Id-545;
                    int width=Math.Min(4,Width-x+column);
                    // Max smoothstep derivative is 1.5. Allow the whole
                    // drop in each column, including a clipped last turn.
                    begin-=1+(int)Math.Ceiling(1.5f*SpriteTile.Rise*width/4);
                }
                for(int y=start-1;y>=0 && Region(x,y)==north;y--)
                {
                    if(taper)
                    {
                        if(begin!=crest && (y+1)*16<=begin)break;
                        grades[y*Width+x]=new(left,right,plateau,crest,begin);
                    }
                    else grid[y*Width+x]=new(null,low+courses);
                }
            }
            else if(plateau>rail+SpriteTile.Rise && head.Row<=0 && !rigid)
            {
                // Allow a smooth transition only if the inferred field
                // spans more storeys than this actual stack. Keep a full
                // tile of level ground immediately behind the crest.
                int crest=(start-1)*16;
                int length=(int)Math.Ceiling(1.5f*(plateau-rail-SpriteTile.Rise)/Reconstruction.Game.StairRise(1));
                int begin=crest-length;
                int top=start-1;
                while(top>=0 && top*16+16>begin && Region(x,top)==north)top--;
                // The steepest derivative of smoothstep is 1.5. Do
                // not shrink the blend into a folded strip at a turn.
                if((top+1)*16>begin)begin=crest;
                for(int y=start-1;y>top;y--)
                    grades[y*Width+x]=new(rail+SpriteTile.Rise,rail+SpriteTile.Rise,plateau,crest,begin);
            }
        }
        return flexible;
    }

    // Every face keeps its own shape. A pile of identical infill
    // sprites cannot all sit at the default height for a single row.
    // Seat them in order by their actual upper and lower contacts.
    // Spread any slack in a tall pile between the interior joints.
    void SeatStack(int x,int start,int end,int low,int courses)
    {
        int count=end-start;
        var head=At(x,start).Asset!;
        var last=At(x,end-1).Asset!;
        bool taper=last.Key is {Family:"outdoorsTileSheet",Id:>=545 and <=548};
        bool stack=!taper && !head.Side && !last.Side && count>=4 && (count>=6 || courses>1);
        int baseLevel=low;
        if(!stack)
        {
            for(int y=end-1;y>=start;y--)
            {
                int i=y*Width+x;
                if(y<end-1 && grid[i].Asset!.Toe && grid[i+Width].Asset is {Toe:false})baseLevel++;
                grid[i]=grid[i] with {Level=baseLevel};
            }
            return;
        }

        float target=courses*SpriteTile.Rise;
        float drop=0;
        for(int y=start;y<end;y++)
        {
            var tile=At(x,y).Asset!;
            drop+=tile.Top-tile.Bottom;
        }
        float joint=(target-drop)/(count-1);
        for(int y=start;y<end;y++)
        {
            int i=y*Width+x;
            var tile=grid[i].Asset!;
            // A fixed stone cannot be sunk below its foot or raised
            // through the walkable field by a neighbouring transition.
            int offset=Math.Clamp((int)Math.Round(target-tile.Top),
                -(int)tile.Minimum,courses*SpriteTile.Rise-(int)Math.Ceiling(tile.Maximum));
            grid[i]=grid[i] with {Level=low,Seat=offset};
            target-=tile.Top-tile.Bottom+joint;
        }
    }

    Use[] InventoryCounts(TerrainSpriteMap map,int[] region,TerrainSprite?[] owners)
    {
        var counts=new Dictionary<(TerrainSprite,string),int>();
        foreach(var (x,y,s) in map.Stamps())
        {
            int i=y*Width+x;
            string function=owners[i]==s?"instance":
                region[i]==-3 && s.Layer=="Back"?"flight":
                SpriteTile.Get(new(s.Family,s.Id)).Barrier?"covered":
                s.Layer=="Back" && region[i]==-2?"underlay":
                s.Family=="outdoorsTileSheet" && s.Id is 269 or 270 or 343?"paint":
                s.Role!=TerrainRole.Ground?"unassigned":
                s.Layer=="Back"?(grades.ContainsKey(i)?"landing":"floor"):"paint";
            var k=(s,function);
            counts[k]=counts.GetValueOrDefault(k)+1;
        }
        return counts.Select(pair=>new Use(pair.Key.Item1,pair.Key.Item2,pair.Value)).ToArray();
    }
}
