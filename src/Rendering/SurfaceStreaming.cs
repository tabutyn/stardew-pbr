using System.Numerics;

namespace StardewPBR;

internal sealed partial class ProbeSolids
{
    // Only immutable world geometry is read by the worker. It constructs a
    // private brick table and sample chains. GPU objects, active slots, poses
    // and illumination stay on the render thread.
    Task<ProbeSolids?>? upcoming;
    ProbeRegion requested;
    ModelInstance[]? preparedFor;
    internal int ImportedStrips {get;private set;}
    bool stopPreparing;
    internal long PreparedBytes=>upcoming is {IsCompletedSuccessfully:true} t?t.Result?.Storage??0:0;
    internal Task? Prefetch(ModelInstance[] objects,Vector2 heading)
    {
        if(stopPreparing || enclosed || !Sparse || heading==default || sourcePages==null ||
            upcoming is {IsCompleted:false} || (long)BX*BY*((Z+7)/8)>2097152)return upcoming;
        var b=Region;
        ProbeRegion next;
        if(Math.Abs(heading.X)>=Math.Abs(heading.Y))
            next=heading.X>0?b with {Left=b.Right,Right=Math.Min(X,b.Right+Block)}:
                b with {Left=Math.Max(0,b.Left-Block),Right=b.Left};
        else
            next=heading.Y>0?b with {Top=b.Bottom,Bottom=Math.Min(Y,b.Bottom+Block)}:
                b with {Top=Math.Max(0,b.Top-Block),Bottom=b.Top};
        if(next.Width<=0 || next.Height<=0 || next.Width*next.Height>98304 ||
            requested==next && preparedFor==objects)return upcoming;
        requested=next;preparedFor=objects;
        var g=lattice;var source=scene;var index=sourcePages;
        // Do not capture the resident atlas in the worker. A warp can
        // release the old world even while a strip finishes.
        upcoming=Task.Run<ProbeSolids?>(()=>
        {
            try { return new ProbeSolids(g,objects,source,next,false,index); }
            catch(OperationCanceledException) { return null; }
        });
        return upcoming;
    }

    bool TryImport(ModelInstance[] objects)
    {
        if(upcoming==null || preparedFor!=objects || !upcoming.IsCompleted)return false;
        if(upcoming.IsFaulted || upcoming.IsCanceled || upcoming.Result==null)
        {
            _=upcoming.Exception;
            stopPreparing=true;upcoming=null;
            return false;
        }
        var old=retained;var page=upcoming.Result;
        var r=Region;var s=page.Region;
        // A diagonal move, change of zoom or reversal can request another
        // strip. Fall back immediately, never wait or publish a partial page.
        if(!((s.Top==r.Top && s.Bottom==r.Bottom && r.Top>=old.Top && r.Bottom<=old.Bottom &&
            (s.Left==old.Right && s.Right==r.Right && r.Left>=old.Left && r.Left<=s.Left ||
             s.Right==old.Left && s.Left==r.Left && r.Right<=old.Right && r.Right>=s.Right)) ||
            (s.Left==r.Left && s.Right==r.Right && r.Left>=old.Left && r.Right<=old.Right &&
            (s.Top==old.Bottom && s.Bottom==r.Bottom && r.Top>=old.Top && r.Top<=s.Top ||
             s.Bottom==old.Top && s.Top==r.Top && r.Bottom<=old.Bottom && r.Bottom>=s.Bottom))))return false;
        for(int site=0;site<page.Count;site++)
        {
            int i=4*site;
            var d=page.PaintData[i+3];
            int xy=(int)d.Z,z=(int)d.W;
            Add(Cell(xy%X,xy/X,z),page.PaintData[i],page.PaintData[i+1],page.PaintData[i+2],(int)d.Y,xy,z);
        }
        ImportedStrips++;
        upcoming=null;preparedFor=null;requested=default;
        return true;
    }
}
