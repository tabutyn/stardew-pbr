using System.Numerics;

namespace StardewPBR;

// Pre-authored dry stone end blocks, in integral source units. The
// position is the high front socket in world space, never a view ray.
internal readonly record struct CliffBlock(int X,float Y,float Z,int Side,int Depth,int Height)
{
    internal const int Limit=128;
    // A two-tile bore section, one tile along the rail.
    internal static readonly SpriteKey Bore=new("cliffEnd",0),Lining=new("cliffLining",0);
    internal bool OverBed {get;init;}=false;
    internal static SpriteKey Key(int side,int depth,int height)=>new(side==Front?"cliffFoot":"cliffEnd",side*(256*depth+height));
    internal const int Front=2;
    internal SpriteKey Model=>Side==0?(OverBed?Lining:Bore):Key(Side,Depth,Height);
}

internal sealed partial class SpriteLandscape
{
    readonly List<CliffBlock> corners=new(),portals=new();
    readonly List<(int X,int Y,CliffBlock Stone)> ends=new();
    internal IEnumerable<(int X,int Y,CliffBlock Stone)> Ends=>ends;
    internal IEnumerable<CliffBlock> Portals=>portals;

    // Resolve the whole layout only once. The window that happens to
    // contain a joint never decides whether the neighbour exists.
    void AssembleCliffEnds(TerrainSpriteMap map)
    {
        portals.AddRange(PortalStones(map));
        foreach(var run in flights)
        {
            Cut(run,run.X/16-1,1);
            Cut(run,(run.X+run.Width)/16,-1);
        }
        // A board ramp can cut through ordinary full-width stone instead
        // of painted terminal pieces. Follow the actual edge of each stone.
        // A tapered foot can meet the inside edge at full height even though
        // its centre is only half as high. Keep this return beside the cut
        // up to the point where the approach rejoins level ground.
        void Cut(Stair run,int x,int side)
        {
            if(run.Top%16!=0 || run.Bottom%16!=0 || run.Board>=run.Shelf ||
                (uint)x>=Width || run.Top==0)return;
            float top=run.Shelf;
            int first=run.Top/16;
            for(int y=first;y<run.Bottom/16;y++)
            {
                var p=At(x,y);
                if(p.Asset is not {Kind:ReliefKind.Face} a || SpriteTile.EndSide(a.Key)!=0 ||
                    map.HasAssignment(x,y) || !StairSide(x,y))return;
                var start=a.Cell(side>0?15:0,0);
                var end=a.Cell(side>0?15:0,15);
                if(p.Mount+(side>0?start.B:start.A)!=top)return;
                top=p.Mount+(side>0?end.C:end.D);
            }
            if(top!=run.Low)return;
            int edge=side>0?run.X:run.X+run.Width;
            corners.AddRange(Course(edge,run.Top+run.Shelf,run.Shelf,side,
                run.Reach,(int)(run.Shelf-run.Low)));
        }
        for(int i=0;i<grid.Length;i++)
        {
            if(grid[i].Asset==null)continue;
            int x=i%Width,y=i/Width;
            if(map.HasAssignment(x,y))continue;
            foreach(var block in EndStones(x,y,map))ends.Add((x,y,block));
        }
    }
    // Foliage and water frames sometimes occupy the entire stamp between
    // two matching rear sockets. Use the ordinary rim's unpainted stone
    // and lower bed here. The bank never takes over the visible water.
    readonly List<(int X,int Y,int Z,SpriteKey Model)> banks=new();
    internal IEnumerable<(int X,int Y,int Z,SpriteKey Model)> RearBanks=>banks;
    void SeatRearBanks(TerrainSpriteMap map,bool[] wet)
    {
        for(int i=Width;i<grid.Length;i++)
        {
            if(!wet[i-Width] || wet[i] || grid[i].Asset!=null || grid[i-Width].Asset!=null)continue;
            int low=grid[i-Width].Z,high=grid[i].Z;
            int levels=(high-low)/SpriteTile.Rise;
            if(levels is <1 or >3 || high-low!=levels*SpriteTile.Rise)continue;
            int x=i%Width,y=i/Width,start=x;
            bool open=true;
            while(x<Width && wet[i-Width] && !wet[i] && grid[i].Asset==null && grid[i-Width].Asset==null &&
                grid[i].Z==high && grid[i-Width].Z==low)
            {
                if(map.HasAssignment(x,y) || map.HasAssignment(x,y-1) || map.Tracks.Contains(x,y))open=false;
                x++;i++;
            }
            i--;
            if(!open || Socket(start-1,1) is not int left || Socket(x,-1) is not int right)continue;
            var model=CrestRun.Body(SpriteTile.Get(new("outdoorsTileSheet",413)),levels);
            for(int u=start;u<x;u++)banks.Add((u,y,low,model.Key));
            Return(start,left,-1);
            Return(x,right,1);
            int? Socket(int column,int dx)
            {
                for(int j=y;j>=y-1;j--)
                {
                    var p=At(column,j);
                    if(p.Asset?.Boundary is not { Rear:true } edge || edge.Exit(dx)<0 ||
                        p.Mount!=low || p.Mount+p.Asset.Maximum!=high || map.HasAssignment(column,j))continue;
                    return 16*(j-y)+edge.Exit(dx);
                }
                return null;
            }
            void Return(int column,int shift,int direction)
            {
                if(shift==0)return;
                corners.AddRange(Course(column*16,16*y+high+Math.Max(0,shift),high,
                    Math.Sign(shift)*direction,Math.Abs(shift),high-low));
            }
        }
    }

