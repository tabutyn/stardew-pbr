namespace StardewPBR;
using static Terrain;

internal sealed partial class SpriteLandscape
{
    // Finish mounting whole courses before resolving their alpha cutouts.
    void MountPrecedingCourses()
    {
        foreach(int i in spans.OrderBy(i=>i))
        {
            int y=i/Width;
            var placement=grid[i];var tile=placement.Asset!;
            if(y>0 && !spans.Contains(i-Width) && (tile.Front ||
                CliffSpan.Corner(tile.Key) && !CliffSpan.SaddleModel(tile.Key) && tile.Key.Id%CliffSpan.Stride==0))
            {
                // A preceding column may finish directly on top of a new
                // course. Propagate the common datum through whole pieces
                // while their horizontal ports are level and compatible.
                float target=placement.Mount+tile.Top;
                if(Enumerable.Range(0,16).All(u=>tile.Cell(u,0).A==tile.Top && tile.Cell(u,0).B==tile.Top))
                for(int j=i-Width;j>=0 && !spans.Contains(j) && grid[j].Asset is {Front:true} a;j-=Width)
                {
                    if(!Enumerable.Range(0,16).All(u=>a.Cell(u,15).D==a.Bottom && a.Cell(u,15).C==a.Bottom))break;
                    float delta=target-a.Bottom-grid[j].Mount;
                    if(MathF.Abs(delta)<.001f)break;
                    grid[j]=grid[j] with {Infill=grid[j].Infill+delta};
                    target=grid[j].Mount+a.Top;
                    if(a.Row==0 || a.Cell(0,0).A!=a.Top || a.Cell(15,0).B!=a.Top)break;
                }
            }
        }
    }

