namespace StardewPBR;

internal static class IslandSoutheastCliffs
{
    internal const int Width=688,Height=960,End=464,ReliefLeft=480,ReliefTop=240;
    internal const int ReliefWidth=Width-ReliefLeft,ReliefHeight=End-ReliefTop;
    readonly record struct Contact(int X,int Crest,int Toe);
    // The cove wraps around one clearing. The steep changes with X
    // are the returning wings, not separate elevation courses.
    static readonly Contact[] Wall=
    {
        new(0,384,440),new(76,384,440),new(89,377,446),new(99,361,428),
        new(106,357,421),new(109,301,356),new(113,286,333),new(121,279,332),
        new(132,269,332),new(137,260,329),new(142,196,253),new(151,185,238),
        new(164,176,232),new(192,176,234),new(218,176,236),new(255,175,232),
        new(272,167,224),new(287,158,216),new(300,145,203),new(305,130,185),
        new(324,128,185),new(377,128,188),new(400,128,185),new(416,133,193),
        new(425,154,211),new(440,163,222),new(458,171,234),new(474,176,236),
        new(481,182,237),new(486,268,322),new(497,272,328),new(512,279,339),
        new(530,288,346),new(544,293,345),new(547,307,362),new(550,370,445),
        new(573,375,451),new(595,384,449),new(Width,384,448)
    };

    internal static bool Native(Func<int,int,int> rock,Func<int,int,int> backdrop)=>
        (rock(22,8),rock(21,11),rock(14,14),rock(1,27),rock(38,24),rock(41,26))==
        (467,542,543,543,1742,1795) &&
        (backdrop(0,0),backdrop(17,1),backdrop(17,2),backdrop(17,3))==(17,180,212,244);

    internal const int StampLeft=608,StampTop=384;
    internal const int ArchLeft=623,ArchRight=657;
    static readonly (int X,int Row)[] ArchRoof={
        (ArchLeft,445),(629,438),(631,413),(633,409),(645,409),
        (647,414),(649,434),(653,441),(ArchRight,448)
    };

    internal static int RoofRow(int col)
    {
        for(int i=1;i<ArchRoof.Length;i++)
        {
            var a=ArchRoof[i-1];var b=ArchRoof[i];
            if(col<=b.X)return a.Row+(int)MathF.Round((b.Row-a.Row)*(col-a.X)/(float)(b.X-a.X));
        }
        return ArchRoof[^1].Row;
    }

    internal static bool CoastalStone(int x,int y,int tile)=>x is >=34 and <=42 && y is >=25 and <28 &&
        tile is 514 or 540 or 542 or 543 or >=1767 and <=1770 or >=1792 and <=1795 or 1817 or 1820;

    internal static (float Crest,float Toe) At(int col)
    {
        col=Math.Clamp(col,0,Width);
        for(int i=1;i<Wall.Length;i++)
        {
            var b=Wall[i];
            if(col>b.X)continue;
            var a=Wall[i-1];
            float t=(col-a.X)/(float)(b.X-a.X);
            return (a.Crest+(b.Crest-a.Crest)*t,a.Toe+(b.Toe-a.Toe)*t);
        }
        return (Wall[^1].Crest,Wall[^1].Toe);
    }

    internal static float Surface((float Crest,float Toe) course,int row,int rise)
    {
        float depth=Math.Max(course.Toe-course.Crest,rise);
        return rise*(1-Math.Clamp((row-course.Crest)/depth,0,1));
    }

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var replaced=survey.Stencils.Where(p=>Math.Min(p.AY,p.BY)>=109 &&
            Math.Max(p.AY,p.BY)<=End).Select(p=>p.Edge).ToHashSet();
        var native=survey.NativeGuides.ToHashSet();
        var keep=survey.Keep(survey.Pins,Enumerable.Range(0,survey.Edges.Length)
            .Where(i=>!native.Contains(survey.Edges[i]) || !replaced.Contains(survey.Edges[i])).ToArray());
        var lines=new TerrainLineBuilder(survey);
        lines.SurveyWall(Wall.Select(p=>(p.X,p.Crest)).ToArray(),Wall.Select(p=>(p.X,p.Toe)).ToArray());
        return keep.AddSurvey(lines.Finish(survey:true));
    }
}

internal sealed partial class Terrain
{
    float[]? islandSoutheastRelief;

