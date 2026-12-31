using System.Numerics;
using static StardewPBR.Terrain;

namespace StardewPBR;

// The structural owner sets the elevation constraints of a map square.
// Its visible surface can belong to several different xTile layers.
internal sealed partial class TerrainSpriteMap
{
    // The stair art on Back can extend underneath a cheek. Only
    // ordinary soil and turf can continue across hidden ground.
    internal SpriteLayer? BackFloor(int x,int y)
    {
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            ref readonly var n=ref entries[k-1];
            if(n.Sprite.Layer!="Back" || n.Ink==null)continue;
            var layer=new SpriteLayer(n.Sprite,SpriteTile.Get(new(n.Sprite.Family,n.Sprite.Id)),n.Ink);
            return layer.MaterialKind(stair:true)==Kind.Ground?layer:null;
        }
        return null;
    }

    internal bool ClearMarker(int x,int y,SpriteKey key)
    {
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            var n=entries[k-1];
            if(n.Sprite.Id!=key.Id || n.Sprite.Family!=key.Family)continue;
            if(n.Ink==null || n.Ink.Any(color=>color>>24>=128))return false;
        }
        return true;
    }

    internal IEnumerable<SpriteLayer> TerrainStack(int x,int y,TerrainSprite? structure)
    {
        bool reached=structure==null;
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            var n=entries[k-1];
            if(n.Sprite==structure)reached=true;
            if(!reached)continue;
            var tile=SpriteTile.Get(new(n.Sprite.Family,n.Sprite.Id));
            // Back2 shadow paint, decorations, water and placed objects
            // keep their own existing paths. They are not solid terrain.
            if(n.Sprite.Layer!="Back" && (!tile.Barrier || structure==null))continue;
            yield return new(n.Sprite,tile,n.Ink,n.Profile);
        }
    }
}

// Source colour and fine relief always come from the same frame. A missing
// texture is different from a transparent pixel in a captured texture.
internal readonly record struct SpriteLayer(TerrainSprite Source,SpriteTile Tile,uint[]? Ink,uint[]? Profile=null)
{
    internal bool Solid(int index)=>(Profile??Ink) is not { } mask || mask[index]>>24>=128;
    // Buildings and paired retaining walls have fixed square sockets.
    // A free Front edge hangs over the approach. Trace its first solid
    // structural pixel once per column, ignoring holes inside the turf.
    internal int Lip(CliffBoundary edge,SpriteLandscape.Stair run,int u)
    {
        int row=edge.FirstUpper(u);
        if(edge.Turn && Source.Layer=="Front" && !run.West.Closed && !run.East.Closed)
            while(row<16 && !Solid(row*16+u))row++;
        return row;
    }
    internal uint Color(int index)=>Ink?[index]??0;
    // The rear lip paints turf on both horizontal surfaces. Stone
    // belongs to the vertical cut between them.
    internal Kind MaterialKind(bool stair)=>Tile.Boundary is {Rear:true}?Kind.Ground:
        Tile.Barrier?Kind.Rock:
        Tile.StoneFoot?Kind.Paving:
        !stair?Kind.Ground:
        Source.Family=="town" || Source.Family=="outdoorsTileSheet2" && Source.Id is 789 or 790 or 791
            ?Kind.Paving:Tile.Kind==ReliefKind.Flight?Kind.Wood:Kind.Ground;

    internal Vector3 Relief(int pixel,Vector3 normal)
    {
        if(Ink==null)return normal;
        var ink=Ink;
        float Tone(int n)
        {
            uint c=ink[n];
            if(c>>24<128)c=ink[pixel];
            return ((c&255)+2*((c>>8)&255)+((c>>16)&255))/1020f;
        }
        int u=pixel%16,v=pixel/16;
        float dx=Tone(u==0?pixel:pixel-1)-Tone(u==15?pixel:pixel+1);
        float dy=Tone(v==0?pixel:pixel-16)-Tone(v==15?pixel:pixel+16);
        var detail=new Vector3(dx,dy,-dy);
        float strength=Tile.Boundary is {Rear:true}?.12f:Tile.Front?.66f:.38f;
        return Vector3.Normalize(normal+(detail-normal*Vector3.Dot(detail,normal))*strength);
    }
}

