namespace StardewPBR;

internal sealed partial class Terrain
{
    // A connected side lip is drawn in full-height tiles, like the
    // front it meets. Its atlas sequence describes the return, so it
    // cannot carry a second rise at the same storey.
    bool AttachedSide(int x,int y,int foot,out (int A,int B) rows)
    {
        rows=default;
        int step=foot switch {369=>1,366=>-1,_=>0};
        if(step==0 || y+16>=h || y<16 || Tile(x,y+16).Side!=-step)return false;
        int start=x-x%16;
        int inner=start+(step==1?-1:16);
        int outer=start+(step==1?16:-1);
        if((uint)outer>=w || (uint)inner>=w)return false;
        int next=Tile(outer,y).CliffFoot;
        if(next is >=541 and <=544)
        {
            rows=(y,y);
            // A straight foot can end beside a pre-raised shelf. A
            // matching inner shelf and a walkable lower landing pin
            // the two elevations before the adjacent wall is written.
            int local=Level(x,y),adjacent=Level(outer,y);
            return local==adjacent ||
                (local==adjacent+WalkLevels.Rise && Level(inner,y)==local && Tile(outer,y+16).Walkable);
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
            // Put each edge on the neighbouring wall's projected
            // boundary. A trimmed shoulder may move a few rows.
            float Edge(int x,int row)
            {
                int i=row*w+x;
                if(HasCorners(i))return Corners(i).Top;
                if(Traced(i) || IsRamp(i))return Edges(i).Top;
                return IsFace(i)?Height(i)+.5f:Level(x,row);
            }
            if(rows.A==rows.B)continue;
            // Measure the grass where the side turns across the atlas.
            // Keep this bevel fixed along the face. Letting each stripe
            // have a new width folds the face back across the ground.
            int crest=9;
            if(art!=null)
            {
                var widths=new List<int>(64);
                for(int row=bottom-63;row<=bottom;row++)
                {
                    int width=0;
                    while(width<13 && art.Turf(start+width,row))width++;
                    if(width>=4)widths.Add(width);
                }
                if(widths.Count!=0){widths.Sort();crest=widths[widths.Count/2];}
            }
            float Fraction(int x)=>Math.Clamp((x-start-crest)/(16f-crest),0,1);
            int top=Math.Max(0,Math.Min(rows.A,rows.B)-75);
            int end=Math.Min(h-1,Math.Max(rows.A,rows.B)+12);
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
                    height[y-top]=MathF.Min(Edge(x,y),height[y-top+1]+1);
                return height;
            }
            var west=Boundary(left);
            var east=Boundary(right);
            for(int y=top;y<end;y++)
            {
                if(!Ground(start,y))continue;
                int row=y-top;
                float a=west[row],b=east[row],c=east[row+1],d=west[row+1];
                if(a==b && b==c && c==d)
                {
                    for(int x=start;x<right;x++)
                    {
                        int i=y*w+x;
                        if(IsFace(i) || IsRamp(i) || HasCorners(i))continue;
                        elevation[i]=(short)a;
                    }
                    continue;
                }
                for(int x=start;x<right;x++)
                {
                    int i=y*w+x;
                    if(IsFace(i) || IsRamp(i) || HasCorners(i))continue;
                    float u=Fraction(x),v=Fraction(x+1);
                    var cell=new BankCell(a+(b-a)*u,a+(b-a)*v,d+(c-d)*v,d+(c-d)*u);
                    if(!(cell.A==cell.B && cell.B==cell.C && cell.C==cell.D))
                    {
                        gradedCourses.Add(i,cell);
                        face[i]=16;
                    }
                    elevation[i]=(short)MathF.Floor(cell.Center);
                }
            }
        }
    }
}