    readonly HashSet<int> extended=new();

    // A displaced pair of ordinary four-frame courses is not evidence
    // of a return. Require an extended wall with repeated infill or
    // a measured span. Never bridge two independent ledges.
    void RecordExtension(int x,int start,int end)
    {
        for(int y=start+1;y<=end;y++)
        {
            if(y!=end && !(At(x,y-1).Asset!.EndsCourse && At(x,y).Asset!.StartsCourse))continue;
            if(y-start>=CliffSpan.Min)
                for(int row=start;row<y;row++)extended.Add(row*Width+x);
            start=y;
        }
    }
    bool Extended(int x,int y)=>extended.Contains(y*Width+x) || Spans(x,y);
    readonly Dictionary<(int X,int Y),float> shoulders=new();
    internal bool ShoulderAt(int x,int y,out float z)=>shoulders.TryGetValue((x,y),out z);
    internal IEnumerable<CliffBlock> Corners=>corners;

    void SplitLanding(int x,int y,int dy,float left,float right)
    {
        float high=Math.Max(left,right);
        int extent=(int)MathF.Ceiling(Math.Abs(left-right));
        shoulders[(x,y+dy)]=dy<0?Math.Min(left,right):high;
        corners.AddRange(Course(x,y+high+(dy>0?1:0),high,left>right?1:-1,extent+1,extent));
    }

    // Lay whole units in courses. Round outwards by less than one unit
    // at a fractional socket. The camera never affects their dimensions.
    internal static IEnumerable<CliffBlock> Course(int x,float y,float z,int side,int depth,int height)
    {
        static int Unit(int remaining)=>1<<BitOperations.Log2((uint)Math.Min(CliffBlock.Limit,remaining));
        for(int h=0;h<height;h+=Unit(height-h))
        for(int d=0;d<depth;d+=Unit(depth-d))
            yield return side==CliffBlock.Front?new(x+d,y,z-h,side,Unit(depth-d),Unit(height-h)):
                new(x,y-d,z-h,side,Unit(depth-d),Unit(height-h));
    }