internal sealed partial class SpriteLandscape
{
    internal readonly record struct LayerPart(SpriteLayer Layer,SpriteTile.Piece Mesh,int Z,bool Stair);
    internal sealed class LayerTile
    {
        internal readonly LayerPart[] Parts;
        internal SpriteTile.Piece? TurnSurface {get;init;}
        readonly int[] owners;
        internal LayerTile(LayerPart[] parts,int[] owners){Parts=parts;this.owners=owners;}
        internal ref readonly LayerPart At(int pixel)=>ref Parts[owners[pixel]];
    }

    readonly LayerTile?[] layers;
    readonly SpriteLayer?[] sources;
    internal LayerTile? Layers(int x,int y)=>(uint)x<Width && (uint)y<Height?layers[y*Width+x]:null;
    internal SpriteLayer? Source(int x,int y)=>(uint)x<Width && (uint)y<Height?sources[y*Width+x]:null;
    // The map edge uses a corner of the dirt path between two straight
    // rocks. Continue the level strip immediately south of it, using its
    // own seasonal Back texture and surface. Leave collision untouched.
    int stripRow=-1;
    internal bool ContinuedFloor(int x,int y)=>x==0 && y>=0 && y==stripRow;
    internal int SplitTiles {get;private set;}

    internal string DescribePixel(int x,int y)
    {
        const string tread="Stairs · 45°";
        int tx=x/16,ty=y/16;
        if(Layers(tx,ty) is not { } tile)
        {
            var p=At(tx,ty);
            if(p.Asset is { } asset)return $"{asset.Kind} #{asset.Key.Id} · seat {p.Mount}";
            if(Grade(tx,ty,out _))return "Landing";
            foreach(var s in flights)
                if(x>=s.X && x<s.X+s.Width && y>=s.Top && y<s.Bottom)return tread;
            return "Floor";
        }
        ref readonly var part=ref tile.At((y&15)*16+(x&15));
        var sprite=part.Layer.Source;
        string kind=part.Layer.Tile.Kind.ToString();
        if(part.Stair)
        {
            var c=part.Mesh.Cell(x&15,y&15);
            kind=c.A>c.D || c.A>0 && OnStep(tx,ty,y)?tread:"Floor";
        }
        return $"{kind} · {sprite.Layer} #{sprite.Id} · seat {part.Z+(part.Layer.Tile.Barrier?At(tx,ty).Infill:0)}";
    }

