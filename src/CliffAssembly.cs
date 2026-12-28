namespace StardewPBR;

// Native outdoor courses on Buildings, with a continuous grass and trail
// surface on Back. Each page crosses the entire map. There is no route
// around the end that could merge the upper and lower walkable regions.
internal sealed class CliffAssembly
{
    internal const string Category="Cliffs",Prefix="cliffs-",Hillside=Prefix+"hillside";
    internal const int Width=36;
    const int UpperRow=7;
    internal readonly string Key,Label;
    internal readonly (int X,int Y) Entrance;
    internal readonly Dictionary<(int X,int Y),int> Rock=new();
    internal readonly Dictionary<(int X,int Y),int> Steps=new();
    internal readonly Dictionary<(int X,int Y),string> Stations=new();
    internal readonly string[] Models;
    readonly int[] toe=new int[Width];
    readonly int stair,span;
    readonly Dictionary<(int X,int Y),int> stairBed=new();
    internal readonly CliffVisit[] Visits=Array.Empty<CliffVisit>();
    internal CliffVisit? Visit=>Visits.FirstOrDefault();

    internal CliffAssembly(CliffVisit[] visits,string key,string label,string[] models)
    {
        Visits=visits;
        Key=key;
        Label=label;
        Models=models;
        Entrance=(visits[0].X,visits[0].Y);
    }

    internal CliffAssembly(CliffVisit[] visits)
        : this(visits,visits[0].MapKey,visits[0].Label,visits[0].Models()) { }

    internal static IEnumerable<CliffAssembly> Native()=>CliffVisit.Stops.GroupBy(s=>s.MapKey)
        .Select(g=>new CliffAssembly(g.ToArray()));

    internal bool Tiered=>Key==Prefix+"switchback";

    internal static IEnumerable<CliffAssembly> Build()
    {
        yield return new(Hillside,"Hillside steps",15,2,11);
        yield return new(Prefix+"wide","Wide landing",19,3,12);
        yield return new(Prefix+"returns","Recessed trail",17,2,8);
        yield return new(Prefix+"switchback","Switchback terraces",22,2,16);
    }

    // One review identity per source frame, even when the same frame
    // appears in a second wall or on another side of the flight.
    internal static string Id(int id)=>"cliff:outdoorsTileSheet"+(id>=736?"2":"")+":"+id;

