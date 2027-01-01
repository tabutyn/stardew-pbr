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
        return head.StartsCourse && foot.EndsCourse &&
            foot.Key is not {Family:"outdoorsTileSheet",Id:>=545 and <=548};
    }

    readonly HashSet<int> stairSides=new();
    internal bool StairSide(int x,int y)=>(uint)x<Width && (uint)y<Height && stairSides.Contains(y*Width+x);
    internal int UnmetGrades {get;private set;}

    readonly Dictionary<int,(int Index,int Rear)> stairEnds=new();
    int SideHead(Flight s,int x,int direction)
    {
        int y=s.Y;
        while(y>0 && At(x,y-1).Asset is {Front:true,EndsCourse:false} stone &&
            SpriteTile.EndSide(stone.Key)==-direction)y--;
        return y;
    }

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
                int head=SideHead(s,x,direction),bottom=s.SideEnd;
                int first=-1;
                for(int y=Math.Max(0,head-1);y<Math.Min(Height,bottom+2);y++)
                {
                    int i=y*Width+x;
                    var asset=grid[i].Asset;
                    if(asset==null){first=-1;continue;}
                    if(!asset.Front)
                    {
                        first=-1;
                        if(y>=s.Y && y<bottom &&
                            asset.Kind==(direction<0?ReliefKind.WestHigh:ReliefKind.EastHigh))
                        {
                            stairSides.Add(i);
                            grid[i]=new(asset,low);
                        }
                        continue;
                    }
                    if(y<head && asset.Kind!=ReliefKind.Cap)continue;
                    if(y>=bottom && asset.Row<2)break;
                    stairSides.Add(i);
                    if(first<0)first=y;
                    if(!asset.EndsCourse)continue;
                    // A taper or a cut-off foot keeps its measured base.
                    if(asset.Top==CliffSpan.Foot && asset.Bottom==0)
                    {
                        SeatFromFoot(x,first,y+1,low);
                        if(SpriteTile.EndSide(asset.Key)!=-direction)break;
                        // The side ends at the returning lip or, on a
                        // clipped flight, the top tread itself.
                        int rear=flights[j].Top+(int)MathF.Floor(flights[j].Board);
                        for(int v=first-1;v>=0 && stairReturns.GetValueOrDefault(v*Width+x,-1)==j;v--)
                        {
                            var turn=At(x,v);
                            if(turn.Asset?.Boundary is not {Turn:true} bend)continue;
                            rear=v*16+bend.Exit(direction)+(int)(turn.Mount+turn.Asset.Maximum);
                            break;
                        }
                        for(int row=first;row<=y;row++)
                            if(grid[row*Width+x].Asset!.Kind==ReliefKind.Face)
                                stairEnds[row*Width+x]=(j,rear);
                    }
                    break;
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

    void GradeFields(HashSet<int> fields,int[] region,List<(int X,int Start,int End,int Courses)> stacks,List<Flight> stairs)
    {
        foreach(int field in fields)GradeField(field,region,stacks,stairs);
    }

    void GradeField(int field,int[] region,List<(int X,int Start,int End,int Courses)> stacks,
        List<Flight> stairs)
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
        if(!Relax(bands))return;
        for(int i=0;i<grid.Length;i++)
        {
            int x=i%Width,y=i/Width;
            if(stairSides.Contains(i) || grades.ContainsKey(i))continue;
            var p=grid[i];
            if(p.Asset!=null || !Floor(x,y))continue;
            float north=rows[i]!.Z,south=rows[i+Width]!.Z;
            if(north==south && north%rise==0)
            {
                grid[i]=new(null,(int)north/rise);
                continue;
            }
            var cells=new Terrain.BankCell[256];
            for(int v=0;v<16;v++)
            {
                float a=north+(south-north)*v/16,b=north+(south-north)*(v+1)/16;
                Array.Fill(cells,new Terrain.BankCell(a,a,b,b),16*v,16);
            }
            approaches[i]=cells;
        }
    }

    bool Relax(IEnumerable<Band> bands)
    {
        var fixedBands=bands.Where(b=>b.Fixed.HasValue).ToArray();
        if(fixedBands.Length==0){UnmetGrades++;return false;}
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
        return true;
    }
}
