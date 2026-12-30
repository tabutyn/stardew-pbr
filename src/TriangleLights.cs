using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// CPU and GL use this same homogeneous transform. System.Numerics uses
// row vectors, so the storage is already column-major for GL's M * v.
internal readonly record struct LightView(Vector4 X,Vector4 Y,Vector4 Z,Vector4 W)
{
    internal Matrix4x4 Matrix=>new(X.X,Y.X,Z.X,W.X, X.Y,Y.Y,Z.Y,W.Y,
        X.Z,Y.Z,Z.Z,W.Z, X.W,Y.W,Z.W,W.W);

    internal bool Intersects(ModelInstance item)
    {
        var lo=item.Model.Min+item.Offset;
        var hi=item.Model.Max+item.Offset;
        bool Outside(Vector4 axis)=>axis.W+(axis.X>=0?hi.X:lo.X)*axis.X+
            (axis.Y>=0?hi.Y:lo.Y)*axis.Y+(axis.Z>=0?hi.Z:lo.Z)*axis.Z<0;
        return !(Outside(W+X) || Outside(W-X) || Outside(W+Y) ||
                 Outside(W-Y) || Outside(W+Z) || Outside(W-Z));
    }
}

internal sealed class DepthField
{
    internal readonly LightView[] Views;
    internal readonly int W,H,Width,Height;
    internal readonly float[] Values;
    readonly float bias;
    internal float Bias=>bias;
    readonly Vector3 center;
    readonly Reconstruction calibration;
    const float Near=.25f,Far=144;
    static readonly Vector3[] axes={Vector3.UnitX,-Vector3.UnitX,Vector3.UnitY,-Vector3.UnitY,Vector3.UnitZ,-Vector3.UnitZ};

    DepthField(Reconstruction scale,LightView[] views,int w,int h,float bias,Vector3 center=default,bool cpu=true)
    {
        calibration=scale;Views=views;W=w;H=h;this.bias=bias;this.center=center;
        Width=w*(views.Length==1?1:3);Height=h*(views.Length==1?1:2);
        Values=cpu?new float[Width*Height]:Array.Empty<float>();
    }

    internal static DepthField Sun(Reconstruction scale,ModelInstance[] items,Vector3 direction,bool cpu=true)
    {
        var z=-Vector3.Normalize(direction);
        var x=Vector3.Normalize(Vector3.Cross(z,Abs(z.Z)>.95f?Vector3.UnitY:Vector3.UnitZ));
        var y=Vector3.Cross(z,x);
        var min=new Vector3(float.PositiveInfinity);
        var max=new Vector3(float.NegativeInfinity);
        Vector3 Project(Vector3 p)=>new(Vector3.Dot(p,x),Vector3.Dot(p,y),Vector3.Dot(p,z));
        foreach(var item in items)
        {
            var half=scale.Physical(item.Model.Max-item.Model.Min)*.5f;
            var mid=Project(scale.Physical(item.Model.Min+item.Offset)+half);
            var extent=new Vector3(Vector3.Dot(half,Vector3.Abs(x)),Vector3.Dot(half,Vector3.Abs(y)),
                Vector3.Dot(half,Vector3.Abs(z)));
            min=Vector3.Min(min,mid-extent);max=Vector3.Max(max,mid+extent);
        }
        var radius=(max-min)*.5f+new Vector3(2);
        var origin=(max+min)*.5f;
        Vector4 Row(Vector3 axis,float mid,float limit)=>new Vector4(scale.Physical(axis),-mid)/limit;
        var view=new LightView(Row(x,origin.X,radius.X),Row(y,origin.Y,radius.Y),Row(z,origin.Z,radius.Z),Vector4.UnitW);
        int Size(float half)=>Math.Clamp((int)Ceiling(half*4),32,2048);
        int w=Size(radius.X),h=Size(radius.Y);
        float texel=2*Max(radius.X/w,radius.Y/h);
        // For low sun, the nearest shadow texel can lie half a row
        // uphill on the very same flat receiver. Its depth changes by
        // cot(elevation) per row in light space. Cover that error in
        // both the CPU comparison and the GL depth sampler.
        float margin=.12f+.6f*texel;
        if(Abs(z.Z) is >0 and <.95f)
        {
            float slope=Sqrt(1-z.Z*z.Z)/Max(.1f,Abs(z.Z));
            margin=Max(margin,radius.Y/h*slope+.01f);
        }
        return new(scale,new[]{view},w,h,margin/radius.Z,cpu:cpu);
    }

