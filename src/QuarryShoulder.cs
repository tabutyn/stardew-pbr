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

    internal const int UpperToeColumn=92,UpperToeRow=7;

    // The north cliff and the lower side turn project over the same
    // column. The exposed gorge at the 444 tile is the upper wall's
    // foot, while the 544 course belongs to the next bluff south.
    internal static bool UpperJoin(Func<int,int,int> rock,Func<int,int,int> floor)=>
        (rock(92,3),rock(92,4),rock(92,5),rock(92,6),rock(92,7))==(294,319,344,369,444) &&
        (rock(91,10),rock(91,11),rock(92,10),rock(92,11))==(518,543,519,544) &&
        (floor(92,7),floor(93,7))==(1597,1598);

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
    void FitQuarryUpperJoin(MapWindow area)
    {
        int left=Math.Max(0,QuarryShoulder.UpperToeColumn*16-area.X);
        int right=Math.Min(w,(QuarryShoulder.UpperToeColumn+1)*16-area.X);
        int start=QuarryShoulder.UpperToeRow*16-area.Y;
        int end=start+16;
        for(int x=left;x<right;x++)
        for(int y=Math.Max(0,start);y<Math.Min(h,end);y++)
        {
            if(!Tile(x,y).QuarryUpperToe)continue;
            // The exposed rock continues toward the next shelf. Ease
            // the joint through this course without adding another wall.
            float Edge(int row)
            {
                float t=(row-start)/16f;
                return WalkLevels.Rise*t*t*(3-2*t);
            }
            float top=Edge(y),bottom=Edge(y+1);
            crossSlope.Remove(y*w+x);
            SetRockCourseCell(y*w+x,new BankCell(top,top,bottom,bottom));
        }
    }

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
