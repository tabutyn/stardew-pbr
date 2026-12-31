namespace StardewPBR;

internal sealed partial class Terrain
{
    // The few texels along a return are the edge of the turf. When
    // turned, use the map's adjoining rock for the exposed stone wall.
    readonly HashSet<int> returnTiles=new();
    Dictionary<int,BankCell[]> returnDetail=new();
    internal BankCell[]? ReturnDetail(int i)=>returnDetail.Count==0 || Edited(i)?null:returnDetail.GetValueOrDefault(i);

    // The orbit mesh subdivides a sharp cheek within a single painted
    // pixel. Its middle edge is the same ray the live height view uses.
    static (float Top,float Bottom) Midline(BankCell[] parts)
    {
        var mid=parts[parts.Length/2];
        return (parts.Length&1)==0?(mid.A,mid.D):(mid.Top,mid.Bottom);
    }

    float CourseHeight(int i)
    {
        if(ReturnDetail(i) is not { } parts)return Corners(i).Center;
        if((parts.Length&1)!=0)return parts[parts.Length/2].Center;
        var (top,bottom)=Midline(parts);
        return (top+bottom)*.5f;
    }

    (float Top,float Bottom) CourseEdges(int i)=>ReturnDetail(i) is { } parts
        ?Midline(parts):(Corners(i).Top,Corners(i).Bottom);

    internal bool CliffReturn(int x,int y)=>returnTiles.Count!=0 &&
        GradedCourse(y*w+x) && returnTiles.Contains(y/16*columns+x/16);

    // Where a detailed strip meets a single ground quad, all its
    // intermediate vertices must lie on that quad's edge. Otherwise
    // a shallow orbit can see through the sliver between the two.
    void MatchReturnEdges()
    {
        if(returnDetail.Count==0)return;
        foreach(var i in returnDetail.Keys)
            if(!GradedCourse(i) || Edited(i))returnDetail.Remove(i);
        foreach(var (i,parts) in returnDetail)
        {
            int n=parts.Length;
            // A crop boundary has no adjoining quad to flatten against.
            bool top=i>=w && ReturnDetail(i-w)?.Length!=n;
            bool bottom=i+w<face.Length && ReturnDetail(i+w)?.Length!=n;
            if(!top && !bottom)continue;
            var cell=Corners(i);
            for(int j=1;j<n;j++)
            {
                float t=j/(float)n;
                float high=top?cell.A+(cell.B-cell.A)*t:parts[j].A;
                float low=bottom?cell.D+(cell.C-cell.D)*t:parts[j].D;
                parts[j-1]=parts[j-1] with {B=high,C=low};
                parts[j]=parts[j] with {A=high,D=low};
            }
        }
    }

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

    void FitSideReturns(SpriteProfiles? art)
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
            // Measure the grass where the side turns across the atlas.
            // Keep this bevel fixed along the face. Letting each stripe
            // have a new width folds the face back across the ground.
            bool eastShelf=foot==366;
            int crest=9;
            if(art!=null)
            {
                var widths=new List<int>(64);
                for(int row=bottom-63;row<=bottom;row++)
                {
                    int width=0;
                    while(width<13 && art.Turf(eastShelf?right-1-width:start+width,row))width++;
                    if(width>=4)widths.Add(width);
                }
                if(widths.Count!=0){widths.Sort();crest=widths[widths.Count/2];}
            }
            float Fraction(int x)=>Math.Clamp((x-start-(eastShelf?0:crest))/(16f-crest),0,1);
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
            // The end tile carries a complete painted front. Keep its
            // individual rocks up to the last few pixels of the turn.
            // Read both edges before replacing any cells on this row.
            var corner=square?Tile(start,rows.B).Cliff:null;
            var side=square?Tile(eastShelf?right:left,rows.B).Cliff:null;
            int origin=rows.B+1-64;
            float ceiling=Math.Max(west[0],east[0]);
            // A single projected column on the side can span a dozen
            // world pixels. Sample the rock in world space at roughly
            // one row per vertex instead of dragging it down that span.
            int steps=side==null?1:Math.Max(1,(int)MathF.Ceiling(terraceRise/(16f-crest)));
            int first=eastShelf?0:crest,last=eastShelf?16-crest:16;
            void Row(int y,float[] vertices)
            {
                float a=west[y-top],b=east[y-top];
                vertices[0]=a;vertices[16*steps]=b;
                if(corner==null)
                {
                    for(int u=1;u<16;u++)vertices[u]=a+(b-a)*Fraction(start+u);
                    return;
                }
                float face=Math.Min(ceiling,eastShelf?b:a),outside=eastShelf?a:b;
                // Cut the full end rock with a transverse rock face.
                // Both faces stand on the same floor. Interpolating the
                // drop between them stretches a single row down the side.
                for(int d=1;d<16;d++)
                {
                    int u=eastShelf?16-d:d;
                    int i=y*w+start+u-(eastShelf?0:1);
                    if(y>=origin-16 && y<origin+64 && HasCorners(i))
                        face=eastShelf?Corners(i).A:Corners(i).B;
                    // Beyond the last full column, use the actual toe
                    // footprint. A gap beside the bottom boulder must
                    // reveal the path and the chips resting on it.
                    int v=y-origin;
                    float front=face;
                    if(v>=0 && (corner.Columns[u-1]==null || corner.Columns[u]==null))
                    {
                        int toe=Math.Max(48,Math.Max((int)corner.Contact[u-1],corner.Contact[u]));
                        float chip=(corner.Chip(u-1,v)+corner.Chip(u,v))*.5f;
                        float cap=outside+Math.Max(0,toe-v)*1.2f+chip;
                        front=v>=toe?outside+chip:Math.Min(front,cap);
                    }
                    vertices[u*steps]=front;
                }
                float previous=vertices[(eastShelf?16-crest:crest)*steps];
                for(int d=crest;d<16;d++)
                {
                    int u=eastShelf?16-d:d,dir=eastShelf?-1:1;
                    float next=d==15?previous:vertices[(u+dir)*steps];
                    for(int j=1;j<=steps;j++)
                    {
                        if(d==15 && j==steps)break;
                        float t=(d-crest+j/(float)steps)/(16-crest);
                        float flank=ceiling-terraceRise*t;
                        if(side!=null)flank+=side.SideRock(y+flank,t*side.Span);
                        float front=previous+(next-previous)*(j/(float)steps);
                        vertices[u*steps+dir*j]=Math.Max(outside,Math.Min(front,flank));
                    }
                    previous=next;
                }
            }
            var near=new float[16*steps+1];
            var far=new float[near.Length];
            Row(top,near);
            for(int y=top;y<end;y++)
            {
                Row(y+1,far);
                if(Ground(start,y))
                {
                    if(square)returnTiles.Add(y/16*columns+start/16);
                    for(int u=0;u<16;u++)
                    {
                        int i=y*w+start+u;
                        if(!CanFit(i))continue;
                        int l=u*steps,r=l+steps;
                        var cell=new BankCell(near[l],near[r],far[r],far[l]);
                        SetRockCourseCell(i,cell);
                        if(steps<=1 || u<first || u>=last || !GradedCourse(i))continue;
                        var parts=new BankCell[steps];
                        for(int j=0;j<steps;j++,l++)
                            parts[j]=new(near[l],near[l+1],far[l+1],far[l]);
                        returnDetail[i]=parts;
                    }
                }
                (near,far)=(far,near);
            }
        }
    }
}

