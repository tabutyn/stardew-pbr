namespace StardewPBR;

internal static class FarmWalkBasins
{
    // The low dirt curves behind the raised western field. Its rear edge is
    // grass, so the approach climbs continuously and the south rock stays solid.
    internal const int WildernessLeft=44,WildernessRight=382;
    static readonly (int X,int Lip)[] WildernessRear={
        (WildernessLeft,222),(64,263),(96,299),(128,317),(174,322),
        (220,339),(258,346),(302,357),(338,371),(WildernessRight,387)
    };

    internal static bool EastRimTile(int x,int y)=>x is >=74 and <80 && y is >=17 and <25;
    internal static bool RimTile(int x,int y)=>EastRimTile(x,y) || x is >=2 and <24 && y is >=11 and <28;

    static readonly (int Col,int Lip,int Toe)[] EastRim={
        (1184,324,380),(1200,323,377),(1216,318,377),(1224,314,379),
        (1232,311,369),(1240,306,364),(1248,304,360),(1264,304,364),(1280,306,365)
    };

    internal static ElevationEdits WildernessGuides(ElevationEdits survey)
    {
        var pen=new TerrainLineBuilder(survey);
        pen.SurveyWall(EastRim.Select(p=>(p.Col,p.Lip)).ToArray(),
            EastRim.Select(p=>(p.Col,p.Toe)).ToArray());
        var fronts=survey.Fronts.ToDictionary(front=>front.Edge);
        var native=survey.NativeGuides.ToHashSet();
        var keep=Enumerable.Range(0,survey.Edges.Length).Where(i=>{
            var edge=survey.Edges[i];
            return edge.X*ElevationEdits.Cell<1184 || !native.Contains(edge) ||
                !fronts.TryGetValue(edge,out var front) ||
                (front.CrestGuide??front.ToeGuide) is not (>=288 and <400);
        }).ToArray();
        return survey.Keep(survey.Pins,keep).AddSurvey(pen.Finish(survey:true));
    }

    internal static float EastHeight(float x,float row,int rise)
    {
        for(int j=1;j<EastRim.Length;j++)
        {
            var a=EastRim[j-1];
            var b=EastRim[j];
            if(x>b.Col && j<EastRim.Length-1)continue;
            float t=Math.Clamp((x-a.Col)/(b.Col-a.Col),0,1);
            float lip=a.Lip+(b.Lip-a.Lip)*t;
            float toe=a.Toe+(b.Toe-a.Toe)*t;
            return Math.Clamp((toe-row)/(toe-lip),0,1)*rise;
        }
        return 0;
    }

    internal static float RearLip(float x)
    {
        for(int j=1;j<WildernessRear.Length;j++)
        {
            var a=WildernessRear[j-1];
            var b=WildernessRear[j];
            if(x>b.X && j<WildernessRear.Length-1)continue;
            float t=Math.Clamp((x-a.X)/(b.X-a.X),0,1);
            return a.Lip+(b.Lip-a.Lip)*t;
        }
        return WildernessRear[^1].Lip;
    }

    internal static short[]? Measure(string? asset,int width,int height,
        Func<int,int,int> floor,Func<int,int,int> rock,Func<int,int,bool> dry)
    {
        // The collision layout distinguishes the main field from the surrounding
        // raised shelves. Check painted landmarks before using the vanilla datum.
        (int X,int Y) field=asset?.ToLowerInvariant() switch
        {
            "maps/farm_combat" when width==80 && height==65 &&
                (rock(10,5),rock(16,8),rock(49,5),floor(42,29),floor(49,29))==(493,518,545,1246,1277)
                =>(37,34),
            "maps/farm_ranching" when width==100 && height==75 &&
                (rock(10,5),rock(16,8),rock(49,5),floor(45,34),floor(70,48))==(468,518,152,513,205)
                =>(45,34),
            "maps/farm_foraging" when width==80 && height==65 &&
                (rock(10,5),rock(49,5),floor(16,8),floor(45,34),floor(70,28))==(493,16,1094,1230,1243)
                =>(42,29),
            _=>(-1,-1)
        };
        if(field.X<0 || !dry(field.X,field.Y))return null;

        var levels=new short[width*height];
        Array.Fill(levels,(short)-1);
        var queue=new Queue<int>();
        Visit(field.X,field.Y);
        while(queue.TryDequeue(out int i))
        {
            int x=i%width,y=i/width;
            Visit(x-1,y);
            Visit(x+1,y);
            Visit(x,y-1);
            Visit(x,y+1);
        }
        return levels;

        void Visit(int x,int y)
        {
            if((uint)x>=width || (uint)y>=height)return;
            int i=y*width+x;
            if(levels[i]==0 || !dry(x,y))return;
            levels[i]=0;
            queue.Enqueue(i);
        }
    }
}

internal sealed partial class Terrain
{
    void FitWildernessRim(MapWindow area)
    {
        if(!tiles.Any(tile=>tile.WildernessRim))return;
        FitWildernessEast(area);
        int left=Math.Max(0,FarmWalkBasins.WildernessLeft-area.X);
        int right=Math.Min(w,FarmWalkBasins.WildernessRight-area.X);
        for(int x=left;x<right;x++)
        {
            float lip=FarmWalkBasins.RearLip(area.X+x);
            int first=Math.Max(0,(int)lip-34-area.Y);
            int end=Math.Min(h,(int)lip+34-area.Y);
            for(int y=first;y<end;y++)
            {
                int i=y*w+x;
                if(!Tile(x,y).WildernessRim || !HilltopDry(Tile(x,y)) || IsFace(i) ||
                    Bank(i) || IsRamp(i) || CoastAt(x,y)!=null)continue;

                float Z(int u,int v)
                {
                    int col=area.X+x+u;
                    float start=FarmWalkBasins.RearLip(col)-14;
                    float across=Math.Min(col-FarmWalkBasins.WildernessLeft,FarmWalkBasins.WildernessRight-col);
                    float blend=Smooth(across/12f);
                    float z=terraceRise*Smooth((area.Y+y+v-start)/30f);
                    return elevation[i]+(z-elevation[i])*blend;
                }
                SetHilltopCell(x,y,new(Z(0,0),Z(1,0),Z(1,1),Z(0,1)),false);
            }
        }
    }

    void FitWildernessEast(MapWindow area)
    {
        int first=Math.Max(0,1184-area.X),end=Math.Min(w,1280-area.X);
        for(int y=Math.Max(0,272-area.Y);y<Math.Min(h,400-area.Y);y++)
        for(int x=first;x<end;x++)
        {
            int i=y*w+x;
            var tile=Tile(x,y);
            if(!tile.WildernessRim || !HilltopDry(tile) || Bank(i) || CoastAt(x,y)!=null)continue;
            if(IsFace(i))
            {
                float Z(int u,int v)=>FarmWalkBasins.EastHeight(area.X+x+u,area.Y+y+v,terraceRise);
                var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
                SetHilltopCell(x,y,cell,true);
            }
            else if(Level(x,y)>terraceRise)
                SetHilltopFlat(x,y,terraceRise);
        }
    }
}
