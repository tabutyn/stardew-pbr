namespace StardewPBR;

// Interpolate a slope from a known crest through its connected lower ground.
internal static class GroundGrades
{
    internal static void Fit(int w,int h,int reach,int baseHeight,int rise,HashSet<int> seeds,
        Func<int,int,bool> Low,Dictionary<int,Terrain.BankCell> result)
    {
        int stride=w+1;
        var distance=new Dictionary<int,float>();
        var rims=new Dictionary<int,List<int>>();
        var pending=new PriorityQueue<int,float>();
        foreach(int i in seeds)
        {
            distance.Add(i,0);
            int y=i/stride;
            if(!rims.TryGetValue(y,out var row))rims[y]=row=new();
            row.Add(i%stride);
            pending.Enqueue(i,0);
        }
        // Measure only through dry lower ground. Limit the fall per
        // projected row so the world-space surface cannot fold under
        // itself where the descent runs toward the game camera.
        bool LowerAtVertex(int x,int y)=>Low(x-1,y-1)||Low(x,y-1)||Low(x-1,y)||Low(x,y);
        while(pending.TryDequeue(out int i,out float d))
        {
            if(d!=distance[i])continue;
            int x=i%stride,y=i/stride;
            for(int v=-1;v<=1;v++)
            for(int u=-1;u<=1;u++)
            {
                if(u==0 && v==0)continue;
                int px=x+u,py=y+v,j=py*stride+px;
                float next=d+(u==0 || v==0?1:1.41421356f);
                if(next>=reach || distance.TryGetValue(j,out float previous) && previous<=next ||
                    !LowerAtVertex(px,py))continue;
                distance[j]=next;
                pending.Enqueue(j,next);
            }
        }

        // The walkable flood protects the topology. Measure the grade
        // against the actual rim runs to remove the fan of angular bands
        // from using grid steps as a distance to an oblique bank.
        var spans=new Dictionary<int,List<(int Left,int Right)>>();
        foreach(var (y,row) in rims)
        {
            row.Sort();
            var ranges=spans[y]=new();
            for(int i=0;i<row.Count;)
            {
                int left=row[i],right=row[i++];
                while(i<row.Count && row[i]==right+1)right=row[i++];
                ranges.Add((left,right));
            }
        }
        var nearby=Enumerable.Range(0,h+1).Select(y=>spans.Where(pair=>Math.Abs(pair.Key-y)<reach)
            .Select(pair=>(Offset:(pair.Key-y)*(pair.Key-y),Ranges:pair.Value))
            .OrderBy(pair=>pair.Offset).ToArray()).ToArray();
        var heights=new Dictionary<int,float>(distance.Count);
        foreach(var (i,d) in distance)
        {
            float nearest=d*d;
            int x=i%stride;
            foreach(var (offset,ranges) in nearby[i/stride])
            {
                if(offset>=nearest)break;
                foreach(var (left,right) in ranges)
                {
                    int dx=Math.Max(0,Math.Max(left-x,x-right));
                    nearest=Math.Min(nearest,offset+dx*dx);
                }
            }
            // A blocked detour must still fade out with distance along
            // the ground. Keep the exact crest even after smoothing.
            float t=1-MathF.Max(MathF.Sqrt(nearest),d*.93f)/reach;
            heights.Add(i,rise*t*t*(3-2*t));
        }
        // Round the transition where two silhouettes meet. Keep every
        // measured contact on the old shelf exactly at its crest.
        for(int pass=0;pass<2;pass++)
        {
            var smoothed=new Dictionary<int,float>(heights.Count);
            foreach(var (i,z) in heights)
            {
                if(distance[i]==0){smoothed.Add(i,z);continue;}
                int x=i%stride;
                float Adjacent(int j,bool valid)
                {
                    if(!valid)return z;
                    if(heights.TryGetValue(j,out float value))return value;
                    // Apply a flat extension at a blocked boundary.
                    // Zero outside the reach only on connected ground.
                    return LowerAtVertex(j%stride,j/stride)?0:z;
                }
                smoothed.Add(i,(4*z+Adjacent(i-1,x>0)+Adjacent(i+1,x<w)+
                    Adjacent(i-stride,i>=stride)+Adjacent(i+stride,i<(long)h*stride))*.125f);
            }
            heights=smoothed;
        }
        float Z(int j)=>baseHeight+heights.GetValueOrDefault(j);
        foreach(int vertex in distance.Keys)
        {
            int px=vertex%stride,py=vertex/stride;
            for(int y=py-1;y<=py;y++)
            for(int x=px-1;x<=px;x++)
            {
                int i=y*w+x;
                if(result.ContainsKey(i)||!Low(x,y))continue;
                int j=y*stride+x;
                result.Add(i,new(Z(j),Z(j+1),Z(j+stride+1),Z(j+stride)));
            }
        }
    }
}
