using System.Numerics;

namespace StardewPBR;

// The key is a world-space block address. Capture origin, pan and zoom
// affect demand, never the pitch or position of a sample. An 8-interval
// block has 9 corners along each axis plus an interpolation halo on both ends.
internal sealed class LocalProbes
{
    internal const int Slots=24, Side=11, Face=4, AtlasHeight=Slots*Side*Side;
    internal const int DirectoryWidth=32, DirectoryHeight=32*16;
    internal const long Bytes=8L*Side*Side*Side*(9*Slots+6*Face*Face)+16L*DirectoryWidth*DirectoryHeight;
    internal readonly record struct Key(int X,int Y,int Z)
    {
        internal int Hash=>(X&31)+32*((Y&31)+32*(Z&15));
        internal Vector3 Index=>new(X,Y,Z);
    }
    internal readonly record struct Job(int Slot,Key Key,Key? Removed,bool Changed=false,bool Retire=false);
    readonly Dictionary<Key,int> requests=new();
    readonly Key?[] resident=new Key?[Slots];
    readonly int[] stamps=new int[Slots];
    readonly int[] priority=new int[Slots];
    internal readonly Vector3 Pitch,Origin;
    internal int Published {get;private set;}
    internal int Count {get;private set;}
    internal int Age(int i)=>Published-stamps[i];
    internal LocalProbes(ProbeLattice g)
    {
        // One block spans at least the width of a tile. Cap the pitch on
        // large outdoor captures so a moving body never falls between coarse cells.
        float stride=Math.Clamp(MathF.Ceiling(Math.Max(g.Span.X,g.Span.Y)/128),2,5);
        Pitch=new(stride,stride,Math.Clamp(MathF.Ceiling(g.Span.Z/64),2,4));
        Origin=new(-g.MapOrigin,0);
    }
    internal Vector3 Corner(Key key)=>Origin+key.Index*8*Pitch;
    internal Key Address(Vector3 p)
    {
        var q=(p-Origin)/(8*Pitch);
        return new((int)MathF.Floor(q.X),(int)MathF.Floor(q.Y),(int)MathF.Floor(q.Z));
    }
    internal int Find(Key key)
    {
        for(int i=0;i<Slots;i++)if(resident[i]==key)return i;
        return -1;
    }
    internal void Begin()=>requests.Clear();
    internal void Want(Vector3 p,int score)
    {
        var k=Address(p);
        if(!requests.TryGetValue(k,out int prior) || prior<score)requests[k]=score;
    }
    // Retain frequently needed neighborhoods. New addresses can evict only
    // an unused or lower-priority block. Revisit quiet lights too.
    internal Job? Pick()
    {
        int victim=0;
        for(int i=0;i<Slots;i++)
        {
            priority[i]=resident[i] is {} k?requests.GetValueOrDefault(k):-1;
            if(priority[i]<priority[victim] || priority[i]==priority[victim] && stamps[i]<stamps[victim])victim=i;
        }
        float best=-1;
        Job? job=null;
        foreach(var (key,w) in requests)
        {
            int i=Find(key);
            if(i<0)
            {
                i=victim;
                // A directory collision must never alias another part of the map.
                for(int j=0;j<Slots;j++)if(resident[j]?.Hash==key.Hash){i=j;break;}
                if(priority[i]>=w)continue;
                float value=w*24f;
                if(value>best){job=new(i,key,resident[i],true);best=value;}
            }
            else
            {
                float value=Age(i)*w;
                if(value>best){job=new(i,key,null);best=value;}
            }
        }
        // Retire a block that no longer has a requester. Return its
        // sites to the background grid, even when free slots remain.
        // New demand can reuse a slot directly in a single publication.
        if(job is not {Changed:true})
            for(int j=0;j<Slots;j++)
                if(priority[j]==0 && resident[j] is {} old && Age(j)>=Slots)
                    return new(j,old,old,true,true);
        return job;
    }
    internal void Complete(Job job)
    {
        if(job.Retire)
        {
            resident[job.Slot]=null;
            Count--;
            return;
        }
        if(!resident[job.Slot].HasValue)Count++;
        resident[job.Slot]=job.Key;
        stamps[job.Slot]=++Published;
        if(departed is {} old && Address(old)==job.Key)departed=null;
    }
    internal void RequestScene(GpuFrame data,ProbeLattice grid,ProbeRegion bounds)
    {
        Begin();
        var scene=data.World!;
        void Offer(Vector3 p,int score)
        {
            if(!bounds.Contains((int)MathF.Floor(p.X),(int)MathF.Floor(p.Y)) ||
                p.Z<grid.Low.Z || p.Z>=grid.Low.Z+grid.Span.Z)return;
            Want(p,score);
        }
        Vector3? hero=null;
        int index=0;
        foreach(var body in data.WindowActors)
        {
            float z=data.Supports[index++];
            if(body.Flame)continue;
            Vector3 foot=new(body.AnchorX+.5f,body.AnchorY+z+.5f,z+.35f);
            if(!body.IsFarmer)
            {
                if(index<48)Offer(foot,26);
                continue;
            }
            hero=foot;
            Offer(foot,170);
            Offer(foot+new Vector3(0,0,14),104);
            Offer(foot+new Vector3(0,0,24),72);
            // Refresh the floor across each seam before the foot crosses it.
            for(int i=0;i<4;i++)
            {
                var dir=i<2?Vector3.UnitX:Vector3.UnitY;
                Offer(foot+dir*(i%2==0?9:-9),84);
            }
            var sun=data.Sky.Direction;
            if(sun.Z>.1f && data.Sky.Beam!=default)
                Offer(foot-new Vector3(sun.X,sun.Y,0)*(10*grid.Scale/sun.Z),67);
        }
        if(hero!=null && lastFoot!=null && Address(hero.Value)!=Address(lastFoot.Value))
            departed=lastFoot;
        if(hero==null && lastFoot!=null)departed=lastFoot;
        lastFoot=hero;
        if(departed is {} old)Offer(old,100);
        if(data.CursorLight)
        {
            Offer(data.Source,30);
            Offer(data.Source with {Z=.35f},55);
        }
        foreach(var lamp in data.Fixtures)
        {
            Offer(lamp.Point-Vector3.UnitZ,24);
            Offer(lamp.Point with {Z=.35f},lamp.Ceiling?26:44);
        }
        void Windows(WindowLight glass)
        {
            for(int i=0;i<glass.Count;i++)
            {
                var pane=glass.Atlas[i*WindowLight.Stride];
                var center=new Vector3(pane.X+8,pane.Y,pane.Z-16);
                Offer(center,46);
                Offer(center with {Z=.35f},38);
                var sun=data.Sky.Direction;
                if(sun.Z>.02f && data.Windows==glass && data.Sky.Beam!=default)
                    Offer(center-new Vector3(sun.X*grid.Scale,sun.Y*grid.Scale,sun.Z)*(center.Z/sun.Z)+.35f*Vector3.UnitZ,100);
            }
        }
        Windows(scene.Windows);Windows(scene.Frame.World.FrontGlass);
        // Sparse samples of the actual height discontinuities near the actor.
        // A stationary view without actors uses the center of resident terrain.
        var center=hero??new Vector3((bounds.Left+bounds.Right)/2,(bounds.Top+bounds.Bottom)/2,0);
        for(int y=(int)center.Y-48;y<=(int)center.Y+48;y+=12)
        for(int x=(int)center.X-48;x<=(int)center.X+48;x+=12)
        {
            if(x<1 || x>=scene.W || y<1 || y>=scene.H)continue;
            int j=x+y*scene.W;
            float z=scene.Height[j];
            if(Math.Abs(z-scene.Height[j-1])+Math.Abs(z-scene.Height[j-scene.W])>1 ||
                MathF.Abs(scene.SurfaceNormal[j].Z)<.8f)Offer(new(x,y+z,z+.35f),14);
        }
        Offer(center,8);
    }
    Vector3? lastFoot,departed;
}

