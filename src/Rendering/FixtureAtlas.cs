using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Compact light lists indexed by horizontal world position. The indices
// address a float texture rather than the driver's fragment uniform space.
internal sealed class FixtureTiles
{
    internal const int Side=32,Stride=256;
    internal int Left,Top,Width,Height,Rows;
    internal Vector4[] Pixels=Array.Empty<Vector4>();
    int[] counts=Array.Empty<int>(),scatters=Array.Empty<int>();
    internal readonly record struct Scatter(Vector3 Center,float Radius,Vector3 Color,float Support)
    {
        internal float Reach=>Radius*4;
        internal static Scatter Pose(ModelInstance body)
        {
            var shape=body.Model;
            var span=shape.Max-shape.Min;
            float radius=Math.Clamp(Math.Max(span.X,span.Y)*.5f,4,14);
            return new(body.Offset+(shape.Min+shape.Max)*.5f,radius,body.Transmission,body.Offset.Z+shape.Min.Z);
        }
    }
    internal static int Cell(float value)=>(int)Floor(value/Side);

    internal void Pack(List<Emitter> lamps,int[] land,int[] actors,float[] weights,List<Scatter>? moving=null,bool underground=false,List<int>? fires=null)
    {
        Left=Top=int.MaxValue;
        int right=int.MinValue,bottom=int.MinValue;
        foreach(var e in lamps)
        {
            float r=Abs(e.Reach);
            Left=Math.Min(Left,Cell(e.Point.X-r));Top=Math.Min(Top,Cell(e.Point.Y-r));
            right=Math.Max(right,Cell(e.Point.X+r));bottom=Math.Max(bottom,Cell(e.Point.Y+r));
        }
        if(moving!=null)
        foreach(var e in moving)
        {
            Left=Math.Min(Left,Cell(e.Center.X-e.Reach));Top=Math.Min(Top,Cell(e.Center.Y-e.Reach));
            right=Math.Max(right,Cell(e.Center.X+e.Reach));bottom=Math.Max(bottom,Cell(e.Center.Y+e.Reach));
        }
        if(Left==int.MaxValue)Left=Top=right=bottom=0;
        Width=right-Left+1;Height=bottom-Top+1;
        int cells=Width*Height;
        if(counts.Length<cells)counts=new int[cells];
        if(scatters.Length<cells)scatters=new int[cells];
        Array.Clear(scatters,0,cells);
        Array.Clear(counts,0,cells);
        int length=cells;
        void Fill(bool count)
        {
            for(int i=0;i<lamps.Count;i++)
            {
                var e=lamps[i];
                int flame=fires?.IndexOf(i)??-1;
                float r=Abs(e.Reach);
                for(int y=Cell(e.Point.Y-r);y<=Cell(e.Point.Y+r);y++)
                for(int x=Cell(e.Point.X-r);x<=Cell(e.Point.X+r);x++)
                {
                    int p=(y-Top)*Width+x-Left;
                    if(count){counts[p]++;continue;}
                    int index=counts[p]++;
                    if(flame>=0 || actors[i]>=0 && e.Reach>0)Pixels[p].Z=1;
                    Pixels[index]=new(e.Point,e.Reach);
                    Pixels[index+1]=new(e.Color,e.Sign);
                    Pixels[index+2]=new(land[i],actors[i],weights[i],flame>=0?-1-flame:
                        underground?(int)MineEmission.Profile(e)+e.Part*.125f:e.Ceiling?8:e.FittedBulb?1:0);
                    counts[p]+=2;
                }
            }
            // Keep moving reflectors after the fixtures in each cell.
            // The static cascade never consumes its own bounced light.
            if(moving==null)return;
            foreach(var s in moving)
            for(int y=Cell(s.Center.Y-s.Reach);y<=Cell(s.Center.Y+s.Reach);y++)
            for(int x=Cell(s.Center.X-s.Reach);x<=Cell(s.Center.X+s.Reach);x++)
            {
                int p=(y-Top)*Width+x-Left;
                if(count){scatters[p]++;continue;}
                Pixels[counts[p]++]=new(s.Center,s.Radius);
                Pixels[counts[p]++]=new(s.Color,s.Support);
            }
        }
        Fill(true);
        for(int i=0;i<cells;i++)length+=counts[i]*3+scatters[i]*2;
        Rows=(length+Stride-1)/Stride+(underground?MineEmission.Rows:0);
        if(Pixels.Length<Rows*Stride)Pixels=new Vector4[Rows*Stride];
        int next=cells;
        for(int p=0;p<cells;p++)
        {
            int count=counts[p];
            Pixels[p]=new(next,count,0,scatters[p]);
            counts[p]=next;
            next+=count*3+scatters[p]*2;
        }
        Fill(false);
        if(underground)MineEmission.Atlas.CopyTo(Pixels,(Rows-MineEmission.Rows)*Stride);
    }
}

