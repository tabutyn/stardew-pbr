using System.Numerics;

namespace StardewPBR;

internal sealed record CubePicture(int Level,int X,int Y,int Z,int Width,int Height,int Depth,int Size,
    Vector3 Position,Vector4[] Slice,Vector4[]?[] Faces,byte[]?[] Targets,bool Merged)
{
    internal string Label(int face,int i)
    {
        if(Merged)return Level==6?"L6 interval":$"L{Level} through L6";
        int target=Targets[face]![i];
        string hit=(target & 15) switch {
            1=>"Ground",2=>"Surface",3=>"Ceiling",4=>"Yard",5=>"Sky",6=>"Beyond map",_=>"No hit"};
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
        GridLevel=Math.Clamp(level,0,ProbeLattice.Levels-1);
        GridPick=Vector3.Clamp(position,Vector3.Zero,new(.99999f));
        CubeView=null;imageDue=0;
        RepaintLighting();
    }
    CubePicture? BeginCubeRead(ProbeLattice.Layer l,int level,Image result)
    {
        if(Watching!=LightImage.Grid || level!=GridLevel ||
           CubeView!=null && Environment.TickCount64<imageDue)return null;
        int x=(int)(GridPick.X*l.X),y=(int)(GridPick.Y*l.Y),z=(int)(GridPick.Z*l.Z);
        var faces=new Vector4[]?[6];
        var g=Lattice!;
        Vector3 position=g.Low+g.Span*l.Center(x,y,z);
        int first=6*l.Id(x,y,z);
        // The merged view reads the very atlas the next pass will use.
        // The first-hit view traces only the retained faces of this node.
        if(!MergedRays)
        {
            int count=0;
            for(int i=0;i<6;i++)if(l.Slots[first+i]>=0)count++;
            Unit(11);
            Allocate(inspectRay,l.Size*Math.Max(1,count),l.Size,false);
            Allocate(inspectHit,l.Size*Math.Max(1,count),l.Size,false);
            VolumeBind(11,null);
            number(V("stage"),5);
            int col=0;
            for(int i=0;i<6;i++)
            {
                if(l.Slots[first+i]<0)continue;
                V4("picked",new(position,i));
                DrawProbe(col++*l.Size,0,l.Size,l.Size,-1,inspectRay,inspectHit);
            }
        }
        int left=0;
        var targets=CubeView?.Targets??new byte[]?[6];
        for(int i=0;i<6;i++)
        {
            int s=l.Slots[first+i];
            if(s<0)continue;
            if(MergedRays)
            {
                faces[i]=ReadLight(result,l.Size,l.Size,s/l.Cols*l.Size,s%l.Cols*l.Size);
                continue;
            }
            faces[i]=ReadLight(inspectRay,l.Size,l.Size,0,left);
            left+=l.Size;
            if(targets[i]!=null)continue;
            var hits=ReadLight(inspectHit,l.Size,l.Size,0,left-l.Size);
            var ids=targets[i]=new byte[hits.Length];
            for(int j=0;j<hits.Length;j++)
            {
                var p=hits[j];
                if(p.W<=0)continue;
                int hit=p.Z< -2500?5:p.Z< -1500?
                    (p.X<0 || p.Y<0 || p.X>=1 || p.Y>=1?6:4):p.Z>1500?3:
                    Math.Abs(p.Z)<=volumeDims.W?1:2;
                ids[j]=(byte)(hit+(p.W>=l.Near && p.W<l.Far?16:0));
            }
        }
        return new(level,x,y,z,l.X,l.Y,l.Z,l.Size,position,new Vector4[l.X*l.Y],faces,targets,MergedRays);
    }
    void FinishCubeRead(ProbeLattice.Layer l,CubePicture view,Image src)
    {
        var reduced=ReadLight(src,l.Cols*2,l.Rows*2);
        for(int i=0;i<view.Slice.Length;i++)
        {
            int k=6*(view.Z*view.Slice.Length+i);
            for(int d=0;d<6;d++)
            {
                int slot=l.Slots[k+d];
                if(slot<0)continue;
                int a=(slot%l.Cols)*2+slot/l.Cols*4*l.Cols,b=a+2*l.Cols;
                view.Slice[i]+=(reduced[a]+reduced[a+1]+reduced[b]+reduced[b+1])/24;
            }
        }
        CubeView=view;imageDue=Environment.TickCount64+350;
    }
}
