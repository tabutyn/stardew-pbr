namespace StardewPBR;

internal static class FourCornersWestTerrace
{
    internal const int Left=400,Right=576,Crest=64,Foot=126;
    const int Fork=528,Outlet=560;
    const int Shelf=WalkLevels.Rise;

    internal static bool Native(Func<int,int,int> floor,Func<int,int,int> wall)=>
        (wall(25,4),wall(25,7),wall(31,7),wall(35,7),floor(25,8),floor(35,9))==
        (467,542,542,365,512,588);

    internal static bool Covers(int x,int y)=>x>=Left/16 && x<Right/16 &&
        (y<30 || y<34 && x<Fork/16 || y<Outlet/16 && x>=Fork/16);

    internal static float Height(float column,float row)
    {
        if(row<Foot)return Shelf+Shelf*Math.Clamp((Foot-row)/(Foot-Crest),0,1);
        if(column<Fork)return Shelf;
        // Beyond the stone divider, the dirt opening descends from
        // the pasture in two axes as it reaches the lower junction.
        float turn=Smooth((column-Fork)/(Right-Fork))*Smooth((row-352)/104);
        float south=GroundRamp.Grade(row-480,Outlet-480,Shelf,12);
        return south*(1-turn);
    }

    static float Smooth(float value)
    {
        float t=Math.Clamp(value,0,1);
        return t*t*(3-2*t);
    }

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var touched=survey.Stencils.Where(p=>Math.Min(p.AX,p.BX)>=Left && Math.Max(p.AX,p.BX)<=Right &&
            Math.Min(p.AY,p.BY)>=Crest-5 && Math.Max(p.AY,p.BY)<=Foot+7).Select(p=>p.Edge).ToHashSet();
        var native=survey.NativeGuides.ToHashSet();
        var kept=survey.Keep(survey.Pins,Enumerable.Range(0,survey.Edges.Length)
            .Where(i=>!native.Contains(survey.Edges[i]) || !touched.Contains(survey.Edges[i])).ToArray());
        var lines=new TerrainLineBuilder(kept);
        lines.SurveyWall(new[]{(Left,Crest),(Right,Crest)},new[]{(Left,Foot),(Right,Foot)});
        return kept.AddSurvey(lines.Finish(survey:true));
    }
}

internal sealed partial class Terrain
{
    void FitFourCornersWest(Frame frame)
    {
        if(!tiles.Any(t=>t.FourCornersWest))return;
        var area=frame.Area;
        int left=Math.Max(0,FourCornersWestTerrace.Left-area.X),right=Math.Min(w,FourCornersWestTerrace.Right-area.X);
        int bottom=Math.Min(h,560-area.Y);
        for(int y=0;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            var tile=Tile(x,y);
            int row=area.Y+y,col=area.X+x,i=y*w+x;
            if(!tile.FourCornersWest || !HilltopDry(tile) || IsRamp(i) || Bank(i) ||
                CoastAt(x,y)!=null || row>=144 && IsFace(i))continue;
            float Z(int u,int v)=>FourCornersWestTerrace.Height(col+u,row+v);
            SetHilltopCell(x,y,new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1)),IsFace(i));
        }
    }
}
