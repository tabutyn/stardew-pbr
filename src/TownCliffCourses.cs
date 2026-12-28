namespace StardewPBR;

// The north lane is between two courses. The Town atlas paints its
// trees in front of both courses, sometimes replacing a collision cell.
internal static class TownCliffCourses
{
    internal readonly record struct Band(int Left,int Right,int Top,int Bottom,int Base,int Foot);

    internal static readonly Band Ridge=new(64,1072,0,256,TownTerraces.Terrace,8);
    internal static readonly Band NorthUpper=new(40*16,58*16,0,48,TownTerraces.Terrace,2);
    internal static readonly Band NorthLower=new(40*16,58*16,48,144,0,8);
    internal static readonly Band South=new(56*16,60*16,748,850,0,50);
    internal static readonly Band Maze=new(28*16,33*16,91,161,0,9);
    internal static readonly Band EastBank=new(99*16,130*16,0,656,0,40);
    internal const int EastRidgeLeft=104*16,EastRidgeRight=119*16;
    const int EastTurn=107*16,EastShoulder=115*16;
    const int EastSideWidth=8;
    static readonly (int Y,int X)[] RiverEdge={
        (0,1648),(232,1648),(246,1649),(265,1634),(290,1630),
        (294,1618),(331,1617),(348,1621),(381,1625),(395,1632),
        (416,1626),(448,1616),(464,1602),(565,1602),(597,1605),(656,1620)
    };

    internal static bool EastSite(Func<int,int,int> rock)
    {
        // The short upper turn shares its end with the long wall, but one
        // middle stone uses a crest frame in the native taper.
        if((rock(104,5),rock(104,8),rock(106,9),rock(107,9),rock(107,13),rock(107,16),
            rock(111,14),rock(111,15),rock(114,16))!=(466,541,540,366,445,541,447,448,542) ||
            (rock(101,23),rock(101,36),rock(105,40),rock(108,40))!=(541,464,544,541))
            return false;
        for(int row=0;row<4;row++)
        for(int col=0;col<=row;col++)
        {
            int expected=(row,col)==(2,2)?470:470+25*row+col;
            if(rock(EastShoulder/16+col,13+row)!=expected)return false;
        }
        return true;
    }

    internal static float EastBase(float x,float row)
    {
        const int shelf=TownTerraces.Terrace;
        // The river path stays below the whole hillside. Three bends
        // of its outside wall share the same upper landing.
        float Side(float edge)=>Math.Clamp((x-edge)/7,0,1);
        float northEdge=1576+8*Math.Clamp((row-20)/54,0,1);
        float north=new CliffPlane(140,0,shelf).Height(row)*Side(northEdge);
        float hookToe=219+18*Math.Clamp((x-1600)/48,0,1);
        float hook=new CliffPlane(hookToe,0,shelf).Height(row)*Side(1600);
        float center=shelf*Side(RiverEdge[^1].X);
        for(int i=1;i<RiverEdge.Length;i++)
        {
            if(row>RiverEdge[i].Y)continue;
            var a=RiverEdge[i-1];
            var b=RiverEdge[i];
            float t=Math.Clamp((row-a.Y)/(b.Y-a.Y),0,1);
            center=shelf*Side(a.X+(b.X-a.X)*t);
            break;
        }
        // The south course turns north again beside the narrow side
        // wall. Leave the actual stair and its bowl to the stair fit.
        float westToe=651-14*Math.Clamp((1632-x)/32,0,1);
        float turn=Math.Clamp((x-1995)/9,0,1);
        float south=new CliffPlane(westToe+(572-westToe)*turn,0,shelf).Height(row);
        // The masonry opens out at the last board. Feather the two
        // rock cheeks into the lower grade without filling the opening.
        int landing=TownTerraces.EastStairBottom;
        float outside=Math.Max(TownTerraces.EastStairLeft-x,x-TownTerraces.EastStairRight);
        if(row>landing-12 && outside<7)
        {
            float end=Math.Clamp((row-landing+12)/12,0,1);
            south*=1-end*(1-Math.Clamp((outside-3)/4,0,1));
        }
        return Math.Min(south,Math.Max(center,Math.Max(north,hook)));
    }

    internal static float EastRise(float x,float row)
    {
        if(x<=EastRidgeLeft || x>=EastRidgeRight)return 0;
        float upperAxis=x<1680?136+(x-1664)*.25f:
            x<1696?140+(x-1680)*.5f:148+Math.Min(x-1696,16)*.5f;
        float upper=new CliffPlane(upperAxis,0,TownTerraces.Terrace).Height(row);
        float high=GroundRamp.Grade(x-EastShoulder,CliffTaper.Span,TownTerraces.Terrace,8);
        float toe=267+Math.Clamp((x-EastShoulder)/CliffTaper.Span,0,1)*3;
        float main=new CliffPlane(toe,0,high).Height(row);
        float join=Math.Clamp((x-EastTurn)/EastSideWidth,0,1);
        float west=Math.Clamp((x-EastRidgeLeft)/6,0,1);
        return (upper+(main-upper)*join)*west;
    }

