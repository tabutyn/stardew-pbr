namespace StardewPBR;

// In the indoor sheets the narrow border is a plan view of the wall top.
// Only the back of the room also has a painted vertical face. Read both
// layers before clipping to the viewport, including corners on Buildings.
internal sealed class RoomPerimeter
{
    internal readonly Dictionary<(int X,int Y),(int Tile,IndoorWall.Trim Trim)> Caps=new();
    internal readonly Dictionary<(int X,int Y),IndoorWall.Span> Faces=new();
    internal readonly HashSet<(int X,int Y)> Behind=new();
    internal readonly HashSet<(int X,int Y)> Partitions=new();
    internal readonly Dictionary<(int X,int Y),FloorEdge> Thresholds=new();

    // A complete rim can surround a room within a larger drawing.
    // Trace the exterior only around closed outlines. A missing return
    // in a renovation fragment must never erase the walkable floor.
    internal void MaskOutside(int width,int height)
    {
        var visited=new HashSet<(int X,int Y)>();
        var queue=new Queue<(int X,int Y)>();
        void Visit(int x,int y)
        {
            if((uint)x<width && (uint)y<height && !Caps.ContainsKey((x,y)) && visited.Add((x,y)))
                queue.Enqueue((x,y));
        }
        for(int x=0;x<width;x++){Visit(x,0);Visit(x,height-1);}
        for(int y=0;y<height;y++){Visit(0,y);Visit(width-1,y);}
        while(queue.TryDequeue(out var cell))
        {
            var (x,y)=cell;
            Visit(x-1,y);Visit(x+1,y);Visit(x,y-1);Visit(x,y+1);
        }
        if(Faces.Count>0 && !Faces.Keys.Any(visited.Contains))Behind.UnionWith(visited);
    }

    internal enum Family { Animal, Timber, Stone }

    // Recessed sills and stepped headers extend only the painted
    // width of the rail. The offset moves the joint as a unit. A
    // negative start carries the side back to the previous bearing.
    internal static IEnumerable<IndoorWall.Board> EndBoards(RoomKey key)
    {
        if(key is {Sheet:"towninterior",Columns:32,Tile:2131})
        {
            yield return new(0,0,false);
            yield return new(48,0,false);
        }
        if(key is not {Sheet:"cooptiles",Columns:4})yield break;
        if(key.Tile==5)yield return new(32,-32,false);
        if(key.Tile is 3 or 7 or 8 or 10)
        {
            foreach(int offset in new[]{0,5,13})
                yield return new(offset,key.Tile is 8 or 10?-offset:0,false);
            if(key.Tile is 8 or 10)yield return new(0,8,false);
            if(key.Tile==3)yield return new(32,0,false);
        }
    }

    // The three stamps at a bevel are a header end, a turn and the
    // start of a rail in the neighboring column. A lone corner index on
    // a lower layer can simply be a collision stamp under a square joint.
    internal static bool TimberTile(int id)=>id is 1 or 2 or 3 or 9 or 10 or 11 or 32 or 36 or
        33 or 35 or 41 or 43 or 1428 or 1429 or 64 or 68 or 96 or 130 or >=160 and <=167
        or 192 or 193 or 194 or 196 or 197 or 2120 or 2121 or 2123 or 2124 or 2126 or 2152 or 2153;
    // Match compatible joints across sheets. The key still selects
    // the baked contour and paint, including shorter alternate tips.
    internal static int TimberJoint(RoomKey key)=>(key.Sheet,key.Columns,key.Tile) switch {
        ("towninterior",32,_)=>key.Tile,
        ("towninterior_2",32,131)=>100,
        ("farmhouse_tiles",12,87)=>2,
        ("farmhouse_tiles",12,229)=>193,
        ("farmhouse_tiles",12,231)=>194,
        _=>-1
    };
    internal static bool DoubleRail(int id)=>id is 100 or 132 or 19 or 128;
    internal static int Bevel(int id)=>id switch {
        33 or 41 or 1429=>-1,35 or 43 or 1428=>1,_=>0
    };
    static bool Shoulder(int id)=>id is 9 or 11 or 32 or 36;