internal sealed unsafe partial class ShadowDevice
{
    const int DynamicSlots=12;
    int movingColumns=4,movingRows=3,movingSide=FixtureSize;
    readonly Dictionary<LampKey,int> caveSlots=new();
    readonly LayerCache fixturePose=new();
    readonly Image listMap=new();
    readonly FixtureTiles tiles=new();
    readonly record struct LampKey(Vector3 Position,int Omit);
    readonly Dictionary<LampKey,int> residentLamps=new();
    readonly List<Emitter> posedLights=new();
    readonly HashSet<LampKey> needed=new();
    readonly Stack<int> free=new();
    readonly List<LampKey> retiring=new();
    readonly List<int> pendingLamps=new();
    Dictionary<LampKey,float> shadowFades=new(),previousWeights=new();
    int[] landSlots=Array.Empty<int>(),actorSlots=Array.Empty<int>();
    float[] fades=Array.Empty<float>(),scores=Array.Empty<float>();
    int columns,rows,side,capacity;
    bool shadowsEnabled;
    internal int FixtureUpdates {get;private set;}
    internal int MovingSamples=>posedLights.Count;
    internal int MovingLights=>posedLights.Count(e=>e.Part<=1);
    internal int SubmittedLights {get;private set;}
    internal int CapturedLights {get;private set;}
    internal string CasterPositions=>string.Join(", ",posedLights.Select(e=>$"({e.Point.X:0},{e.Point.Y:0},{e.Point.Z:0})"));
    internal bool PendingLights {get;private set;}
    internal long FixtureBytes=>(long)fixedLamps.Depth.W*fixedLamps.Depth.H*4+
        (long)fixturePose.Depth.W*fixturePose.Depth.H*4+(long)fixturePose.Filtered.W*fixturePose.Filtered.H*16+
        (long)listMap.W*listMap.H*16+(long)scatterDepth.Depth.W*scatterDepth.Depth.H*4;
    static LampKey Key(Emitter e)=>new(e.Point,e.Exclude);

