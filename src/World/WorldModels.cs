using System.Numerics;
using System.Runtime.CompilerServices;

namespace StardewPBR;

// Positions are in the same coordinates as Scene.Pick. Only the projection
// converts stored elevation to physical length. A pose moves the instance,
// never the asset's vertex buffer.
internal sealed class IndexedModel
{
    internal readonly Vector3[] Vertices;
    internal readonly int[] Indices;
    internal readonly Vector3 Min,Max;
    internal IndexedModel(Vector3[] vertices,int[] indices)
    {
        Vertices=vertices;Indices=indices;
        if(vertices.Length==0)return;
        Min=Max=vertices[0];
        foreach(var v in vertices){Min=Vector3.Min(Min,v);Max=Vector3.Max(Max,v);}
    }
}

internal readonly record struct ModelInstance(IndexedModel Model,Vector3 Offset,int Owner=-1)
{
    // Per draw, since different slimes can share the exact same pose mesh.
    internal Vector3 Transmission {get;init;}=default;
}

internal static class SlimeLight
{
    internal static Vector3 Transmission(byte red,byte green,byte blue)
    {
        // Transmit a share of the incoming spectrum, never emit light.
        // Leave a little neutral scatter and keep even white jelly darker
        // than a clear ray. Black slimes absorb most of the incident light.
        var rgb=new Vector3(red,green,blue)/255;
        return new Vector3(.065f)+rgb*(.68f/Math.Max(.55f,Math.Max(rgb.X,Math.Max(rgb.Y,rgb.Z))));
    }
}

internal sealed class MeshBuilder
{
    readonly Dictionary<Vector3,int> lookup=new();
    readonly List<Vector3> vertices=new();
    readonly List<int> indices=new();
    readonly Vector3 origin;
    internal MeshBuilder(Vector3 origin=default)=>this.origin=origin;
    int Index(Vector3 p)
    {
        p-=origin;
        if(lookup.TryGetValue(p,out int i))return i;
        lookup[p]=i=vertices.Count;
        vertices.Add(p);
        return i;
    }
    internal void Face(Vector3 a,Vector3 b,Vector3 c)
    {
        if(a==b || b==c || c==a)return;
        indices.Add(Index(a));indices.Add(Index(b));indices.Add(Index(c));
    }
    internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {
        Face(a,b,c);Face(a,c,d);
    }
    internal IndexedModel Finish()=>new(vertices.ToArray(),indices.ToArray());
}

// One immutable landscape per captured world revision. Retain shapes by
// identity across revisions, and merge independently fitted identical assets.
internal sealed class WorldRenderer
{
    static readonly ConditionalWeakTable<Structure,IndexedModel> shapes=new();
    readonly Dictionary<int,WeakReference<IndexedModel>> catalog=new();
    readonly ConditionalWeakTable<Cutout,Pose> poses=new();
    sealed record Pose(ModelInstance Instance);
    readonly Scene scene;
    internal readonly Lazy<WorldMesh> Ground;
    internal readonly Lazy<ModelInstance[]> Landscape;
    readonly TriangleLights fixedLights,movingLights;
    internal WorldRenderer(Scene scene)
    {
        this.scene=scene;
        Ground=new(()=>WorldAssembly.Assemble(scene));
        Landscape=new(()=>WorldAssembly.Landscape(scene,Ground.Value,this));
        fixedLights=new(scene.Frame.Reconstruction);
        movingLights=new(scene.Frame.Reconstruction);
    }
    internal static IndexedModel Caster(Structure shape)
    {
        var b=new MeshBuilder();
        foreach(var f in shape.WorldFaces)if(f.CastsShadow)b.Face(f.A,f.B,f.C);
        return b.Finish();
    }
    internal IndexedModel Shape(Structure shape)=>shapes.GetValue(shape,s=>{
        return Share(Caster(s));
    });
    internal IndexedModel Share(IndexedModel m)
    {
        var hash=new HashCode();
        foreach(var v in m.Vertices)hash.Add(v);
        foreach(int i in m.Indices)hash.Add(i);
        int key=hash.ToHashCode();
        lock(catalog)
        {
            if(catalog.TryGetValue(key,out var weak) && weak.TryGetTarget(out var old) &&
                m.Vertices.AsSpan().SequenceEqual(old.Vertices) &&
                m.Indices.AsSpan().SequenceEqual(old.Indices))return old;
            if(catalog.Count>=8192)catalog.Clear();
            catalog[key]=new(m);
        }
        return m;
    }
    internal ModelInstance Panel(Cutout art)
    {
        if(art.Prop is { } prop)
        {
            var p=prop.At(art);
            return new(Shape(p.Mesh!),WorldAssembly.Placement(p,WorldAssembly.PropSupport(scene,art)+p.Lift));
        }
        return poses.GetValue(art,s=>new(WorldAssembly.Pose(scene,s,this))).Instance;
    }
    readonly Dictionary<(Vector3,int), (TriangleLights Fixed,TriangleLights Moving)> fixtures=new();
    internal WorldLight Fixture(Vector3 position,int emittingPost,LightMaps? actors=null)
    {
        (TriangleLights Fixed,TriangleLights Moving) cache;
        lock(fixtures)
        {
            if(!fixtures.TryGetValue((position,emittingPost),out cache))
            {
                // Bound transient pickup positions and rooms with many lights.
                if(fixtures.Count==32)fixtures.Remove(fixtures.Keys.First());
                var scale=scene.Frame.Reconstruction;
                cache=(new(scale,128,emittingPost),new(scale,128,emittingPost));
                fixtures.Add((position,emittingPost),cache);
            }
        }
        var fixedMap=cache.Fixed.Get(Landscape.Value,default,position);
        var liveMap=actors==null?LightMaps.Empty:cache.Moving.Get(actors.Items,default,position);
        return new(fixedMap,liveMap);
    }
    internal LightMaps Fixed(Sky sky,Vector3? lamp)=>fixedLights.Get(Landscape.Value,sky,lamp);
    internal LightMaps Moving(Sky sky,Vector3? lamp,Cutout[] actors)
    {
        var moving=Instances(actors);
        return moving.Length==0?LightMaps.Empty:movingLights.Get(moving,sky,lamp);
    }
    internal ModelInstance[] Instances(Cutout[] actors)
    {
        if(actors.Length==0)return Array.Empty<ModelInstance>();
        var moving=new ModelInstance[actors.Length];
        int n=0;
        foreach(var a in actors)if(!a.Flame)moving[n++]=Panel(a);
        if(n!=moving.Length)Array.Resize(ref moving,n);
        return moving;
    }
    internal WorldLight Lights(Sky sky,Vector3? lamp,Cutout[] actors)=>new(Fixed(sky,lamp),Moving(sky,lamp,actors));

}

