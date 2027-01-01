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
    internal readonly Layer[] Layers;
    internal readonly Plane[] Planes;
    internal readonly ProbeQuality Quality;
    internal readonly float Scale;
    internal Vector2 MapOrigin {get;private set;}
    // Every layer has its own phase. Recomputing a parent's centers from
    // the cropped child grid would shift them by a fraction of one cell.
    internal Vector2 Phase(int level)
    {
        Vector2 pitch=new(Span.X/Layers[level].X,Span.Y/Layers[level].Y);
        var q=MapOrigin/pitch;
        return new Vector2(MathF.Floor(q.X+.5f),MathF.Floor(q.Y+.5f))*pitch-MapOrigin;
    }
    internal Vector3 Center(int level,int x,int y,int z)=>
        Low+Span*Layers[level].Center(x,y,z)+new Vector3(Phase(level),0);
    internal Vector3 Address(int level,int x,int y,int z)=>Center(level,x,y,z)+new Vector3(MapOrigin,0);
    internal ProbeLattice At(int x,int y){MapOrigin=new(x,y);return this;}

    // Density halves as directional resolution doubles. Each direction
    // therefore takes the same space at every level.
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

        internal Layer(int level,Vector3 span,Vector3 range,bool windows,ProbeQuality q)
        {
            X=Y=q.Width>>level;Z=((q.Width/2)>>level)+1;Size=q.Face<<level;
            // Resample the calibrated distances so changing the level count
            // keeps the same physical reach and contiguous intervals.
            float Start(int index)
            {
                float t=index*(Levels-1f)/(q.Levels-1);
                int a=(int)t,b=Math.Min(a+1,Levels-1);
                return Boundaries[a]+(Boundaries[b]-Boundaries[a])*(t-a);
            }
            Near=Start(level);Far=level==q.Levels-1?100000:Start(level+1);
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
    internal static readonly Plane[] Schedule=Order(ProbeQuality.Standard);
    static Plane[] Order(ProbeQuality q)
    {
        // Sweep bottom up. Aligned Z planes have one parent and odd planes
        // have two. Retire a parent only after both adjacent intervals use it.
        var result=new List<Plane>();
        int[] next=new int[q.Levels];
        void Need(int level,int z)
        {
            while(next[level]<=z)
            {
                int k=next[level]++;
                if(level+1<q.Levels)Need(level+1,(k+1)/2);
                result.Add(new(level,k));
            }
        }
        Need(0,q.Height-1);
        return result.ToArray();
    }
    internal ProbeLattice(int width,int height,float low,float high,float scale,bool windows,ProbeQuality? quality=null)
    {
        Quality=quality??ProbeQuality.Standard;
        if(!Quality.Valid)throw new ArgumentOutOfRangeException(nameof(quality));
        Layers=new Layer[Quality.Levels];
        Planes=Quality==ProbeQuality.Standard?Schedule:Order(Quality);
        Low=new(0,0,low);Span=new(width,height,Math.Max(8,high-low));Scale=scale;
        Range=Vector3.Min(Span*new Vector3(1,1,Scale),new Vector3(144));
        for(int i=0;i<Layers.Length;i++)Layers[i]=new(i,Span,Range,windows,Quality);
    }

    internal static ProbeLattice Create(Scene scene,ModelInstance[] pieces,ProbeQuality? quality=null)
    {
        float low=0,high=scene.CeilingHeight;
        foreach(var part in pieces)
        {
            low=Math.Min(low,part.Model.Min.Z+part.Offset.Z);
            if(!scene.Frame.Indoors)high=Math.Max(high,part.Model.Max.Z+part.Offset.Z);
        }
        var area=scene.Frame.Area;
        // Large maps use fixed height bounds across all streamed captures.
        // Local rock extrema cannot redefine the probe spacing on a walk.
        if(!scene.Frame.Indoors && (area.Width>=1536 || area.Height>=1280))
            (low,high)=(-256,512);
        return new ProbeLattice(scene.W,scene.H,MathF.Floor(low),MathF.Ceiling(high),scene.Frame.Reconstruction.ZScale,
            scene.Windows.Count+scene.Frame.World.FrontGlass.Count!=0,quality).At(area.X,area.Y);
    }
}
