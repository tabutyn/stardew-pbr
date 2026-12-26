using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Index moving sheets and the front edge of each single-tile volume
// into tile-high bands once per immutable pose, so every lighting ray can
// skip sheets outside its depth range. No game state is read by workers.
internal sealed class ActorRays
{
    readonly record struct Plane(Cutout Art,float Y,int Next);
    readonly Plane[] planes;
    readonly int[] heads;
    readonly int start,extraBands;
    // -1 is scenery and -2 is a sign. Resource owners start below them.
    internal static int Owner(int i)=>-3-i;
    static int Band(float y)=>(int)Floor(y/16);

    public ActorRays(Scene scene,Cutout[] pose)
    {
        planes=new Plane[pose.Length];
        int first=int.MaxValue,last=int.MinValue;
        for(int i=0;i<pose.Length;i++)
        {
            var a=pose[i];
            float y=a.AnchorY+(scene.Terrain?.Support(a.AnchorX,a.AnchorY)??0);
            planes[i]=new(a,y,-1);
            if(a.Prop!=null)extraBands=Math.Max(extraBands,(a.Prop.Depth+15)/16);
            int band=Band(y);
            first=Math.Min(first,band);
            last=Math.Max(last,band);
        }
        // Short poses cost less to test directly. Keep pathological outliers
        // on the same path so allocation is bounded by the actor count.
        if(pose.Length<12 || last-first>pose.Length*8)
        {
            heads=Array.Empty<int>();
            return;
        }
        start=first;
        heads=new int[last-first+1];
        Array.Fill(heads,-1);
        for(int i=0;i<planes.Length;i++)
        {
            int b=Band(planes[i].Y)-start;
            planes[i]=planes[i] with {Next=heads[b]};
            heads[b]=i;
        }
    }

    static bool Hit(in Plane plane,Vector3 p,Vector3 ray)
    {
        var a=plane.Art;
        if(a.Prop is { } volume)
        {
            if(Max(p.X,p.X+ray.X)<a.Left || Min(p.X,p.X+ray.X)>=a.Left+a.Width)return false;
            return volume.Blocks(p-new Vector3(a.Left,plane.Y,plane.Y-a.AnchorY),ray);
        }
        if(Abs(ray.Y)<=.001f)return false;
        float t=(plane.Y-p.Y)/ray.Y;
        if(t<=0 || t>=1)return false;
        int x=(int)Floor(p.X+t*ray.X);
        return (uint)(x-a.X+a.Width/2)<a.Width &&
            a.Covers(x,(int)Floor(plane.Y-p.Z-t*ray.Z));
    }

    public bool Blocked(Vector3 p,Vector3 ray,int except=-1)
    {
        if(extraBands==0 && Abs(ray.Y)<=.001f)return false;
        if(heads.Length==0)
        {
            for(int i=0;i<planes.Length;i++)
                if(Owner(i)!=except && Hit(planes[i],p,ray))return true;
            return false;
        }
        int from=Band(p.Y)-start,to=Band(p.Y+ray.Y)-start;
        int lo=Math.Max(0,Math.Min(from,to)), hi=Math.Min(heads.Length-1,Math.Max(from,to)+extraBands);
        for(int b=lo;b<=hi;b++)
        for(int i=heads[b];i>=0;i=planes[i].Next)
            if(Owner(i)!=except && Hit(planes[i],p,ray))return true;
        return false;
    }
}

// The inspector can see a different surface on every ray after a turn.
// Light the winning fragments in world space, never with the exposure
// of the frontmost sprite at the same art-camera coordinates.
internal sealed class OrbitLight
{
    readonly Scene scene;
    readonly Sky sky;
    readonly Vector3 lamp;
    readonly Dictionary<(int,int),List<Vector3>> near;
    readonly ActorRays? rays;
    readonly Cutout[] moving;
    readonly Options options;

    OrbitLight(OrbitLight source,Cutout[] actors)
    {
        scene=source.scene;sky=source.sky;lamp=source.lamp;
        near=source.near;options=source.options;moving=actors;
        if(options.Shadows && moving.Length!=0)rays=new(scene,moving);
    }
    public OrbitLight Refresh(Scene next,Vector3 offset)=>new(next,sky,lamp+offset,null,options);
    public OrbitLight WithActors(Cutout[] actors)=>ReferenceEquals(actors,moving)?this:new(this,actors);

    public OrbitLight(Scene scene,Sky sky,Vector3 lamp,Cutout[]? actors=null)
        :this(scene,sky,lamp,actors,Options.Default) { }

    public OrbitLight(Scene scene,Sky sky,Vector3 lamp,Cutout[]? actors,Options options)
    {
        this.options=options;
        this.scene=scene;this.sky=sky;this.lamp=lamp;moving=actors??Array.Empty<Cutout>();
        if(options.Shadows && moving.Length!=0)rays=new(scene,moving);
        near=new();
        if(!options.Torches)return;
        foreach(var t in scene.Frame.Torches)
        {
            float z=scene.Terrain?.Support((int)t.X,(int)t.Y+1)??0;
            var point=new Vector3(t.X+.5f,t.Y+.5f+z,13+z);
            for(int y=(int)point.Y/64-1;y<=(int)point.Y/64+1;y++)
            for(int x=(int)point.X/64-1;x<=(int)point.X/64+1;x++)
            {
                if(!near.TryGetValue((x,y),out var list))near[(x,y)]=list=new();
                list.Add(point);
            }
        }
    }

    internal bool Blocked(Vector3 p,Vector3 ray,int id)
    {
        var terrain=scene.Terrain;
        if(terrain?.BlocksDeck(p.X,p.Y,p.Z,ray)==true)return true;
        if(rays?.Blocked(p,ray,id)==true)return true;
        float dist=Max(Abs(ray.X),Abs(ray.Y));
        if(dist<1)return false;
        var d=ray/dist;
        for(float t=.8f;t<dist-.35f;)
        {
            var q=p+t*d;
            int x=(int)Floor(q.X),y=(int)Floor(q.Y);
            if((uint)x>=scene.W || (uint)y>=scene.H || q.Z>256)break;
            int i=y*scene.W+x;
            if(scene.Blocks(i,q.Z,id) || (terrain!=null && terrain.FloorAt(i)>q.Z))return true;
            t+=q.Z<0?1:Max(1,scene.Clearance[i]-1);
        }
        return false;
    }

    float Point(Vector3 p,Vector3 n,int owner,Vector3 light,float range)
    {
        var ray=light-p;
        float dd=ray.LengthSquared(),fall=1-dd/(range*range);
        if(fall<=0 || dd<.01f)return 0;
        float cosine=Vector3.Dot(n,ray)/Sqrt(dd);
        if(cosine<=0 || (options.Shadows && Blocked(p,ray,owner)))return 0;
        return cosine*fall*fall/(1+dd/(range*10));
    }

    internal Vector3 Exposure(Vector3 point,Vector3 n,int owner)
    {
        var p=point+n*.7f;
        var ambient=sky.Ambient*(.70f+.10f*Max(0,n.Z));
        var direction=sky.Direction;
        float incidence=Vector3.Dot(direction,n);
        if(incidence>0 && (!options.Shadows || !Blocked(p,direction*160,owner)))ambient+=sky.Beam*(1.35f*incidence);
        float direct=Point(p,n,owner,lamp,125)*1.25f;
        if(near.TryGetValue(((int)p.X/64,(int)p.Y/64),out var lights))
            foreach(var light in lights)direct+=Point(p,n,owner,light,64);
        return ambient+new Vector3(1,.60f,.29f)*direct;
    }
}