    // The tunnel shoulders are load-bearing masonry. A full-height
    // side at the sleeper would seal the passage. Divide it at the
    // measured track edges and keep clearance through the arch.
    IEnumerable<CliffBlock> PortalStones(TerrainSpriteMap map)
    {
        if(map.Tracks.Runs.Count==0)yield break;
        foreach(var arch in map.Arches())
        {
            int side=arch.Design==Design.MapRailWestArch?1:-1;
            int x=side==1?arch.Left-1:arch.Left+RailStationArt.Width/16;
            int rail=arch.Top+4;
            if(!map.Tracks.Contains(x+side,rail) || !map.Tracks.Contains(x+side,rail+1))continue;
            int start=rail*16,end=start+32;
            int cut=side==1?(x+1)*16:x*16;
            int front=0,rise=0;
            for(int y=rail-4;y<=rail+3;y++)
            {
                var p=At(x,y);
                if(p.Asset is not {Front:true} tile || map.HasAssignment(x,y))continue;
                int height=(int)(p.Mount+tile.Top);
                // A cap can extend behind the leading pier. Measure the
                // approach from the last masonry socket, independently of
                // which piece supplies the highest point of the roof.
                if(y*16+height<end)continue;
                front=Math.Max(front,y*16+height);
                rise=Math.Max(rise,height);
            }
            if(rise==0)continue;
            foreach(var block in Course(cut,front,rise,side,front-end,rise))
                yield return block;
            // Above the crown both courses already carry the roof.
            // The rear support belongs to the pier and stops at its
            // footing. Extending to the crest cuts through sloping turf.
            foreach(var block in Course(cut,start,RailStationArt.Clearance,side,
                RailStationArt.RearFoot,RailStationArt.Clearance))yield return block;
            // Where the lintel replaces the inner wall, the far end of
            // the opening exposes the cheek of the adjoining course.
            // Stop at the rear of the pier, clear of the track bed.
            int bank=side==1?arch.Left+RailStationArt.Width/16:arch.Left-1;
            var shoulder=At(bank,arch.Top);
            if(shoulder.Asset is {Front:true} stone && !map.HasAssignment(bank,arch.Top))
            {
                float height=shoulder.Mount+(side==1?stone.Cell(0,0).A:stone.Cell(15,0).B);
                int jamb=side==1?bank*16:(bank+1)*16;
                int rear=start-RailStationArt.RearFoot;
                // Keep a bearing across the full width of the stonework.
                // The flared pier is narrower than the opening's square cut.
                int beam=RailStationArt.Clearance;
                foreach(var block in Course(arch.Left*16,rear,beam,CliffBlock.Front,RailStationArt.Width,beam))
                    yield return block;
                int depth=(int)MathF.Ceiling(rear-arch.Top*16-Math.Min(height,RailStationArt.PierHeight));
                foreach(var block in Course(jamb,rear,beam,-side,depth,beam))yield return block;
            }
            // Return the rear lining along the track, leaving both ends
            // open. Keep a real floor under the rock, including in orbit.
            for(int j=x;(uint)j<Width;j-=side)
            {
                if(At(j,rail).Asset==null || map.HasAssignment(j,rail))break;
                yield return new(j*16,start,0,0,end-start,RailStationArt.Clearance)
                    {OverBed=map.Tracks.Contains(j,rail)};
            }
        }
    }