    // Clip each surface in the authored projection. Hidden triangles don't
    // reach the depth buffer or cast a second shadow. The same pieces feed
    // the survey, lighting, GPU and support queries. Cache geometry by the
    // actual mask and profile, independent of colour and absolute elevation.
    void AssembleLayers(TerrainSpriteMap map,TerrainSprite?[] structures)
    {
        var pieces=new Dictionary<SpriteTile.Cut,SpriteTile.Piece>();
        for(int i=0;i<grid.Length;i++)
        {
            int x=i%Width,y=i/Width;
            var placement=grid[i];
            if(placement.Asset==null || structures[i]==null)
            {
                if(surfaces[i]!=null)sources[i]=map.TerrainStack(x,y,null).First();
                if(x==0 && seaBelowField && map.Tile(x,y,"Back")==203 && map.Wall(x,y)==102 &&
                    map.Wall(x,y-1)==399 && map.Tile(x+1,y,"Back")==518 && map.Tile(x,y+1,"Back")==253 &&
                    grid[i+Width].Asset==null && map.TerrainStack(x,y+1,null).FirstOrDefault() is {Source.Id:253} floor)
                {
                    sources[i]=floor;
                    surfaces[i]=floor.Tile;
                    grid[i]=grid[i+Width];
                    stripRow=y;
                }
                continue;
            }
            var stack=map.TerrainStack(x,y,structures[i]).ToArray();
            sources[i]=stack[0];
            bool rim=stairReturns.TryGetValue(i,out int flightIndex);
            if(!rim && (stack.Length<2 || (stack[0].Profile??stack[0].Ink) is not { } mask || mask.All(c=>c>>24>=128)))continue;

            var owners=new int[256];
            Array.Fill(owners,-1);
            var parts=new List<LayerPart>();
            var stair=rim?flights[flightIndex]:AdjacentFlight(x,y);
            bool againstStep=stair.HasValue && (placement.Asset.NarrowEnd || placement.Infill>0) &&
                stack.Any(p=>p.Tile.Kind==ReliefKind.Flight);
            for(int k=0;k<stack.Length;k++)
            {
                var layer=stack[k];
                bool last=k==stack.Length-1;
                bool primary=k==0;
                bool flight=!layer.Tile.Barrier && stair.HasValue &&
                    (rim || layer.Tile.Kind==ReliefKind.Flight);
                var samples=new BankCell[256];
                int count=0,seat=flight?stair!.Value.Low:placement.Z;
                // On stacked walls, the exposed toe belongs to the upper
                // course and the lip showing through it to the next one.
                if(seaBelowField && !primary && placement.Asset.Toe &&
                    layer.Tile.Kind is ReliefKind.Cap or ReliefKind.EastHigh or ReliefKind.WestHigh)
                    seat-=SpriteTile.Rise;
                for(int pixel=0;pixel<256;pixel++)
                {
                    if(owners[pixel]>=0 || !last && !layer.Solid(pixel))continue;
                    owners[pixel]=parts.Count;
                    int u=pixel%16,v=pixel/16;
                    if(placement.Asset.Key is {Family:"outdoorsTileSheet",Id:441 or 444} end &&
                        stair is { } steps && (rim || againstStep))
                    {
                        // Seat the entire end on the tread. If the mask
                        // narrows by a texel halfway down, do not extrude
                        // a second wall along the edge of that texel.
                        float Height(int col,int row)
                        {
                            int inset=end.Id==441?col:16-col;
                            float floor=steps.Profile(y*16+row);
                            // Up to five tread columns show through the cheek.
                            float weight=SpriteTile.TreadWeight(inset);
                            return floor+(steps.Shelf-floor)*weight-seat;
                        }
                        samples[pixel]=new(Height(u,v),Height(u+1,v),Height(u+1,v+1),Height(u,v+1));
                    }
                    else if(placement.Return is {Rear:true,North:>=0} && !rim)
                        samples[pixel]=placement.Cell(u,v);
                    else if(!primary && (placement.Asset.NarrowEnd ||
                        placement.Asset.Kind is ReliefKind.WestHigh or ReliefKind.EastHigh) &&
                        !layer.Tile.Barrier && !flight && !rim && !againstStep)
                    {
                        // An end may be fitted, joined or instanced. Only
                        // its opaque rock can carry a wall in any of those
                        // cases. Clear margins expose the lower landing.
                        samples[pixel]=new(0,0,0,0);
                    }
                    else if(placement.FittedFace!=null)
                    {
                        var c=placement.Cell(u,v);
                        float dz=placement.Mount-seat-(layer.Tile.Barrier?placement.Infill:0);
                        samples[pixel]=new(c.A+dz,c.B+dz,c.C+dz,c.D+dz);
                    }
                    else if(rim && placement.Asset.Boundary is { } edge && (edge.Rear || edge.South>=0))
                    {
                        // The structural sprite partitions the two fields.
                        // The layer mask selects paint independently.
                        var run=stair!.Value;
                        // The outside of a painted rear turn belongs to
                        // the path. Never raise transparent Back pixels
                        // above the approach inside the square corner.
                        if(v<stack[0].Lip(edge,run,u))
                            samples[pixel]=run.Surface(x*16+u,y*16+v,seat);
                        else if(placement.Z!=run.Low)
                        {
                            // A linked diagonal can bound a second, graded
                            // terrace. Preserve its original upper rail.
                            var c=placement.Cell(u,v);
                            int dz=placement.Z-seat;
                            samples[pixel]=new(c.A+dz,c.B+dz,c.C+dz,c.D+dz);
                        }
                        else
                        {
                            float z=run.Shelf-seat;
                            samples[pixel]=new(z,z,z,z);
                        }
                    }
                    else if(layer.Tile.Barrier)
                    {
                        var cell=primary?placement.Cell(u,v):layer.Tile.Cell(u,v);
                        // The apron under a cheek can be a tread even
                        // when a fringe of stone still paints this texel.
                        if(stair is { } side && (rim || primary && againstStep))
                            cell=TrimReturn(cell,side,y*16+v,seat+placement.Infill);
                        samples[pixel]=cell;
                    }
                    else if(flight)
                    {
                        var run=stair!.Value;
                        samples[pixel]=run.Surface(x*16+u,y*16+v,seat);
                    }
                    else samples[pixel]=ExposedFloor(placement,u,v);
                    count++;
                }
                if(count==0)continue;
                var cut=new SpriteTile.Cut(layer.Tile,samples,owners,parts.Count);
                if(!pieces.TryGetValue(cut,out var mesh))pieces.Add(cut,mesh=cut.Bake());
                parts.Add(new(layer,mesh,seat,flight));
            }
            // At a rear turn the Back soil and the fringe of the upper
            // sprite paint one ground surface. Use the same two square
            // rails for the whole tile, even where a single transparent
            // pixel interrupts the grass. Keep pixel ownership for paint.
            SpriteTile.Piece? turn=null;
            if(rim && placement.Asset.Boundary is {Turn:true})
            {
                var cells=new BankCell[256];
                for(int p=0;p<256;p++)
                {
                    var part=parts[owners[p]];
                    var c=part.Mesh.Cell(p%16,p/16);
                    int dz=part.Z-placement.Z;
                    cells[p]=new(c.A+dz,c.B+dz,c.C+dz,c.D+dz);
                }
                var cut=new SpriteTile.Cut(placement.Asset,cells,new int[256],0);
                if(!pieces.TryGetValue(cut,out turn))pieces.Add(cut,turn=cut.Bake());
            }
            layers[i]=new(parts.ToArray(),owners){TurnSurface=turn};
            SplitTiles++;
        }
    }