    // A light keeps its six faces when another one is inserted ahead of it,
    // changes color, or leaves the view. Only the vacated slot is cleared.
    void FixtureDepth(GpuFrame data)
    {
        var lights=data.Fixtures;
        int n=lights.Count;
        SubmittedLights=0;
        foreach(var e in lights)if(e.Part<=1)SubmittedLights++;
        CapturedLights=data.CapturedCount;
        FixtureUpdates=0;PendingLights=false;
        if(landSlots.Length<n)
        {
            landSlots=new int[n];actorSlots=new int[n];fades=new float[n];scores=new float[n];
        }
        Array.Fill(landSlots,-1,0,n);
        // An unlit map only needs a valid placeholder texture. Keep the
        // atlas warm between individual switches in the same landscape.
        bool enabled=data.Shadows && data.Landscape.Length!=0 &&
            (n>0 || shadowsEnabled && ReferenceEquals(fixedLamps.Models,data.Landscape));
        bool resized=n>capacity || capacity==0;
        if(resized)
        {
            capacity=n<=8?8:128;
            while(capacity<n)capacity*=2;
            columns=(int)Ceiling(Sqrt(capacity*2f/3));
            rows=(capacity+columns-1)/columns;
            side=Math.Min(FixtureSize,4096/(3*columns));
        }
        if(resized || shadowsEnabled!=enabled || !fixedLamps.Uses(data.Scale,data.Landscape))
        {
            shadowsEnabled=enabled;
            residentLamps.Clear();shadowFades.Clear();free.Clear();
            for(int i=capacity-1;i>=0;i--)free.Push(i);
            DepthTarget(fixedLamps,data.Scale,data.Landscape,enabled?columns*3*side:1,enabled?rows*2*side:1);
        }
        pendingLamps.Clear();
        if(enabled)
        {
            needed.Clear();
            for(int i=0;i<n;i++)
            {
                var key=Key(lights[i]);
                if(!needed.Add(key))continue;
                if(!residentLamps.ContainsKey(key))pendingLamps.Add(i);
            }
            if(pendingLamps.Count!=0)
            {
                // A camera pan drops the light from the tile list immediately,
                // but its immutable depth can be reused on the return trip.
                // Evict only as many inactive slots as this draw will fill.
                var center=data.Focus;
                // Mine sockets cast through the same landscape used for
                // this frame. Present them together even on a cold atlas.
                int sockets=0;
                foreach(int i in pendingLamps)if(lights[i].FittedBulb)sockets++;
                // Avoid a partial flame on the first presentation.
                int budget=data.Sky.Underground?Math.Max(8,pendingLamps.Count):Math.Max(8,sockets);
                int reclaim=Math.Min(pendingLamps.Count,budget)-free.Count;
                if(reclaim>0)
                {
                    retiring.Clear();
                    foreach(var key in residentLamps.Keys)
                        if(!needed.Contains(key))retiring.Add(key);
                    retiring.Sort((a,b)=>Vector3.DistanceSquared(b.Position,center)
                        .CompareTo(Vector3.DistanceSquared(a.Position,center)));
                    for(int j=0;j<reclaim;j++)
                    {
                        var old=retiring[j];
                        free.Push(residentLamps[old]);
                        residentLamps.Remove(old);
                    }
                }
                // Populate only a few missing static cubes on a cold view.
                // Never use an old shadow for a new emitter waiting its turn.
                if(pendingLamps.Count>budget)pendingLamps.Sort((a,b)=>
                    lights[a].FittedBulb!=lights[b].FittedBulb ? (lights[a].FittedBulb?-1:1) :
                    Vector3.DistanceSquared(lights[a].Point,center).CompareTo(Vector3.DistanceSquared(lights[b].Point,center)));
                attach(Framebuffer,0x8D00,Texture,fixedLamps.Depth.Id,0);
                var scissor=(delegate* unmanaged<int,int,int,int,void>)gl.Get("Scissor");
                ((delegate* unmanaged<uint,void>)gl.Get("Enable"))(0x0C11);
                foreach(int i in pendingLamps)
                {
                    if(FixtureUpdates>=budget){PendingLights=true;break;}
                    var light=lights[i];
                    int slot=free.Pop(),x=slot%columns*3*side,y=slot/columns*2*side;
                    scissor(x,y,3*side,2*side);
                    ((delegate* unmanaged<uint,void>)gl.Get("Clear"))(0x0100);
                    var cube=DepthField.Lamp(data.Scale,light.Point,side,cpu:false);
                    for(int face=0;face<6;face++)
                        Render(cube.Views[face],x+face%3*side,y+face/3*side,side,side,data.Landscape,light.Exclude);
                    residentLamps.Add(Key(light),slot);
                    FixtureUpdates++;DepthPasses++;
                }
                ((delegate* unmanaged<uint,void>)gl.Get("Disable"))(0x0C11);
            }
            for(int i=0;i<n;i++)landSlots[i]=residentLamps.GetValueOrDefault(Key(lights[i]),-2);
        }
        ChooseMoving(data);
        // Keep small stones resolved in the outer part of a lamp's pool.
        // Fit the moving atlas to the actual number of distinct sockets.
        int slots=posedLights.Count;
        movingColumns=slots<=DynamicSlots?4:(int)Ceiling(Sqrt(slots*2f/3));
        movingRows=Math.Max(3,(slots+movingColumns-1)/movingColumns);
        movingSide=Math.Min(data.Sky.Underground?128:FixtureSize,4096/Math.Max(3*movingColumns,2*movingRows));
        Cubes(data,fixturePose,data.Moving,slots,movingColumns,movingRows,true);
    }

