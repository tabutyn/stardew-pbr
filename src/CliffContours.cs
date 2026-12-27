using System.Numerics;
using System.Text.Json.Serialization;

namespace StardewPBR;

internal enum CliffLine { Crest,Toe,Single }

internal readonly record struct CliffFront(CliffEdge Edge,float? Crest,float? Toe,bool CrestDrawn,bool ToeDrawn,
    bool CrestSnap=false,bool ToeSnap=false,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] int CrestNudge=0,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] int ToeNudge=0,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float? TargetHeight=null)
{
    // Older files can contain a guessed opposite row. Only strokes the
    // user drew count as guides for the overlay or the terrain solver.
    internal float? Anchor(CliffLine line)=>line==CliffLine.Crest?
        (CrestDrawn?Crest:null):(ToeDrawn?Toe:null);
    internal int Offset(CliffLine line)=>line==CliffLine.Crest?CrestNudge:ToeNudge;
    internal bool Snapped(CliffLine line)=>line==CliffLine.Crest?CrestSnap:ToeSnap;
    internal float? CrestGuide=>Anchor(CliffLine.Crest)+CrestNudge;
    internal float? ToeGuide=>Anchor(CliffLine.Toe)+ToeNudge;
    internal float? Rise=>CrestGuide is float a && ToeGuide is float b && b-a>=2?b-a:null;

    internal static CliffFront Trace(CliffEdge edge,CliffLine line,float row,int? snapped,float? targetHeight=null)
    {
        float guide=snapped??row;
        bool snap=snapped.HasValue;
        return line==CliffLine.Crest?new(edge,guide,null,true,false,snap,TargetHeight:targetHeight):
            new(edge,null,guide,false,true,false,snap);
    }

    internal CliffFront Add(CliffFront next)=>this with {
        Crest=next.CrestDrawn?next.Crest:Anchor(CliffLine.Crest),
        TargetHeight=next.CrestDrawn?next.TargetHeight:TargetHeight,
        Toe=next.ToeDrawn?next.Toe:Anchor(CliffLine.Toe),
        CrestSnap=next.CrestDrawn?next.CrestSnap:CrestDrawn && CrestSnap,
        ToeSnap=next.ToeDrawn?next.ToeSnap:ToeDrawn && ToeSnap,
        CrestNudge=next.CrestDrawn?next.CrestNudge:CrestNudge,
        ToeNudge=next.ToeDrawn?next.ToeNudge:ToeNudge,
        CrestDrawn=CrestDrawn || next.CrestDrawn,ToeDrawn=ToeDrawn || next.ToeDrawn
    };

    internal const int MaxNudge=32;

    internal CliffFront Nudge(CliffLine line,int step)
    {
        if(line is not (CliffLine.Crest or CliffLine.Toe) || Anchor(line) is not float row)return this;
        int shift=Math.Clamp(Offset(line)+step,-MaxNudge,MaxNudge);
        if(Rise.HasValue)
        {
            // Stop at the opposite guide rather than discarding the drag.
            shift=line==CliffLine.Crest
                ?Math.Min(shift,(int)MathF.Floor(ToeGuide!.Value-2-row))
                :Math.Max(shift,(int)MathF.Ceiling(CrestGuide!.Value+2-row));
        }
        return line==CliffLine.Crest?this with {CrestNudge=shift}:this with {ToeNudge=shift};
    }

    internal float? GuidedRow(CliffLine line,int? snap)=>
        Anchor(line) is float row?(Snapped(line)?snap??row:row)+Offset(line):null;
}

internal static class CliffContours
{
    internal const int SnapRadius=5;

    // Accept sideways drift while the pointer keeps advancing. Include
    // the next sample before committing a suspected reversal.
    internal static bool NarrowRun(IReadOnlyList<Vector2> trace,Vector2 next,out bool vertical,float width=2)
    {
        var delta=Vector2.Abs(next-trace[0]);
        vertical=delta.Y>delta.X;
        float low=vertical?next.X:next.Y,high=low;
        var last=next;
        float direction=vertical?next.Y-trace[0].Y:next.X-trace[0].X;
        if(direction==0)return false;
        for(int i=trace.Count-1;i>=0;i--)
        {
            var p=trace[i];
            float across=vertical?p.X:p.Y;
            low=Math.Min(low,across);
            high=Math.Max(high,across);
            if(high-low>width || direction*(vertical?last.Y-p.Y:last.X-p.X)<0)return false;
            last=p;
        }
        return true;
    }

