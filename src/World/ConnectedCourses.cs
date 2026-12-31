namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    // Work in projected map coordinates, across the entire capture boundary.
    // A front can contain multiple storeys with no intermediate landing.
    // Its two *fields* are constraints. Middle atlas rows are not landings.
    readonly record struct FaceSpan(int X,int Head,int Foot,int High,int Low)
    {
        internal int Drop=>High-Low;
        internal int Spare=>(Foot-Head)*16-Drop;
        internal int Lip=>Head*16+Math.Min(4,Spare/2);
    }

    // A turning rock such as 393 ordinarily continues the diagonal
    // from its neighbour. Under a curtain the three rows instead form
    // a vertical pier. Use the same foot socket as the wet base below.
    void FitCascadeFlanks(TerrainSpriteMap map)
    {
        for(int y=0;y+3<Height;y++)
        for(int x=0;x<Width;x++)
        {
            int i=y*Width+x;
            if(grid[i].Asset?.Key.Id is not (295 or 446 or 468))continue;
            int low=map.Wall(x,y+2);
            if(low<0 && map.Tile(x,y+2,"Buildings","outdoorsTileSheet2")==481)low=481;
            if(!RiverFall.RockStack(map.Wall(x,y),map.Wall(x,y+1),low,map.Tile(x,y,"Front","Waterfalls")) ||
               grid[i+3*Width].Asset?.Key is not {Family:"outdoorsTileSheet2",Id:497 or 498} ||
               grid[i+Width].Asset==null || grid[i+2*Width].Asset==null)continue;
            var foot=grid[i+3*Width];
            float bottom=foot.Cell(8,0).A;
            for(int row=0;row<3;row++)
            {
                int k=i+row*Width;
                // The full-width pier replaces the original turning rock.
                // Retire its side sockets along with its old contact surface.
                grid[k]=grid[k] with {Seat=foot.Seat,Level=foot.Level,Infill=foot.Infill,
                    FittedFace=SpriteTile.CascadePier(row,bottom),Joined=true,West=null,East=null};
            }
        }
    }

    // Fit interrupted returns from the installed neighbours, before the
    // layer masks split the common surface into painted pieces.
    void FitBrokenReturns()
    {
        for(int y=0;y+1<Height;y++)
        for(int x=1;x<Width-1;x++)
        {
            int i=y*Width+x;
            var a=grid[i];
            if(a.Asset?.Key.Family!="outdoorsTileSheet" || a.Transition!=null ||
                stairReturns.ContainsKey(i) || stairSides.Contains(i))continue;
            var low=grid[i+Width];
            // A clipped return can have its toe on Back underneath a
            // second cap. Follow the connected face, not the open field
            // beyond the end of the map.
            int dx=a.Asset.ShelfDirection;
            if(dx!=0 && a.Asset.Row==0 && low.Asset?.Key.Id==(dx>0?441:444) &&
                grid[i-dx] is {Asset:{Front:true,Row:0}} wall && wall.Mount==low.Mount &&
                a.Mount!=wall.Mount)
            {
                grid[i]=a with {Seat=wall.Seat,Level=wall.Level,Infill=wall.Infill,Joined=true};
                continue;
            }
            // A straight middle stone interrupts a diagonal between
            // staggered crests. Both neighbouring rails are known. Sample
            // them as one continuous run instead of restarting at row 3.
            if(a.Asset.Key.Id!=296 || y+3>=Height || low.Asset?.Key.Id!=321 ||
               grid[i+2*Width].Asset?.Key.Id!=517 || grid[i+3*Width].Asset?.Key.Id!=371 ||
               grid[i-1].Asset!=null || grid[i-1].Z!=a.Mount+SpriteTile.Rise ||
               grid[i+1].Asset?.Key.Id!=321)continue;
            var west=new float[65];var east=new float[65];
            bool valid=true;
            for(int row=0;row<=64;row++)
            {
                int k=i+Math.Min(3,row/16)*Width,v=Math.Min(row,63)%16;
                var l=grid[k-1];var r=grid[k+1];
                if(grid[k].Mount!=a.Mount || grid[k].Transition!=null ||
                    stairReturns.ContainsKey(k) || stairSides.Contains(k)){valid=false;break;}
                var left=l.Asset==null?default:l.Cell(15,v);
                var right=r.Asset==null?default:r.Cell(0,v);
                west[row]=l.Mount-a.Mount+(row==64?left.C:left.B);
                east[row]=r.Mount-a.Mount+(row==64?right.D:right.A);
            }
            if(!valid)continue;
            // A neighbour may end in a truncated toe. Preserve the
            // order of the camera rays across that last horizontal seam.
            for(int v=63;v>=0;v--)
            {
                west[v]=Math.Min(west[v],west[v+1]+1);
                east[v]=Math.Min(east[v],east[v+1]+1);
            }
            for(int row=0;row<4;row++)
            {
                int k=i+row*Width;
                grid[k]=grid[k] with {Joined=true,FittedFace=SpriteTile.Bend(west,east,row*16)};
            }
        }
    }

    internal int JoinedColumns {get;private set;}

    void JoinCourses(List<(int X,int Start,int End,int Courses)> stacks)
    {
        var spans=new Dictionary<int,FaceSpan>();
        foreach(var (x,start,end,_) in stacks)
        {
            if(start==0 || end>=Height || end-start<4)continue;
            int head=start;
            while(head<end && At(x,head).Asset?.Side==true)head++;
            if(end-head<4)continue;
            var above=At(x,start-1);
            var below=At(x,end);
            if(below.Asset!=null || above.Asset!=null && above.Asset.Kind!=ReliefKind.EastHigh &&
                above.Asset.Kind!=ReliefKind.WestHigh)continue;
            int low=below.Z;
            int high=above.Asset==null?above.Z:
                (int)MathF.Round(above.Mount+Math.Max(above.Cell(0,15).D,above.Cell(15,15).C));
            var span=new FaceSpan(x,head,end,high,low);
            if(span.Drop<SpriteTile.Rise || span.Spare<0 || span.Spare>64)continue;
            bool valid=true;
            for(int y=head;y<end;y++)
            {
                int i=y*Width+x;
                var p=grid[i];
                if(p.Asset is not {Front:true,Side:false} || p.Transition!=null ||
                    p.FittedFace!=null || stairReturns.ContainsKey(i) || stairSides.Contains(i) ||
                    grades.ContainsKey(i) || approaches.ContainsKey(i) || p.Asset.Key is
                        {Family:"outdoorsTileSheet",Id:>=1633 and <=1710 or >=1906 and <=1958})
                    {valid=false;break;}
            }
            if(valid)spans.Add(head*Width+x,span);
        }
        // Match overlapping courses by both contacts. A second cliff on
        // the opposite side of a terrace must never be averaged into this one.
        FaceSpan? Next(FaceSpan s,int dx)
        {
            int col=s.X+dx;
            if((uint)col>=Width)return null;
            for(int y=s.Head-2;y<=s.Head+2;y++)
                if(spans.TryGetValue(y*Width+col,out var p) && p.High==s.High && p.Low==s.Low &&
                    Math.Abs(p.Foot-s.Foot)<=2 && Math.Abs(p.Lip-s.Lip)<=32)return p;
            return null;
        }

        // Solve one profile at each shared vertical rail. A diagonal is
        // continuous in plan, including across different lengths of infill.
        // For a steep diagonal the face may enter the first few pixels of
        // the adjacent flat field. Never extend through a tread or another wall.
        bool Free(int x,int y)
        {
            int i=y*Width+x;
            return (uint)y<Height && grid[i].Asset==null && !grades.ContainsKey(i) &&
                !approaches.ContainsKey(i) && !stairReturns.ContainsKey(i) &&
                surfaces[i]?.Kind!=ReliefKind.Flight && !flights.Any(f=>x*16>=f.X &&
                    x*16<f.X+f.Width && y*16<=f.Bottom && (y+1)*16>=f.Top);
        }
        var rails=new List<(FaceSpan Span,int Left,int Right)>();
        foreach(var s in spans.Values)
        {
            var west=Next(s,-1);
            var east=Next(s,1);
            // Preserve complete authored single courses. Where a
            // decorative overlay replaces the toe, the underlying run
            // still goes all the way down to the lower field.
            var tile=At(s.X,s.Foot-1).Asset!;
            bool infill=tile.Key is {Family:"outdoorsTileSheet2",Id:96 or 98} && At(s.X,s.Foot-2).Asset?.Row==1;
            bool restart=At(s.X,s.Head).Asset?.Key is {Family:"outdoorsTileSheet",Id:470}
                && At(s.X,s.Head+1).Asset?.Row==0;
            // Some diagonal returns omit a middle stone. The remaining
            // courses repeat row 2 (e.g. 468,518,346,371). Normalize the
            // whole face between its landings instead of letting it climb
            // back up on the second copy of the middle row.
            bool skipped=s.Foot-s.Head==4 && At(s.X,s.Head).Asset?.Row==0 &&
                At(s.X,s.Head+1).Asset?.Row==2 && At(s.X,s.Head+2).Asset?.Row==2 && tile.Toe;
            if(!skipped && !infill && !restart && (s.Drop==SpriteTile.Rise || west==null && east==null))continue;
            int Rail(FaceSpan? neighbour)
            {
                if(neighbour is not { } p)return s.Lip;
                int top=Math.Max(s.Head-(Free(s.X,s.Head-1)?1:0),p.Head-(Free(p.X,p.Head-1)?1:0))*16;
                int bottom=Math.Min(s.Foot+(Free(s.X,s.Foot)?1:0),p.Foot+(Free(p.X,p.Foot)?1:0))*16;
                return top+s.Drop<=bottom?Math.Clamp((s.Lip+p.Lip)/2,top,bottom-s.Drop):s.Lip;
            }
            rails.Add((s,Rail(west),Rail(east)));
        }
        var joined=new Dictionary<int,FaceSpan>();
        var pieces=new Dictionary<(int Left,int Right,int Drop),SpriteTile.Piece>();
        foreach(var (s,left,right) in rails)
        {
            int first=Math.Min(s.Head,Math.Min(left,right)/16);
            int last=Math.Max(s.Foot,(Math.Max(left,right)+s.Drop+15)/16);
            for(int y=first;y<last;y++)
            {
                int i=y*Width+s.X;
                int a=left-y*16,b=right-y*16;
                if(y<s.Head || y>=s.Foot)
                {
                    approaches[i]=SpriteTile.RailCells(a,b,s.Drop,s.High);
                    continue;
                }
                if(!pieces.TryGetValue((a,b,s.Drop),out var mesh))
                    pieces[(a,b,s.Drop)]=mesh=SpriteTile.RailPiece(a,b,s.Drop);
                joined.Add(i,s);
                grid[i]=grid[i] with {Level=s.Low/SpriteTile.Rise,Seat=s.Low%SpriteTile.Rise,
                    Infill=0,Joined=true,FittedFace=mesh,West=null,East=null};
            }
            JoinedColumns++;
        }

        // At a junction a double-height span can abut two shorter
        // walls with a landing between them. The shorter profiles set
        // the edge. Blend the free end into that rail across the tile.
        // Stage the changes so traversal order cannot change a corner.
        var ends=new Dictionary<int,SpriteTile.Piece>();
        foreach(var (s,_,_) in rails)
        {
            int start=s.Head*16,end=s.Foot*16;
            float[]? Edge(int dx)
            {
                int x=s.X+dx;
                if((uint)x>=Width)return null;
                int u=dx<0?0:15;
                var edge=new float[end-start+1];
                bool Fixed(int k)=>grid[k].Asset is {Front:true,Side:false} && grid[k].Transition==null &&
                    (!joined.TryGetValue(k,out var member) || member.Drop<s.Drop);
                float Sample(int y,bool last)
                {
                    int j=y/16*Width+s.X,k=j+dx;
                    var a=grid[j];var b=grid[k];
                    var c=a.Cell(u,y%16);
                    float z=a.Mount+(dx<0?(last?c.D:c.A):(last?c.C:c.B));
                    if(!Fixed(k))return z;
                    var other=b.Cell(15-u,y%16);
                    return b.Mount+(dx<0?(last?other.C:other.B):(last?other.D:other.A));
                }
                bool adjust=false;
                for(int y=start;y<end;y+=16)
                {
                    int j=y/16*Width+s.X;
                    if(Fixed(j+dx) &&
                        (dx<0?HorizontalGap(grid[j-1],grid[j]):HorizontalGap(grid[j],grid[j+1]))>.01f)
                        adjust=true;
                }
                if(!adjust)return null;
                for(int y=start;y<=end;y++)
                {
                    float z=y==start?Sample(y,false):y==end?Sample(y-1,true):
                        (Sample(y,false)+Sample(y-1,true))*.5f;
                    edge[y-start]=Math.Clamp(z,s.Low,s.High);
                }
                // Hold both horizontal boundaries. A middle row cannot
                // rise or fall more than one unit per projected row.
                var top=At(s.X,s.Head);var foot=At(s.X,s.Foot-1);
                edge[0]=top.Mount+(dx<0?top.Cell(u,0).A:top.Cell(u,0).B);
                edge[^1]=foot.Mount+(dx<0?foot.Cell(u,15).D:foot.Cell(u,15).C);
                for(int j=1;j<edge.Length-1;j++)
                    edge[j]=Math.Clamp(edge[j],edge[j-1]-1,edge[j-1]);
                for(int j=edge.Length-2;j>=0;j--)
                    edge[j]=Math.Clamp(edge[j],edge[j+1],edge[j+1]+1);
                return edge;
            }
            var left=Edge(-1);
            var right=Edge(1);
            if(left==null && right==null)continue;
            for(int y=s.Head;y<s.Foot;y++)
            {
                int i=y*Width+s.X;
                ends[i]=SpriteTile.JoinRails(grid[i],left,right,y*16-start);
            }
        }
        foreach(var (i,piece) in ends)grid[i]=grid[i] with {FittedFace=piece};
        JoinEnds(stacks);
    }

    void JoinEnds(List<(int X,int Start,int End,int Courses)> stacks)
    {
        // The exposed end of a wall turns onto a grassy side. The
        // last vertex row of that side fixes the section all the way
        // down the five end sprites. Keep stair cutouts independent.
        foreach(var (x,start,end,_) in stacks)
        {
            int y=end-5;
            if(y<start || y<=0 || At(x,y).Asset?.Key is not {Family:"outdoorsTileSheet",Id:441 or 444} cap)continue;
            bool west=cap.Id==441;
            var above=At(x,y-1);
            if(above.Asset==null || above.Transition!=null ||
                !(west?above.Asset.Kind==ReliefKind.EastHigh || above.Asset.ShelfDirection==1:
                       above.Asset.Kind==ReliefKind.WestHigh || above.Asset.ShelfDirection==-1))continue;
            int low=At(x,y).Z;
            bool usable=true;
            for(int r=0;r<5;r++)
            {
                int k=(y+r)*Width+x;
                var p=grid[k];
                if(p.Asset?.Key!=new SpriteKey(cap.Family,cap.Id+r*25) ||
                    p.Mount!=low || p.FittedFace!=null || p.Transition!=null ||
                    p.East!=null || p.West!=null || stairReturns.ContainsKey(k) || stairSides.Contains(k) ||
                    AdjacentFlight(x,y+r)!=null || grades.ContainsKey(k)){usable=false;break;}
            }
            if(!usable)continue;
            var weights=new float[17];
            for(int u=0;u<=16;u++)
            {
                var cell=above.Cell(Math.Min(u,15),15);
                weights[u]=((u==16?cell.C:cell.D)+above.Mount-low)/SpriteTile.Rise;
            }
            if(weights[west?0:16]!=0 || weights[west?16:0]!=1 || weights.Any(z=>z<0 || z>1))continue;
            for(int r=0;r<5;r++)
            {
                int k=(y+r)*Width+x;
                var p=grid[k];
                grid[k]=p with {FittedFace=p.Asset!.EndSection(weights),Joined=true};
            }
        }

        // A narrow end embedded between two fronts is not exposed. Its
        // return must not drop to the floor and immediately come back up.
        // Fit it to the installed long wall and both neighbouring rows.
        for(int i=Width+1;i<grid.Length-Width-1;i++)
        {
            var p=grid[i];
            if(p.Asset is not {NarrowEnd:true,Row:0} || p.FittedFace!=null || p.Transition!=null ||
                p.West!=null || p.East!=null || stairSides.Contains(i) || stairReturns.ContainsKey(i) ||
                i%Width==0 || i%Width==Width-1 || grid[i-Width].Asset?.Toe!=true ||
                grid[i+Width].Asset is not {Front:true,NarrowEnd:false})continue;
            bool east=p.Asset.Key.Id==469;
            int dx=east?1:-1;
            var wall=grid[i+dx];
            if(!wall.Joined || grid[i-dx].Asset?.Front!=true || wall.Mount!=p.Mount)continue;
            var patch=SpriteTile.Between(grid[i-Width],grid[i+Width],wall,east,p.Mount);
            grid[i]=p with {Joined=true,FittedFace=patch};
        }
    }
}

