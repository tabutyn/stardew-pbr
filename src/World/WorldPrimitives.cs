using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Primitive topology has no view, viewport, texture or light dependencies.
// The projection and the shadow indexer only decide how to consume faces.
internal abstract partial class WorldPrimitives
{
    protected Scene scene=null!;
    protected int owner=-1;
    protected Timber timber;
    protected abstract void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,bool underDeck=false,bool unpainted=false,bool rockSide=false,bool paintHiddenGround=false,bool liquid=false,bool transmits=false,uint fixtureInk=0,bool authored=false);
    protected abstract void Cap(Vector3 a,Vector3 b,Vector3 c,Vector3 n,float height);
    protected abstract void BodyFace(Vector3 a,Vector3 b,Vector3 c,Vector3 phase,uint ink);
    internal static Vector3 Placement(Proxy p,float level)=>new(p.Art.X,p.Front+level,level);
    internal static float PropSupport(Scene s,Cutout a)=>s.SheetSupport(a)+(a.AnchorY-a.Y);
    internal static bool Placed(Scene scene,Proxy p)=>p.Solid && p.Width>0 && p.Art.Height>0 &&
        !(scene.Terrain?.Landscape!=null && p.Form is Form.Cliff or Form.Plateau) &&
        !(scene.Terrain!=null && !scene.Frame.DetachedCliffs && p.Art.Kind==Kind.Ridge);

    protected void EmitBody(Cutout art,ActorVolume volume,float front,Vector3 phase)
    {
        uint ink=0;
        void Face(Vector3 a,Vector3 b,Vector3 c)=>BodyFace(a,b,c,phase,ink);
        foreach(var (left,right,row) in art.Rows())
        {
            int y=art.Y-1-row;
            for(int x=left;x<right;x++)
            {
                int step=volume.Step(x,y);
                if(step==0)continue;
                ink=step==1?art.Pixel(x,y):0;
                var a=volume.Corner(x,y,front,1);
                var b=volume.Corner(x+step,y,front,1);
                var c=volume.Corner(x+step,y+step,front,1);
                var d=volume.Corner(x,y+step,front,1);
                var e=volume.Corner(x,y,front,-1);
                var f=volume.Corner(x+step,y,front,-1);
                var g=volume.Corner(x+step,y+step,front,-1);
                var h=volume.Corner(x,y+step,front,-1);
                Face(a,b,c);Face(a,c,d);
                Face(e,h,g);Face(e,g,f);
                if(step==2)continue;
                if(!art.Covers(x,y-1)){Face(b,a,e);Face(b,e,f);}
                if(x+1==right){Face(c,b,f);Face(c,f,g);}
                if(!art.Covers(x,y+1)){Face(d,c,g);Face(d,g,h);}
                if(x==left){Face(a,d,h);Face(a,h,e);}
            }
        }
    }

    protected void Gate(Cutout s,float support)
    {
        if(s.Gate is { } gate)
        {
            int id=owner;
            var offset3=new Vector3(0,support,support);
            void Rail(in Timber b)=>Bar(b with {Owner=id,Lo=b.Lo+offset3,Hi=b.Hi+offset3});
            foreach(var part in gate.Parts)Rail(part);
            timber=default;
        }
    }

    protected void Strip(int l,int r,float y,float z,Vector3 normal)
    {
        Quad(new(l,y,z),new(r,y,z),new(r,y,z+1),new(l,y,z+1),normal);
    }

    protected void Bar(Timber bar)
    {
        owner=bar.Owner;timber=bar;
        if(bar.Oval)
        {
            var center=(bar.Lo+bar.Hi)*.5f;center.Z=bar.Lo.Z;
            var dz=Vector3.UnitZ*(bar.Hi.Z-bar.Lo.Z);
            for(int i=0;i<Timber.OvalSides;i++)
            {
                var start=bar.OvalPoint(i);var end=bar.OvalPoint(i+1);
                var edge=end-start;
                Quad(start,end,end+dz,start+dz,Vector3.Normalize(new Vector3(edge.Y,-edge.X,0)));
                Cap(center,start,end,-Vector3.UnitZ,bar.Lo.Z);
                Cap(center+dz,start+dz,end+dz,Vector3.UnitZ,bar.Hi.Z);
            }
            return;
        }
        if(bar.Bevel>0)
        {
            var lo=bar.Lo;var hi=bar.Hi;float cut=bar.Bevel;
            Span<Vector3> ring=stackalloc Vector3[]{
                new(lo.X+cut,lo.Y,lo.Z),new(hi.X-cut,lo.Y,lo.Z),
                new(hi.X,lo.Y+cut,lo.Z),new(hi.X,hi.Y-cut,lo.Z),
                new(hi.X-cut,hi.Y,lo.Z),new(lo.X+cut,hi.Y,lo.Z),
                new(lo.X,hi.Y-cut,lo.Z),new(lo.X,lo.Y+cut,lo.Z)};
            var center=(lo+hi)*.5f;center.Z=lo.Z;
            var dz=Vector3.UnitZ*(hi.Z-lo.Z);
            for(int i=0;i<ring.Length;i++)
            {
                var start=ring[i];var end=ring[(i+1)%ring.Length];
                var edge=end-start;
                var side=Vector3.Normalize(new Vector3(edge.Y,-edge.X,0));
                Quad(start,end,end+dz,start+dz,side);
                Cap(center,start,end,-Vector3.UnitZ,lo.Z);
                Cap(center+dz,start+dz,end+dz,Vector3.UnitZ,hi.Z);
            }
            return;
        }
        var a=bar.Lo;var b=new Vector3(bar.Hi.X,a.Y,a.Z);
        var c=new Vector3(b.X,bar.Hi.Y,a.Z);var d=new Vector3(a.X,c.Y,a.Z);
        var rise=Vector3.UnitZ*(bar.Hi.Z-a.Z);
        if(bar.Taper>0)
        {
            var u=Vector3.UnitX*bar.CutX;var v=Vector3.UnitY*bar.CutY;
            var aa=a+rise+u+v;var bb=b+rise-u+v;var cc=c+rise-u-v;var dd=d+rise+u-v;
            Quad(a,b,c,d,-Vector3.UnitZ);
            Quad(aa,bb,cc,dd,Vector3.UnitZ);
            Quad(a,b,bb,aa,Vector3.Normalize(new Vector3(0,-rise.Z,v.Y)));
            Quad(c,d,dd,cc,Vector3.Normalize(new Vector3(0,rise.Z,v.Y)));
            Quad(b,c,cc,bb,Vector3.Normalize(new Vector3(rise.Z,0,u.X)));
            Quad(d,a,aa,dd,Vector3.Normalize(new Vector3(-rise.Z,0,u.X)));
            return;
        }
        c.Z+=bar.Grade;d.Z+=bar.Grade;
        var top=bar.TopNormal;
        Quad(a,b,c,d,-top);
        Quad(a+rise,b+rise,c+rise,d+rise,top);
        Quad(a,b,b+rise,a+rise,-Vector3.UnitY);
        Quad(c,d,d+rise,c+rise,Vector3.UnitY);
        Quad(b,c,c+rise,b+rise,Vector3.UnitX);
        Quad(d,a,a+rise,d+rise,-Vector3.UnitX);
    }

    protected void Loft(Proxy p,float baseZ)
    {
        bool round=p.Form is Form.Cylinder or Form.Stone;
        int nx=p.Form==Form.Cliff?Math.Max(1,p.Art.Width/4):round?20:1;
        int ny=p.Form switch {Form.Cliff=>10,Form.Gable=>2,Form.Arch=>8,_=>round?12:1};
        // Split exactly at the diagonal's end and at the crest. No facets
        // should straddle a change of slope, even in a grazing side view.
        if(p.Descending){nx=4;ny=2;}
        if(p.Diagonal){nx=p.Art.Depth<p.Width?2:1;ny=2;}
        Vector3 At(int i,int j)
        {
            float x=p.Art.X+p.Width*i/nx;
            if(p.Diagonal && i==1)x=p.Art.X+p.Art.Depth;
            var (a,b)=p.Limits(x);
            float d=p.Descending && j==1?p.Crest(x)*Proxy.FaceRun/MapGeometry.Lift:
                p.Diagonal && j==1?a+Proxy.FaceRun:a+(b-a)*j/ny;
            return new(x,p.Front-d+baseZ,p.Roof(x,d)+baseZ);
        }
        void Wall(Vector3 a,Vector3 b,Vector3 normal)=>
            Quad(new(a.X,a.Y,baseZ),new(b.X,b.Y,baseZ),b,a,normal);
        for(int i=0;i<nx;i++)
        for(int j=0;j<ny;j++)
        {
            var a=At(i,j);var b=At(i+1,j);var c=At(i+1,j+1);var d=At(i,j+1);
            var mid=(a+b+c+d)*.25f;
            Quad(a,b,c,d,p.RoofNormal(mid.X,p.Front+baseZ-mid.Y));
            // Continuous shelf pieces meet other shelf pieces or an
            // authored cliff. Their internal ends do not draw rock over
            // the painted rock profile or lower land.
            if(j==0 && !p.Art.OpenShelfEnds)Wall(a,b,Vector3.Normalize(new Vector3(a.Y-b.Y,b.X-a.X,0)));
            if(j==ny-1 && !p.Art.OpenShelfEnds)Wall(d,c,Vector3.Normalize(new Vector3(c.Y-d.Y,d.X-c.X,0)));
            if(!round && i==0)Wall(a,d,-Vector3.UnitX);
            if(!round && i==nx-1)Wall(b,c,Vector3.UnitX);
        }
    }

}
