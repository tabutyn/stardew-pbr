using System.Numerics;

namespace StardewPBR;

internal readonly record struct TerrainGuidePart(CliffEdge Edge,CliffLine Line);
internal readonly record struct TerrainGuideSegment(TerrainGuidePart Part,Vector2 A,Vector2 B,bool Exact=false);
internal static class GuideGeometry
{
    internal static float DistanceSquared(Vector2 point,Vector2 start,Vector2 end)=>
        Vector2.DistanceSquared(point,ClosestPoint(point,start,end));

    internal static Vector2 ClosestPoint(Vector2 point,Vector2 start,Vector2 end)
    {
        var delta=end-start;
        float length=delta.LengthSquared();
        if(length==0)return start;
        float t=Math.Clamp(Vector2.Dot(point-start,delta)/length,0,1);
        return start+delta*t;
    }
}
