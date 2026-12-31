using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// A wall bounded in the game's projected coordinates. Its two rims are
// measured independently of the approximate plan cells used for editing.
internal sealed class CliffBand
{
    readonly int first;
    readonly float[] crest,ground,rise;
    readonly float[] west,east;
    readonly int?[] rear;
    internal readonly bool HasBack;
    internal readonly int WestEnd;
    readonly float[]? continuation;
    internal int WestLimit(int y)=>continuation!=null && y>=continuationStart?
        PixelLimit(continuation,y-continuationStart):Start(y);
    readonly int continuationStart;
    internal int? Back(int x)=>(uint)(x-Left)<rear.Length?rear[x-Left]:null;
    readonly Dictionary<int,List<(float Left,float Right)>>? openings;
    internal bool Open(int x,int y)
    {
        if(openings==null || !openings.TryGetValue(y,out var spans))return false;
        foreach(var span in spans)if(x+.5f>=span.Left && x+.5f<span.Right)return true;
        return false;
    }
    internal readonly int Left,Right,North,South;
    internal readonly HashSet<CliffEdge> Owners;
    internal float Floor;
    // A guide can run across several models with gaps in between.
    // Only the gaps require a newly constructed face.
    bool[]? registered;
    internal void Bind(int col)=>(registered??=new bool[Right-Left])[col-Left]=true;
    internal bool Bound(int col)=>registered?[col-Left]==true;
    internal bool GradeFoot {get;set;}
    internal float Top(int x)=>At(crest,x);
    internal float Bottom(int x)=>At(ground,x);
    internal float Rise(int x)
    {
        float native=shelfRise??At(rise,x);
        if(crestTargets==null || !crestTargets.TryGetValue(x,out var target))return native;
        return native+(Max(0,target.Height-Floor)-native)*target.Weight;
    }
    float? shelfRise;
    Dictionary<int,(float Height,float Weight)>? crestTargets;

    internal void Retarget(int start,int end,float height)
    {
        crestTargets??=new();
        const int ease=8;
        for(int x=Math.Max(Left,start-ease);x<=Math.Min(Right,end+ease);x++)
        {
            float t=1-Max(Max(start-x,x-end),0)/ease;
            float weight=t*t*(3-2*t);
            if(!crestTargets.TryGetValue(x,out var old) || weight>old.Weight)
                crestTargets[x]=(height,weight);
        }
    }
    internal void SetRise(float value)=>shelfRise=value;
    // A painted course has one physical height. Only the short return
    // where both lines actually meet should taper to zero.
    internal bool MeasuredCourse {get;private set;}
    internal void FitCourse(int height)
    {
        MeasuredCourse=true;
        if(rise[0]>0 && rise[^1]>0){SetRise(height);return;}
        float scale=height/rise.Max();
        for(int i=0;i<rise.Length;i++)rise[i]*=scale;
    }
    float At(float[] values,int x)=>values[Math.Clamp(x-first,0,values.Length-1)];
    internal int Start(int y)=>Boundary(west,y);
    internal int End(int y)=>Boundary(east,y);
    int Boundary(float[] rim,int y)
    {
        return PixelLimit(rim,y-North);
    }
    static int PixelLimit(float[] rim,int row)
    {
        return (int)Ceiling((rim[row]+rim[row+1]-1)*.5f);
    }
    internal bool Inside(int x,int y)=>y>=(Back(x)??North) && y<South && x>=Start(y) && x<End(y);
    // Beyond the front run, Top/Bottom repeat the last sample. Only
    // the actual side contour tells us which rows the guide touches.
    internal bool ReturnTouches(int col,int top,int bottom)
    {
        if(col>=first && col<first+crest.Length-1)return false;
        int end=Math.Min(South,bottom);
        for(int y=Math.Max(North,top);y<end;y++)
            if(Inside(col,y))return true;
        return false;
    }
    internal int BaseRow(int x)=>(int)Ceiling((Bottom(x)+Bottom(x+1)-1)*.5f);

