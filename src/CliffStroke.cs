using System.Numerics;

namespace StardewPBR;

// Fit a single ordered path to the gesture before assigning terrain cuts.
// Each station has a short row of possible positions across the stroke.
// A position can only be reached from an adjacent pixel at the previous
// station, so choosing a different feature can never open a gap.
internal static class CliffStroke
{
    const int Radius=CliffContours.SnapRadius;
    const int Width=2*Radius+1;
    readonly record struct Station(Vector2 Point,Vector2 Step,bool Vertical)
    {
        internal Vector2 At(int k)=>Point+(Vertical?Vector2.UnitX:Vector2.UnitY)*(k-Radius);
    }

    internal static IReadOnlyList<Vector2> Fit(IReadOnlyList<Vector2> input,Func<int,int,bool> stone,
        CliffLine line,TerrainStrokeBounds map,Func<int,int,uint>? paint=null)
    {
        if(input.Count<2)return input;
        var path=Stations(input);
        if(path.Count<2)return input;
        var costs=new float[Width];
        var next=new float[Width];
        var parent=new byte[path.Count*Width];
        for(int i=0;i<path.Count;i++)
        {
            var station=path[i];
            var prior=i==0?station:path[i-1];
            var snap=CliffContours.SnapStroke(stone,station.Point,station.Step,line);
            // A short flat or vertical patch between two bends still has
            // a direction of travel. A bright pixel just behind the corner
            // must not pull the contour back across the incoming arm.
            var span=path[Math.Min(path.Count-1,i+Radius)].Point-path[Math.Max(0,i-1-Radius)].Point;
            Array.Fill(next,float.PositiveInfinity);
            bool change=station.Vertical!=prior.Vertical;
            for(int k=0;k<Width;k++)
            {
                var pixel=station.At(k);
                if(!map.Contains(pixel))continue;
                float best=i==0?0:float.PositiveInfinity;
                int from=0;
                if(i>0)
                {
                    int shift=station.Vertical?(int)(station.Point.X-prior.Point.X):(int)(station.Point.Y-prior.Point.Y);
                    int lo=change?0:Math.Max(0,k+shift-1);
                    int hi=change?Width-1:Math.Min(Width-1,k+shift+1);
                    for(int j=lo;j<=hi;j++)
                    {
                        if(costs[j]>=best)continue;
                        var step=pixel-prior.At(j);
                        if(Math.Abs(step.X)>1 || Math.Abs(step.Y)>1 ||
                            Vector2.Dot(station.Step,step)<=0)continue;
                        // On a slope, alternating directions are never a good
                        // match, even if a tile's mask has a square corner.
                        if(step.X*station.Step.X<-.35f || step.Y*station.Step.Y<-.35f ||
                            step.X*span.X<=-3 && Math.Abs(station.Step.X)<.35f ||
                            step.Y*span.Y<=-3 && Math.Abs(station.Step.Y)<.35f)continue;
                        float cost=costs[j]+1.65f*Vector2.DistanceSquared(step,station.Step);
                        if(cost>=best)continue;
                        best=cost;
                        from=j;
                    }
                }
                if(!float.IsFinite(best))continue;
                float offset=k-Radius;
                float score=.29f*offset*offset;
                if(snap==pixel)score-=paint==null?8:1.4f;
                if(paint!=null)score-=Contrast(paint,pixel,station.Vertical,map);
                next[k]=best+score;
                parent[i*Width+k]=(byte)from;
            }
            (costs,next)=(next,costs);
        }

        int last=Radius;
        for(int k=0;k<Width;k++)if(costs[k]<costs[last])last=k;
        if(!float.IsFinite(costs[last]))return path.Select(s=>s.Point).ToArray();
        var result=new Vector2[path.Count];
        for(int i=path.Count-1;i>=0;i--)
        {
            result[i]=path[i].At(last);
            last=parent[i*Width+last];
        }
        return result;
    }

    // The cliff mask includes rectangular atlas regions. Compare the actual
    // map colors on either side, ignoring the viewport border and empty art.
    static float Contrast(Func<int,int,uint> paint,Vector2 p,bool vertical,TerrainStrokeBounds map)
    {
        var q=p-(vertical?Vector2.UnitX:Vector2.UnitY);
        if(!map.Contains(q))return 0;
        uint a=paint((int)p.X,(int)p.Y),b=paint((int)q.X,(int)q.Y);
        if(a==0 || b==0)return 0;
        static float Light(uint rgb)=>.30f*(rgb&255)+.59f*((rgb>>8)&255)+.11f*((rgb>>16)&255);
        return Math.Min(6,Math.Abs(Light(a)-Light(b))*.07f);
    }

    static List<Station> Stations(IReadOnlyList<Vector2> input)
    {
        var corners=Corners(input);
        var result=new List<Station>(input.Count);
        for(int i=1;i<corners.Count;i++)
        {
            var start=input[corners[i-1]];
            var delta=input[corners[i]]-start;
            bool vertical=Math.Abs(delta.Y)>Math.Abs(delta.X);
            int length=(int)Math.Max(Math.Abs(delta.X),Math.Abs(delta.Y));
            if(length==0)continue;
            var stride=delta/length;
            for(int j=result.Count==0?0:1;j<=length;j++)
            {
                var p=start+stride*j;
                result.Add(new(new(MathF.Round(p.X),MathF.Round(p.Y)),stride,vertical));
            }
        }
        return result;
    }

    // Douglas-Peucker in source pixels. Keep deliberate turns while
    // removing the small loops made by hand jitter at high magnification.
    internal static List<int> Corners(IReadOnlyList<Vector2> input)
    {
        // A single extremum of a shaky mouse path must not decide the
        // next long chord. Measure error on a small low-pass copy only.
        // Chosen corners still use the actual pointer coordinates.
        var smooth=input.ToArray();
        for(int pass=0;pass<2;pass++)
        {
            var previous=input[0];
            for(int i=1;i+1<input.Count;i++)
            {
                var current=smooth[i];
                var shift=(previous+smooth[i+1]-current*2)*.25f;
                smooth[i]+=shift.LengthSquared()<=1?shift:Vector2.Normalize(shift);
                previous=current;
            }
        }
        var corners=new List<int>{0};
        var pending=new Stack<(int First,int Last)>();
        pending.Push((0,input.Count-1));
        while(pending.TryPop(out var pair))
        {
            var (first,last)=pair;
            float worst=1.5f*1.5f;
            int split=-1;
            for(int i=first+1;i<last;i++)
            {
                float d=TerrainGuideInk.DistanceSquared(smooth[i],smooth[first],smooth[last]);
                if(d<=worst)continue;
                split=i;
                worst=d;
            }
            if(split<0){corners.Add(last);continue;}
            pending.Push((split,last));
            pending.Push((first,split));
        }
        return corners;
    }
}
