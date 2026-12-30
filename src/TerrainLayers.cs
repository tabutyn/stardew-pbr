using System.Numerics;
using static StardewPBR.Terrain;

namespace StardewPBR;

// The structural owner sets the elevation constraints of a map square.
// Its visible surface can belong to several different xTile layers.
internal sealed partial class TerrainSpriteMap
{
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
            yield return new(n.Sprite,tile,n.Ink);
        }
    }
}

// Source colour and fine relief always come from the same frame. A missing
// texture is different from a transparent pixel in a captured texture.
internal readonly record struct SpriteLayer(TerrainSprite Source,SpriteTile Tile,uint[]? Ink)
{
    internal bool Solid(int index)=>Ink==null || Ink[index]>>24>=128;
    internal uint Color(int index)=>Ink?[index]??0;
    internal Kind MaterialKind(bool stair)=>Tile.Barrier?Kind.Rock:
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
        return Vector3.Normalize(normal+(detail-normal*Vector3.Dot(detail,normal))*(Tile.Front?.66f:.38f));
    }
}

internal sealed partial class SpriteLandscape
{
    internal readonly record struct LayerPart(SpriteLayer Layer,SpriteTile.Piece Mesh,int Z,bool Stair);
    internal sealed class LayerTile
    {
        internal readonly LayerPart[] Parts;
        readonly int[] owners;
        internal LayerTile(LayerPart[] parts,int[] owners){Parts=parts;this.owners=owners;}
        internal ref readonly LayerPart At(int pixel)=>ref Parts[owners[pixel]];
    }

    readonly LayerTile?[] layers;
    readonly SpriteLayer?[] sources;
    internal LayerTile? Layers(int x,int y)=>(uint)x<Width && (uint)y<Height?layers[y*Width+x]:null;
    internal SpriteLayer? Source(int x,int y)=>(uint)x<Width && (uint)y<Height?sources[y*Width+x]:null;
    internal int SplitTiles {get;private set;}

    internal string DescribePixel(int x,int y)
    {
        if(Layers(x/16,y/16) is not { } tile)return Describe(x/16,y/16);
        ref readonly var part=ref tile.At((y&15)*16+(x&15));
        var sprite=part.Layer.Source;
        string kind=part.Stair?"Stairs · 45°":part.Layer.Tile.Kind.ToString();
        return $"{kind} · {sprite.Layer} #{sprite.Id} · seat {part.Z}";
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
                continue;
            }
            var stack=map.TerrainStack(x,y,structures[i]).ToArray();
            sources[i]=stack[0];
            bool rim=stairReturns.TryGetValue(i,out int flightIndex);
            if(!rim && (stack.Length<2 || stack[0].Ink==null || stack[0].Ink!.All(c=>c>>24>=128)))continue;

            var owners=new int[256];
            Array.Fill(owners,-1);
            var parts=new List<LayerPart>();
            var stair=rim?flights[flightIndex]:AdjacentFlight(x,y);
            for(int k=0;k<stack.Length;k++)
            {
                var layer=stack[k];
                bool last=k==stack.Length-1;
                bool primary=k==0;
                bool flight=!layer.Tile.Barrier && stair.HasValue &&
                    (rim || layer.Tile.Kind==ReliefKind.Flight);
                var samples=new BankCell[256];
                int count=0,seat=flight?stair!.Value.Low:placement.Z;
                for(int pixel=0;pixel<256;pixel++)
                {
                    if(owners[pixel]>=0 || !last && !layer.Solid(pixel))continue;
                    owners[pixel]=parts.Count;
                    int u=pixel%16,v=pixel/16;
                    if(rim && placement.Asset.Kind==ReliefKind.SouthHigh)
                    {
                        // The mask separates materials, not two elevations.
                        // Continue the approach across the full rear corner.
                        samples[pixel]=stair!.Value.RearCell(x*16+u,y*16,v,seat);
                    }
                    else if(layer.Tile.Barrier)
                    {
                        var cell=primary?placement.Cell(u,v):layer.Tile.Cell(u,v);
                        samples[pixel]=rim?TrimReturn(cell,stair!.Value,y*16+v,seat):cell;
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
            layers[i]=new(parts.ToArray(),owners);
            SplitTiles++;
        }
    }

    // A stair opening includes the side sprites right up to the turn
    // onto the rear lip. Two equal field levels do not erase that turn.
    // Walk each side independently. A break or a facing corner ends it.
    readonly Dictionary<int,int> stairReturns=new();

    void TraceStairReturns(List<Flight> stairs)
    {
        for(int j=0;j<stairs.Count;j++)
        {
            var s=stairs[j];
            Trace(s.X-1,ReliefKind.WestHigh,444,438);
            Trace(s.X+s.Columns,ReliefKind.EastHigh,441,439);
            void Trace(int x,ReliefKind side,int cap,int turn)
            {
                if((uint)x>=Width)return;
                // Follow the actual side until it turns. The two ends
                // need not be paired or within a fixed number of rows.
                bool started=false;
                for(int y=s.Y+s.Rows-1;y>=0;y--)
                {
                    int i=y*Width+x;
                    var tile=grid[i].Asset;
                    bool corner=tile?.Key==new SpriteKey("outdoorsTileSheet",turn);
                    if(!corner && tile?.Kind!=side && tile?.Key!=new SpriteKey("outdoorsTileSheet",cap))
                    {
                        if(started || y<=s.Y)break;
                        continue;
                    }
                    started=true;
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
                    if(!corner)continue;
                    // Past the turn the exposed part of each rear rim
                    // shares the same approach as the ground behind it.
                    int dx=x<s.X?-1:1;
                    for(int u=x+dx;(uint)u<Width;u+=dx)
                    {
                        int k=y*Width+u;
                        if(grid[k].Asset is not {Kind:ReliefKind.SouthHigh} lip ||
                            lip.Key.Id is 438 or 439 || stairReturns.ContainsKey(k))break;
                        stairReturns[k]=j;
                        if(lip.Key.Id is 389 or 390 or 437)break;
                    }
                    break;
                }
            }
        }
    }

    static BankCell TrimReturn(BankCell cell,Stair run,int row,int seat)
    {
        // Keep the fixed upper rail and reveal only the rock above the treads.
        float a=run.Profile(row)-seat,b=run.Profile(row+1)-seat;
        return new(Math.Max(cell.A,a),Math.Max(cell.B,a),Math.Max(cell.C,b),Math.Max(cell.D,b));
    }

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
