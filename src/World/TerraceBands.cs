namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    // One turf-to-toe course, including a turn or a separate lip.
    // Repeated infill on long bluffs and the four-part taper use their
    // own contact measurements.
    bool RigidCourse(int x,int start,int end)
    {
        if(end-start is <4 or >5)return false;
        var head=At(x,start).Asset!;
        var foot=At(x,end-1).Asset!;
        return head.Row<=0 && foot.Toe &&
            foot.Key is not {Family:"outdoorsTileSheet",Id:>=545 and <=548};
    }

    readonly HashSet<int> stairSides=new();
    internal bool StairSide(int x,int y)=>(uint)x<Width && (uint)y<Height && stairSides.Contains(y*Width+x);
    internal int UnmetGrades {get;private set;}

    // Both cheeks share the lower landing's datum, even where the
    // painted cap or toe extends past the visible treads. A neighbouring
    // second course starts again after the toe.
    void LockStairSides(List<Flight> stairs)
    {
        for(int j=0;j<stairs.Count;j++)
        {
            var s=stairs[j];
            int low=flights[j].Low/SpriteTile.Rise;
            Lock(s.X-1,-1);
            Lock(s.X+s.Columns,1);
            void Lock(int x,int direction)
            {
                if((uint)x>=Width)return;
                int bottom=s.SideEnd;
                for(int y=Math.Max(0,s.Y-1);y<Math.Min(Height,bottom+2);y++)
                {
                    int i=y*Width+x;
                    var asset=grid[i].Asset;
                    if(asset==null)continue;
                    if(asset.Front)
                    {
                        if(y<s.Y && asset.Kind!=ReliefKind.Cap)continue;
                        if(y>=bottom && asset.Row<2)break;
                    }
                    else if(y<s.Y || y>=bottom ||
                        asset.Kind!=(direction<0?ReliefKind.WestHigh:ReliefKind.EastHigh))continue;
                    stairSides.Add(i);
                    grid[i]=new(asset,low);
                    if(asset.Toe)break;
                }
            }
        }
    }

    // Each node represents a level east-west strip at a tile boundary.
    // Join overlapping strips through the ground between them. Two arms
    // of one field separated by stone never share a node across the gap.
    sealed class Band
    {
        internal readonly HashSet<Band> Adjacent=new();
        internal int? Fixed;
        internal float Z;
    }

    // Two graded fields can meet at a single edge. Collect both rails
    // before baking so the second field cannot erase the first one.
    void GradeFields(HashSet<int> fields,int[] region,List<(int X,int Start,int End,int Courses)> stacks,List<Flight> stairs)
    {
        var changes=new Dictionary<int,SpriteTile.Rails>();
        foreach(int field in fields)GradeField(field,region,stacks,stairs,changes);

        var pieces=new Dictionary<(SpriteTile?,SpriteTile.Rails),SpriteTile.Piece>();
        foreach(var (i,rails) in changes)
        {
            // A fall of a whole source row per pixel would invert the surface.
            if(rails.LowNorth-rails.LowSouth>=16 || rails.HighNorth-rails.HighSouth>=16)
            {
                UnmetGrades++;
                continue;
            }
            var p=grid[i];
            var key=(p.Asset,rails);
            if(!pieces.TryGetValue(key,out var piece))
                pieces.Add(key,piece=SpriteTile.Transition(p.Asset,rails));
            grid[i]=p with {Transition=piece};
        }
    }

    void GradeField(int field,int[] region,List<(int X,int Start,int End,int Courses)> stacks,
        List<Flight> stairs,Dictionary<int,SpriteTile.Rails> changes)
    {
        int rise=SpriteTile.Rise;
        bool Floor(int x,int y)=>(uint)x<Width && (uint)y<Height && region[y*Width+x]==field;
        var rows=new Band?[(Height+1)*Width];
        var bands=new List<Band>();
        for(int y=0;y<=Height;y++)
        {
            Band? row=null;
            for(int x=0;x<Width;x++)
            {
                bool north=Floor(x,y-1),south=Floor(x,y);
                if(!north && !south){row=null;continue;}
                if(row==null || !(north && Floor(x-1,y-1) || south && Floor(x-1,y)))
                {
                    row=new();
                    bands.Add(row);
                }
                rows[y*Width+x]=row;
                if(!north)continue;
                var previous=rows[(y-1)*Width+x]!;
                previous.Adjacent.Add(row);
                row.Adjacent.Add(previous);
            }
        }

        void Pin(int x,int y,int z)
        {
            if(!Floor(x,y))return;
            Fix(rows[y*Width+x]!,z);
            Fix(rows[(y+1)*Width+x]!,z);
        }
        void Fix(Band band,int z)
        {
            if(band.Fixed.HasValue && band.Fixed!=z)UnmetGrades++;
            else band.Fixed=z;
        }

        // Pin the stair approaches first. No slope can pass through a
        // landing or move a rail on either side of the flight.
        for(int j=0;j<stairs.Count;j++)
        {
            var s=stairs[j];
            int low=flights[j].Low;
            for(int x=s.X-1;x<=s.X+s.Columns;x++)
            {
                Pin(x,s.Y-1,low+rise);
                Pin(x,s.Y-2,low+rise);
                Pin(x,s.Y+s.Rows,low);
            }
        }
        foreach(var i in stairSides)
        {
            int x=i%Width,y=i/Width;
            var tile=grid[i];
            int dx=tile.Asset!.Kind switch {ReliefKind.WestHigh=>-1,ReliefKind.EastHigh=>1,_=>0};
            if(dx==0)continue;
            Pin(x+dx,y,tile.Z+rise);
            // A return may run past the stair head. Keep the last
            // strip beside the upper landing level right up to the cut.
            if(!StairSide(x,y-1))Pin(x+dx,y-1,tile.Z+rise);
        }

        foreach(var (x,start,end,_) in stacks)
        {
            if(RigidCourse(x,start,end))
            {
                Pin(x,start-1,At(x,start).Z+rise);
                Pin(x,end,At(x,end-1).Z);
            }
            for(int y=start;y<end;y++)
            {
                var tile=At(x,y);
                if(tile.Asset!.Side)Pin(x+tile.Asset.ShelfDirection,y,tile.Z+rise);
            }
        }

        // Solve only between fixed contacts. A branch with a single
        // contact stays level. Quantized heights keep common vertices
        // bit-identical when baking the strips from opposite sides.
        var fixedBands=bands.Where(b=>b.Fixed.HasValue).ToArray();
        if(fixedBands.Length==0){UnmetGrades++;return;}
        int min=fixedBands.Min(b=>b.Fixed!.Value),max=fixedBands.Max(b=>b.Fixed!.Value);
        foreach(var b in bands)b.Z=b.Fixed??min;
        if(min!=max)
        {
            var variable=bands.Where(b=>!b.Fixed.HasValue).ToArray();
            for(int step=0;step<4096;step++)
            {
                float delta=0;
                foreach(var b in variable)
                {
                    float sum=0;
                    foreach(var other in b.Adjacent)sum+=other.Z;
                    float next=sum/b.Adjacent.Count;
                    delta=Math.Max(delta,Math.Abs(next-b.Z));
                    b.Z=next;
                }
                if(delta<.0001f)break;
            }
            foreach(var b in variable)
            {
                float t=(b.Z-min)/(max-min);
                b.Z=MathF.Round((min+(max-min)*t*t*(3-2*t))*64)/64;
            }
        }

        for(int i=0;i<grid.Length;i++)
        {
            int x=i%Width,y=i/Width;
            if(stairSides.Contains(i) || grades.ContainsKey(i))continue;
            var p=grid[i];
            var rock=p.Asset;
            float low0=p.Z,low1=low0,high0=low0+rise,high1=high0;
            if(rock==null)
            {
                if(!Floor(x,y))continue;
                low0=rows[i]!.Z;
                low1=rows[i+Width]!.Z;
                if(low0==low1 && low0%rise==0)
                {
                    grid[i]=new(null,(int)low0/rise);
                    continue;
                }
            }
            else
            {
                if(rock.Front)continue;
                int dx=rock.Kind switch {ReliefKind.WestHigh=>-1,ReliefKind.EastHigh=>1,_=>0};
                int dy=dx==0?1:0;
                bool upper=Floor(x+dx,y+dy),lower=Floor(x-dx,y-dy);
                if(!upper && !lower)continue;
                if(changes.TryGetValue(i,out var previous))
                {
                    low0=p.Z+previous.LowNorth;
                    low1=p.Z+previous.LowSouth;
                    high0=p.Z+previous.HighNorth;
                    high1=p.Z+previous.HighSouth;
                }
                if(upper)(high0,high1)=Rail(x+dx,y,dy);
                if(lower)(low0,low1)=Rail(x-dx,y,-dy);
                if(low0==p.Z && low1==p.Z && high0==p.Z+rise && high1==p.Z+rise)continue;
            }
            changes[i]=new(low0-p.Z,low1-p.Z,high0-p.Z,high1-p.Z);
        }

        (float,float) Rail(int x,int y,int dy)
        {
            // Continue the end of a horizontal strip under the corner
            // of a rear lip. Never borrow a height across another wall.
            var north=rows[y*Width+x];
            var south=rows[(y+1)*Width+x];
            if(dy>0)north=Across(north,south!,y,y+1);
            if(dy<0)south=Across(south,north!,y+1,y);
            return (north!.Z,south!.Z);

            Band Across(Band? current,Band contact,int edge,int other)
            {
                if(current!=null && contact.Adjacent.Contains(current))return current;
                foreach(int direction in new[]{-1,1})
                    for(int col=x+direction;(uint)col<Width && rows[other*Width+col]==contact;col+=direction)
                        if(Floor(col,y))return rows[edge*Width+col]!;
                return contact;
            }
        }
    }
}

