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
