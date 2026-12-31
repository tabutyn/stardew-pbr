namespace StardewPBR;

internal enum GroundAccent : byte { None, Flower, Pebble, Bush, Driftwood, Snow }

// The outdoor sheet encodes one tree across several map tiles. Recover the
// origin from the cell in the sheet, even for a tree clipped by the map.
internal readonly record struct MapTree(int X,int Y,int Width,int Rows,int Column,int Row)
{
    public static MapTree? FromTile(int tile,int x,int y)
    {
        int c=tile%25,r=tile/25;
        if(tile<0 || tile is 16 or 21)return null;
        if(tile is 232 or 257 or 307)return new(x,y,1,1,c,r);
        if((r<4 && c<6) || (r is 4 or 5 && c is 1 or 4))
            return new(x-c%3,y-r,3,6,c-c%3,0);
        if(r<4 && c is >=10 and <=12 || r is 4 or 5 && c==11)
            return new(x-c+10,y-r,3,6,10,0);
        if(r<=2 && c is >=13 and <=15)return new(x-c+13,y-r,3,3,13,0);
        if(r is 3 or 4 && c is 13 or 14)return new(x-c+13,y-r+3,2,2,13,3);
        if(r<4 && c is >=16 and <=21 || r is >=4 and <=6 && c is 18 or 19)
            return new(x-c+16,y-r,6,7,16,0);
        // The leafy crown spans four cells. Its two central columns
        // continue another three rows, often beyond the map boundary.
        if(r<4 && c is >=6 and <=9 || r is >=4 and <=6 && c is 7 or 8)
            return new(x-c+6,y-r,4,7,6,0);
        return null;
    }

    // The island farm uses the seasonal 32-column sheet. Its flowering
    // trees span three render layers, including the two bottom trunk cells.
    internal static MapTree? Island(int tile,int x,int y,bool southeast)
    {
        int u=tile%32,v=tile/32;
        if(!southeast && u is >=20 and <=25 && (v is >=24 and <=28 ||
            v is 29 or 30 && u is 22 or 23))return new(x-u+20,y-v+24,6,7,20,24);
        if(u is 17 or 18 && v is 11 or 12)return new(x-u+17,y-v+11,2,2,17,11);
        if(u is >=6 and <=10 && v==25)return new(x-u+6,y,5,1,6,25);
        if(u is >=6 and <=10 && v is 27 or 28)return new(x-u+6,y-v+27,5,2,6,27);
        if(!southeast)return null;
        if(tile is 1478 or 1479)return new(x-u+6,y,2,1,6,46);
        if(u is >=17 and <=24 && v is >=13 and <=17)
        {
            int start=u<21?17:21;
            return new(x-u+start,y-v+13,4,5,start,13);
        }
        if(u is 20 or 21 && v is >=5 and <=7)return new(x-u+20,y-v+5,2,5,20,5);
        if(u is 19 or 20 && v is >=8 and <=10)return new(x-u+19,y-v+6,2,5,20,5);
        return IslandCavern.Shrub(tile,x,y);
    }

    public Cutout Make(int height,int lift,byte[]? alpha,int textureWidth,Func<int,uint>? ink=null)
    {
        int bottom=(Y+Rows)*16;
        var sheet=new Cutout(X*16+Width*8,bottom,Width*16,Rows*16,lift)
        {
            RootFrame=textureWidth==400 && alpha!=null && (Width,Rows) is (6,7) or (4,7)
        };
        // A tree growing over the north map edge can have only its
        // trunk on the map. Keep the complete root frame even when no
        // part of the original canopy could have been captured.
        if(sheet.RootFrame && alpha!=null)
        {
            int firstRoot=(Width/2-1)*16;
            for(int y=Rows*16-32;y<Rows*16;y++)
            for(int x=firstRoot;x<firstRoot+32;x++)
            {
                int at=(Row*16+y)*textureWidth+Column*16+x;
                if((uint)at>=alpha.Length || alpha[at]<128)continue;
                if(ink!=null)sheet.Paint(X*16+x,Y*16+y,ink(at));
                else sheet.Paint(X*16+x,Y*16+y);
            }
        }
        if(textureWidth==400 && Width==1 && Rows==1 && Column==7)
            sheet.Accent=Row==9?GroundAccent.Pebble:GroundAccent.Flower;
        if(textureWidth==400 && Column==13 && Rows is 2 or 3)sheet.Accent=GroundAccent.Bush;
        if(textureWidth==512 && Column==6 && Row is 25 or 27 or 46)sheet.Accent=GroundAccent.Driftwood;
        if(textureWidth==400 && Width==3 && Rows==6 && Row==0)
            sheet.WildTree=new(Column switch {0=>WildTreeForm.Oak,3=>WildTreeForm.Maple,
                10=>WildTreeForm.Pine,_=>WildTreeForm.Ordinary});
        if(Column>=17 && textureWidth==512)return sheet;
        // Continue a clipped trunk down to its roots using only the alpha
        // of this tree's own tiles. Do not extend adjacent crowns over gaps.
        if(bottom<=height || alpha==null || Rows<6)return sheet;
        int first=Width==6?2:1,last=Width==6?4:Width==4?3:2;
        for(int y=Math.Max(height,(Y+4)*16);y<bottom;y++)
        for(int x=first*16;x<last*16;x++)
        {
            int index=(y-Y*16+Row*16)*textureWidth+Column*16+x;
            if((uint)index>=alpha.Length || alpha[index]<128)continue;
            if(ink!=null)sheet.Paint(X*16+x,y,ink(index));
            else sheet.Paint(X*16+x,y);
        }
        return sheet;
    }
}