    // The thickness of a course is independent of the viewer. A face
    // ends in solid rock on both sides unless the neighbour seats flush.
    IEnumerable<CliffBlock> EndStones(int x,int y,TerrainSpriteMap map)
    {
        var p=At(x,y);
        if(p.Asset is not { } tile || stairReturns.ContainsKey(y*Width+x) ||
            tile.Key.Family==Section.Body || CliffSpan.End(tile.Key))yield break;
        if(!tile.Front)
        {
            // A longitudinal shelf starts behind its turning cap. Continue
            // its foundation up to the adjacent front course's plane.
            if(tile.Boundary is not {Rear:false,North:>=0} || At(x,y-1).Asset is not {Side:true} turn)
                yield break;
            int dir=-turn.ShelfDirection;
            var terminal=At(x+dir,y);
            if(terminal.Asset is not {Front:true} body || map.HasAssignment(x+dir,y) ||
                turn.ShelfDirection==0 || map.HasAssignment(x,y-1))yield break;
            float z=p.Mount+tile.Maximum;
            float joint=terminal.Mount+(dir>0?body.Cell(0,0).A:body.Cell(15,0).B);
            int edge=(dir>0?x+1:x)*16;
            int height=(int)(tile.Maximum-tile.Minimum);
            foreach(var block in Course(edge,16*y+z,z,dir,(int)MathF.Ceiling(z-joint),height))
                yield return block;
            // The first edge of a side strip is one pixel in from the
            // tile boundary. Turn the footing across that recessed socket.
            if(z>joint)
                foreach(var block in Course(edge-(dir>0?1:0),16*y+z,z,CliffBlock.Front,1,height))
                    yield return block;
            yield break;
        }
        // The last five columns of a terminal stone carry the uneven
        // fringe. A solid spine sits behind that fringe. Where a regular
        // middle is used between end stones, carry the outer rail too.
        if(stairEnds.TryGetValue(y*Width+x,out var flight))
        {
            int dir=x*16<flights[flight.Index].X?1:-1;
            float top=p.Mount+tile.Top;
            int drop=(int)(tile.Top-tile.Bottom);
            int edge=16*x+(dir>0?16:0);
            float front=y*16+top;
            int depth=Math.Max(32,(int)MathF.Ceiling(front-flight.Rear));
            foreach(var block in Course(edge-dir*5,front,top,dir,16,drop))yield return block;
            int lip=SpriteTile.EndSide(tile.Key)==0?0:32;
            foreach(var block in Course(edge-dir,front-lip,top,dir,depth-lip,drop))yield return block;
        }
        // The cutout selects paint on the near end of a solid course.
        // If dry soil or masonry runs underneath, retain the recessed
        // stone core. Never cap a genuine opening in the source layers.
        if(Extended(x,y) && Layers(x,y) is { } layers && !map.Tracks.Contains(x,y) &&
            layers.Parts.Any(part=>!part.Stair && (part.Layer.Tile.Kind==ReliefKind.Floor ||
                part.Layer.Tile.Front && part.Layer.Source.Layer is "Back" or "Back2")) &&
            Enumerable.Range(0,256).All(layers.Covered))
        {
            float top=p.Mount+tile.Top,baseZ=p.Mount+tile.Bottom;
            int extent=(int)MathF.Floor(top-baseZ);
            if(extent>0)
                foreach(var block in Course(x*16,y*16+top-1,top-1,CliffBlock.Front,16,extent))
                    yield return block;
        }
        // A diagonal crossing a straight course has a stepped bearing
        // where their longitudinal sockets differ. Seat it on the lower
        // of the two rails and keep the sculpted fronts unchanged.
        var above=At(x,y-1);
        if(Extended(x,y) && above.Asset is {Front:true,EndsCourse:false} upper &&
            !map.HasAssignment(x,y-1) && !map.Tracks.Contains(x,y) &&
            Layers(x,y)==null && Layers(x,y-1)==null)
        {
            for(int u=0;u<16;u++)
            {
                var a=upper.Cell(u,15);
                var b=tile.Cell(u,0);
                float left=a.D+above.Mount-b.A-p.Mount,right=a.C+above.Mount-b.B-p.Mount;
                if(Math.Abs(left-right)<.001f)continue;
                float high=Math.Max(Math.Max(a.D,a.C)+above.Mount,Math.Max(b.A,b.B)+p.Mount);
                float low=Math.Min(Math.Min(a.D,a.C)+above.Mount,Math.Min(b.A,b.B)+p.Mount);
                foreach(var block in Course(x*16+u,16*y+low,high,CliffBlock.Front,1,(int)MathF.Ceiling(high-low)))
                    yield return block;
            }
        }
        for(int side=-1;side<=1;side+=2)
        {
            if((uint)(x+side)>=Width)continue;
            var other=At(x+side,y);
            if(map.HasAssignment(x+side,y))continue;
            if(!Extended(x,y) && !Extended(x+side,y) || stairReturns.ContainsKey(y*Width+x+side))continue;
            if(other.Asset is not {Barrier:true} neighbour || neighbour.Key.Family==Section.Body)continue;
            bool right=side>0;
            var cap=tile.Cell(right?15:0,0);
            var foot=tile.Cell(right?15:0,15);
            float top=p.Mount+(right?cap.B:cap.A);
            float bottom=p.Mount+(right?foot.C:foot.D);
            // A terminal stone reserves its outermost texel for the
            // path. Where two courses meet, carry the inner bearing
            // through that one-unit rebate to the next stone.
            if(top==bottom && tile.Top>tile.Bottom)
            {
                var inner=tile.Cell(right?14:1,0);
                var baseCell=tile.Cell(right?14:1,15);
                top=p.Mount+(right?inner.B:inner.A);
                bottom=p.Mount+(right?baseCell.C:baseCell.D);
            }
            if(top<=bottom)continue;
            // An open end on one layer can expose continuous stone on
            // another. Read the same shared edge the renderer publishes.
            int u=right?0:15;
            var split=Layers(x+side,y);
            float NeighbourHeight(int row)
            {
                bool exposed=split?.Covered(row*16+u)==true;
                var c=exposed?Socket((x+side)*16+u,y*16+row):neighbour.Cell(u,row);
                return (exposed?0:other.Mount)+(row==0?right?c.A:c.B:right?c.D:c.C);
            }
            float near=NeighbourHeight(0),far=NeighbourHeight(15);
            int depth=(int)MathF.Ceiling(Math.Max(top-near,bottom-far));
            if(depth<=0)continue;
            // A staggered side runs down to the adjacent lower socket
            // if the next row is still solid. Otherwise a diagonal joint
            // can expose the core of the next stone in the column.
            float footZ=At(x,y+1).Asset is {Front:true} && !tile.EndsCourse ?
                Math.Min(bottom,far):bottom;
            // The overlapping screen rows of a track can be well behind
            // the toe in world space. Reserve only real track clearance.
            if(footZ<RailStationArt.Clearance &&
                map.Tracks.Runs.Any(r=>(r.Contains(x,y) || r.Contains(x+side,y)) &&
                    y*16+top-depth<(r.Row+2)*16 && y*16+top>r.Row*16))continue;
            int extent=(int)MathF.Ceiling(top-footZ);
            foreach(var block in Course((right?x+1:x)*16,y*16+top,top,side,depth,extent))
                yield return block;
        }
    }
}

