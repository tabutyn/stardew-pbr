namespace StardewPBR;

// A walkable grass rim can be a rise into the shelf behind it. The
// same painted border on an impassable tile still reads as a rock edge.
internal sealed class RimApproaches
{
    internal readonly HashSet<int> Landings=new();
    internal readonly Dictionary<int,Terrain.BankCell> Grades=new();
}

internal sealed partial class MapGeometry
{
    internal RimApproaches? Approaches(TileInfo[] tiles,IEnumerable<Sprite> surfaces)
    {
        if(drops.Count==0 || w%16!=0)return null;
        const int reach=56;
        // Follow connected turf strips around the face. The rounded
        // end sits above a complete side lip and turns into another
        // grass cap farther south. A gap breaks the chain.
        var caps=new HashSet<(int Column,int Row)>();
        bool Turf(int x,int y)=>trim.GetValueOrDefault((x,y)) is >=412 and <=415 or 439;
        foreach(var drop in drops)
        {
            foreach(var s in shelves)
            {
                if(s.Left!=drop.Left || s.Right!=drop.Right || s.End!=drop.Top)continue;
                int left=s.Left/16,right=s.Right/16,row=s.Start/16;
                while(left>=0)
                {
                    for(int x=left;x<right;x++)
                        if(Turf(x,row))caps.Add((x,row));
                    int lower=row+1;
                    while(lips.Contains((left,lower)) && !Turf(left,lower))lower++;
                    if(lower==row+1 || !Turf(left,lower) || !Turf(left-1,lower))break;
                    right=left+1;
                    while(Turf(left-1,lower))left--;
                    row=lower;
                }
            }
        }
        if(caps.Count==0)return null;
        int columns=w/16,stride=w+1;
        var shelf=new byte[w*h];
        foreach(var s in surfaces)
        {
            if(s.Kind!=Kind.Ledge)continue;
            byte level=(byte)(s.Level+Lift);
            for(int y=Math.Max(0,s.Y);y<Math.Min(h,s.Y+s.Height);y++)
            for(int x=Math.Max(0,s.X);x<Math.Min(w,s.X+s.Width);x++)
            {
                int i=y*w+x;
                shelf[i]=Math.Max(shelf[i],level);
            }
        }
        var ground=new byte[tiles.Length];
        for(int i=0;i<tiles.Length;i++)
            if(tiles[i] is {Water:false,Deck:false,CliffFoot:0,Stair:0,SurfaceZ:null,
                Material:null or Kind.Ground or Kind.Paving} t)
                ground[i]=t.Walkable?(byte)2:(byte)1;
        var rock=new bool[tiles.Length];
        foreach(var (x,y) in cliffs.Keys)
            if((uint)x<columns && (uint)y<tiles.Length/columns)rock[y*columns+x]=true;
        foreach(var drop in drops)
            for(int y=Math.Max(0,drop.Top);y<Math.Min(h,drop.Foot);y++)
                for(int x=Math.Max(0,drop.Left);x<Math.Min(w,drop.Right);x++)
                    shelf[y*w+x]=byte.MaxValue;
        int Tile(int x,int y)=>(y/16)*columns+x/16;
        byte Ground(int x,int y)=>(uint)x<w && (uint)y<h?ground[Tile(x,y)]:(byte)0;
        bool Low(int x,int y)=>Ground(x,y)!=0 && shelf[y*w+x]==0 && !rock[Tile(x,y)];
        bool WalkLow(int x,int y)=>Ground(x,y)==2 && Low(x,y);

        int startX=caps.Min(c=>c.Column)*16,startY=caps.Min(c=>c.Row)*16;
        bool InApproach(int x,int y)=>x>=startX && y>=startY;
        var result=new RimApproaches();
        var high=new Queue<int>();
        void Visit(int x,int y)
        {
            if(InApproach(x,y) && Ground(x,y)!=0 && shelf[y*w+x]==Lift && result.Landings.Add(y*w+x))high.Enqueue(y*w+x);
        }

        // Collision confirms an open approach at each connected lip.
        // Its paint can continue behind a blocking tree or fence.
        foreach(var (col,row) in caps)
        {
            for(int y=row*16;y<Math.Min(h,(row+1)*16);y++)
            for(int x=col*16;x<Math.Min(w,(col+1)*16);x++)
            {
                if(Ground(x,y)!=2 || !(WalkLow(x-1,y)||WalkLow(x+1,y)||WalkLow(x,y-1)||WalkLow(x,y+1)))continue;
                Visit(x,y);
            }
        }
        if(high.Count==0)return null;

        var distance=new Dictionary<int,float>();
        var rims=new Dictionary<int,List<int>>();
        var pending=new PriorityQueue<int,float>();
        void Seed(int x,int y)
        {
            int i=y*stride+x;
            if(!distance.TryAdd(i,0))return;
            if(!rims.TryGetValue(y,out var row))rims[y]=row=new();
            row.Add(x);
            pending.Enqueue(i,0);
        }
        while(high.TryDequeue(out int i))
        {
            int x=i%w,y=i/w;
            Visit(x-1,y);Visit(x+1,y);Visit(x,y-1);Visit(x,y+1);
            if(WalkLow(x-1,y)){Seed(x,y);Seed(x,y+1);}
            if(WalkLow(x+1,y)){Seed(x+1,y);Seed(x+1,y+1);}
            if(Low(x,y-1)){Seed(x,y);Seed(x+1,y);}
            if(Low(x,y+1)){Seed(x,y+1);Seed(x+1,y+1);}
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
            heights.Add(i,Lift*t*t*(3-2*t));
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
                float Adjacent(int j,bool valid)=>valid?heights.GetValueOrDefault(j):z;
                smoothed.Add(i,(4*z+Adjacent(i-1,x>0)+Adjacent(i+1,x<w)+
                    Adjacent(i-stride,i>=stride)+Adjacent(i+stride,i<(long)h*stride))*.125f);
            }
            heights=smoothed;
        }
        float Z(int j)=>heights.GetValueOrDefault(j);
        foreach(int vertex in distance.Keys)
        {
            int px=vertex%stride,py=vertex/stride;
            for(int y=py-1;y<=py;y++)
            for(int x=px-1;x<=px;x++)
            {
                int i=y*w+x;
                if(result.Grades.ContainsKey(i)||!Low(x,y))continue;
                int j=y*stride+x;
                result.Grades.Add(i,new(Z(j),Z(j+1),Z(j+stride+1),Z(j+stride)));
            }
        }
        return result;
    }
}
