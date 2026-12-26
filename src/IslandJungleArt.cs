namespace StardewPBR;

internal enum JunglePaint : byte { None,Matte,Crown }

internal static class IslandJungleArt
{
    // Island North builds the foreground with a repeating leaf border
    // around an opaque fill. Find that connected border on AlwaysFront
    // so the same atlas tiles elsewhere retain their ordinary treatment.
    internal static Dictionary<(int X,int Y),int>? Foreground(Func<int,int,int> tile)
    {
        bool southern=(tile(28,57),tile(29,57),tile(30,57),tile(31,57))==(19,20,21,22) &&
            (tile(30,58),tile(31,58),tile(32,60))==(53,54,17);
        bool tent=(tile(54,32),tile(54,33),tile(54,34),tile(55,33),tile(54,38),tile(52,33))==
            (19,51,83,52,17,49);
        bool shore=(tile(69,8),tile(68,9),tile(67,10),tile(67,12),tile(67,14))==(49,49,49,113,177);
        bool east= (tile(69,27),tile(68,29),tile(69,57),tile(69,75))==(17,17,115,179);
        if(!southern && !tent && !shore && !east)return null;

        var result=new Dictionary<(int X,int Y),int>();
        void AddBorder(int x,int y,bool east)
        {
            var queue=new Queue<(int X,int Y)>();
            void Visit(int x,int y)
            {
                if(east && (x<45 || y<27 || y>42))return;
                int part=tile(x,y);
                if(!(Part(part) || east && TentPart(part)) || !result.TryAdd((x,y),part))return;
                queue.Enqueue((x,y));
            }
            Visit(x,y);
            while(queue.TryDequeue(out var next))
            {
                var (u,v)=next;
                Visit(u-1,v);
                Visit(u+1,v);
                Visit(u,v-1);
                Visit(u,v+1);
            }
        }
        if(southern)AddBorder(28,57,false);
        if(tent)AddBorder(54,32,true);
        if(shore || east)
            for(int y=shore?8:24;y<(east?80:24);y++)
            for(int x=64;x<70;x++)
            {
                int part=tile(x,y);
                if(ShorePart(part) || east && (Part(part) || TentPart(part)))
                    result.TryAdd((x,y),part);
            }
        return result;
    }

    static bool ShorePart(int tile)=>tile is 49 or 50 or 81 or 82 or 83 or 109 or 110 or >=113 and <=115 or
        >=145 and <=147 or >=177 and <=179 or >=194 and <=196 or >=226 and <=228 or
        >=258 and <=260 or >=290 and <=292;

    static bool TentPart(int tile)=>tile is 59 or 60 or 77 or 78 or 80 or 109 or >=113 and <=116 or
        >=141 and <=142 or >=145 and <=148 or 177 or 178 or 209 or 210;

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