internal sealed partial class Terrain
{
    readonly List<(TerrainCatalog.ReturnFace[] Faces,Vector3 Offset)> blocks=new();
    // Build the contact index only when an audit asks about a split.
    // Include all published side faces, not just split landing corners.
    Dictionary<int,List<(Vector3 A,Vector3 B)>>? abutments;
    Dictionary<int,List<(Vector3 A,Vector3 B)>> SideFaces()
    {
        var index=new Dictionary<int,List<(Vector3 A,Vector3 B)>>();
        foreach(var (mesh,offset) in blocks)
        foreach(var face in mesh)
        {
            if(face.A.X!=face.C.X)continue;
            int x=(int)(face.A.X+offset.X);
            if(!index.TryGetValue(x,out var faces))index[x]=faces=new();
            faces.Add((Vector3.Min(face.A,face.C)+offset,Vector3.Max(face.A,face.C)+offset));
        }
        return index;
    }
    bool SupportedEnd(Vector3 a,Vector3 b)
    {
        if(a==b)return true;
        if(a.X!=b.X || Math.Abs((a.Y-a.Z)-(b.Y-b.Z))>.001f)return false;
        if(!(abutments??=SideFaces()).TryGetValue((int)a.X,out var faces))return false;
        if(a.Z>b.Z)(a,b)=(b,a);
        // Intersect the contact line Y-Z = constant with each face.
        // Adjacent stones can divide that line in depth as well as height.
        float row=a.Y-a.Z,reach=a.Z;
        foreach(var (lo,hi) in faces.OrderBy(f=>Math.Max(f.A.Z,f.A.Y-row)))
        {
            if(Math.Max(lo.Z,lo.Y-row)>reach)break;
            reach=Math.Max(reach,Math.Min(hi.Z,hi.Y-row));
            if(reach>=b.Z)return true;
        }
        return false;
    }
    void PlaceCliffEnds(SpriteLandscape world,MapWindow area)
    {
        void Place(CliffBlock block)
        {
            var offset=new Vector3(block.X-area.X,block.Y-area.Y,block.Z);
            blocks.Add((TerrainCatalog.Returns(block.Model),offset));
        }
        foreach(var bed in world.RearBanks)
        {
            int x=bed.X*16-area.X,y=bed.Y*16-area.Y;
            if(x+16<=0 || x>=w || y<0 || y>=h || Reserved(Math.Max(0,x),y))continue;
            if(y>=16 && x>=0 && x+16<=w && Tile(x,y-16).Water)
                SeatWater(x,y-16,bed.Z);
            blocks.Add((TerrainCatalog.Returns(bed.Model),new(x,y+bed.Z-CliffBoundary.Lip,bed.Z)));
        }
        foreach(var block in world.Portals)
        {
            int width=block.Side==CliffBlock.Front?block.Depth:block.Side==0?16:0;
            if(block.X+width>=area.X && block.X<=area.X+w && block.Y>=area.Y && block.Y-block.Z-block.Depth<area.Y+h)
                Place(block);
        }
        foreach(var corner in world.Corners)
        {
            int x=corner.X-area.X,y=(int)(corner.Y-corner.Z)-area.Y;
            if(x<=0 || x>=w || y+corner.Height<0 || y-corner.Depth>=h)continue;
            int row=Math.Clamp(y,0,h-1);
            if(Reserved(x,row) || Reserved(x-1,row))continue;
            Place(corner);
        }
        foreach(var (x,y,stone) in world.Ends)
        {
            int a=x*16-area.X,b=y*16-area.Y;
            if(a+16>0 && b+16>0 && a<w && b<h && !Reserved(Math.Max(0,a),Math.Max(0,b)))Place(stone);
        }
    }
}