// Share the primitive emitters with the color pass, including all openings,
// bevels, gates and animated bodies. Collection precedes any camera culling.
internal sealed partial class WorldAssembly
{
    static readonly ConditionalWeakTable<object,IndexedModel> bodies=new();
    internal static ModelInstance Pose(Scene s,Cutout a,WorldRenderer library)
    {
        float front=a.Volume!=null?a.AnchorY+s.ActorSupport(a):a.PlaneY+s.SheetSupport(a);
        var origin=new Vector3(a.Left,front,front-a.Y);
        origin+=a.BodyOffset;
        IndexedModel Build()
        {
            var emit=new WorldAssembly(s);
            emit.bake=new(origin);
            emit.Panel(a);
            return library.Share(emit.bake.Finish());
        }
        var model=a.Volume is { } body?bodies.GetValue(body.ShapeKey,_=>Build()):Build();
        return new(model,origin){Transmission=a.ShadowTransmission};
    }
    internal static ModelInstance[] Landscape(Scene s,WorldMesh terrain,WorldRenderer library)
    {
        var instances=new List<ModelInstance>();
        // Group neighbouring patches into translation-independent blocks.
        // This keeps a local lantern from submitting the whole map.
        var tiles=new Dictionary<(int,int),MeshBuilder>();
        if(s.Terrain is { } land)
        {
            instances.AddRange(terrain.Flanks);
            foreach(var body in land.Instances)
                if(terrain.ReplacedFloors.Count==0 || !terrain.ReplacedFloors.Contains(body))
                    instances.Add(new(body.Part.Model,body.Offset));
            foreach(var lantern in land.CaveBulbs.Values)
                instances.Add(new(CaveLantern.Metal,lantern.Center,lantern.Owner));
        }
        void Add(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            var key=((int)MathF.Floor(a.X/64)*64,(int)MathF.Floor(a.Y/64)*64);
            if(!tiles.TryGetValue(key,out var block))tiles.Add(key,block=new(new(key.Item1,key.Item2,0)));
            block.Quad(a,b,c,d);
        }
        for(int i=0;i<terrain.Ground.Count;i++)
        {
            if(i>=terrain.AssetStart && i<terrain.AssetEnd)continue;
            var q=terrain.Ground[i];
            // Clear water receives reflections but cannot be an opaque
            // roof over the floor in the light's view.
            if(!q.Liquid && !q.Transmits)Add(q.A,q.B,q.C,q.D);
        }
        if(s.Water is { } water)
            foreach(var q in water.Bed.Patches)Add(q.A,q.B,q.C,q.D);
        foreach(var (cell,b) in tiles)
            instances.Add(new(library.Share(b.Finish()),new(cell.Item1,cell.Item2,0)));
        var emit=new WorldAssembly(s);
        var world=s.Frame.World;
        for(int i=0;i<s.Proxies.Length;i++)
        {
            var p=s.Proxies[i];
            if(!Placed(s,p) || world.FenceOwners.Contains(i) || world.Signs.ContainsKey(i))continue;
            float support=s.Support(p);
            var offset=Placement(p,support+p.Lift);
            if(p.Mesh is { } shape)instances.Add(new(library.Shape(shape),offset,i));
            else
            {
                emit.bake=new(offset);
                emit.Loft(p,support);
                instances.Add(new(library.Share(emit.bake.Finish()),offset,i));
            }
        }
        // One reusable mesh per native map post and its two half rails.
        // Translate before rounding the log ends so distant instances have
        // identical vertices. Keep slope and extension in the local shape.
        var posts=world.Fences.Values.Where(c=>c.MapWood).ToDictionary(c=>c.Owner);
        var remaining=new MeshBuilder();
        foreach(var section in s.Fences.Parts.GroupBy(p=>p.Owner))
        {
            if(!posts.TryGetValue(section.Key,out var post))
            {
                emit.bake=remaining;
                foreach(var bar in section)emit.Bar(bar);
                continue;
            }
            float z=section.First().Lo.Z;
            var origin=new Vector3(post.X,post.Y+z,z);
            emit.bake=new();
            foreach(var part in section)
                emit.Bar(part with {Lo=part.Lo-origin,Hi=part.Hi-origin});
            instances.Add(new(library.Share(emit.bake.Finish()),origin,post.Owner));
        }
        emit.bake=remaining;
        if(world.PortalStone!=null)emit.DrawPortal();
        var fixtures=emit.bake.Finish();
        if(fixtures.Indices.Length>0)instances.Add(new(fixtures,default));
        foreach(var a in s.Sheets)if(!a.Flame)instances.Add(library.Panel(a));
        return instances.ToArray();
    }
}