// Surface page membership already tracks the active, immutable terrain.
// A local publication only invalidates rows which can contain these sites.
internal sealed partial class ProbeSolids
{
    bool[] localRows=Array.Empty<bool>();
    internal bool[] LocalRows(Vector3 start,Vector3? retired,Vector3 span)
    {
        if(localRows.Length<Rows)localRows=new bool[Rows+64];
        Array.Clear(localRows,0,Rows);
        void MarkBlock(Vector3 p)
        {
            int l=Math.Max(0,(int)MathF.Floor(p.X)-1),r=Math.Min(X-1,(int)MathF.Ceiling(p.X+span.X)+1);
            int t=Math.Max(0,(int)MathF.Floor(p.Y)-1),b=Math.Min(Y-1,(int)MathF.Ceiling(p.Y+span.Y)+1);
            if(l>r || t>b)return;
            for(int y=t/Block;y<=b/Block;y++)
            for(int x=l/Block;x<=r/Block;x++)
            {
                if(fixedPages[PageAt(x*Block,y*Block)] is not {} sites)continue;
                foreach(int i in sites)
                {
                    if(localRows[i/Row])continue;
                    var s=PaintData[4*i];
                    if(s.X>=p.X && s.X<=p.X+span.X && s.Y>=p.Y && s.Y<=p.Y+span.Y &&
                        s.Z>=p.Z && s.Z<=p.Z+span.Z)localRows[i/Row]=true;
                }
            }
            // Static pages can grow past retained and recycled pose slots.
            var end=p+span;
            foreach(var group in resident.Values)
            {
                var lo=group.Low;var hi=group.High;
                if(hi.X<p.X || hi.Y<p.Y || hi.Z<p.Z || lo.X>end.X || lo.Y>end.Y || lo.Z>end.Z)continue;
                foreach(var hit in group.Hits)
                {
                    int i=hit.Site-1;
                    if(localRows[i/Row])continue;
                    var s=PaintData[4*i];
                    if(s.X>=p.X && s.Y>=p.Y && s.Z>=p.Z &&
                        s.X<=end.X && s.Y<=end.Y && s.Z<=end.Z)localRows[i/Row]=true;
                }
            }
            if(Ceiling>=0 && p.Z+span.Z>=lattice.Low.Z+lattice.Span.Z)
            {
                int first=Ceiling+Math.Max(0,t-Region.Top)*Region.Width;
                int last=Ceiling+Math.Min(Region.Height,b-Region.Top+1)*Region.Width;
                for(int i=first/Row;i<=Math.Min(Rows-1,last/Row);i++)localRows[i]=true;
            }
        }
        MarkBlock(start);
        if(retired.HasValue)MarkBlock(retired.Value);
        // Panel texels are emitters and never read incoming light.
        return localRows;
    }
}

