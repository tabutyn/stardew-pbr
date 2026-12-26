namespace StardewPBR;

internal static class QuarryShoulder
{
    const int Tile=16;
    internal const int FirstColumn=87,LastColumn=90;
    internal const int RoadToe=20*Tile,NearToe=22*Tile-4,FootEnd=23*Tile,FarToe=FootEnd-4;

    // Verify both rock courses along the western edge of the quarry,
    // the longer return and the native stream immediately to its west.
    internal static bool Matches(Func<int,int,int> rock,Func<int,int,bool> wet)
    {
        if((rock(90,8),rock(90,9),rock(90,10),rock(90,11))!=(294,319,344,369) ||
            (rock(91,9),rock(91,10),rock(91,11),rock(92,11))!=(493,518,543,544) ||
            (rock(89,18),rock(89,20),rock(89,21),rock(89,22))!=(294,319,344,369) ||
            (rock(90,18),rock(90,19),rock(90,20),rock(90,21))!=(469,494,519,544))return false;
        return wet(86,7) && wet(86,8) && !wet(89,8);
    }

    internal static bool UpperTrim(int x,int y)=>x==90 && y==11;
    internal static bool Covers(int x,int y)=>x>=FirstColumn && x<LastColumn && y>=0 && y<FootEnd/Tile;

    internal static float Toe(int x)
    {
        const int returnStart=(LastColumn-1)*Tile;
        // The wide grass shoulder has already reached the level road
        // at row twenty. Only the narrow painted return extends farther.
        if(x<=returnStart)return RoadToe-Math.Clamp(returnStart-x,0,Tile);
        float t=Math.Clamp((x-returnStart)/(float)Tile,0,1);
        float straight=RoadToe+(NearToe-RoadToe)*t;
        const float curl=4*(FarToe-(NearToe+RoadToe)*.5f);
        return Math.Min(FarToe,straight+curl*t*(1-t));
    }

    internal static float Weight(int x,int y)
    {
        // The shore swings left below the falls. Keep a level strip
        // beside it before climbing the wooded shoulder.
        float start=88*Tile+4-16*Math.Clamp((y-9*Tile)/(7f*Tile),0,1);
        float t=Math.Clamp((x-start)/(LastColumn*Tile-start),0,1);
        return t*t*(3-2*t);
    }
}

internal sealed partial class Terrain
{
    void FitQuarryShoulder(Frame f)
    {
        const int tile=16;
        var area=f.Area;
        int first=Math.Max(0,QuarryShoulder.FirstColumn*tile-area.X);
        int last=Math.Min(w,QuarryShoulder.LastColumn*tile-area.X);
        int end=Math.Min(h,QuarryShoulder.FootEnd-area.Y);
        var art=f.Profiles;
        float HeightAtEdge(int x,int y)
        {
            int wx=x+area.X,wy=y+area.Y;
            float rise=Math.Clamp(QuarryShoulder.Toe(wx)-wy,0,WalkLevels.Rise);
            return rise*QuarryShoulder.Weight(wx,wy);
        }
        for(int x=first;x<last;x++)
        for(int y=0;y<end;y++)
        {
            var tileData=Tile(x,y);
            int i=y*w+x;
            if(!tileData.QuarryShoulder || tileData.SurfaceZ.HasValue || tileData.Material!=null ||
                tileData.Water || tileData.Deck || IsRamp(i) || Bank(i))continue;
            var cell=new BankCell(HeightAtEdge(x,y),HeightAtEdge(x+1,y),
                HeightAtEdge(x+1,y+1),HeightAtEdge(x,y+1));
            bool stone=IsFace(i) && art!=null && art.Sample(x,y)>0 && !art.Turf(x,y) &&
                y+area.Y>=QuarryShoulder.Toe(x+area.X)-WalkLevels.Rise;
            traced.Remove(i);
            crossSlope.Remove(i);
            crossGrades.Remove(i);
            gradedCourses.Remove(i);
            elevation[i]=(short)MathF.Floor(cell.Center);
            face[i]=0;
            if(cell.A==cell.B && cell.B==cell.C && cell.C==cell.D)continue;
            if(stone){gradedCourses[i]=cell;face[i]=16;}
            else {crossGrades[i]=cell;face[i]=15;}
        }
    }
}