    // A representative point can be behind a rock wall while the rest of
    // the cell is exposed. Test the actual model bounds against every pool.
    // Stationary depth still determines line of sight at each receiver.
    void ChamberShadows(GpuFrame data)
    {
        shadowFades.Clear();
        caveSlots.Clear();
        for(int i=0;i<data.Fixtures.Count;i++)
        {
            var e=data.Fixtures[i];
            if(e.Reach==0 || e.Color==default)continue;
            var key=Key(e);
            if(!caveSlots.TryGetValue(key,out int slot))
            {
                bool touches=false;
                foreach(var body in data.Moving)
                {
                    if(body.Owner==e.Exclude || body.Model.Indices.Length==0)continue;
                    var local=e.Point-body.Offset;
                    var delta=Vector3.Clamp(local,body.Model.Min,body.Model.Max)-local;
                    if(data.Scale.Physical(delta).LengthSquared()>e.Reach*e.Reach)continue;
                    touches=true;
                    break;
                }
                if(!touches)continue;
                slot=posedLights.Count;
                caveSlots.Add(key,slot);
                posedLights.Add(e);
            }
            actorSlots[i]=slot;
            fades[i]=1;
        }
    }

    readonly HashSet<(int X,int Y,int Z)> occupiedCells=new();
    readonly List<int> winners=new();
    void ChooseMoving(GpuFrame data)
    {
        var lights=data.Fixtures;
        int n=lights.Count;
        posedLights.Clear();winners.Clear();occupiedCells.Clear();
        Array.Fill(actorSlots,-1,0,n);Array.Clear(scores,0,n);Array.Clear(fades,0,n);
        if(!data.Shadows || n==0 || data.Moving.Length==0){shadowFades.Clear();return;}
        if(data.Sky.Underground || data.World?.Frame.Indoors==true){ChamberShadows(data);return;}
        Span<int> top=stackalloc int[3];
        Span<float> best=stackalloc float[top.Length];
        foreach(var body in data.Moving)
        {
            var middle=body.Offset+(body.Model.Min+body.Model.Max)*.5f;
            var cell=(FixtureTiles.Cell(middle.X),FixtureTiles.Cell(middle.Y),FixtureTiles.Cell(middle.Z));
            if(!occupiedCells.Add(cell))continue;
            best.Clear();top.Fill(-1);
            for(int i=0;i<n;i++)
            {
                var e=lights[i];
                float d=data.Scale.Physical(e.Point-middle).LengthSquared();
                float fall=1-d/(e.Reach*e.Reach);
                if(fall<=0)continue;
                float score=Vector3.Dot(e.Color,new(.21f,.72f,.07f))*fall*fall/(1+d/2050);
                if(shadowFades.GetValueOrDefault(Key(e))>.5f)score*=1.1f;
                if(score<=best[^1])continue;
                if(data.World is { } scene && OrbitLight.LandscapeBlocks(scene,middle,e.Point-middle,body.Owner,e.Exclude))
                    continue;
                for(int j=0,k=i;j<top.Length;j++)
                    if(score>best[j]){(score,best[j])=(best[j],score);(k,top[j])=(top[j],k);}
            }
            for(int j=0;j<top.Length;j++)
                if(top[j]>=0)scores[top[j]]=Max(scores[top[j]],best[j]);
        }
        for(int i=0;i<n;i++)
            if(scores[i]>0 || shadowFades.ContainsKey(Key(lights[i])))winners.Add(i);
        if(winners.Count>DynamicSlots)winners.Sort((a,b)=>scores[b].CompareTo(scores[a]));
        bool initial=shadowFades.Count==0;
        (previousWeights,shadowFades)=(shadowFades,previousWeights);
        shadowFades.Clear();
        for(int j=0;j<Math.Min(winners.Count,DynamicSlots);j++)
        {
            int i=winners[j];
            var key=Key(lights[i]);
            float weight=initial?1:Math.Clamp(previousWeights.GetValueOrDefault(key)+(scores[i]>0?.2f:-.2f),0,1);
            if(weight<=0)continue;
            if(weight<1)PendingLights=true;
            actorSlots[i]=posedLights.Count;
            fades[i]=shadowFades[key]=weight;
            posedLights.Add(lights[i]);
        }
    }