internal sealed partial class Terrain
{
    // A guide identifies the two landings. The alpha of each end stone
    // decides which one is visible through a notch in the painted return.
    void FitPaintedEnds(Frame frame)
    {
        if(frame.TerrainSprites is not { } map)return;
        int ox=frame.Area.X,oy=frame.Area.Y;
        bool trail=map.Wall(12,29)==438 && map.Wall(12,31)==419 && map.Wall(16,31)==416;
        bool beach=map.Wall(39,13)==469 && map.Wall(39,16)==544 && map.Wall(42,16)==541;
        bool corners=map.Wall(29,4)==467 && map.Wall(36,10)==466 && map.Wall(31,36)==1685;
        for(int left=0;left+16<=w;left+=16)
        for(int top=0;top+16<=h;top+=16)
        {
            int tx=(ox+left)/16,ty=(oy+top)/16;
            int tile=map.Wall(tx,ty);
            if(beach && tx==32 && ty<=6 && map.Wall(33,3)==541 && map.Wall(32,1)==386)
            {
                // The fence returns along the low side of the jamb.
                // Carry the landing beneath its entire post run.
                int low=left+16<w && (uint)(64-oy)<h?Level(left+16,64-oy):terraceRise;
                for(int y=top;y<top+16;y++)
                for(int x=left;x<left+16;x++)
                    if(HilltopDry(Tile(x,y)) && !Edited(y*w+x))SetHilltopFlat(x,y,low);
            }
            if(beach && tx==26 && ty==3 && map.Tile(tx,ty,"Front")==441 && map.Wall(tx,7)==541)
            {
                for(int y=top;y<top+16;y++)
                for(int x=left;x<left+16;x++)
                {
                    if(Edited(y*w+x) || Tile(x,y).SurfaceZ!=null ||
                        map.Pixel("Front",ox+x,oy+y) is not uint ink || ink>>24<128)continue;
                    SetHilltopFlat(x,y,terraceRise);
                    distance[y*w+x]=0;
                }
            }
            if(trail && tx==12 && ty==29)
            {
                // The lip over the road ends abruptly on the east side,
                // before the painted planks begin.
                for(int y=top;y<top+16;y++)
                for(int x=left;x<left+16;x++)
                {
                    if(!HilltopDry(Tile(x,y)) || map.Pixel("Buildings",x+ox,y+oy) is not uint ink)continue;
                    int z=ink>>24>=128?frame.Reconstruction.CliffRise:0;
                    SetHilltopFlat(x,y,z);
                    if(z>0 && y>0 && Level(x,y-1)==0)farmBacks[y*w+x]=0;
                }
            }
            if(corners && ty==3 && tx is >=26 and <=33 && tile==16 &&
                map.Wall(tx,7) is 542 or 543)
            {
                // Empty collision squares must not pull a single patch
                // of turf down a storey behind a complete rock course.
                int z=2*terraceRise;
                for(int y=top;y<top+16;y++)
                for(int x=left;x<left+16;x++)
                    if(HilltopDry(Tile(x,y)) && !Edited(y*w+x))SetHilltopFlat(x,y,z);
            }

            int side=tile switch {466 or 491 or 516=>-1,469 or 494 or 519=>1,_=>0};
            if(side==0)continue;
            int outside=left+(side>0?16:-1);
            if((uint)outside>=w)continue;
            bool tread=beach && tx==39 && ty is 13 or 14 && map.Tile(tx,ty,"Back") is 338 or 339;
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
                        SetHilltopCell(x,y,new(a,a,b,b),false);
                    }
                    else SetHilltopFlat(x,y,Level(outside,y));
                    returnDetail.Remove(i);
                }
            }
        }
        if(beach)WaterPixels.RemoveAll(i=>distance[i]==0);
    }
}