internal sealed unsafe partial class ShadowDevice
{
    readonly Image localHistory=new(){Half=true},localTable=new(),localRays=new(){Half=true};
    LocalProbes? patches;
    LocalProbes.Job? pendingBlock;
    internal int LocalUpdates=>patches?.Published??0;
    internal int LocalCount=>patches?.Count??0;
    internal string LocalStatus=>$"{LocalCount} / {LocalUpdates}";
    internal string LocalReading(Vector3 world)
    {
        if(patches==null || Lattice==null)return "";
        var key=patches.Address(world-new Vector3(Lattice.MapOrigin,0));
        int id=patches.Find(key);
        return id<0?"Base SH9":$"SH9 block {id+1}   Age {patches.Age(id)} updates";
    }
    void FreeLocal()
    {
        DiscardImage(localTable);DiscardImage(localHistory);DiscardImage(localRays);
        patches=null;pendingBlock=null;
    }
    void EnsureLocal()
    {
        Unit(9);
        int n=LocalProbes.Side,f=LocalProbes.Face;
        Allocate(localHistory,n*9,LocalProbes.AtlasHeight,false);
        Allocate(localRays,n*f*6,n*n*f,false);
        Allocate(localTable,LocalProbes.DirectoryWidth,LocalProbes.DirectoryHeight,false);
    }
    void ResetLocal()
    {
        patches=null;pendingBlock=null;
        if(!Quality.Refine || Lattice==null || localTable.Id==0)return;
        patches=new(Lattice);
        Unit(9);
        Texels(localTable,localTable.W,localTable.H,new Vector4[localTable.W*localTable.H]);
    }
    // Large outdoor scenes have much longer ray paths. Preserve the
    // spatial lattice and reduce the angular cost for the local pass.
    int LocalFace=>Lattice!.Span.X>512 || Lattice.Span.Y>512?2:LocalProbes.Face;
    void BindLocal()
    {
        if(patches==null)return;
        VolumeBind(7,localHistory);
        VolumeBind(8,localTable);
        V3("blockOrigin",patches.Origin);V3("pitch",patches.Pitch);
        triple(V("detail"),LocalProbes.Side,LocalProbes.Slots,LocalFace);
        triple(V("directory"),LocalProbes.DirectoryWidth,LocalProbes.DirectoryHeight,16);
    }
    // One-shot diagnostic. These synchronous reads are disabled during play.
    internal Action<int,Vector4[],Vector4[]>? AuditBlock {get;set;}
    void Refine(GpuFrame data,ProbeSolids map)
    {
        if(patches==null || analyticPlane)return;
        patches.RequestScene(data,Lattice!,map.Region);
        if(patches.Pick() is not {} job)return;
        // Integrate full first-hit paths from real current surface lighting.
        // The coarse sweep retains its own immutable pose. No partial parent
        // row or stale direction can enter a newly published block.
        VolumeBind(7,null);VolumeBind(8,null);VolumeBind(12,null);
        if(job.Retire)
        {
            Unit(9);bindTexture(Texture,localTable.Id);
            Publish(job.Key,-1);
            patches.Complete(job);pendingBlock=job;
            return;
        }
        V3("blockCorner",patches.Corner(job.Key));
        int n=LocalProbes.Side;
        VolumeDraw(10,6*n*LocalFace,n*n*LocalFace,localRays);
        VolumeBind(12,localRays);
        number(V("stage"),11);
        int height=LocalProbes.Side*LocalProbes.Side;
        DrawProbe(0,job.Slot*height,localHistory.W,height,-1,localHistory);
        Unit(9);bindTexture(Texture,localTable.Id);
        void Publish(LocalProbes.Key k,int slot)
        {
            var entry=new Vector4(k.Index,slot+1);
            ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                (Texture,0,k.Hash%localTable.W,k.Hash/localTable.W,1,1,RGBA,Float,&entry);
        }
        if(job.Removed is {} old)Publish(old,-1);
        Publish(job.Key,job.Slot);
        patches.Complete(job);pendingBlock=job;
        if(AuditBlock is {} audit)
        {
            AuditBlock=null;
            audit(LocalFace,ReadLight(localRays,6*n*LocalFace,n*n*LocalFace),
                ReadLight(localHistory,localHistory.W,height,job.Slot*height));
        }
        VolumeBind(12,null);
    }
    // Return the finished neighborhood on the following exchange. Keep the
    // previous and next whole-field receivers coherent even mid-handoff.
    void ReceiveLocal(ProbeSolids map,int width,bool partial)
    {
        if(patches==null || pendingBlock is not {} job)return;
        var p=patches.Corner(job.Key);
        Vector3? old=!job.Retire && job.Removed is {} retired?patches.Corner(retired):null;
        // Admission and eviction also change the one-cell blend strip
        // in adjacent blocks. A refresh only changes its own sites.
        var halo=job.Changed?patches.Pitch:Vector3.Zero;
        var rows=map.LocalRows(p-halo,old-halo,8*patches.Pitch+2*halo);
        number(V("newBlock"),job.Changed?1:0);
        V3("updated",job.Key.Index);
        V3("retired",job.Removed?.Index??job.Key.Index);
        number(V("stage"),12);
        for(int y=0;y<map.Rows;)
        {
            if(!rows[y]){y++;continue;}
            int start=y++;
            while(y<map.Rows && rows[y])y++;
            DrawProbe(0,start,width,y-start,-1,incomingSites);
            int paired=returnFramesLeft>0?y:partial?Math.Min(receiveRow,y):0;
            if(paired>start)DrawProbe(0,start,width,paired-start,-1,nextIncoming);
        }
        number(V("stage"),9);
    }
}
