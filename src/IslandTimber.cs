namespace StardewPBR;

internal static class IslandTimber
{
    readonly record struct Flight(int Left,int Right,int Top,int Bottom);

    const int Length=4;
    static bool Tread(int tile)=>tile is 312 or 338 or 339;

    internal static ElevationEdits Guides(ElevationEdits survey)=>
        WalkLevels.MarkStairs(survey,(592,640,528,592),(1360,1408,480,544));

    internal static WalkLevels.Plan? Measure(int width,int height,Func<int,int,int> back,Func<int,int,int> rock,
        Func<int,int,bool> dry,Func<int,int,int>? cliffFoot=null)
    {
        var flights=new List<Flight>();
        for(int y=1;y+Length<height;y++)
        for(int x=1;x+2<width;x++)
        {
            if(rock(x-1,y+Length)!=544 || !Column(x,y))continue;
            int right=x+1;
            while(right<width-1 && Column(right,y))right++;
            if(right-x<2 || right-x>8 || rock(right,y+Length)!=541)continue;
            flights.Add(new(x,right,y,y+Length));
            x=right;
        }
        if(flights.Count==0)return null;

        var regions=new int[width*height];
        for(int i=0;i<regions.Length;i++)regions[i]=dry(i%width,i/width)?0:-1;
        var links=new List<(int Upper,int Lower)>();
        foreach(var flight in flights)
            for(int x=flight.Left;x<flight.Right;x++)
            {
                for(int y=flight.Top;y<flight.Bottom;y++)regions[y*width+x]=-1;
                links.Add(((flight.Top-1)*width+x,flight.Bottom*width+x));
            }
        var levels=WalkLevels.Resolve(regions,width,links,WalkLevels.Rise);
        if(cliffFoot!=null)FitShelves(levels,regions,width,height,cliffFoot);
        var grades=new Dictionary<int,WalkLevels.Grade>();
        var stairs=new List<WalkLevels.NativeStair>();
        foreach(var flight in flights)
        {
            int lower=flight.Bottom*width,upper=(flight.Top-1)*width;
            for(int x=flight.Left;x<flight.Right;x++)
            {
                int low=levels[lower+x],high=levels[upper+x];
                if(low<0 || high-low!=WalkLevels.Rise)continue;
                for(int y=flight.Top;y<flight.Bottom;y++)
                {
                    int from=high-(y-flight.Top)*WalkLevels.Rise/Length;
                    grades[y*width+x]=new((short)from,(short)(from-WalkLevels.Rise/Length));
                }
            }
            int foot=levels[lower+flight.Left],shelf=levels[upper+flight.Left];
            if(foot<0 || shelf-foot!=WalkLevels.Rise ||
                Enumerable.Range(flight.Left,flight.Right-flight.Left).Any(x=>levels[lower+x]!=foot || levels[upper+x]!=shelf))
                continue;
            var ramp=new GroundRamp(flight.Left*16,flight.Right*16,flight.Top*16,flight.Bottom*16,shelf,foot,0,0)
                {High=foot+.8f*(shelf-foot)};
            stairs.Add(new(ramp,31));
        }
        return grades.Count==0?null:new(levels,grades,stairs.ToArray());

        bool Column(int x,int y)
        {
            if(Tread(back(x,y-1)) || Tread(back(x,y+Length)) || !dry(x,y-1) || !dry(x,y+Length))
                return false;
            for(int row=y;row<y+Length;row++)
                if(!Tread(back(x,row)) || !dry(x,row))return false;
            return true;
        }
    }
    static void FitShelves(short[] levels,int[] regions,int width,int height,Func<int,int,int> cliffFoot)
    {
        var contacts=new HashSet<(int Lower,int Upper)>();
        for(int y=4;y+1<height;y++)
        {
            (int Lower,int Upper) prior=default;
            int run=0;
            for(int x=0;x<width;x++)
            {
                var pair=(Lower:regions[(y+1)*width+x],Upper:regions[(y-4)*width+x]);
                if(pair.Lower<=0 || pair.Upper<=0 || pair.Lower==pair.Upper ||
                    cliffFoot(x,y) is not (541 or 542 or 543 or 544))
                {
                    run=0;
                    continue;
                }
                run=run!=0 && pair==prior?run+1:1;
                prior=pair;
                if(run==3)contacts.Add(pair);
            }
        }
        if(contacts.Count==0)return;

        // Only exact, repeated wall feet can extend a staircase's level
        // to an unreachable shelf. Conflicting paths leave it unassigned.
        var above=contacts.ToLookup(pair=>pair.Lower,pair=>pair.Upper);
        var fixedLevels=new Dictionary<int,short>();
        for(int i=0;i<levels.Length;i++)
            if(levels[i]>=0)fixedLevels.TryAdd(regions[i],levels[i]);
        var seen=new HashSet<(int Region,short Height)>();
        var reached=new Queue<(int Region,short Height)>();
        foreach(var (region,level) in fixedLevels)reached.Enqueue((region,level));
        while(reached.TryDequeue(out var root))
            foreach(int region in above[root.Region])
            {
                short z=(short)(root.Height+WalkLevels.Rise);
                if(z>240 || fixedLevels.ContainsKey(region) || !seen.Add((region,z)))continue;
                reached.Enqueue((region,z));
            }
        var unique=seen.GroupBy(item=>item.Region).Where(group=>group.Count()==1)
            .ToDictionary(group=>group.Key,group=>group.Single().Height);
        for(int i=0;i<levels.Length;i++)
            if(levels[i]<0 && unique.TryGetValue(regions[i],out short level))levels[i]=level;
    }
}

