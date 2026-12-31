namespace StardewPBR;

internal static class BeachFarmWalk
{
    const int Left=40,Right=42,Top=11,Bottom=16;
    static readonly GroundRamp Flight=new(Left*16,Right*16,Top*16+GroundRamp.CapInset,Bottom*16,WalkLevels.Rise,0,0,0)
        {High=WalkLevels.Rise*.8f};

    internal static WalkLevels.Plan? Measure(int width,int height,Func<int,int,int> board,
        Func<int,int,int> ground,Func<int,int,int> sand,Func<int,int,int> rock,Func<int,int,bool> dry)
    {
        // The boat side and the upper grove use different atlases. Match
        // the boards, sand apron and both stone feet before splitting them.
        if(width<=Right || height<=Bottom ||
            (board(Left,Top),board(Left+1,Top))!=(736,737) ||
            (ground(Left,Top+1),ground(Left+1,Top+1),ground(Left,Top+2),ground(Left+1,Top+2))!=(338,339,339,338) ||
            (board(Left,Top+3),board(Left+1,Top+3))!=(768,768) ||
            (sand(Left,Top+4),sand(Left+1,Top+4),sand(Left,Bottom),sand(Left+1,Bottom))!=(76,76,39,39) ||
            (rock(Left-1,Bottom),rock(Right,Bottom))!=(544,541))
            return null;

        var regions=new int[width*height];
        for(int i=0;i<regions.Length;i++)regions[i]=dry(i%width,i/width)?0:-1;
        var links=new List<(int Upper,int Lower)>();
        for(int x=Left;x<Right;x++)
        {
            for(int y=Top-1;y<=Bottom;y++)
                if(regions[y*width+x]!=0)return null;
            for(int y=Top;y<Bottom;y++)regions[y*width+x]=-1;
            links.Add(((Top-1)*width+x,Bottom*width+x));
        }
        var levels=WalkLevels.Resolve(regions,width,links,WalkLevels.Rise);
        if(links.Any(link=>levels[link.Upper]!=WalkLevels.Rise || levels[link.Lower]!=0))return null;
        var grades=new Dictionary<int,WalkLevels.Grade>();
        const int step=WalkLevels.Rise/(Bottom-Top);
        for(int y=Top;y<Bottom;y++)
        for(int x=Left;x<Right;x++)
        {
            int z=WalkLevels.Rise-(y-Top)*step;
            grades[y*width+x]=new((short)z,(short)(z-step));
        }
        return new(levels,grades,new[]{new WalkLevels.NativeStair(Flight,31)});
    }
}
