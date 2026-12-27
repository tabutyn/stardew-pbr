using System.Numerics;

namespace StardewPBR;

internal readonly record struct TerrainStrokeBounds(Vector2 Min,Vector2 Max)
{
    internal bool Contains(Vector2 point)=>point.X>=Min.X && point.Y>=Min.Y &&
        point.X<=Max.X && point.Y<=Max.Y;

    internal TerrainStrokeBounds Intersect(TerrainStrokeBounds other)=>
        new(Vector2.Max(Min,other.Min),Vector2.Min(Max,other.Max));

    // Keep the actual entry and exit contacts. Clamping each mouse sample
    // would draw along the top border while the pointer is outside it.
    internal bool Clip(Vector2 from,Vector2 to,out Vector2 start,out Vector2 end)
    {
        start=end=default;
        if(Min.X>Max.X || Min.Y>Max.Y)return false;
        if(Contains(from) && Contains(to)){start=from;end=to;return true;}
        var delta=to-from;
        float first=0,last=1;
        if(!Axis(from.X,delta.X,Min.X,Max.X) || !Axis(from.Y,delta.Y,Min.Y,Max.Y))return false;
        start=Vector2.Clamp(from+delta*first,Min,Max);
        end=Vector2.Clamp(from+delta*last,Min,Max);
        return true;

        bool Axis(float origin,float motion,float minimum,float maximum)
        {
            if(motion==0)return origin>=minimum && origin<=maximum;
            float a=(minimum-origin)/motion,b=(maximum-origin)/motion;
            first=Math.Max(first,Math.Min(a,b));
            last=Math.Min(last,Math.Max(a,b));
            return first<=last;
        }
    }
}