    internal static Vector2? RunAxis(IReadOnlyList<Vector2> trace)
    {
        // Pixel fitting can widen an otherwise straight run. Cut and
        // reconnect it along its axis, even if the last pixel is diagonal.
        var delta=trace[^1]-trace[0];
        float width=Math.Min(2*SnapRadius,Math.Max(Math.Abs(delta.X),Math.Abs(delta.Y))/4);
        if(!NarrowRun(trace,trace[^1],out bool vertical,width))return null;
        float span=vertical?delta.Y:delta.X;
        return Math.Abs(span)<ElevationEdits.Cell?null:(vertical?Vector2.UnitY:Vector2.UnitX)*Math.Sign(span);
    }

    // The input is a single leg in rounded source pixels, before snapping.
    // A narrow drag has one sample per row (or column), even when the mouse
    // pauses, moves sideways a pixel, or skips a row in a fast frame.
    internal static IReadOnlyList<Vector2> FitStroke(IReadOnlyList<Vector2> trace,
        Func<int,int,bool> stone,CliffLine line,TerrainStrokeBounds map)
    {
        if(trace.Count<2)return trace;
        bool straight=NarrowRun(trace,trace[^1],out bool vertical);
        int Along(Vector2 p)=>(int)(vertical?p.Y:p.X);
        int Across(Vector2 p)=>(int)(vertical?p.X:p.Y);
        Vector2 At(int u,int v)=>vertical?new(v,u):new(u,v);
        Vector2 Fit(Vector2 p,Vector2 direction)=>
            Vector2.Clamp(SnapStroke(stone,p,direction,line),map.Min,map.Max);

        int start=Along(trace[0]),end=Along(trace[^1]),sign=Math.Sign(end-start);
        if(!straight || Math.Abs(end-start)<ElevationEdits.Cell)
        {
            // Use the local tangent, not a single mouse event. Keep turns
            // and diagonals free to change direction.
            var fitted=new List<Vector2>(trace.Count);
            for(int i=0;i<trace.Count;i++)
            {
                var tangent=trace[Math.Min(i+2,trace.Count-1)]-trace[Math.Max(i-2,0)];
                var point=Fit(trace[i],tangent);
                if(fitted.Count==0 || fitted[^1]!=point)fitted.Add(point);
            }
            return fitted;
        }

        // A stable search axis and centre keep the same boundary selected
        // independent of pointer speed.
        int count=Math.Abs(end-start)+1;
        int centre=(int)MathF.Round((trace.Min(Across)+trace.Max(Across))*.5f);
        var offsets=new int[count];
        int previous=0;
        for(int i=0;i<count;i++)
        {
            int offset=Across(Fit(At(start+sign*i,centre),At(1,0)))-centre;
            offsets[i]=offset;
            if(previous*offset<0)offsets[i-1]=offsets[i]=0;
            previous=offset;
        }

        // Fade a snap over gaps in the rock mask. Bound movement away
        // from the cursor in both directions so reversing the same stroke
        // gives the same line, with no sideways jumps between rows.
        for(int i=1;i<count;i++)Limit(i,i-1);
        for(int i=count-2;i>=0;i--)Limit(i,i+1);
        var result=new Vector2[count];
        for(int i=0;i<count;i++)result[i]=At(start+sign*i,centre+offsets[i]);
        return result;

        void Limit(int i,int neighbor)
        {
            int reach=Math.Abs(offsets[neighbor])+1;
            offsets[i]=Math.Clamp(offsets[i],-reach,reach);
        }
    }

    internal static Vector2 SnapStroke(Func<int,int,bool> stone,Vector2 point,Vector2 motion,CliffLine line)
    {
        int x=(int)point.X,y=(int)point.Y;
        bool vertical=MathF.Abs(motion.Y)>MathF.Abs(motion.X);
        if(!vertical && line!=CliffLine.Single)
            return SnapRow(row=>stone(x,row),y,line) is int row?new(x,row):point;

        int along=vertical?y:x,across=vertical?x:y;
        for(int offset=0;offset<=SnapRadius;offset++)
        {
            if(Boundary(across-offset))return At(across-offset);
            if(offset>0 && Boundary(across+offset))return At(across+offset);
        }
        return point;

        Vector2 At(int side)=>vertical?new(side,y):new(x,side);
        bool Rock(int side,int axis)=>vertical?stone(side,axis):stone(axis,side);
        bool Boundary(int side)
        {
            bool positive=Rock(side,along),negative=Rock(side-1,along);
            if(positive==negative)return false;
            return Matches(along-1) || Matches(along+1);

            bool Matches(int axis)=>Rock(side,axis)==positive && Rock(side-1,axis)==negative;
        }
    }

