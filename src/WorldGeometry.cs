using System.Numerics;

namespace StardewPBR;

// Snapshot these on the game thread. A zero entry in Frame.Owner means
// "not visible from here", never "there is no object at this tile".
internal sealed class WorldGeometry
{
    public uint[]? Rock;
    public readonly Dictionary<int,Cutout> Paint = new();
    public readonly Dictionary<int,Cutout> Signs = new();
    public readonly Dictionary<(int,int),FenceCell> Fences = new();
    public readonly HashSet<int> FenceOwners = new();

    public void Fence(FenceCell cell)
    {
        Fences[(cell.X,cell.Y)]=cell;
        FenceOwners.Add(cell.Owner);
    }

    // Two 20-pixel backdrops on adjacent 16-pixel tiles share a plane.
    // Keep both borders and the pointer, without resizing the product.
    public void FitBackdrop(int id)
    {
        var source=Signs[id];
        var target=new Cutout(source.X,source.Y,16,source.Height)
            {AnchorX=source.AnchorX,AnchorY=source.AnchorY};
        for(int y=source.Y-source.Height;y<source.Y;y++)
        for(int x=-8;x<8;x++)
        {
            int u=x switch { < -3=>x-2, > 2=>x+2, _=>x };
            uint color=source.Pixel(source.X+u,y);
            if(color!=0)target.Paint(target.X+x,y,color);
        }
        Signs[id]=target;
    }

    // The icon projects to its original pixel rectangle, but the two
    // planes are attached to the machine rather than rooted in the dirt.
    public void Sign(int id,Cutout panel,int center,int foot,bool item)
    {
        panel.AnchorX=center;
        panel.AnchorY=foot+(item?1:0);
        Signs[id]=panel;
    }
}

[Flags]
internal enum Links { None=0, West=1, East=2, North=4, South=8 }
internal readonly record struct FenceCell(int Owner,int X,int Y,Links Links,bool Gate,bool Open,uint Ink);
internal readonly record struct Timber(int Owner,Vector3 Lo,Vector3 Hi,uint Ink);

// Keep horizontal rails as suspended volumes. A height field alone would
// turn every fence into a solid wall extending down to the dirt.
internal sealed class FenceGeometry
{
    public readonly List<Timber> Parts=new();
    readonly Dictionary<int,List<int>> columns=new();
    readonly int width;
    public FenceGeometry(int w,int h,WorldGeometry data,Terrain? land)
    {
        width=w;
        foreach(var cell in data.Fences.Values)
        {
            int x=cell.X,y=cell.Y;
            float z=land?.Support(x,y+4)??0;
            void Box(int ax,int ay,int bx,int by,int low,int high,uint ink)
            {
                var a=new Vector3(Math.Min(ax,bx),Math.Min(ay,by)+z,z+low);
                var b=new Vector3(Math.Max(ax,bx),Math.Max(ay,by)+z,z+high);
                int id=Parts.Count;
                Parts.Add(new(cell.Owner,a,b,ink));
                for(int v=Math.Max(0,(int)a.Y);v<Math.Min(h,b.Y);v++)
                for(int u=Math.Max(0,(int)a.X);u<Math.Min(w,(int)b.X);u++)
                {
                    int i=v*w+u;
                    if(!columns.TryGetValue(i,out var list))columns[i]=list=new(2);
                    list.Add(id);
                }
            }
            void Rail(int ax,int ay,int bx,int by,bool gate)
            {
                int dx=ax==bx?1:0,dy=ay==by?1:0;
                Box(ax-dx,ay-dy,bx+dx,by+dy,8,11,cell.Ink);
                if(!gate)Box(ax-dx,ay-dy,bx+dx,by+dy,3,5,cell.Ink);
            }
            if(cell.Gate && cell.Links!=Links.None)
            {
                // The end posts belong to the adjoining fence tiles.
                bool alongX=(cell.Links&(Links.West|Links.East))!=0;
                int dx=alongX?1:0,dy=1-dx;
                bool first=(cell.Links&(alongX?Links.West:Links.North))!=0;
                bool last=(cell.Links&(alongX?Links.East:Links.South))!=0;
                bool pairedStart=data.Fences.TryGetValue((x-16*dx,y-16*dy),out var a) && a.Gate;
                bool pairedEnd=data.Fences.TryGetValue((x+16*dx,y+16*dy),out var b) && b.Gate;
                int side=first && !pairedStart?-1:1;
                int ax=x+side*14*dx,ay=y+side*14*dy;
                // For double gates, hinge on the two OUTSIDE posts. Both
                // leaves end at their shared boundary when closed.
                int span=pairedStart || pairedEnd?22:first && last?28:16;
                int bx=ax+(cell.Open?dy:-side*dx)*span,by=ay+(cell.Open?dx:-side*dy)*span;
                Rail(ax,ay,bx,by,true);
                Box(bx-1,by-1,bx+1,by+1,7,12,0xffaeada7u);
                continue;
            }
            Box(x-2,y-2,x+2,y+2,0,14,cell.Ink);
            Box(x-2,y-2,x+2,y+2,14,15,cell.Ink);
            void Link(Links dir,int dx,int dy)
            {
                if((cell.Links&dir)==0 ||
                    !data.Fences.TryGetValue((x+dx*16,y+dy*16),out var other) || other.Gate)return;
                Rail(x+dx*2,y+dy*2,x+dx*8,y+dy*8,false);
            }
            Link(Links.West,-1,0);Link(Links.East,1,0);
            Link(Links.North,0,-1);Link(Links.South,0,1);
        }
    }
    public IEnumerable<int> Occupied=>columns.Keys;
    public bool Blocks(int i,float z,int except)
    {
        if(columns.TryGetValue(i,out var list))
            foreach(int index in list)
            {
                var p=Parts[index];
                if(p.Owner!=except && z>=p.Lo.Z && z<p.Hi.Z)return true;
            }
        return false;
    }

    public void Apply(Scene scene)
    {
        foreach(var p in Parts)
        for(int y=Math.Max(0,(int)MathF.Floor(p.Lo.Y-p.Hi.Z));y<Math.Min(scene.H,p.Hi.Y-p.Lo.Z);y++)
        for(int x=Math.Max(0,(int)p.Lo.X);x<Math.Min(width,p.Hi.X);x++)
        {
            int i=y*width+x;
            if(!scene.Frame.World.FenceOwners.Contains(scene.Frame.Owner[i]))continue;
            float front=p.Hi.Y-y-.5f;
            float z=MathF.Min(front,p.Hi.Z);
            if(z<scene.Height[i])continue;
            scene.Height[i]=z;
            scene.SurfaceNormal[i]=scene.Normal[i]=front>p.Hi.Z?Vector3.UnitZ:Vector3.UnitY;
        }
    }
}