    CliffAssembly(string key,string label,int stair,int span,int row)
    {
        Key=key;Label=label;
        this.stair=stair;this.span=span;
        Entrance=(stair,row+2);
        int right=stair+span;
        bool returns=key==Prefix+"returns";
        int lower=returns?row+5:row;
        int west=returns?8:0,east=returns?27:Width-1;
        void Place(int x,int y,CliffArt stack)
        {
            toe[x]=y;
            for(int j=0;j<=4;j++)
                if(stack.At(j)>=0)Rock.Add((x,y-j),stack.At(j));
        }
        void Straight(int left,int last,int y)
        {
            for(int x=left;x<=last;x++)
                Place(x,y,(x-left)%2==0?
                    new(x%5==0?446:467,492,x%7==0?448:517,542):
                    new(468,x%5==2?447:493,518,543));
        }
        void Bend(int x,int y,bool rising)
        {
            if(rising)
            {
                Place(x,y,new(367,392,417,442,342));
                Place(x+1,y-1,new(368,393,418,443));
            }
            else
            {
                Place(x,y,new(464,489,514,539));
                Place(x+1,y+1,new(465,490,515,540,440));
            }
        }
        void End(int x,int y,bool left)
        {
            Place(x,y,left?new(Tiered?445:466,491,516,541,441):new(469,494,519,544,444));
        }

        // Four board rows give the flight enough room for a near-45°
        // ascent without raising a hump in the grass at the top.
        void Flight(int first,int count,int foot)
        {
            int last=first+count-1;
            End(first-1,foot,false);
            End(last+1,foot,true);
            for(int x=first-1;x<=last+1;x++)
            {
                toe[x]=foot;
                bool left=x<first;
                stairBed[(x,foot-7)]=left?200:x>last?203:201;
                stairBed[(x,foot)]=562;
                if(left || x>last)
                {
                    Rock.Add((x,foot-6),left?394:391);
                    Rock.Add((x,foot-5),left?419:416);
                    Rock.Add((x,foot-7),left?438:439);
                    Rock.Add((x+(left?-1:1),foot-7),left?439:438);
                    stairBed[(x,foot-6)]=587;
                    for(int k=2;k<=5;k++)stairBed[(x,foot-k)]=338;
                    stairBed[(x,foot-1)]=left?754:755;
                    continue;
                }
                Steps.Add((x,foot-6),x==first?736:x==last?737:769);
                for(int k=2;k<=5;k++)Steps.Add((x,foot-k),(x+k)%2==0?338:339);
                Steps.Add((x,foot-1),x==first?752:x==last?753:768);
            }
        }

        // An offset second flight gives the lower crest and upper toe
        // a shared, walkable landing. Keep both walls in a single page.
        if(Tiered)
        {
            Straight(0,9,UpperRow);
            Straight(14,Width-1,UpperRow);
            Flight(11,2,UpperRow);
        }
        if(returns)
        {
            // Inside corners turn south down the side of the path. Each
            // return and the lower wall share a column, not another rise.
            Straight(0,west-1,lower);
            End(west,lower,false);
            Place(west,row,new(294,319,344,369));
            toe[west]=lower;
            Place(west+1,row,new(295,320,345,370));
            Straight(west+2,stair-2,row);
            Straight(right+1,east-2,row);
            Place(east-1,row,new(290,315,340,365));
            End(east,lower,true);
            Place(east,row,new(291,316,341,366));
            toe[east]=lower;
            Straight(east+1,Width-1,lower);
        }
        else
        {
            int bend=stair-6;
            Straight(0,bend-1,row-1);
            Bend(bend,row-1,false);
            Straight(bend+2,stair-2,row);
            int turn=right+(span==2?2:6);
            Straight(right+1,turn-1,row);
            Bend(turn,row,true);
            Straight(turn+2,turn+4,row-1);
            Bend(turn+5,row-1,true);
            Straight(turn+7,east,row-2);
        }
        Flight(stair,span,row);
        foreach(var (p,id) in Rock)Stations.Add(p,Id(id));
        foreach(var (p,id) in Steps)Stations.Add(p,Id(id));
        Models=Stations.Values.Distinct().ToArray();
    }

    internal string? ModelAt(float x,float y)=>Stations.GetValueOrDefault(
        ((int)MathF.Floor(x/16),(int)MathF.Floor(y/16)));

    // Follow each base with a narrow dirt trail and let the path bend
    // out onto the meadow. Shared soil vertices select native blend tiles.
    internal int Back(int x,int y)
    {
        if(Steps.TryGetValue((x,y),out int tread))return tread;
        if(stairBed.TryGetValue((x,y),out int bed))return bed;
        int landing=toe[stair];
        bool Soil(int u,int v)
        {
            int edge=toe[Math.Clamp(u,0,Width-1)];
            int path=stair+Math.Clamp((v-landing-2)/3,0,3);
            return Tiered && v>=UpperRow-2 && v<=UpperRow+2 ||
                v>=edge-2 && v<=edge+2 ||
                v>=landing && u>=path-1 && u<=path+span+1;
        }
        int mask=(Soil(x,y)?1:0)|(Soil(x+1,y)?2:0)|(Soil(x+1,y+1)?4:0)|(Soil(x,y+1)?8:0);
        return mask switch {
            0=>(x*7+y*11)%13==0?401:175,1=>253,2=>250,3=>251,4=>200,6=>225,7=>252,
            8=>203,9=>228,11=>178,12=>201,13=>177,14=>202,_=>226
        };
    }
}
