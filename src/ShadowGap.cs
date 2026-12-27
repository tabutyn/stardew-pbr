namespace StardewPBR;

internal readonly record struct ShadowGap(float Bottom,float Top)
{
    internal ShadowGap[]? Higher {get;init;}=null;
    internal bool Exists=>Top>Bottom;
    internal int Count=>Exists?1+(Higher?.Length??0):0;
    internal ShadowGap At(int i)=>i==0?new(Bottom,Top):Higher![i-1];
    internal bool Contains(float z)=>Find(z,z).Exists;

    // The two endpoints must be in the same opening. A rail can occupy
    // space between two clear rays in a single overhead column.
    internal ShadowGap Find(float low,float high,bool includeEdges=false)
    {
        for(int i=0;i<Count;i++)
        {
            var gap=At(i);
            if(includeEdges?low>=gap.Bottom && high<=gap.Top:low>gap.Bottom && high<gap.Top)return gap;
        }
        return default;
    }

    internal ShadowGap Lift(float height)=>new(Bottom+height,Top+height)
        {Higher=Higher==null?null:Array.ConvertAll(Higher,gap=>gap.Lift(height))};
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
        var openings=new List<ShadowGap>();
        for(int column=0;column<heads.Length;column++)
        {
            for(int i=heads[column];i>=0;i=crossings[i].Next)
                marks.Add(crossings[i]);
            if(marks.Count>=4)gaps[column]=Between(marks,openings);
            marks.Clear();
        }
        return gaps;
    }

    static ShadowGap Between(List<Crossing> marks,List<ShadowGap> openings)
    {
        openings.Clear();
        marks.Sort(static (a,b)=>b.Height.CompareTo(a.Height));
        int occupied=0;
        float gapTop=float.NegativeInfinity;
        for(int i=0;i<marks.Count;)
        {
            var height=marks[i].Height;
            int change=marks[i++].Enter;
            while(i<marks.Count && MathF.Abs(marks[i].Height-height)<=.0001f)
                change+=marks[i++].Enter;
            if(change==0)continue;
            if(occupied==0 && change>0 && gapTop-height>.5f)
                openings.Add(new(height,gapTop));
            occupied+=change;
            if(occupied<0)return default;
            if(occupied==0)gapTop=height;
        }
        // An uncapped or degenerate column keeps the original shadow.
        if(occupied!=0 || openings.Count==0)return default;
        openings.Reverse();
        var first=openings[0];
        if(openings.Count==1)return first;
        var higher=new ShadowGap[openings.Count-1];
        openings.CopyTo(1,higher,0,higher.Length);
        return first with {Higher=higher};
    }
}
