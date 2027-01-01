using System.Numerics;

namespace StardewPBR;

// Mark every 8 x 8 map square touched by a changed disk. A square is a
// conservative dispatch unit only. Lighting still uses each real receiver
// point, material, emitter and depth map in the ordinary direct pass.
internal sealed class LightFootprints
{
    internal const int Side=8;
    internal int Width {get;private set;}
    internal int Height {get;private set;}
    internal float[] Pixels {get;private set;}=Array.Empty<float>();

    internal void Shadow(Vector3 a,Vector3 b,Vector3 sun,float floor,float scale,bool lit)
    {
        float pad=4+4/Math.Max(.01f,sun.Z);
        var shift=lit && sun.Z>.001f?-sun*((b.Z-floor+4)*scale/sun.Z):Vector3.Zero;
        a+=Vector3.Min(shift,Vector3.Zero)-new Vector3(pad);
        b+=Vector3.Max(shift,Vector3.Zero)+new Vector3(pad);
        int left=Math.Max(0,(int)MathF.Floor(a.X/Side));
        int right=Math.Min(Width-1,(int)MathF.Floor(b.X/Side));
        int top=Math.Max(0,(int)MathF.Floor(a.Y/Side));
        int bottom=Math.Min(Height-1,(int)MathF.Floor(b.Y/Side));
        if(left<=right)for(int y=top;y<=bottom;y++)Array.Fill(Pixels,1f,y*Width+left,right-left+1);
    }

    internal void Build(int width,int height,ReadOnlySpan<Vector3> lights)
    {
        Width=(width+Side-1)/Side;
        Height=(height+Side-1)/Side;
        int n=Width*Height;
        if(Pixels.Length<n)Pixels=new float[n];
        else Array.Clear(Pixels,0,n);
        foreach(var light in lights)
        {
            float r=light.Z+.01f;
            int left=Math.Max(0,(int)MathF.Floor((light.X-r)/Side));
            int right=Math.Min(Width-1,(int)MathF.Floor((light.X+r)/Side));
            int top=Math.Max(0,(int)MathF.Floor((light.Y-r)/Side));
            int bottom=Math.Min(Height-1,(int)MathF.Floor((light.Y+r)/Side));
            for(int y=top;y<=bottom;y++)
            {
                float dy=light.Y-Math.Clamp(light.Y,y*Side,(y+1)*Side);
                float span=MathF.Sqrt(Math.Max(0,r*r-dy*dy));
                int a=Math.Max(left,(int)MathF.Floor((light.X-span)/Side));
                int b=Math.Min(right,(int)MathF.Floor((light.X+span)/Side));
                if(a<=b)Array.Fill(Pixels,1f,y*Width+a,b-a+1);
            }
        }
    }
}

internal sealed unsafe partial class ShadowDevice
{
    readonly LightFootprints footprints=new();
    readonly Image affectedLights=new(){Scalar=true};
    // Larger unions share one world-space lookup, including the swept
    // footprints of props inside a moving sun projection.
    const int InlineLamps=4;
    Vector3[] dirtyLamps=new Vector3[InlineLamps];
    internal int FootprintUploads {get;private set;}

    void SendLightChanges(ProbeSolids map,int count,GpuFrame? swept)
    {
        if(swept==null && count<=InlineLamps)
        {
            number(P("dirtyCount"),count);
            if(count>0)fixed(Vector3* disks=dirtyLamps)
                ((delegate* unmanaged<int,int,float*,void>)gl.Get("Uniform3fv"))(P("dirtyLamps[0]"),count,(float*)disks);
            return;
        }
        footprints.Build(map.X,map.Y,dirtyLamps.AsSpan(0,count));
        if(swept!=null)
            foreach(var (a,b) in map.Swept)
                footprints.Shadow(a,b,swept.Sky.Direction,Lattice!.Low.Z,swept.Scale.ZScale,
                    swept.Shadows && swept.Sky.Beam!=Vector3.Zero);
        // Desktop GL has sixteen fragment samplers. Stage 3 obtains its
        // finishes from the surface sheet and can borrow the chart binding.
        Unit(15);
        Allocate(affectedLights,footprints.Width,footprints.Height,false);
        fixed(float* pixels=footprints.Pixels)
            ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                (Texture,0,0,0,footprints.Width,footprints.Height,0x1903,Float,pixels);
        triple(P("dirtyGrid"),footprints.Width,footprints.Height,LightFootprints.Side);
        number(P("dirtyCount"),InlineLamps+1);
        FootprintUploads++;
    }
}
