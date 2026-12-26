namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly Dictionary<int,bool> quarryWalls=new();
    internal bool QuarryWall(int i)=>quarryWalls.ContainsKey(i);
    internal bool QuarryReturn(int i)=>quarryWalls.GetValueOrDefault(i);

    readonly record struct QuarryCourse(int Lip,int Toe,float Main,int Upper,int Lower)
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

    void FitQuarryRim(Frame f)
    {
        const int first=100*16,last=109*16,low=WalkLevels.Rise,upper=3*WalkLevels.Rise;
        var area=f.Area;
        var art=f.Profiles;
        QuarryCourse Edge(int x)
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
        float SideWeight(float row,float x)
        {
            float worldRow=row+area.Y;
            // The two northwestern side tiles lead into the wider
            // shelf. The opposite lip stays beside the quarry sand.
            float left=104*16-39*System.Math.Clamp((worldRow-76)/48,0,1);
            float right=108*16+9;
            return System.Math.Clamp(System.MathF.Min((x-left)/6,(right-x)/6),0,1);
        }
        float Height(QuarryCourse rock,int row,int x)=>
            low+SideWeight(row,x)*(System.Math.Clamp(rock.Z(row),low,upper)-low);
        int top=Math.Max(0,-area.Y),bottom=Math.Min(h,20*16-area.Y);
        for(int x=Math.Max(0,first-area.X);x<Math.Min(w,last-area.X);x++)
        {
            var west=Edge(x+area.X);
            var east=Edge(Math.Min(x+1+area.X,last-1));
            // Keep native landings beneath the toe. Above it the long
            // rock is one course and should not contain internal walls.
            for(int y=top;y<bottom;y++)
            {
                if(y>=Math.Max(west.Toe,east.Toe))break;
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
                float side=SideWeight(y+.5f,x+area.X+.5f);
                quarryWalls.Add(i,side>0 && side<1);
            }
        }
    }
}