    // A rear header and its returning sides share a plane. Walk from
    // each elbow back up the run. A divider ending at another wall stays
    // on that plane throughout. Sides reaching the near sill instead
    // end at the walkable floor, clipping the part behind the header.
    internal void SeatTimber(int inset,Func<int,int,bool> paper)
    {
        int Id(int x,int y)=>Caps.TryGetValue((x,y),out var c)?c.Tile:-1;
        static bool Rail(int id)=>id is 64 or 68 or 2152 or 2153;
        var raised=new HashSet<(int,int)>();
        foreach(var ((x,y),(id,trim)) in Caps)
        {
            if(id is not (193 or 194) || !paper(x,y+1) && !trim.Rear)continue;
            raised.Add((x,y));
            int top=y-1;
            while(Rail(Id(x,top)))top--;
            if(Shoulder(Id(x,top)))
                for(int row=top+1;row<y;row++)raised.Add((x,row));
        }
        foreach(var ((x,y),(id,t)) in Caps.ToArray())
        {
            int height=t.Height-inset;
            bool turn=raised.Contains((x,y));
            bool rear=t.Rear || turn;
            bool panel=rear && (t.Strip?.PaintedFace==true ||
                id is 193 or 194 && Id(x,y+1) is not (132 or 19) && paper(x,y+1));
            // Alternate header and jamb artwork can replace the lowest
            // wallpaper row. The inner edge sets the seat for the whole stack.
            if(panel && id is 193 or 194)
            {
                int top=(y+1)*16;
                var bearing=new IndoorWall.Span(x*16,top,x*16+16,top+t.Height);
                for(int row=1;row<=t.Height/16;row++)Faces[(x,y+row)]=bearing;
            }
            int offset=rear?height:t.Strip?.South??0;
            if(id==2120 && !rear)offset=Id(x-1,y) is >=160 and <=167?Caps[(x-1,y)].Trim.Strip!.Value.South:
                Id(x+1,y) is >=160 and <=167?Caps[(x+1,y)].Trim.Strip!.Value.South:8;
            int start=0;
            bool hidden=t.Cutaway && !turn;
            int last=y-1;
            while(Rail(Id(x,last)))last--;
            bool fromSill=Id(x,last) is 162 or 163 or 19;
            // A double rail ends in a T with the neighboring sill. The
            // rear wall can occupy the first few rows, even part of the
            // joint itself. Clip the rail to that bearing and let the
            // next return reach back to the same sill.
            if(DoubleRail(id))
            {
                int above=y-1;
                while(Id(x,above)==132)above--;
                offset=8;
                if(id is 132 or 19 && (raised.Contains((x,above)) || Shoulder(Id(x,above))))
                {
                    start=Math.Max(0,height-offset-(y-above-1)*16);
                    hidden=start>=16;
                }
            }
            if(Rail(id) && !turn)
            {
                if(Shoulder(Id(x,last)))
                {
                    start=Math.Max(0,height-(y-last-1)*16);
                    hidden=start>=16;
                }
                else if(fromSill)offset=8;
            }
            if(id is 96 or 130)
            {
                var neighbor=Caps.GetValueOrDefault((x+(id==96?1:-1),y));
                offset=fromSill?8:neighbor.Trim.Strip?.South??0;
            }
            if(id is 160 or 167 or 96 or 130 && Rail(Id(x,y-1)) && !fromSill)start=-offset;
            if(id is 193 or 194 && rear && !raised.Contains((x,y-1)) &&
                (fromSill || Rail(Id(x,y-1))))start=(fromSill?8:0)-height;
            Caps[(x,y)]=(id,t with {Height=height,Rear=rear,Cutaway=hidden,
                Timber=hidden?null:new(offset,start,panel)});
        }
    }