    // Subdivide both rims together at sustained changes of direction.
    // A one-pixel step in the paint belongs at the lip, not in a vertical
    // rib running the full height of the cliff. Keep the knots in map
    // coordinates so rebuilding a smaller capture gives the same planes.
    readonly Vector2[]? panels;
    static Vector2[]? Panels(float[] top,float[] bottom)
    {
        int n=top.Length;
        var knots=new Vector2[n];
        for(int i=0;i<n;i++)knots[i]=new(top[i],bottom[i]);
        const int shoulder=5;
        if(n<=2*shoulder)return null;
        // Preserve an already planar run or a clean, isolated corner
        // exactly. Subdivide when the measured direction keeps changing.
        int last=-shoulder;
        bool noisy=false;
        for(int i=1;i<n-1;i++)
        {
            if(bottom[i]-top[i]<12 || (knots[i-1]+knots[i+1]-2*knots[i]).LengthSquared()<.01f)continue;
            if(i-last<shoulder){noisy=true;break;}
            last=i;
        }
        if(!noisy)return null;
        var trend=new Vector2[n];
        for(int i=0;i<n;i++)
        {
            int r=Math.Min(5,Math.Min(i,n-1-i));
            for(int j=i-r;j<=i+r;j++)trend[i]+=knots[j];
            trend[i]/=2*r+1;
        }
        // Estimate the endpoint from its neighbourhood without dragging
        // a diagonal toward the middle or anchoring a whole face to a chip.
        trend[0]=2*trend[3]-trend[6];
        trend[^1]=2*trend[^4]-trend[^7];
        var work=new Stack<(int Left,int Right)>();
        work.Push((0,n-1));
        while(work.TryPop(out var span))
        {
            var (a,b)=span;
            int split=-1;
            float error=2.6f;
            for(int i=a+shoulder;i<=b-shoulder;i++)
            {
                var d=Vector2.Abs(trend[i]-Vector2.Lerp(trend[a],trend[b],(i-a)/(float)(b-a)));
                if(Max(d.X,d.Y)<=error)continue;
                error=Max(d.X,d.Y);
                split=i;
            }
            if(split>=0)
            {
                work.Push((a,split));
                work.Push((split,b));
                continue;
            }
            for(int i=a;i<=b;i++)
                knots[i]=trend[a]+(trend[b]-trend[a])*((i-a)/(float)(b-a));
        }
        return knots;
    }

    // An outlined terrace chooses the landings and the run of the wall.
    // Use one plumb section for its entire depth, shared by adjoining
    // columns. Surplus painted rows belong on the cap and apron. Only a
    // shortened return with too little room still needs a tapered face.
    internal CliffPlane? Solid(int x)
    {
        float high=Floor+Rise(x);
        float back=Top(x)+high,front=Bottom(x)+Floor;
        if(high<=Floor)return null;
        // A short painted course can meet a shallow skirt of soil.
        // Carry the rest of the drop through that grade so the rock
        // can stay plumb and both surveyed landings remain in use.
        if(front<back)return GradeFoot?new CliffPlane(back,back-Bottom(x),high):null;
        var panel=panels?[Math.Clamp(x-first,0,panels.Length-1)]??new Vector2(Top(x),Bottom(x));
        float axis=(panel.X+high+panel.Y+Floor)*.5f;
        return new(Math.Clamp(axis,back,front),Floor,high);
    }

    float FaceHeight(int x,int y,float top,float bottom,float level)
    {
        if(y>=bottom)return Floor;
        if(y<=top)return Floor+level;
        float span=bottom-top;
        // Long courses with spare rows must use the same physical
        // face and narrow shoulders as native walls.
        if(level>0 && span>1.09f*level && span>=12)
        {
            var guide=panels?[Math.Clamp(x-first,0,panels.Length-1)]??new Vector2(top,bottom);
            return Floor+new RockSection(top,bottom,level,(guide.X+guide.Y)*.5f).Height(y);
        }
        if(panels==null || span<12)return Floor+level*Math.Clamp((bottom-y)/Max(1,span),0,1);
        var panel=panels[Math.Clamp(x-first,0,panels.Length-1)];
        float depth=panel.Y-panel.X;
        if(depth<12)return Floor+level*(bottom-y)/span;
        // Short bevels meet the exact drawn lines. Their other endpoints
        // lie on the broad face, shared by all cells in the subdivision.
        float rim=Min(7,span*.25f);
        float v=Math.Clamp(y,top+rim,bottom-rim);
        // Keep any overhang confined to the bevel. A short painted
        // course would otherwise tip the whole central plane backwards.
        float t=Math.Clamp(.5f+((panel.X+panel.Y)*.5f-v)/Max(level,depth),0,1);
        if(y<v)t=1-(1-t)*(y-top)/rim;
        if(y>v)t*=(bottom-y)/rim;
        return Floor+level*t;
    }

