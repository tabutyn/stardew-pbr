namespace StardewPBR;

internal static class IslandWestLanding
{
    internal const int Left=16, Right=25, Top=32, Bottom=49, Inside=26, InnerBottom=54;

    // The sand path, timber treads and planted stone cheek are on three
    // different layers of the same native landing.
    internal static bool Matches(Func<int,int,int> ground,Func<int,int,int> rock,
        Func<int,int,int> planted)
    {
        for(int y=42;y<46;y++)
            if(ground(18,y)!=338 || ground(19,y)!=312)return false;
        for(int y=32;y<40;y++)
            if(rock(25,y)!=(y%2==0?391:416))return false;
        return ground(18,41)==227 && ground(19,41)==227 &&
            (rock(25,40),rock(25,41),rock(25,42),rock(25,43),rock(25,44))==(441,466,491,516,541) &&
            rock(16,46)==543 && rock(17,46)==544 &&
            (rock(Inside,41),rock(Inside,42),rock(Inside,43),rock(Inside,44))==(467,492,517,542) &&
            rock(Inside,53)==543 &&
            rock(21,44)==467 && rock(22,44)==467 && rock(23,44)==290 &&
            (planted(21,45),planted(22,45),planted(23,45),planted(23,46))==(1307,1308,1309,1341);
    }

    internal static bool Covers(int x,int y)=>y>=Top && (x>=Left && x<Right && y<Bottom ||
        x==Inside && y<InnerBottom);
}

internal sealed partial class Terrain
{
    void FitIslandWestLanding(Frame f)
    {
        const int low=WalkLevels.Rise, high=2*WalkLevels.Rise;
        const int tile=16;
        var area=f.Area;
        int first=IslandWestLanding.Left*tile;
        int last=IslandWestLanding.Right*tile;
        RockCourse CheekEdge(int x)
        {
            // The two cheeks turn independently and the eastern one has
            // its toe behind native shrub and boulder paint.
            bool east=x>=20*tile;
            int lip=(east?44:43)*tile-area.Y;
            int toe=(east?48:47)*tile-2-area.Y;
            int rim=f.Profiles?.Lip(x-area.X,lip-6,lip+5,lip)??lip;
            toe=Math.Max(toe,rim+high-low);
            return new(rim,toe,Math.Clamp(lip+high,rim+high,toe+low),high,low);
        }
        for(int x=Math.Max(0,first-area.X);x<Math.Min(w,last-area.X);x++)
        {
            int worldX=x+area.X;
            bool cheek=worldX<18*tile || worldX>=20*tile && worldX<24*tile;
            int turn=worldX<18*tile?18*tile:24*tile;
            RockCourse a=CheekEdge(worldX),b=CheekEdge(Math.Min(worldX+1,turn-1));
            int top=Math.Max(0,IslandWestLanding.Top*tile-area.Y);
            int bottom=Math.Min(h,IslandWestLanding.Bottom*tile-area.Y);
            for(int y=top;y<bottom;y++)
            {
                int i=y*w+x;
                if(!CanFit(x,y,i) || Tile(x,y).Stair!=0)continue;
                if(!cheek && worldX<20*tile && y+area.Y>=42*tile)continue;
                var cell=cheek?new BankCell(a.Z(y),b.Z(y),b.Z(y+1),a.Z(y+1)):
                    new BankCell(high,high,high,high);
                SetWestCell(i,cell);
            }
        }
        // Join both ledges at the inside of the return. Native brush
        // partially hides their join, but the upper wall and the foot
        // of the second course are still present in the map.
        int wing=IslandWestLanding.Inside*tile-area.X;
        if(wing<0 || wing+tile>w)return;
        RockCourse InnerEdge(int x,int lip,int toe,int upper,int lower)
        {
            int rim=f.Profiles?.Lip(x,lip-8,lip+5,lip)??lip;
            toe=Math.Max(toe,rim+upper-lower);
            return new(rim,toe,Math.Clamp(lip+upper,rim+upper,toe+lower),upper,lower);
        }
        for(int x=wing;x<wing+tile;x++)
        {
            int right=Math.Min(x+1,wing+tile-1);
            var a=InnerEdge(x,41*tile-area.Y,45*tile-4-area.Y,high+low,high);
            var b=InnerEdge(right,41*tile-area.Y,45*tile-4-area.Y,high+low,high);
            var c=InnerEdge(x,50*tile-area.Y,54*tile-4-area.Y,high,low);
            var d=InnerEdge(right,50*tile-area.Y,54*tile-4-area.Y,high,low);
            float Z(RockCourse upper,RockCourse lower,int y)=>upper.Z(y)+lower.Z(y)-high;
            for(int y=Math.Max(0,IslandWestLanding.Top*tile-area.Y);y<Math.Min(h,IslandWestLanding.InnerBottom*tile-area.Y);y++)
            {
                int i=y*w+x;
                if(CanFit(x,y,i))SetWestCell(i,new(Z(a,c,y),Z(b,d,y),Z(b,d,y+1),Z(a,c,y+1)));
            }
        }

        bool CanFit(int x,int y,int i)=>Tile(x,y) is {IslandWestLanding:true,Water:false,
            Deck:false,SurfaceZ:null,Material:null} && !IsRamp(i);
    }

    void SetWestCell(int i,BankCell cell)
    {
        traced.Remove(i);
        crossGrades.Remove(i);
        gradedCourses.Remove(i);
        face[i]=0;
        elevation[i]=(short)MathF.Floor(cell.Center);
        if(cell.A==cell.B && cell.B==cell.C && cell.C==cell.D)return;
        face[i]=16;
        gradedCourses[i]=cell;
    }
}
