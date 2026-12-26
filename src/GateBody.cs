using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// A gate is a suspended arm and a narrow latch. Store the solid once in
// map coordinates, independent of the ground elevation and of how much of
// the native art is hidden behind a post. Snap exactly as Fence.draw does.
internal sealed class GateBody
{
    internal readonly Timber[] Parts;
    internal readonly Vector3 MinPoint,MaxPoint;

    internal GateBody(FenceCell cell,bool pairedStart,bool pairedEnd)
    {
        int x=cell.X,y=cell.Y;
        // The end posts belong to the adjoining fence tiles.
        bool alongX=(cell.Links&(Links.West|Links.East))!=0;
        int dx=alongX?1:0,dy=1-dx;
        bool first=(cell.Links&(alongX?Links.West:Links.North))!=0;
        bool last=(cell.Links&(alongX?Links.East:Links.South))!=0;
        // A single tile between posts draws two leaves, not one long
        // arm. Paired gates own one full leaf apiece. East-west runs
        // open toward the north, north-south runs toward the east.
        bool paired=pairedStart || pairedEnd;
        bool split=first && last && !paired;
        int count=split?2:1;
        int span=paired?22:split?14:16;
        Parts=new Timber[count*2];
        MinPoint=new(float.PositiveInfinity);
        MaxPoint=new(float.NegativeInfinity);
        for(int leaf=0;leaf<count;leaf++)
        {
            int side=leaf==0 && first && !pairedStart?-1:1;
            int ax=x+side*14*dx,ay=y+side*14*dy;
            int bx=ax+(cell.Open?dy:-side*dx)*span,by=ay+(cell.Open?-dx:-side*dy)*span;
            int rx=ax==bx?1:0,ry=ay==by?1:0;
            Parts[leaf*2]=new(cell.Owner,new(Min(ax,bx)-rx,Min(ay,by)-ry,8),
                new(Max(ax,bx)+rx,Max(ay,by)+ry,11),cell.Ink);
            Parts[leaf*2+1]=new(cell.Owner,new(bx-1,by-1,7),new(bx+1,by+1,12),0xffaeada7u);
        }
        foreach(var part in Parts)
        {
            MinPoint=Vector3.Min(MinPoint,part.Lo);
            MaxPoint=Vector3.Max(MaxPoint,part.Hi);
        }
    }

    internal Cutout Silhouette(FenceCell cell)
    {
        int left=(int)MinPoint.X,right=(int)MaxPoint.X;
        int top=(int)(MinPoint.Y-MaxPoint.Z),bottom=(int)(MaxPoint.Y-MinPoint.Z);
        var art=new Cutout(left+(right-left)/2,bottom,right-left,bottom-top)
            {AnchorX=cell.X,AnchorY=cell.SupportY,Gate=this};
        void Fill(in Timber p)
        {
            for(int y=(int)(p.Lo.Y-p.Hi.Z);y<p.Hi.Y-p.Lo.Z;y++)
            for(int x=(int)p.Lo.X;x<p.Hi.X;x++)art.Paint(x,y,p.Ink);
        }
        foreach(var part in Parts)Fill(part);
        return art;
    }

    // Native sprites can extend a few pixels past the physical arm.
    // Clamp those pixels to the nearest edge instead of projecting the
    // entire gate onto a plane through the centre of its tile.
    internal float Height(int x,int y,out Vector3 normal)
    {
        float best=float.PositiveInfinity,height=0;
        normal=Vector3.UnitZ;
        foreach(var part in Parts)
        {
            float dx=Max(0,Max(part.Lo.X-x-.5f,x+.5f-part.Hi.X));
            float dy=Max(0,Max(part.Lo.Y-part.Hi.Z-y-.5f,y+.5f-part.Hi.Y+part.Lo.Z));
            float distance=dx*dx+dy*dy;
            float front=part.Hi.Y-y-.5f;
            float z=Math.Clamp(front,part.Lo.Z,part.Hi.Z);
            if(distance>best || distance==best && z<=height)continue;
            best=distance;
            height=z;
            normal=front>part.Hi.Z?Vector3.UnitZ:Vector3.UnitY;
        }
        return height;
    }

    internal bool Blocks(Vector3 p,Vector3 ray)
    {
        static bool Slab(float a,float b,float low,float high,ref float from,ref float to)
        {
            if(Abs(b)<1e-6f)return a>=low && a<high;
            float t0=(low-a)/b,t1=(high-a)/b;
            from=Max(from,Min(t0,t1));to=Min(to,Max(t0,t1));
            return from<to;
        }
        bool Cross(in Timber bar)
        {
            float from=.00001f,to=.99999f;
            return Slab(p.X,ray.X,bar.Lo.X,bar.Hi.X,ref from,ref to) &&
                Slab(p.Y,ray.Y,bar.Lo.Y,bar.Hi.Y,ref from,ref to) &&
                Slab(p.Z,ray.Z,bar.Lo.Z,bar.Hi.Z,ref from,ref to);
        }
        foreach(var part in Parts)if(Cross(part))return true;
        return false;
    }

    public void Project(float[] mask,int width,int height,float sx,float sy,float softness)
    {
        void Cast(in Timber p)
        {
            int steps=(int)Ceiling((p.Hi.Z-p.Lo.Z)*Max(Abs(sx),Abs(sy)));
            for(int j=0;j<=steps;j++)
            {
                float z=steps==0?p.Lo.Z:p.Lo.Z+(p.Hi.Z-p.Lo.Z)*j/steps;
                int dx=(int)Round(z*sx),dy=(int)Round(z*sy);
                int left=Math.Max(0,(int)p.Lo.X+dx),right=Math.Min(width,(int)p.Hi.X+dx);
                int top=Math.Max(0,(int)p.Lo.Y+dy),bottom=Math.Min(height,(int)p.Hi.Y+dy);
                float edge=Min(.52f,softness*z);
                for(int y=top;y<bottom;y++)
                for(int x=left;x<right;x++)
                {
                    int k=y*width+x;
                    mask[k]=Max(mask[k],.86f);
                    if(x==left && x>0)mask[k-1]=Max(mask[k-1],edge);
                    if(x==right-1 && x+1<width)mask[k+1]=Max(mask[k+1],edge);
                    if(y==top && y>0)mask[k-width]=Max(mask[k-width],edge);
                    if(y==bottom-1 && y+1<height)mask[k+width]=Max(mask[k+width],edge);
                }
            }
        }
        foreach(var part in Parts)Cast(part);
    }
}