internal sealed partial class SpriteTile
{
    // Inverse projection is (x,row+z,z). A slope of -1 gives exactly
    // vertical rock. Binary fractions keep adjacent vertices identical.
    internal static Terrain.BankCell[] RailCells(int left,int right,int drop,int top)
    {
        float Z(int u,int v)=>top-Math.Clamp(v-left-(right-left)*u/16f,0,drop);
        var cells=new Terrain.BankCell[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)cells[v*16+u]=new(Z(u,v),Z(u+1,v),Z(u+1,v+1),Z(u,v+1));
        return cells;
    }

    internal static Piece JoinRails(SpriteLandscape.Placement p,float[]? west,float[]? east,int row)
    {
        float H(int u,int v)
        {
            int j=Math.Min(15,v);
            var m=p.Cell(8,j);
            float mid=v==16?m.D:m.A;
            if(u<8 && west!=null)return mid+(west[row+v]-p.Mount-mid)*(8-u)/8;
            if(u>8 && east!=null)return mid+(east[row+v]-p.Mount-mid)*(u-8)/8;
            var c=p.Cell(Math.Min(u,15),j);
            return u==16?(v==16?c.C:c.B):(v==16?c.D:c.A);
        }
        return SurfacePiece(H);
    }

    internal static Piece Bend(float[] west,float[] east,int offset)
    {
        float H(int u,int v)
        {
            int row=v+offset;
            float t=u/16f;
            // Carry the upper grass down to the diagonal in the atlas.
            // The turns terminate in the exact edge samples on both sides.
            float lip=Math.Clamp(16-u,0,10);
            float core=Math.Clamp(Rise+lip-row,0,Rise);
            float rail=west[row]+(east[row]-west[row])*t;
            return rail+(core-rail)*Math.Clamp(Math.Min(u,16-u)/5f,0,1);
        }
        return SurfacePiece(H);
    }