internal sealed partial class MapGeometry
{
    public const int Lift=32;
    public static bool Transient(string name)=>name is "tilesheets/weapons" or "tilesheets/tools"
        or "loosesprites/animations" or "tilesheets/animations" or "loosesprites/tools"
        or "loosesprites/rain" or "loosesprites/snow" or "loosesprites/weather";
    // These tiles already shade the image underneath. Giving them an
    // owner turns their soft edge into a wall that casts a second shadow.
    public static bool PaintOnly(string name)=>name.StartsWith("loosesprites/lighting/",StringComparison.Ordinal) ||
        name is "maps/spring_shadows" or "maps/summer_shadows" or "maps/fall_shadows" or
        "maps/winter_shadows" or "loosesprites/cloudy_ocean_bg" or "loosesprites/lightrays" or "loosesprites/swimshadow";
    public static bool ScreenFill(float du,float dv,float width,float height)=>
        MathF.Abs(du)<=1.01f && MathF.Abs(dv)<=1.01f && width>=16 && height>=16;
    readonly int w,h;
    MapSurfaceEdits? corrections;
    MapWindow window;
    internal void SetCorrections(MapSurfaceEdits? edits,MapWindow area)
    {
        corrections=edits;
        window=area;
    }

    bool LowGround(int x,int y)=>corrections?.LowGround.Any(r=>r.Contains(x+window.X,y+window.Y))==true;

    int ShelfHeight(int x,int y,int native)
    {
        if(corrections==null)return native;
        foreach(var shelf in corrections.Shelves)
            if(shelf.Source.Contains(x+window.X,y+window.Y))return shelf.Height;
        return native;
    }

    Sprite FitCourse(Sprite sprite)
    {
        if(corrections==null || sprite.CliffLintel)return sprite;
        foreach(var course in corrections.Cliffs)
            if(course.Source.Contains(sprite.X+window.X,sprite.Y+window.Y))
                return sprite with {Level=course.Foundation,CliffRise=course.Crest-course.Foundation,PlumbCourse=true};
        return sprite;
    }
    readonly int[] rim,west,east,upperWest,upperEast;
    readonly Dictionary<(bool Right,int Row,int Tile),int> edges=new();
    readonly HashSet<(int Column,int Row)> lips=new();
    bool edgesReady;
    readonly List<(int Left,int Right,int Start,int End)> shelves=new();
    int northLeft,northRight,northTop,northRise;
    bool NorthShelf(int x,int y)=>northRise>0 && x>=northLeft && x<northRight && y<=northTop;
    readonly List<(int X,int Top,int End,int Id)> segments=new();
    readonly Dictionary<(int,int),int> cliffs=new();
    readonly Dictionary<(int,int),int> trim=new();
    readonly List<(int Left,int Right,int Top,int Foot)> drops=new();
    readonly Dictionary<(int,int),int> corners=new();
    readonly List<Proxy> diagonals=new();
    readonly HashSet<int> westJoints=new();
    readonly Dictionary<int,int[]> westRims=new();
    internal MapGeometry(int width,int height)
    {
        w=width;h=height;
        rim=new int[w];Array.Fill(rim,h);
        west=new int[h];east=new int[h];
        upperWest=new int[h];upperEast=new int[h];
    }

    readonly Dictionary<(int,int),int> fenceTiles=new(),returnTiles=new(),returns=new();
    readonly List<Proxy> slopes=new();
    public static bool TreeTexture(string name)=>
        name.StartsWith("terrainfeatures/tree",StringComparison.OrdinalIgnoreCase) ||
        name.Equals("terrainfeatures/mushroom_tree",StringComparison.OrdinalIgnoreCase) ||
        name.Equals("terrainfeatures/mystic_tree",StringComparison.OrdinalIgnoreCase);
    public static Cutout TreeAt(int x,int y)=>new(x*16+8,(y+1)*16);

    // Some end posts turn away from the art camera. The narrow strip
    // between two horizontal runs represents two rails seen end-on.
    public (int Start,int End)? FenceReturn(int tile,int x,int y)
    {
        if(tile is not (361 or 386 or 411 or 436))return null;
        int a=y,b=y;
        while(returnTiles.GetValueOrDefault((x,a-1)) is 361 or 386 or 411)a--;
        if(returnTiles.GetValueOrDefault((x,a))!=361)return null;
        while(returnTiles.GetValueOrDefault((x,b+1)) is 386 or 411 or 436)b++;
        if(b-a<2)return null;
        // The far rail can disappear behind the top of a crossing panel.
        if(fenceTiles.GetValueOrDefault((x,b+1)) is >=383 and <=385)b++;
        return (a,b);
    }

