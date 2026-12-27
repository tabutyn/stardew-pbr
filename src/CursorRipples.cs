using System.Numerics;

namespace StardewPBR;

// Owned by one scene's water. Only the game thread adds drops. Workers
// keep a snapshot of the expanding rings, even if the pointer moves again.
internal sealed class CursorRipples
{
    const double Lifetime=1.15;
    const float Radius=21;
    internal readonly record struct Drop(Vector3 Point,double Start);
    Drop[] drops=Array.Empty<Drop>();

    internal Field Update(Scene scene,Vector3? hit,double now)
    {
        if(drops.Length>0 && (now<drops[^1].Start || now-drops[^1].Start>=Lifetime))
            drops=Array.Empty<Drop>();
        if(hit is Vector3 p && Wet(scene,p))
        {
            bool moved=drops.Length==0 || Vector3.DistanceSquared(p,drops[^1].Point)>=9;
            double interval=moved ? .12 : .65;
            if(drops.Length==0 || now-drops[^1].Start>=interval)
            {
                int first=0;
                while(first<drops.Length && now-drops[first].Start>=Lifetime)first++;
                var next=new Drop[drops.Length-first+1];
                Array.Copy(drops,first,next,0,next.Length-1);
                next[^1]=new(p,now);
                drops=next;
            }
        }
        if(drops.Length==0)return default;
        var min=new Vector2(float.PositiveInfinity);
        var max=new Vector2(float.NegativeInfinity);
        foreach(var d in drops)
        {
            var center=new Vector2(d.Point.X,d.Point.Y);
            min=Vector2.Min(min,center);
            max=Vector2.Max(max,center);
        }
        var margin=new Vector2(Radius+2);
        return new(drops,now,min-margin,max+margin);
    }

    static bool Wet(Scene scene,Vector3 p)
    {
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y-p.Z);
        if((uint)x>=scene.W || (uint)y>=scene.H)return false;
        int i=y*scene.W+x;
        return MathF.Abs(scene.Height[i]-p.Z)<.01f && scene.Water?.Receiver(i)==true;
    }

    internal readonly record struct Field(Drop[]? Drops,double Now,Vector2 Min,Vector2 Max)
    {
        internal bool Active=>Drops!=null;
        internal float Wave(Scene scene,Vector3 p)
        {
            if(Drops==null || p.X<Min.X || p.Y<Min.Y || p.X>Max.X || p.Y>Max.Y || !Wet(scene,p))return 0;
            float height=0;
            foreach(var drop in Drops)
            {
                float age=(float)((Now-drop.Start)/Lifetime);
                if(age>=1 || MathF.Abs(p.Z-drop.Point.Z)>.01f)continue;
                float distance=Vector3.Distance(p,drop.Point);
                float offset=distance-(1+age*Radius);
                if(offset is < -3 or > 1.25f)continue;
                // Stop at a headland or a narrow strip between pools.
                int steps=(int)MathF.Ceiling(distance);
                int j=1;
                for(;j<steps;j++)
                    if(!Wet(scene,Vector3.Lerp(drop.Point,p,(float)j/steps)))break;
                if(j<steps)continue;
                float crest=MathF.Max(0,1-MathF.Abs(offset)*.8f);
                float trough=MathF.Max(0,1-MathF.Abs(offset+1.7f)*.8f);
                height+=(crest-.65f*trough)*(1-age);
            }
            return Math.Clamp(height,-1,1);
        }
    }
}
