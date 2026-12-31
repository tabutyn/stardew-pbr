using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// The drawing is in source pixels. Compute its connected areas before
// clipping to a camera window. A shelf can turn behind several faces, or
// reach an edge of the map hundreds of pixels from the nearest wall.
internal sealed partial class CliffRegions
{
    sealed class Run
    {
        internal readonly int Left,Right;
        internal int Area;
        Run? parent;
        internal Run Root=>parent==null?this:parent=parent.Root;
        internal float? Height;
        internal bool IsWall;

        internal Run(int left,int right)
        {
            Left=left;
            Right=right;
            Area=right-left;
        }

        internal void Join(Run other)
        {
            var a=Root;
            var b=other.Root;
            if(a==b)return;
            if(a.Area<b.Area)(a,b)=(b,a);
            b.parent=a;
            a.Area+=b.Area;
        }
    }

    readonly List<Run>[] rows;
    readonly Dictionary<CliffBand,Run> walls=new();
    readonly Run field;
    internal bool Solved(CliffBand band)=>walls.ContainsKey(band);
    internal bool FaceAt(CliffBand band,int x,int y)=>At(x,y)==walls[band];

    internal CliffRegions(CliffNetwork network,int width,int height,IEnumerable<(Vector2 A,Vector2 B)>? seams=null)
    {
        // A crossing between two pixel centers blocks movement in that
        // direction. Use the same tie break on both axes at a diagonal.
        var cuts=new List<int>?[height];
        var stops=new HashSet<int>?[height];
        foreach(var s in network.Drawing.Stencils)Cut(s.A,s.B);
        foreach(var s in network.Links)Cut(s.A,s.B);
        if(seams!=null)foreach(var s in seams)Cut(s.A,s.B);

        void Cut(Vector2 a,Vector2 b)
        {
            if(a==b)return;
            a=Border(a);
            b=Border(b);
            if(a.Y>b.Y)(a,b)=(b,a);
            for(int y=Math.Max(0,(int)a.Y);y<height && y<b.Y;y++)
            {
                float u=a.X+(b.X-a.X)*(y+.5f-a.Y)/(b.Y-a.Y);
                int x=(int)Ceiling(u-.5f);
                if(x>0 && x<width)(cuts[y]??=new()).Add(x);
            }
            if(a.X>b.X)(a,b)=(b,a);
            for(int x=Math.Max(0,(int)a.X);x<width && x<b.X;x++)
            {
                float v=a.Y+(b.Y-a.Y)*(x+.5f-a.X)/(b.X-a.X);
                int y=FirstRow(v,b.Y>a.Y);
                if(y>0 && y<height)(stops[y]??=new()).Add(x);
            }
        }

        // The last selectable pixel and the outer boundary differ by
        // one. Only extend open ends, never connect two nearby strokes.
        Vector2 Border(Vector2 p)
        {
            if(!network.IsTip(p))return p;
            return new(p.X==width-1?width:p.X,p.Y==height-1?height:p.Y);
        }

        rows=new List<Run>[height];
        for(int y=0;y<height;y++)
        {
            var line=rows[y]=new();
            int left=0;
            if(cuts[y] is { } crossed)
            {
                crossed.Sort();
                foreach(int x in crossed)
                {
                    if(x>left)line.Add(new(left,x));
                    left=x;
                }
            }
            line.Add(new(left,width));
            if(y==0)continue;
            var above=rows[y-1];
            int i=0,j=0;
            while(i<line.Count && j<above.Count)
            {
                var a=line[i];
                var b=above[j];
                int x=Math.Max(a.Left,b.Left),end=Math.Min(a.Right,b.Right);
                if(stops[y] is { } blocked)
                    while(x<end && blocked.Contains(x))x++;
                if(x<end)a.Join(b);
                if(a.Right<=b.Right)i++;
                if(b.Right<=a.Right)j++;
            }
        }
        field=rows.SelectMany(row=>row).MaxBy(r=>r.Root.Area)!.Root;
    }

    // A pixel centered exactly on the line belongs to its right
    // side. For an ascending screen Y this is the row above it.
    internal static int FirstRow(float y,bool downRight)=>
        (int)(downRight?Floor(y+.5f):Ceiling(y-.5f));

    Run? At(int x,int y)
    {
        if((uint)y>=rows.Length || x<0)return null;
        foreach(var run in rows[y])if(x<run.Right)return run.Root;
        return null;
    }

    Dictionary<Run,(int Top,int Base,int Low)> Contacts(CliffNetwork network,int width,Run? road=null)
    {
        var contacts=new Dictionary<Run,(int Top,int Base,int Low)>();
        var crests=network.Drawing.CrestEdges.ToHashSet();
        foreach(var s in network.Drawing.Stencils)
        {
            if(s.Line==CliffLine.Single && !crests.Contains(s.Edge))continue;
            var a=s.A;
            var b=s.B;
            if(a.X>b.X)(a,b)=(b,a);
            for(int x=Math.Max(0,(int)a.X);x<b.X && x<width;x++)
            {
                float v=a.Y+(b.Y-a.Y)*(x+.5f-a.X)/(b.X-a.X);
                int y=FirstRow(v,b.Y>a.Y);
                var above=At(x,y-1);
                var below=At(x,y);
                if(above==null || below==null || above==below)continue;
                bool foot=s.Line==CliffLine.Toe;
                var wall=foot?above:below;
                var count=contacts.GetValueOrDefault(wall);
                if(foot)
                {
                    count.Base++;
                    if(below==road)count.Low++;
                }
                else count.Top++;
                contacts[wall]=count;
            }
        }
        return contacts;
    }

