namespace StardewPBR;

internal static class RailApproach
{
    internal const byte NorthWall=5,EastWalk=6,YardWall=7,MixedStairCheek=8,EastReturn=9,WestWall=10;
    internal const int StairLeft=842,StairBoardLeft=848,StairRight=912,StairTop=224,StairBottom=320;
    const int NorthLeft=35*16,YardLeft=53*16,ReturnLeft=68*16;

    // Measured courses of the native atlas. The upper wall behind the
    // timber stair and the bend toward the rail tunnel are separate faces.
    static readonly (int X,int Lip,int Foot)[] NorthCourse=
    {
        (560,33,143),(976,33,143),(996,41,171),(1012,52,184),
        (1028,68,200),(1044,84,215),(1060,100,229),(1076,115,239),
        (1092,130,251),(1120,158,270)
    };
    static readonly (int X,int Lip,int Foot)[] YardCourse=
    {
        (848,RailBluff.Lip,RailBluff.Toe),(896,468,575),(916,473,605),
        (932,484,608),(948,500,638),(964,516,640),(980,532,655),
        (996,548,670),(1012,565,684),(1028,581,704),(1044,596,722),
        (1060,613,737),(1076,628,752),(1092,642,755),(1120,670,763)
    };

    // Between the west tunnel arch and the middle flight. Keep the
    // ledge on a single level until the stone actually begins.
    static readonly (int X,int Lip,int Foot)[] WestCourse=
    {
        (64,557,628),(80,574,637),(96,587,659),(116,571,669),(132,558,666),(148,535,638),
        (164,522,614),(188,502,609),(196,497,607),(320,497,607),
        (332,493,598),(344,485,585),(356,477,578),(368,469,575),
        (381,456,568)
    };

    internal static bool NativeWest(Func<int,int,int> stone)=>
        (stone(10,32),stone(13,31),stone(16,31),stone(17,32),stone(23,29),stone(23,30))==
        (368,467,468,492,469,494);

    internal static ElevationEdits WestGuides(ElevationEdits survey)
    {
        var lines=new TerrainLineBuilder(survey);
        // The trail at the west end blends into the shelf. The actual
        // stone guide begins east of it, where both contacts are visible.
        var stone=WestCourse.Where(p=>p.X>=96).ToArray();
        lines.SurveyWall(stone.Select(p=>(p.X,p.Lip)).ToArray(),
            stone.Select(p=>(p.X,p.Foot)).ToArray());
        var guides=survey.AddSurvey(lines.Finish(survey:true));
        return guides with {
            Stairs=guides.Stairs.Concat(new StairGuide[]{
                new(true,RailBluff.StairLeft,RailBluff.StairTop,RailBluff.StairRight,RailBluff.StairTop),
                new(false,RailBluff.StairLeft,RailBluff.StairBottom,RailBluff.StairRight,RailBluff.StairBottom),
                new(true,StairBoardLeft,StairTop,StairRight,StairTop),
                new(false,StairBoardLeft,StairBottom,StairRight,StairBottom)
            }).Distinct().ToArray()
        };
    }

    internal static byte WestBand(int x,int y)
    {
        if(x==26 && y is >=28 and <=35)return RailBluff.Stair;
        return x is >=4 and <=23 && y>=28 && y*16<=West(x*16).Toe+3?WestWall:(byte)0;
    }
    internal static (int Lip,int Toe) West(int x)=>At(WestCourse,x);

    internal static bool Native(Func<int,int,int> stone,Func<int,int,int> ground)
    {
        if((stone(35,2),stone(46,8),stone(62,10),stone(67,14),stone(57,37),stone(66,46))!=
           (466,542,541,922,541,268) ||
           (stone(68,28),stone(68,29),stone(68,36))!=(416,441,541))return false;
        for(int x=53;x<=56;x++)
        {
            if(ground(x,13)!=(x==56?228:226) || ground(x,20)!=472)return false;
            for(int y=14;y<=19;y++)
                if(ground(x,y) is not (338 or 339))return false;
        }
        return true;
    }

    internal static byte Band(int x,int y)
    {
        if(x>=70)return 0;
        if(x*16>=ReturnLeft && y is >=15 and <=37)return EastReturn;
        if(x*16>=NorthLeft && y*16<=North(x*16+16).Toe+16)return NorthWall;
        if(x==52 && y is >=14 and <=19)return MixedStairCheek;
        if(x*16<YardLeft)return 0;
        if(y<=23)return EastWalk;
        return y*16<=Yard(x*16+16).Toe+16?YardWall:(byte)0;
    }

    // The narrow east shelf turns over its own cap above the lower
    // track wall. Its vertical side follows the repeated native rim tiles.
    internal static float ReturnRise(int x,int y)
    {
        float cross=Math.Clamp((x-ReturnLeft)/9f,0,1);
        int top=x<ReturnLeft+8?472:478;
        return cross*RockSection.Between(top,590,WalkLevels.Rise).Height(y);
    }

    internal static (int Lip,int Toe) North(int x)=>At(NorthCourse,x);
    internal static (int Lip,int Toe) Yard(int x)=>At(YardCourse,x);
    internal static (float Lip,float Toe) WestGuide(int x)=>Guide(WestCourse,x);
    internal static (float Lip,float Toe) NorthGuide(int x)=>Guide(NorthCourse,x);
    internal static (float Lip,float Toe) YardGuide(int x)=>Guide(YardCourse,x);

    static (int Lip,int Toe) At((int X,int Lip,int Foot)[] course,int x)
    {
        var (lip,toe)=Guide(course,x);
        return ((int)MathF.Round(lip),(int)MathF.Round(toe));
    }

    static (float Lip,float Toe) Guide((int X,int Lip,int Foot)[] course,int x)
    {
        if(x<=course[0].X)return (course[0].Lip,course[0].Foot);
        for(int i=1;i<course.Length;i++)
        {
            var (end,lip,foot)=course[i];
            if(x>end)continue;
            var (start,fromLip,fromFoot)=course[i-1];
            float t=(x-start)/(float)(end-start);
            return (fromLip+(lip-fromLip)*t,fromFoot+(foot-fromFoot)*t);
        }
        return (course[^1].Lip,course[^1].Foot);
    }

    internal static float WalkHeight(int x,int row)
    {
        // The grass next to the treads reaches the same two landings.
        // At the outer bend the foot of the northern wall stays level.
        int delay=Math.Max(0,North(x).Toe+6-StairTop);
        float fraction=Math.Clamp((StairBottom+delay-row)/(float)(StairBottom-StairTop),0,1);
        return WalkLevels.Rise*(1+fraction);
    }
}
