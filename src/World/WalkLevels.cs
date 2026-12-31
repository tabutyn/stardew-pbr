namespace StardewPBR;

// The game authors collision and stair artwork, not a numerical height
// field. Connected walkable tiles share a datum. A verified flight joins
// two regions one terrace apart. Never propagate through water or overrides.
internal static class WalkLevels
{
    internal const int Rise=60;
    internal const int HilltopRise=36;

    static bool Dry(TileInfo tile)=>tile is {Walkable:true,Water:false,Deck:false,SurfaceZ:null,
        Material:null or Kind.Ground or Kind.Paving,CliffFoot:0};

    internal static int RearLength(TileInfo[] tiles,int width,int start)
    {
        if(start<width || tiles[start].Stair!=322 || !Dry(tiles[start-width]) || !Dry(tiles[start]))
            return 0;
        int end=start+width;
        while(end<tiles.Length && tiles[end].Stair==347 && Dry(tiles[end]))end+=width;
        if(end==start+width || end+width>=tiles.Length || tiles[end].Stair!=397 ||
            !Dry(tiles[end]) || !Dry(tiles[end+width]))return 0;
        return (end-start)/width+1;
    }

    internal enum GradeShape : byte { FullTile, IslandSouth, FarmPassageCheek, WizardTower }
    internal readonly record struct Grade(short Top,short Bottom,GradeShape Shape=GradeShape.FullTile);
    internal sealed record NativeStair(GroundRamp Ramp,int Radius)
    {
        internal bool CoversTile(int x,int y)=>x*16<Ramp.Right && (x+1)*16>Ramp.Left &&
            y*16<Ramp.Bottom && (y+1)*16>Ramp.Top-Radius-(Ramp.Shelf-Ramp.High);
    }

    internal sealed record Plan(short[] Levels,Dictionary<int,Grade> Grades,NativeStair[]? Stairs=null);

    internal static ElevationEdits MarkStairs(ElevationEdits survey,params (int Left,int Right,int Top,int Bottom)[] flights)=>
        survey with {Stairs=survey.Stairs.Concat(flights.SelectMany(stair=>new StairGuide[]{
            new StairGuide(true,stair.Left,stair.Top,stair.Right,stair.Top){Free=true},
            new StairGuide(false,stair.Left,stair.Bottom,stair.Right,stair.Bottom){Free=true}
        })).Distinct().ToArray()};
    internal readonly record struct ForwardFlight(int Last,int LeftFoot,int RightFoot,int CapRow,int TopInset);

    // Match the treads and both cliff cheeks before tracing the two
    // landings. A flush flight starts at the first painted tread.
    internal static bool TryForward(TileInfo[] tiles,int width,int first,out ForwardFlight flight)
    {
        flight=default;
        int col=first%width;
        if(first<4*width || first+width>=tiles.Length || col==0 || col+2>=width ||
            tiles[first].Stair!=752)return false;
        int last=first+1;
        while(last/width==first/width && tiles[last].Stair==768)last++;
        if(last/width!=first/width || last%width==width-1 || tiles[last].Stair!=753)return false;
        // Repeated boards can extend the landing by a full tile.
        // All columns must reach the same cap and have solid treads.
        int cap=first-4*width;
        if(cap>=width && tiles[cap].Stair is 338 or 339)cap-=width;
        bool flush=cap==first-4*width && last==first+1 && tiles[cap].Stair==0 && tiles[cap+1].Stair==0 &&
            tiles[first-1].CliffFoot==544 && tiles[last+1].CliffFoot==541;
        int Foot(int side,int id)
        {
            for(int row=1;row<=2 && side+row*width<tiles.Length;row++)
                if(tiles[side+row*width].CliffFoot==id)return first/width+row;
            return -1;
        }
        int left=flush?first/width:Foot(first-1,544);
        int right=flush?first/width:Foot(last+1,541);
        if(left<0 || right<0)return false;
        for(int i=first;i<=last;i++)
        {
            var upper=tiles[cap+i-first];
            if(flush ? !Dry(upper) || upper.Stair!=0 :
                upper.Stair!=(i==first?736:i==last?737:769))return false;
            for(int row=1;row<(first-cap)/width;row++)
            {
                var tread=tiles[i-row*width];
                if(tread.Stair is not (338 or 339) || flush && !Dry(tread))return false;
            }
            if(flush && (!Dry(tiles[i]) || !Dry(tiles[i+width])))return false;
        }
        // With four full rows of boards the short inset board belongs
        // to the landing. Start the run at the first full-width board.
        bool extended=cap==first-5*width;
        flight=new(last,left,right,cap/width,flush || extended?16:GroundRamp.CapInset);
        return true;
    }

