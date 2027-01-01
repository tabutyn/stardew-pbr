using System.Numerics;

namespace StardewPBR;

// The triangle rasterizer is shared with the fixed world. Replacing a pose
// restores exactly the cells it covered. Each contact stores the original
// world point, surface finish and paint, independent of the viewport.
internal sealed partial class ProbeSolids
{
    readonly List<(int Index,int Original)> covered=new();
    bool addingLive;
    ModelInstance[]? moving;
    bool hasBodies;
    internal bool NewPose(GpuFrame data)=>!ReferenceEquals(moving,data.Moving) &&
        (hasBodies || data.WindowActors.Length!=0);
    CeilingLamp? fixture;
    float power;

    void Paint(int index,Cutout art,Vector3 point,Vector3 geometric)
    {
        // Both faces project to the same painted texel. A side triangle
        // projects exactly onto a pixel boundary. Choose the covered side.
        Vector3 p=point-art.BodyOffset;
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y-p.Z);
        if(!art.Covers(x,y))
        {
            if(art.Covers(x-1,y))x--;
            else if(art.Covers(x,y-1))y--;
            else return;
        }
        uint rgba=art.Pixel(x,y);
        if(rgba==0)return;
        var pigment=new Vector3(rgba&255,(rgba>>8)&255,(rgba>>16)&255)/255f;
        var material=art.SurfaceFinish(rgba,true);
        var n=art.LocalNormal(x,y);
        n.Z/=lattice.Scale;
        n=n.LengthSquared()>1e-8f?Vector3.Normalize(n):geometric;
        if(MathF.Abs(Vector3.Dot(n,geometric))<.4f)n=geometric;
        Add(index,new(point,art.IsFarmer?2:1),new(pigment,material.Metal),new(n,material.Rough));
    }

    void Panel(Vector2 center,float height,CeilingLamp lamp)
    {
        int z=(int)MathF.Floor((height-lattice.Low.Z));
        if((uint)z>=Z)return;
        float radius=lamp.Size*.5f;
        for(int y=Math.Max(0,(int)((center.Y-radius)));y<Y && y<center.Y+radius;y++)
        for(int x=Math.Max(0,(int)((center.X-radius)));x<X && x<center.X+radius;x++)
        {
            var at=new Vector2(x+.5f,y+.5f);
            var q=Vector2.Abs(at-center)/radius;
            float d=lamp.Shape switch {
                CeilingShape.Strip=>Math.Max(q.X,q.Y/.22f),
                CeilingShape.Twin=>Math.Max(q.X,Math.Abs(q.Y-.30f)/.18f),
                CeilingShape.Ring=>Math.Abs(q.Length()-.59f)/.18f,
                _=>Math.Max(q.X,q.Y)};
            if(d>1 || !Region.Contains(x,y))continue;
            // The four direct-light samples share the panel's total power.
            // Keep the emitted energy constant when changing its area.
            float fraction=lamp.Shape switch {
                CeilingShape.Strip=>.22f,CeilingShape.Twin=>.36f,CeilingShape.Ring=>.334f,_=>1};
            float density=CeilingPanel.Width/lamp.Size;
            var radiance=lamp.Color*(power*density*density/fraction);
            Add(Cell(x,y,z),new(at.X,at.Y,height,3),new(radiance,0),new(-Vector3.UnitZ,1));
        }
    }

    internal bool Update(GpuFrame data)
    {
        var lamp=data.Fixtures.Any(e=>e.Ceiling)?data.Settings.Ceiling:null;
        float gain=lamp==null?0:CeilingPanel.Gain(data.Sky)*lamp.Power*.01f;
        if(ReferenceEquals(moving,data.Moving) && fixture==lamp && gain==power)return false;
        foreach(var (index,original) in covered)Cells[index]=original;
        Count=FixedCount;Farmers=0;addingLive=true;
        covered.Clear();
        moving=data.Moving;fixture=lamp;power=gain;hasBodies=data.WindowActors.Length!=0;
        int instance=0;
        foreach(var body in data.WindowActors)
        {
            if(body.Flame)continue;
            if(instance>=moving.Length)break;
            var item=moving[instance++];
            var m=item.Model;
            var shift=item.Offset-lattice.Low;
            var verts=m.Vertices;var ix=m.Indices;
            for(int i=0;i<ix.Length;i+=3)
                Raster((verts[ix[i]]+shift),(verts[ix[i+1]]+shift),
                    (verts[ix[i+2]]+shift),-1,body);
        }
        if(lamp!=null && gain>0)
        {
            var scene=data.World!;
            foreach(var center in scene.Frame.World.CeilingCenters)
                if(data.Fixtures.Any(e=>e.Ceiling && Vector2.DistanceSquared(center,new(e.Point.X,e.Point.Y))<=lamp.Size*lamp.Size*.25f))
                    Panel(center,scene.PanelHeight,lamp);
        }
        return true;
    }
}


internal sealed unsafe partial class ShadowDevice
{
    readonly Image poseData=new(),poseLight=new(){Half=true},directSites=new(){Half=true},incomingSites=new(){Half=true};
    ProbeSolids? contacts;
    internal int SurfaceCount=>contacts?.ActiveCount??0;
    internal int FarmerSamples=>contacts?.Farmers??0;
    internal long SurfaceCpuBytes=>contacts?.Storage??0;
    internal long SurfaceGpuBytes=>4L*volumeSolids.W*volumeSolids.H+16L*poseData.W*poseData.H+
        24L*poseLight.W*poseLight.H;
    internal double SurfaceBuildMs {get;private set;}
    internal int SurfaceGeneration {get;private set;}
    ProbeRegion publishedRegion,solving;
    bool surfaceDirty;
    // Freeze the pose and the complete outgoing sheet once per sweep.
    // No slice can see a new pose with light from the old one.
    void BeginSurfaces(GpuFrame data,ProbeRegion region)
    {
        var start=System.Diagnostics.Stopwatch.GetTimestamp();
        solving=region;
        bool fresh=contacts==null || contacts.Region!=region;
        if(contacts==null)contacts=new ProbeSolids(Lattice!,data.Landscape,data.World!,region,data.Sky.Underground);
        else if(fresh)contacts.Move(data.Landscape,region);
        var map=contacts!;
        if(map.Update(data) || fresh)
        {
            Unit(0);
            Allocate(volumeSolids,ProbeSolids.Width,map.GridRows,false);
            fixed(float* src=map.Cells)
                ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                    (Texture,0,0,0,volumeSolids.W,volumeSolids.H,0x1903,Float,src);
            Unit(11);
            Texels(poseData,4*ProbeSolids.Row,map.Rows,map.PaintData);
            foreach(var img in new[]{directSites,incomingSites,poseLight})Allocate(img,2*ProbeSolids.Row,map.Rows,false);
            volumeDims=new(map.X,map.Y,map.Z,1);
            MeasureVolume();
        }
        use(probeProgram);
        BindSenders(data);
        Unit(11);bindTexture(Texture,poseData.Id);
        triple(P("frontSize"),poseData.W,poseData.H,map.Count);
        DrawProbe(0,0,directSites.W,directSites.H,3,directSites);
        SurfaceGeneration++;
        SurfaceBuildMs=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        surfaceDirty=false;
    }
    void ExchangeSurfaces()
    {
        VolumeBind(4,directSites);
        number(V("stage"),6);
        DrawProbe(0,0,poseLight.W,poseLight.H,-1,poseLight,incomingSites);
        VolumeBind(4,poseLight);
    }
}
