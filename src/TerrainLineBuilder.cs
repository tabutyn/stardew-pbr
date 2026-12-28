using System.Numerics;
using Point=System.ValueTuple<int,int>;

namespace StardewPBR;

// Build named outlines from connected source pixels. Keep the native
// map outlines and editable farm drawing on the same short handles.
internal sealed class TerrainLineBuilder
{
    readonly Dictionary<CliffEdge,float> guides=new();
    readonly List<CliffFront> fronts=new();
    readonly List<CliffEdge> single=new();
    readonly List<CliffEdge> crests=new();
    readonly List<CliffEdge> native=new();
    readonly List<GuideStencil> ink=new();

    readonly ILookup<(CliffLine,int),int>? contacts;

    internal TerrainLineBuilder(ElevationEdits? survey=null)
    {
        if(survey==null)return;
        contacts=survey.Stencils.Where(p=>p.Line!=CliffLine.Single)
            .SelectMany(p=>new[]{(p.Line,X:p.AX,Y:p.AY),(p.Line,X:p.BX,Y:p.BY)})
            .Distinct().ToLookup(p=>(p.Line,p.X),p=>p.Y);
    }

    internal void SurveyWall(Point[] top,Point[] bottom)=>Wall(
        Trace(top,CliffLine.Crest),Trace(bottom,CliffLine.Toe));

    IEnumerable<Point> Trace(Point[] path,CliffLine role)
    {
        // Accept only nearby measurements from this bank. Median
        // sampling bridges missing columns and rejects isolated chips.
        int start=path[0].Item1,end=path[^1].Item1;
        int[] rows=new int[end-start+1];
        int[] reference=new int[rows.Length];
        for(int j=1;j<path.Length;j++)
        {
            var (x0,y0)=path[j-1];
            var (x1,y1)=path[j];
            for(int x=x0;x<=x1;x++)
            {
                int row=y0+(int)MathF.Round((x-x0)*(y1-y0)/(float)(x1-x0));
                reference[x-start]=row;
                if(contacts!=null && x-start>=4 && end-x>=4)
                {
                    int limit=4,nearest=row;
                    foreach(int sample in contacts[(role,x)])
                    {
                        int d=Math.Abs(sample-row);
                        if(d>=limit)continue;
                        nearest=sample;
                        limit=d;
                    }
                    row=nearest;
                }
                rows[x-start]=row;
            }
        }
        int Step(int i)=>Math.Max(1,Math.Abs(reference[i]-reference[i-1]));
        var remaining=new int[rows.Length];
        for(int i=rows.Length-2;i>=0;i--)remaining[i]=remaining[i+1]+Step(i+1);

        yield return path[0];
        int previous=rows[0];
        for(int i=1;i<rows.Length-1;i++)
        {
            int a=rows[i-1],b=rows[i+1];
            int row=Math.Clamp(rows[i],Math.Min(a,b),Math.Max(a,b));
            // Only the reference course can permit a steep step.
            // Keep every point within reach of its fixed endpoint.
            int step=Step(i),reach=remaining[i];
            previous=Math.Clamp(row,Math.Max(previous-step,rows[^1]-reach),Math.Min(previous+step,rows[^1]+reach));
            yield return (start+i,previous);
        }
        yield return path[^1];
    }

    internal ElevationEdits Finish(bool survey=false)=>new(Array.Empty<HeightPin>(),guides.Keys.ToArray()){
        CliffGuideHeights=guides.Values.Select(z=>(float?)z).ToArray(),
        Fronts=fronts.ToArray(),SingleEdges=single.ToArray(),CrestEdges=crests.ToArray(),
        NativeGuides=survey?guides.Keys.ToArray():native.ToArray(),Stencils=ink.ToArray()
    };

    internal void Edge(params Point[] points)=>Outline(false,points);
    internal void Rim(params Point[] points)=>Outline(true,points);

    CliffEdge Reserve(CliffEdge edge,float level)
    {
        while(!guides.TryAdd(edge,level))edge=edge with {Y=edge.Y+1};
        return edge;
    }

    // Assign handles to short pieces so erasing or retracing one
    // portion leaves the rest intact. No implicit grid connectors.
    void Outline(bool crest,Point[] points)
    {
        int i=0;
        CliffEdge edge=default;
        foreach(var (a,b) in Samples(points))
        {
            if(i++%ElevationEdits.Cell==0)
            {
                edge=Reserve(new((int)MathF.Round(a.X/4f),(int)MathF.Round(a.Y/4f),
                    Math.Abs(b.X-a.X)>Math.Abs(b.Y-a.Y)),0);
                single.Add(edge);
                if(crest){crests.Add(edge);native.Add(edge);}
            }
            ink.Add(GuideStencil.At(new(edge,CliffLine.Single),a,b));
        }
    }

    internal void Wall(IEnumerable<Point> crest,IEnumerable<Point> ground)
    {
        var top=Columns(crest);
        var bottom=Columns(ground);
        foreach(int col in top.Select(g=>g.Key).Union(bottom.Select(g=>g.Key)))
        {
            float? t=top[col].Select(p=>(float?)(p.A.Y+p.B.Y)*.5f).Average();
            float? b=bottom[col].Select(p=>(float?)(p.A.Y+p.B.Y)*.5f).Average();
            float row=b??t!.Value;
            var edge=Reserve(new(col,(int)MathF.Round(row/4),true),row-(t??row));
            fronts.Add(new(edge,t,b,t.HasValue,b.HasValue));
            foreach(var pair in top[col])ink.Add(GuideStencil.At(new(edge,CliffLine.Crest),pair.A,pair.B));
            foreach(var pair in bottom[col])ink.Add(GuideStencil.At(new(edge,CliffLine.Toe),pair.A,pair.B));
        }

        static ILookup<int,(Vector2 A,Vector2 B)> Columns(IEnumerable<Point> points)=>
            Samples(points).ToLookup(p=>(int)MathF.Floor((p.A.X+p.B.X)/8));
    }

    static IEnumerable<(Vector2 A,Vector2 B)> Samples(IEnumerable<Point> points)
    {
        Vector2? previous=null;
        foreach(var (x,y) in points)
        {
            var b=new Vector2(x,y);
            if(previous is Vector2 a)
            {
                int n=(int)MathF.Max(MathF.Abs(b.X-a.X),MathF.Abs(b.Y-a.Y));
                var start=a;
                for(int i=1;i<=n;i++)
                {
                    var q=Vector2.Lerp(a,b,i/(float)n);
                    var end=new Vector2(MathF.Round(q.X),MathF.Round(q.Y));
                    yield return (start,end);
                    start=end;
                }
            }
            previous=b;
        }
    }
}