    public static short[]? Solve(TileInfo[] tiles,int width,int rise=Rise)
    {
        bool stairs=tiles.Any(t=>t.Walkable && t.Stair is 322 or 736 or 752);
        bool models=tiles.Any(t=>t.Cliff!=null) && !tiles.Any(t=>t.NativeWalk.HasValue);
        if(!stairs && !models)return null;
        int n=tiles.Length;
        var regions=new int[n];
        var links=new List<(int Upper,int Lower)>();
        for(int i=0;i<n;i++)regions[i]=Dry(tiles[i])?0:-1;
        for(int i=5*width;i+width<n;i++)
        {
            if(!TryForward(tiles,width,i,out var flight))continue;
            int firstTread=(flight.CapRow+flight.TopInset/16)*width+i%width;
            bool valid=true;
            for(int x=i;x<=flight.Last && valid;x++)
                for(int j=firstTread+x-i;j<=x;j+=width)
                    if(!Dry(tiles[j]))valid=false;
            if(!valid)continue;
            for(int x=i;x<=flight.Last;x++)
            {
                int top=firstTread+x-i;
                for(int j=top;j<=x;j+=width)regions[j]=-1;
                links.Add((top-width,x+width));
            }
        }
        // The middle board can repeat, and a map can use rear stairs
        // without a matching forward flight. Remove all tread cells
        // before tracing the connected landings.
        for(int i=width;i+3*width<n;i++)
        {
            int length=RearLength(tiles,width,i);
            if(length==0)continue;
            for(int j=0;j<length;j++)regions[i+j*width]=-1;
            links.Add((i+length*width,i-width));
        }
        // A complete vertical stack joins the two dry components on
        // its physical landings. Exclude side returns and tapered ends.
        // A bridge, flight or explicit correction already owns its floor.
        int flights=links.Count;
        if(models)
        for(int i=4*width;i+width<n;i++)
        {
            if(tiles[i].Cliff is not {Art:{Tall:false,NorthEdge:false,Short:false,Foot:542 or 543}} model ||
                tiles[i].CliffFoot!=model.Art.Foot || model.Columns[8]==null)continue;
            int upper=i-(model.Art.Cap<0?4:5)*width,lower=i+width;
            if(upper<0 || regions[upper]!=0 || regions[lower]!=0)continue;
            bool clear=true;
            for(int j=upper+width;j<=i;j+=width)
            {
                var t=tiles[j];
                if(t.Water || t.Deck || t.SurfaceZ.HasValue || t.CliffOpening || t.NativeGrade!=null ||
                    t.Stair!=0 || t.Material is not (null or Kind.Ridge) || j!=i && t.CliffFoot!=0)
                    {clear=false;break;}
            }
            if(!clear)continue;
            links.Add((upper,lower));
        }
        if(links.Count==0)return null;
        if(flights==links.Count)return Resolve(regions,width,links,rise);
        var result=Resolve(flights==0?regions:(int[])regions.Clone(),width,links,rise,flights);
        for(int i=0;i<flights;i++)
        {
            var (top,bottom)=links[i];
            if(result[top]-result[bottom]!=rise)
                return Resolve(regions,width,links.GetRange(0,flights),rise);
        }
        return result.Any(level=>level>=0)?result:null;
    }

    internal static short[] Resolve(int[] regions,int width,IReadOnlyList<(int Upper,int Lower)> links,int rise,
        int firstModel=int.MaxValue)
    {
        int n=regions.Length;
        int count=0;
        var queue=new Queue<int>();
        for(int i=0;i<n;i++)
        {
            if(regions[i]!=0)continue;
            count++;
            void Visit(int j)
            {
                if((uint)j<n && regions[j]==0){regions[j]=count;queue.Enqueue(j);}
            }
            Visit(i);
            while(queue.TryDequeue(out int j))
            {
                if(j%width>0)Visit(j-1);
                if(j%width+1<width)Visit(j+1);
                Visit(j-width);Visit(j+width);
            }
        }
        var graph=new List<(int To,int Delta)>[count+1];
        for(int i=0;i<links.Count;i++)
        {
            var (upper,lower)=links[i];
            int a=regions[upper],b=regions[lower];
            // A cropped flight can leave a dry path through both levels.
            // Keep a contradictory model link in the graph so the entire
            // affected group falls back to the physical column heights.
            if(a<1 || b<1 || a==b && i<firstModel)continue;
            (graph[b]??=new()).Add((a,rise));
            (graph[a]??=new()).Add((b,-rise));
        }
        var levels=new Dictionary<int,int>();
        var visited=new bool[count+1];
        for(int i=1;i<=count;i++)
        {
            if(visited[i] || graph[i]==null)continue;
            var group=new Dictionary<int,int>{{i,0}};
            bool valid=true;
            queue.Enqueue(i);
            while(queue.TryDequeue(out int j))
            {
                visited[j]=true;
                foreach(var (to,delta) in graph[j])
                {
                    int z=group[j]+delta;
                    if(group.TryAdd(to,z))queue.Enqueue(to);
                    else if(group[to]!=z)valid=false;
                }
            }
            int bottom=group.Values.Min();
            if(!valid || group.Values.Max()-bottom>240)continue;
            foreach(var (id,z) in group)levels[id]=z-bottom;
        }
        var result=new short[n];
        for(int i=0;i<n;i++)result[i]=(short)levels.GetValueOrDefault(regions[i],-1);
        return result;
    }
}
