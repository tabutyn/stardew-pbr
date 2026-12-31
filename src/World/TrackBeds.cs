namespace StardewPBR;

// A railway is a pair of consecutive native Back rows. Find the whole run
// once per map, including portions hidden by station art and tunnel mouths.
// A broken pair isn't permission to level a field on the far side of it.
internal sealed partial class TrackBeds
{
    internal readonly record struct Run(int Left,int End,int Row)
    {
        internal bool Contains(int x,int y)=>x>=Left && x<End && (uint)(y-Row)<2;
    }
    readonly List<Run> runs=new();
    internal IReadOnlyList<Run> Runs=>runs;

    internal static bool Sleeper(int top,int bottom)=>top switch
    {
        528 or 529 or 430 or 432 or 462=>bottom==top+25,
        579=>bottom==554,
        _=>false
    };

    internal static TrackBeds Measure(int width,int height,Func<int,int,int> back)
    {
        const int minimumPairs=16;
        var result=new TrackBeds();
        if(width<minimumPairs)return result;
        for(int y=0;y+1<height;y++)
        {
            int start=0;
            for(int x=0;x<=width;x++)
            {
                if(x<width && Sleeper(back(x,y),back(x,y+1)))continue;
                if(x-start>=minimumPairs)result.runs.Add(new(start,x,y));
                start=x+1;
            }
        }
        return result;
    }

    internal bool Contains(int x,int y)
    {
        foreach(var run in runs)if(run.Contains(x,y))return true;
        return false;
    }
}

internal sealed partial class TerrainSpriteMap
{
    TrackBeds? beds;
    internal TrackBeds Tracks=>beds??=TrackBeds.Read(this);
}