    internal static Piece CascadePier(int row,float foot)=>
        SurfacePiece((_,v)=>Math.Min(Rise,foot+48-row*16-v));

    static Piece SurfacePiece(Func<int,int,float> H)
    {
        var cells=new Terrain.BankCell[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)cells[v*16+u]=new(H(u,v),H(u+1,v),H(u+1,v+1),H(u,v+1));
        return Bake(cells,0,16,0,16,retain:true);
    }

    internal Piece EndSection(float[] weights)
    {
        float H(int u,int v)
        {
            // Turn from the grass rail onto the exposed side of the rock.
            // Preserve the first row where the straight side enters the cap.
            float inset=Key.Id is 444 or 469 or 494 or 519 or 544?16-u:u;
            // The 16-row cap has room for at most 16 units of drop
            // along a ray. Keep the remaining fall transverse to the wall.
            float cut=Math.Max(weights[u]-.24f,Math.Clamp((inset-3)/8f,0,1));
            float edge=weights[u];
            float amount=Row<0?v/16f:1;
            return Z(u,v,true)*(edge+(Math.Min(edge,cut)-edge)*amount);
        }
        return SurfacePiece(H);
    }

    internal static Piece Between(SpriteLandscape.Placement top,SpriteLandscape.Placement bottom,
        SpriteLandscape.Placement wall,bool east,float mount)
    {
        float H(int u,int v)
        {
            var a=top.Cell(Math.Min(15,u),15);
            var b=bottom.Cell(Math.Min(15,u),0);
            float start=top.Mount+(u==16?a.C:a.D);
            float end=bottom.Mount+(u==16?b.B:b.A);
            var side=wall.Cell(east?0:15,Math.Min(15,v));
            float edge=wall.Mount+(east?(v==16?side.D:side.A):(v==16?side.C:side.B));
            float z=start+(end-start)*v/16;
            float t=Math.Clamp((east?u-8:8-u)/8f,0,1);
            return z+(edge-z)*t-mount;
        }
        return SurfacePiece(H);
    }

    internal static Piece RailPiece(int left,int right,int drop)=>
        Bake(RailCells(left,right,drop,drop),0,16,0,16,retain:true);
}
