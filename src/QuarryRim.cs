namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly Dictionary<int,bool> quarryWalls=new();
    internal bool QuarryWall(int i)=>quarryWalls.ContainsKey(i);
    internal bool QuarryReturn(int i)=>quarryWalls.GetValueOrDefault(i);

    readonly record struct RockCourse(int Lip,int Toe,float Main,int Upper,int Lower)
    {
        internal float Z(int row)
        {
            if(row<=Lip)return Upper;
            if(row>=Toe)return Lower;
            // The projected row includes the rise. Add only positive
            // advance along world Y as each edge runs into one wall plane.
            static float Ease(float x)
            {
                float t=System.Math.Clamp(x,0,1);
                return t*t*(3-2*t);
            }
            float reach=12;
            float top=Main-Lip-Upper,baseRun=Toe+Lower-Main;
            float shift=top*Ease((row-Lip)/reach)+baseRun*Ease(1-(Toe-row)/reach);
            return Upper-(row-Lip)+shift;
        }
    }

    // The lip moves from the rear 391/416 tiles through the two corners
    // and onto the long lower return. The edge steps are the measured
    // opaque outline of those atlas tiles, smoothed between their bends.
    static readonly (int Row,int Edge)[] EastGorgeLip=
        {(0,49),(80,47),(88,38),(96,33),(100,32),(104,20),(112,17),(160,17),(168,3),(176,1)};

    static float EastGorgeEdge(float row)
    {
        for(int i=1;i<EastGorgeLip.Length;i++)
        {
            var (next,edge)=EastGorgeLip[i];
            if(row>next)continue;
            var (start,previous)=EastGorgeLip[i-1];
            return previous+(edge-previous)*Math.Clamp((row-start)/(next-start),0,1);
        }
        return EastGorgeLip[^1].Edge;
    }

    void FitQuarryRim(Frame f,bool eastGorge)
    {
        const int first=100*16,last=109*16;
        int low=tiles.Any(t=>t.LakeGorge)?0:WalkLevels.Rise,upper=low+2*WalkLevels.Rise;
        var area=f.Area;
        var art=f.Profiles;
        RockCourse Edge(int x)
        {
            int col=x/16;
            int shift=col<=104?0:col==105?2*(x%16):32;
            int lip=160+shift;
            // The native cap turns beside the cave. Give each source
            // column its own turf edge before flattening the rock below.
            int local=x-area.X;
            int rim=art?.Lip(local,lip-area.Y-5,lip-area.Y+10,lip-area.Y)??lip-area.Y;
            float main=System.MathF.Max(rim,lip-area.Y+8)+upper;
            int toe=System.Math.Max(284+shift-area.Y,(int)System.MathF.Ceiling(main)-low);
            return new(rim,toe,main,upper,low);
        }
        float ShelfWeight(float row,float x)
        {
            float worldRow=row+area.Y;
            float left=104*16-39*System.Math.Clamp((worldRow-76)/48,0,1);
            float right=108*16+9;
            return Math.Clamp(Math.Min((x-left)/6,(right-x)/6),0,1);
        }
        float FloorWeight(float row,float x)
        {
            if(!eastGorge)return 1;
            float left=first+EastGorgeEdge(row+area.Y);
            return Math.Clamp((x-left)/6,0,1);
        }
        float Height(RockCourse rock,int row,int x)
        {
            float exposed=Math.Clamp(rock.Z(row),low,upper)-low;
            // The left ledge is one course above the gorge. The cave
            // bluff rises separately from that ledge.
            return FloorWeight(row,x)*(low+ShelfWeight(row,x)*exposed);
        }
        int top=Math.Max(0,-area.Y),bottom=Math.Min(h,20*16-area.Y);
        for(int x=Math.Max(0,first-area.X);x<Math.Min(w,last-area.X);x++)
        {
            var west=Edge(x+area.X);
            var east=Edge(Math.Min(x+1+area.X,last-1));
            // Keep native landings beneath the toe. Above it the long
            // rock is one course and should not contain internal walls.
            for(int y=top;y<bottom;y++)
            {
                if(y>=Math.Max(west.Toe,east.Toe) && (!eastGorge || x+area.X>101*16))break;
                int i=y*w+x;
                var tile=Tile(x,y);
                if(tile.Water || tile.Deck || tile.SurfaceZ.HasValue || tile.Material!=null || tile.Stair!=0 || IsRamp(i))continue;
                var cell=new BankCell(Height(west,y,x+area.X),Height(east,y,x+1+area.X),
                    Height(east,y+1,x+1+area.X),Height(west,y+1,x+area.X));
                traced.Remove(i);
                crossGrades.Remove(i);
                gradedCourses.Remove(i);
                face[i]=0;
                elevation[i]=(short)System.MathF.Floor(cell.Center);
                if(cell.A==cell.B && cell.A==cell.C && cell.A==cell.D)continue;
                face[i]=16;
                gradedCourses[i]=cell;
                float shelf=ShelfWeight(y+.5f,x+area.X+.5f);
                float lower=FloorWeight(y+.5f,x+area.X+.5f);
                quarryWalls.Add(i,shelf>0 && shelf<1 || lower>0 && lower<1);
            }
        }
    }
}
