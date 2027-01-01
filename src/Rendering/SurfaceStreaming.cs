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
    Task<ProbeSolids?>? following;
    ProbeRegion second;
    static long Prepared(Task<ProbeSolids?>? job)=>job is {IsCompletedSuccessfully:true}?job.Result?.Storage??0:0;
    internal long PreparedBytes=>Prepared(upcoming)+Prepared(following);
    ProbeRegion Strip(ProbeRegion b,Vector2 heading)
    {
        if(Math.Abs(heading.X)>=Math.Abs(heading.Y))
            return heading.X>0?b with {Left=b.Right,Right=Math.Min(X,b.Right+Block)}:
                b with {Left=Math.Max(0,b.Left-Block),Right=b.Left};
        return heading.Y>0?b with {Top=b.Bottom,Bottom=Math.Min(Y,b.Bottom+Block)}:
            b with {Top=Math.Max(0,b.Top-Block),Bottom=b.Top};
    }

    internal Task? Prefetch(ModelInstance[] objects,Vector2 heading)
    {
        if(stopPreparing || enclosed || !Sparse || sourcePages==null ||
            upcoming is {IsCompleted:false} || following is {IsCompleted:false} ||
            (long)BX*BY*((Z+7)/8)>2097152)return upcoming;
        // At a map boundary only one direction on that axis can grow.
        // Start there during warm-up instead of waiting for the first move.
        if(heading==default)
        {
            if(upcoming!=null)return upcoming;
            if(Region.Left>0 && Region.Right==X)heading=-Vector2.UnitX;
            else if(Region.Right<X && Region.Left==0)heading=Vector2.UnitX;
            else if(Region.Top>0 && Region.Bottom==Y)heading=-Vector2.UnitY;
            else if(Region.Bottom<Y && Region.Top==0)heading=Vector2.UnitY;
            else return null;
        }
        var next=Strip(Region,heading);
        int area=next.Width*next.Height;
        if(area<=0 || area>98304)return upcoming;
        var g=lattice;var source=scene;var index=sourcePages;
        // Bound both workers together. The second page covers successive
        // demand changes during acceleration and a zoom change on a turn.
        Task<ProbeSolids?> Prepare(ProbeRegion strip)=>Task.Run<ProbeSolids?>(()=>
        {
            try { return new ProbeSolids(g,objects,source,strip,false,index); }
            catch(OperationCanceledException) { return null; }
        });
        if(requested!=next || preparedFor!=objects)
        {
            requested=next;preparedFor=objects;
            upcoming=Prepare(next);following=null;
        }
        if(following==null)
        {
            second=Strip(next,heading);
            int extra=second.Width*second.Height;
            if(extra>0 && extra+area<=98304)following=Prepare(second);
        }
        return upcoming;
    }

    bool TryImport(ModelInstance[] objects)
    {
        if(upcoming==null || preparedFor!=objects || !upcoming.IsCompleted)return false;
        if(upcoming.IsFaulted || upcoming.IsCanceled || upcoming.Result==null)
        {
            _=upcoming.Exception;
            stopPreparing=true;upcoming=following=null;preparedFor=null;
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
        upcoming=following;following=null;
        requested=upcoming!=null?second:default;
        if(upcoming==null)preparedFor=null;
        return true;
    }
}