    internal static float EastHeight(float x,float row)=>EastBase(x,row)+EastRise(x,row);

    internal static bool NorthSite(Func<int,int,int> rock)=>
        (rock(40,2),rock(42,2),rock(45,1),rock(45,2),rock(56,2),rock(57,2),rock(42,8),rock(57,8))==
        (541,543,448,542,543,442,396,542);

    // Validate the turns at either end as well as the stepped central
    // run. Its foot crosses several atlas rows on the way to the river.
    internal static bool RidgeSite(Func<int,int,int> rock)=>
        (rock(4,14),rock(5,14),rock(11,8),rock(18,7),rock(28,9),rock(58,8),rock(62,6),rock(66,4))==
        (369,442,370,542,540,544,442,544);

    internal static bool SouthSite(Func<int,int,int> rock)=>
        (rock(55,48),rock(57,48),rock(57,49),rock(57,50),rock(58,50),rock(59,48))==
        (296,492,448,542,543,299);

    internal static bool MazeSite(Func<int,int,int> rock,Func<int,int,int> canopy)=>
        (rock(28,9),rock(30,9),rock(31,8),rock(31,9),rock(32,9),canopy(30,6),canopy(31,6))==
        (540,543,448,542,442,468,467);

    internal static bool SouthShort(int x,int y)=>y==South.Foot && x is 57 or 58;
    internal static bool MazeColumn(int x,int y)=>y==Maze.Foot && x>=28 && x<33;

    internal static float Axis(Band band,int foot,float x)
    {
        float u=x-MathF.Floor(x/16)*16;
        if(band==South)
        {
            // The short art lies in a notch in the longer retaining
            // wall. Join to the measured wall on either side.
            float join=Math.Clamp(Math.Min(x-band.Left,band.Right-x)/16,0,1);
            join=join*join*(3-2*join);
            var (lip,toe)=TownTerraces.Course(x);
            return (lip+TownTerraces.Terrace+toe)*.5f*(1-join)+817*join;
        }
        return CliffArt.Edge(foot,(band.Foot+1)*16,u)+band.Base;
    }
}

internal sealed partial class Terrain
{
    // A complete course replaces the individual stamp at this pixel.
    // Its old turf height would otherwise resurface on top of the new
    // bevel and cast a second shadow from the old shelf.
    void SetTownCell(int x,int y,BankCell cell,bool wall)
    {
        rockCaps.Remove(y*w+x);
        SetHilltopCell(x,y,cell,wall);
    }

    void FitTownCliffCourses(Frame frame)
    {
        if(frame.Profiles?.TownCliffs is not { Count:>0 } courses)return;
        var area=frame.Area;
        foreach(var (band,relief,feet) in courses)
        {
            int left=Math.Max(band.Left,area.X),right=Math.Min(band.Right,area.X+w);
            int top=Math.Max(band.Top,area.Y),bottom=Math.Min(band.Bottom,area.Y+h);
            if(left>=right || top>=bottom)continue;
            if(band==TownCliffCourses.Ridge)
            {
                FitTownRidge(frame,relief,feet,left,right,top,bottom);
                continue;
            }
            if(band==TownRailShelf.Band)
            {
                FitTownRailShelf(frame,relief,left,right,top,bottom);
                continue;
            }
            if(band==TownCliffCourses.EastBank)
            {
                FitTownEastBank(area,band,relief,left,right,top,bottom);
                continue;
            }
            float Axis(float at)
            {
                int frame=Math.Clamp((int)(at-band.Left)/16,0,feet.Length-1);
                return TownCliffCourses.Axis(band,feet[frame],at);
            }
            int lift=band==TownCliffCourses.NorthUpper && frame.Profiles.TownRidge!=null?TownTerraces.Terrace:0;
            int low=band.Base+lift,high=low+TownTerraces.Terrace;
            var planes=new CliffPlane[right-left+1];
            for(int col=left;col<=right;col++)
                planes[col-left]=new(lift+(Axis(col-1.5f)+2*Axis(col-.5f)+2*Axis(col+.5f)+Axis(col+1.5f))/6,low,high);
            for(int row=top;row<bottom;row++)
            for(int col=left;col<right;col++)
            {
                int x=col-area.X,y=row-area.Y,i=y*w+x;
                if(!HilltopDry(Tile(x,y)) || Bank(i) || IsRamp(i) || CoastAt(x,y)!=null)continue;
                float Height(int u,int v)
                {
                    float z=planes[col-left+u].Height(row+v);
                    int localX=col+u-band.Left,localY=row+v-band.Top;
                    if(localX==0 || localX==band.Right-band.Left)return z;
                    float rim=Math.Clamp(Math.Min(z-low,high-z)/6,0,1);
                    return Math.Clamp(z+relief.Depth(localX,localY)*rim,low,high);
                }
                var west=planes[col-left];
                var east=planes[col-left+1];
                SetTownCell(x,y,new(Height(0,0),Height(1,0),Height(1,1),Height(0,1)),
                    west.Height(row)>west.Height(row+1) || east.Height(row)>east.Height(row+1));
            }
        }
    }