internal sealed partial class Terrain
{
    void FitNativeStairApproaches(Frame frame)
    {
        if(!frame.Reconstruction.Calibrated || !tiles.Any(tile=>tile.NativeStair!=null))return;
        var area=frame.Area;
        foreach(var site in tiles.Select(tile=>tile.NativeStair).OfType<WalkLevels.NativeStair>().Distinct())
        {
            var stair=site.Ramp;
            var ramp=stair with {
                Left=stair.Left-area.X,Right=stair.Right-area.X,
                Top=stair.Top-area.Y,Bottom=stair.Bottom-area.Y,
                Ease=GroundRamp.ApproachEase(stair.Bottom-stair.Top,stair.High-stair.Low,frame.Reconstruction)
            };
            var bowl=new StairBowl(ramp.Shelf,ramp.High,site.Radius);
            float middle=(ramp.Left+ramp.Right)*.5f;
            int first=Math.Max(0,ramp.Top-site.Radius-(int)MathF.Ceiling(ramp.Shelf-ramp.High));
            for(int y=first;y<Math.Min(h,ramp.Bottom);y++)
            for(int x=Math.Max(0,ramp.Left);x<Math.Min(w,ramp.Right);x++)
            {
                int i=y*w+x;
                var tile=Tile(x,y);
                if(tile.NativeStair!=site || !HilltopDry(tile) || Bank(i) || CoastAt(x,y)!=null)continue;
                if(y>=ramp.Top)
                {
                    ClearHilltopJoin(i);
                    traced.Remove(i);
                    SetIncline(i,ramp.Z(y),ramp.Z(y+1));
                }
                else if(!IsFace(i) && (tile.NativeWalk==ramp.Shelf || tile.NativeGrade.HasValue))
                {
                    float Z(int u,int v)=>bowl.Height(x+u-middle,y+v-ramp.Top);
                    SetHilltopCell(x,y,new(Z(0,0),Z(1,0),Z(1,1),Z(0,1)),false);
                }
            }
            if(ramp.Left<0 || ramp.Right>w || ramp.Top<0 || ramp.Bottom>=h)continue;
            int existing=Ramps.FindIndex(other=>other.Left==ramp.Left && other.Right==ramp.Right &&
                Math.Abs(other.Top-ramp.Top)<=16 && other.Bottom==ramp.Bottom);
            if(existing<0)Ramps.Add(ramp);
            else Ramps[existing]=ramp;
        }
    }

    // The complete map supplies both landings, even when only part of
    // the treads or a grass shelf fits in the current capture.
    void FitNativeWalk(Frame frame)
    {
        var area=frame.Area;
        var islandStair=IslandSouthSteps.Flight(frame.Reconstruction);
        for(int i=0;i<tiles.Length;i++)
        {
            var tile=tiles[i];
            if(tile.NativeWalk==null && tile.NativeGrade==null)continue;
            int left=i%columns*16,top=i/columns*16;
            int right=Math.Min(w,left+16),bottom=Math.Min(h,top+16);
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                int index=y*w+x;
                if(tile.NativeGrade is WalkLevels.Grade grade)
                {
                    if(grade.Shape==WalkLevels.GradeShape.IslandSouth && !IslandSouthSteps.Covers(area.X+x,area.Y+y))continue;
                    if(grade.Shape==WalkLevels.GradeShape.FarmPassageCheek &&
                        (face[index]!=0 && !CutGround(index) || elevation[index]!=0 ||
                         !FourCornersPassages.Cheek(area.X+x)))continue;
                    float step=(grade.Bottom-grade.Top)/16f;
                    float z=grade.Top+(y-top)*step;
                    float next=z+step;
                    if(grade.Shape==WalkLevels.GradeShape.FarmPassageCheek && frame.Reconstruction.Calibrated)
                        (z,next)=FourCornersPassages.CheekHeights(area.X+x,area.Y+y,frame.Reconstruction);
                    else if(grade.Shape==WalkLevels.GradeShape.IslandSouth && frame.Reconstruction.Calibrated)
                    {
                        z=islandStair.Z(area.Y+y);
                        next=islandStair.Z(area.Y+y+1);
                    }
                    else if(grade.Shape==WalkLevels.GradeShape.WizardTower)
                    {
                        z=WizardRoomArt.StairHeight(area.Y+y);
                        next=WizardRoomArt.StairHeight(area.Y+y+1);
                    }
                    crossGrades.Remove(index);
                    gradedCourses.Remove(index);
                    crossSlope.Remove(index);
                    SetIncline(index,z,next);
                }
                else if(tile.NativeWalk is short level)
                {
                    if(tile.NativeFlat && CrossGrade(index))SetHilltopFlat(x,y,level);
                    else if(face[index]==0)elevation[index]=level;
                }
            }
        }
    }
}
