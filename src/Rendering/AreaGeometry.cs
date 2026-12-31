using System.Numerics;

namespace StardewPBR;

// Stackless depth-first BVH for finite light segments. Nothing here is a
// replacement mesh. Read exactly the indexed triangles submitted to ShadowDevice.
// Static and posed instances have independent trees and invalidation.
internal sealed class AreaGeometry
{
    internal const int Row=1024;
    internal Vector4[] Data=Array.Empty<Vector4>();
    internal int Count {get;private set;}
    internal int Rows=>Math.Max(1,(Count+Row-1)/Row);
    internal int Triangles {get;private set;}
    internal int Uploads {get;private set;}
    ModelInstance[]? instances;
    readonly List<Vector4> packed=new();
    readonly List<Facet> faces=new();
    readonly record struct Facet(Vector3 A,Vector3 B,Vector3 C)
    {
        internal Vector3 Mid=>(A+B+C)/3;
    }
    static readonly IComparer<Facet>[] order={
        Comparer<Facet>.Create((a,b)=>a.Mid.X.CompareTo(b.Mid.X)),
        Comparer<Facet>.Create((a,b)=>a.Mid.Y.CompareTo(b.Mid.Y)),
        Comparer<Facet>.Create((a,b)=>a.Mid.Z.CompareTo(b.Mid.Z))};

    internal void Clear()
    {
        instances=null;Count=Triangles=0;
        packed.Clear();faces.Clear();Data=Array.Empty<Vector4>();
    }

    internal bool Fit(ModelInstance[] models)
    {
        if(instances!=null && models.AsSpan().SequenceEqual(instances))return false;
        packed.Clear();
        faces.Clear();
        foreach(var item in models)
        {
            var indices=item.Model.Indices;
            var v=item.Model.Vertices;
            for(int i=0;i<indices.Length;i+=3)
            {
                var a=v[indices[i]]+item.Offset;
                var b=v[indices[i+1]]+item.Offset;
                var c=v[indices[i+2]]+item.Offset;
                if(Vector3.Cross(b-a,c-a).LengthSquared()>1e-12f)faces.Add(new(a,b,c));
            }
        }
        Triangles=faces.Count;
        if(Triangles>0)Node(0,Triangles);
        Count=packed.Count;
        if(Count>=1<<24)throw new InvalidOperationException("Area-light triangle address exceeds float precision.");
        if(Data.Length<Rows*Row)Data=new Vector4[Rows*Row];
        packed.CopyTo(Data);
        instances=models.ToArray();
        Uploads++;
        return true;
    }

    void Node(int start,int length)
    {
        var lo=new Vector3(float.PositiveInfinity);
        var hi=-lo;
        var left=lo;var right=hi;
        for(int j=start;j<start+length;j++)
        {
            var f=faces[j];
            lo=Vector3.Min(lo,Vector3.Min(f.A,Vector3.Min(f.B,f.C)));
            hi=Vector3.Max(hi,Vector3.Max(f.A,Vector3.Max(f.B,f.C)));
            left=Vector3.Min(left,f.Mid);
            right=Vector3.Max(right,f.Mid);
        }
        int node=packed.Count;
        packed.Add(default);packed.Add(default);
        bool leaf=length<=4;
        if(leaf)
        {
            for(int j=start;j<start+length;j++)
            {
                var f=faces[j];
                packed.Add(new(f.A,0));packed.Add(new(f.B-f.A,0));packed.Add(new(f.C-f.A,0));
            }
        }
        else
        {
            var span=right-left;
            int axis=span.X>span.Y?(span.X>span.Z?0:2):(span.Y>span.Z?1:2);
            faces.Sort(start,length,order[axis]);
            Node(start,length/2);
            Node(start+length/2,length-length/2);
        }
        // Inclusive bounds for a grazing ray. W skips the subtree on a miss.
        packed[node]=new(lo-new Vector3(.0005f),packed.Count);
        packed[node+1]=new(hi+new Vector3(.0005f),leaf?length:0);
    }

    internal const string Trace=@"
uniform sampler2D permanentTree,poseTree;
uniform vec4 trees;
vec4 nodeAt(sampler2D tree,float index,float rows) {
    return SAMPLE(tree,(vec2(mod(index,1024.),floor(index/1024.))+.5)/vec2(1024.,rows));
}
bool occluded(sampler2D tree,vec2 size,vec3 p,vec3 v,float first,float last) {
    vec3 inv=1./(mix(vec3(.0000001),v,step(vec3(.0000001),abs(v))));
    float index=0.;
    while(index<size.x) {
        vec4 low=nodeAt(tree,index,size.y),high=nodeAt(tree,index+1.,size.y);
        vec3 a=(low.xyz-p)*inv,b=(high.xyz-p)*inv;
        vec3 enter=min(a,b),leave=max(a,b);
        float start=max(first,max(enter.x,max(enter.y,enter.z)));
        float stop=min(last,min(leave.x,min(leave.y,leave.z)));
        if(start>stop){index=low.w;continue;}
        index+=2.;
        for(int j=0;j<4;j++) {
            if(float(j)>=high.w)break;
            vec3 t=p-nodeAt(tree,index,size.y).xyz;
            vec3 e=nodeAt(tree,index+1.,size.y).xyz;
            vec3 f=nodeAt(tree,index+2.,size.y).xyz;
            index+=3.;
            vec3 s=cross(v,f);
            float det=dot(s,e);
            if(abs(det)<.0000001)continue;
            vec3 q=cross(t,e);
            float u=dot(t,s)/det,w=dot(v,q)/det,d=dot(f,q)/det;
            if(u>=-.00001 && w>=-.00001 && u+w<=1.00001 && d>=first && d<last)return true;
        }
    }
    return false;
}
bool shadowed(vec3 p,vec3 v,float first,float last){
    if(last<=first)return false;
    return occluded(poseTree,trees.zw,p,v,first,last) ||
           occluded(permanentTree,trees.xy,p,v,first,last);
}
";
}
