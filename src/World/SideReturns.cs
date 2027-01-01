namespace StardewPBR;

internal sealed partial class Terrain
{
    // The few texels along a return are the edge of the turf. When
    // turned, use the map's adjoining rock for the exposed stone wall.
    readonly HashSet<int> returnTiles=new();
    internal bool CliffReturn(int x,int y)=>returnTiles.Count!=0 &&
        GradedCourse(y*w+x) && returnTiles.Contains(y/16*columns+x/16);

    // A connected side lip is drawn in full-height tiles, like the
    // front it meets. Its atlas sequence describes the return, so it
    // cannot carry a second rise at the same storey.
    bool AttachedSide(int x,int y,int foot,out (int A,int B) rows)
    {
        rows=default;
        int step=foot switch {369=>1,366=>-1,_=>0};
        if(step==0 || y+16>=h || y<16)return false;
        int start=x-x%16;
        int inner=start+(step==1?-1:16);
        int outer=start+(step==1?16:-1);
        if((uint)outer>=w || (uint)inner>=w)return false;
        // The 365/366 bend and its 369/370 mirror turn onto a shelf.
        // Confirm the lower wall and the existing levels on both sides.
        int next=Tile(outer,y).CliffFoot;
        int lower=y+80;
        if(lower<h && (foot==366 && next==365 && Tile(x,lower).CliffFoot==541 ||
            foot==369 && next==370 && Tile(x,lower).Cliff?.Art.Foot==544) &&
            Tile(inner,lower).CliffFoot is 542 or 543 &&
            Level(x,y)==Level(inner,y) && Level(x,y)==Level(outer,y)+terraceRise)
        {
            rows=(y,lower);
            return true;
        }
        if(Tile(x,y+16).Side!=-step)return false;
        if(next is >=541 and <=544)
        {
            rows=(y,y);
            // A straight foot can end beside a pre-raised shelf. A
            // matching inner shelf and a walkable lower landing pin
            // the two elevations before the adjacent wall is written.
            int local=Level(x,y),adjacent=Level(outer,y);
            return local==adjacent ||
                (local==adjacent+terraceRise && Level(inner,y)==local && Tile(outer,y+16).Walkable);
        }
        // The diagonal is one tile higher and the wider course turns
        // the other way. Confirm that end against the same side strip.
        if(step!=1 || Tile(outer,y-16).CliffFoot is not (371 or 396 or 443))return false;
        for(int below=y+16;below<=y+32 && below<h;below+=16)
            if(Tile(inner,below).CliffFoot is 543 or 544)
            {
                rows=(below,y-16);
                return true;
            }
        return false;
    }

    void FitSideReturns()
    {
        for(int bottom=15;bottom<h;bottom+=16)
        for(int start=16;start+16<w;start+=16)
        {
            int foot=Tile(start,bottom).CliffFoot;
            if(!AttachedSide(start,bottom,foot,out var rows))continue;
            int left=start-1,right=start+16;
            // The lower end tile occupies the same column as the upper
            // turn. Rebuild the full return from the two shared edges,
            // including the portion already fitted as a front.
            bool square=rows.B==bottom+80 && Tile(start,rows.B).Cliff!=null;
            // Put each edge on the neighbouring wall's projected
            // boundary. A trimmed shoulder may move a few rows.
            float Edge(int x,int row)
            {
                int i=row*w+x;
                if(HasCorners(i))return !square?Corners(i).Top:x==left?Corners(i).B:Corners(i).A;
                if(Traced(i) || IsRamp(i))return Edges(i).Top;
                return IsFace(i)?Height(i)+.5f:Level(x,row);
            }
            if(rows.A==rows.B)continue;
            // Source pixels stop on their own course. No strip spans
            // the camera ray between the two independently seated courses.
            bool eastShelf=foot==366;
            int top=Math.Max(0,Math.Min(rows.A,rows.B)-75);
            int end=Math.Min(h-1,Math.Max(rows.A,rows.B)+12);
            bool CanFit(int i)=>!IsRamp(i) && (square && (GradedCourse(i) || CrossGrade(i)) ||
                !HasCorners(i) && (square || eastShelf || !IsFace(i)));
            bool Ground(int x,int y)=>Tile(x,y) is {Water:false,Deck:false,Walkable:false,Stair:0,
                SurfaceZ:null,Material:null,TaperFoot:0};
            // Continue the shared cap through any preceding dry edge
            // tiles. Stop as soon as the adjacent courses disagree.
            for(int y=top-1;y>=0;y--)
            {
                if(!Ground(start,y) || IsFace(y*w+start) || Edge(left,y)!=Edge(right,y))break;
                top=y;
            }
            float[] Boundary(int x)
            {
                var height=new float[end-top+1];
                height[^1]=Edge(x,end);
                for(int y=end-1;y>=top;y--)
                    // Y is screen row plus Z. Keep the next world
                    // position at or beyond the current one even when
                    // the two painted stack shoulders differ slightly.
                    height[y-top]=square?Edge(x,y):MathF.Min(Edge(x,y),height[y-top+1]+1);
                return height;
            }
            var west=Boundary(left);
            var east=Boundary(right);
            for(int y=top;y<end;y++)
            {
                if(!Ground(start,y))continue;
                if(square)returnTiles.Add(y/16*columns+start/16);
                for(int u=0;u<16;u++)
                {
                    int i=y*w+start+u;
                    if(!CanFit(i))continue;
                    bool outside=eastShelf?u==0:u==15;
                    // Keep native stone relief wherever a face already
                    // exists. Fill the remaining run from its own end.
                    if(!outside && HasCorners(i))continue;
                    var edge=eastShelf==outside?west:east;
                    float a=edge[y-top],b=edge[y+1-top];
                    SetRockCourseCell(i,new(a,a,b,b));
                }
            }
        }
    }
}