    // Side walls have first claim on their turns. Then follow each
    // matching rear lip through its far corner, without taking a turn
    // from another flight or continuing down the far side.
    readonly Dictionary<int,int> stairReturns=new();

    void TraceStairReturns(List<Flight> stairs,int[] region)
    {
        var ends=new List<(int Tile,int Owner)>();
        for(int j=0;j<stairs.Count;j++)
        {
            var s=stairs[j];
            Trace(s.X-1,-1,CliffBoundary.Right);
            Trace(s.X+s.Columns,1,CliffBoundary.Left);
            void Trace(int x,int dx,int port)
            {
                if((uint)x>=Width)return;
                // Follow the actual side until it turns. The two ends
                // need not be paired or within a fixed number of rows.
                bool started=false;
                for(int y=s.SideEnd-1;y>=0;y--)
                {
                    int i=y*Width+x;
                    if(grid[i].Asset?.Boundary is not { } link ||
                        link.South!=port && (started || link.North!=port))
                    {
                        // The head can begin on the first tread while
                        // the matching cap projects one tile farther up.
                        // Only accept a cap pointing into the same corner.
                        if(started || y<s.Y || y==s.Y && (y==0 ||
                            grid[i-Width].Asset is not {Kind:ReliefKind.Cap,Boundary:{ } cap} ||
                            cap.North!=port))break;
                        continue;
                    }
                    started=true;
                    bool corner=link.Turn;
                    // A long side without a rear turn can belong to a
                    // different terrace farther uphill. Only lock the
                    // extra rows once we have found the matching corner.
                    if(y>=s.Y || corner)
                    {
                        int end=corner?Math.Max(y,s.Y-1):y;
                        for(int row=y;row<=end;row++)
                        {
                            stairReturns[row*Width+x]=j;
                            stairSides.Add(row*Width+x);
                        }
                    }
                    if(!corner){port=link.North;continue;}
                    int lip=link.Exit(dx);
                    for(int u=x+dx;lip is >0 and <16 && (uint)u<Width;u+=dx)
                    {
                        int k=y*Width+u;
                        if(grid[k].Asset?.Boundary is not { Rear:true } next ||
                            next.Exit(-dx)!=lip || stairReturns.ContainsKey(k))break;
                        if(next.Turn)
                        {
                            ends.Add((k,j));
                            break;
                        }
                        stairReturns[k]=j;
                        lip=next.Exit(dx);
                    }
                    break;
                }
            }
        }
        foreach(var (tile,owner) in ends)stairReturns.TryAdd(tile,owner);

        // The outside corner may be followed by more side pieces before
        // the grass joins the path. Trace actual matching ports, reserving
        // the walls of other staircases first. Never cross a different field.
        foreach(var (tile,owner) in ends)
        {
            if(stairReturns[tile]!=owner)continue;
            var s=stairs[owner];
            int x=tile%Width,dx=x<s.X?-1:1;
            if(s.Y==0 || (uint)(x+dx)>=Width)continue;
            int outside=region[(s.Y-1)*Width+s.X];
            if(outside<0 || region[tile+dx]!=outside)continue;
            int port=grid[tile].Asset!.Boundary!.Value.South;
            for(int i=tile+Width;i<s.Y*Width;i+=Width)
            {
                if(region[i+dx]!=outside || grid[i].Asset?.Boundary is not {Rear:false} link ||
                    link.North!=port || link.South!=port || !stairReturns.TryAdd(i,owner))break;
                stairSides.Add(i);
            }
        }
    }