    // Hard constraints live at shared *vertices* of the painted contact.
    // Soil can grade into the stone. Neither the tile footprint nor any
    // camera window is allowed to choose a new height for a rock vertex.
    void GradeSpanLandings(TerrainSpriteMap map)
    {
        if(flights.Length==0 && spans.Count==0 && map.Tracks.Runs.Count==0 && localContacts.Count==0 && lowPorts.Count==0)return;
        var ports=new Dictionary<(int X,int Y),float>();
        // A projected knot may be shared by two physically separate
        // sockets. Keep each directed edge pair until the soil is emitted.
        var borders=new Dictionary<(int X,int Y,int Dy),(float A,float B)>();
        void Pin(Port edge,int u,float a,float b)
        {
            var p=edge.Vertex(u);
            if(edge.Dy!=0)borders[(p.X,p.Y,edge.Dy)]=(a,b);
        }
        var soil=new HashSet<int>();
        bool Dry(int x,int y)=>(uint)x<Width && (uint)y<Height &&
            At(x,y).Asset==null && Surface(x,y)?.Kind!=ReliefKind.Flight &&
            !map.Tracks.Contains(x,y) && map.Tracks.Return(x,y)==null &&
            !stairReturns.ContainsKey(y*Width+x);

        foreach(int i in spans.OrderBy(i=>i))
        {
            int x=i%Width,y=i/Width;
            var placement=grid[i];var tile=placement.Asset!;
            foreach(int sign in new[]{-1,1})
            {
                // The underside of a lintel is above the path.
                if(sign>0 && tile.Role==TerrainRole.Wall && !terraceEnds.Contains(i) || !Dry(x,y+sign))continue;
                // An opaque upper layer can cover only part of a foot.
                // Bind the floor to the same exposed sockets the renderer
                // publishes, including the layer below the cutout.
                var edge=new Port(x,y,0,sign);
                for(int u=0;u<16;u++)
                {
                    var (a,b)=edge.Landing(this,u,map);
                    Pin(edge,u,a,b);
                    ports[edge.Vertex(u)]=a;
                    ports[edge.Vertex(u+1)]=b;
                }
                soil.Add(i+sign*Width);
            }
            if(tile.Key.Family is CliffSpan.West or CliffSpan.East || CliffSpan.Grade(tile.Key))
            {
                int shelf=tile.Kind==ReliefKind.WestHigh?-1:1;
                if(Dry(x+shelf,y) && (CliffSpan.Grade(tile.Key) || Math.Abs(At(x+shelf,y).Z-placement.Mount-tile.Maximum)<CliffSpan.Pitch))
                    Meet(new(x,y,shelf,0));
            }
            if(CliffSpan.Rising(tile.Key) || CliffSpan.SaddleModel(tile.Key))
            {
                int dir=tile.Key.Family is CliffSpan.UpWest or CliffSpan.SaddleWest?1:-1;
                if(Dry(x+dir,y))
                {
                    for(int v=0;v<=16;v++)
                    {
                        var c=tile.Cell(dir>0?15:0,Math.Min(15,v));
                        ports[((dir>0?x+1:x)*16,y*16+v)]=placement.Mount+
                            (dir>0?v==16?c.C:c.B:v==16?c.D:c.A);
                    }
                    soil.Add(i+dir);
                }
            }
            if(!CliffSpan.End(tile.Key))continue;
            int dx=tile.Key.Family==CliffSpan.LeftEnd?-1:1;
            if(!Dry(x+dx,y))continue;
            for(int v=0;v<=16;v++)ports[((dx<0?x:x+1)*16,y*16+v)]=placement.Mount;
            soil.Add(i+dx);
        }
        // A connected field can have several different landings. Pin
        // the actual edges where the nominal field link did not fit.
        // The same ground solver handles ordinary and extended walls.
        foreach(var run in flights)
        {
            for(int px=run.X;px<run.X+run.Width;px+=16)
                Meet(new(px/16,run.Top/16,0,-1),approach:true);
        }
        foreach(int i in stairReturns.Keys)
        {
            int x=i%Width,y=i/Width;
            if(At(x,y).Asset?.Boundary is not { } lip)continue;
            if(lip.Rear)Meet(new(x,y,0,-1),approach:true);
            if(lip.South>=0)
            {
                Meet(new(x,y,-1,0),approach:true);
                Meet(new(x,y,1,0),approach:true);
            }
        }
        foreach(var port in lowPorts)
            Meet(port);
        // Seating a short course replaces an earlier approach along its
        // foot. A matching stone contact can still leave a broken soil
        // contact one row farther out. Include both ends of that edge.
        if(lowLandings!=null)
        foreach(int i in lowLandings)
        {
            int x=i%Width,y=i/Width;
            if(!Dry(x,y))continue;
            Join(-1,0);Join(1,0);Join(0,-1);Join(0,1);
            void Join(int dx,int dy)
            {
                if(!Dry(x+dx,y+dy) || new Port(x,y,dx,dy).Gap(this)<=.001f)return;
                soil.Add(i);
                soil.Add(i+dx+dy*Width);
            }
        }
        foreach(var (_,high,low) in LandingPorts())
        {
            Meet(high);
            Meet(low);
        }
        void Meet(Port edge,bool approach=false)
        {
            int x=edge.X+edge.Dx,y=edge.Y+edge.Dy;
            if(!Dry(x,y))return;
            // A flight owns its visible edge, including an exposed strip
            // of the layer underneath. Only pin continuous ground. Two
            // different heights at one vertex denote an actual drop.
            if(approach)
            {
                for(int u=1;u<16;u++)
                    if(Math.Abs(edge.Edge(this,u-1,false).B-edge.Edge(this,u,false).A)>.001f)return;
            }
            else if(At(edge.X,edge.Y).Asset==null || stairSides.Contains(edge.Y*Width+edge.X))return;
            if(edge.Gap(this)>.001f)soil.Add(y*Width+x);
            for(int u=0;u<16;u++)
            {
                var (a,b)=edge.Landing(this,u,map);
                Pin(edge,u,a,b);
                ports.TryAdd(edge.Vertex(u),a);
                ports.TryAdd(edge.Vertex(u+1),b);
            }
        }
        foreach(int i in spans.OrderBy(i=>i))
        {
            int x=i%Width,y=i/Width;
            var placement=grid[i];var tile=placement.Asset!;
            // A crest running across a tile can expose a full tile of
            // high ground on its uphill side. Give it the same weight
            // as the upper bearing, including at a turn.
            bool elbow=tile.Side && At(x,y+1).Asset is {StartsCourse:true} next &&
                DiagonalCourse.Model(next.Key);
            if(tile.StartsCourse && (DiagonalCourse.Model(tile.Key) || elbow))
            foreach(int dxSide in new[]{-1,1})
            {
                if(!Dry(x+dxSide,y))continue;
                var port=new Port(x,y,dxSide,0);
                bool level=true;
                for(int k=0;k<16 && level;k++)
                {
                    var (a,b)=port.Edge(this,k,false);
                    level=a==tile.Maximum+placement.Mount && b==a;
                }
                if(!level)continue;
                float z=tile.Maximum+placement.Mount;
                if(ports.TryGetValue(port.Vertex(0),out float a0) && a0!=z ||
                    ports.TryGetValue(port.Vertex(16),out float a1) && a1!=z)continue;
                Meet(port);
            }
        }
        // A rail bed is constrained even where an earlier floor solve
        // graded over it. Anchor both banks and keep any roof separate.
        foreach(var track in map.Tracks.Runs)
        for(int x=track.Left;x<track.End;x++)
        for(int row=0;row<2;row++)
        {
            int y=track.Row+row,i=y*Width+x;
            if(grid[i].Asset==null)
            {
                grid[i]=default;
                grades.Remove(i);approaches.Remove(i);shelfFill.Remove(i);
            }
            int step=row==0?-1:1;
            if(!Dry(x,y+step))continue;
            for(int u=0;u<=16;u++)ports[(x*16+u,(y+row)*16)]=0;
            int adjacent=i+step*Width;
            if(grid[adjacent].Z!=0 || approaches.ContainsKey(adjacent) || grades.ContainsKey(adjacent) ||
                shelfFill.Contains(adjacent))soil.Add(adjacent);
        }
        // Where the next rigid crest is within one tile of
        // the field, bind its whole edge too. Otherwise a shared corner
        // pulls the soil off the shorter stone. Never grade through a
        // whole storey or across the wrap between two map rows.
        for(int i=Width;i<grid.Length;i++)
        {
            var p=grid[i];
            int x=i%Width,y=i/Width;
            if(p.Asset is not {StartsCourse:true,Front:true} tile || !Dry(x,y-1) ||
                stairSides.Contains(i) || spans.Contains(i) || !Spans(x-1,y) && !Spans(x+1,y))continue;
            float high=p.Mount+tile.Maximum;
            if(Math.Abs(high-grid[i-Width].Z)>=CliffSpan.Pitch)continue;
            var edge=new Port(x,y,0,-1);
            int k=0;
            while(k<16 && edge.Landing(this,k,map)==(high,high))k++;
            if(k==16)Meet(edge);
        }
        foreach(var (i,board) in deck)
        foreach(int dx in new[]{-1,1})
        {
            if(deck.ContainsKey(i+dx))continue;
            int x=i%Width,y=i/Width;
            if(!Dry(x+dx,y))continue;
            soil.Add(i+dx);
            for(int k=0;k<=16;k++)ports[((dx<0?x:x+1)*16,y*16+k)]=board.Z+(dx<0?0:board.Slope*16);
        }
        var splits=new HashSet<(int X,int Y,int Dy)>();
        foreach(var (p,right) in borders)
        {
            if(!borders.TryGetValue((p.X-1,p.Y,p.Dy),out var left) ||
                Math.Abs(left.B-right.A)<.001f)continue;
            int y=(p.Y+(p.Dy<0?-1:0))/16;
            soil.Add(y*Width+p.X/16);
            soil.Add(y*Width+(p.X-1)/16);
            // Approach the split from the lower rear or upper front.
            // Neither arm should be forced to double back under the soil.
            ports[(p.X,p.Y)]=p.Dy<0?Math.Min(left.B,right.A):Math.Max(left.B,right.A);
            splits.Add(p);
            SplitLanding(p.X,p.Y,p.Dy,left.B,right.A);
        }
        if(soil.Count==0)return;

        // Extend into adjacent dry ground, with a fixed outer boundary.
        // Share one correction at each node even across a material change.
        int[] around={-1,1,-Width,Width};
        var region=new HashSet<int>(soil);
        for(int depth=0;depth<4;depth++)
        {
            var next=new HashSet<int>();
            foreach(int i in soil)
            foreach(int step in around)
            {
                int j=i+step;
                if(j<0 || j>=grid.Length || Math.Abs(i%Width-j%Width)>1 ||
                    !Dry(j%Width,j/Width) || !region.Add(j))continue;
                next.Add(j);
            }
            soil=next;
        }
        // A previous shelf fill is one connected support. Taking half of
        // it into the landing would orphan the remaining slope during
        // reservation of nearby stairs and track openings.
        var boundary=new Queue<int>(soil);
        while(boundary.TryDequeue(out int i))
        foreach(int step in around)
        {
            int j=i+step;
            if(!shelfFill.Contains(j) || Math.Abs(i%Width-j%Width)>1 ||
                !Dry(j%Width,j/Width) || !region.Add(j))continue;
            boundary.Enqueue(j);
        }
        // A dry abutment has a fixed surface in the native layer pass.
        // Constrain its shared corners before smoothing, so publishing the
        // plank path cannot detach its neighbouring field.
        int Frame(int x,int y)=>map.Tile(x,y,"Buildings");
        foreach(int i in region)
        {
            int x=i%Width,y=i/Width;
            if(grid[i].Z!=0 || Frame(x,y)>=0 || map.HasAssignment(x,y) ||
                !Terrain.PathLanding(map.Tile(x,y,"Back"),x,y,Frame))continue;
            for(int v=0;v<=16;v+=16)
            for(int u=0;u<=16;u+=16)
                ports.TryAdd((x*16+u,y*16+v),0);
        }
        // Existing slopes outside the adjustable soil have authored edges
        // too. Copy their exact vertices, including fractional approaches.
        foreach(int i in region.OrderBy(i=>i))
        foreach(int step in around)
        {
            int j=i+step;
            if(j<0 || j>=grid.Length || region.Contains(j) || Math.Abs(i%Width-j%Width)>1)continue;
            int x=j%Width,y=j/Width;
            bool track=map.Tracks.Contains(x,y);
            if(!track && !Dry(x,y))continue;
            for(int k=0;k<=16;k++)
            {
                int u=step==1?0:step==-1?16:k,v=step==Width?0:step==-Width?16:k;
                var c=Socket(x*16+Math.Min(u,15),y*16+Math.Min(v,15));
                ports.TryAdd((x*16+u,y*16+v),track?0:v==16?u==16?c.C:c.D:u==16?c.B:c.A);
            }
        }
        var nodes=new Dictionary<(int X,int Y),float>();
        var fixedNodes=new HashSet<(int,int)>();
        foreach(int i in region.OrderBy(i=>i))
        for(int v=0;v<=1;v++)
        for(int u=0;u<=1;u++)
        {
            int x=i%Width+u,y=i/Width+v;
            if(nodes.ContainsKey((x,y)))continue;
            int px=x*16,py=y*16;
            var c=Socket(px-u,py-v);
            float z=LowLanding(i%Width,i/Width)?grid[i].Z:v==0?u==0?c.A:c.B:u==0?c.D:c.C;
            if(ports.TryGetValue((px,py),out float bound))
            {
                nodes[(x,y)]=bound;
                fixedNodes.Add((x,y));
                continue;
            }
            for(int dy=-1;dy<=0;dy++)
            for(int dx=-1;dx<=0;dx++)
            {
                int tx=x+dx,ty=y+dy;
                if((uint)tx>=Width || (uint)ty>=Height || region.Contains(ty*Width+tx))continue;
                fixedNodes.Add((x,y));
                if(map.Tracks.Contains(tx,ty))z=0;
            }
            nodes[(x,y)]=!fixedNodes.Contains((x,y)) && lowLandings!=null?grid[i].Z:z;
        }
        var free=nodes.Keys.Where(p=>!fixedNodes.Contains(p)).ToArray();
        for(int pass=0;pass<16;pass++)
        foreach(var (x,y) in free)
        {
            float a=nodes[(x,y)];
            nodes[(x,y)]=(nodes.GetValueOrDefault((x-1,y),a)+nodes.GetValueOrDefault((x+1,y),a)+
                nodes.GetValueOrDefault((x,y-1),a)+nodes.GetValueOrDefault((x,y+1),a))*.25f;
        }
        bool Shared(int x,int y)=>(uint)y<Height && (x>0 && region.Contains(y*Width+x-1) ||
            x<Width && region.Contains(y*Width+x));
        // Physical run is 16 + dZ. Bound the drop in each continuous
        // strip of soil from both ends, without projecting that limit
        // across a rock face. A short run shares its available depth
        // uniformly instead of pushing a fold onto the final row.
        foreach(var (x,y) in free)
        {
            bool north=Shared(x,y-1);
            if(north && !fixedNodes.Contains((x,y-1)))continue;
            int end=y;
            while(Shared(x,end) && !fixedNodes.Contains((x,end+1)))end++;
            float a=north?nodes[(x,y-1)]:float.NegativeInfinity;
            float b=Shared(x,end)?nodes[(x,end+1)]:float.PositiveInfinity;
            float fall=SpriteTile.Rise*.25f;
            for(int v=y;v<=end;v++)
            {
                if(a-b>fall*(end-y+2))
                    nodes[(x,v)]=(a*(end+1-v)+b*(v-y+1))/(end-y+2);
                else
                {
                    float min=v==y?a-fall:nodes[(x,v-1)]-fall;
                    nodes[(x,v)]=Math.Min(b+fall*(end+1-v),Math.Max(min,nodes[(x,v)]));
                }
            }
        }
        foreach(int i in region)
        {
            int x=i%Width,y=i/Width;
            // Two dry corners that only touch across a rock diagonal
            // occupy distinct surfaces. Bind each to its own directed
            // bearing instead of sending the other side's height across.
            float Corner(int u,int v)
            {
                int dx=u*2-1,dy=v*2-1;
                if(At(x+dx,y).Asset==null || At(x,y+dy).Asset==null ||
                    At(x+dx,y+dy).Asset!=null)return nodes[(x+u,y+v)];
                if(borders.TryGetValue(((x+u)*16-u,(y+v)*16,-dy),out var pin))
                    return u==0?pin.A:pin.B;
                var old=Socket(x*16+15*u,y*16+15*v);
                return v==0?u==0?old.A:old.B:u==0?old.D:old.C;
            }
            float a=Corner(0,0),b=Corner(1,0),c=Corner(1,1),d=Corner(0,1);
            // Extend non-linear border profiles through the tile instead
            // of taking the entire change in its last texel.
            var heights=new float[17*17];
            float Edge(int u,int v,float linear)=>u is 0 or 16 && v is 0 or 16?linear:
                ports.GetValueOrDefault((x*16+u,y*16+v),linear);
            for(int v=0;v<=16;v++)
            for(int u=0;u<=16;u++)
            {
                float north=(a*(16-u)+b*u)/16,south=(d*(16-u)+c*u)/16;
                float west=(a*(16-v)+d*v)/16,east=(b*(16-v)+c*v)/16;
                float z=(Edge(u,0,north)*(16-v)+Edge(u,16,south)*v+
                    (Edge(0,v,west)-west)*(16-u)+(Edge(16,v,east)-east)*u)/16;
                if((v==1 || v==15) && ShoulderAt(x*16+u,y*16+v,out float seat))z=seat;
                heights[17*v+u]=z;
            }
            // Two concave edge corrections can add up to an interior
            // hollow lower than every one of its bearings. A landing
            // must stay inside the range of its actual boundary.
            float min=a,max=a;
            for(int k=0;k<17;k++)
            {
                Include(k);Include(272+k);Include(k*17);Include(k*17+16);
            }
            void Include(int k){min=Math.Min(min,heights[k]);max=Math.Max(max,heights[k]);}
            float HeightAt(int u,int v)=>Math.Clamp(heights[17*v+u],min,max);
            var cells=new BankCell[256];
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)
            {
                float nw=HeightAt(u,v),ne=HeightAt(u+1,v);
                float sw=HeightAt(u,v+1),se=HeightAt(u+1,v+1);
                // Only split the shared knot. A perpendicular wall at
                // the other end of this edge keeps its original priority.
                if(v==0 || v==15)
                {
                    int px=x*16+u,py=y*16+(v==0?0:16),dy=v==0?1:-1;
                    if(borders.TryGetValue((px,py,dy),out var edge))
                    {
                        if(splits.Contains((px,py,dy))){if(v==0)nw=edge.A;else sw=edge.A;}
                        if(splits.Contains((px+1,py,dy))){if(v==0)ne=edge.B;else se=edge.B;}
                    }
                }
                cells[v*16+u]=new(nw,ne,se,sw);
            }
            approaches[i]=cells;
            grades.Remove(i);
            shelfFill.Remove(i);
        }
    }
}