    public int? FenceFoot(int tile,int x,int y)
    {
        if(tile==409)tile=359; // damaged top rail
        if(tile==384 && fenceTiles.GetValueOrDefault((x,y-1))==409)return y;
        if(tile is >=358 and <=361 && fenceTiles.GetValueOrDefault((x,y+1))==tile+25)return y+1;
        if(tile is >=383 and <=386 && fenceTiles.GetValueOrDefault((x,y-1))==tile-25)return y;
        return null;
    }

    internal int PostFrame(int x,int row)=>CrossRail(x,row)?fenceTiles[(x,row)]:returnTiles.GetValueOrDefault((x,row));

    bool CrossRail(int x,int y)=>fenceTiles.GetValueOrDefault((x,y)) is >=358 and <=360 or 409;
    bool SideRail(int x,int y)=>returnTiles.GetValueOrDefault((x,y)) is 361 or 386 or 411;
    bool FarmPost(int x,int y)=>CrossRail(x,y) || SideRail(x,y);

    // The 436 tile is just the foot of the side rail. At a turn its paint
    // overlaps the first post of the cross rail and belongs to that post.
    internal (int Row,Links Links)? FarmFence(int tile,int x,int y)
    {
        int row=tile switch
        {
            >=358 and <=360 or 409 when CrossRail(x,y)=>y,
            >=383 and <=385 or 434 when CrossRail(x,y-1)=>y-1,
            361 or 386 or 411 when SideRail(x,y)=>y,
            436 when CrossRail(x,y) && SideRail(x,y-1)=>y,
            436 when SideRail(x,y-1)=>y-1,
            _=>int.MinValue
        };
        if(row==int.MinValue)return null;
        // A lone painted fragment can be scenery on a different map.
        if(SideRail(x,row) && !FarmPost(x,row-1) && !FarmPost(x,row+1) &&
            returnTiles.GetValueOrDefault((x,row+1))!=436 && !CrossRail(x-1,row) && !CrossRail(x+1,row))return null;
        bool across=CrossRail(x,row),side=SideRail(x,row);
        Links links=Links.None;
        if(FarmPost(x-1,row) && (across || CrossRail(x-1,row)))links|=Links.West;
        if(FarmPost(x+1,row) && (across || CrossRail(x+1,row)))links|=Links.East;
        // At a downhill turn the cross rail sits above the first
        // upright frame. The reverse turn uses the 436 foot instead.
        bool Starts(int r)=>returnTiles.GetValueOrDefault((x,r))==361;
        if(SideRail(x,row-1) && (side || returnTiles.GetValueOrDefault((x,row))==436) ||
            Starts(row) && CrossRail(x,row-1))links|=Links.North;
        if(across && Starts(row+1) || side && (SideRail(x,row+1) ||
            CrossRail(x,row+1) && returnTiles.GetValueOrDefault((x,row+1))==436))links|=Links.South;
        return (row,links);
    }

    public static bool IsCliff(int tile)=>tile is >=466 and <=469 or >=491 and <=494
        or >=516 and <=519 or >=541 and <=544 or >=446 and <=448
        or >=1906 and <=1908 or >=1931 and <=1933 or >=1956 and <=1958
        or >=1633 and <=1635 or >=1658 and <=1660 or >=1683 and <=1685 or >=1708 and <=1710;

    public void RegisterFence(int tile,int x,int y)
    {
        if(RailBluff.FenceTile(tile))fenceTiles[(x,y)]=tile;
        if(tile is 361 or 386 or 411 or 436)returnTiles[(x,y)]=tile;
    }

    public void Register(int tile,int x,int y)
    {
        RegisterFence(tile,x,y);
        if(tile is 470 or 495 or 496 or >=520 and <=522 or >=545 and <=548)returns[(x,y)]=tile;
        if(IsCliff(tile))cliffs[(x,y)]=tile;
        if(tile is 290 or 291 or 295 or 316 or 341 or >=412 and <=415 or 439 or 436)
            trim[(x,y)]=tile;
        if(SideTile(tile))lips.Add((x,y));
        if(tile is 294 or 319 or 344 or 369 or 296 or 321 or 346 or 371 or 396 or 438 or 394 or 419 or 444)
            corners[(x,y)]=tile;
    }