    // A paired face supplies a relative height from the region below
    // its Base to the region above its Crest. An open tip can have the
    // same region on both sides. Keep the normal taper fit in that case.
    internal void Solve(List<CliffBand> bands)
    {
        var courses=new List<(CliffBand Band,Run Low,Run High,float Drop)>();
        var feet=new Dictionary<CliffBand,Run>();
        foreach(var band in bands)
        {
            var bases=new Dictionary<Run,int>();
            var votes=new Dictionary<(Run Low,Run Face,Run High),List<float>>();
            for(int x=band.Left;x<band.Right;x++)
            {
                int top=(int)Ceiling((band.Top(x)+band.Top(x+1)-1)*.5f);
                int foot=band.BaseRow(x);
                if(foot-top<2 || band.Open(x,foot-1))continue;
                var high=At(x,top-1);
                var wall=At(x,(top+foot)/2);
                var low=At(x,foot);
                if(low==null)continue;
                bases[low]=bases.GetValueOrDefault(low)+1;
                if(high==null || wall==null || high==field || wall==field ||
                    low==high || low==wall || high==wall)continue;
                var key=(low,wall,high);
                if(!votes.TryGetValue(key,out var values))votes[key]=values=new();
                values.Add(band.Rise(x));
            }
            if(bases.Count>0)feet[band]=bases.MaxBy(p=>p.Value).Key;
            if(votes.Count==0)continue;
            var ((below,face,above),samples)=votes.MaxBy(p=>p.Value.Count);
            if(samples.Count*2<band.Right-band.Left)continue;
            // A short return can still sit on the high side of an
            // unfinished parent. Its local floor is known even though
            // it can leak into the field around that parent's open end.
            if(below==field && band.Floor!=0)continue;
            samples.Sort();
            courses.Add((band,below,above,samples[samples.Count/2]));
            walls.Add(band,face);
        }

        // The attached mesh sets the step between connected floors.
        // Use frontage to break ties between equally reliable sources.
        var incoming=courses.GroupBy(c=>c.High).ToDictionary(g=>g.Key,
            g=>g.MaxBy(c=>(c.Band.MeasuredCourse,c.Band.Right-c.Band.Left)));
        foreach(var c in courses)
            if(!incoming.ContainsKey(c.Low) && c.Low!=field)c.Low.Height=0;
        for(int i=0;i<incoming.Count;i++)
        {
            bool changed=false;
            foreach(var c in incoming.Values)
            {
                if(c.High.Height.HasValue || c.Low!=field && !c.Low.Height.HasValue)continue;
                c.High.Height=(c.Low.Height??0)+c.Drop;
                changed=true;
            }
            if(!changed)break;
        }
        // An unfinished upper rim may still have its Base on a
        // measured shelf. Start there without flooding its open back.
        foreach(var (band,ground) in feet)
            if(ground.Height is float level)band.Floor=level;
        foreach(var c in courses)
        {
            if(c.High.Height is not float shelf || shelf<=(c.Low.Height??0))
            {
                walls.Remove(c.Band);
                continue;
            }
            walls[c.Band].IsWall=true;
            c.Band.Floor=c.Low.Height??0;
            c.Band.SetRise(shelf-c.Band.Floor);
        }
    }

    // Native rock can protrude past a traced side or back, just as it
    // can protrude below a Base. Limit cleanup to the field side of the
    // boundary. A run cut by a different surface must never be cleared.
    internal IEnumerable<(int Row,int Left,int Right)> Margins(MapWindow area,int radius)
    {
        var spans=new List<(int Left,int Right)>();
        for(int y=Math.Max(0,area.Y);y<Math.Min(rows.Length,area.Y+area.Height);y++)
        {
            spans.Clear();
            for(int v=Math.Max(0,y-radius);v<=Math.Min(rows.Length-1,y+radius);v++)
            foreach(var other in rows[v])
            {
                var root=other.Root;
                if(root.Height is >0 || root.IsWall)
                    spans.Add((other.Left-radius,other.Right+radius));
            }
            spans.Sort();
            foreach(var run in rows[y])
            {
                if(run.Root!=field)continue;
                int first=Math.Max(run.Left,area.X),last=Math.Min(run.Right,area.X+area.Width);
                foreach(var (a,b) in spans)
                {
                    if(first>=last || a>=last)break;
                    int x=Math.Max(first,a),end=Math.Min(last,b);
                    if(x<end)yield return (y,x,end);
                    first=Math.Max(first,end);
                }
            }
        }
    }

    internal IEnumerable<(int Row,int Left,int Right,float Height)> Flats(MapWindow area)
    {
        for(int y=Math.Max(0,area.Y);y<Math.Min(rows.Length,area.Y+area.Height);y++)
        foreach(var run in rows[y])
        {
            if(run.Right<=area.X || run.Left>=area.X+area.Width || run.Root.Height is not float level)continue;
            yield return (y,Math.Max(run.Left,area.X),Math.Min(run.Right,area.X+area.Width),level);
        }
    }
}
