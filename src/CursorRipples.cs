using System.Numerics;

namespace StardewPBR;

// One immutable snapshot per water update. The worker sees the same
// swept path even if the cursor moves again during a lighting pass.
internal sealed class CursorRipples
{
    const double Lifetime=1.15;
    const float Radius=21;
    const int Capacity=48;
    internal readonly record struct Drop(Vector3 Point,double Start,Vector3 Delta,double Duration,
        float InverseLengthSquared,bool Joined);
    Drop[] drops=Array.Empty<Drop>();
    double? lastWet;

    internal Field Update(Scene scene,Vector3? hit,double now)
    {
        if(drops.Length>0 && (now<drops[^1].Start || now-drops[^1].Start>=Lifetime))
        {
            drops=Array.Empty<Drop>();
            lastWet=null;
        }
        if(hit is Vector3 p && Wet(scene,p))
        {
            var previous=drops.Length==0?default:drops[^1];
            var delta=p-previous.Point;
            double elapsed=now-previous.Start;
            float distance2=delta.LengthSquared();
            bool moving=distance2>=.25f;
            if(lastWet==null || (moving ? elapsed>=.025 || distance2>=4 : elapsed>=.65))
            {
                bool sweep=moving && lastWet.HasValue && now-lastWet.Value is >=0 and <=.25 &&
                    distance2<=96*96 && MathF.Abs(delta.Z)<.01f && Connected(scene,previous.Point,p);
                // Start a new push after hovering. The old expanding ring
                // must keep travelling independently of the new stroke.
                bool join=sweep && elapsed<=.16;
                double duration=join?elapsed:sweep?now-lastWet.GetValueOrDefault():0;
                int first=Math.Max(0,drops.Length-Capacity+1);
                while(first<drops.Length && now-drops[first].Start>=Lifetime)first++;
                var next=new Drop[drops.Length-first+1];
                Array.Copy(drops,first,next,0,next.Length-1);
                next[^1]=new(p,now,sweep?delta:default,duration,sweep?1/distance2:0,join);
                drops=next;
            }
            lastWet=now;
        }
        else lastWet=null;
        if(drops.Length==0)return default;
        var min=new Vector2(float.PositiveInfinity);
        var max=new Vector2(float.NegativeInfinity);
        foreach(var d in drops)
        {
            var end=new Vector2(d.Point.X,d.Point.Y);
            var start=end-new Vector2(d.Delta.X,d.Delta.Y);
            min=Vector2.Min(min,Vector2.Min(start,end));
            max=Vector2.Max(max,Vector2.Max(start,end));
        }
        var margin=new Vector2(Radius+3);
        return new(drops,now,min-margin,max+margin);
    }

    static bool Wet(Scene scene,Vector3 p)
    {
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y-p.Z);
        if((uint)x>=scene.W || (uint)y>=scene.H)return false;
        int i=y*scene.W+x;
        return MathF.Abs(scene.Height[i]-p.Z)<.01f && scene.Water?.Receiver(i)==true;
    }

    static bool Connected(Scene scene,Vector3 a,Vector3 b)
    {
        int steps=(int)MathF.Ceiling(2*Vector3.Distance(a,b));
        for(int j=1;j<steps;j++)
            if(!Wet(scene,Vector3.Lerp(a,b,(float)j/steps)))return false;
        return true;
    }

    internal readonly record struct Field(Drop[]? Drops,double Now,Vector2 Min,Vector2 Max)
    {
        internal bool Active=>Drops!=null;
        static float Profile(float offset)
        {
            float t=MathF.Max(0,1-MathF.Abs(offset)*.72f);
            return t*t*(3-2*t);
        }

        internal float Wave(Scene scene,Vector3 p)
        {
            if(Drops==null || p.X<Min.X || p.Y<Min.Y || p.X>Max.X || p.Y>Max.Y || !Wet(scene,p))return 0;
            float height=0,best=float.PositiveInfinity;
            Vector3 source=default;
            double time=0;
            for(int i=0;i<Drops.Length;i++)
            {
                // Project onto the entire stroke, interpolating both the
                // pressure point and its emission time. Adjacent segments
                // share one crest, including at corners and slow turns.
                ref readonly var d=ref Drops[i];
                if(MathF.Abs(p.Z-d.Point.Z)<.01f && Now-d.Start<Lifetime)
                {
                    float t=Math.Clamp(Vector3.Dot(d.Point-p,d.Delta)*d.InverseLengthSquared,0,1);
                    var q=d.Point-t*d.Delta;
                    float distance2=Vector3.DistanceSquared(p,q);
                    if(distance2<=best)
                    {
                        best=distance2;
                        source=q;
                        time=d.Start-t*d.Duration;
                    }
                }
                if(i+1<Drops.Length && Drops[i+1].Joined)continue;
                float age=(float)((Now-time)/Lifetime);
                float offset=MathF.Sqrt(best)-(1+age*Radius);
                best=float.PositiveInfinity;
                if(age>=1 || offset is < -3.2f or > 1.4f || !Connected(scene,source,p))continue;
                height+=(Profile(offset)-.65f*Profile(offset+1.8f))*(1-age);
            }
            return Math.Clamp(height,-1,1);
        }
    }
}