    // The Town plaza is already one step above the river. Anchor the
    // entire northern run there, including the pieces with painted-over
    // feet. Every vertex samples the same two sections in every crop.
    void FitTownRidge(Frame frame,CliffReliefField relief,int[] feet,int left,int right,int top,int bottom)
    {
        var area=frame.Area;
        var band=TownCliffCourses.Ridge;
        var profiles=frame.Profiles!.TownRidge!;
        int low=band.Base,high=low+TownTerraces.Terrace;
        var sections=new CliffSection?[right-left+2];
        var planes=new CliffPlane[sections.Length];
        for(int col=left-1;col<=right;col++)
        {
            int u=Math.Clamp(col-band.Left,0,band.Right-band.Left-1);
            int i=col-left+1,foot=(feet[u/16]+1)*16;
            var profile=profiles[u/16];
            float axis=CliffArt.Edge(profile?.Art.Foot??0,foot,u%16+.5f);
            planes[i]=new(axis+low,low,high);
            if(profile?.Columns[u%16] is not { } slice)continue;
            sections[i]=new(foot-64+slice.Lip,foot-64+slice.Toe,high,low,axis,foot,profile,u%16,foot-64);
        }

        float Corner(int col,int row)
        {
            int i=col-left;
            float Sample(int j)
            {
                if(sections[j] is { } model)return model.Z(row);
                float z=planes[j].Height(row);
                if(z<=low || z>=high)return z;
                float rim=Math.Min(1,Math.Min(z-low,high-z)/6);
                return z+relief.Depth(col-band.Left,row)*rim;
            }
            float z=(Sample(i)+Sample(i+1))*.5f;
            return col<80 && frame.Profiles.TownWestReturn?Math.Max(z,TownTerraces.WestHeight(col,row)):z;
        }
        for(int col=left;col<right;col++)
        {
            float a=Corner(col,top),b=Corner(col+1,top);
            for(int row=top;row<bottom;row++)
            {
                int x=col-area.X,y=row-area.Y,i=y*w+x;
                var cell=new BankCell(a,b,Corner(col+1,row+1),Corner(col,row+1));
                a=cell.D;b=cell.C;
                if(!HilltopDry(Tile(x,y)) || Bank(i) || IsRamp(i) || CoastAt(x,y)!=null)continue;
                returnDetail.Remove(i);
                SetTownCell(x,y,cell,cell.Top-cell.Bottom>.15f ||
                    Math.Max(Math.Abs(cell.A-cell.B),Math.Abs(cell.D-cell.C))>1.5f);
            }
        }
    }

    void FitTownEastBank(MapWindow area,TownCliffCourses.Band band,CliffReliefField relief,
        int left,int right,int top,int bottom)
    {
        for(int row=top;row<bottom;row++)
        for(int col=left;col<right;col++)
        {
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            if(!HilltopDry(Tile(x,y)) || Bank(i) || IsRamp(i) || CoastAt(x,y)!=null)continue;
            float Height(int u,int v)=>TownCliffCourses.EastHeight(col+u,row+v);
            var stone=new BankCell(Height(0,0),Height(1,0),Height(1,1),Height(0,1));
            bool wall=stone.Top-stone.Bottom>.25f || MathF.Max(MathF.Abs(stone.A-stone.B),
                MathF.Abs(stone.D-stone.C))>1.5f;
            float Shape(float z,int u,int v)
            {
                int at=col+u;
                int inkX=at-band.Left,inkY=row+v-band.Top;
                if(!relief.Stone(inkX,inkY))return z;
                float low=z>TownTerraces.Terrace?TownTerraces.Terrace:0;
                float high=low==0?TownTerraces.Terrace:low+TownCliffCourses.EastRise(at,0);
                float rim=Math.Clamp(Math.Min(z-low,high-z)/6,0,1);
                return Math.Clamp(z+relief.Depth(inkX,inkY)*rim*.48f,low,high);
            }
            SetTownCell(x,y,new(Shape(stone.A,0,0),Shape(stone.B,1,0),
                Shape(stone.C,1,1),Shape(stone.D,0,1)),wall);
        }
    }
}