    internal float Z(int x,int y)
    {
        float top=Top(x),bottom=Bottom(x);
        float level=Rise(x);
        if(level==0)return Floor;
        // Do not pull a shelf vertex down to the neighboring Edge
        // while it is still on the high side of its own drawn Crest.
        if(y<=top)return Floor+level;
        // A measured flat top uses one fixed pair per column. Switching
        // endpoint heights on a wavy side would reverse the slope.
        if(shelfRise.HasValue || crestTargets!=null)return FaceHeight(x,y,top,bottom,level);
        // An Edge is the end of the wall. Even if the rock outline
        // wiggles left and right, its descent must remain monotonic.
        int row=Math.Clamp(y-North,0,west.Length-1);
        if(rise[0]>0 && x<=west[row]+1)return FaceHeight(first,y,crest[0],ground[0],level);
        if(rise[^1]>0 && x>=east[row]-1)return FaceHeight(first+crest.Length-1,y,crest[^1],ground[^1],level);
        return FaceHeight(x,y,top,bottom,level);
    }

    internal static CliffBand? Measure(CliffNetwork.Face face)
    {
        if(face.Crest.Min(p=>p.Y)>=face.Ground.Max(p=>p.Y))return null;
        var band=new CliffBand(face);
        // Reject crossed guides and implausible drops. Leave those to
        // the ordinary partial-stroke and pin solver.
        if(band.rise.Max()<2 || band.rise.Max()>192)return null;
        for(int i=0;i<band.crest.Length;i++)
            if(band.crest[i]>band.ground[i]+1)return null;
        foreach(var arch in face.Openings)
            if(arch.Any(p=>p.Y<=band.Top((int)p.X)))return null;
        return band;
    }

    CliffBand(CliffNetwork.Face face)
    {
        Owners=face.Owners;
        first=(int)Min(face.Crest[0].X,face.Ground[0].X);
        int last=(int)Max(face.Crest[^1].X,face.Ground[^1].X);
        crest=Profile(face.Crest,first,last,false);
        ground=Profile(face.Ground,first,last,false);
        panels=Panels(crest,ground);
        rise=Heights(crest,ground,face.Left.Length==1,face.Right.Length==1);
        var left=face.LeftRim.Reverse().Concat(face.Left.Reverse().Skip(1)).ToArray();
        var right=face.RightRim.Reverse().Concat(face.Right.Reverse().Skip(1)).ToArray();
        Left=(int)Min(first,left.Min(p=>p.X));
        Right=(int)Max(last,right.Max(p=>p.X));
        // The upper ground continues behind the lip. A drawn return
        // determines its lateral extent all the way to the map boundary.
        North=(int)Min(Min(left.Min(p=>p.Y),right.Min(p=>p.Y)),crest.Min()-ElevationField.Reach*ElevationEdits.Cell);
        South=(int)Ceiling(ground.Max());
        // A return that turns across the back of the shelf has two
        // boundaries. Sample its horizontal part by column, independently
        // of the side. Averaging a whole horizontal span into one X makes
        // an unintended ramp and clips off the corners.
        rear=new int?[Right-Left];
        west=Profile(BackTurn(left,1),North,South,true);
        east=Profile(BackTurn(right,-1),North,South,true);
        HasBack=rear.Any(row=>row.HasValue);
        if(face.WestContinuation is {Length:>1} run && run[^1].Y>South)
        {
            continuationStart=(int)run[0].Y;
            WestEnd=(int)run[^1].Y;
            // End the strip at the next turn rather than following
            // the horizontal arm into a different cliff.
            continuation=Profile(run.TakeWhile(p=>p.Y<WestEnd).Append(run.First(p=>p.Y==WestEnd)).ToArray(),
                continuationStart,WestEnd,true);
        }

        Vector2[] BackTurn(Vector2[] path,int inward)
        {
            int k=0;
            float limit=crest.Min()-16;
            for(int i=1;i<path.Length;i++)
            {
                var d=path[i]-path[0];
                if(MathF.Abs(d.Y)>4 || path[i].Y>limit)break;
                if(d.X*inward<-4 && (k==0 || (path[i].X-path[k].X)*inward<0))k=i;
            }
            if(k==0)return path;
            for(int i=1;i<=k;i++)
            {
                var a=path[i-1];
                var b=path[i];
                if(a.X>b.X)(a,b)=(b,a);
                for(int x=(int)a.X;x<b.X;x++)
                {
                    if((uint)(x-Left)>=rear.Length)continue;
                    float t=(x+.5f-a.X)/(b.X-a.X);
                    rear[x-Left]=CliffRegions.FirstRow(a.Y+t*(b.Y-a.Y),b.Y>a.Y);
                }
            }
            return path[k..];
        }
        if(face.Openings.Length!=0)
        {
            openings=new();
            foreach(var arch in face.Openings)
            {
                // Scan the actual polygon at texel centers. Include the
                // interval down to the floor even when its feet differ.
                var contour=arch.Append(new(arch[^1].X,South)).Append(new(arch[0].X,South)).ToArray();
                for(int row=(int)arch.Min(p=>p.Y);row<South;row++)
                {
                    float y=row+.5f;
                    var cuts=new List<float>();
                    for(int i=0;i<contour.Length;i++)
                    {
                        var a=contour[i];
                        var b=contour[(i+1)%contour.Length];
                        if((a.Y>y)==(b.Y>y))continue;
                        cuts.Add(a.X+(b.X-a.X)*(y-a.Y)/(b.Y-a.Y));
                    }
                    cuts.Sort();
                    if(!openings.TryGetValue(row,out var spans))openings[row]=spans=new();
                    for(int i=1;i<cuts.Count;i+=2)spans.Add((cuts[i-1],cuts[i]));
                }
            }
        }
    }

