namespace StardewPBR;

internal static class IslandCavern
{
    internal const int Left=26,Right=58,Top=6,Bottom=25;

    internal static bool Native(Func<int,int,int> back,Func<int,int,int> wall,Func<int,int,int> front)=>
        (front(39,19),front(42,19),front(39,20),front(42,20))==(1043,1046,1075,1078) &&
        (wall(38,20),wall(43,20),wall(38,23),wall(43,23))==(1082,1087,541,538) &&
        (back(40,20),back(40,24))==(1107,1212);

    internal static bool Covers(int x,int y)=>x>=Left && x<Right && y>=Top && y<Bottom;
    internal static bool Mouth(int x,int y)=>x is >=39 and <=42 && y is >=19 and <=23;

    internal static bool Stone(int tile)=>tile is 410 or >=412 and <=415 or >=442 and <=447 or
        >=474 and <=479 or 506 or >=509 and <=511 or 538 or >=541 and <=543 or
        570 or >=572 and <=575 or >=602 and <=607 or 631 or >=634 and <=638 or
        >=662 and <=669 or >=694 and <=701 or >=726 and <=733 or
        >=758 and <=767 or >=1043 and <=1046 or 1050 or 1055 or >=1075 and <=1078 or 1082 or 1087;

    internal static bool Attached(int tile)=>tile is >=194 and <=196 or >=226 and <=228 or
        >=258 and <=260 or >=290 and <=292 or >=332 and <=334 or >=364 and <=366 or
        >=396 and <=398 or >=428 and <=436 or >=465 and <=468 or >=497 and <=500 or
        >=513 and <=516 or >=529 and <=532 or >=546 and <=548 or >=560 and <=564 or
        600 or 601 or 632 or 633 or 670 or 671 or 702 or 703;

    internal static MapTree? Shrub(int tile,int x,int y)=>tile switch
    {
        269=>new(x,y,2,2,13,8),270=>new(x-1,y,2,2,13,8),
        301=>new(x,y-1,2,2,13,8),302=>new(x-1,y-1,2,2,13,8),_=>null
    };

    internal static bool ShrubTile(int x,int y,Func<int,int,int> front,Func<int,int,int> buildings)
    {
        if(x<Left || x>=Right || y<18 || y>=27)return false;
        var root=Shrub(front(x,y),x,y)??Shrub(buildings(x,y),x,y);
        return root is { } r && (front(r.X,r.Y),front(r.X+1,r.Y),buildings(r.X,r.Y+1),buildings(r.X+1,r.Y+1))==
            (269,270,301,302);
    }

    internal static float RockHeight(float depth,float bed)
    {
        float room=240-bed;
        float reach=Math.Min(56,room*.65f);
        float stem=Math.Clamp(depth,0,reach)*.96f;
        // Keep a near-plumb face just above its toe. Higher painted courses
        // roll back into the bluff without pulling their texture downwards.
        float extra=Math.Max(0,depth-reach);
        float cap=room-reach*.96f;
        return bed+stem+cap*extra/(extra+Math.Max(1,cap/.68f));
    }
}

internal static class IslandNortheast
{
    internal static bool Native(Func<int,int,int> back,Func<int,int,int> wall)=>
        (wall(58,13),wall(58,14),wall(59,14),wall(62,15),wall(63,16),wall(66,16))==
            (836,900,833,869,900,835) &&
        (back(58,15),back(62,17))==(68,34);

    internal static bool Opening(int x,int y)=>x>=54 && y<18;

    internal static bool SandLip(int tile)=>tile is >=833 and <=836 or 869 or 900;

    internal static MapTree? Palm(int tile,int x,int y,int originX,int originY)
    {
        int col=tile%32-17,row=tile/32-13;
        if((uint)col>=4 || (uint)row>=5)return null;
        int left=x-col,top=y-row;
        // Two copies grow out of the rock just above the sky opening.
        return (left+originX,top+originY) is (54,3) or (57,8)
            ?new(left,top,4,5,17,13):null;
    }
}

internal sealed partial class Terrain
{
    internal bool CavernCourse(int i)=>GradedCourse(i) && Tile(i%w,i/w).IslandCavern;
    internal float? CavernRoot(int x,int foot)
    {
        int y=foot-1;
        if((uint)y>=h)return null;
        // The last trunk texel touches the stone on its left. Use the
        // fitted face there, even when the crown projects over open air.
        for(int u=x;u>=x-4;u--)
            if((uint)u<w && CavernCourse(y*w+u))return Height(y*w+u);
        return null;
    }

    internal bool CavernOpening(int i)=>Tile(i%w,i/w) is {IslandCavern:true,CliffOpening:true};

    void FitIslandCavern(Frame frame)
    {
        if(frame.World.CavernPaint is not { } ink)return;
        var area=frame.Area;
        int left=Math.Max(0,IslandCavern.Left*16-area.X),right=Math.Min(w,IslandCavern.Right*16-area.X);
        int top=Math.Max(0,IslandCavern.Top*16-area.Y),bottom=Math.Min(h,IslandCavern.Bottom*16-area.Y);
        if(left>=right || top>=bottom)return;
        var toes=new int[w];
        var beds=new int[w];
        for(int x=left;x<right;x++)
        {
            int last=-1,solid=0,blank=0;
            for(int y=bottom-1;y>=top;y--)
            {
                if(ink[y*w+x])
                {
                    if(solid==0)last=y+1;
                    if(++solid>=16)break;
                    blank=0;
                }
                else if(++blank>3)solid=0;
            }
            if(solid<16)continue;
            bool portal=IslandCavern.Mouth((x+area.X)/16,20);
            int foot=portal?Math.Max(last,24*16-6-area.Y):last;
            toes[x]=foot;
            beds[x]=Math.Clamp(Level(x,Math.Min(h-1,foot+2)),0,180);
        }

        // Average neighbouring opaque toe samples on the same storey.
        // Small chips remain in the paint mask, without grooves running
        // the full height of the main cliff.
        var vertexToe=new float[w+1];
        var vertexBed=new float[w+1];
        for(int x=left;x<=right;x++)
        {
            int center=Math.Clamp(x,left,right-1);
            int anchor=toes[center]!=0?center:Math.Max(left,center-1);
            float sum=0,bedsSum=0;
            int weightSum=0;
            for(int u=Math.Max(left,x-12);u<Math.Min(right,x+12);u++)
            {
                if(toes[u]==0 || Math.Abs(toes[u]-toes[anchor])>36)continue;
                int weight=13-Math.Abs(u-x);
                sum+=toes[u]*weight;
                bedsSum+=beds[u]*weight;
                weightSum+=weight;
            }
            vertexToe[x]=weightSum==0?toes[anchor]:sum/weightSum;
            vertexBed[x]=weightSum==0?beds[anchor]:bedsSum/weightSum;
        }
        float Height(int x,int y)=>IslandCavern.RockHeight(vertexToe[x]-y,vertexBed[x]);
        for(int y=top;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            int i=y*w+x;
            if(!ink[i])
            {
                if(face[i]==0 && CavernOpening(i))face[i]=13;
                continue;
            }
            if(toes[x]==0 || Tile(x,y) is not {IslandCavern:true,Water:false,Deck:false,
                SurfaceZ:null,Material:null,Stair:0})continue;
            SetRockCourseCell(i,new BankCell(Height(x,y),Height(x+1,y),Height(x+1,y+1),Height(x,y+1)));
        }
    }
}
