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
    internal float? GuidedRow(CliffLine line,int? snap)=>
        Anchor(line) is float row?(Snapped(line)?snap??row:row)+Offset(line):null;
}

internal static class CliffContours
{
    internal const int SnapRadius=5;
}
