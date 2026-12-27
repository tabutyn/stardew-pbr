using System.Text.Json.Serialization;

namespace StardewPBR;

internal enum CliffLine { Crest,Toe,Single,Retarget }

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
}