internal sealed partial class Terrain
{
    // End-stone alpha exposes the landing behind a painted return.
    void FitPaintedEnds(Frame frame)
    {
        if(frame.TerrainSprites is not { } map)return;
        int ox=frame.Area.X,oy=frame.Area.Y;
        bool masked=false;
        // Four consecutive frames in a column of the same outdoor sheet.
        bool FullReturn(int x,int y,int head)=>map.Outdoor(x,y+3) is { } course &&
            course.Frame(3,"Buildings",true)==head && course.Frame(2,"Buildings",true)==head+25 &&
            course.Frame(1,"Buildings",true)==head+50 && course.Frame(0,"Buildings",true)==head+75;
        for(int left=0;left+16<=w;left+=16)
        for(int top=0;top+16<=h;top+=16)
        {
            int tx=(ox+left)/16,ty=(oy+top)/16;
            int tile=map.Wall(tx,ty);
            // A cap can be on Front over water. Only solid cap pixels
            // cover the water and only a complete course supports the cap.
            int cap=Tile(left,top).Water?map.Tile(tx,ty,"Front",staticOnly:true):-1;
            if(cap is 441 or 444 && FullReturn(tx,ty+1,cap+25))
            {
                for(int y=top;y<top+16;y++)
                for(int x=left;x<left+16;x++)
                {
                    if(Tile(x,y).SurfaceZ!=null ||
                        map.Pixel("Front",ox+x,oy+y) is not uint ink || ink>>24<128)continue;
                    SurveyLevel(x,y,terraceRise);
                    distance[y*w+x]=0;
                    masked=true;
                }
            }
            // A rail along the low side of a return shares its foot landing.
            if(tile is 386 or 411 or 436 or 383)
            {
                int start=ty;
                while(map.Wall(tx,start-1) is 386 or 411 or 436)start--;
                if(FullReturn(tx+1,start,466) && map.Wall(tx,start+3) is 386 or 411)
                {
                    int toe=(start+4)*16-oy;
                    int low=left+16<w && (uint)toe<h?Level(left+16,toe):terraceRise;
                    for(int y=top;y<top+16;y++)
                    for(int x=left;x<left+16;x++)
                        if(HilltopDry(Tile(x,y)))SurveyLevel(x,y,low);
                }
            }
            int side=tile switch {466 or 491 or 516=>-1,469 or 494 or 519=>1,_=>0};
            if(side==0)continue;
            int outside=left+(side>0?16:-1);
            if((uint)outside>=w)continue;
            bool tread=tile is 466 or 469 && FullReturn(tx,ty,tile) &&
                map.Tile(tx,ty,"Back") is 338 or 339 && map.Tile(tx+side,ty,"Back") is 338 or 339;
            for(int y=top;y<top+16;y++)
            {
                int near=y*w+outside;
                if(!tread && (IsFace(near) || Tile(outside,y).Water))continue;
                for(int u=0;u<16;u++)
                {
                    int x=left+(side>0?15-u:u),i=y*w+x;
                    if(map.Pixel("Buildings",x+ox,y+oy) is not uint ink || ink>>24>=128)break;
                    if(!HilltopDry(Tile(x,y)) || !IsFace(i) && !tread)continue;
                    if(IsRamp(near) || HasCorners(near))
                    {
                        // Extend the actual shared edge into the transparent
                        // margin. Averaging across the neighbour tears every
                        // sloped return by half a pixel of lateral relief.
                        float a,b;
                        if(HasCorners(near))
                        {
                            var floor=Corners(near);
                            (a,b)=side>0?(floor.A,floor.D):(floor.B,floor.C);
                        }
                        else (a,b)=Edges(near);
                        SurveyCell(x,y,new(a,a,b,b),false);
                    }
                    else SurveyLevel(x,y,Level(outside,y));
                }
            }
        }
        if(masked)WaterPixels.RemoveAll(i=>distance[i]==0);
    }
}