    // The outdoor atlas repeats a four-tile rock column one cell higher
    // for each step east. Match the whole stack: individual pieces are also
    // used as trim on ordinary cliffs. Work independently of draw order.
    public void TraceCorners()
    {
        bool Stack(Dictionary<(int,int),int> tiles,int x,int y,int top)=>
            tiles.GetValueOrDefault((x,y))==top && tiles.GetValueOrDefault((x,y+1))==top+25 &&
            tiles.GetValueOrDefault((x,y+2))==top+50 && tiles.GetValueOrDefault((x,y+3))==top+75;
        bool Slant(int x,int y)=>corners.GetValueOrDefault((x,y))==296 &&
            corners.GetValueOrDefault((x,y+1))==321 && corners.GetValueOrDefault((x,y+2))==346 &&
            corners.GetValueOrDefault((x,y+3)) is 371 or 396;

        // The end of a diagonal sometimes replaces the third tile of
        // the adjoining vertical stack with a shared corner.
        foreach(var ((x,y),tile) in corners)
            if(tile==346 && cliffs.GetValueOrDefault((x,y-2))==446 &&
                cliffs.GetValueOrDefault((x,y-1))==492 && cliffs.GetValueOrDefault((x,y+1))==544)
                cliffs[(x,y)]=tile;

        // A high shelf can turn into a separate, complete front wall.
        // Its two end columns and grass corners are different from the
        // repeated centre stones. Match all four courses before joining.
        foreach(var ((x,y),tile) in corners)
        {
            if(tile!=294 || y<4 || !Stack(corners,x,y,294) ||
                trim.GetValueOrDefault((x+1,y))!=295)continue;
            int right=x+1;
            while(right*16<w && (trim.GetValueOrDefault((right,y)) is 295 or 290 ||
                cliffs.GetValueOrDefault((right,y)) is 467 or 468) &&
                cliffs.GetValueOrDefault((right,y+1)) is 492 or 493 &&
                cliffs.GetValueOrDefault((right,y+2)) is 517 or 518 &&
                cliffs.GetValueOrDefault((right,y+3)) is 542 or 543)right++;
            if(right<=x+2 || trim.GetValueOrDefault((right,y))!=291 ||
                trim.GetValueOrDefault((right,y+1))!=316 || trim.GetValueOrDefault((right,y+2))!=316 ||
                trim.GetValueOrDefault((right,y+3))!=341)continue;
            int crest=y-1;
            while(crest>=0 && !Enumerable.Range(x+1,right-x).Any(col=>
                trim.GetValueOrDefault((col,crest)) is 413 or 414))crest--;
            if(crest<0 || trim.GetValueOrDefault((x,crest))!=439)continue;
            int left=x*16,end=Math.Min(w,(right+1)*16),top=y*16;
            if(left<0 || top>=h)continue;
            drops.Add((left,end,top,Math.Min(h,top+64)));
            // Carry the ground behind a fence return or a tree. Include
            // the inside corner even if no grass pixel was drawn there.
            shelves.Add((left,end,crest*16+4,top));
            for(int col=x;col<=right;col++)
            for(int k=0;k<4;k++)
                cliffs[(col,y+k)]=col==x?294+25*k:trim.GetValueOrDefault((col,y+k),cliffs.GetValueOrDefault((col,y+k)));
        }

        // A triangular atlas run loses one row of exposed rock per
        // column. Carry its sloping crest back to the edge of the shelf.
        foreach(var ((x,y),tile) in returns)
        {
            if(tile!=470 || y<0 || y>5 || !cliffs.ContainsKey((x-1,y)))continue;
            bool full=true;
            for(int row=0;row<4;row++)
            for(int col=0;col<=row;col++)
                full &= returns.GetValueOrDefault((x+col,y+row))==470+25*row+col;
            if(full)slopes.Add(Proxy.Fit(new(Kind.DescendingRidge,x*16,0,64,(y+4)*16)));
        }

        // Trace the land behind a full rock stack up to the previous
        // lip or the edge of the map. A cave lintel is continuous with its
        // neighbours even though two cells below it are open.
        foreach(var (x,y) in cliffs.Keys.OrderBy(p=>p.Item2).ThenBy(p=>p.Item1))
        {
            if(y<=0 || cliffs.ContainsKey((x,y-1)))continue;
            int end=y;
            while(cliffs.ContainsKey((x,end)))end++;
            if(end-y<4 && cliffs[(x,y)]!=1634)continue;
            int start=y;
            // A 444 side corner joins the right end of a 469 cliff.
            // Its side tiles are part of the upper shelf, even when this
            // bend lies well inside the farm rather than at the map edge.
            bool sideJoin=cliffs[(x,y)]==469 && corners.GetValueOrDefault((x,y-1))==444 &&
                SideTile(corners.GetValueOrDefault((x,y-2)));
            while(start>0 && !cliffs.ContainsKey((x,start-1)) &&
                (!corners.ContainsKey((x,start-1)) ||
                 sideJoin && corners.GetValueOrDefault((x,start-1)) is 394 or 419 or 444))start--;
            // A disconnected upper stack cannot raise a valley or a path
            // between terraces. Only continue a shelf open to the map edge.
            if(start!=0 || y>Math.Max(4,end-y+1))continue;
            if(shelves.Count>0 && shelves[^1].Right==16*x && shelves[^1].End==16*y)
                shelves[^1]=shelves[^1] with {Right=(x+1)*16};
            else shelves.Add((x*16,(x+1)*16,0,y*16));
        }
        foreach(var (x,y) in corners.Keys)
        {
            // A grass rim ending in a rounded corner directly above a
            // western side wall. Its opaque pixels start within the tile.
            if(corners[(x,y)]==438 && x>=0 && x*16<w/5 && y>=0 && (y+1)*16<h &&
                corners.GetValueOrDefault((x,y+1)) is 394 or 419 or 444 &&
                corners.GetValueOrDefault((x+1,y))!=294)
            {
                var tops=new int[Math.Min(w,(x+1)*16)];
                Array.Fill(tops,(y+1)*16);
                westRims[y]=tops;
            }
            if(!Slant(x,y) || Slant(x-1,y+1))continue;
            int last=x,top=y;
            while(Slant(last+1,top-1)){last++;top--;}
            int left=x*16,right=(last+1)*16;
            if(Stack(corners,x-1,y+1,294) && left<=w/5)
            {
                // The western toe starts two pixels inside the side strip.
                left-=2;
                // A long, slightly wider side strip must not move this
                // seam when grass widths get averaged for shadow tracing.
                westJoints.Add(top*16);
                westJoints.Add((y+5)*16);
                for(int row=Math.Max(0,top*16);row<Math.Min(h,(y+5)*16);row++)
                    west[row]=Math.Max(west[row],left);
            }
            int front=(y+4)*16+(x*16-left);
            // 396 flattens the last half tile into the adjoining end cap.
            int run=right-left-(corners[(last,top+3)]==396?8:0);
            if(Stack(cliffs,last+1,top,469))
            {
                for(int row=0;row<4;row++)cliffs.Remove((last+1,top+row));
                right+=16;
            }
            if(top>0 && shelves.Any(s=>s.Left==right && s.End==top*16))
                shelves.Add((left,right,0,top*16));
            diagonals.Add(Proxy.Fit(new(Kind.DiagonalRidge,left,top*16,right-left,front-top*16,Depth:run)));
        }
    }
    public void Rim(int x,int y)
    {
        if(westRims.TryGetValue(y/16,out var tops) && (uint)x<tops.Length)
        {
            tops[x]=Math.Min(tops[x],y);
            return;
        }
        if((uint)x<w && y>=h-112)rim[x]=Math.Min(rim[x],y);
    }
    // Side-facing lips have no front wall in the game's projection. Recover
    // the footprint from the opaque edge of the grass, including under trees.
    public static bool SideTile(int tile)=>tile is 394 or 419 or 444 or 391 or 416;
    public void Side(int tile,int x,int y)
    {
        bool right=tile is 391 or 416;
        if((uint)x>=w || (uint)y>=h || !SideTile(tile) || (right?w-1-x:x)>=w/5)return;
        var key=(right,y,x/16);
        int span=right?w-x:x+1;
        var outer=right?east:west;
        // Deduplicate repeated map layers and screenshot chunks, but keep
        // separate tile columns even when their artwork touches.
        if(edges.TryGetValue(key,out int previous) && span<=previous)return;
        edges[key]=span;
        outer[y]=Math.Max(span,outer[y]);
        edgesReady=false;
    }

