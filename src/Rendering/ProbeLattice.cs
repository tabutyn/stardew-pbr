using System.Numerics;

namespace StardewPBR;

// X, Y and Z are in stored world coordinates, just like the published meshes.
// A direction, distance and cube solid angle are always physical.
internal sealed class ProbeLattice
{
    internal static float Component(Vector3 p,int a)=>a==0?p.X:a==1?p.Y:p.Z;
    internal const int Levels=7;
    internal static readonly float[] Boundaries={0,.015625f,.04f,.085f,.16f,.30f,.55f};
    internal readonly Vector3 Low,Span,Range;
    internal readonly Layer[] Layers=new Layer[Levels];
    internal readonly float Scale;
    // One 512 x 512 page per direction in a Z plane, at every level.
    internal const int Edge=512, Directions=6, Columns=5;
    internal sealed class Layer
    {
        internal readonly int X,Y,Z,Size;
        internal readonly float Near,Far;
        internal readonly int FaceCount;
        internal readonly Vector3 Skip;
        internal int Count=>X*Y*Z;
        internal Vector3 Center(int x,int y,int z)=>new((x+.5f)/X,(y+.5f)/Y,z/(float)(Z-1));
        internal int Slice(float fraction)=>Math.Clamp((int)MathF.Floor(fraction*(Z-1)+.5f),0,Z-1);
        internal bool Keeps(int x,int y,int z,int side)=>side switch {
            0=>x<X-Skip.X,1=>x>=Skip.X,2=>y<Y-Skip.Y,3=>y>=Skip.Y,4=>z<Z-Skip.Z,_=>z>=Skip.Z};

        internal Layer(int level,Vector3 span,Vector3 range,bool windows)
        {
            X=Y=128>>level;Z=(64>>level)+1;Size=4<<level;
            Near=Boundaries[level];Far=level==Levels-1?100000:Boundaries[level+1];
            // A cube direction can be skipped only when the entire interval
            // starts outside the capture. Retain Y directions through glass.
            Vector3 outside=Near*range/span;
            int sx=Math.Max(0,(int)MathF.Ceiling(X*outside.X-.5f));
            int sy=windows?0:Math.Max(0,(int)MathF.Ceiling(Y*outside.Y-.5f));
            int sz=(int)MathF.Ceiling((Z-1)*outside.Z);
            Skip=new(sx,sy,sz);
            FaceCount=2*((X-sx)*Y*Z+X*(Y-sy)*Z+X*Y*(Z-sz));
        }
    }

    internal readonly record struct Plane(int Level,int Z)
    {
        internal int Row=>Level==0?0:Z&1;
    }
    internal static readonly Plane[] Schedule=Order();
    static Plane[] Order()
    {
        // Sweep bottom up. Aligned Z planes have one parent and odd planes
        // have two. Retire a parent only after both adjacent intervals use it.
        var result=new List<Plane>();
        int[] next=new int[Levels];
        void Need(int level,int z)
        {
            while(next[level]<=z)
            {
                int k=next[level]++;
                if(level+1<Levels)Need(level+1,(k+1)/2);
                result.Add(new(level,k));
            }
        }
        Need(0,64);
        return result.ToArray();
    }
    internal ProbeLattice(int width,int height,float low,float high,float scale,bool windows)
    {
        Low=new(0,0,low);Span=new(width,height,Math.Max(8,high-low));Scale=scale;
        Range=Vector3.Min(Span*new Vector3(1,1,Scale),new Vector3(144));
        for(int i=0;i<Levels;i++)Layers[i]=new(i,Span,Range,windows);
    }

    internal static ProbeLattice Create(Scene scene,ModelInstance[] pieces)
    {
        float low=0,high=scene.CeilingHeight;
        foreach(var part in pieces)
        {
            low=Math.Min(low,part.Model.Min.Z+part.Offset.Z);
            if(!scene.Frame.Indoors)high=Math.Max(high,part.Model.Max.Z+part.Offset.Z);
        }
        return new(scene.W,scene.H,MathF.Floor(low),MathF.Ceiling(high),scene.Frame.Reconstruction.ZScale,
            scene.Windows.Count+scene.Frame.World.FrontGlass.Count!=0);
    }
}