    // Callbacks return -1 for empty cells and for tiles from other sheets.
    internal static RoomPerimeter Read(Family family,int width,int height,
        Func<int,int,int> front,Func<int,int,int> buildings,Func<int,int,bool> paper,bool timberHeader=false)
    {
        var result=new RoomPerimeter();
        bool animal=family==Family.Animal,stone=family==Family.Stone;
        int Tile(int x,int y)
        {
            if((uint)x>=width || (uint)y>=height)return -1;
            bool Rim(int t)=>family switch {
                Family.Animal=>t is >=0 and <=11,
                Family.Stone=>t is 2131 or 2132 or 2163,
                _=>TimberTile(t) && (t is not (1 or 3 or 32 or 36) && Bevel(t)==0 ||
                    timberHeader && Corner(t))
            };
            bool Corner(int t)
            {
                bool Has(int u,int v,int i)=>(uint)u<width && (uint)v<height &&
                    (front(u,v)==i || buildings(u,v)==i);
                if(t is 32 or 36)return Has(x+(t==32?1:-1),y-1,t==32?1:3) ||
                    t==32 && Has(x+1,y-1,192);
                if(t is 1 or 3)return Has(x+(t==1?-1:1),y+1,t==1?32:36) ||
                    y+1<height && (Bevel(front(x,y+1))!=0 || Bevel(buildings(x,y+1))!=0);
                return Has(x,y-1,Bevel(t)<0?1:3) || Bevel(t)<0 && Has(x,y-1,192);
            }
            int f=front(x,y),b=buildings(x,y);
            // A solid black Front tile masks the disused barn wing.
            if(animal && f==48)return -1;
            if(Rim(f))return f;
            if(family==Family.Timber && (DoubleRail(f) || DoubleRail(b)))
            {
                // Only claim complete runs. Door faces can hide the end
                // of a divider and loose backing art uses the same stripe.
                int Raw(int u,int v)
                {
                    if((uint)u>=width || (uint)v>=height)return -1;
                    int upper=front(u,v);
                    return TimberTile(upper) || DoubleRail(upper)?upper:buildings(u,v);
                }
                int rail=Raw(x,y);
                int row=rail==100?y+1:y;
                while(Raw(x,row)==132)row++;
                if(Raw(x,row-1) is 100 or 132 &&
                    (Raw(x,row)==19 && Raw(x+1,row) is >=160 and <=167 ||
                     Raw(x,row)==128 && Raw(x-1,row)==166))return rail;
            }
            return Rim(b)?b:-1;
        }

        // Measure one full painted course, from under the rear trim to the
        // last wall row. Equipment and doors can hide individual columns.
        int rows=timberHeader?3:0;
        for(int y=0;y<height-1;y++)
        for(int x=1;x<width-1;x++)
        {
            int tile=Tile(x,y);
            if(animal && tile==1 && buildings(x,y+1) is 16 or 24 or 60 or 61)
            {
                if(y+2<height && buildings(x,y+2) is 20 or 47)rows=2;
            }
            else if(stone && tile==2132 && buildings(x,y+1)==2159 &&
                y+3<height && buildings(x,y+3)==2160)rows=3;
            else if(family==Family.Timber && tile is 2 or 10 && paper(x,y+1))
            {
                int n=1;
                while(y+1+n<height && paper(x,y+1+n))n++;
                rows=Math.Max(rows,n);
            }
        }
        // The shadow grid stores each column in one byte.
        if(rows==0 || rows>byte.MaxValue/16)return result;
        int rise=rows*16;
        int thickness=animal?7:stone?16:9;
        int frontDepth=animal?5:stone?16:8;
        // A pile spans the Front 58 and Buildings 62 courses right
        // up to the last floor edge. Carry this run and its two returns
        // into the unused space before the recessed threshold together.
        bool logs=animal && height>=3 && Enumerable.Range(0,width).Any(x=>
            front(x,height-3)==58 && buildings(x,height-2)==62);
        int serviceGap=logs?8:0;

        // A partition can share the same drawn line with the front
        // sill of the next room. Its beveled T joint and door jamb
        // identify which runs also carry a full wall below the cap.
        var shared=result.Partitions;
        if(family==Family.Timber && timberHeader)
            for(int y=0;y<height-1;y++)
            for(int x=0;x<width;x++)
            {
                if(Tile(x,y)!=192 || Bevel(Tile(x,y+1))!=-1)continue;
                if(Tile(x-1,y)==160)shared.Add((x-1,y));
                for(int i=x;Tile(i,y) is 192 or 196 or 197 or 2120 or 165;i++)shared.Add((i,y));
            }
        bool Jamb(int x,int y)=>timberHeader && y+1<height &&
            Tile(x,y) is 193 or 194 && buildings(x,y+1) is 54 or 55 or 154 or 155;
        bool Rear(int x,int y)=>family switch {
            Family.Animal=>Tile(x,y) is 0 or 1 or 2 or 5 or 11,
            Family.Stone=>Tile(x,y) is 2131 or 2132 && y+1<height && buildings(x,y+1)==2159,
            _=>shared.Contains((x,y)) || Tile(x,y) is 1 or 2 or 3 or 9 or 10 or 11 or 32 or 36 or 2121 or 2123 or 2124 or 2126 || Bevel(Tile(x,y))!=0 || Jamb(x,y)
        };
        bool Face(int x,int y)=>Rear(x,y) && (animal?Tile(x,y) is 1 or 11:
            stone?Tile(x,y)==2132:Tile(x,y) is 2 or 10 or 2121 or 2126 ||
            shared.Contains((x,y)) && Tile(x,y) is not (160 or 192) || Jamb(x,y));

        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int id=Tile(x,y);
            if(id<0)continue;
            bool rear=Rear(x,y);
            // Where two caps meet back-to-back in the barn, the strip
            // above the stall wall is the far edge of that same divider.
            bool divider=animal && id is 3 or 9 && Rear(x,y+1);
            bool left=animal?id is 0 or 4 or 8:stone?x==0:id is 9 or 32 or 64 or 96 or 160 or 194 or 2152;
            bool right=animal?id is 2 or 6 or 10:stone?x==width-1:id is 11 or 36 or 68 or 130 or 167 or 193 or 2153;
            if(stone && id==2131 && !rear && Tile(x,y-1)==2131)
            {
                left=Tile(x+1,y)==2131;
                right=Tile(x-1,y)==2131;
            }
            int l=left?16-thickness:0,r=right?thickness:16;
            int top=left || right?0:16-frontDepth;
            if(rear)top=animal?9:stone?0:6;
            // A double jamb where two rooms meet shares a continuous
            // header. At a stepped rear corner, carry the side to the
            // recessed panel rather than stopping at its screen row.
            if(family==Family.Timber)
            {
                if(id==11 && Rear(x+1,y))r=16;
                if(id==9 && Rear(x-1,y))l=0;
                if(id==194 && Face(x-1,y) || id==193 && Face(x+1,y))
                {
                    rear=true;l=0;r=16;top=-rise;
                }
                if(rear && Tile(x,y-1) is 96 or 130)top=-rise;
            }
            if(animal && id==5)top=-rise;
            if(divider)top=11;
            if(animal && id is 1 or 11 && Tile(x,y-1) is 3 or 9)top=0;
            // The stall meets the uninterrupted west exterior. Only its
            // horizontal part is offset to the seat of the rear wall.
            if(animal && id==0 && Tile(x,y-1)==8){rear=false;top=0;}
            var side=left?IndoorWall.Side.Left:right?IndoorWall.Side.Right:IndoorWall.Side.Front;
            // Floor items can occupy the last row underneath the Front
            // ink. Seat the inside of that wall at the tile boundary.
            // The recessed threshold ends at the actual map limit.
            bool south=!stone && !rear && !divider && y+1<height &&
                (animal?id is 3 or 7 or 8 or 9 or 10:id is >=160 and <=167) &&
                !(animal && id==8 && Tile(x,y+1)==0);
            if(logs && y==height-1 && (left || right))top+=serviceGap;
            // A square corner can remain on the blocking layer behind a
            // bevel. Preserve the drawing without a second physical post.
            bool backing=family==Family.Timber &&
                (id==11 && Tile(x-1,y)==3 && Tile(x,y+1)==36 ||
                 id==9 && Tile(x+1,y)==1 && Tile(x,y+1)==32);
            bool hidden=backing || !rear && result.Behind.Contains((x,y));
            int setback=south?frontDepth+(y==height-2?serviceGap:0):0;
            // Recessing the sill exposes the top of the next Back
            // stamp, even where Front paints the entire tile black.
            if(setback>frontDepth && side==IndoorWall.Side.Front)
                result.Thresholds[(x,y+1)]=new(setback-frontDepth);
            int straight=animal && id==8 && Tile(x,y+1)==0 && Tile(x,y-1)==4?-16:
                animal && id==0 && Tile(x,y-1)==8 && Tile(x,y+1)==4?16:0;
            IndoorWall.Board? board=null;
            if(straight==0 && (animal && id is 3 or 5 or 7 or 8 or 10 || stone && id==2131))
                board=new(rear || divider?rise:setback,side==IndoorWall.Side.Front?Math.Min(0,top):top-setback,false);
            result.Caps[(x,y)]=(id,new(rise,rear || divider,hidden,side,
                Strip:board==null?new(l,top,r,Face(x,y),straight,setback):null,Timber:board));
            // The last row of the bend is shared with the floor. Its
            // open triangle must remain visible from above.
            if(rear)
                for(int dy=0;dy<=(family==Family.Timber && Bevel(id)!=0?rows-1:rows);dy++)
                    result.Behind.Add((x,y+dy));
        }

        for(int y=0;y+rows<height;y++)
        for(int x=0;x<width;)
        {
            if(!Face(x,y)){x++;continue;}
            int start=x++;
            while(x<width && x-start<16 && Face(x,y))x++;
            var wall=new IndoorWall.Span(start*16,(y+1)*16,x*16,(y+1+rows)*16);
            for(int u=start;u<x;u++)
            for(int dy=1;dy<=rows;dy++)result.Faces[(u,y+dy)]=wall;
        }
        return result;
    }
}
