using System.Numerics;

namespace StardewPBR;

// The triangle rasterizer is shared with the fixed world. Replacing a pose
// restores exactly the cells it covered. Each contact stores the original
// world point, surface finish and paint, independent of the viewport.
internal sealed partial class ProbeSolids
{
    internal const int Row=512;
    internal Vector4[] PaintData=Array.Empty<Vector4>();
    internal int Count=>covered.Count;
    readonly List<(int Index,float Original)> covered=new();
    readonly HashSet<int> rows=new();
    internal IEnumerable<int> ChangedRows=>rows;
    ModelInstance[]? moving;
    CeilingLamp? fixture;
    float power;

    void Add(int index,Vector4 point,Vector4 color,Vector4 normal)
    {
        int slot=-(int)Cells[index]-1;
        if(slot<0)
        {
            slot=covered.Count;
            covered.Add((index,Cells[index]));
            rows.Add(index/Width);
            Cells[index]=-1-slot;
            if(PaintData.Length<3*(slot+1))
                Array.Resize(ref PaintData,Math.Max(3*Row,2*PaintData.Length));
        }
        PaintData[3*slot]=point;
        PaintData[3*slot+1]=color;
        PaintData[3*slot+2]=normal;
    }

    void Paint(int index,Cutout art,Vector3 point)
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
        n=n.LengthSquared()>1e-8f?Vector3.Normalize(n):Vector3.UnitY;
        Add(index,new(point,art.IsFarmer?2:1),new(pigment,material.Metal),new(n,material.Rough));
    }

    void Panel(Vector2 center,float height,CeilingLamp lamp)
    {
        int z=(int)MathF.Floor((height-lattice.Low.Z)/Pitch);
        if((uint)z>=Z)return;
        float radius=lamp.Size*.5f;
        for(int y=Math.Max(0,(int)((center.Y-radius)/Pitch));y<Y && y*Pitch<center.Y+radius;y++)
        for(int x=Math.Max(0,(int)((center.X-radius)/Pitch));x<X && x*Pitch<center.X+radius;x++)
        {
            var at=new Vector2(x+.5f,y+.5f)*Pitch;
            var q=Vector2.Abs(at-center)/radius;
            float d=lamp.Shape switch {
                CeilingShape.Strip=>Math.Max(q.X,q.Y/.22f),
                CeilingShape.Twin=>Math.Max(q.X,Math.Abs(q.Y-.30f)/.18f),
                CeilingShape.Ring=>Math.Abs(q.Length()-.59f)/.18f,
                _=>Math.Max(q.X,q.Y)};
            if(d>1)continue;
            // The four direct-light samples share the panel's total power.
            // Keep the emitted energy constant when changing its area.
            float fraction=lamp.Shape switch {
                CeilingShape.Strip=>.22f,CeilingShape.Twin=>.36f,CeilingShape.Ring=>.334f,_=>1};
            float density=CeilingPanel.Width/lamp.Size;
            var radiance=lamp.Color*(power*density*density/fraction);
            Add(x+X*(y+Y*z),new(at.X,at.Y,height,3),new(radiance,0),new(-Vector3.UnitZ,1));
        }
    }

    internal bool Update(GpuFrame data)
    {
        var lamp=data.Fixtures.Any(e=>e.Ceiling)?data.Settings.Ceiling:null;
        float gain=lamp==null?0:CeilingPanel.Gain(data.Sky)*lamp.Power*.01f;
        if(ReferenceEquals(moving,data.Moving) && fixture==lamp && gain==power)return false;
        rows.Clear();
        foreach(var (index,original) in covered)
        {
            Cells[index]=original;
            rows.Add(index/Width);
        }
        covered.Clear();
        moving=data.Moving;fixture=lamp;power=gain;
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
                Raster((verts[ix[i]]+shift)/Pitch,(verts[ix[i+1]]+shift)/Pitch,
                    (verts[ix[i+2]]+shift)/Pitch,-1,body);
        }
        if(lamp!=null && gain>0)
        {
            var scene=data.World!;
            foreach(var center in scene.Frame.World.CeilingCenters)
                if(data.Fixtures.Any(e=>e.Ceiling && Vector2.DistanceSquared(center,new(e.Point.X,e.Point.Y))<=lamp.Size*lamp.Size*.25f))
                    Panel(center,scene.PanelHeight,lamp);
        }
        return rows.Count>0;
    }
}

internal sealed unsafe partial class ShadowDevice
{
    readonly Image poseData=new(),poseLight=new(){Half=true};
    ProbeSolids? contacts;
    int poseShade=-1;

    void ShadeContacts(GpuFrame data)
    {
        var map=contacts!;
        bool changed=map.Update(data);
        if(changed)
        {
            volumeWarm=1;
            Unit(0);bindTexture(Texture,volumeSolids.Id);
            var upload=(delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D");
            fixed(float* source=map.Cells)
                foreach(int row in map.ChangedRows)
                    upload(Texture,0,0,row,volumeSolids.W,1,0x1903,Float,source+row*volumeSolids.W);
        }
        if(map.Count==0 || !changed && poseShade==ProbePasses)return;
        poseShade=ProbePasses;
        const int width=ProbeSolids.Row;
        int h=(map.Count+width-1)/width;
        if(changed)
        {
            Unit(11);
            Texels(poseData,3*width,h,map.PaintData);
            Allocate(poseLight,width,h,false);
            MeasureVolume();
        }
        use(probeProgram);
        BindSenders(data);
        Unit(11);bindTexture(Texture,poseData.Id);
        triple(P("frontSize"),poseData.W,h,map.Count);
        DrawProbe(0,0,width,h,3,poseLight);
    }
}
