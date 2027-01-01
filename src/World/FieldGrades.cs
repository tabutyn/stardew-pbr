namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    // A path around a bend establishes connectivity, not constant elevation.
    // Two measured rises onto the same field can both be correct. Keep the
    // low field as datum and let the upper one grade between its landings.
    HashSet<int>? GradeCompoundFields(int[] region,int[] levels,
        Dictionary<(int High,int Low,int Courses),List<Evidence>> edges)
    {
        HashSet<int>? graded=null;
        foreach(var link in rejected)
        {
            int hi=link.Upper,lo=link.Lower;
            if(link.Actual<=link.Requested || graded?.Contains(hi)==true ||
                !edges.TryGetValue((hi,lo,link.Actual),out var longWall) || !longWall.Any(p=>p.End>0) ||
                !edges[(hi,lo,link.Requested)].Any(p=>p.End>0 && RigidCourse(p.X,p.Y,p.End)))continue;
            var pins=new Dictionary<int,int>();
            foreach(var ((high,low,courses),contacts) in edges)
            {
                if(high!=hi)continue;
                foreach(var c in contacts)
                {
                    if(c.Kind=="cross-arm")continue;
                    var p=Ports(c).High;
                    int x=p.X+p.Dx,y=p.Y+p.Dy;
                    if((uint)x>=Width || (uint)y>=Height)continue;
                    int i=y*Width+x;
                    if(region[i]!=hi)continue;
                    pins[i]=levels[low]+courses;
                }
            }
            if(pins.Count==0)continue;
            BlendLandings(hi,region,pins);
            (graded??=new()).Add(hi);
        }
        return graded;
    }

    void BlendLandings(int field,int[] region,Dictionary<int,int> pins)
    {
        int stride=Width+1;
        int[] offsets={-1,1,-Width,Width};
        var members=new HashSet<int>();
        var queue=new Queue<int>();
        foreach(var (i,level) in pins)
        {
            queue.Enqueue(i);
            grid[i]=new(null,level);
            members.Add(i);
        }
        while(queue.TryDequeue(out int i))
        foreach(int step in offsets)
        {
            int j=i+step;
            if((uint)j>=grid.Length || Math.Abs(i%Width-j%Width)>1 ||
                region[j]!=field || !members.Add(j))continue;
            grid[j]=grid[i];
            queue.Enqueue(j);
        }

        // Share each lattice vertex across the incident soil tiles.
        // Only edges through actual ground conduct height changes.
        var nodes=new Dictionary<int,Band>();
        Band Vertex(int i)
        {
            if(!nodes.TryGetValue(i,out var b))nodes.Add(i,b=new());
            return b;
        }
        int Corner(int i)=>i+i/Width;
        foreach(int i in members)
        {
            int k=Corner(i);
            Band a=Vertex(k),b=Vertex(k+1),c=Vertex(k+stride+1),d=Vertex(k+stride);
            Join(a,b);Join(b,c);Join(c,d);Join(d,a);
            void Join(Band l,Band r)
            {
                l.Adjacent.Add(r);r.Adjacent.Add(l);
                if(pins.ContainsKey(i))l.Fixed=grid[i].Z;
            }
        }
        Relax(nodes.Values);
        foreach(int i in members)
        {
            int k=Corner(i);
            float a=nodes[k].Z,b=nodes[k+1].Z,c=nodes[k+stride+1].Z,d=nodes[k+stride].Z;
            if(a==b && b==c && c==d && d==grid[i].Z)continue;
            var cells=new Terrain.BankCell[256];
            float Z(int u,int v)=>((a*(16-u)+b*u)*(16-v)+(d*(16-u)+c*u)*v)/256;
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)cells[v*16+u]=new(Z(u,v),Z(u+1,v),Z(u+1,v+1),Z(u,v+1));
            approaches[i]=cells;
        }
    }
}
