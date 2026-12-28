namespace StardewPBR;

internal static class RiverlandRims
{
    internal const byte West=1,North=2,NorthLip=3;
    internal const int LipColumn=37,LipRow=4,LipFrame=469,LipEnd=(LipRow+1)*16;

    // The painted turn spans 16 projected rows. The lower front starts
    // ten height units below the turf and six world pixels farther out.
    internal static float LipZ(float row,int shelf)=>shelf-(row-LipRow*16)*(10f/16);
    internal static bool WestSite(Func<int,int,int> wall)=>
        (wall(3,44),wall(3,45),wall(3,46),wall(3,47),wall(2,48),wall(4,47))==(295,320,345,542,442,442);
    internal static bool NorthSite(Func<int,int,int> wall)=>
        (wall(31,7),wall(32,7),wall(33,4),wall(35,7),wall(36,7),wall(37,7))==(541,542,1633,1710,543,544);

    // The dirt path and these raised fields meet at the painted return.
    // Use whole-map contacts so a crop cannot lose half of the solid rim.
    static readonly (int Row,int East)[] WestEdge={
        (544,4),(556,22),(568,45),(588,48),(603,63),(612,88),
        (629,99),(641,108),(663,108),(683,107),(702,107)
    };
    static readonly (int Row,int Left,int Right)[] NorthEdge={
        (0,530,581),(16,528,589),(25,526,601),(39,510,602),
        (48,498,602),(56,498,601),(64,500,598)
    };
    internal static readonly (int Row,int Left,int Right)[] CrownWalls={
        (0,530,590),(16,529,591),(23,518,604),(34,513,607),
        (41,499,606),(54,498,607),(64,499,605)
    };
    static readonly (int X,int Crest,int Base)[] WestFront={
        (0,720,777),(8,720,780),(12,721,784),(16,720,778),
        (28,721,778),(32,718,776),(36,716,782),(44,712,783),
        (48,707,761),(60,705,768),(64,702,762),(76,696,767),
        (80,695,753),(92,688,747),(96,684,744),(100,684,749),(104,673,749)
    };

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var lines=new TerrainLineBuilder(survey);
        lines.SurveyWall(WestFront.Select(p=>(p.X,p.Crest)).ToArray(),
            WestFront.Select(p=>(p.X,p.Base)).ToArray());
        lines.Rim((48,576),(48,588),(63,603),(88,612),(99,629),(108,641),(108,663),(104,673));
        lines.Edge((104,673),(108,688),(108,716),(110,728),(104,749));

        // Replace the native fragments on this return. Saved edits
        // take precedence over these starter guides.
        var replaced=survey.Stencils.Where(p=>
            Math.Max(p.AX,p.BX)<=112 && Math.Min(p.AY,p.BY)>=576 && Math.Max(p.AY,p.BY)<=786)
            .Select(p=>p.Edge).ToHashSet();
        var native=survey.NativeGuides.ToHashSet();
        return survey.Keep(survey.Pins,Enumerable.Range(0,survey.Edges.Length)
            .Where(i=>!native.Contains(survey.Edges[i]) || !replaced.Contains(survey.Edges[i])).ToArray())
            .AddSurvey(lines.Finish(survey:true));
    }

    internal static byte Tile(int x,int y,bool west,bool north)=>
        west && x is >=0 and <7 && y is >=34 and <44?West:
        north && x is >=31 and <38 && y is >=0 and <4?North:
        north && x==LipColumn && y==LipRow?NorthLip:(byte)0;

    internal static bool CrownTile(int id)=>id is 391 or 394 or 412 or 415 or 419 or 437 or 438 or 439 or 441 or 444;

    internal static bool High(byte rim,float col,float row)
    {
        if(rim==West)
        {
            for(int i=1;i<WestEdge.Length;i++)
            {
                var a=WestEdge[i-1];
                var b=WestEdge[i];
                if(row>b.Row && i+1<WestEdge.Length)continue;
                float t=Math.Clamp((row-a.Row)/(b.Row-a.Row),0,1);
                return col<a.East+(b.East-a.East)*t;
            }
        }
        else if(rim==North)
        {
            for(int i=1;i<NorthEdge.Length;i++)
            {
                var a=NorthEdge[i-1];
                var b=NorthEdge[i];
                if(row>b.Row && i+1<NorthEdge.Length)continue;
                float t=Math.Clamp((row-a.Row)/(b.Row-a.Row),0,1);
                return col>=a.Left+(b.Left-a.Left)*t && col<b.Right+(b.Right-a.Right)*t;
            }
        }
        return false;
    }
}

internal sealed partial class Terrain
{
    readonly HashSet<int> riverlandCapOverWater=new();
    internal IEnumerable<int> RiverlandCapOverWater=>riverlandCapOverWater.Where(i=>!Edited(i));
    internal bool HasRiverlandCrownWall=>riverlandCapOverWater.Count!=0?!riverlandCapOverWater.Any(Edited):
        wetCliffRock.Any(i=>Tile(i%w,i/w).RiverlandRim==RiverlandRims.NorthLip && !Edited(i));
    internal int RiverlandCrownLevel=>terraceRise;

    void FitRiverlandRims(Frame frame)
    {
        var area=frame.Area;
        for(int j=0;j<tiles.Length;j++)
        {
            var tile=tiles[j];
            if(tile.RiverlandRim is not (RiverlandRims.West or RiverlandRims.North) || !HilltopDry(tile))continue;
            int left=j%columns*16,top=j/columns*16;
            for(int y=top;y<Math.Min(h,top+16);y++)
            for(int x=left;x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                if(IsFace(i) || IsRamp(i) || Bank(i) || CoastAt(x,y)!=null)continue;
                bool high=RiverlandRims.High(tile.RiverlandRim,area.X+x+.5f,area.Y+y+.5f);
                SetHilltopFlat(x,y,high?terraceRise:0);
            }
        }
        if(frame.Profiles==null)return;
        foreach(int i in frame.Profiles.RiverlandCrown)
        {
            int x=i%w,y=i/w;
            var tile=Tile(x,y);
            if(tile.RiverlandRim!=RiverlandRims.North || tile.Deck || tile.SurfaceZ!=null ||
                tile.Material!=null || IsRamp(i) || IsFace(i) && !Bank(i))continue;
            banks.Remove(i);
            SetHilltopFlat(x,y,terraceRise);
            distance[i]=0;
            if(CoastAt(x,y)!=null)riverlandCapOverWater.Add(i);
        }
        foreach(int i in frame.Profiles.RiverlandLip)
        {
            int x=i%w,y=i/w;
            if(Tile(x,y) is not {RiverlandRim:RiverlandRims.NorthLip,Deck:false,SurfaceZ:null,Material:null})continue;
            int row=area.Y+y;
            float a=RiverlandRims.LipZ(row,terraceRise),b=RiverlandRims.LipZ(row+1,terraceRise);
            banks.Remove(i);
            SetHilltopCell(x,y,new(a,a,b,b),true);
            distance[i]=0;
            wetCliffRock.Add(i);
        }
    }

    void WriteRiverlandCapFloor(int first,int end)
    {
        foreach(int i in RiverlandCapOverWater)
        {
            int x=i%w,row=i/w+elevation[i];
            if(x>=first && x<end && (uint)row<(uint)h)
                floor[row*w+x]=Math.Max(floor[row*w+x],elevation[i]);
        }
    }
}
