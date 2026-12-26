namespace StardewPBR;

// The game authors collision and stair artwork, not a numerical height
// field. Connected walkable tiles share a datum. A verified flight joins
// two regions one terrace apart. Never propagate through water or overrides.
internal static class WalkLevels
{
    internal const int Rise=60;

    public static short[]? Solve(TileInfo[] tiles,int width)
    {
        if(!tiles.Any(t=>t.Walkable && t.Stair==736))return null;
        int n=tiles.Length;
        var regions=new int[n];
        var links=new List<(int Upper,int Lower)>();
        bool Dry(int i)=>tiles[i] is {Walkable:true,Water:false,Deck:false,SurfaceZ:null,
            Material:null or Kind.Ground or Kind.Paving,CliffFoot:0};
        for(int i=0;i<n;i++)regions[i]=Dry(i)?0:-1;
        // Check the full five-tile pattern, including its rock end caps.
        // Plain wood paths with the same middle tile stay connected.
        for(int i=width;i+5*width<n;i++)
        {
            if(tiles[i].Stair!=736 || i%width==0)continue;
            int last=i+1;
            while(last/width==i/width && tiles[last].Stair==769)last++;
            if(last/width!=i/width || last%width==width-1 || tiles[last].Stair!=737)continue;
            bool Foot(int side,int id)=>tiles[side+5*width].CliffFoot==id ||
                side+6*width<n && tiles[side+6*width].CliffFoot==id;
            if(!Foot(i-1,544) || !Foot(last+1,541))continue;
            bool valid=true;
            for(int x=i;x<=last;x++)
            {
                if(tiles[x+4*width].Stair!=(x==i?752:x==last?753:768))valid=false;
                for(int j=0;j<5;j++)
                    if(!Dry(x+j*width) || (j is >0 and <4 && tiles[x+j*width].Stair is not (338 or 339)))valid=false;
            }
            if(!valid)continue;
            for(int x=i;x<=last;x++)
            {
                for(int j=0;j<5;j++)regions[x+j*width]=-1;
                links.Add((x-width,x+5*width));
            }
        }
        if(links.Count==0)return null;
        // Back-facing stairs on the opposite side of a plateau are a
        // second entrance, not a level path around the forward flight.
        for(int i=width;i+3*width<n;i++)
        {
            if(tiles[i].Stair!=322 || tiles[i+width].Stair!=347 || tiles[i+2*width].Stair!=397 ||
                !Dry(i) || !Dry(i+width) || !Dry(i+2*width))continue;
            regions[i]=regions[i+width]=regions[i+2*width]=-1;
            links.Add((i+3*width,i-width));
        }

        int count=0;
        var queue=new Queue<int>();
        for(int i=0;i<n;i++)
        {
            if(regions[i]!=0)continue;
            count++;
            void Visit(int j)
            {
                if((uint)j<n && regions[j]==0){regions[j]=count;queue.Enqueue(j);}
            }
            Visit(i);
            while(queue.TryDequeue(out int j))
            {
                if(j%width>0)Visit(j-1);
                if(j%width+1<width)Visit(j+1);
                Visit(j-width);Visit(j+width);
            }
        }
        var graph=new List<(int To,int Delta)>[count+1];
        foreach(var (upper,lower) in links)
        {
            int a=regions[upper],b=regions[lower];
            if(a<1 || b<1 || a==b)continue;
            (graph[b]??=new()).Add((a,Rise));
            (graph[a]??=new()).Add((b,-Rise));
        }
        var levels=new Dictionary<int,int>();
        var visited=new bool[count+1];
        for(int i=1;i<=count;i++)
        {
            if(visited[i] || graph[i]==null)continue;
            var group=new Dictionary<int,int>{{i,0}};
            bool valid=true;
            queue.Enqueue(i);
            while(queue.TryDequeue(out int j))
            {
                visited[j]=true;
                foreach(var (to,delta) in graph[j])
                {
                    int z=group[j]+delta;
                    if(group.TryAdd(to,z))queue.Enqueue(to);
                    else if(group[to]!=z)valid=false;
                }
            }
            int bottom=group.Values.Min();
            if(!valid || group.Values.Max()-bottom>240)continue;
            foreach(var (id,z) in group)levels[id]=z-bottom;
        }
        var result=new short[n];
        for(int i=0;i<n;i++)result[i]=(short)levels.GetValueOrDefault(regions[i],-1);
        return result;
    }
}
