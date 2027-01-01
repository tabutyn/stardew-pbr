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
            var layer=new SpriteLayer(n.Sprite,Asset(n.Sprite),n.Ink);
            return layer.MaterialKind(stair:true)==Kind.Ground?layer:null;
        }
        return null;
    }

    // The concealed rectangle starts at the lower socket and runs
    // towards the foot of the wall. Its projection can cross a second
    // flat Back stamp belonging entirely to the high field. Continue
    // the lower material there, including its relief, while preserving
    // real Back paint on the approach and under a layered lip.
    internal SpriteLayer? LandingPaint(SpriteLandscape land,int x,int y,int start,float z)
    {
        // A concealed bank can start precisely on a row boundary.
        // Select the wet field behind it, never the overlying lawn.
        if(start>0 && land.At(x,start).Mount>z+.01f && Math.Abs(land.At(x,start-1).Mount-z)<.01f &&
            BackFloor(x,start-1) is {Source.Water:true} water)return water;
        if(y>start && land.At(x,y).Mount>z+.01f &&
            BackFloor(x,start) is { } lower)return lower;
        return BackFloor(x,y);
    }

    // Some maps paint the entire floor in the collision layer. Only use
    // a static, fully opaque ground frame when the Back layer is absent.
    internal SpriteLayer? OpaqueFloor(int x,int y)
    {
        SpriteLayer? result=null;
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            var n=entries[k-1];
            if(n.Sprite.Layer=="Back")return null;
            if(result!=null || n.Sprite is not {Layer:"Buildings",Role:TerrainRole.Ground} || n.Animated ||
                n.Ink==null || !n.Ink.All(c=>c>>24==255))continue;
            var tile=Asset(n.Sprite);
            if(tile.Kind==ReliefKind.Floor)result=new(n.Sprite,tile,n.Ink,n.Profile);
        }
        return result;
    }

    // A plank may be painted over a wall rather than a water tile.
    // Only the static timber layer participates, keeping clear pixels
    // available for the complete rock face underneath the crossing.
    internal bool Abutment(int x,int y)=>(Tile(x,y,"Back",staticOnly:true)==812 || Tile(x,y,"Buildings",staticOnly:true)==812) &&
        !HasAssignment(x,y);

    internal SpriteLayer? Timber(int x,int y)
    {
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            var n=entries[k-1];
            if(n.Sprite is {Family:"outdoorsTileSheet",Layer:"Buildings",Id:780 or 781} &&
                n.Ink!=null && !n.Animated && !HasAssignment(x,y))
                return new(n.Sprite,Asset(n.Sprite),n.Ink,n.Profile);
        }
        return null;
    }

    internal bool ShortFoot(int x,int y,int cap)
    {
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            var body=Asset(entries[k-1].Sprite);
            if(body.Barrier)return LowCourse.Is(body.Key) &&
                (cap,body.Key.Id) is (441,384 or 368) or (444,387 or 371) or
                    (445,400) or (446,401 or 402 or 410 or 411);
        }
        return false;
    }

    internal IEnumerable<SpriteLayer> TerrainStack(int x,int y,TerrainSprite? structure,bool backing=false)
    {
        bool reached=structure==null;
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            var n=entries[k-1];
            if(n.Sprite==structure)reached=true;
            if(!reached)continue;
            var tile=Asset(n.Sprite);
            // Back2 shadow paint, decorations, water and placed objects
            // keep their own existing paths. They are not solid terrain.
            if(n.Sprite.Layer!="Back" && (!tile.Barrier || structure==null) &&
                !(backing && !n.Animated && n.Ink!=null))continue;
            yield return new(n.Sprite,tile,n.Ink,n.Profile);
        }
    }
}

// The unseen sides sample the same seasonal 492/517 pair in the atlas
// and in play. The authored camera still samples the original front art.
internal static class RockSurface
{
    internal static uint[] Atlas(Func<int,int,uint> pixel)
    {
        var ink=new uint[16*32];
        for(int y=0;y<32;y++)
        for(int x=0;x<16;x++)
            ink[y*16+x]=pixel(17*16+x,19*16+y) | 0xff000000u;
        return ink;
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
    internal Kind Finish(int pixel,bool stair)=>Tile.Body.Labels?[pixel] switch
    {
        '1' or '4' or '5'=>Kind.Ground,
        '2' or '3'=>Kind.Grass,
        '6'=>Kind.Rock,
        _=>MaterialKind(stair)
    };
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
        readonly int[] owners;
        internal LayerTile(LayerPart[] parts,int[] owners){Parts=parts;this.owners=owners;}
        internal bool Covered(int pixel)=>owners[pixel]>=0;
        internal ref readonly LayerPart At(int pixel)=>ref Parts[owners[pixel]];
    }

