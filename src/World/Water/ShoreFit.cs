namespace StardewPBR;

// Stationary map ink in camera coordinates. A wet tile can contain a large
// amount of dry land, or only a sliver of water along one diagonal.
internal sealed class ShoreFit
{
    internal enum Contact : byte { Water, Bank, Land }

    // On the seasonal sheets Buildings supplies the exposed lip.
    // Back continues the submerged rock, even
    // on cells surrounded by water. Other blue bed frames contain plants,
    // gravel or a pool shadow, not relief.
    // Bed frames with an open surface stay under water even on an
    // inside corner. Dry collision neighbours do not paint a bank.
    internal static bool OpenBed(string family,int columns,int back,bool overlay)=>
        !overlay && columns==25 && family.Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) &&
        back is 1229 or 1246 or 1249 or 1273 or 1274 or 1322 or 1323;

    // Open-water marker 125 is transparent. Both diagonal tip variants
    // are submerged, even beside an elevated bridge or a collision marker.
    internal static bool SubmergedTip(int upper,int lower,int overlay)=>
        overlay is -1 or 125 && (upper,lower) is (864,880) or (865,881);

    internal static bool BridgeBank(int board,int backing)=>
        board is 809 or 884 or 885 && backing is >=1243 and <=1245 or >=1266 and <=1270;

    internal static bool PondRock(string family,int id)=>family switch
    {
        "outdoorstilesheet"=>id is >=1243 and <=1245 or >=1266 and <=1270,
        // The second bank sheet includes both ends of the diagonal
        // course. In particular 868/869 have no Buildings tile at all.
        "outdoorstilesheet2"=>id is 820 or 821 or >=832 and <=838 or >=848 and <=853 or
            864 or >=866 and <=869 or 882 or 883 or 896 or 961,
        _=>false
    };

    // A crossing with a deck still needs its physical supports on
    // the bank. For open water the same stamp belongs to RiverStone.
    internal static Contact Abutment(uint ink)=>ink>>24<128 || TownDetails.BridgeRailStone(ink)
        ?Contact.Water:Contact.Land;

    internal static Contact[] Pond(Contact[]? lip,Func<int,uint> bed)
    {
        var ink=lip==null?new Contact[256]:(Contact[])lip.Clone();
        for(int i=0;i<256;i++)
        {
            uint c=bed(i);
            if(ink[i]==Contact.Water && c>>24==255 && !WaterSurface.PaintedWater(c))
                ink[i]=Contact.Bank;
        }
        return ink;
    }
    internal static Contact Classify(string family,uint ink,HashSet<uint>? ground=null)
    {
        // The outdoor overlays leave the lake clear, including the
        // translucent wash. Opaque sheets also paint some of the water.
        if(ink>>24<255)return Contact.Water;
        uint rgb=((ink&255)<<16) | (ink&0xff00) | ((ink>>16)&255);
        return family switch
        {
            "volcano_caldera"=>CalderaArt.LavaInk(ink)?Contact.Water:Contact.Bank,
            "witchswamptiles"=>rgb is 0x315a8e or 0x3a477e or 0x303368 or 0x68aac4 or 0xbadcd8
                ?Contact.Water:Contact.Bank,
            "buglandtiles"=>rgb is 0x00aa77 or 0x128e84 or 0x106f78 or 0x74df88 or 0xaeeaab
                ?Contact.Water:Contact.Bank,
            "deserttiles" or "deserttiles_extended"=>rgb is 0x3283d4 or 0x9bb2ff or 0xeff5ff or 0x484e84 or 0x505aa5
                ?Contact.Water:rgb is 0xffda8f or 0xffd188?Contact.Land:Contact.Bank,
            "beach"=>rgb is 0x80eaf2 or 0xc6eff2 or 0x9cbbeb or 0xd3d8f3
                ?Contact.Water:Contact.Land,
            "island_tilesheet_1"=>rgb is 0x80f2ed or 0xc6f2f0 || WaterSurface.IslandShallows(ink)?Contact.Water:
                rgb is 0xeeba6a or 0xd8a65f or 0xfbc565?Contact.Land:Contact.Bank,
            // Sample the grass and both kinds of flat soil in the
            // current season. Also include the dark grass fringe, which
            // only occurs where the turf meets the rock.
            "outdoorstilesheet" or "outdoorstilesheet2" when ground?.Contains(ink)==true ||
                rgb is 0x356749 or 0x688a38 or 0xbf5a30=>Contact.Land,
            _=>Contact.Bank
        };
    }

    internal static HashSet<uint> GroundPalette(Func<int,int,uint> sample)
    {
        var result=new HashSet<uint>();
        foreach(int frame in new[]{175,226,680})
        for(int y=0;y<16;y++)
        for(int x=0;x<16;x++)
        {
            uint ink=sample(frame%25*16+x,frame/25*16+y);
            if(ink>>24==255)result.Add(ink);
        }
        return result;
    }

    internal readonly record struct Stamp(Dry Edges,int Level,Contact[]? Ink,bool Sand=false,Dry Masked=0,bool Abutment=false)
    {
        // Timber ends and waterfall inlets support only the painted width of the adjacent bank.
        // Its transparent half must meet the water right up to the seam.
        internal bool Supports(Dry edge,int u,int v)=>(Edges&edge)!=0 ||
            (Masked&edge)!=0 && Ink!=null && Ink[Math.Clamp(v,0,15)*16+Math.Clamp(u,0,15)]!=Contact.Water;
    }
    // Measured from the painted foam, including diagonals and adjoining
    // tiles. The same smooth grade dies out on either side of the swash.
    static readonly (int X,int Y,float Span)[] nearShore=(
        from y in Enumerable.Range(-8,17)
        from x in Enumerable.Range(-8,17)
        let d=x*x+y*y
        where d>0 && d<=64
        orderby d
        select (x,y,MathF.Sqrt(d))).ToArray();

    internal static float SandGrade(float distance)
    {
        float t=Math.Clamp(distance/8,0,1);
        return t*t*(3-2*t);
    }
    readonly Dictionary<(int,int),Stamp> tiles=new();
    readonly Dictionary<(int,int),float[]> heights=new();

    internal void Add(int x,int y,Stamp tile)=>tiles.Add((x,y),tile);

    internal IEnumerable<(int,int)> Cells=>tiles.Keys;

    // Fit both sides of each join before creating triangles. Heights live
    // at texel centers, so no footprint average can move the last grass
    // pixel into the lake or lift a ripple onto an adjoining rock.
    internal void Solve(bool review=false)
    {
        // Carry only the painted soil columns under the first board.
        // Otherwise the water constraint pulls dry land down a whole
        // drop *before* the crossing starts. Never edit a cached mask.
        foreach(var ((x,y),tile) in tiles)
        {
            if(!tile.Abutment || tile.Ink==null || !tiles.TryGetValue((x,y+1),out var deck) ||
                deck.Ink==null)continue;
            var under=(Contact[])deck.Ink.Clone();
            for(int u=0;u<16;u++)
                if(tile.Ink[240+u]==Contact.Land)
                    for(int v=0;v<Math.Min(16,-deck.Level);v++)under[16*v+u]=Contact.Land;
            tiles[(x,y+1)]=deck with {Ink=under};
        }
        // A face can start at the last dry texel center. Include the
        // half-pixel between that center and the tile seam when needed.
        if(review)
        {
            var land=new Contact[256];
            Array.Fill(land,Contact.Land);
            foreach(var ((x,y),stamp) in tiles.ToArray())
                if(y>0 && (stamp.Edges&Dry.N)!=0 && stamp.Ink!=null &&
                    Array.IndexOf(stamp.Ink,Contact.Water,0,-16*stamp.Level)>=0)
                    tiles.TryAdd((x,y-1),new((Dry)255,stamp.Level,land));
        }
        foreach(var ((x,y),tile) in tiles)
        {
            float[] z=heights[(x,y)]=new float[256];
            if(tile.Ink==null)
            {
                var fallback=new ShoreTile(tile.Edges,tile.Level,null);
                for(int i=0;i<256;i++)z[i]=fallback.Height(i%16,i/16);
                continue;
            }
            for(int i=0;i<256;i++)
            {
                if(tile.Ink[i]==Contact.Water){z[i]=tile.Level;continue;}
                if(tile.Sand)
                {
                    foreach(var p in nearShore)
                        if(Water(i%16+p.X,i/16+p.Y))
                        {
                            z[i]=tile.Level*(1-SandGrade(p.Span));
                            break;
                        }
                    continue;
                }
                if(tile.Ink[i]==Contact.Land || tile.Level==-1)continue;
                // Lateral rock has a short bevel. A north bank has to
                // accommodate the full projected height of the drop.
                int u=i%16,v=i/16;
                for(int d=1;d*2 < -tile.Level;d++)
                    if(Water(u-d,v) || Water(u+d,v))
                    {
                        z[i]=tile.Level+2*d;
                        break;
                    }
                for(int d=1;d < 2-tile.Level;d++)
                    if(Water(u,v+d))
                    {
                        z[i]=Math.Min(z[i],tile.Level+d*(-tile.Level)/(2f-tile.Level));
                        break;
                    }
            }
            bool Water(int u,int v)
            {
                if((uint)u<16 && (uint)v<16)return tile.Ink[v*16+u]==Contact.Water;
                int dx=u>>4,dy=v>>4;
                return tiles.TryGetValue((x+dx,y+dy),out var other)
                    ?other.Ink?[(v&15)*16+(u&15)]==Contact.Water
                    :!tile.Supports((dx,dy) switch {
                        (-1,-1)=>Dry.NW,(1,-1)=>Dry.NE,(-1,1)=>Dry.SW,(1,1)=>Dry.SE,
                        (0,-1)=>Dry.N,(0,1)=>Dry.S,(-1,0)=>Dry.W,_=>Dry.E},u,v);
            }
        }
        // Whether a rock is relaxed depends on its own material, never
        // on the location name or some distant rock in the capture.
        if(tiles.Values.Any(t=>!t.Sand && t.Ink!=null && Array.IndexOf(t.Ink,Contact.Bank)>=0))
            FitPondFaces();
        // Y = projected row + Z. Fit the rock between the last land
        // and the first water, even when they lie on different tiles.
        // First push the dry constraint down through the bevel, then
        // carry the water constraint back up. Only a wall painted shorter
        // than the physical drop can force a crest to move inland.
        foreach(var ((x,y),tile) in tiles.OrderBy(t=>t.Key.Item2))
        {
            var z=heights[(x,y)];
            var prev=heights.GetValueOrDefault((x,y-1));
            for(int u=0;u<16;u++)
            {
                float min=prev!=null?prev[240+u]-1:tile.Supports(Dry.N,u,0)?-.5f:tile.Level;
                for(int i=u;i<256;i+=16)
                {
                    if(tile.Ink?[i]!=Contact.Water)z[i]=Math.Max(z[i],min);
                    min=z[i]-1;
                }
            }
        }
        foreach(var ((x,y),tile) in tiles.OrderByDescending(t=>t.Key.Item2))
        {
            var z=heights[(x,y)];
            var next=heights.GetValueOrDefault((x,y+1));
            for(int u=0;u<16;u++)
            {
                bool north=tile.Supports(Dry.N,u,0) && !heights.ContainsKey((x,y-1));
                float cap=next!=null?next[u]+1:tile.Supports(Dry.S,u,15)?0:tile.Level+.5f;
                for(int i=240+u;i>=0;i-=16)
                {
                    z[i]=Math.Min(z[i],cap);
                    if(north)z[i]=Math.Max(z[i],-(i/16+.5f));
                    cap=z[i]+1;
                }
            }
        }
    }

    // Relax the bank as one surface across tile seams. Only the rock
    // samples move. The last turf pixel and the first wet one fix the
    // two boundary heights, including at diagonal and concave corners.
    // Prelink the four neighbours once, outside the relaxation loop.
    void FitPondFaces()
    {
        var index=tiles.Keys.Select((key,i)=>(key,i)).ToDictionary(p=>p.key,p=>p.i*256);
        int land=tiles.Count*256;
        var z=new double[land+1];
        var rock=new List<(int I,int W,int E,int N,int S,int Level)>();
        foreach(var ((x,y),tile) in tiles)
        {
            int start=index[(x,y)];
            Array.Copy(heights[(x,y)],0,z,start,256);
            if(tile.Ink==null || tile.Sand)continue;
            int Neighbour(int u,int v,Dry edge)
            {
                if(index.TryGetValue((x+(u>>4),y+(v>>4)),out int offset))
                    return offset+(v&15)*16+(u&15);
                return tile.Supports(edge,u,v)?land:-1;
            }
            for(int i=0;i<256;i++)
            {
                if(tile.Ink[i]!=Contact.Bank)continue;
                int u=i%16,v=i/16;
                rock.Add((start+i,Neighbour(u-1,v,Dry.W),Neighbour(u+1,v,Dry.E),
                    Neighbour(u,v-1,Dry.N),Neighbour(u,v+1,Dry.S),tile.Level));
            }
        }
        // A map-wide residual threshold made the same bank converge to
        // different heights when an unrelated pond entered the crop.
        // Keep red-black SOR independent of the capture. The final
        // projection constraints in Solve still prevent folded triangles.
        for(int pass=0;pass<80;pass++)
        {
            for(int parity=0;parity<=1;parity++)
            foreach(var p in rock)
            {
                if(((p.I^(p.I>>4))&1)!=parity)continue;
                double At(int i)=>i<0?p.Level:z[i];
                double mean=(At(p.W)+At(p.E)+At(p.N)+At(p.S))*.25f;
                double old=z[p.I];
                // Never let an opaque rock converge to exactly the wet
                // plane. The receiver uses that equality to draw waves.
                z[p.I]=Math.Clamp(old+1.72*(mean-old),p.Level+.5f,0);
            }
        }
        foreach(var (key,start) in index)
        {
            var samples=heights[key];
            for(int i=0;i<256;i++)samples[i]=(float)z[start+i];
        }
    }

    // A flat water tile can meet the very tip of a bank. Join only a
    // real shared landing, where both adjoining shore pieces request the
    // same dry corner. The 256 water samples remain at the pool height.
    internal Dry BankTips(int x,int y)
    {
        if(!tiles.TryGetValue((x,y+1),out var front))return 0;
        bool Joint(int dx,Dry edge)=>front.Supports(edge,dx<0?0:15,0) &&
            tiles.TryGetValue((x+dx,y),out var side) && side.Level==front.Level &&
            side.Level==tiles[(x,y)].Level && side.Supports(Dry.S,dx<0?15:0,15) &&
            !tiles.ContainsKey((x+dx,y+1));
        return (Joint(-1,Dry.W)?Dry.SW:0)|(Joint(1,Dry.E)?Dry.SE:0);
    }

    internal ShoreTile Mesh(int x,int y,Dry tips=0)
    {
        var tile=tiles[(x,y)];
        if(tips!=0)tile=tile with {Edges=tips};
        var grid=new float[18*18];
        var z=heights[(x,y)];
        for(int v=0;v<16;v++)
            Array.Copy(z,v*16,grid,19+v*18,16);

        // Border knots are shared by two or four tiles. Unmeshed land
        // and open water already have a fixed plane all the way to the edge.
        float Border(int a,int b)
        {
            float sum=0;
            int count=0;
            bool water=false;
            for(int v=b==17?15:b-1;v<=(b==0?0:b-1);v++)
            for(int u=a==17?15:a-1;u<=(a==0?0:a-1);u++)
            {
                int dx=u>>4,dy=v>>4;
                if(heights.TryGetValue((x+dx,y+dy),out var near))
                {
                    sum+=near[(u&15)+16*(v&15)];
                    count++;
                    continue;
                }
                var edge=(dx,dy) switch
                {
                    (-1,-1)=>Dry.NW,(1,-1)=>Dry.NE,(-1,1)=>Dry.SW,(1,1)=>Dry.SE,
                    (-1,0)=>Dry.W,(1,0)=>Dry.E,(0,-1)=>Dry.N,_=>Dry.S
                };
                if(tile.Supports(edge,u,v))return 0;
                water=true;
            }
            return water?tile.Level:sum/count;
        }
        for(int a=0;a<=17;a++)
        {
            grid[a]=Border(a,0);
            grid[306+a]=Border(a,17);
        }
        for(int a=0;a<=17;a+=17)
        {
            for(int b=1;b<=16;b++)
                grid[b*18+a]=Math.Clamp(Border(a,b),grid[a]-b+.5f,grid[306+a]+16.5f-b);
        }
        return new ShoreTile(tile.Level,grid);
    }
}
