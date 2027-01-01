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
    // A one-texel displacement along either light axis, divided by
    // the physical depth range of this map. Different caster layers
    // can have very different bounds.
    internal Vector3 SunStepX {get;private init;}
    internal Vector3 SunStepY {get;private init;}
    readonly Vector3 center;
    readonly Reconstruction calibration;
    const float Near=.25f;
    // Cover the longest cave sconce, including bias at its far edge.
    // Keep the cube projection in GpuShader in sync with this range.
    internal const float Far=224;
    static readonly Vector3[] axes={Vector3.UnitX,-Vector3.UnitX,Vector3.UnitY,-Vector3.UnitY,Vector3.UnitZ,-Vector3.UnitZ};

    DepthField(Reconstruction scale,LightView[] views,int w,int h,float bias,Vector3 center=default,bool cpu=true)
    {
        calibration=scale;Views=views;W=w;H=h;this.bias=bias;this.center=center;
        Width=w*(views.Length==1?1:3);Height=h*(views.Length==1?1:2);
        Values=cpu?new float[Width*Height]:Array.Empty<float>();
    }

    internal static DepthField Sun(Reconstruction scale,ModelInstance[] items,Vector3 direction,bool cpu=true,int shadowLimit=0)
    {
        var z=-Vector3.Normalize(direction);
        // Use one continuous frame for the whole solar arc. Switching
        // reference axes near the zenith rotated the sampling grid at once.
        var right=Abs(z.X)<.99f?Vector3.UnitX:Vector3.UnitY;
        var x=Vector3.Normalize(right-z*Vector3.Dot(right,z));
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
        // Keep a fixed physical texel pitch as the projected bounds
        // expand. Add a pair of texels at a time so the grid phase at
        // the centre does not flip by half a pixel when the size changes.
        int Size(float half)=>Math.Clamp(2*(int)Ceiling(half*2),32,2048);
        int w=Size(radius.X),h=Size(radius.Y);
        radius.X=Max(radius.X,w*.25f);
        radius.Y=Max(radius.Y,h*.25f);
        // Static and moving layers share a pitch and origin. Re-centering on
        // their union shifts the depth test for every stationary receiver.
        // Crop whole blocks from an invariant light-space lattice instead.
        if(shadowLimit>=128 && items.Length>0 && float.IsFinite(radius.X+radius.Y))
        {
            (float mid,float radius,int size) Fit(float lo,float hi)
            {
                const int block=32;
                float pitch=.5f;
                while(true)
                {
                    float a=Floor((lo-2)/(block*pitch))*block;
                    float b=Ceiling((hi+2)/(block*pitch))*block;
                    if(b-a<=shadowLimit)return ((a+b)*.5f*pitch,(b-a)*.5f*pitch,(int)(b-a));
                    pitch*=2;
                }
            }
            (origin.X,radius.X,w)=Fit(min.X,max.X);
            (origin.Y,radius.Y,h)=Fit(min.Y,max.Y);
        }
        var view=new LightView(Row(x,origin.X,radius.X),Row(y,origin.Y,radius.Y),Row(z,origin.Z,radius.Z),Vector4.UnitW);
        float texel=2*Max(radius.X/w,radius.Y/h);
        // The unfiltered visibility query can miss the receiver by half
        // a texel along each axis. Cover the full error on a level floor.
        float margin=.12f+.6f*texel;
        if(Abs(z.Z) is >0 and <.95f)
            margin=Max(margin,(Abs(x.Z)*radius.X/w+Abs(y.Z)*radius.Y/h)/Max(.1f,Abs(z.Z))+.01f);
        return new(scale,new[]{view},w,h,margin/radius.Z,cpu:cpu)
        {
            SunStepX=x*(radius.X/(w*radius.Z)),
            SunStepY=y*(radius.Y/(h*radius.Z))
        };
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

    // Match the GPU's 6x6 filter. Project the receiving plane onto the
    // same depth axis as each tap so a low sun cannot stripe a flat floor.
    internal float SunShade(Vector3 point,Vector3 plane)
    {
        ref readonly var view=ref Views[0];
        var p=new Vector4(point,1);
        float u=(Vector4.Dot(p,view.X)+1)*(.5f*W),v=(Vector4.Dot(p,view.Y)+1)*(.5f*H);
        if(u<0 || v<0 || u>=W || v>=H)return 0;
        float depth=(Vector4.Dot(p,view.Z)+1)*.5f;
        u-=.5f;v-=.5f;
        int col=(int)Floor(u),row=(int)Floor(v);
        static float Weights(float t,Span<float> values)
        {
            float total=0;
            for(int i=0;i<6;i++)
            {
                float d=(i-2-t)/3;
                float w=1-d*d;
                total+=values[i]=w*w*w;
            }
            return total;
        }
        Span<float> wx=stackalloc float[6],wy=stackalloc float[6];
        float sum=Weights(u-col,wx)*Weights(v-row,wy);
        float dx=Vector3.Dot(plane,SunStepX),dy=Vector3.Dot(plane,SunStepY);
        float shade=0;
        for(int y=0;y<6;y++)
        for(int x=0;x<6;x++)
        {
            int i=col+x-2,j=row+y-2;
            if((uint)i>=W || (uint)j>=H)continue;
            float sample=Values[j*W+i];
            if(sample>=1)continue;
            float receiver=depth+dx*(i-u)+dy*(j-v);
            float t=Math.Clamp((receiver-sample-.4f*bias)/(.85f*bias),0,1);
            shade+=wx[x]*wy[y]*t*t*(3-2*t);
        }
        return Math.Clamp(shade/sum,0,1);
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
    internal float Visibility(Vector3 p,Vector3 normal,Vector3 sun)=>
        SunMap==null?1:1-SunMap.SunShade(p,ReceiverPlane(normal,sun));
    internal static Vector3 ReceiverPlane(Vector3 normal,Vector3 sun)=>
        normal/MathF.Max(.1f,Vector3.Dot(normal,sun));
    internal bool Lamp(Vector3 p)=>Lantern?.Blocks(p)==true;
}

internal readonly record struct WorldLight(LightMaps Stationary,LightMaps Moving)
{
    internal bool Sun(Vector3 p)=>Stationary.Sun(p) || Moving.Sun(p);
    internal float Visibility(Vector3 p,Vector3 normal,Vector3 sun,Reconstruction camera,bool body)
    {
        if(body)p+=camera.Stored(.4f*normal);
        var plane=body?default:LightMaps.ReceiverPlane(normal,sun);
        return 1-Max(Stationary.SunMap?.SunShade(p,plane)??0,Moving.SunMap?.SunShade(p,plane)??0);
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
    Vector3 direction;
    Vector3? source;
    LightMaps last=LightMaps.Empty;
    readonly int size,excluded;
    internal TriangleLights(Reconstruction scale,int size=192,int excluded=int.MinValue)
    {
        this.scale=scale;this.size=size;this.excluded=excluded;
    }
    internal LightMaps Get(ModelInstance[] models,Sky sky,Vector3? lamp)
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
            if(lamp is not Vector3 position)
            {
                local=Array.Empty<ModelInstance>();
                lantern=null;
            }
            else if(source!=lamp || motion)
            {
                bool Nearby(ModelInstance item)
                {
                    if(item.Owner==excluded)return false;
                    var delta=Vector3.Clamp(position-item.Offset,item.Model.Min,item.Model.Max)-(position-item.Offset);
                    return scale.Physical(delta).LengthSquared()<=DepthField.Far*DepthField.Far;
                }
                var nearby=Array.FindAll(models,Nearby);
                if(source!=lamp || !local.AsSpan().SequenceEqual(nearby))
                {
                    lantern=null;
                    if(nearby.Length!=0)
                    {
                        lantern=DepthField.Lamp(scale,position,size);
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
