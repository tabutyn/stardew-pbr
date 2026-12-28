namespace StardewPBR;

// The north lane is between two courses. The Town atlas paints its
// trees in front of both courses, sometimes replacing a collision cell.
internal static class TownCliffCourses
{
    internal readonly record struct Band(int Left,int Right,int Top,int Bottom,int Base,int Foot);

    internal static readonly Band NorthUpper=new(40*16,58*16,0,48,TownTerraces.Terrace,2);
    internal static readonly Band NorthLower=new(40*16,58*16,48,144,0,8);
    internal static readonly Band South=new(56*16,60*16,748,850,0,50);
    internal static readonly Band Maze=new(28*16,33*16,91,161,0,9);

    internal static bool NorthSite(Func<int,int,int> rock)=>
        (rock(40,2),rock(42,2),rock(45,1),rock(45,2),rock(56,2),rock(57,2),rock(42,8),rock(57,8))==
        (541,543,448,542,543,442,396,542);

    internal static bool SouthSite(Func<int,int,int> rock)=>
        (rock(55,48),rock(57,48),rock(57,49),rock(57,50),rock(58,50),rock(59,48))==
        (296,492,448,542,543,299);

    internal static bool MazeSite(Func<int,int,int> rock,Func<int,int,int> canopy)=>
        (rock(28,9),rock(30,9),rock(31,8),rock(31,9),rock(32,9),canopy(30,6),canopy(31,6))==
        (540,543,448,542,442,468,467);

    internal static bool SouthShort(int x,int y)=>y==South.Foot && x is 57 or 58;
    internal static bool MazeColumn(int x,int y)=>y==Maze.Foot && x>=28 && x<33;

    internal static float Axis(Band band,int foot,float x)
    {
        float u=x-MathF.Floor(x/16)*16;
        if(band==South)
        {
            // The short art lies in a notch in the longer retaining
            // wall. Join to the measured wall on either side.
            float join=Math.Clamp(Math.Min(x-band.Left,band.Right-x)/16,0,1);
            join=join*join*(3-2*join);
            var (lip,toe)=TownTerraces.Course(x);
            return (lip+TownTerraces.Terrace+toe)*.5f*(1-join)+817*join;
        }
        return CliffArt.Edge(foot,(band.Foot+1)*16,u)+band.Base;
    }
}

internal sealed partial class Terrain
{
    void FitTownCliffCourses(Frame frame)
    {
        if(frame.Profiles?.TownCliffs is not { Count:>0 } courses)return;
        var area=frame.Area;
        foreach(var (band,relief,feet) in courses)
        {
            int left=Math.Max(band.Left,area.X),right=Math.Min(band.Right,area.X+w);
            int top=Math.Max(band.Top,area.Y),bottom=Math.Min(band.Bottom,area.Y+h);
            if(left>=right || top>=bottom)continue;
            float Axis(float at)
            {
                int frame=Math.Clamp((int)(at-band.Left)/16,0,feet.Length-1);
                return TownCliffCourses.Axis(band,feet[frame],at);
            }
            int low=band.Base,high=low+TownTerraces.Terrace;
            var planes=new CliffPlane[right-left+1];
            for(int col=left;col<=right;col++)
                planes[col-left]=new((Axis(col-1.5f)+2*Axis(col-.5f)+2*Axis(col+.5f)+Axis(col+1.5f))/6,low,high);
            for(int row=top;row<bottom;row++)
            for(int col=left;col<right;col++)
            {
                int x=col-area.X,y=row-area.Y,i=y*w+x;
                if(!HilltopDry(Tile(x,y)) || Bank(i) || IsRamp(i) || CoastAt(x,y)!=null)continue;
                float Height(int u,int v)
                {
                    float z=planes[col-left+u].Height(row+v);
                    int localX=col+u-band.Left,localY=row+v-band.Top;
                    if(localX==0 || localX==band.Right-band.Left)return z;
                    float rim=Math.Clamp(Math.Min(z-low,high-z)/6,0,1);
                    return Math.Clamp(z+relief.Depth(localX,localY)*rim,low,high);
                }
                var west=planes[col-left];
                var east=planes[col-left+1];
                SetHilltopCell(x,y,new(Height(0,0),Height(1,0),Height(1,1),Height(0,1)),
                    west.Height(row)>west.Height(row+1) || east.Height(row)>east.Height(row+1));
            }
        }
    }
}
