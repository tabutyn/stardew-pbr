using StardewPBR;

internal static class GroundInput
{
    internal static uint Ink(Sheet? sheet,int id,int x,int y)
    {
        if(sheet==null || id<0)return 0;
        int cols=sheet.Width/16,u=id%cols*16+x,v=id/cols*16+y;
        return v>=sheet.Height?0:BitConverter.ToUInt32(sheet.Bytes,4*(v*sheet.Width+u));
    }

    internal static byte[]? Read(xTile.Map map,int width,int height,IReadOnlyDictionary<string,Sheet> sheets)
    {
        var survey=GroundSurvey.Read(map,new(0,0,width,height),width,height);
        if(survey==null || sheets.GetValueOrDefault("Maps/spring_outdoorsTileSheet") is not { Width:400 } spring)return null;
        var island=sheets.GetValueOrDefault("Maps/spring_island_tilesheet_1");
        var secondary=sheets.GetValueOrDefault("Maps/spring_outdoorsTileSheet2");
        var town=sheets.GetValueOrDefault("Maps/spring_town");
        var sand=sheets.GetValueOrDefault("Maps/island_tilesheet_1");
        return survey.Fit(width,height,(i,x,y)=>Ink(spring,i,x,y),(i,x,y)=>Ink(secondary,i,x,y),
            (i,x,y)=>Ink(island,i,x,y),(i,x,y)=>Ink(town,i,x,y),
            sand==null?null:(x,y)=>Ink(sand,134,x,y));
    }
}
