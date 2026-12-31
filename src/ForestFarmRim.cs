namespace StardewPBR;

internal static class ForestFarmRim
{
    const int Tile=16;
    internal const int Left=73*Tile,Right=80*Tile,Bottom=8*Tile+8;
    static readonly int[] toes={76,76,84,100,108,116,124,124};
    static readonly int[] trailRows={5,5,6,7,7,8,8};

    // The native cliff uses a tree-overlay variant, a straight foot
    // reused in the diagonal, and a lower row painted over the stone.
    internal static bool Matches(Func<int,int,int> rock,Func<int,int,bool> walk)
    {
        return
            (rock(73,0),rock(73,1),rock(73,2),rock(73,3),rock(73,4))==(441,445,491,516,541) &&
            (rock(74,2),rock(74,3),rock(74,4),rock(75,3),rock(75,4),rock(75,5))==(324,514,539,489,514,541) &&
            (rock(76,4),rock(76,5),rock(76,6),rock(77,4),rock(77,5),rock(77,6))==(490,515,540,489,448,539) &&
            (rock(78,5),rock(78,6),rock(78,7),rock(79,5),rock(79,6),rock(79,7))==(490,515,540,315,340,365) &&
            (rock(80,6),rock(80,7),rock(80,8),rock(80,12))==(391,416,441,541) &&
            walk(72,4) && Enumerable.Range(0,trailRows.Length).All(i=>
                walk(Left/Tile+i,trailRows[i]) && !walk(Left/Tile+i,trailRows[i]-1));
    }

    internal static bool Covers(int x,int y)=>x>=Left/Tile && x<Right/Tile && y>=0 && y<Bottom/Tile+1;

    internal static int TrailEdge(int x)
    {
        int Row(int px)=>trailRows[Math.Clamp((px-Left)/Tile,0,trailRows.Length-1)];
        return Math.Min(Row(x-1),Row(x))*Tile;
    }

    internal static float Toe(int x)
    {
        int n=Math.Clamp(x-Left,0,Right-Left);
        if(n==Right-Left)return toes[^1];
        float t=n%Tile/(float)Tile;
        int segment=n/Tile;
        return toes[segment]+(toes[segment+1]-toes[segment])*t;
    }
}

internal sealed partial class Terrain
{
    void FitForestFarmRim(Frame frame)
    {
        var area=frame.Area;
        int first=Math.Max(0,ForestFarmRim.Left-area.X),last=Math.Min(w,ForestFarmRim.Right-area.X);
        int end=Math.Min(h,ForestFarmRim.Bottom-area.Y);
        const int upper=WalkLevels.Rise;
        var art=frame.Profiles;
        RockSection Edge(int x)
        {
            float plane=ForestFarmRim.Toe(x+area.X)-area.Y;
            int toe=(int)MathF.Ceiling(plane);
            int lip=(int)MathF.Floor(plane)-upper;
            if(art?.Trace(Math.Min(x,last-1),lip,toe,out var crest,out var foot)==true)
            {
                lip=Math.Clamp(crest,lip-5,lip+5);
                toe=Math.Clamp(foot,toe-6,toe+6);
            }
            // A stone lip can project over the trail, but the ground
            // underneath the walkable tiles must already be level.
            int limit=ForestFarmRim.TrailEdge(x+area.X)-area.Y;
            lip=Math.Min(lip,limit-upper);
            toe=Math.Clamp(toe,lip+upper,limit);
            return new(lip,toe,Math.Clamp(plane,lip+upper,toe),upper,0);
        }
        for(int x=first;x<last;x++)
        {
            var a=Edge(x);
            var b=Edge(x+1);
            for(int y=0;y<end;y++)
            {
                var tile=Tile(x,y);
                if(!tile.ForestFarmRim || tile.Water || tile.Deck || tile.SurfaceZ.HasValue || tile.Material!=null)continue;
                int i=y*w+x;
                if(IsRamp(i))continue;
                var cell=new BankCell(a.Z(y),b.Z(y),b.Z(y+1),a.Z(y+1));
                crossSlope.Remove(i);
                SetRockCourseCell(i,cell);
            }
        }
    }
}
