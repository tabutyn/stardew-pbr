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
    internal sealed class Layer
    {
        internal readonly int X,Y,Z,Size,Cols,Rows;
        internal readonly float Near,Far;
        // An index of -1 means the entire cone ends before this interval.
        internal readonly int[] Slots;
        internal readonly Vector4[] Faces;
        internal int Count=>X*Y*Z;
        internal int Id(int x,int y,int z)=>x+X*(y+Y*z);
        internal Vector3 Center(int x,int y,int z)=>new((x+.5f)/X,(y+.5f)/Y,(z+.5f)/Z);
        internal Layer(int level,int nx,int ny,int nz,Vector3 low,Vector3 span,Vector3 range,bool windows)
        {
            X=nx;Y=ny;Z=nz;Size=4<<level;
            Near=Boundaries[level];Far=level==Levels-1?100000:Boundaries[level+1];
            Slots=new int[Count*6];
            var entries=new List<Vector4>();
            for(int z=0;z<Z;z++)
            for(int y=0;y<Y;y++)
            for(int x=0;x<X;x++)
            {
                var pos=span*Center(x,y,z);
                for(int side=0;side<6;side++)
                {
                    int axis=side/2;
                    float distance=(side&1)==0?ProbeLattice.Component(span,axis)-ProbeLattice.Component(pos,axis):ProbeLattice.Component(pos,axis);
                    // A ray through a wall pane can still intersect the yard.
                    // Keep both horizontal window directions for those rooms.
                    bool visible=distance>=Near*ProbeLattice.Component(range,axis) || (windows && axis==1);
                    Slots[6*Id(x,y,z)+side]=visible?entries.Count:-1;
                    if(visible)entries.Add(new(low+pos,side));
                }
            }
            Faces=entries.ToArray();
            Cols=Math.Max(1,(int)Math.Ceiling(Math.Sqrt(Faces.Length)));
            Rows=Math.Max(1,(Faces.Length+Cols-1)/Cols);
        }
    }
    internal ProbeLattice(int width,int height,float low,float high,float scale,bool windows)
    {
        Low=new(0,0,low);Span=new(width,height,Math.Max(8,high-low));Scale=scale;
        Range=Vector3.Min(Span*new Vector3(1,1,Scale),new Vector3(144));
        // Bound the number of near cells, not the viewport. A large scene
        // spans the same seven layers at a coarser world-space pitch.
        int step=8;
        // Always sample above and below, even in the coarsest grid.
        const int minimumNodes=2;
        int N(float size)=>Math.Max(minimumNodes,(int)MathF.Ceiling(size/step));
        while((long)N(width)*N(height)*N(Span.Z*Scale)>6500 || N(width)>160 || N(height)>160)step+=2;
        for(int i=0;i<Levels;i++,step*=2)
            Layers[i]=new(i,N(width),N(height),N(Span.Z*Scale),Low,Span,Range,windows);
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
// shadow pass. Rasterize each triangle along its dominant normal. One byte
// per cell, one stored pixel in small rooms. The pane stencil is evaluated
// analytically by the ray pass, independently of voxel pitch.
internal sealed class ProbeSolids
{
    internal const int Width=2048;
    internal readonly int X,Y,Z,Pitch;
    internal readonly byte[] Cells;
    internal ProbeSolids(ProbeLattice grid,ModelInstance[] objects,WorldGeometry world)
    {
        Pitch=1;
        do
        {
            X=(int)MathF.Ceiling(grid.Span.X/Pitch);
            Y=(int)MathF.Ceiling(grid.Span.Y/Pitch);
            Z=(int)MathF.Ceiling(grid.Span.Z/Pitch);
            if((long)X*Y*Z<=6000000 && Math.Max(X,Math.Max(Y,Z))<=640)break;
            Pitch++;
        }while(true);
        Cells=new byte[((X*Y*Z+Width-1)/Width)*Width];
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
    void Raster(Vector3 a,Vector3 b,Vector3 c,int paint)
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
            if((uint)depth<(uint)Length(k))Cells[i*Step(u)+j*Step(v)+depth*Step(k)]=tag;
        }
    }
}
