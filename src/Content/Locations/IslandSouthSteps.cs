namespace StardewPBR;

internal static class IslandSouthSteps
{
    internal const int Left=17,Right=20,Rows=4;
    internal const float StairHead=WalkLevels.Rise*.8f;

    // The end tiles mix the native sand treads and their stone
    // cheeks. The measured silhouette also places both editable edges.
    static readonly short[] West=
    {
        270,270,270,271,271,271,271,271,270,270,270,270,270,270,270,271,
        271,271,271,271,270,270,270,270,270,270,270,270,270,270,270,270,
        270,270,270,271,271,271,271,271,270,270,270,270,270,270,270,271,
        271,271,271,271,270,270,270,270,270,270,270,270,270,270,270,270
    };
    static readonly short[] East=
    {
        322,322,322,321,321,321,320,321,322,322,322,322,322,322,320,321,
        321,321,321,321,322,322,320,322,322,323,323,323,323,323,323,323,
        323,323,323,323,323,323,323,323,323,323,323,324,324,324,324,324,
        324,324,324,324,325,325,325,325,325,325,325,325,325,325,325,325
    };

    internal static bool Covers(int x,int y)=>(uint)y<West.Length && x>=West[y] && x<East[y];

    internal static GroundRamp Flight(Reconstruction camera)=>new(West[0],East[0],0,Rows*16,
        WalkLevels.Rise,0,Rows*16,Rows*16)
    {
        High=StairHead,
        Ease=GroundRamp.ApproachEase(Rows*16,StairHead,camera)
    };

    internal static ElevationEdits Guides(ElevationEdits survey)=>survey with
    {
        Stairs=survey.Stairs.Concat(new StairGuide[]
        {
            new(true,West[0],0,East[0],0){Free=true},
            new(false,West[^1],Rows*16,East[^1],Rows*16){Free=true}
        }).Distinct().ToArray()
    };

    internal static bool Native(Func<int,int,int> sand,Func<int,int,int> stone)
    {
        if((stone(Left-1,0),stone(Right,0),stone(Right,6))!=(394,391,541) ||
            (sand(Left,Rows),sand(Left+1,Rows),sand(Right-1,Rows))!=(72,99,39))
            return false;
        for(int y=0;y<Rows;y++)
            if((sand(Left,y),sand(Left+1,y),sand(Right-1,y))!=(74,74,75))return false;
        return true;
    }

    internal static WalkLevels.Grade? At(int x,int y)
    {
        if(x<Left-1 || x>Right || (uint)y>=Rows)return null;
        // The first small apron below the painted tread gives the
        // flight enough projected depth to meet the sand continuously.
        int height=WalkLevels.Rise-y*WalkLevels.Rise/Rows;
        return new((short)height,(short)(height-WalkLevels.Rise/Rows),WalkLevels.GradeShape.IslandSouth);
    }
}
