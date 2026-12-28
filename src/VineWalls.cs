namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly HashSet<int> vineFaces=new();
    internal bool VineFace(int i)=>vineFaces.Contains(i) && !Edited(i);

    // Trail the two vine tiles down the native rock beside them. The
    // upper shelf and lower landing already have heights from the map.
    void FitVineWalls(SpriteProfiles art)
    {
        foreach(var (foot,relief) in art.VineWalls)
        {
            int first=foot%columns*16,right=Math.Min(w,first+16);
            int bottom=(foot/columns+1)*16,top=bottom-64,landing=bottom+3;
            if(landing>=h)continue;

            int? Landing(int x)
            {
                // The crop can begin in the last painted tile of a
                // taller course. Use only the portion still visible.
                int faceY=Math.Max(0,bottom-28);
                if(!IsFace(faceY*w+x) || Tile(x,bottom-1).CliffFoot==0 || !Flat(x,landing))
                    return null;
                return Level(x,landing);
            }

            int? west=first>0?Landing(first-1):null,east=right<w?Landing(right):null;
            if(west==null && east==null)continue;
            int own=Level((first+right)/2,landing);
            bool same=west.HasValue && west==east;
            // Where two real terraces meet, use the course seated on
            // this landing and retain the vertical return at its edge.
            if(west.HasValue && east.HasValue && !same && west!=own && east!=own)continue;
            bool useWest=west.HasValue && (east==null || west==own || same);
            int low=(useWest?west:east)!.Value,high=low+terraceRise;
            int start=Math.Max(0,top),finish=Math.Min(h,bottom);
            if(same)
            {
                // Relief can carry the lip or a toe stone several
                // pixels beyond the source tile. Follow it to the
                // first shared flat row before joining the landings.
                int north=FindShelf(start-1,-1,high);
                if(north>=0)
                {
                    Seat(north,-1,high,low);
                    start=north+1;
                }
                int south=FindShelf(finish,1,low);
                if(south>=0)
                {
                    Seat(south,1,low,high);
                    finish=south;
                }
            }

            (float Top,float Bottom) Edge(int i,bool eastEdge)
            {
                if(HasCorners(i))
                {
                    var c=Corners(i);
                    return eastEdge?(c.B,c.C):(c.A,c.D);
                }
                if(Traced(i) || IsRamp(i))return Edges(i);
                if(IsFace(i))return (Height(i)+.5f,Height(i)-.5f);
                return (Height(i),Height(i));
            }

            float Boundary(int row,int x,bool eastEdge)
            {
                if(row==0)return Edge(x,eastEdge).Top;
                if(row==h)return Edge((row-1)*w+x,eastEdge).Bottom;
                var earlier=Edge((row-1)*w+x,eastEdge).Bottom;
                var later=Edge(row*w+x,eastEdge).Top;
                return (earlier+later)*.5f;
            }

            (float West,float East) Row(int y)
            {
                float a=Boundary(y,useWest?first-1:right,useWest);
                return (a,same?Boundary(y,right,false):a);
            }

            float Z((float West,float East) edge,int x,int row)
            {
                int along=x-first;
                float z=edge.West+(edge.East-edge.West)*along/(right-first);
                if(relief==null || along==0 || x==right)return z;
                float rim=Math.Clamp(Math.Min(z-low,high-z)/6f,0,1);
                float side=Math.Min(1,Math.Min(along,right-x)/4f);
                return Math.Clamp(z+relief.Depth(along,row-top)*rim*side,low,high);
            }

            var upper=Row(start);
            for(int y=start;y<finish;y++)
            {
                var lower=Row(y+1);
                for(int x=first;x<right;x++)
                {
                    int j=y*w+x;
                    if(!Clear(x,y) || IsFace(j) || IsRamp(j) || HasCorners(j) || Traced(j))continue;
                    SetRockCourseCell(j,new(Z(upper,x,y),Z(upper,x+1,y),Z(lower,x+1,y+1),Z(lower,x,y+1)));
                    vineFaces.Add(j);
                }
                upper=lower;
            }

            bool SharedShelf(int row,int height)=>Flat(first-1,row) && Flat(right,row) &&
                Level(first-1,row)==height && Level(right,row)==height;

            int FindShelf(int row,int step,int height)
            {
                for(int distance=0;distance<16 && (uint)row<h;distance++,row+=step)
                {
                    if(SharedShelf(row,height))return row;
                    if(!Clear(first-1,row) || !Clear(right,row))break;
                }
                return -1;
            }

            // Fix only an isolated strip where the two connected shelves
            // agree. Stop at the first real boundary or protected grade.
            void Seat(int row,int step,int height,int wrong)
            {
                while((uint)row<h && SharedShelf(row,height))
                {
                    for(int x=first;x<right;x++)
                        if(!Flat(x,row) || Level(x,row)!=height && Level(x,row)!=wrong)return;
                    for(int x=first;x<right;x++)elevation[row*w+x]=(short)height;
                    row+=step;
                }
            }
        }

        bool Clear(int x,int y)
        {
            var tile=Tile(x,y);
            return HilltopDry(tile) && !tile.Molten && !tile.CliffOpening &&
                !tile.NativeWalk.HasValue && !tile.NativeGrade.HasValue;
        }

        bool Flat(int x,int y)=>face[y*w+x]==0 && Clear(x,y);
    }
}