    // Resolve after all layers have drawn. The first opaque pixel of a
    // neighbouring tile can touch the preceding edge. Only its final
    // contour tells us if these are two different cliffs.
    void ResolveEdges()
    {
        if(edgesReady)return;
        edgesReady=true;
        Array.Clear(upperWest);Array.Clear(upperEast);
        foreach(var ((right,y,tile),span) in edges)
        {
            var outer=right?east:west;
            var inner=right?upperEast:upperWest;
            if(outer[y]-span>=8 && (lips.Count==0 || lips.Contains((tile,y/16))))
                inner[y]=Math.Max(inner[y],span);
        }
    }
    // The crown may be drawn before the cliff. Resolve its height from the
    // complete set of rim samples, leaving the projected foot unchanged.
    public void Seat(Cutout tree,RimApproaches? approaches=null)
    {
        int y=tree.Y-1,x=tree.X;
        tree.TerrainRoot=true;
        tree.Lift=(uint)x<w && (uint)y<h && approaches?.Landings.Contains(y*w+x)==true?0:Base(x,tree.Y);
    }
    public int Base(int x,int y)
    {
        ResolveEdges();
        x=Math.Clamp(x,0,w-1);
        int row=Math.Clamp(y-1,0,h-1);
        if(LowGround(x,row))return 0;
        int authoredShelf=ShelfHeight(x,row,0);
        if(authoredShelf>0)return authoredShelf;
        foreach(var drop in drops)
            if(x>=drop.Left && x<drop.Right && row>=drop.Top && row<drop.Foot)return 0;
        if(x<upperWest[row] || w-x<=upperEast[row])return 2*Lift;
        foreach(var slope in slopes)
            if(x>=slope.Art.X && x<slope.Art.X+slope.Width && row<slope.Front)
                return (int)MathF.Round(slope.Intersect(x+.5f,row+.5f).Z);
        foreach(var shelf in shelves)
            if(x>=shelf.Left && x<shelf.Right && row>=shelf.Start && row<shelf.End)
                return NorthShelf(x,shelf.End)?northRise:Lift;
        if(rim[x]<=row || x<west[row] || w-x<=east[row])return Lift;
        if(westRims.TryGetValue(row/16,out var tops) && x<tops.Length && row>=tops[x])return Lift;
        foreach(var p in diagonals)
            if(x>=p.Art.X && x<p.Art.X+p.Width && row>=p.Art.Y && p.Intersect(x+.5f,row+.5f).Z==Lift)
                return Lift;
        return 0;
    }