// Compact intersection cache built from the same indexed meshes as the
// shadow pass. Rasterize each triangle along its dominant normal. Positive
// cells hold static materials, negative cells address a moving or emitting
// surface. One stored pixel in small rooms. The pane stencil is evaluated
// analytically by the ray pass, independently of voxel pitch.
internal sealed partial class ProbeSolids
{
    internal const int Width=2048;
    internal readonly int X,Y,Z,Pitch;
    internal readonly float[] Cells;
    readonly ProbeLattice lattice;
    internal ProbeSolids(ProbeLattice grid,ModelInstance[] objects,WorldGeometry world)
    {
        lattice=grid;
        Pitch=1;
        do
        {
            X=(int)MathF.Ceiling(grid.Span.X/Pitch);
            Y=(int)MathF.Ceiling(grid.Span.Y/Pitch);
            Z=(int)MathF.Ceiling(grid.Span.Z/Pitch);
            if((long)X*Y*Z<=6000000 && Math.Max(X,Math.Max(Y,Z))<=640)break;
            Pitch++;
        }while(true);
        Cells=new float[((X*Y*Z+Width-1)/Width)*Width];
        foreach(var part in objects)
        {
            var m=part.Model;
            Vector3 shift=part.Offset-grid.Low;
            if(m.Max.X+shift.X<0 || m.Max.Y+shift.Y<0 || m.Min.X+shift.X>grid.Span.X || m.Min.Y+shift.Y>grid.Span.Y)continue;
            var verts=m.Vertices;var ix=m.Indices;
            // The camera sees the rim in plan. Store the offset from the
            // actual triangle back to that sprite in the occupancy byte.
            int paint=world.RoomTrim.TryGetValue(part.Owner,out var cap) && !cap.Cutaway
                ?Math.Clamp(cap.PaintShift,0,250):-1;
            for(int j=0;j<ix.Length;j+=3)
                Raster((verts[ix[j]]+shift)/Pitch,(verts[ix[j+1]]+shift)/Pitch,(verts[ix[j+2]]+shift)/Pitch,paint);
        }
    }
    int Length(int axis)=>axis==0?X:axis==1?Y:Z;
    int Step(int axis)=>axis==0?1:axis==1?X:X*Y;
    void Raster(Vector3 a,Vector3 b,Vector3 c,int paint,Cutout? art=null)
    {
        var n=Vector3.Abs(Vector3.Cross(b-a,c-a));
        int k=n.X>n.Y?0:1;
        if(n.Z>ProbeLattice.Component(n,k))k=2;
        if(ProbeLattice.Component(n,k)<1e-7f)return;
        // 0 is empty, 1..3 are ordinary triangle planes, 4 a cutaway
        // side, 5 and above a cap with its native paint offset.
        byte tag=(byte)(paint<0?k+1:k==2?5+paint:4);
        int u=(k+1)%3,v=(k+2)%3;
        var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
        int endU=Math.Min(Length(u),(int)MathF.Ceiling(ProbeLattice.Component(hi,u)));
        int endV=Math.Min(Length(v),(int)MathF.Ceiling(ProbeLattice.Component(hi,v)));
        var f=b-a;var g=c-a;
        float inv=1/(ProbeLattice.Component(f,u)*ProbeLattice.Component(g,v)-ProbeLattice.Component(f,v)*ProbeLattice.Component(g,u));
        for(int j=Math.Max(0,(int)ProbeLattice.Component(lo,v));j<endV;j++)
        for(int i=Math.Max(0,(int)ProbeLattice.Component(lo,u));i<endU;i++)
        {
            float s=i+.5f-ProbeLattice.Component(a,u),t=j+.5f-ProbeLattice.Component(a,v);
            float x=(s*ProbeLattice.Component(g,v)-t*ProbeLattice.Component(g,u))*inv,y=(t*ProbeLattice.Component(f,u)-s*ProbeLattice.Component(f,v))*inv;
            if(x<-.0001f || y<-.0001f || x+y>1.0001f)continue;
            int depth=(int)MathF.Floor(ProbeLattice.Component(a,k)+x*ProbeLattice.Component(f,k)+y*ProbeLattice.Component(g,k));
            if(depth==Length(k))depth--;
            if((uint)depth>=(uint)Length(k))continue;
            int index=i*Step(u)+j*Step(v)+depth*Step(k);
            if(art==null)Cells[index]=tag;
            else Paint(index,art,lattice.Low+(a+x*f+y*g)*Pitch);
        }
    }
}