    internal static DepthField Lamp(Reconstruction scale,Vector3 lamp,int size=192,bool cpu=true)
    {
        var views=new LightView[6];
        Vector4 Row(Vector3 d)=>new(scale.Physical(d),-Vector3.Dot(d,scale.Physical(lamp)));
        for(int i=0;i<views.Length;i++)
        {
            var f=axes[i];var x=Vector3.Cross(f,i>=4?Vector3.UnitY:Vector3.UnitZ);
            var w=Row(f);
            views[i]=new(Row(x),Row(Vector3.Cross(f,x)),w*((Far+Near)/(Far-Near))-
                Vector4.UnitW*(2*Far*Near/(Far-Near)),w);
        }
        return new(scale,views,size,size,0,lamp,cpu);
    }

    // Match the cubic 4x4 comparison filter in GpuShader.bodyShade
    // for the software renderer. The shadow map includes an empty border.
    internal float BodyShade(Vector3 point)
    {
        ref readonly var view=ref Views[0];
        var p=new Vector4(point,1);
        float u=(Vector4.Dot(p,view.X)+1)*(.5f*W),v=(Vector4.Dot(p,view.Y)+1)*(.5f*H);
        if(u<0 || v<0 || u>=W || v>=H)return 0;
        float depth=(Vector4.Dot(p,view.Z)+1)*.5f;
        u-=.5f;v-=.5f;
        int col=(int)Floor(u),row=(int)Floor(v);
        static void Weights(float t,Span<float> values)
        {
            float s=1-t;
            values[0]=s*s*s/6;
            values[1]=(4+t*t*(3*t-6))/6;
            values[2]=(4+s*s*(3*s-6))/6;
            values[3]=t*t*t/6;
        }
        Span<float> wx=stackalloc float[4],wy=stackalloc float[4];
        Weights(u-col,wx);Weights(v-row,wy);
        float shade=0;
        for(int y=0;y<4;y++)
        for(int x=0;x<4;x++)
        {
            int i=col+x-1,j=row+y-1;
            if((uint)i>=W || (uint)j>=H)continue;
            float sample=Values[j*W+i];
            if(sample>=1)continue;
            float t=Math.Clamp((depth-sample-.4f*bias)/(.85f*bias),0,1);
            shade+=wx[x]*wy[y]*t*t*(3-2*t);
        }
        return shade;
    }

    internal bool Blocks(Vector3 point)
    {
        int face=0;
        float margin=bias;
        if(Views.Length>1)
        {
            var v=calibration.Physical(point-center);
            var a=Vector3.Abs(v);
            face=a.X>=a.Y && a.X>=a.Z?(v.X<0?1:0):a.Y>=a.Z?(v.Y<0?3:2):(v.Z<0?5:4);
            float distance=Max(a.X,Max(a.Y,a.Z));
            if(distance<=Near || distance>=Far)return false;
            // Convert a sub-texel world bias to perspective depth.
            margin=2*Near*(.14f+distance/W)/(distance*distance);
        }
        ref readonly var view=ref Views[face];
        var p=new Vector4(point,1);
        float inverse=1/Vector4.Dot(p,view.W);
        int u=(int)((Vector4.Dot(p,view.X)*inverse+1)*(.5f*W));
        int vrow=(int)((Vector4.Dot(p,view.Y)*inverse+1)*(.5f*H));
        if((uint)u>=W || (uint)vrow>=H)return false;
        float depth=Vector4.Dot(p,view.Z)*inverse;
        int index=(vrow+face/3*H)*Width+u+face%3*W;
        float stored=Values[index];
        return stored<1 && depth-margin>2*stored-1;
    }

    // Portable fallback and deterministic reference for GPU coverage.
    // Clip triangles crossing the lamp, then interpolate post-divide depth.
    internal void Software(ModelInstance[] models)
    {
        Array.Fill(Values,1f);
        Span<Vector4> tri=stackalloc Vector4[3],poly=stackalloc Vector4[4];
        for(int face=0;face<Views.Length;face++)
        {
            var view=Views[face];var matrix=view.Matrix;
            foreach(var item in models)
            {
                if(!view.Intersects(item))continue;
                var vertices=item.Model.Vertices;var indices=item.Model.Indices;
                for(int i=0;i<indices.Length;i+=3)
                {
                    for(int j=0;j<3;j++)tri[j]=Vector4.Transform(vertices[indices[i+j]]+item.Offset,matrix);
                    int count=0;
                    var prev=tri[2];float d=prev.Z+prev.W;
                    foreach(var v in tri)
                    {
                        float e=v.Z+v.W;
                        if((d<0)!=(e<0))poly[count++]=Vector4.Lerp(prev,v,d/(d-e));
                        if(e>=0)poly[count++]=v;
                        prev=v;d=e;
                    }
                    for(int j=2;j<count;j++)Raster(face,Screen(poly[0]),Screen(poly[j-1]),Screen(poly[j]));
                }
            }
        }
    }
    Vector3 Screen(Vector4 p)=>new((p.X/p.W+1)*(.5f*W),(p.Y/p.W+1)*(.5f*H),(p.Z/p.W+1)*.5f);
    void Raster(int face,Vector3 a,Vector3 b,Vector3 c)
    {
        var min=Vector3.Min(a,Vector3.Min(b,c));
        var max=Vector3.Max(a,Vector3.Max(b,c));
        int x0=Math.Max(0,(int)Floor(min.X)),x1=Math.Min(W,(int)Ceiling(max.X));
        int y0=Math.Max(0,(int)Floor(min.Y)),y1=Math.Min(H,(int)Ceiling(max.Y));
        b-=a;c-=a;
        float det=b.X*c.Y-b.Y*c.X;
        if(Abs(det)<1e-8f)return;
        for(int y=y0;y<y1;y++)
        for(int x=x0;x<x1;x++)
        {
            float dx=x+.5f-a.X,dy=y+.5f-a.Y;
            float u=(dx*c.Y-dy*c.X)/det,v=(dy*b.X-dx*b.Y)/det;
            if(u<0 || v<0 || u+v>1)continue;
            float depth=a.Z+b.Z*u+c.Z*v;
            int i=(y+face/3*H)*Width+x+face%3*W;
            Values[i]=Min(Values[i],depth);
        }
    }
}

