namespace StardewPBR;

internal readonly record struct ShadowGap(float Bottom,float Top)
{
    internal bool Exists=>Top>Bottom;
    internal bool Contains(float z)=>z>Bottom && z<Top;
    internal ShadowGap Lift(float height)=>new(Bottom+height,Top+height);
}

// Collect vertical crossings only for models that have stacked, closed
// solids. Sweeping the signed crossings merges overlapping pieces before
// considering the open space between them.
internal sealed class ShadowGaps
{
    readonly record struct Crossing(float Height,int Enter,int Next);

    readonly int[] heads;
    readonly List<Crossing> crossings=new();

    internal ShadowGaps(int columns)
    {
        heads=new int[columns];
        Array.Fill(heads,-1);
    }

    internal void Add(int column,float height,bool upper)
    {
        int next=heads[column];
        heads[column]=crossings.Count;
        crossings.Add(new(height,upper?1:-1,next));
    }

    internal ShadowGap[] Finish()
    {
        var gaps=new ShadowGap[heads.Length];
        var marks=new List<Crossing>();
        for(int column=0;column<heads.Length;column++)
        {
            for(int i=heads[column];i>=0;i=crossings[i].Next)
                marks.Add(crossings[i]);
            if(marks.Count>=4)gaps[column]=Between(marks);
            marks.Clear();
        }
        return gaps;
    }

    static ShadowGap Between(List<Crossing> marks)
    {
        marks.Sort(static (a,b)=>b.Height.CompareTo(a.Height));
        int occupied=0;
        float gapTop=float.NegativeInfinity;
        ShadowGap best=default;
        for(int i=0;i<marks.Count;)
        {
            var height=marks[i].Height;
            int change=marks[i++].Enter;
            while(i<marks.Count && MathF.Abs(marks[i].Height-height)<=.0001f)
                change+=marks[i++].Enter;
            if(change==0)continue;
            if(occupied==0 && change>0 && gapTop-height>Math.Max(.5f,best.Top-best.Bottom))
                best=new(height,gapTop);
            occupied+=change;
            if(occupied<0)return default;
            if(occupied==0)gapTop=height;
        }
        // An uncapped or degenerate column keeps the original shadow.
        return occupied==0?best:default;
    }
}
