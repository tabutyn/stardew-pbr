using System.Diagnostics;

namespace StardewPBR;

// Measure the actual draws on the private GL context. Keep the queue
// asynchronous. Never block a gameplay frame waiting for a timing result.
internal sealed unsafe partial class ShadowDevice
{
    readonly record struct Sample(uint Query,int Epoch,int Step,int Level,int Row,int Count,long Started);
    readonly Queue<Sample> gridQueries=new();
    readonly Stack<uint> freeQueries=new();
    readonly double[] levelTimes=new double[8];
    bool timingPlane;
    long gridStarted;
    int gridEpoch,gridSamples;
    internal double? VolumeGpuMs {get;private set;}
    internal double? VolumeCycleMs {get;private set;}
    internal double[] VolumeLayerMs {get;}=new double[8];
    internal int TimedCycles {get;private set;}
    // Per-level GPU feedback, in milliseconds per row. A row is a complete
    // horizontal strip across the six faces. No CPU wait on the driver.
    readonly double[] stripCost=new double[8];
    int planeRow;
    bool StartingSweep=>volumePass==0 && planeRow==0;
    internal string TraceStatus=>Receiving?$"Gather {receiveRow:N0} / {contacts!.Rows:N0}":
        returnFramesLeft>0?$"Blend {ReturnFrames-returnFramesLeft} / {ReturnFrames}":
        $"{volumePass+(double)planeRow/Page:0.0} / {GridSteps}";
    internal bool PaceVolume {get;set;}
    double gatherCost;
    double sliceBudget=4;
    // A floor slice is much denser than an empty slice in the same level.
    // Learn the cost at each height across complete sweeps. These estimates
    // only partition work, never change the set of rays or parent samples.
    double[] planeCosts=Array.Empty<double>();
    static double Estimate(double prior,double cost)=>prior<=0?cost:
        cost>prior?cost:.45*prior+.55*cost;
    double PlaneCost(int level)
    {
        if(planeCosts.Length!=GridSteps)planeCosts=new double[GridSteps];
        return Math.Max(stripCost[level],planeCosts[volumePass]);
    }
    internal static double RoomBudget(double budget)=>Math.Max(3.4,budget-.6);
    double GlobalBudget=>roomReturn && volumeReady?RoomBudget(sliceBudget):sliceBudget;

    internal double LastReturnMs {get;private set;}
    // Direct shadows and one due local update always come first. Only
    // change how many rows of the pinned global snapshot are submitted.
    // Hysteresis prevents the presentation clock fighting the GPU clock.
    internal static double NextBudget(double previous,double interval)
    {
        if(interval<=0 || interval>200)return previous;
        if(interval>18)return Math.Max(4,previous-.5);
        if(interval<16.8)return Math.Min(5,previous+.125);
        return previous;
    }
    internal static int ReturnRows(int initial,double cost,double budget)
    {
        if(cost<=0 || !double.IsFinite(cost))return initial;
        // Preserve the old minimum throughput of a complete gather.
        // Headroom may accelerate returns but cannot starve them.
        return (int)Math.Clamp(Math.Floor(budget/cost),initial,initial*2);
    }
    internal static int TraceRows(int page,int start,double msPerRow,double budget=5)
    {
        // Cold start with ~64K directions. Grow gradually on cheap bands.
        double estimate=msPerRow>0?msPerRow:5.0*6*page/65536;
        int rows=(int)Math.Clamp(Math.Floor(budget/estimate),1,page);
        return Math.Min(page-start,rows);
    }
    void BeginPlaneTime(int level,int rows)
    {
        if(probeTimer==0)return;
        if(level>=0 && StartingSweep)gridStarted=Stopwatch.GetTimestamp();
        if(!freeQueries.TryPop(out uint q))
        {
            if(gridQueries.Count>=32)return;
            uint id;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("GenQueries"))(1,&id);
            q=id;
        }
        gridQueries.Enqueue(new(q,gridEpoch,volumePass,level,planeRow,rows,gridStarted));
        ((delegate* unmanaged<uint,uint,void>)gl.Get("BeginQuery"))(TimeElapsed,q);
        timingPlane=true;
    }
    void EndPlaneTime()
    {
        if(!timingPlane)return;
        ((delegate* unmanaged<uint,void>)gl.Get("EndQuery"))(TimeElapsed);
        timingPlane=false;
    }
    void CollectGridTimes()
    {
        if(gridQueries.Count==0)return;
        var read=(delegate* unmanaged<uint,uint,uint*,void>)gl.Get("GetQueryObjectuiv");
        while(gridQueries.TryPeek(out var stamp))
        {
            uint ns;
            read(stamp.Query,0x8867,&ns);
            if(ns==0)break;
            read(stamp.Query,0x8866,&ns);
            freeQueries.Push(gridQueries.Dequeue().Query);
            if(stamp.Epoch!=gridEpoch)continue;
            double cost=ns/1e6/stamp.Count;
            if(stamp.Level<0)
            {
                LastReturnMs=ns/1e6;
                gatherCost=gatherCost==0?cost:Math.Max(.7*gatherCost,.4*gatherCost+.6*cost);
                continue;
            }
            if((uint)stamp.Step<planeCosts.Length)
                planeCosts[stamp.Step]=Estimate(planeCosts[stamp.Step],cost);
            ref double previous=ref stripCost[stamp.Level];
            // React faster to a slowdown than a speedup. Empty bands
            // must not immediately drive the next trace to a full page.
            previous=previous==0?cost:Math.Max(previous*.7,previous*.25+cost*.75);
            if(stamp.Step==0 && stamp.Row==0)
            {
                gridSamples=0;
                Array.Clear(levelTimes);
            }
            if(stamp.Step!=gridSamples)continue;
            levelTimes[stamp.Level]+=ns/1e6;
            if(stamp.Row+stamp.Count<Page || ++gridSamples!=GridSteps)continue;
            levelTimes.CopyTo(VolumeLayerMs,0);
            VolumeGpuMs=levelTimes.Sum();
            VolumeCycleMs=1000.0*(Stopwatch.GetTimestamp()-stamp.Started)/Stopwatch.Frequency;
            TimedCycles++;
        }
    }
    void StopGridTimer()
    {
        while(gridQueries.TryDequeue(out var sample))freeQueries.Push(sample.Query);
        while(freeQueries.TryPop(out uint q))
            ((delegate* unmanaged<int,uint*,void>)gl.Get("DeleteQueries"))(1,&q);
    }
}