internal sealed record LightMaps(DepthField? SunMap,DepthField? Lantern)
{
    internal ModelInstance[] Items {get;init;}=Array.Empty<ModelInstance>();
    internal static readonly LightMaps Empty=new(null,null);
    internal bool Sun(Vector3 p)=>SunMap?.Blocks(p)==true;
    internal bool Lamp(Vector3 p)=>Lantern?.Blocks(p)==true;
}

internal readonly record struct WorldLight(LightMaps Stationary,LightMaps Moving)
{
    internal bool Sun(Vector3 p)=>Stationary.Sun(p) || Moving.Sun(p);
    internal float BodySun(Vector3 p,Vector3 normal,Reconstruction camera)
    {
        p+=camera.Stored(.4f*normal);
        return 1-Max(Stationary.SunMap?.BodyShade(p)??0,Moving.SunMap?.BodyShade(p)??0);
    }
    internal bool Lamp(Vector3 p)=>Stationary.Lamp(p) || Moving.Lamp(p);
}

internal static partial class ShadowBackend
{
    static partial void Compare(DepthField field,ModelInstance[] models,ref bool done);
    internal static void Draw(DepthField field,ModelInstance[] models)
    {
        bool done=false;
        Compare(field,models,ref done);
        if(!done)field.Software(models);
    }
}

// State belongs to one world revision. Camera changes never invalidate
// these maps. The output is immutable so row workers may retain an older
// frame while a newer snapshot is being prepared.
internal sealed class TriangleLights
{
    readonly Reconstruction scale;
    ModelInstance[] poses=Array.Empty<ModelInstance>(),local=Array.Empty<ModelInstance>();
    Vector3 direction,source;
    LightMaps last=LightMaps.Empty;
    readonly int size,excluded;
    internal TriangleLights(Reconstruction scale,int size=192,int excluded=int.MinValue)
    {
        this.scale=scale;this.size=size;this.excluded=excluded;
    }
    internal LightMaps Get(ModelInstance[] models,Sky sky,Vector3 lamp)
    {
        lock(this)
        {
            var sun=sky.Beam==Vector3.Zero?Vector3.Zero:sky.Direction;
            bool motion=!poses.AsSpan().SequenceEqual(models);
            if(!motion && source==lamp && direction==sun)return last;
            var day=last.SunMap;
            if(motion || direction!=sun)
            {
                day=null;
                if(models.Length!=0 && sun!=Vector3.Zero)
                {
                    day=DepthField.Sun(scale,models,sun);
                    ShadowBackend.Draw(day,models);
                }
            }
            var lantern=last.Lantern;
            if(source!=lamp || motion)
            {
                bool Nearby(ModelInstance item)
                {
                    if(item.Owner==excluded)return false;
                    var delta=Vector3.Clamp(lamp-item.Offset,item.Model.Min,item.Model.Max)-(lamp-item.Offset);
                    return scale.Physical(delta).LengthSquared()<=144*144;
                }
                var nearby=Array.FindAll(models,Nearby);
                if(source!=lamp || !local.AsSpan().SequenceEqual(nearby))
                {
                    lantern=null;
                    if(nearby.Length!=0)
                    {
                        lantern=DepthField.Lamp(scale,lamp,size);
                        ShadowBackend.Draw(lantern,nearby);
                    }
                    local=nearby;
                }
            }
            poses=models;direction=sun;source=lamp;
            return last=new(day,lantern){Items=models};
        }
    }
}