    readonly LayerTile?[] layers;
    readonly SpriteLayer?[] sources;
    internal LayerTile? Layers(int x,int y)=>(uint)x<Width && (uint)y<Height?layers[y*Width+x]:null;
    internal SpriteLayer? Source(int x,int y)=>(uint)x<Width && (uint)y<Height?sources[y*Width+x]:null;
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
        if(!tile.Covered((y&15)*16+(x&15)))return "Open";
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
    // A rear lip painted behind the foot of a higher course can continue
    // a lower ledge from either side. Its upper landing must coincide
    // with the foot, and its painted port must match the adjoining rim.
    Placement? BackingRim(int x,int y,Placement front,SpriteTile tile)
    {
        if(front.Asset?.Front!=true || front.Infill!=0 || tile.Boundary is not {Rear:true} edge ||
            !SpriteTile.Rim(tile.Key))return null;
        Placement? result=null;
        for(int dx=-1;dx<=1;dx+=2)
        {
            int exit=edge.Exit(dx);
            if(exit<0 || (uint)(x+dx)>=Width)continue;
            var mate=At(x+dx,y);
            if(mate.Infill!=0 || mate.Asset?.Boundary is not {Rear:true} other ||
                other.Exit(-dx)!=exit || mate.Z+mate.Asset.Maximum!=front.Z)continue;
            if(result is { } first && first.Z!=mate.Z)return null;
            var model=CrestRun.Body(tile,(front.Z-mate.Z)/SpriteTile.Rise);
            if(model.Maximum==mate.Asset.Maximum)result=mate with {Asset=model};
        }
        return result;
    }

