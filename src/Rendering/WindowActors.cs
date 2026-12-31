using System.Numerics;
using System.Runtime.InteropServices;

namespace StardewPBR;

// The static probe chart only knows about the wall or floor behind a
// moving body. Project its colored texels separately, in world space, so
// changing the camera doesn't move a source or erase an offscreen caster.
internal sealed unsafe partial class ShadowDevice
{
    readonly record struct DaylightSample(Vector4 Point,Vector4 Color,Vector4 Fixed,Vector4 Moving);
    readonly Image daylightSamples=new();
    List<DaylightSample> litActors=new(),nextActors=new();
    DaylightSample[] sampleBuffer=Array.Empty<DaylightSample>();
    DepthField? lastSolarPose;
    int daylightInfo;
    bool uploadDaylight;

    static Vector4 ProjectSun(Vector3 point,DepthField? sun)
    {
        if(sun==null)return new(0,0,0,-1);
        var uv=Vector3.Transform(point,sun.Views[0].Matrix)*.5f+new Vector3(.5f);
        return new(uv,sun.Bias);
    }

    bool WindowSenders(GpuFrame data)
    {
        bool active=data.Windows.Count>0 && data.Sky.Beam!=default;
        var pose=active?sunPose.Sun:null;
        bool changed=lastSolarPose!=pose;
        lastSolarPose=pose;
        nextActors.Clear();
        if(active && roomReturn)
        {
            var dir=data.Scale.Stored(data.Sky.Direction);
            var actors=data.WindowActors;
            for(int i=0;i<actors.Length;i++)
            {
                var body=actors[i];
                for(int y=body.Y-body.Top;y<body.Y;y++)
                for(int x=body.Left;x<body.Left+body.Width;x++)
                {
                    uint ink=body.Pixel(x,y);
                    if(ink==0)continue;
                    float z=body.LocalHeight(x,y)+data.Supports[i];
                    var p=new Vector3(x+.5f,y+.5f+z,z)+body.BodyOffset;
                    if(z<0 || z>=(data.World?.CeilingHeight??RoomTransport.Height) || !data.Windows.Admits(p,dir))continue;
                    var normal=data.Scale.Normal(body.LocalNormal(x,y));
                    float cosine=Vector3.Dot(normal,data.Sky.Direction);
                    if(cosine<=0)continue;
                    var rgb=new Vector3(ink&255,(ink>>8)&255,(ink>>16)&255)/255f;
                    // Offset only the shadow queries to avoid self-shadowing.
                    var source=p+data.Scale.Stored(normal)*.45f;
                    nextActors.Add(new(new(p,cosine),new(rgb,normal.Z),
                        ProjectSun(source,sunLand.Sun),ProjectSun(source,pose)));
                }
            }
        }
        if(CollectionsMarshal.AsSpan(litActors).SequenceEqual(CollectionsMarshal.AsSpan(nextActors)))return changed;
        (litActors,nextActors)=(nextActors,litActors);
        uploadDaylight=true;
        return true;
    }

    void BindDaylight()
    {
        Unit(3);bindTexture(Texture,sunPose.Depth.Id);
        Unit(8);
        if(litActors.Count==0)bindTexture(Texture,field.Id);
        else if(uploadDaylight)
        {
            // Four RGBA values per sample. Grow to whole rows and keep
            // storage across animation frames, including empty frames.
            int rows=(litActors.Count+63)/64;
            Allocate(daylightSamples,256,Math.Max(daylightSamples.H,rows),false);
            if(sampleBuffer.Length<rows*64)sampleBuffer=new DaylightSample[rows*64];
            litActors.CopyTo(sampleBuffer);
            fixed(DaylightSample* pixels=sampleBuffer)
                ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                    (Texture,0,0,0,256,rows,RGBA,Float,pixels);
            uploadDaylight=false;
        }
        else bindTexture(Texture,daylightSamples.Id);
        triple(daylightInfo,litActors.Count,Math.Max(1,daylightSamples.H),0);
    }
}