    void FitIslandSoutheastCliffs(Frame frame)
    {
        if(!tiles.Any(t=>t.IslandSoutheastCliff))return;
        var area=frame.Area;
        int end=Math.Min(h,IslandSoutheastCliffs.End-area.Y);
        var arch=frame.Profiles?.IslandSoutheastArch;
        if(frame.Profiles?.IslandSoutheastRelief is { } relief)BuildIslandSoutheastRelief(relief);
        for(int x=0;x<w;x++)
        {
            int col=x+area.X;
            var a=IslandSoutheastCliffs.At(col);
            var b=IslandSoutheastCliffs.At(col+1);
            float Z(int u,int v)=>IslandSoutheastHeight(u==0?a:b,col+u,v+area.Y);
            for(int y=0;y<end;y++)
            {
                var tile=Tile(x,y);
                if(!tile.IslandSoutheastCliff || tile.OrbitBackdrop || tile.Deck ||
                    tile.Material!=null || tile.SurfaceZ.HasValue)continue;
                int i=y*w+x;
                bool coastRock=tile.Water && frame.Profiles?.IslandSoutheastStoneAt(i)==true;
                if(tile.Water && !coastRock || IsRamp(i) || Bank(i) && !coastRock)continue;
                var cell=new BankCell(Z(0,y),Z(1,y),Z(1,y+1),Z(0,y+1));
                crossSlope.Remove(i);
                if(!coastRock)
                {
                    SetRockCourseCell(i,cell);
                    continue;
                }
                // Solid atlas ink over the sea belongs to the same
                // front as the dry cliff. The cutout keeps its water.
                banks.Remove(i);
                SetHilltopCell(x,y,cell,true);
                if(!HasCorners(i))gradedCourses[i]=cell;
                face[i]=16;
                distance[i]=0;
                wetCliffRock.Add(i);
            }
            var (roof,ceiling)=IslandSoutheastRoof(x+area.X,arch);
            if(ceiling<=0)continue;
            int front=(int)MathF.Floor(roof-area.Y+ceiling);
            if(front<0 || front>=h)continue;
            caveTunnels.Add((x,front-StreamArch.Depth,front,DefaultWater,ceiling,(short)terraceRise));
        }
    }
    void BuildIslandSoutheastRelief(CliffReliefField relief)
    {
        const int width=IslandSoutheastCliffs.ReliefWidth,height=IslandSoutheastCliffs.ReliefHeight,stride=width+1;
        var fitted=new float[stride*(height+1)];
        for(int x=0;x<=width;x++)
        {
            var course=IslandSoutheastCliffs.At(IslandSoutheastCliffs.ReliefLeft+x);
            for(int y=height;y>=0;y--)
            {
                float z=IslandSoutheastCliffs.Surface(course,IslandSoutheastCliffs.ReliefTop+y,terraceRise);
                float wall=Math.Clamp(Math.Min(z,terraceRise-z)/12,0,1);
                wall*=wall*(3-2*wall);
                float boundary=Math.Clamp(Math.Min(x,Math.Min(y,height-y))/8f,0,1);
                float detail=relief.RoundedDepth(x,y)*wall*boundary;
                int i=y*stride+x;
                float minimum=Math.Clamp(terraceRise-(IslandSoutheastCliffs.ReliefTop+y-course.Crest),0,terraceRise);
                float displaced=Math.Clamp(z+detail,minimum,terraceRise);
                // Keep every texel in forward camera order while allowing
                // painted stones to bulge outward between crest and toe.
                fitted[i]=y==height?displaced:Math.Min(displaced,fitted[i+stride]+1);
            }
        }
        islandSoutheastRelief=fitted;
    }

    float IslandSoutheastHeight((float Crest,float Toe) course,int col,int row)
    {
        int x=col-IslandSoutheastCliffs.ReliefLeft,y=row-IslandSoutheastCliffs.ReliefTop;
        return islandSoutheastRelief is { } relief &&
            (uint)x<=IslandSoutheastCliffs.ReliefWidth && (uint)y<=IslandSoutheastCliffs.ReliefHeight
            ?relief[y*(IslandSoutheastCliffs.ReliefWidth+1)+x]:IslandSoutheastCliffs.Surface(course,row,terraceRise);
    }

    internal (int Row,float Height) IslandSoutheastRoof(int col,StreamArch? arch)
    {
        if(arch==null && (col<IslandSoutheastCliffs.ArchLeft || col>=IslandSoutheastCliffs.ArchRight))return default;
        int row=arch?.RoofRow(col)??IslandSoutheastCliffs.RoofRow(col);
        if(row==0)return default;
        float Height(int x)=>IslandSoutheastHeight(IslandSoutheastCliffs.At(x),x,row);
        return (row,(Height(col)+Height(col+1))*.5f);
    }

}