    void AssembleLayers(TerrainSpriteMap map,TerrainSprite?[] structures)
    {
        var pieces=new Dictionary<SpriteTile.Cut,SpriteTile.Piece>();
        var fixtures=map.FixtureMasks();
        for(int i=0;i<grid.Length;i++)
        {
            int x=i%Width,y=i/Width;
            var placement=grid[i];
            if(placement.Asset==null || structures[i]==null)
            {
                if(surfaces[i]!=null)sources[i]=map.TerrainStack(x,y,null).First();
                else if(placement.Asset==null && map.OpaqueFloor(x,y) is { } ground)
                {
                    sources[i]=ground;
                    surfaces[i]=ground.Tile;
                }
                continue;
            }
            bool lowRim=LowCourse.Rim(placement.Asset.Key);
            bool span=DiagonalCourse.Pad(placement.Asset.Key) || placement.Asset.Key.Family==CliffSpan.Rim && !lowRim ||
                CliffSpan.Corner(placement.Asset.Key) || TrackBeds.Profile(placement.Asset.Key);
            // Repeated front masonry and tall returns can expose a painted
            // middle from a different row. Keep it on the mounted stone.
            bool facing=!map.HasAssignment(x,y) && (placement.Asset is {Front:true,Role:TerrainRole.Wall} face &&
                face.Top-face.Bottom==16 && placement.Infill!=0 ||
                placement.Connected && placement.Asset is {Key.Family:SpriteTile.TallRim,
                    Boundary:{Rear:false,North:>=0,South:>=0}});
            var native=map.TerrainStack(x,y,structures[i],span);
            var stack=(span?native.OrderByDescending(p=>p.Tile.Barrier):native).ToArray();
            // The stamp supplies the paint. Its structural role selects
            // the same baked body for full and alpha-stencilled placements.
            if(span || lowRim || LowCourse.Is(placement.Asset.Key) || DiagonalCourse.Model(placement.Asset.Key) || placement.Asset.Key.Family is SpriteTile.TallRim or SpriteTile.Sweep || CliffSpan.Alternate(placement.Asset.Key) ||
                DoubleCourse.Variant(placement.Asset.Key) || CliffSpan.Variant(placement.Asset.Key) ||
                TrackBeds.Profile(placement.Asset.Key))stack[0]=stack[0] with {Tile=placement.Asset};
            // A long connected span can have several native layers. Each
            // keeps its own paint and mask on the same rigid support.
            if(span || lowRim)
                for(int k=1;k<stack.Length;k++)
                {
                    var layer=stack[k];
                    if(span && layer.Tile.Barrier)stack[k]=layer with {Tile=placement.Asset};
                    if(lowRim && SpriteTile.Rim(layer.Tile.Key) && !map.Assigned(layer.Source))
                        stack[k]=layer with {Tile=SpriteTile.Get(CliffSpan.RimKey(2,layer.Tile.Key.Id))};
                }
            if(facing)
                for(int k=1;k<stack.Length;k++)
                    if(stack[k].Tile is {Front:true,Role:TerrainRole.Wall} && !map.Assigned(stack[k].Source))
                        stack[k]=stack[k] with {Tile=placement.Asset};
            sources[i]=stack[0];
            // Even a return or a single stamp must respect its silhouette.
            // The exposed Back pixels keep their own support. A missing
            // backing leaves a hole instead of stretching the rock over it.
            bool rim=stairReturns.TryGetValue(i,out int flightIndex);
            bool inset=fixtures.TryGetValue(i,out var fixture);
            bool timber=deck.TryGetValue(i,out var plank);
            if(!rim && !inset && !timber && ((stack[0].Profile??stack[0].Ink) is not { } mask || mask.All(c=>c>>24>=128)))continue;

            var owners=new int[256];
            Array.Fill(owners,-1);
            var parts=new List<LayerPart>();
            var stair=rim?flights[flightIndex]:AdjacentFlight(x,y);
            // Clip the inner shoulder against the landing before choosing
            // the remaining rock panels. Preserve the original paint on
            // both surfaces, even when two layers repeat the same wall.
            if(rim && !span && stair is { } steps && !map.Assigned(stack[0].Source) &&
                placement.Asset.Boundary is {South:>=0} rail &&
                (rail.South==CliffBoundary.Right && (x+1)*16==steps.X ||
                 rail.South==CliffBoundary.Left && x*16==steps.X+steps.Width))
            {
                int backing=1;
                while(backing<stack.Length && stack[backing].Tile==stack[0].Tile)backing++;
                if(backing<stack.Length && !stack[backing].Tile.Barrier)
                    Add(stack[0] with {Tile=stack[backing].Tile},false,true);
            }
            for(int k=0;k<stack.Length;k++)Add(stack[k],k==0);
            if(timber)
            {
                int index=parts.Count;
                for(int j=0;j<256;j++)
                    if(plank.Art.Solid(j))owners[j]=index;
                var surface=new BankCell[256];
                for(int j=0;j<256;j++)
                {
                    float z=plank.Slope*(j%16);
                    surface[j]=new(z,z+plank.Slope,z+plank.Slope,z);
                }
                var cut=new SpriteTile.Cut(plank.Art.Tile,surface,owners,index);
                if(!pieces.TryGetValue(cut,out var mesh))pieces.Add(cut,mesh=cut.Bake());
                parts.Add(new(plank.Art,mesh,plank.Z,false));
            }
            layers[i]=new(parts.ToArray(),owners);
            SplitTiles++;

            void Add(SpriteLayer layer,bool primary,bool shoulder=false)
            {
                bool flight=!layer.Tile.Barrier && stair.HasValue &&
                    (rim || layer.Tile.Kind==ReliefKind.Flight || y*16<stair.Value.Top && stairEnds.ContainsKey(i));
                // A covered return has one physical section. Keep backing
                // pixels on that section with their own layer and material.
                var body=span?placement.Asset:layer.Tile;
                int count=0,seat=flight?stair!.Value.Low:placement.Z;
                if(!primary && !span && !shoulder && !map.HasAssignment(x,y) &&
                    BackingRim(x,y,placement,body) is { } lip)
                {
                    seat=lip.Z;
                    body=lip.Asset!;
                    layer=layer with {Tile=body};
                }
                var samples=body.Barrier?body.Body.Cells:new BankCell[256];
                // On stacked walls, the exposed toe belongs to the upper
                // course and the lip showing through it to the next one.
                if(seaBelowField && !primary && placement.Asset.EndsCourse &&
                    layer.Tile.Kind is ReliefKind.Cap or ReliefKind.EastHigh or ReliefKind.WestHigh)
                    seat-=SpriteTile.Rise;
                for(int pixel=0;pixel<256;pixel++)
                {
                    if(owners[pixel]>=0 || fixture?[pixel]==true)continue;
                    int u=pixel%16,v=pixel/16;
                    // The square ground under a rear lip belongs to the
                    // landing. Paint in front of it does not make it stone.
                    bool shelf=rim && placement.Asset.Boundary is {Rear:true} rear &&
                        v>=rear.FirstUpper(u);
                    if(!layer.Solid(pixel))continue;
                    if(shoulder && !StairEdge(placement,stair!.Value,x,y,u,v,out samples[pixel]))continue;
                    owners[pixel]=parts.Count;
                    // An alpha cut selects cells. It never retargets a rock vertex
                    // to the adjacent flight, soil or another layer's profile.
                    count++;
                    if(body.Barrier || shoulder)continue;
                    if(flight && shelf)
                    {
                        float z=placement.Mount+placement.Asset.Maximum-seat;
                        samples[pixel]=new(z,z,z,z);
                    }
                    else if(flight)samples[pixel]=stair!.Value.Surface(x*16+u,y*16+v,seat);
                    else samples[pixel]=ExposedFloor(placement,stack[0],u,v);
                }
                if(count==0)return;
                // A level cutout is a translated subset of the floor grid.
                // Keep its material ID, even when a second tile uses the same mask.
                if(!flight && body.Kind==ReliefKind.Floor &&
                    LevelCut(samples,owners,parts.Count) is int offset)
                {
                    samples=TerrainCatalog.Body(TerrainCatalog.FloorGrid).Cells;
                    seat+=offset;
                }
                var cut=new SpriteTile.Cut(body,samples,owners,parts.Count);
                if(!pieces.TryGetValue(cut,out var mesh))pieces.Add(cut,mesh=cut.Bake());
                parts.Add(new(layer,mesh,seat,flight));
            }
        }
    }

