namespace StardewPBR;

internal sealed class WoodlandCliffEnd
{
    internal const int Bottom=128;
    const int First=48;
    internal static readonly int[] Columns={39,42};
    readonly bool[] stone=new bool[(Bottom-First)*16];
    internal readonly int Left,Foot,Step;

    internal static bool Native(Func<int,int,int> rock,Func<int,int,int> floor)=>
        (rock(39,3),rock(39,4),rock(39,5),rock(39,6),rock(39,7))==(444,469,494,519,544) &&
        (rock(42,3),rock(42,4),rock(42,5),rock(42,6),rock(42,7))==(441,466,491,516,541) &&
        (floor(40,3),floor(41,3),floor(40,7),floor(41,7))==(562,563,227,227);

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var lines=new TerrainLineBuilder(survey);
        var oldSides=new HashSet<CliffEdge>();
        AddSide(true);
        AddSide(false);
        return survey.Keep(survey.Pins,Enumerable.Range(0,survey.Edges.Length)
            .Where(i=>!oldSides.Contains(survey.Edges[i])).ToArray()).AddSurvey(lines.Finish(survey:true),matchPaint:false);

        void AddSide(bool west)
        {
            int first=west?628:670,last=west?642:688;
            (int X,int Y)? Point(CliffLine role,int top,int bottom)=>
                survey.Stencils.Where(s=>s.Line==role)
                    .SelectMany(s=>new[]{(X:s.AX,Y:s.AY),(X:s.BX,Y:s.BY)})
                    .Where(p=>p.X>=first && p.X<last && p.Y>=top && p.Y<=bottom)
                    .OrderBy(p=>west?-p.X:p.X).Select(p=>(ValueTuple<int,int>?)p).FirstOrDefault();
            if(Point(CliffLine.Crest,55,70) is not { } crest ||
                Point(CliffLine.Toe,116,132) is not { } foot) return;

            var native=survey.NativeGuides.ToHashSet();
            foreach(var side in survey.Stencils)
                if(side.Line==CliffLine.Single && native.Contains(side.Edge) &&
                    Math.Min(side.AX,side.BX)>=first && Math.Max(side.AX,side.BX)<last &&
                    Math.Max(side.AY,side.BY)<=68)oldSides.Add(side.Edge);

            if(west)
            {
                lines.Rim((639,0),(638,16),(638,27),(639,32),(638,44),(637,52),(636,60),crest);
                lines.Edge(crest,(636,70),(635,83),(638,100),(635,111),foot);
            }
            else
            {
                lines.Rim((673,0),(673,16),(672,27),(672,32),(673,44),(674,51),(674,60),crest);
                lines.Edge(crest,(675,70),(676,85),(673,100),(676,119),foot);
            }
        }
    }

    internal WoodlandCliffEnd(int col,int localLeft,Func<int,int,byte> alpha)
    {
        Left=localLeft;
        Step=col==39?-1:1;
        Foot=Step<0?544:541;
        for(int y=First;y<Bottom;y++)
        for(int x=0;x<16;x++)
            stone[(y-First)*16+x]=alpha(x,y)>=128;
    }

    internal bool Opaque(int x,int row)=>row>=First && row<Bottom && stone[(row-First)*16+x];
}