    // Verify the transition close to the cursor. The other end of the
    // face can be hidden by scenery, darkness, or the capture boundary.
    internal static int? SnapRow(Func<int,bool> stone,float row,CliffLine side)
    {
        int center=(int)MathF.Round(row);
        int direction=side==CliffLine.Crest?1:-1;
        for(int offset=0;offset<=SnapRadius;offset++)
        {
            if(IsEdge(center-offset))return center-offset;
            if(offset>0 && IsEdge(center+offset))return center+offset;
        }
        return null;

        bool IsEdge(int edge)
        {
            int inside=side==CliffLine.Crest?edge:edge-1;
            return stone(inside) && (stone(inside+direction) || stone(inside+2*direction)) &&
                !stone(inside-direction) && !stone(inside-2*direction);
        }
    }

    // A single side/rear line can catch nearby exposed stone without
    // inferring or adding a second line. Ties keep the gesture centred.
    internal static (float X,float Y) SnapSingle(Func<int,int,bool> stone,float x,float y,bool? alongX=null)
    {
        int col=(int)MathF.Floor(x),row=(int)MathF.Floor(y);
        float best=alongX.HasValue?18:10;
        (float X,float Y) result=(x,y);
        for(int v=row-4;v<=row+4;v++)
        for(int u=col-4;u<=col+4;u++)
        {
            bool a=stone(u,v),b=stone(u-1,v),c=stone(u,v-1);
            if(alongX!=true && a!=b && stone(u,v+1)!=stone(u-1,v+1))Test(u,v+.5f);
            if(alongX!=false && a!=c && stone(u+1,v)!=stone(u+1,v-1))Test(u+.5f,v);
        }
        return result;

        void Test(float px,float py)
        {
            float distance=(px-x)*(px-x)+(py-y)*(py-y);
            if(distance>=best)return;
            best=distance;
            result=(px,py);
        }
    }

    internal static Vector2[] FitToe(IReadOnlyList<Vector2> trace,Func<int,int,bool> stone,bool keepEnd=true)
    {
        if(trace.Count<2 || trace[0]==trace[^1])return trace.ToArray();
        const int radius=4,states=2*radius+1;
        var axis=Vector2.Normalize(trace[^1]-trace[0]);
        bool vertical=MathF.Abs(axis.Y)>MathF.Abs(axis.X);
        var across=vertical?Vector2.UnitX:Vector2.UnitY;
        var first=Fit(-1);
        if(!vertical)return first.Points;
        var other=Fit(1);
        return other.Cost<first.Cost?other.Points:first.Points;

        (Vector2[] Points,float Cost) Fit(int inward)
        {
            var costs=new float[states];
            var next=new float[states];
            var back=new byte[trace.Count*states];
            Array.Fill(costs,float.PositiveInfinity);
            costs[radius]=0;
            for(int i=1;i<trace.Count;i++)
            {
                var point=trace[i];
                bool fixedTip=i==trace.Count-1 && keepEnd;
                for(int j=0;j<states;j++)
                {
                    next[j]=float.PositiveInfinity;
                    if(fixedTip && j!=radius)continue;
                    int offset=j-radius;
                    var candidate=point+across*offset;
                    float pixelCost=offset*offset*.45f;
                    if(!fixedTip && !ToeBoundary(stone,candidate,vertical,inward))pixelCost+=9;
                    for(int k=0;k<states;k++)
                    {
                        var before=trace[i-1]+across*(k-radius);
                        if(Vector2.Dot(axis,candidate-before)<-.001f)continue;
                        float change=Math.Abs(j-k);
                        float cost=costs[k]+pixelCost+change*.8f;
                        if(cost>=next[j])continue;
                        next[j]=cost;
                        back[i*states+j]=(byte)k;
                    }
                }
                (costs,next)=(next,costs);
            }
            int last=radius;
            for(int j=0;j<states;j++)
                if(costs[j]<costs[last])last=j;
            float total=costs[last];
            var result=trace.ToArray();
            if(float.IsFinite(total))
                for(int i=trace.Count-1;i>0;i--)
                {
                    result[i]+=across*(last-radius);
                    last=back[i*states+last];
                }
            return (result,total);
        }
    }

    internal static bool ToeBoundary(Func<int,int,bool> stone,Vector2 point,bool vertical,int inward)
    {
        int x=(int)point.X,y=(int)point.Y;
        int first=inward>0?0:-1;
        bool Sample(int offset)=>vertical?stone(x+offset,y):stone(x,y+offset);
        return Sample(first) && (Sample(first+inward) || Sample(first+2*inward)) &&
            !Sample(first-inward) && !Sample(first-2*inward);
    }

}
