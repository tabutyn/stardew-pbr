using System.Numerics;

namespace StardewPBR;

// Built from the game's resident world. No probe lighting or scene data
// travels through the artwork editor. One physical cell of reach covers
// the eight primary interpolation links. The wider rescue ring stays live.
internal sealed class SurfaceLinks
{
    internal const int Tile=16;
    internal readonly int W,H;
    internal readonly Vector4[] Changes;
    readonly int reachX,reachY;
    internal SurfaceLinks(ProbeLattice grid,int width,int height)
    {
        W=(width+Tile-1)/Tile;H=(height+Tile-1)/Tile;
        Changes=new Vector4[W*H];
        reachX=(int)MathF.Ceiling(Math.Max(5,grid.Span.X/grid.Layers[0].X))+3;
        reachY=(int)MathF.Ceiling(Math.Max(5,grid.Span.Y/grid.Layers[0].Y))+3;
    }
    internal void Touch(Vector3 a,Vector3 b,int revision)
    {
        if(a.X>b.X || a.Y>b.Y)return;
        int l=Math.Clamp((int)MathF.Floor(a.X-reachX)/Tile,0,W-1);
        int t=Math.Clamp((int)MathF.Floor(a.Y-reachY)/Tile,0,H-1);
        int r=Math.Clamp((int)MathF.Ceiling(b.X+reachX)/Tile,0,W-1);
        int bottom=Math.Clamp((int)MathF.Ceiling(b.Y+reachY)/Tile,0,H-1);
        var value=new Vector4(revision&1023,revision>>10,0,0);
        for(int y=t;y<=bottom;y++)Array.Fill(Changes,value,y*W+l,r-l+1);
    }
    internal void Move(ProbeRegion previous,ProbeRegion next,int revision)
    {
        void Side(int l,int t,int r,int b)=>Touch(new(l,t,0),new(r,b,0),revision);
        if(previous==default){Side(next.Left,next.Top,next.Right,next.Bottom);return;}
        int left=Math.Min(previous.Left,next.Left),right=Math.Max(previous.Right,next.Right);
        int top=Math.Min(previous.Top,next.Top),bottom=Math.Max(previous.Bottom,next.Bottom);
        if(previous.Left!=next.Left)Side(left,top,Math.Max(previous.Left,next.Left),bottom);
        if(previous.Right!=next.Right)Side(Math.Min(previous.Right,next.Right),top,right,bottom);
        if(previous.Top!=next.Top)Side(left,top,right,Math.Max(previous.Top,next.Top));
        if(previous.Bottom!=next.Bottom)Side(left,Math.Min(previous.Bottom,next.Bottom),right,bottom);
    }
}

internal sealed unsafe partial class ShadowDevice
{
    // Per side, two 8-bit visibility masks and an exactly represented
    // revision pair. The masks are written with the first complete gather,
    // then carried forward while the incoming radiance changes every pass.
    Image linkRead=new(){Half=true},linkWrite=new(){Half=true};
    readonly Image linkEpochs=new();
    ProbeSolids? linkMap;
    int linkRevision,linkLayout;
    bool linkReady,linkActive,linkShutters,linkWriting;
    internal int LinkPublications {get;private set;}
    // Hardware checks only. Re-evaluate the identical frozen field before
    // exposure, bypassing every link, and compare the two oriented returns.
    internal Action<Vector4[],Vector4[],Vector4[]>? AuditLinks {get;set;}
    void VerifyLinks(int width,int row,int count)
    {
        if(AuditLinks is not {} verify || !linkActive || !linkReady || VolumeIterations<2)return;
        var links=ReadLight(linkRead,width,count,row);
        if(!links.Any(p=>p.X>0))return;
        var cached=ReadLight(nextIncoming,width,count,row);
        V3("linkGrid",default);
        DrawProbe(0,row,width,count,-1,nextIncoming);
        triple(V("linkGrid"),linkEpochs.W,linkEpochs.H,1);
        AuditLinks=null;
        verify(links,cached,ReadLight(nextIncoming,width,count,row));
    }

    void PrepareLinks(ProbeSolids map,int width,int height,bool shutters)
    {
        bool valid=linkMap==map && linkLayout==map.Layout && linkShutters==shutters &&
            linkRead.W==width && linkRead.H==height;
        // Resizing during a partial return leaves the prefix uninitialized.
        // Only publish masks when the same buffer saw every row.
        if(!valid)linkWriting=linkReady=false;
        long need=16L*width*height;
        // Full reference deliberately recomputes every ray and keeps its
        // existing memory ceiling. It is the independent comparison path.
        linkActive=Quality!=ProbeQuality.Standard && !analyticPlane && map.Epoch<1048576 &&
            (valid || need<GridBudget/4);
        if(!linkActive)
        {
            if(linkMap!=null)
            {
                DiscardImage(linkRead);DiscardImage(linkWrite);DiscardImage(linkEpochs);
                linkMap=null;linkReady=false;MeasureVolume();
            }
            V3("linkGrid",default);
            return;
        }
        var cells=map.Links;
        if(!valid || linkRevision!=map.Epoch)
        {
            Unit(11);
            Texels(linkEpochs,cells.W,cells.H,cells.Changes);
            linkRevision=map.Epoch;
        }
        if(!valid)
        {
            Unit(12);
            Allocate(linkRead,width,height,false);Allocate(linkWrite,width,height,false);
            linkMap=map;linkLayout=map.Layout;linkShutters=shutters;MeasureVolume();
        }
        VolumeBind(11,linkEpochs);VolumeBind(12,linkRead);
        triple(V("linkGrid"),cells.W,cells.H,linkReady?1:0);
    }
    void PublishLinks()
    {
        if(!linkActive || !linkWriting)return;
        linkWriting=false;
        (linkRead,linkWrite)=(linkWrite,linkRead);
        linkReady=true;LinkPublications++;
    }
}
