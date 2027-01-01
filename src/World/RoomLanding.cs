namespace StardewPBR;

// The double stair has two landing stamps and four painted risers.
// Use the entire native stack to distinguish it from a lone tread.
// Include the top and side trim enclosing the upper floor in its datum.
internal sealed class RoomLanding
{
    internal const short Rise=17;
    readonly HashSet<(int,int)> floor=new();
    readonly Dictionary<(int,int),WalkLevels.Grade> stairs=new();
    internal bool Raised(int x,int y)=>floor.Contains((x,y));
    internal WalkLevels.Grade? Grade(int x,int y)=>stairs.TryGetValue((x,y),out var g)?g:null;

    internal static RoomLanding? Read(int width,int height,Func<int,int,int> back)
    {
        RoomLanding? plan=null;
        for(int y=1;y+3<height;y++)
        for(int x=0;x+1<width;x++)
        {
            if(back(x,y)!=1375 || back(x+1,y)!=1374 || back(x,y+1)!=1043 ||
                back(x+1,y+1)!=1043 || back(x,y+2)!=1043 || back(x+1,y+2)!=1043 ||
                back(x,y+3)!=574 || back(x+1,y+3)!=575)continue;
            plan??=new();
            for(int col=x;col<=x+1;col++)
            {
                plan.floor.Add((col,y));
                plan.stairs[(col,y+1)]=new(Rise,Height(16),WalkLevels.GradeShape.DoubleStair);
                plan.stairs[(col,y+2)]=new(Height(16),0,WalkLevels.GradeShape.DoubleStair);
            }
            // Follow the connected upper room across sheets. Only
            // absence and matte can terminate a row of floor stamps.
            int west=x,east=x+1;
            for(int row=y-1;row>=0;row--)
            {
                if(back(x,row)<=0 && back(x+1,row)<=0)
                {
                    for(int col=Math.Max(0,west-1);col<=Math.Min(width-1,east+1);col++)
                        plan.floor.Add((col,row));
                    break;
                }
                west=x;east=x+1;
                while(west>0 && back(west-1,row)>0)west--;
                while(east+1<width && back(east+1,row)>0)east++;
                for(int col=Math.Max(0,west-1);col<=Math.Min(width-1,east+1);col++)
                    plan.floor.Add((col,row));
            }
        }
        return plan;
    }

    internal static short Height(int row)=>(short)(Rise-Math.Clamp(row-5,0,4)-Math.Clamp(row-12,0,5)-
        Math.Clamp(row-21,0,4)-Math.Clamp(row-28,0,4));
}