    static BankCell TrimReturn(BankCell cell,Stair run,int row,float seat)
    {
        // Keep the fixed upper rail and reveal only the rock above the treads.
        float a=run.Profile(row)-seat,b=run.Profile(row+1)-seat;
        return new(Math.Max(cell.A,a),Math.Max(cell.B,a),Math.Max(cell.C,b),Math.Max(cell.D,b));
    }

    internal bool OnStep(int x,int y,int row)=>(ReturnAt(x,y)??AdjacentFlight(x,y)) is { } run &&
        row>=run.Top && row<run.Bottom;

    Stair? AdjacentFlight(int x,int y)
    {
        foreach(var s in flights)
            if((x*16==s.X-16 || x*16==s.X+s.Width) && y*16<s.Bottom && (y+1)*16>s.Top)return s;
        return null;
    }

    static BankCell ExposedFloor(Placement p,int u,int v)
    {
        // A transparent shoulder opens onto the adjoining shelf. The
        // exposed foot of a wall rests on the lower landing. Preserve
        // both rails on a graded return, including its fractional slope.
        var tile=p.Asset!;
        if(tile.Kind is ReliefKind.EastHigh or ReliefKind.WestHigh)
        {
            var left=p.Cell(0,v);
            var right=p.Cell(15,v);
            if(u<8)return new(left.A,left.A,left.D,left.D);
            return new(right.B,right.B,right.C,right.C);
        }
        // Invisible rear boundaries constrain the floor without providing paint.
        if(tile.Kind==ReliefKind.SouthHigh)return p.Cell(u,v);
        if(tile.Side && (tile.ShelfDirection>0?u>7:u<8))return new(SpriteTile.Rise,SpriteTile.Rise,SpriteTile.Rise,SpriteTile.Rise);
        return default;
    }
}

internal sealed partial class SpriteTile
{
    internal sealed class Cut : IEquatable<Cut>
    {
        readonly SpriteTile asset;
        readonly BankCell[] cells;
        readonly ulong[] mask=new ulong[4];
        readonly int hash;

        internal Cut(SpriteTile tile,BankCell[] cells,int[] owners,int index)
        {
            asset=tile;
            this.cells=cells;
            var code=new HashCode();
            code.Add(asset.Key);
            for(int j=0;j<256;j++)
            {
                if(owners[j]!=index)continue;
                mask[j/64]|=1UL<<(j%64);
                code.Add(j);
                code.Add(cells[j]);
            }
            hash=code.ToHashCode();
        }

        public override int GetHashCode()=>hash;
        public override bool Equals(object? other)=>other is Cut cut && Equals(cut);
        public bool Equals(Cut? other)=>other!=null && other.asset==asset &&
            mask.AsSpan().SequenceEqual(other.mask) && cells.AsSpan().SequenceEqual(other.cells);
        internal Piece Bake()=>SpriteTile.Bake(cells,0,16,0,16,true,mask);
    }
}