    static float[] Profile(Vector2[] path,int first,int last,bool side)
    {
        // Intersect each source grid line once. For steps along it use
        // the middle of the step, keeping the actual endpoints fixed.
        var rows=new float[last-first+1];
        int Index(Vector2 p)=>(int)(side?p.Y:p.X)-first;
        float Value(Vector2 p)=>side?p.X:p.Y;
        Array.Fill(rows,Value(path[0]));
        int at=Index(path[0]);
        for(int i=1;i<path.Length;i++)
        {
            int next=Index(path[i]);
            if(next==at)
            {
                if(at>=0 && at<rows.Length)rows[at]=(rows[at]+Value(path[i]))*.5f;
                continue;
            }
            for(int k=at+Math.Sign(next-at);;k+=Math.Sign(next-at))
            {
                if(k>=0 && k<rows.Length)
                    rows[k]=Value(path[i-1])+(Value(path[i])-Value(path[i-1]))*(k-at)/(next-at);
                if(k==next)break;
            }
            at=next;
        }
        int end=Math.Clamp(at,0,rows.Length);
        Array.Fill(rows,Value(path[^1]),end,rows.Length-end);
        return rows;
    }

    // Fit a level shelf and a linear fall to each shared tip. Choose
    // the bend by least squares across the whole gap signal, so small
    // rocks and stair-steps in the base do not become separate terraces.
    static float[] Heights(float[] top,float[] bottom,bool leftTip,bool rightTip)
    {
        var gap=top.Zip(bottom,(a,b)=>Max(0,b-a)).ToArray();
        int n=gap.Length;
        var sorted=gap.OrderBy(v=>v).ToArray();
        float level;
        if(leftTip && rightTip)level=sorted[^1];
        else if(leftTip)level=gap[^1];
        else if(rightTip)level=gap[0];
        // A few pixels of rubble at either end should not turn the entire
        // shelf into a copy of every bump along the foot of the wall.
        else if(sorted[n-1-n/10]-sorted[n/10]<=Max(2,sorted[n/2]*.2f))level=sorted[n/2];
        else
        {
            // Two separate side edges can have different measured heights.
            // Preserve a sustained grade while rejecting single-pixel noise.
            var profile=(float[])gap.Clone();
            for(int i=1;i<n-1;i++)profile[i]=(gap[i-1]+2*gap[i]+gap[i+1])*.25f;
            return profile;
        }
        var result=Enumerable.Repeat(level,n).ToArray();
        if(leftTip)FitTip(0,1);
        if(rightTip)FitTip(n-1,-1);
        return result;

        void FitTip(int start,int direction)
        {
            int length=n-1;
            if(leftTip && rightTip)length=Math.Abs(Array.IndexOf(gap,level)-start);
            float best=float.PositiveInfinity,sum=0,cross=0,square=0;
            int run=1;
            // Incremental change in squared error vs a constant shelf.
            for(int k=1;k<=length;k++)
            {
                float z=gap[start+k*direction];
                sum+=level*level-2*level*z;
                cross+=k*z;
                square+=(float)k*k;
                float slope=level/k;
                float error=slope*slope*square-2*slope*cross-sum;
                if(error<best){best=error;run=k;}
            }
            for(int i=0;i<run;i++)result[start+i*direction]=level*i/run;
        }
    }
}
