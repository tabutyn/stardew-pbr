using System.Numerics;

namespace StardewPBR;

internal static class CrestSketch
{
    internal static Dictionary<CliffEdge,float> Trace(IReadOnlyList<Vector2> points,float height,
        TerrainGuideInk guides,IReadOnlySet<CliffEdge> existing)
    {
        var added=new Dictionary<CliffEdge,float>();
        if(points.Count<2)return added;
        const int cell=ElevationEdits.Cell;
        var anchors=new TerrainCrestAnchor?[points.Count];
        for(int i=0;i<points.Count;i++)anchors[i]=guides.NearestCrest(points[i]);

        // A bridge takes its datum from the outlines it touches. An
        // unattached stroke uses the selected height through its length.
        var levels=new float[points.Count];
        int last=-1;
        for(int i=0;i<anchors.Length;i++)
        {
            if(anchors[i] is not { } anchor)continue;
            if(last<0)
            {
                for(int j=0;j<=i;j++)
                {
                    float t=i==0?1:j/(float)i;
                    levels[j]=height+(anchor.Height-height)*t;
                }
            }
            else
                for(int j=last+1;j<=i;j++)
                    levels[j]=levels[last]+(anchor.Height-levels[last])*(j-last)/(i-last);
            last=i;
        }
        if(last<0)Array.Fill(levels,height);
        else
            for(int j=last+1;j<levels.Length;j++)
                levels[j]=levels[last]+(height-levels[last])*(j-last)/(levels.Length-1-last);

        var prior=Vertex(0);
        for(int i=1;i<points.Count;i++)
        {
            var next=Vertex(i);
            foreach(var edge in CliffEdge.Trace(prior,next))
                if(!existing.Contains(edge))added.TryAdd(edge,(levels[i-1]+levels[i])*.5f);
            prior=next;
        }
        return added;

        (int X,int Y) Vertex(int i)=>anchors[i]?.Vertex??
            ((int)MathF.Round(points[i].X/cell),(int)MathF.Round((points[i].Y+levels[i])/cell));
    }

    // Closed stitched outlines define the high side at every angle.
    // A ray along a cell row crosses one vertical edge per in/out change.
    internal static Dictionary<CliffEdge,bool> Orient(ElevationEdits outline)
    {
        var result=new Dictionary<CliffEdge,bool>();
        if(outline.CrestEdges.Length==0)return result;
        var crossings=outline.Edges.Where(edge=>!edge.AlongX).ToLookup(edge=>edge.Y,edge=>edge.X);
        foreach(var edge in outline.CrestEdges)
        {
            var (x,y)=edge.Across;
            bool other=Inside(x,y),positive=Inside(edge.X,edge.Y);
            if(other!=positive)result[edge]=positive;
        }
        return result;

        bool Inside(int x,int y)=>(crossings[y].Count(wall=>wall<=x)&1)!=0;
    }
}
