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
            // Keep the raised blades on the rim. Only the shelf height
            // continues across the exposed face of the return.
            float ceiling=square?Math.Max(west[0],east[0]):float.MaxValue;
            float Blend(float a,float b,float t)
            {
                if(t==0)return a;
                if(t==1)return b;
                a=Math.Min(a,ceiling);b=Math.Min(b,ceiling);
                return a+(b-a)*t;
            }
            for(int y=top;y<end;y++)
            {
                if(!Ground(start,y))continue;
                if(square)returnTiles.Add(y/16*columns+start/16);
                int row=y-top;
                float a=west[row],b=east[row],c=east[row+1],d=west[row+1];
                if(a==b && b==c && c==d)
                {
                    for(int x=start;x<right;x++)
                    {
                        int i=y*w+x;
                        if(!CanFit(i))continue;
                        SetRockCourseCell(i,new(a,a,a,a));
                    }
                    continue;
                }
                for(int x=start;x<right;x++)
                {
                    int i=y*w+x;
                    if(!CanFit(i))continue;
                    float u=Fraction(x),v=Fraction(x+1);
                    SetRockCourseCell(i,new(Blend(a,b,u),Blend(a,b,v),Blend(d,c,v),Blend(d,c,u)));
                }
            }
        }
    }
}
