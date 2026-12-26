namespace StardewPBR;

internal static class IslandSandCrossing
{
    internal const int Left=35,Right=45,Top=23,Bottom=38;
    const int West=37*16,Center=39*16,East=43*16;

    // These tiles form one sand route between the dig-site approach and
    // the bridge. Require the authored junction and the open crosswalk.
    internal static bool Native(Func<int,int,int> sand,Func<int,int,bool> walkable)
    {
        if((sand(37,28),sand(38,28),sand(39,28),sand(40,28),sand(41,28),sand(42,28),sand(43,28))!=
            (66,65,67,39,64,66,98) ||
           (sand(38,32),sand(39,32),sand(41,32),sand(43,32))!=(72,99,96,72))return false;
        for(int x=35;x<=44;x++)
            if(!walkable(x,28) || !walkable(x,29))return false;
        return true;
    }

    internal static bool Ground(int x,int y,int tile)=>x>=Left && x<Right && y>=Top && y<Bottom &&
        tile is >=33 and <=39 or >=64 and <=67 or 72 or >=96 and <=99 or 103 or
            >=128 and <=131 or 173 or >=205 and <=207 or >=237 and <=240 or 273;

    internal static bool TurnTile(int x,int y)=>x==43 && y==40;
    internal static bool TurnRow(int x,int y)=>y==40*16 && TurnTile(x/16,y/16);

    internal static int Level(int x)=>x<West?180:x<Center?120:x<East?60:120;

    static float Ease(float t)
    {
        t=Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    internal static float Height(int x,int row,int level)
    {
        // Spread the height changes across the painted sand and ease
        // into both rock returns without reversing a projected row.
        float Step(int boundary)=>Ease((x-boundary+32)/64f);
        float crossing=180-60*(Step(West)+Step(Center)-Step(East));
        float fromEnd=Math.Min(row-Top*16,Bottom*16-row);
        return level+(crossing-level)*Ease(fromEnd/64);
    }
}

internal sealed partial class Terrain
{
    void FitIslandSandCrossing(MapWindow area)
    {
        int first=Math.Max(0,IslandSandCrossing.Left*16-area.X);
        int last=Math.Min(w,IslandSandCrossing.Right*16-area.X);
        int top=Math.Max(0,IslandSandCrossing.Top*16-area.Y);
        int bottom=Math.Min(h,IslandSandCrossing.Bottom*16-area.Y);
        for(int y=top;y<bottom;y++)
        for(int x=first;x<last;x++)
        {
            int i=y*w+x,u=x+area.X,v=y+area.Y;
            int level=IslandSandCrossing.Level(u);
            if(face[i]!=0 || elevation[i]!=level || !Tile(x,y).IslandSandCrossing)continue;
            float a=IslandSandCrossing.Height(u,v,level),b=IslandSandCrossing.Height(u+1,v,level);
            float c=IslandSandCrossing.Height(u+1,v+1,level),d=IslandSandCrossing.Height(u,v+1,level);
            if(a==level && b==level && c==level && d==level)continue;
            var grade=new BankCell(a,b,c,d);
            crossGrades[i]=grade;
            face[i]=15;
            elevation[i]=(short)MathF.Floor(grade.Center);
        }
    }
}
