namespace StardewPBR;

// The map-wide solve has no camera, editor strokes, texture samples or live
// objects as inputs. Captures only select a window of this assembly.
internal sealed class SpriteLandscape
{
    internal readonly record struct Placement(SpriteTile? Asset,int Level)
    {
        internal int Seat {get;init;}=0;
        internal int Z=>Level*SpriteTile.Rise+Seat;
    }
    internal readonly record struct Stair(int X,int Top,int Bottom,int Low)
    {
        internal float Rise=>Reconstruction.Game.StairRise(Bottom-Top);
        internal const int Landing=32;
        internal float Profile(int y)
        {
            if(y>=Top)return Low+Rise*Math.Clamp((Bottom-y)/(float)(Bottom-Top),0,1);
            float t=Math.Min(1,(Top-y)/(float)Landing);
            return Low+Rise+(SpriteTile.Rise-Rise)*t*t*(3-2*t);
        }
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
    internal ReadOnlySpan<Use> Inventory=>uses;
    internal readonly int Width,Height,RegionCount;
    internal Placement At(int x,int y)=>(uint)x<Width && (uint)y<Height?grid[y*Width+x]:default;
    internal string Describe(int x,int y)
    {
        var p=At(x,y);
        if(p.Asset is { } asset)return $"{asset.Kind} #{asset.Key.Id} · seat {p.Z}";
        if(Grade(x,y,out _))return "Landing";
        foreach(var stair in flights)
            if(x*16>=stair.X && x*16<stair.X+32 && y*16<stair.Bottom && y*16+16>stair.Top)
                return "Stairs · 45°";
        return "Floor";
    }

    internal SpriteLandscape(TerrainSpriteMap map)
    {
        Width=map.Width;Height=map.Height;
        int n=Width*Height;
        grid=new Placement[n];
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
        foreach(var (x,y,_) in stairs)
            Connect(Region(x,y-1),Region(x,y+5),1,n);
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
                if(At(x,y).Asset!.Toe && At(x,y+1).Asset is not ({Toe:true} or {Row:4}))courses++;
                y++;
            }while(At(x,y).Asset?.Front==true);
            courses=Math.Max(1,courses);
            stacks.Add((x,first,y,courses));
            Connect(Region(x,first-1),Region(x,y),courses,y-first>=4?4:1);
            y--;
        }

        var datums=SolveLevels(areas,edges);
        int Level(int r)=>r<0?0:datums[r];
        for(int i=0;i<n;i++)
            if(region[i]>=0)grid[i]=new(null,Level(region[i]));

        PlaceCourses(stacks,region,datums);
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
            if(flush)
            {
                grid[i]=new(null,Math.Max(0,z));
                owners[i]=null;
            }
            else grid[i]=grid[i] with {Level=Math.Max(0,z)};
        }
        flights=stairs.Select(s=>new Stair(s.X*16,s.Y*16+(s.Timber?9:12),
            (s.Y+5)*16+(s.Timber?0:4),At(s.X,s.Y+5).Z)).ToArray();
        foreach(var flight in flights)
            for(int y=flight.Top/16;y<flight.Bottom/16;y++)
            for(int x=flight.X/16;x<flight.X/16+2;x++)
                grid[y*Width+x]=new(null,flight.Low/SpriteTile.Rise);

        uses=InventoryCounts(map,region,owners);
    }

    List<(int X,int Y,bool Timber)> RegisterStairs(TerrainSpriteMap map,int[] region)
    {
        var stairs=new List<(int X,int Y,bool Timber)>();
        for(int y=0;y+5<Height;y++)
        for(int x=0;x+1<Width;x++)
        {
            int Back(int dx,int dy,string atlas)=>map.Tile(x+dx,y+dy,"Back",atlas);
            const string wood="outdoorsTileSheet2",stone="town";
            int start=Back(0,0,wood);
            if(start is not (736 or 790))continue;
            bool timber=start==736;
            if(Back(1,0,wood)!=(timber?737:790))continue;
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
                for(int k=0;k<5;k++)match&=region[(y+k)*Width+x+j]==-1;
            }
            if(!match)continue;
            stairs.Add((x,y,timber));
            for(int k=0;k<5;k++)
            for(int j=0;j<2;j++)region[(y+k)*Width+x+j]=-3;
        }
        return stairs;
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

    static int[] SolveLevels(List<int> areas,Dictionary<(int High,int Low,int Courses),int> edges)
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
        int lowest=levels.Length==0?0:levels.Min()!.Value;
        return Array.ConvertAll(levels,level=>level!.Value-lowest);
    }

    void PlaceCourses(List<(int X,int Start,int End,int Courses)> stacks,int[] region,int[] datums)
    {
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
            low=Math.Max(0,low);
            int baseLevel=low;
            for(int y=end-1;y>=start;y--)
            {
                int i=y*Width+x;
                if(y<end-1 && grid[i].Asset!.Toe && grid[i+Width].Asset is {Toe:false,Row:not 4})baseLevel++;
                grid[i]=grid[i] with {Level=baseLevel};
            }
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
            if(taper || north==south)
            {
                for(int y=start-1;y>=0 && Region(x,y)==north;y--)
                {
                    if(taper)grades[y*Width+x]=new(left,right,plateau,0,0);
                    else grid[y*Width+x]=new(null,low+courses);
                }
            }
            else if(plateau>rail+SpriteTile.Rise && head.Row<=0)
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
                s.Role!=TerrainRole.Ground?"unassigned":
                s.Layer=="Back"?(grades.ContainsKey(i)?"landing":"floor"):"paint";
            var k=(s,function);
            counts[k]=counts.GetValueOrDefault(k)+1;
        }
        return counts.Select(pair=>new Use(pair.Key.Item1,pair.Key.Item2,pair.Value)).ToArray();
    }
}
