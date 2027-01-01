namespace StardewPBR;

// Cutouts are immutable after capture, but a caller can refill the same
// array with different cutouts. Compare the ordered instances and keep
// the array owned by the cache. Never mutate an in-flight camera snapshot.
internal static class PoseSnapshot
{
    internal static bool Same(Cutout[]? snapshot,Cutout[] current)
    {
        if(snapshot==null || snapshot.Length!=current.Length)return false;
        for(int i=0;i<current.Length;i++)
            if(!ReferenceEquals(snapshot[i],current[i]))return false;
        return true;
    }
    internal static Cutout[] Freeze(Cutout[] source)=>source.Length==0?Array.Empty<Cutout>():source.ToArray();

    // For private caches that never pass their copy to a worker.
    internal static void Store(ref Cutout[]? snapshot,Cutout[] source)
    {
        if(snapshot==null || snapshot.Length!=source.Length)snapshot=Freeze(source);
        else source.CopyTo(snapshot,0);
    }
}

// An immutable pose can be drawn at several scroll positions. Rasterize
// the visible part once per window. Zero means the static scene wins.
// Negative owners (including ties broken in draw order) match Scene.Pick.
internal sealed class ActorCoverage
{
    readonly Scene scene;
    Cutout[]? pose,batch;
    View bounds;
    bool share;
    bool[] shifted=Array.Empty<bool>();

    // The aperture may reuse this frame's lighting depth only where the
    // sprites line up with the source texels. A walking sprite can split
    // the 4x4 texel, in which case the lens needs its full-resolution row.
    internal ReadOnlySpan<float> AlignedRow(Scene world,Cutout[] actors,int x,int y,int end)
    {
        int row=y-bounds.Y;
        if(!share || world!=scene || !PoseSnapshot.Same(pose,actors) || (uint)row>=bounds.Height || shifted[row] ||
            x<bounds.X || end>bounds.X+bounds.Width || end<=x)return default;
        return Heights.AsSpan(row*bounds.Width+x-bounds.X,end-x);
    }
    public int[] Owners {get;private set;}=Array.Empty<int>();
    public float[] Heights {get;private set;}=Array.Empty<float>();

    public ActorCoverage(Scene scene)=>this.scene=scene;

    // The game has already composited the roof over the actors and floor.
    // Change only camera visibility. Never mutate scene depth or the casters.
    float[]? transmission;
    internal bool Fading {get;private set;}
    internal int FadeVersion {get;private set;}
    internal float Through(int i)=>Fading?transmission![scene.Frame.Owner[i]]:0;
    internal float CameraHeight(int i)=>Through(i)>0?scene.Terrain?.Height(i)??0:scene.Height[i];
    internal bool SetBuildings(IReadOnlyDictionary<(int,int),float> opacity)
    {
        var frame=scene.Frame;
        if(!Fading && (opacity.Count==0 || frame.World.BuildingRoots.Count==0))return false;
        transmission??=new float[frame.Sprites.Length];
        bool changed=false,active=false;
        foreach(var (id,root) in frame.World.BuildingRoots)
        {
            float value=opacity.TryGetValue(root,out var a)?1-Math.Clamp(a,0,1):0;
            changed|=value!=transmission[id];
            transmission[id]=value;
            active|=value>0;
        }
        Fading=active;
        if(changed){batch=null;FadeVersion++;}
        return changed;
    }

    public void Build(View view,Cutout[] actors)
    {
        // A fresh batch can signal updated static depth even with identical actors.
        if(actors==batch && PoseSnapshot.Same(pose,actors) && bounds.X==view.X && bounds.Y==view.Y &&
            bounds.Width==view.Width && bounds.Height==view.Height)return;

        int size=view.Width*view.Height;
        if(Owners.Length<size)
        {
            Owners=new int[size];
            Heights=new float[size];
        }
        else Array.Clear(Owners,0,size);

        share=actors.Length>=32;
        if(share)
        {
            if(shifted.Length<view.Height)shifted=new bool[view.Height];
            else Array.Clear(shifted,0,view.Height);
            for(int row=0;row<view.Height;row++)
            {
                int start=(row+view.Y)*scene.W+view.X;
                if(!Fading)Array.Copy(scene.Height,start,Heights,row*view.Width,view.Width);
                else for(int x=0;x<view.Width;x++)Heights[row*view.Width+x]=CameraHeight(start+x);
            }
        }
        for(int j=0;j<actors.Length;j++)
        {
            var actor=actors[j];
            if(share && (actor.OffsetX!=0 || actor.OffsetY!=0))
            {
                int y0=actor.Y-actor.Top;
                int start=Math.Min(y0,(4*y0+actor.OffsetY)>>2);
                int end=Math.Max(actor.Y,(4*actor.Y+actor.OffsetY+3)>>2);
                for(int y=Math.Max(start,view.Y);y<Math.Min(end,view.Y+view.Height);y++)
                    shifted[y-view.Y]=true;
            }
            int x0=actor.X-actor.Width/2;
            int left=Math.Max(view.X,x0), right=Math.Min(view.X+view.Width,x0+actor.Width);
            int top=Math.Max(view.Y,actor.Y-actor.Top), bottom=Math.Min(view.Y+view.Height,actor.Y);
            if(left>=right || top>=bottom)continue;
            float floor=scene.ActorSupport(actor);
            if(share && (actor.RailArt?.Depth ?? (actor.AnchorY==actor.Y?actor.Prop?.DepthStamp:null)) is { } stamp)
            {
                for(int y=top;y<bottom;y++)
                {
                    int k=(y-view.Y)*view.Width+left-view.X;
                    int t=(y-actor.Y+actor.Height)*actor.Width+left-x0;
                    for(int x=left;x<right;x++,t++,k++)
                    {
                        float z=stamp[t]+floor;
                        if(z<=Heights[k])continue;
                        Owners[k]=-1-j;
                        Heights[k]=z;
                    }
                }
                continue;
            }
            for(int y=top;y<bottom;y++)
            {
                int k=(y-view.Y)*view.Width+left-view.X;
                int i=y*scene.W+left;
                for(int x=left;x<right;x++,k++,i++)
                {
                    if(!actor.Covers(x,y))continue;
                    float z=actor.LocalHeight(x,y)+floor;
                    if(z<=(share || Owners[k]<0?Heights[k]:CameraHeight(i)))continue;
                    Owners[k]=-1-j;
                    Heights[k]=z;
                }
            }
        }
        bounds=view;batch=actors;
        PoseSnapshot.Store(ref pose,actors);
    }
}
