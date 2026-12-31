namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly HashSet<int> caveCourses=new();
    readonly List<(int X,int Back,int Front,float Floor,float Ceiling,short Shelf)> caveTunnels=new();

    internal bool CaveCourse(int i)=>caveCourses.Contains(i) && !Edited(i);
    internal bool HasCaveCourses=>caveCourses.Count!=0;

    void FitCliffMouths(SpriteProfiles art)
    {
        foreach(var mouth in art.CliffMouths)
        {
            int left=mouth.Left,right=left+CliffMouth.Width,bottom=mouth.Bottom,top=bottom-CliffMouth.Length;
            bool isolated=mouth.Isolated && left==0 && right==w && top==0 && bottom==h;
            if(!isolated && (left<1 || right>=w || top<0 || bottom+1>=h))continue;
            int low=Level((left+right)/2,bottom);
            if(!isolated && (low!=Level(left-1,bottom) || low!=Level(right,bottom) ||
               !Landing(left-1,bottom,low) || !Landing(right,bottom,low)))continue;
            int middle=bottom-30;
            int step=isolated?0:Level(left-1,middle)-Level(right,middle);
            // Where a higher west return borders the mouth, seat the
            // arch with the lower right course and join the extra rise
            // in the outer jamb. The arch itself stays level across.
            bool westReturn=!isolated && Tile(left-1,bottom-1).CliffFoot==369 &&
                Math.Abs(step-terraceRise)<=12;
            if(!isolated && (!IsFace(middle*w+left-1) || !IsFace(middle*w+right) ||
                Math.Abs(step)>12 && !westReturn))continue;

            // Follow the shared upper shelf for one extra row of
            // tiles, or to the first unconnected course.
            int north=top;
            while(north>Math.Max(0,top-16) && Dry(left-1,north-1) && Dry(right,north-1) &&
                Math.Abs(Level(left-1,north-1)-Level(right,north-1))<=12 && DryRow(north-1))north--;
            if(Enumerable.Range(top,bottom-top).Any(y=>!DryRow(y)))continue;

            // The missing columns can extend all the way behind the
            // crest. Carry the level shelf only while both sides prove
            // that it continues and the intervening floor is simple.
            int upper=isolated?low+terraceRise:Level(left-1,north);
            if(!isolated && upper>low)
                while(north>0 && Shelf(north-1,upper) && DryRow(north-1) &&
                    Enumerable.Range(left,right-left).All(x=>!IsFace((north-1)*w+x) &&
                        MatchingLevel(x,north-1)))north--;

            bool MatchingLevel(int x,int row)
            {
                int z=Level(x,row);
                return z==upper || z==low;
            }
            // Quarry Mine and Beach Farm attach the approach datum
            // to the doorway as well as the ground in front. Keep
            // that level for the floor under the native lintel.
            bool DryRow(int row)=>Enumerable.Range(left,right-left).All(x=>Dry(x,row) ||
                x>=left+16 && x<right-16 &&
                (QuarryDatum(x,row,low) || row>=top && NativeDatum(x,row,low)));
            bool Shelf(int row,int height)=>!IsFace(row*w+left-1) && !IsFace(row*w+right) &&
                Dry(left-1,row) && Dry(right,row) && Level(left-1,row)==height && Level(right,row)==height;

            (float Top,float Bottom) Ends(int i,bool east)
            {
                if(HasCorners(i))
                {
                    var c=Corners(i);
                    return east?(c.B,c.C):(c.A,c.D);
                }
                if(Traced(i))return Edges(i);
                float z=Height(i),shift=IsFace(i)?.5f:0;
                return (z+shift,z-shift);
            }
            float Edge(int x,int y,bool east)
            {
                if(y==0)return Ends(x,east).Top;
                var a=Ends((y-1)*w+x,east);
                var b=Ends(y*w+x,east);
                return (a.Bottom+b.Top)*.5f;
            }

            // Capture the two references before replacing any cells.
            var west=new float[bottom-north+1];
            var east=new float[west.Length];
            if(isolated)
            {
                // The tiny cave map consists of the arch itself. It
                // meets an independent floor on the last painted rows.
                float toe=mouth.Toe();
                for(int y=0;y<=bottom;y++)west[y]=east[y]=Math.Clamp(low+toe-y,low,upper);
            }
            else
                for(int j=0;j<west.Length;j++)
                {
                    west[j]=Edge(left-1,north+j,true);
                    east[j]=Edge(right,north+j,false);
                }
            float Front(int u,int y)
            {
                float t=westReturn?1f:(float)u/CliffMouth.Width;
                return west[y-north]+(east[y-north]-west[y-north])*t;
            }
            float Vertex(int u,int y)
            {
                float z=Front(u,y);
                float recess=mouth.Depth(u,y-top);
                if(recess>0)return Math.Max(low,z-recess);
                float strength=Math.Clamp(Math.Min(Math.Min(u,CliffMouth.Width-u),
                    Math.Min(y-top,bottom-y))/5f,0,1);
                strength*=Math.Clamp((z-low)/5f,0,1);
                return strength>0?z+mouth.Relief(u,y-top)*strength:z;
            }
            for(int y=north;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                int u=x-left;
                var cell=new BankCell(Vertex(u,y),Vertex(u+1,y),Vertex(u+1,y+1),Vertex(u,y+1));
                int i=y*w+x;
                if(y<top && !IsFace(i) && cell.A==cell.B && cell.B==cell.C && cell.C==cell.D &&
                    cell.A==Level(x,y))continue;
                SetRockCourseCell(i,cell);
                caveCourses.Add(i);
            }

            // A shadow column through the mouth contains an interval
            // of air between the passage floor and the stone lintel.
            for(int x=left+1;x<right-1;x++)
            {
                int u=x-left;
                int lintel=16;
                while(lintel<CliffMouth.Length && !mouth.Opening(u,lintel))lintel++;
                if(lintel==CliffMouth.Length)continue;
                int y=top+lintel;
                float ceiling=(Front(u,y)+Front(u+1,y))*.5f;
                if(ceiling-low<4)continue;
                int front=(int)MathF.Floor(y+ceiling);
                // Use the actual back of this column's bevel. The
                // opening narrows on its way up and around the jambs.
                int back=front;
                for(int row=y;row<bottom;row++)
                {
                    float depth=(mouth.Depth(u,row-top)+mouth.Depth(u+1,row-top))*.5f;
                    if(depth==0)continue;
                    float z=Math.Max(low,(Front(u,row)+Front(u+1,row))*.5f-depth);
                    back=Math.Min(back,(int)MathF.Floor(row+z));
                }
                if(back==front)continue;
                short shelf=(short)MathF.Ceiling(Math.Max(west[0],east[0]));
                caveTunnels.Add((x,back,front,low,ceiling,shelf));
            }
        }
        bool Landing(int x,int y,int height)=>Dry(x,y) || QuarryDatum(x,y,height) || NativeDatum(x,y,height);
        bool NativeDatum(int x,int y,int height)
        {
            var tile=Tile(x,y);
            return HilltopDry(tile) && tile.NativeWalk==height && tile.NativeGrade==null && !IsRamp(y*w+x);
        }
        bool QuarryDatum(int x,int y,int height)=>Tile(x,y) is
            {QuarryLanding:true,Water:false,Deck:false,Material:null} tile && tile.SurfaceZ==height;

        bool Dry(int x,int y)
        {
            var tile=Tile(x,y);
            return HilltopDry(tile) && !tile.Molten && !tile.CliffOpening && !IsRamp(y*w+x) &&
                tile.NativeWalk==null && tile.NativeGrade==null;
        }
    }

    void OpenCliffMouths(int first,int end)
    {
        foreach(var (x,back,front,low,ceiling,shelf) in caveTunnels)
        {
            if(x<first || x>=end)continue;
            for(int y=Math.Max(0,back+1);y<=front && y<h;y++)
            {
                if(CaveEdited(x,y,low,ceiling))continue;
                floor[y*w+x]=Math.Max(floor[y*w+x],shelf);
                cliffGaps[y*w+x]=new(low,ceiling);
            }
        }
    }

    bool CaveEdited(int x,int y,float low,float ceiling)
    {
        if(!HasElevationEdits)return false;
        int top=Math.Max(0,y-(int)MathF.Ceiling(ceiling)),bottom=Math.Min(h-1,y-(int)low);
        for(int row=top;row<=bottom;row++)
            if(Edited(row*w+x))return true;
        return false;
    }
}
