using System.Numerics;

namespace StardewPBR;

internal sealed record CubePicture(int Level,int X,int Y,int Z,int Width,int Height,int Depth,int Size,
    Vector3 Position,Vector4[] Slice,Vector4[]?[] Faces,byte[]?[] Targets,bool Merged,int LastLevel)
{
    // Normalize the solid-angle sum on the actual cube lattice. The
    // continuum factor 6/pi makes a uniform 4 x 4 face 1.53% too bright.
    // All six faces share the same four quadrants and diagonal symmetry.
    internal static float SliceGain(int size)
    {
        if(size==1)return 1;
        double sum=0;
        for(int i=1;i<size;i+=2)
        for(int j=1;j<=i;j+=2)
        {
            double q=1+(double)(i*i+j*j)/(size*size);
            sum+=(i==j?4:8)/(q*Math.Sqrt(q));
        }
        return (float)(size*size/sum);
    }

    internal string Label(int face,int i)
    {
        if(Merged)return Level==LastLevel?$"L{Level} interval":$"L{Level} through L{LastLevel}";
        int target=Targets[face]![i];
        string hit=(target & 15) switch {
            1=>"Ground",2=>"Surface",3=>"Ceiling",4=>"Yard",5=>"Sky",6=>"Beyond map",7=>"Actor",8=>"Farmer",9=>"Ceiling light",_=>"No hit"};
        return target>=16?hit+" *":hit;
    }
}

internal sealed unsafe partial class ShadowDevice
{
    internal CubePicture? CubeView {get;private set;}
    internal int GridLevel {get;private set;}=ProbeLattice.Levels-1;
    internal Vector3 GridPick {get;private set;}=new(.25f,.75f,.75f);
    bool WaitingForCube=>Watching==LightImage.Grid && CubeView==null;
    internal bool MergedRays {get;private set;}
    internal void ShowMergedRays(bool value)
    {
        if(value==MergedRays)return;
        MergedRays=value;
        SelectCube(GridLevel,GridPick);
    }
    internal void SelectCube(int level,Vector3 position)
    {
        GridLevel=Math.Clamp(level,0,Quality.Levels-1);
        GridPick=Vector3.Clamp(position,Vector3.Zero,new(.99999f));
        CubeView=null;imageDue=0;
        RepaintLighting();
    }
    CubePicture? BeginCubeRead(ProbeLattice.Layer l,int level,Image result,int offset)
    {
        if(Watching!=LightImage.Grid || level!=GridLevel ||
           CubeView!=null && Environment.TickCount64<imageDue)return null;
        int x=(int)(GridPick.X*l.X),y=(int)(GridPick.Y*l.Y),z=l.Slice(GridPick.Z);
        var faces=new Vector4[]?[6];
        var g=Lattice!;
        Vector3 position=g.Center(level,x,y,z);

        // First-hit photographs start at the probe, even if the first
        // surface is closer than this layer's interval. Only omit faces
        // looking out from the top/bottom endpoint of the capture.
        bool Visible(int i)=>MergedRays?l.Keeps(x,y,z,i):
            !(i==4 && z==l.Z-1 || i==5 && z==0);
        // The merged view reads the very atlas the next pass will use.
        // The first-hit view traces only the retained faces of this node.
        if(!MergedRays)
        {
            int count=0;
            for(int i=0;i<6;i++)if(Visible(i))count++;
            Unit(11);
            int width=l.Size*Math.Max(1,count);
            if(!InspectTexture(inspectRay,width,l.Size) || !InspectTexture(inspectHit,width,l.Size))return null;
            VolumeBind(11,null);
            number(V("stage"),5);
            int col=0;
            for(int i=0;i<6;i++)
            {
                if(!Visible(i))continue;
                V4("picked",new(position,i));
                DrawProbe(col++*l.Size,0,l.Size,l.Size,-1,inspectRay,inspectHit);
            }
        }
        int left=0;
        var targets=new byte[]?[6];
        for(int i=0;i<6;i++)
        {
            if(!Visible(i))continue;
            if(MergedRays)
            {
                faces[i]=ReadLight(result,l.Size,l.Size,offset+y*l.Size,i*Page+x*l.Size);
                continue;
            }
            faces[i]=ReadLight(inspectRay,l.Size,l.Size,0,left);
            left+=l.Size;
            var hits=ReadLight(inspectHit,l.Size,l.Size,0,left-l.Size);
            var ids=targets[i]=new byte[hits.Length];
            for(int j=0;j<hits.Length;j++)
            {
                var p=hits[j];
                if(p.W<=0)continue;
                int hit=p.Z< -6500?9:p.Z< -5500?8:p.Z< -4500?7:p.Z< -2500?5:p.Z< -1500?
                    (p.X<0 || p.Y<0 || p.X>=1 || p.Y>=1?6:4):p.Z>1500?3:
                    Math.Abs(p.Z)<=volumeDims.W?1:2;
                ids[j]=(byte)(hit+(p.W>=l.Near && p.W<l.Far?16:0));
            }
        }
        return new(level,x,y,z,l.X,l.Y,l.Z,l.Size,g.Address(level,x,y,z),new Vector4[l.X*l.Y],faces,targets,MergedRays,Quality.Levels-1);
    }
    void FinishCubeRead(ProbeLattice.Layer l,CubePicture view,Image src,int offset)
    {
        int step=Math.Min(l.Size,2),width=l.X*step*6;
        var reduced=ReadLight(src,width,l.Y*step,offset);
        for(int i=0;i<view.Slice.Length;i++)
        {

            for(int d=0;d<6;d++)
            {
                int a=step*(d*l.X+i%l.X+width*(i/l.X)),b=a+width;
                view.Slice[i]+=step==1?reduced[a]/6:(reduced[a]+reduced[a+1]+reduced[b]+reduced[b+1])/24;
            }
        }
        CubeView=view;imageDue=Environment.TickCount64+350;
    }
}