    // Compare the projected surfaces at their shared vertices. A ground
    // cell crossing the shoulder ends on the rigid rail. A cell entirely
    // behind the rail leaves the original wall panel in place.
    static bool StairEdge(Placement placement,Stair flight,int x,int y,int u,int v,out BankCell join)
    {
        join=default;
        var edge=placement.Asset!.Boundary!.Value;
        if((edge.South==CliffBoundary.Right?u<edge.South:u>=edge.South) ||
            edge.Rear && v<CliffBoundary.Lip)return false;
        var step=flight.Surface(x*16+u,y*16+v,flight.Low);
        var rock=placement.Cell(u,v);
        float z=placement.Mount-flight.Low;
        if(step.A<=rock.A+z && step.B<=rock.B+z && step.C<=rock.C+z && step.D<=rock.D+z)return false;
        join=new(Math.Max(rock.A+z,step.A),Math.Max(rock.B+z,step.B),
            Math.Max(rock.C+z,step.C),Math.Max(rock.D+z,step.D));
        return true;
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
                // End stones can run past the first tread to a higher
                // crest. Follow their actual upper socket to the cap.
                int first=SideHead(s,x,dx);
                for(int y=s.SideEnd-1;y>=0;y--)
                {
                    int i=y*Width+x;
                    if(grid[i].Asset?.Boundary is not { } link ||
                        link.South!=port && (started || link.North!=port))
                    {
                        // The head can begin on the first tread while
                        // the matching cap projects one tile farther up.
                        // Only accept a cap pointing into the same corner.
                        if(started || y<first || y==first && (y==0 ||
                            grid[i-Width].Asset is not {Kind:ReliefKind.Cap,Boundary:{ } cap} ||
                            cap.North!=port))break;
                        continue;
                    }
                    started=true;
                    bool corner=link.Turn;
                    // A long side without a rear turn can belong to a
                    // different terrace farther uphill. Only lock the
                    // extra rows once we have found the matching corner.
                    if(y>=first || corner)
                    {
                        int end=corner?Math.Max(y,first-1):y;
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
                        // At an inside bend the lip can continue up
                        // another course before turning outward.
                        for(int n=k-Width;next.North>=0 && n>=0 && !stairReturns.ContainsKey(n);n-=Width)
                        {
                            if(grid[n].Asset?.Boundary is not { } up || up.South!=next.North)break;
                            next=up;
                            if(next.Turn){ends.Add((n,j));break;}
                            stairReturns[n]=j;
                        }
                        lip=next.Turn?-1:next.Exit(dx);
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

    internal bool OnStep(int x,int y,int row)=>(ReturnAt(x,y)??AdjacentFlight(x,y)) is { } run &&
        row>=run.Top && row<run.Bottom;

    Stair? AdjacentFlight(int x,int y)
    {
        if(stairEnds.TryGetValue(y*Width+x,out var end))return flights[end.Index];
        foreach(var s in flights)
            if((x*16==s.X-16 || x*16==s.X+s.Width) && y*16<s.Bottom && (y+1)*16>s.Top)return s;
        return null;
    }

    static int? LevelCut(BankCell[] samples,int[] owners,int part)
    {
        int? level=null;
        for(int j=0;j<samples.Length;j++)
        {
            if(owners[j]!=part)continue;
            var cell=samples[j];
            level??=(int)cell.A;
            if(cell.A!=level || cell.B!=level || cell.C!=level || cell.D!=level)return null;
        }
        return level;
    }

    static BankCell ExposedFloor(Placement p,SpriteLayer primary,int u,int v)
    {
        // The backing follows the same two-column shoulder as the
        // stone, without the recessed rock relief between its ends.
        var tile=p.Asset!;
        if(DiagonalCourse.Inclined(tile.Key))
        {
            float a=p.Infill+(DiagonalCourse.Mirrored(tile.Key)?16-u:u);
            float b=a+(DiagonalCourse.Mirrored(tile.Key)?-1:1);
            return new(a,b,b,a);
        }
        if(tile.Boundary is {Rear:false,North:>=0,South:>=0})
        {
            if(p.Connected)return p.Cell(u,0);
            // An isolated margin opens directly onto the adjoining soil.
            var rail=p.Cell(u<8?0:15,v);
            return u<8?new(rail.A,rail.A,rail.D,rail.D):new(rail.B,rail.B,rail.C,rail.C);
        }
        if(tile.Boundary is {Rear:true} edge)
        {
            // Under an overhanging turn the first painted texel starts
            // the side. The road exposed above it stays on the lower
            // landing. A wholly clear column still carries the socket.
            if(edge.Turn && v<edge.FirstUpper(u))
            {
                int row=0;
                while(row<16 && !primary.Solid(row*16+u))row++;
                if(v<row && row<16)return default;
            }
            return p.Cell(u,v);
        }
        // The footprint of a turning shelf comes from the rigid stamp.
        // Back paint exposed inside the crest continues on that shelf.
        // Only a cell outside the shelf can rest on the lower landing.
        if((tile.Side || tile.Boundary is {North:>=0,South:<0}) &&
            p.Cell(u,15).Bottom==SpriteTile.Rise)return p.Cell(u,v);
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
        internal Piece Bake()
        {
            var body=asset.Barrier?asset.Body:TerrainCatalog.Body(TerrainCatalog.FloorGrid);
            if(cells!=body.Cells)return SpriteTile.Bake(cells,0,16,0,16,true,mask);
            if(body.Bevel==null && mask.All(word=>word==ulong.MaxValue))return body;
            return body.Select(j=>(mask[j/64]&(1UL<<(j%64)))!=0);
        }
    }

    internal sealed partial class Piece
    {
        internal Piece Select(Func<int,bool> visible)
        {
            var indices=new List<int>();
            var kept=new List<Panel>();
            int index=0;
            foreach(var panel in panels)
            {
                int start=index;
                index+=panel.C==panel.D?3:6;
                int pixel=panel.Pixel;
                if(!visible(pixel))continue;
                // A bevel emits one real triangle in the indexed model
                // and repeats its last corner only in the survey quad.
                if(index-start==6 && Bevel?[pixel] is char tip && tip!='0')
                {
                    int Pick(int k)=>Model.Indices[start+(((tip-'0'+k)%4) switch {3=>5,var n=>n})];
                    int a=Pick(0),b=Pick(1),c=Pick(2);
                    indices.Add(a);indices.Add(b);indices.Add(c);
                    var v=Model.Vertices;
                    var n=Vector3.Normalize(Vector3.Cross(v[b]-v[a],v[c]-v[a]));
                    kept.Add(new(v[a],v[b],v[c],v[c],n,panel.RockSide));
                }
                else
                {
                    kept.Add(panel);
                    for(int k=start;k<index;k++)indices.Add(Model.Indices[k]);
                }
            }
            return indices.Count==Model.Indices.Length?this:
                new(new(Model.Vertices,indices.ToArray()),kept.ToArray(),strip){Labels=Labels,Bevel=Bevel};
        }
    }
}
