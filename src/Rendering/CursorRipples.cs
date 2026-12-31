using System.Numerics;

namespace StardewPBR;

// One immutable snapshot per water update. The worker sees the same
// swept path even if the cursor moves again during a lighting pass.
internal sealed class CursorRipples
{
    // Retain the speed of the original front. Carry it farther before
    // fading so a sweep in the channel can reach both banks.
    const double Lifetime=1.61;
    const float Radius=29.4f;
    internal const float Amplitude=1.25f;
    const int Capacity=48; // one bit per segment in a water tile
    const float TileSize=16;
    internal readonly record struct Drop(Vector3 Point,double Start,Vector3 Delta,double Duration,
        float InverseLengthSquared,int Stroke);
    Field current;
    double? lastWet;
    Vector3? wetPoint;
    Vector2? lastPointer;

    internal Field Update(Scene scene,Vector3? hit,double now,Vector2? pointer=null)
    {
        // World-space picks can move when the camera eases or the water
        // surface settles. Neither should create another pressure source.
        bool moved=pointer==null || lastPointer is { } recent && recent!=pointer;
        lastPointer=pointer;
        var drops=current.Drops??Array.Empty<Drop>();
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
            bool changed=wetPoint is not { } last || last!=p;
            if(moved && changed && (drops.Length==0 || lastWet==null ||
                distance2>=.25f && (elapsed>=.025 || distance2>=4)))
            {
                bool sweep=drops.Length!=0 && distance2>=.25f && lastWet.HasValue && now-lastWet.Value is >=0 and <=.25 &&
                    distance2<=96*96 && MathF.Abs(delta.Z)<.01f && Connected(scene,previous.Point,p);
                // Start a new push after hovering. The old expanding ring
                // must keep travelling independently of the new stroke.
                bool join=sweep && elapsed<=.16;
                double duration=join?elapsed:sweep?now-lastWet.GetValueOrDefault():0;
                int first=Math.Max(0,drops.Length-Capacity+1);
                while(first<drops.Length && now-drops[first].Start>=Lifetime)first++;
                var next=new Drop[drops.Length-first+1];
                Array.Copy(drops,first,next,0,next.Length-1);
                next[^1]=new(p,now,sweep?delta:default,duration,sweep?1/distance2:0,
                    join?previous.Stroke:previous.Stroke+1);
                drops=next;
            }
            wetPoint=p;
            lastWet=now;
        }
        else
        {
            wetPoint=null;
            lastWet=null;
        }
        if(drops.Length==0)return current=default;
        if(current.Drops==drops)return current with {Now=now};
        return current=Index(drops,now);
    }

    // Restrict projection to segments that can reach the sample even
    // at maximum expansion. Reuse the index while the wave travels.
    static Field Index(Drop[] drops,double now)
    {
        var min=new Vector2(float.PositiveInfinity);
        var max=new Vector2(float.NegativeInfinity);
        foreach(var d in drops)
        {
            var end=new Vector2(d.Point.X,d.Point.Y);
            var start=end-new Vector2(d.Delta.X,d.Delta.Y);
            min=Vector2.Min(min,Vector2.Min(start,end));
            max=Vector2.Max(max,Vector2.Max(start,end));
        }
        var margin=new Vector2(Radius+6);
        min-=margin;
        max+=margin;
        if(drops.Length<5)return new(drops,now,min,max,null,0);
        int stride=1+(int)((max.X-min.X)/TileSize);
        var nearby=new ulong[stride*(1+(int)((max.Y-min.Y)/TileSize))];
        for(int i=0;i<drops.Length;i++)
        {
            ref readonly var d=ref drops[i];
            var end=new Vector2(d.Point.X,d.Point.Y);
            var start=end-new Vector2(d.Delta.X,d.Delta.Y);
            var lo=(Vector2.Min(start,end)-margin-min)/TileSize;
            var hi=(Vector2.Max(start,end)+margin-min)/TileSize;
            for(int y=(int)lo.Y;y<=(int)hi.Y;y++)
            for(int x=(int)lo.X;x<=(int)hi.X;x++)
                nearby[y*stride+x]|=1UL<<i;
        }
        return new(drops,now,min,max,nearby,stride);
    }

    internal static bool Wet(Scene scene,Vector3 p)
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

    internal readonly record struct Field(Drop[]? Drops,double Now,Vector2 Min,Vector2 Max,ulong[]? Nearby,int Stride)
    {
        internal bool Active=>Drops!=null;
        internal float Tide {get;init;}=0;
        // Stardew scrolls one 64-pixel water tile per cycle. A tide is
        // independent of pointer motion and cannot start a cursor stroke.
        internal Field AtSea(Scene scene,float position)=>this with {
            Tide=scene.Frame.World.BeachTide ? .23f*(1-MathF.Cos(MathF.Tau*position/64)) : 0
        };

        internal Field WithImpact(Scene scene,double seconds)
        {
            var result=this;
            for(var fall=scene.Frame.World.Fall;fall!=null;fall=fall.Next)
                if(fall.Impact(scene,out var west,out var east))result=result.ImpactLine(west,east,seconds);
            return result;
        }

        Field ImpactLine(Vector3 west,Vector3 east,double seconds)
        {
            const double period=.425;
            int count=Drops?.Length??0;
            var combined=new Drop[count+4];
            Drops?.CopyTo(combined,0);
            var delta=east-west;
            double latest=Math.Floor(seconds/period)*period;
            for(int k=0;k<4;k++)
                combined[count+k]=new(east,latest-(3-k)*period,delta,0,1/delta.LengthSquared(),-1-k);
            return Index(combined,seconds) with {Tide=Tide};
        }
        // Smooth shoulders on both sides of the travelling crest. The
        // recovery behind it is wider than the initial displacement.
        static float Profile(float offset,float width)
        {
            float t=MathF.Max(0,1-MathF.Abs(offset)/width);
            return t*t*(3-2*t);
        }

        // The same displaced corners drive the game reflection and
        // the physical mesh in orbit. Pin the perimeter at rest
        // so adjacent decks and bank texels can never move with the water.
        internal float Lift(Scene scene,Vector3 vertex)
        {
            if(!Active || vertex.X<Min.X || vertex.X>Max.X || vertex.Y<Min.Y || vertex.Y>Max.Y)return 0;
            int x=(int)vertex.X,y=(int)(vertex.Y-vertex.Z);
            if(x<=0 || y<=0 || x>=scene.W || y>=scene.H)return 0;
            int i=x+y*scene.W;
            float edge=scene.Water!.Freedom(i);
            return edge==0 ? 0 : Amplitude*edge*Wave(scene,vertex);
        }

        // A shoreline knot can be halfway along an edge of the next
        // panel. Its height must interpolate the same two grid vertices.
        internal float At(Scene scene,Vector3 p)
        {
            Vector3 a=new(MathF.Floor(p.X),MathF.Floor(p.Y),p.Z);
            float x=p.X-a.X,y=p.Y-a.Y;
            float l=Lift(scene,a);
            if(x!=0)l+=(Lift(scene,a+Vector3.UnitX)-l)*x;
            if(y==0)return l;
            a.Y++;
            float r=Lift(scene,a);
            if(x!=0)r+=(Lift(scene,a+Vector3.UnitX)-r)*x;
            return l+(r-l)*y;
        }

        internal bool Reaches(Vector3 lo,Vector3 hi)
        {
            if(hi.X<Min.X || lo.X>Max.X || hi.Y<Min.Y || lo.Y>Max.Y)return false;
            if(Nearby==null || hi.X-lo.X>TileSize || hi.Y-lo.Y>TileSize)return true;
            int x=(int)((MathF.Max(lo.X,Min.X)-Min.X)/TileSize);
            int y=(int)((MathF.Max(lo.Y,Min.Y)-Min.Y)/TileSize);
            int u=(int)((MathF.Min(hi.X,Max.X)-Min.X)/TileSize);
            int v=(int)((MathF.Min(hi.Y,Max.Y)-Min.Y)/TileSize);
            return (Nearby[y*Stride+x]|Nearby[v*Stride+x]|Nearby[y*Stride+u]|Nearby[v*Stride+u])!=0;
        }

        // Refine the middle of an active water cell without adding any
        // vertices to the shared edges. A crest can pass between the four
        // corners. Splitting along a fixed diagonal would flatten that crest.
        internal (float Rise,Vector2 Tilt) Surface(Scene scene,Vector3 corner)
        {
            float a=Lift(scene,corner),b=Lift(scene,corner+Vector3.UnitX);
            float c=Lift(scene,corner+new Vector3(1,1,0)),d=Lift(scene,corner+Vector3.UnitY);
            if(a==0 && b==0 && c==0 && d==0)return default;
            return (Center(scene,corner),new Vector2(a+d-b-c,a+b-c-d)*.5f);
        }

        internal float Center(Scene scene,Vector3 corner)
        {
            int x=(int)corner.X,y=(int)(corner.Y-corner.Z);
            var mid=corner+new Vector3(.5f,.5f,0);
            int w=scene.W;
            float Edge(int u,int v)=>u<=0 || u>=w || v<=0 || v>=scene.H ? 0 : scene.Water!.Freedom(v*w+u);
            float fade=.25f*(Edge(x,y)+Edge(x+1,y)+Edge(x+1,y+1)+Edge(x,y+1));
            return fade*Amplitude*Wave(scene,mid);
        }

        internal float Wave(Scene scene,Vector3 p)
        {
            if(Drops==null || p.X<Min.X || p.Y<Min.Y || p.X>Max.X || p.Y>Max.Y)return 0;
            ulong bits=Nearby==null?(1UL<<Drops.Length)-1:
                Nearby[(int)((p.Y-Min.Y)/TileSize)*Stride+(int)((p.X-Min.X)/TileSize)];
            if(bits==0 || !Wet(scene,p))return 0;
            float crest=0,trough=0;
            while(bits!=0)
            {
                int i=BitOperations.TrailingZeroCount(bits);
                bits&=bits-1;
                ref readonly var d=ref Drops[i];
                if(MathF.Abs(p.Z-d.Point.Z)>=.01f || Now-d.Start>=Lifetime)continue;
                // Each local closest approach emits its own travelling wave.
                // A shared vertex belongs to the preceding segment, and only
                // if the next segment heads away. Consult the actual neighbours
                // even across index cells so subdivision cannot add seams.
                float t=Math.Clamp(Vector3.Dot(d.Point-p,d.Delta)*d.InverseLengthSquared,0,1);
                if(t==1 && i>0 && Drops[i-1].Stroke==d.Stroke)continue;
                if(t==0 && i+1<Drops.Length && Drops[i+1].Stroke==d.Stroke &&
                    Vector3.Dot(p-d.Point,Drops[i+1].Delta)>0)continue;
                float age=(float)((Now-d.Start+t*d.Duration)/Lifetime);
                if(age>=1)continue;
                var source=d.Point-t*d.Delta;
                float radius=1+age*Radius;
                float offset=Vector3.Distance(p,source)-radius;
                if(offset is < -13 or > 4 || !Connected(scene,source,p))continue;
                float width=MathF.Min(2.6f,radius);
                float front=Profile(offset,offset<0?width:4);
                float hollow=Profile(offset+width,offset< -width?3.3f:width);
                float tail=Profile(offset+6.5f,3.4f)-.5f*Profile(offset+10,3);
                float fade=1-age*age;
                float h=(front-.42f*hollow+.23f*tail*MathF.Min(1,age*4))*fade*fade;
                if(d.Stroke<0)h*=.48f;
                // Smooth bounded overlap. A returning trough cannot erase
                // the leading edge of a different wave at a crossing.
                if(h>0)crest+=(1-crest)*h;
                else trough+=(1-trough)*-h;
            }
            return crest-(1-crest)*trough;
        }
    }
}