    // This native front course ends at an inward turn of the grass shelf.
    // Measure a shared shelf height from the visible wall columns. The
    // individual faces still keep their painted top and toe at each column.
    void FitNorthShelf(SpriteProfiles? profiles)
    {
        if(profiles==null)return;
        foreach(var ((col,row),tile) in cliffs)
        {
            if(tile!=469 || row is <2 or >5 ||
                corners.GetValueOrDefault((col,row-1))!=444 ||
                cliffs.GetValueOrDefault((col-4,row))!=1635 ||
                cliffs.GetValueOrDefault((col-5,row))!=1634 ||
                cliffs.GetValueOrDefault((col-6,row))!=1633)continue;

            int first=col;
            while(cliffs.ContainsKey((first-1,row)))first--;
            int left=Math.Max(0,first*16),right=Math.Min(w,(col+1)*16);
            int top=row*16,end=Math.Min(h,top+64);
            var heights=new List<int>();
            for(int x=left;x<right;x++)
                if(cliffs.GetValueOrDefault((x/16,row))!=1634 &&
                   profiles.Trace(x,top,end,out int rim,out int foot) && foot-rim>Lift)
                    heights.Add(foot-rim);
            if(heights.Count<16)continue;
            heights.Sort();
            northLeft=left;
            northRight=right;
            northTop=top;
            northRise=heights[heights.Count/2];
            return;
        }
    }

