namespace StardewPBR;

internal enum CliffLine { Crest,Toe,Single,Retarget }

internal readonly record struct CliffFront(CliffEdge Edge,float? Crest,float? Toe,bool CrestDrawn,bool ToeDrawn,bool CrestSnap=false,bool ToeSnap=false,float? TargetHeight=null)
{
    // Older files can contain a guessed opposite row. Only strokes the
    // user drew count as guides for the overlay or the terrain solver.
    internal float? CrestGuide=>CrestDrawn?Crest:null;
    internal float? ToeGuide=>ToeDrawn?Toe:null;
    internal float? Rise=>CrestGuide is float a && ToeGuide is float b && b-a>=2?b-a:null;

    internal static CliffFront Trace(CliffEdge edge,CliffLine line,float row,int? snapped,float? targetHeight=null)
    {
        float guide=snapped??row;
        bool snap=snapped.HasValue;
        return line==CliffLine.Crest?new(edge,guide,null,true,false,snap,TargetHeight:targetHeight):
            new(edge,null,guide,false,true,false,snap);
    }

    internal CliffFront Add(CliffFront next)=>this with {
        Crest=next.CrestGuide??CrestGuide,
        TargetHeight=next.CrestDrawn?next.TargetHeight:TargetHeight,
        Toe=next.ToeGuide??ToeGuide,
        CrestSnap=next.CrestDrawn?next.CrestSnap:CrestDrawn && CrestSnap,
        ToeSnap=next.ToeDrawn?next.ToeSnap:ToeDrawn && ToeSnap,
        CrestDrawn=CrestDrawn || next.CrestDrawn,ToeDrawn=ToeDrawn || next.ToeDrawn
    };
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
    internal static (float X,float Y) SnapSingle(Func<int,int,bool> stone,float x,float y)
    {
        int col=(int)MathF.Floor(x),row=(int)MathF.Floor(y);
        float best=10;
        (float X,float Y) result=(x,y);
        for(int v=row-3;v<=row+3;v++)
        for(int u=col-3;u<=col+3;u++)
        {
            bool a=stone(u,v),b=stone(u-1,v),c=stone(u,v-1);
            if(a!=b && stone(u,v+1)!=stone(u-1,v+1))Test(u,v+.5f);
            if(a!=c && stone(u+1,v)!=stone(u+1,v-1))Test(u+.5f,v);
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
