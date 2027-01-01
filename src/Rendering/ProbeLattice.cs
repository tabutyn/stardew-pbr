using System.Numerics;

namespace StardewPBR;

// X, Y and Z are in stored world coordinates, just like the published meshes.
// A direction, distance and cube solid angle are always physical.
internal sealed class ProbeLattice
{
    internal static float Component(Vector3 p,int a)=>a==0?p.X:a==1?p.Y:p.Z;
    internal const int Levels=7;
    internal readonly Vector3 Low,Span;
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
    internal ProbeLattice At(int x,int y)
    {
        MapOrigin=new(x,y);
        for(int k=0;k<Layers.Length;k++)Layers[k].Clip(Phase(k));
        return this;
    }

    // Density halves as directional resolution doubles. Each direction
    // therefore takes the same space at every level.
    internal sealed class Layer
    {
        internal readonly int X,Y,Z,Size;
        internal readonly float Near,Far;
        readonly Vector3 size;
        readonly bool windows;
        internal int FaceCount {get;private set;}
        internal Vector3 Positive {get;private set;}
        internal Vector3 Negative {get;private set;}
        internal int Count=>X*Y*Z;
        internal Vector3 Center(int x,int y,int z)=>new((x+.5f)/X,(y+.5f)/Y,z/(float)(Z-1));
        internal int Slice(float fraction)=>Math.Clamp((int)MathF.Floor(fraction*(Z-1)+.5f),0,Z-1);
        internal bool Keeps(int x,int y,int z,int side)=>side switch {
            0=>x<X-Positive.X,1=>x>=Negative.X,2=>y<Y-Positive.Y,3=>y>=Negative.Y,4=>z<Z-Positive.Z,_=>z>=Negative.Z};

        // Use one spherical shell for all six faces. Short handoffs put
        // adjacent parents almost sideways to the ray, darkening open sky.
        // Start with three pitches and taper at the map scale so even the
        // outer grid can contribute. Adding layers never moves closer bands.
        internal Layer(int level,Vector3 physical,bool windows,ProbeQuality q)
        {
            X=Y=q.Width>>level;Z=((q.Width/2)>>level)+1;Size=q.Face<<level;
            this.windows=windows;size=physical;
            float pitch=Math.Max(Math.Max(physical.X,physical.Y),2*physical.Z)/q.Width;
            float Radius(int index)
            {
                int stride=3*((1<<index)-1);
                return pitch*stride/(1f+(float)stride/q.Width);
            }
            Near=Radius(level);
            Far=level==q.Levels-1?float.PositiveInfinity:Radius(level+1);
            Clip(default);
        }

        internal void Clip(Vector2 shift)
        {
            // Even the corner ray must miss the volume to skip a face.
            // Parent and child have independent signed crop phases.
            float corner=1-1f/Size,inset=Near/MathF.Sqrt(1+2*corner*corner);
            int Chop(int count,float gap,float offset)=>Math.Clamp(
                (int)MathF.Ceiling((inset+offset)*count/gap-.5f-1e-5f),0,count);
            int z=Math.Clamp((int)MathF.Ceiling(inset*(Z-1)/size.Z-1e-5f),0,Z);
            Positive=new(Chop(X,size.X,shift.X),windows?0:Chop(Y,size.Y,shift.Y),z);
            Negative=new(Chop(X,size.X,-shift.X),windows?0:Chop(Y,size.Y,-shift.Y),z);
            FaceCount=6*Count-(int)((Positive.X+Negative.X)*Y*Z+(Positive.Y+Negative.Y)*X*Z+2*z*X*Y);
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
        Vector3 physical=Span*new Vector3(1,1,Scale);
        for(int i=0;i<Layers.Length;i++)Layers[i]=new(i,physical,windows,Quality);
    }

    internal static ProbeLattice Create(Scene scene,ModelInstance[] pieces,ProbeQuality? quality=null,bool underground=false)
    {
        float low=0,high=underground?MineLobbyArt.WallTop:scene.CeilingHeight;
        foreach(var part in pieces)
        {
            low=Math.Min(low,part.Model.Min.Z+part.Offset.Z);
            if(!underground && !scene.Frame.Indoors)high=Math.Max(high,part.Model.Max.Z+part.Offset.Z);
        }
        var area=scene.Frame.Area;
        // Large maps use fixed height bounds across all streamed captures.
        // Local rock extrema cannot redefine the probe spacing on a walk.
        if(!underground && !scene.Frame.Indoors && (area.Width>=1536 || area.Height>=1280))
            (low,high)=(-256,512);
        return new ProbeLattice(scene.W,scene.H,MathF.Floor(low),MathF.Ceiling(high),scene.Frame.Reconstruction.ZScale,
            scene.Windows.Count+scene.Frame.World.FrontGlass.Count!=0,quality).At(area.X,area.Y);
    }
}
