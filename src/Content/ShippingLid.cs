using System.Numerics;

namespace StardewPBR;

internal static class ShippingLid
{
    internal const int Width=32,Height=39,Depth=16,AtlasX=134,AtlasY=226,FrameWidth=30,FrameHeight=25;
    internal const float HingeDepth=14.25f,HingeHeight=14.25f;
    const float Length=13.75f;
    static readonly Vector3 hinge=new(0,-HingeDepth,HingeHeight);
    // Row of the outer board in each native frame. The knob and the
    // translucent shadow rows are excluded from these measurements.
    static readonly float[] edge={24.25f,23.1f,22.4f,21.5f,19.3f,18.3f,16.3f,14.4f,7.5f,5.5f,3.5f,1.5f,0};

    internal static int Phase(float u,float v,float width,float height)
    {
        if(MathF.Abs(v-AtlasY)>.02f || MathF.Abs(width-FrameWidth)>.02f ||
           MathF.Abs(height-FrameHeight)>.02f)return -1;
        int x=(int)MathF.Round(u);
        int offset=x-AtlasX;
        return MathF.Abs(x-u)<=.02f && offset>=0 && offset%FrameWidth==0 &&
            offset/FrameWidth<edge.Length?offset/FrameWidth:-1;
    }

    static (Vector3 Along,Vector3 Up) Pitch(int phase)
    {
        // The art camera projects a unit of travel toward the viewer
        // and a unit of rise with opposite signs. Solve the measured
        // edge offset for the angle of a constant-length lid.
        float row=edge[phase]-(Height-HingeDepth-HingeHeight);
        float angle=MathF.Acos(Math.Clamp(row/(Length*MathF.Sqrt(2)),-1,1))-MathF.PI/4;
        var (sin,cos)=MathF.SinCos(angle);
        return (new(0,cos,sin),new(0,-sin,cos));
    }

    internal static Structure Mesh(int phase)
    {
        var (along,up)=Pitch(phase);
        var faces=new List<Facet>(48);
        void Box(float l,float r,float near,float far,float bottom,float top,bool fixedHinge=false)
        {
            var depth=fixedHinge?Vector3.UnitY:along;
            var faceUp=fixedHinge?Vector3.UnitZ:up;
            Vector3 At(float x,float d,float z)=>hinge+new Vector3(x,0,0)+depth*d+faceUp*z;
            var a=At(l,near,bottom);var b=At(r,near,bottom);
            var c=At(r,far,bottom);var d=At(l,far,bottom);
            var rise=faceUp*(top-bottom);
            var e=a+rise;var f=b+rise;var g=c+rise;var h=d+rise;
            Quad(a,d,c,b,-faceUp);Quad(e,f,g,h,faceUp);
            Quad(a,b,f,e,-depth);Quad(d,h,g,c,depth);
            Quad(a,e,h,d,-Vector3.UnitX);Quad(b,c,g,f,Vector3.UnitX);
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n)
        {
            faces.Add(new(a,b,c,n));
            faces.Add(new(c,d,a,n));
        }

        Box(1,31,0,Length,-.85f,0);
        // The horizontal hinge strip stays at the back even when the
        // board's projection turns upward. It covers rows 10–12.
        Box(1,31,0,2.3f,-.25f,.12f,fixedHinge:true);
        // The handle has two ends and a low grip, all rotating with the
        // same board. Avoid a solid lump under the handle.
        Box(12,13.25f,5.25f,7.25f,0,1.75f);
        Box(18.75f,20,5.25f,7.25f,0,1.75f);
        Box(12,20,5.5f,7,1.2f,2.4f);
        return new(faces.ToArray(),Width,Height,Depth,raisedParts:true,separateShadowParts:true);
    }

    internal sealed class Material
    {
        readonly (Vector3 Along,Vector3 Up) axes;
        readonly uint[] closed;
        internal Material(int phase,uint[] closed)
        {
            axes=Pitch(phase);
            this.closed=closed;
        }

        // Reuse the closed frame's planks when rotating freely. When
        // the native art foreshortens to one row, the board still has
        // its full grain in a side view. The original angle uses the
        // recorded pixels for the current frame.
        internal uint Sample(Vector3 position,Vector3 normal)
        {
            int x=Math.Clamp((int)MathF.Floor(position.X)-1,0,FrameWidth-1);
            float along=Vector3.Dot(position-hinge,axes.Along);
            int row=11+Math.Clamp((int)MathF.Floor(along/Length*12),0,11);
            uint c=closed[row*FrameWidth+x];
            if(Vector3.Dot(normal,axes.Up)>=-.5f)return c;
            return 0xff000000u | (c&255)*4/5 | ((c>>8&255)*4/5)<<8 | ((c>>16&255)*4/5)<<16;
        }
    }
}

internal sealed partial class Builder
{
    void ShippingBin()
    {
        // The calibrated canvas includes the transparent border. In the
        // visible front the upper board starts at row 17 of that canvas.
        // The floor inside sits below the three exposed rims.
        Box(1,31,1,15.6f,0,3.75f);
        Box(1,31,1,3.2f,3.75f,14);
        Box(1,3,3.2f,12.25f,3.75f,14);
        Box(29,31,3.2f,12.25f,3.75f,14);
        (float X,float Z)[] rear={(1,14),(2,14),(30,14),(31,14)};
        float Back(float x)=>12.25f+Math.Min(1,Math.Min(x-1,31-x));
        Extrude(12.25f,13.25f,3.75f,0,rear,backAt:Back);
        // The two dark fittings along the back edge seat the fixed hinge.
        foreach(int x in new[]{6,25})Box(x,x+1.5f,12.15f,ShippingLid.HingeDepth,12,14.25f);
    }
}
