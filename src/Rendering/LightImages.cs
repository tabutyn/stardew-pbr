using System.Numerics;

namespace StardewPBR;

// Inspection reads only completed production passes. Never bind the inspection
// texture as lighting input. A readback is requested explicitly by the X panel.
internal enum LightImage { Off, Grid, Sites, Sending, Received, Ceiling, Window, Wall, Texture, Shadow, Yard }
internal static class LightImages
{
    internal static string Name(this LightImage source)=>source switch {
        LightImage.Sites=>"Surface probes",LightImage.Grid=>"3D probe grid",LightImage.Sending=>"Outgoing light", LightImage.Received=>"Returned light",
        LightImage.Ceiling=>"Ceiling probes", LightImage.Window=>"Through windows",
        LightImage.Wall=>"Front wall", LightImage.Texture=>"Farm texture",
        LightImage.Shadow=>"Sun visibility", LightImage.Yard=>"Lit ground", _=>"Off"};
    internal static bool Surface(this LightImage source)=>source is LightImage.Sending or LightImage.Received;
    internal static Vector4 YardPixel(OutsideGround.SunPatch yard,int i,Sky sky,LightImage source)
    {
        var p=yard.Texels[i];
        Vector3 rgb=new(p.X,p.Y,p.Z);
        if(source==LightImage.Shadow)rgb=new(p.W);
        if(source==LightImage.Yard)rgb*=sky.WindowSky+sky.WindowGround*p.W;
        return new(rgb,p.W);
    }
}

internal sealed record LightPicture(LightImage Mode,int Width,int Height,Vector4[] Pixels,int X,int Y,
    Vector4[][]? Directions=null,int OriginX=0,int OriginY=0)
{
    internal SiteInfo? Sites {get;init;}
}

internal sealed unsafe partial class ShadowDevice
{
    internal LightImage Watching {get;private set;}
    internal LightPicture? Picture {get;private set;}
    int pickX=-1,pickY=-1;
    bool newSelection;
    long imageDue;
    bool settledImage;
    Vector4[][]? directions;
    internal void Watch(LightImage mode,int x=-1,int y=-1)
    {
        if(mode==Watching && x==pickX && y==pickY)return;
        Watching=mode;pickX=x;pickY=y;CubeView=null;
        Picture=null;directions=null;imageDue=0;
        newSelection=mode!=LightImage.Off;
        if(newSelection)RepaintLighting();
    }
    // glReadPixels cannot be issued on the game's GL context. Keep all reads
    // in the private context and restore the depth-only framebuffer state.
    Vector4[] ReadLight(Image image,int w,int h,int y=0,int x=0)
    {
        var values=new Vector4[w*h];
        var readBuffer=(delegate* unmanaged<uint,void>)gl.Get("ReadBuffer");
        attach(Framebuffer,Color,Texture,image.Id,0);
        readBuffer(Color);
        try
        {
            fixed(Vector4* dest=values)
                ((delegate* unmanaged<int,int,int,int,uint,uint,void*,void>)gl.Get("ReadPixels"))(x,y,w,h,RGBA,Float,dest);
        }
        finally
        {
            readBuffer(0);
            attach(Framebuffer,Color,Texture,0,0);
        }
        return values;
    }
    int PickX=>pickX<0?geometry.W/2:Math.Min(geometry.W-1,pickX);
    int PickY=>pickY<0?geometry.H/2:Math.Min(geometry.H-1,pickY);
    void PreparePicture(bool reset)
    {
        if(Watching==LightImage.Off)return;
        if(reset){Picture=null;directions=null;newSelection=true;imageDue=0;}
        if(!newSelection)return;
        newSelection=false;
        if(Watching.Surface() || Watching==LightImage.Ceiling)
        {
            var key=(PickX/PatchSize,PickY/PatchSize);
            if(!dirtyProbes.TryGetValue(key,out var job) || job.Pass!=0)Queue(key);
        }
    }
    bool SelectedPatch(int x,int y)=>x/PatchSize==PickX/PatchSize && y/PatchSize==PickY/PatchSize;
    void InspectInterval(Image output,int layer,int x,int y)
    {
        if(!Watching.Surface() || !SelectedPatch(x,y))return;
        // The ping-pong image is overwritten by the next level. Preserve
        // just the row holding the nearest lattice point in this block.
        int pitch=RadianceCascades.Pitch(layer),side=RadianceCascades.Side(layer),rays=RadianceCascades.Rays(layer);
        int i=(PickX-x)/pitch,j=(PickY-y)/pitch;
        var row=ReadLight(output,side*rays,1,j);
        directions??=new Vector4[RadianceCascades.Levels][];
        var samples=directions[layer]=new Vector4[rays];
        for(int d=0;d<rays;d++)samples[d]=row[d*side+i];
    }
    void InspectCeiling(int x,int y)
    {
        if(Watching!=LightImage.Ceiling || !SelectedPatch(x,y) || ceilingKey is not { } key)return;
        Picture=new(Watching,ceilingMap.W,ceilingMap.H,ReadLight(ceilingMap,ceilingMap.W,ceilingMap.H),
            PickX,PickY,OriginX:key.X/RoomTransport.Pitch,OriginY:key.Y/RoomTransport.Pitch);
    }
    void PublishPicture(GpuFrame data,bool active)
    {
        if(Watching==LightImage.Sites){if(active)InspectSites();else Picture=null;return;}
        if(Watching==LightImage.Grid)return;
        if(Watching==LightImage.Off)return;
        if(!active){Picture=null;return;}
        if(Watching==LightImage.Ceiling)return;
        long now=Environment.TickCount64;
        // Publish the last blend immediately even if it beats the timer.
        if(now<imageDue && (PendingLights || settledImage))return;
        settledImage=!PendingLights;
        imageDue=now+220;
        if(Watching>=LightImage.Texture)
        {
            if(data.Yard is not { } yard){Picture=null;return;}
            var land=yard.Ground;
            var pixels=new Vector4[yard.Texels.Length];
            for(int i=0;i<pixels.Length;i++)pixels[i]=LightImages.YardPixel(yard,i,data.Sky,Watching);
            int x=(int)((land.Transform.X+geometry.W*2)*land.Transform.Z*land.Width);
            int y=(int)((land.Walls.X+land.Walls.Y)*.5f*land.Transform.W*land.Height);
            Picture=new(Watching,land.Width,land.Height,pixels,x,y);
            return;
        }
        Image? image=Watching switch {
            LightImage.Sending=>outgoing,LightImage.Received=>nearBounce,
            LightImage.Window when roomReturn && routesReady=>roomReflect,
            LightImage.Wall when wallRows>0 && roomReturn=>wallLight,_=>null};
        Picture=image==null?null:new(Watching,image.W,image.H,ReadLight(image,image.W,image.H),PickX,PickY,directions);
    }
}