internal sealed partial class SpriteTile
{
    internal readonly record struct Rails(float LowNorth,float LowSouth,float HighNorth,float HighSouth);

    // A flexible return keeps the sprite's cross section and stencil.
    // Only its two boundary elevations vary. Faces never enter this path.
    internal static Piece RaisedTurn(SpriteTile edge,Terrain.BankCell[] apron,float seat,float high)
    {
        var cells=new Terrain.BankCell[256];
        for(int i=0;i<cells.Length;i++)
        {
            var a=apron[i];
            cells[i]=edge.Cell(i%16,i/16).A==0
                ?new(a.A-seat,a.B-seat,a.C-seat,a.D-seat)
                :new(high,high,high,high);
        }
        return Bake(cells,0,16,0,16,true);
    }

    internal static Piece Transition(SpriteTile? edge,Rails rails)=>FitRails(edge,
        v=>rails.LowNorth+(rails.LowSouth-rails.LowNorth)*(v/16f),
        v=>rails.HighNorth+(rails.HighSouth-rails.HighNorth)*(v/16f));

    internal static Piece FitRails(SpriteTile? edge,Func<int,float> lower,Func<int,float> upper)
    {
        var cells=new Terrain.BankCell[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            var c=edge?.Cell(u,v)??default;
            cells[v*16+u]=new(Z(v,c.A),Z(v,c.B),Z(v+1,c.C),Z(v+1,c.D));
        }
        return Bake(cells,0,16,0,16,true);

        float Z(int row,float sample)
        {
            float low=lower(row);
            if(sample==0)return low;
            float high=upper(row);
            return sample==Rise?high:low+(high-low)*(sample/Rise);
        }
    }
}
