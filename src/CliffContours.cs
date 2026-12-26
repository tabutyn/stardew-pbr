namespace StardewPBR;

internal enum CliffLine { Crest,Toe,Single }

internal readonly record struct CliffFront(CliffEdge Edge,float? Crest,float? Toe,bool CrestDrawn,bool ToeDrawn,bool CrestSnap=false,bool ToeSnap=false)
{
    internal float? Rise=>Crest is float a && Toe is float b && b-a>=2?b-a:null;

    internal CliffFront Add(CliffFront next)=>this with {
        Crest=next.CrestDrawn || !CrestDrawn?next.Crest??Crest:Crest,
        Toe=next.ToeDrawn || !ToeDrawn?next.Toe??Toe:Toe,
        CrestSnap=next.CrestDrawn || !CrestDrawn && next.Crest.HasValue?next.CrestSnap:CrestSnap,
        ToeSnap=next.ToeDrawn || !ToeDrawn && next.Toe.HasValue?next.ToeSnap:ToeSnap,
        CrestDrawn=CrestDrawn || next.CrestDrawn,ToeDrawn=ToeDrawn || next.ToeDrawn
    };
}

internal static class CliffContours
{
    internal const int SnapRadius=5;
    internal readonly record struct Course(int Crest,int Toe);

    // Trace only plausible front faces. Isolated grass/stone noise can
    // interrupt the paint for two rows without creating another course.
    internal static Course? Find(Func<int,bool> stone,float row,CliffLine side)
    {
        int center=(int)MathF.Round(row);
        for(int offset=0;offset<=SnapRadius;offset++)
        {
            if(Try(center-offset,out var first))return first;
            if(offset>0 && Try(center+offset,out var second))return second;
        }
        return null;

        bool Try(int edge,out Course course)
        {
            course=default;
            int inside=side==CliffLine.Crest?edge:edge-1;
            int direction=side==CliffLine.Crest?1:-1;
            if(!stone(inside) || stone(inside-direction) || stone(inside-2*direction))return false;
            int end=inside,gap=0,count=0;
            for(int i=inside;Math.Abs(i-inside)<192;i+=direction)
            {
                if(stone(i) && (gap==0 || stone(i+direction))){end=i;gap=0;count++;}
                else if(++gap>2)break;
            }
            if(count<7 || count*3<2*(Math.Abs(end-inside)+1))return false;
            course=side==CliffLine.Crest?new(edge,end+1):new(end,edge);
            return true;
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
