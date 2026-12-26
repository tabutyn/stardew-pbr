namespace StardewPBR;

internal enum JunglePaint : byte { None,Matte,Crown }

internal static class IslandJungleArt
{
    // Island North builds the foreground with a repeating leaf border
    // around an opaque fill. Find that connected border on AlwaysFront
    // so the same atlas tiles elsewhere retain their ordinary treatment.
    internal static Dictionary<(int X,int Y),int>? Foreground(Func<int,int,int> tile)
    {
        if((tile(28,57),tile(29,57),tile(30,57),tile(31,57))!=(19,20,21,22) ||
            (tile(30,58),tile(31,58),tile(32,60))!=(53,54,17))return null;
        var result=new Dictionary<(int X,int Y),int>();
        var queue=new Queue<(int X,int Y)>();
        void Visit(int x,int y)
        {
            int part=tile(x,y);
            if(!Part(part) || !result.TryAdd((x,y),part))return;
            queue.Enqueue((x,y));
        }
        Visit(28,57);
        while(queue.TryDequeue(out var next))
        {
            var (x,y)=next;
            Visit(x-1,y);
            Visit(x+1,y);
            Visit(x,y-1);
            Visit(x,y+1);
        }
        return result;
    }

    static bool Part(int tile)=>tile is 17 or >=19 and <=26 or >=49 and <=58 or >=81 and <=86 or
        110 or 111 or 112 or 143 or 144 or >=179 and <=184 or >=211 and <=216 or >=243 and <=246;

    internal static bool Matte(byte red,byte green,byte blue)=>red==30 && green==30 && blue==30;

    internal static MapTree Crown(int tile,int x,int y)
    {
        int column=tile%32,row=tile/32;
        if(row<=2 && column is >=19 and <=22)
            return new(x-column+19,y-row,4,3,19,0);
        // Torn edge tiles have no complete four-tile placement. Fit each
        // adjacent group to one root instead of using one sheet per tile.
        return new(x-x%3,y-y%3,3,3,17,0);
    }
}
