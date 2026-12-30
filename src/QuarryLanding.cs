namespace StardewPBR;

internal static class QuarryLanding
{
    internal const int WestRim=82;
    const int West=88, East=106, EntranceRow=26;

    internal static float Approach(int x,int y)=>
        GorgeBridge.Approach(x,y,WestRim*16,(West+1)*16,(EntranceRow+2)*16);

    internal static bool NativeRim(Func<int,int,int> wall)=>
        (wall(100,23),wall(101,23),wall(102,23),wall(103,23),wall(104,23))==(541,542,543,365,366) &&
        (wall(106,17),wall(106,18),wall(106,19))==(491,516,541) &&
        (wall(102,17),wall(104,17))==(1708,1710);

    internal static bool NativeSide(Func<int,int,int> rock,Func<int,int,int> front,Func<int,int,int> floor)=>
        (rock(103,0),rock(103,1),rock(103,4),rock(102,5),rock(102,6))==(416,391,416,437,391) &&
        (front(101,7),front(101,8),rock(101,9),rock(100,10),rock(100,19))==(391,416,441,439,441) &&
        Enumerable.Range(11,8).All(y=>rock(100,y)==(y%2==0?416:391)) &&
        (floor(100,7),floor(101,7),floor(102,7),floor(99,11))==(1672,1672,175,1573);

    internal static bool SupportsScenery(int x,int y,int back,int building)=>
        x is >=109 and <=130 && y is >=10 and <=37 && (back is 176 or 226 or 537 or >=560 and <=622) &&
        !SpriteProfiles.RockTile(building);

    internal static bool NativeWest(Func<int,int,int> wall)=>
        (wall(89,22),wall(90,21))==(369,544) &&
        (wall(82,34),wall(82,35),wall(82,36),wall(83,36))==(491,516,541,542);

    // The broken decks have independent support. Keep their board rows
    // out of both searches so the gorge stays open below the planks.
    internal static HashSet<(int X,int Y)> Measure(Func<int,int,bool> passable,
        Func<int,int,bool>? beneathScenery=null)=>
        FollowLanding(East,(x,y)=>x>=98 && (x>105 || y is not (26 or 27)),passable,beneathScenery);

    internal static HashSet<(int X,int Y)> MeasureWest(Func<int,int,bool> passable)=>
        FollowLanding(West,(x,y)=>x<=93 && (x<89 || y is not (26 or 27)),passable);

    static HashSet<(int X,int Y)> FollowLanding(int start,Func<int,int,bool> shore,
        Func<int,int,bool> passable,Func<int,int,bool>? beneathScenery=null)
    {
        var cells=new HashSet<(int,int)>();
        if(!passable(start,EntranceRow))return cells;
        var queue=new Queue<(int X,int Y)>();
        cells.Add((start,EntranceRow));
        queue.Enqueue((start,EntranceRow));
        Follow(passable);
        if(beneathScenery!=null)
        {
            // Continue the same sand beneath blocked props. Do not use
            // this pass to cross another chasm into more walkable ground.
            foreach(var cell in cells)queue.Enqueue(cell);
            Follow(beneathScenery);
        }
        return cells;

        void Follow(Func<int,int,bool> includes)
        {
            while(queue.TryDequeue(out var point))
            {
                Visit(point.X-1,point.Y);
                Visit(point.X+1,point.Y);
                Visit(point.X,point.Y-1);
                Visit(point.X,point.Y+1);
            }

            void Visit(int x,int y)
            {
                if(!shore(x,y) || !includes(x,y) || !cells.Add((x,y)))return;
                queue.Enqueue((x,y));
            }
        }
    }
}