    // Gather adjacent vertical stacks with matching contours into a single
    // solid. Keep openings, steps and the two sides of an exit distinct.
    public void Join(int[] owner,List<Kind> kinds,Dictionary<int,Sprite> terrain,
        IEnumerable<Cutout>? trees=null,SpriteProfiles? profiles=null,
        List<(int Left,int Right,int Start,int Rise)>? approaches=null)
    {
        ResolveEdges();
        FitNorthShelf(profiles);
        int Add(Kind kind,int x,int y,int width,int height)
        {
            int id=kinds.Count;
            kinds.Add(kind);
            terrain[id]=new(kind,x,y,width,height);
            return id;
        }
        foreach(var p in slopes)
        {
            var s=p.Art;
            int id=Add(s.Kind,s.X,s.Y,s.Width,s.Height);
            for(int y=0;y<Math.Min(s.Height,h);y++)
            for(int x=Math.Max(0,s.X);x<Math.Min(w,s.X+s.Width);x++)
            {
                int i=y*w+x;
                if(kinds[owner[i]] is Kind.Ground or Kind.Leaf or Kind.Grass)owner[i]=id;
            }
        }
        foreach(var shelf in shelves)
        {
            int id=Add(Kind.Ledge,shelf.Left,shelf.Start,shelf.Right-shelf.Left,shelf.End-shelf.Start);
            int elevation=ShelfHeight(shelf.Left,shelf.Start,NorthShelf(shelf.Left,shelf.End)?northRise:Lift);
            terrain[id]=terrain[id] with {OpenShelfEnds=true,Level=elevation-Lift};
            for(int y=shelf.Start;y<Math.Min(h,shelf.End);y++)
            for(int x=Math.Max(0,shelf.Left);x<Math.Min(w,shelf.Right);x++)
            {
                int i=y*w+x;
                if(kinds[owner[i]] is Kind.Ground or Kind.Leaf or Kind.Grass)owner[i]=id;
            }
        }
        foreach(var p in diagonals)
        {
            var s=FitCourse(p.Art);
            int id=kinds.Count;
            kinds.Add(s.Kind);
            terrain[id]=s;
            var measured=profiles?.CliffMesh(Proxy.Fit(s));
            for(int x=Math.Max(0,s.X);x<Math.Min(w,s.X+s.Width);x++)
            {
                float toe=p.Front-p.Limits(x+.5f).Near;
                bool cap=x>=(s.X+s.Depth+15)/16*16;
                int end=measured!=null?s.Y+s.Height:cap?s.Y+64:(int)MathF.Floor(toe);
                for(int y=Math.Max(0,s.Y);y<Math.Min(h,end);y++)
                {
                    int i=y*w+x;
                    // Respect the end cap's transparent edge and leave
                    // foreground fences, trees and placed objects alone.
                    var kind=kinds[owner[i]];
                    if(measured!=null)
                    {
                        // Use the same 45 degree coverage as the shadow
                        // solid, including its rounded corner and low toe.
                        if(kind==Kind.Ground || cap && kind==Kind.Ridge)
                        {
                            if(measured.Hit(x-s.X,y-s.Y,out _,out _))owner[i]=id;
                            else if(kind==Kind.Ridge)owner[i]=0;
                        }
                        continue;
                    }
                    if(cap && kind==Kind.Ridge)owner[i]=y+.5f<toe?id:0;
                    if(!cap && kind is Kind.Ground or Kind.Grass or Kind.Leaf)owner[i]=id;
                }
            }
        }
        // The lower side lip stops at the stone course. Extruding it
        // through the new wall would fill the pond and bury the rock face.
        foreach(var drop in drops)
        {
            for(int x=drop.Left;x<drop.Right;x++)rim[x]=h;
            // Preserve the ledge leading up to the corner, even where
            // another side strip continues behind the camera-facing rock.
        }
        foreach(var (x,y) in cliffs.Keys.OrderBy(p=>p.Item1).ThenBy(p=>p.Item2))
        {
            if(cliffs.ContainsKey((x,y-1)))continue;
            int end=y+1;
            while(cliffs.ContainsKey((x,end)))end++;
            // A wall ending on a lower terrace begins at that terrace's
            // elevation. Keep its model and shadow footprint translated together.
            int column=x*16+8,row=Math.Clamp(end*16-1,0,h-1);
            int foundation=column<west[row] || w-column<=east[row]?Lift:0;
            // The mine mouth's middle cap hangs between its two full
            // columns. It must not become a short pillar on the cave floor.
            bool lintel=cliffs[(x,y)]==1634 &&
                (end==y+1 || end==y+2 && cliffs.GetValueOrDefault((x,y+1))==1659) &&
                cliffs.GetValueOrDefault((x-1,y))==1633 && cliffs.GetValueOrDefault((x+1,y))==1635 &&
                cliffs.GetValueOrDefault((x-1,y+1))==1658 && cliffs.GetValueOrDefault((x+1,y+1))==1660;
            var prev=lintel?default:segments.LastOrDefault(s=>s.X==x-1 && s.Top==y && s.End==end &&
                !terrain[s.Id].CliffLintel && terrain[s.Id].Level==foundation);
            int id=prev.Id;
            if(id==0)id=Add(Kind.Ridge,x*16,y*16,16,(end-y)*16);
            else terrain[id]=terrain[id] with {Width=terrain[id].Width+16};
            int crest=NorthShelf(column,y*16) && y*16==northTop?northRise:0;
            terrain[id]=terrain[id] with {Level=foundation,CliffLintel=lintel,CliffRise=crest};
            segments.Add((x,y,end,id));
            bool course=drops.Any(d=>column>=d.Left && column<d.Right && d.Top==y*16);
            for(int j=Math.Max(0,y*16);j<Math.Min(h,end*16);j++)
            for(int i=Math.Max(0,x*16);i<Math.Min(w,(x+1)*16);i++)
                if(kinds[owner[j*w+i]]==Kind.Ridge || course && kinds[owner[j*w+i]]==Kind.Ground)
                    owner[j*w+i]=id;
        }
        foreach(int id in segments.Select(segment=>segment.Id).Distinct())
        {
            var s=terrain[id]=FitCourse(terrain[id]);
            if(profiles?.CliffMesh(Proxy.Fit(s)) is not Structure mesh)continue;
            for(int y=Math.Max(0,s.Y);y<Math.Min(h,s.Y+s.Height);y++)
            for(int x=Math.Max(0,s.X);x<Math.Min(w,s.X+s.Width);x++)
            {
                int i=y*w+x;
                if(owner[i]==id || kinds[owner[i]]==Kind.Ground)
                    owner[i]=mesh.Hit(x-s.X,y-s.Y,out _,out _)?id:0;
            }
        }
        // Close the inside of the bend with the incoming wall. Outside it,
        // extrude only the captured grass columns up to the next wall row.
        // A single rectangle would cut off the rounded tip or raise the dirt.
        foreach(var (row,tops) in westRims)
        {
            int start=row*16,end=start+16;
            int inner=start>0?west[start-1]:0;
            for(int y=start;y<end;y++)west[y]=Math.Max(west[y],inner);
            for(int x=inner;x<tops.Length;)
            {
                int left=x,top=tops[x];
                while(x<tops.Length && tops[x]==top)x++;
                if(top==end)continue;
                int id=Add(Kind.Ledge,left,top,x-left,end-top);
                for(int y=top;y<end;y++)
                for(int col=left;col<x;col++)
                {
                    int i=y*w+col;
                    if(kinds[owner[i]] is Kind.Ground or Kind.Grass or Kind.Leaf)owner[i]=id;
                }
            }
        }
        void SideRuns(int[] edge,bool right,int level=0)
        {
            for(int y=0;y<h;)
            {
                if(edge[y]==0){y++;continue;}
                int Limit(int row)
                {
                    if(right)foreach(var drop in drops)
                        if(row>=drop.Top && row<drop.Foot)return drop.Left;
                    return w;
                }
                int start=y,width=edge[y],limit=Limit(y);
                // Give every row the same coverage in the game view,
                // the inspector and the shadow geometry.
                do {y++;}
                while(y<h && edge[y]==width && Limit(y)==limit && (right || !westJoints.Contains(y)));
                int left=right?w-width:0;
                width=Math.Min(width,limit-left);
                if(width<=0)continue;
                int id=Add(Kind.Ledge,left,start,width,y-start);
                terrain[id]=terrain[id] with {Level=level,OpenShelfEnds=true};
                for(int row=start;row<y;row++)
                for(int col=right?w-limit:0;col<edge[row];col++)
                {
                    int i=row*w+(right?w-col-1:col);
                    if(kinds[owner[i]] is Kind.Ground or Kind.Grass or Kind.Leaf ||
                        level>0 && kinds[owner[i]]==Kind.Ledge)owner[i]=id;
                }
            }
        }
        SideRuns(west,false);
        SideRuns(east,true);
        SideRuns(upperWest,false,Lift);
        SideRuns(upperEast,true,Lift);
        for(int x=0;x<w;)
        {
            if(rim[x]==h){x++;continue;}
            int start=x,top=rim[x];
            while(x<w && rim[x]==top)x++;
            // In the orbit view the cropped crowns continue to their roots
            // beyond the map. Continue the rock beneath those roots too.
            int end=h;
            if(trees!=null)
                foreach(var tree in trees)
                    if(tree.Lift>0 && tree.X>=start && tree.X<x && tree.Y>=h)
                        end=Math.Max(end,tree.Y+4);
            int id=Add(Kind.Ledge,start,top,x-start,end-top);
            terrain[id]=terrain[id] with {OpenShelfEnds=true};
            for(int i=start;i<x;i++)
            for(int y=rim[i];y<h;y++)
            {
                int k=y*w+i;
                if(kinds[owner[k]] is Kind.Ground or Kind.Grass or Kind.Leaf)owner[k]=id;
            }
        }
        if(corrections==null || corrections.LowGround.Length==0)return;
        // Remove the old solid as well as its pixels. Otherwise the
        // inspector and light rays can still hit the discarded terrace.
        var ledges=terrain.Where(pair=>pair.Value.Kind==Kind.Ledge &&
            corrections.LowGround.Any(r=>r.Intersects(pair.Value.X+window.X,pair.Value.Y+window.Y,
                pair.Value.Width,pair.Value.Height))).ToArray();
        foreach(var (id,sprite) in ledges)
        {
            terrain.Remove(id);
            var pieces=new List<MapRegion>{new(sprite.X,sprite.Y,sprite.Width,sprite.Height)};
            foreach(var low in corrections.LowGround)
            {
                var cut=new MapRegion(low.X-window.X,low.Y-window.Y,low.Width,low.Height);
                for(int j=pieces.Count-1;j>=0;j--)
                {
                    var piece=pieces[j];
                    if(!cut.Intersects(piece.X,piece.Y,piece.Width,piece.Height))continue;
                    pieces.RemoveAt(j);
                    int x0=Math.Max(piece.X,cut.X),y0=Math.Max(piece.Y,cut.Y);
                    int x1=Math.Min(piece.X+piece.Width,cut.X+cut.Width);
                    int y1=Math.Min(piece.Y+piece.Height,cut.Y+cut.Height);
                    Keep(piece.X,piece.Y,piece.Width,y0-piece.Y);
                    Keep(piece.X,y1,piece.Width,piece.Y+piece.Height-y1);
                    Keep(piece.X,y0,x0-piece.X,y1-y0);
                    Keep(x1,y0,piece.X+piece.Width-x1,y1-y0);
                    void Keep(int x,int y,int width,int height)
                    {
                        if(width>0 && height>0)pieces.Add(new(x,y,width,height));
                    }
                }
            }
            foreach(var piece in pieces)
            {
                int next=Add(Kind.Ledge,piece.X,piece.Y,piece.Width,piece.Height);
                terrain[next]=terrain[next] with {Level=sprite.Level,OpenShelfEnds=sprite.OpenShelfEnds};
                Reassign(piece,next);
                if(approaches==null)continue;
                // The low ground continues under the rear of the raised
                // terrain. Its ground surface is hidden in the game view.
                foreach(var cut in corrections.LowGround)
                {
                    if(piece.Y+window.Y!=cut.Y+cut.Height)continue;
                    int from=Math.Max(piece.X,cut.X-window.X);
                    int to=Math.Min(piece.X+piece.Width,cut.X+cut.Width-window.X);
                    if(to>from)approaches.Add((from,to,piece.Y,sprite.Level+Lift));
                }
            }
            Reassign(new(sprite.X,sprite.Y,sprite.Width,sprite.Height),0);

            void Reassign(MapRegion piece,int replacement)
            {
                for(int y=Math.Max(0,piece.Y);y<Math.Min(h,piece.Y+piece.Height);y++)
                for(int x=Math.Max(0,piece.X);x<Math.Min(w,piece.X+piece.Width);x++)
                {
                    int i=y*w+x;
                    if(owner[i]==id)owner[i]=replacement;
                }
            }
        }
    }
}
