using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// The inspector can see a different surface on every ray after a turn.
// Light the winning fragments in world space, never with the exposure
// of the frontmost sprite at the same art-camera coordinates.
internal sealed class OrbitLight
{
    readonly Scene scene;
    readonly Sky sky;
    readonly Vector3 lamp;
    readonly Dictionary<(int,int),List<Vector3>> near=new();
    readonly Cutout[] moving;
    readonly Options options;

    OrbitLight(OrbitLight source,Cutout[] actors)
    {
        scene=source.scene;sky=source.sky;lamp=source.lamp;
        near=source.near;options=source.options;moving=actors;
    }
    public OrbitLight Refresh(Scene next,Vector3 offset)=>new(next,sky,lamp+offset,null,options);
    public OrbitLight WithActors(Cutout[] actors)=>ReferenceEquals(actors,moving)?this:new(this,actors);

    public OrbitLight(Scene scene,Sky sky,Vector3 lamp,Cutout[]? actors=null)
        :this(scene,sky,lamp,actors,Options.Default) { }

    public OrbitLight(Scene scene,Sky sky,Vector3 lamp,Cutout[]? actors,Options options)
    {
        this.options=options;
        this.scene=scene;this.sky=sky;this.lamp=lamp;moving=actors??Array.Empty<Cutout>();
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
        if(Abs(ray.Y)>.001f)
        {
            foreach(var actor in moving)
            {
                float y=actor.AnchorY+(terrain?.Support(actor.AnchorX,actor.AnchorY)??0);
                float t=(y-p.Y)/ray.Y;
                if(t>0 && t<1 && actor.Covers((int)Floor(p.X+t*ray.X),(int)Floor(y-p.Z-t*ray.Z)))return true;
            }
        }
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
