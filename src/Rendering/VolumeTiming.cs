using System.Diagnostics;

namespace StardewPBR;

// Measure the actual draws on the private GL context. Keep the queue
// asynchronous. Never block a gameplay frame waiting for a timing result.
internal sealed unsafe partial class ShadowDevice
{
    readonly record struct Sample(uint Query,int Epoch,int Step,int Level,long Started);
    readonly Queue<Sample> gridQueries=new();
    readonly Stack<uint> freeQueries=new();
    readonly double[] levelTimes=new double[ProbeLattice.Levels];
    bool timingPlane;
    long gridStarted;
    int gridEpoch,gridSamples;
    internal double? VolumeGpuMs {get;private set;}
    internal double? VolumeCycleMs {get;private set;}
    internal double[] VolumeLayerMs {get;}=new double[ProbeLattice.Levels];
    internal int TimedCycles {get;private set;}
    void BeginPlaneTime(int level)
    {
        if(probeTimer==0)return;
        if(volumePass==0)gridStarted=Stopwatch.GetTimestamp();
        if(!freeQueries.TryPop(out uint q))
        {
            if(gridQueries.Count>=32)return;
            uint id;
            ((delegate* unmanaged<int,uint*,void>)gl.Get("GenQueries"))(1,&id);
            q=id;
        }
        gridQueries.Enqueue(new(q,gridEpoch,volumePass,level,gridStarted));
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
            if(stamp.Step==0)
            {
                gridSamples=0;
                Array.Clear(levelTimes);
            }
            if(stamp.Step!=gridSamples)continue;
            levelTimes[stamp.Level]+=ns/1e6;
            if(++gridSamples!=ProbeLattice.Schedule.Length)continue;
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