    readonly List<Emitter> sentLights=new();
    int[] sentLand=Array.Empty<int>(),sentMoving=Array.Empty<int>();
    float[] sentWeights=Array.Empty<float>();
    bool ChangedTable(List<Emitter> lights)
    {
        int n=lights.Count;
        if(listMap.Id!=0 && n==sentLights.Count &&
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(lights).SequenceEqual(
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(sentLights)) &&
            landSlots.AsSpan(0,n).SequenceEqual(sentLand.AsSpan(0,n)) &&
            actorSlots.AsSpan(0,n).SequenceEqual(sentMoving.AsSpan(0,n)) &&
            fades.AsSpan(0,n).SequenceEqual(sentWeights.AsSpan(0,n)))return false;
        sentLights.Clear();sentLights.AddRange(lights);
        if(sentLand.Length<n){sentLand=new int[n];sentMoving=new int[n];sentWeights=new float[n];}
        Array.Copy(landSlots,sentLand,n);Array.Copy(actorSlots,sentMoving,n);Array.Copy(fades,sentWeights,n);
        return true;
    }

    // A single oblique depth map for all opaque movers, including loose
    // rocks. The tilt gives thin upright triangles a finite footprint.
    // Keep it separate from the static cascade and its ceiling cache.
    readonly LayerCache scatterDepth=new();
    bool ScatterDepth(GpuFrame data)
    {
        if(data.World is not { } scene || !data.Shadows || data.Settings.IndirectPercent==0 ||
            !Array.Exists(data.Moving,m=>m.Transmission!=default) ||
            !Array.Exists(data.Moving,m=>m.Transmission==default))
        {
            scatterDepth.Models=Array.Empty<ModelInstance>();
            return false;
        }
        int w=scene.W,h=scene.H;
        if(scatterDepth.Depth.W==w && scatterDepth.Depth.H==h && scatterDepth.Uses(data.Scale,data.Moving))return true;
        DepthTarget(scatterDepth,data.Scale,data.Moving,w,h);
        var view=new LightView(new(2f/w,0,.25f/w,-1),new(0,2f/h,-.25f/h,-1),
            new(0,0,-1f/HalfDepth,0),Vector4.UnitW);
        Render(view,0,0,w,h,data.Moving,opaqueOnly:true);
        return true;
    }

    readonly List<FixtureTiles.Scatter> reflectors=new();
    bool mineTable;
    void UploadTiles(GpuFrame data)
    {
        Unit(8);bindTexture(Texture,fixturePose.Samples.Id);
        Unit(7);
        int previous=reflectors.Count;
        bool update=ChangedTable(data.Fixtures) || fireLayout || mineTable!=data.Sky.Underground;
        mineTable=data.Sky.Underground;
        int count=0;
        foreach(var pose in data.Moving)
        {
            if(pose.Transmission==default || pose.Model.Vertices.Length==0)continue;
            var scatter=FixtureTiles.Scatter.Pose(pose);
            if(count>=previous)reflectors.Add(scatter);
            else if(scatter!=reflectors[count]){reflectors[count]=scatter;update=true;}
            count++;
        }
        if(count<previous)reflectors.RemoveRange(count,previous-count);
        if(count==previous && !update){bindTexture(Texture,listMap.Id);return;}
        tiles.Pack(data.Fixtures,landSlots,actorSlots,fades,reflectors,mineTable,fires);
        Allocate(listMap,FixtureTiles.Stride,tiles.Rows,false);
        fixed(Vector4* start=tiles.Pixels)
            ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                (Texture,0,0,0,listMap.W,listMap.H,RGBA,Float,start);
    }
}
