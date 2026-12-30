using System.IO.Compression;
using System.Numerics;
using StardewPBR;

internal static class ProbeVolumeChecks
{
    internal static void Layout(Action<bool,string> check)
    {
        int count=0,start=0;
        for(int l=0;l<ProbeVolume.Levels;l++)
        {
            var g=new ProbeVolume(l);
            check(g.Columns*g.Resolution==ProbeVolume.Width && g.Rows*g.Resolution==ProbeVolume.Height &&
                g.Layers*g.Pitch==32 && g.Start==start && g.End>g.Start,
                $"probe volume grid {l} fits a whole face per tile with adjoining ray intervals");
            start=g.End;
            count+=g.Columns*g.Rows*g.Layers;
        }
        check(count==4680 && start==32,"all probe layers cover a common 3D extent out to the trace limit");
        foreach(int pitch in new[]{8,16,22})
        {
            var box=new ProbeBox(new(16,48,-pitch),pitch,40,32,8);
            int end=0;
            for(int l=0;l<4;l++)
            {
                var grid=new ProbeVolume(l,box);
                check(grid.Columns*grid.Resolution==box.Width && grid.Rows*grid.Resolution==box.Height &&
                    grid.Layers*grid.Pitch==box.Z*box.Step && grid.Start==end && grid.Start<grid.End && grid.End==grid.Pitch &&
                    (l==0 || 2*grid.Start==grid.Pitch) &&
                    (l!=3 || grid.End==8*pitch),$"live grid {l} at pitch {pitch} keeps one physical box and contiguous rays");
                end=grid.End;
            }
        }
        var slice=new ProbeSlice(new(Vector3.Zero,8,32,24,8),4,0,1,0,ProbeImage.Surface,1);
        check(Enumerable.Range(0,6).Select(i=>(slice with {Face=i}).ImageIndex).SequenceEqual(new[]{4,0,1,3,2,5}) &&
            !(slice with {Level=1}).Valid && !(slice with {Face=-1}).Valid &&
            (slice with {Level=1,Mode=ProbeImage.Light}).Valid,
            "surface directions address the six signed axes of grid zero while angular images span all grids");
        var model=new MeshBuilder();
        for(int i=0;i<10;i++)model.Face(new(i,0,0),new(i,10,0),new(i,0,12));
        var shared=model.Finish();
        var tree=new ProbeVolume.Tree(new[]{new ModelInstance(shared,new(7,8,9)),
            new ModelInstance(shared,new(1000,1000,1000))},Reconstruction.Game,Vector3.Zero);
        var root=tree.Stream[0];
        check(tree.Triangles==10 && root.W==tree.Size && tree.Stream[2].W<tree.Size &&
            tree.Stream[(int)tree.Stream[2].W].W==tree.Size &&
            Math.Abs(root.X-7)<.001f && Math.Abs(root.Z-9*Reconstruction.Game.ZScale)<.001f,
            "probe traversal includes placed triangles once, skips remote instances and calibrates stored Z exactly once");
    }

    // A ceiling with no sprite pixels at its altitude. Rays can only
    // reach its underside by intersecting real triangles above the floor.
    internal static void InGame(ShadowDevice gpu,Scene field,GpuFrame packet,Func<bool,uint[]> draw,Action<bool,string> check,
        uint target,Func<uint,uint[]> read)
    {
        var (mode,look,land)=(gpu.Grids,gpu.Inspect,packet.Landscape);
        int foot=160+90*field.W;
        var pixel=packet.Data[foot];
        var lamp=packet.Fixtures[0];
        try
        {
            var roof=new MeshBuilder();
            roof.Quad(new(112,42,46),new(208,42,46),new(208,138,46),new(112,138,46));
            gpu.Grids=ProbeMode.Volume;
            gpu.Inspect=LightInspection.Bounce;
            packet.Fixtures[0]=new(new(160,90,22),new(1,.03f,.01f),72);
            var empty=draw(true);
            packet.Landscape=new[]{land[0],new ModelInstance(roof.Finish(),default)};
            int count=gpu.VolumePasses;
            var red=draw(true);
            check(!gpu.PendingLights && gpu.VolumePasses==count+4 && gpu.VolumeTraces>0,
                "four live XYZ intervals settle and cache their actual triangle hits");
            check((empty[foot]&0xffffff)==0 && (red[foot]&255)>(red[foot]>>8&255)+3,
                $"a hidden underside returns red light to the floor ({red[foot]:x8} vs {empty[foot]:x8})");
            var plan=gpu.CurrentGrid(field)!.Value;
            var slice=new ProbeSlice(plan,gpu.VolumePasses,0,1,4,ProbeImage.Light,8);
            int prior=gpu.VolumeTraces;
            uint[] Sample(ProbeSlice pick)
            {
                if(!gpu.DrawSlice(field,pick,target))throw new InvalidOperationException("No live slice.");
                var image=read(target);
                return Enumerable.Range(0,plan.Height).SelectMany(y=>image.AsSpan(y*field.W,plan.Width).ToArray()).ToArray();
            }
            var up=Sample(slice);
            check(up.Any(x=>(x&255)>(x>>8&255)+10) && up.Any(x=>(x&0xffffff)==0),
                "probe inspector shows a red underside and dark open rays on the upward face");
            var paths=Sample(slice with {Mode=ProbeImage.Paths});
            var down=Sample(slice with {Face=5,Mode=ProbeImage.Paths});
            check(paths.Distinct().Count()>=2 && !down.SequenceEqual(paths),
                "probe inspector distinguishes open paths from contacts and up from down");
            var surface=Sample(slice with {Mode=ProbeImage.Surface});
            var underside=Sample(slice with {Mode=ProbeImage.Surface,Face=5});
            check(surface.Any(x=>(x&255)>(x>>8&255)+10) && !surface.SequenceEqual(underside) &&
                surface.Select((x,i)=>x==surface[i/plan.Width/4*4*plan.Width+(i%plan.Width/4)*4]).All(same=>same),
                "the inspector reads the signed upward lighting integral once per grid cell");
            var coarse=Sample(slice with {Level=3,Layer=0,Face=5,Mode=ProbeImage.Paths});
            check(coarse.Length==up.Length && !gpu.DrawSlice(field,slice with {Level=3},target) &&
                !gpu.DrawSlice(field,slice with {Sweep=-1},target) && gpu.VolumeTraces==prior && gpu.VolumePasses==slice.Sweep,
                "probe inspection rejects stale or invalid slices without tracing or changing the lighting");
            CheckReadback(gpu,field,packet,draw,red,check);
            int traces=gpu.VolumeTraces;
            count=gpu.VolumePasses;
            packet.Fixtures[0]=packet.Fixtures[0] with {Color=new(.02f,1,.01f)};
            var green=draw(true);
            check(gpu.VolumeTraces==traces && gpu.VolumePasses==count+4 && (green[foot]>>8&255)>(green[foot]&255)+3,
                $"same cached underside relights in green without geometry work ({green[foot]:x8})");
            count=gpu.VolumePasses;
            packet.Data[foot]=pixel with {Position=new(160.5f,90.5f,64,3)};
            packet.Edit(true);
            var above=draw(true);
            packet.Data[foot]=pixel with {Position=new(160.5f,90.5f,4,3)};
            packet.Edit(true);
            var below=draw(true);
            check(gpu.VolumePasses==count && (below[foot]>>8&255)>(above[foot]>>8&255)+3,
                $"two actors at the same XY sample different heights without baking ({above[foot]:x8}, {below[foot]:x8})");
            packet.Data[foot]=pixel;
            packet.Edit(true);
            packet.Fixtures.Clear();
            check((draw(true)[foot]&0xffffff)==0,"removing the only source clears volume light");
            WallSweep(gpu,field,packet,draw,check);
        }
        finally
        {
            packet.Fixtures.Clear();packet.Fixtures.Add(lamp);
            packet.Data[foot]=pixel;packet.Edit(true);
            packet.Landscape=land;
            gpu.Grids=mode;gpu.Inspect=look;
        }
    }

    static string[] Capture(ShadowDevice gpu,Scene field,Func<bool,uint[]> draw,out uint[] colors)
    {
        var path=Path.Combine(Path.GetTempPath(),"pbr-live-"+Guid.NewGuid().ToString("N"));
        var done=new TaskCompletionSource<string>();
        try
        {
            gpu.Atlas=new(path,field,null,s=>done.TrySetResult(s),Live:true);
            colors=draw(true);
            if(!done.Task.Wait(30000) || !done.Task.Result.StartsWith("Saved probe atlas ",StringComparison.Ordinal))
                throw new InvalidOperationException(done.Task.IsCompleted?done.Task.Result:"Live probe export timed out");
            var file=File.ReadAllText(Directory.GetFiles(path,"*.html").Single());
            const string marker="const packets=[";
            int a=file.IndexOf(marker,StringComparison.Ordinal)+marker.Length;
            int b=file.IndexOf("];",a,StringComparison.Ordinal);
            return file[a..b].Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        }
        finally
        {
            if(Directory.Exists(path))Directory.Delete(path,true);
        }
    }

    // A real, zero-thickness wall. Sweep it across all three handoffs as
    // seen from grid zero. Even corner rays must change band at exactly
    // the same axial depth. Use a second probe looking away as a control.
    static void WallSweep(ShadowDevice gpu,Scene field,GpuFrame packet,Func<bool,uint[]> draw,Action<bool,string> check)
    {
        var box=ProbeBox.Place(packet,null);
        int column=box.X/2;
        float seam=box.Corner.X+(column+.5f)*box.Step;
        packet.Fixtures.Add(new(new(seam-12,90,22),new(1,.02f,.01f),96));
        foreach(float delta in new[]{-.25f,0f,.25f})
        {
            float x=seam+delta;
            var wall=new MeshBuilder();
            wall.Quad(new(x,-128,-256),new(x,384,-256),new(x,384,256),new(x,-128,256));
            packet.Landscape=new[]{new ModelInstance(wall.Finish(),default)};
            draw(true);
            var packets=Capture(gpu,field,draw,out _);
            int stride=box.Width*box.Height*box.Z*4;
            var pixels=Decode(packets[1],stride); // +X
            int held=0,lit=0,clear=0;
            for(int boundary=0;boundary<3;boundary++)
            {
                int cx=column-(1<<boundary);
                float expected=(box.Step<<boundary)+delta;
                for(int j=0;j<4;j++)for(int i=0;i<4;i++)
                {
                    int at=4*(cx*4+i+box.Width*(box.Height*2+box.Y*2+j));
                    float u=(i+.5f)*.5f-1,v=(j+.5f)*.5f-1;
                    float range=expected*MathF.Sqrt(1+u*u+v*v);
                    bool local=pixels[stride+at+3]!=(Half)0;
                    if(Math.Abs(Math.Abs((float)pixels[at+3])-range)<.05f &&
                        local==(expected<box.Step) && pixels[2*stride+at+3]==(Half)0 &&
                        pixels[3*stride+at+3]!=(Half)0)held++;
                    if((float)pixels[2*stride+at]>.01f)lit++;
                    int away=at+16*(column+1-cx);
                    if(pixels[away+3]==(Half)0 && pixels[2*stride+away+3]==(Half)1)clear++;
                }
            }
            check(held==48 && clear==48 && lit>0,
                $"thin wall offset {delta} across three axial splits blocks {held}/48, red {lit}, open {clear}/48");
        }
    }

    static Half[] Decode(string packet,int span)
    {
        using var input=new MemoryStream(Convert.FromBase64String(packet.Trim('"')));
        using var gzip=new GZipStream(input,CompressionMode.Decompress);
        var samples=new Half[4*span];
        gzip.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(samples.AsSpan()));
        if(gzip.ReadByte()!=-1)throw new InvalidDataException("Unexpected probe channels");
        return samples;
    }

    static void CheckReadback(ShadowDevice gpu,Scene field,GpuFrame packet,Func<bool,uint[]> draw,
        uint[] expected,Action<bool,string> check)
    {
        var box=ProbeBox.Place(packet,null);
        var packets=Capture(gpu,field,draw,out var atCapture);
        check(packets.Length==24 && expected.SequenceEqual(atCapture) && expected.SequenceEqual(draw(true)),
            "a live readback preserves shading and includes every GPU face");
        int hits=0,red=0,reused=0,resolved=0;
        bool consistent=true;
        for(int level=0;level<4;level++)
        for(int face=0;face<6;face++)
        {
            int span=(box.Z>>level)*box.Height*box.Width*4;
            var px=Decode(packets[6*level+face],span);
            for(int i=0;i<span;i+=4*13)
            {
                float trans=(float)px[2*span+i+3];
                float reference=(float)px[3*span+i+3];
                consistent&=trans==(reference==0?1:0);
                if(reference<0)reused++;
                if(reference>0 && px[span+i+3]==(Half)0)resolved++;
                for(int c=0;c<3;c++)
                {
                    if(level==0)consistent&=px[3*span+i+c]==px[i+c];
                    if(reference>=0)consistent&=Math.Abs((float)px[3*span+i+c]-(float)px[2*span+i+c])<.003f;
                }
                if(px[span+i+3]==(Half)0)
                {
                    if(level==3)consistent&=trans==1;
                    continue;
                }
                hits++;
                if((float)px[span+i]>.01f)red++;
                consistent&=trans==0;
                for(int c=0;c<3;c++)
                    consistent&=Math.Abs((float)px[span+i+c]-(float)px[2*span+i+c])<.003f;
            }
        }
        check(reused>0 && resolved>0,
            $"both matching parent links ({reused}) and disocclusion repairs ({resolved}) feed the live volume");
        check(consistent && hits>100 && red>10,
            $"actual GPU texels stop at opaque hits and match independent interval color ({hits} hits, {red} red)");
    }

    // Use the production export, then decode the exact packets the viewer
    // sees. A lone floor has an analytic intersection at every height.
    internal static void Hardware(ShadowDevice gpu,Scene field,Func<bool,uint[]> draw,Action<bool,string> check)
    {
        var path=Path.Combine(Path.GetTempPath(),"pbr-atlas-"+Guid.NewGuid().ToString("N"));
        var done=new TaskCompletionSource<string>();
        try
        {
            gpu.Atlas=new(path,field,new Vector3(160,92,0),s=>done.TrySetResult(s));
            var first=draw(true);
            if(!done.Task.Wait(30000))throw new TimeoutException("GPU probe export timed out");
            if(!done.Task.Result.StartsWith("Saved probe atlas ",StringComparison.Ordinal))
                throw new InvalidOperationException(done.Task.Result);
            var file=File.ReadAllText(Directory.GetFiles(path,"*.html").Single());
            const string marker="const packets=[";
            int a=file.IndexOf(marker,StringComparison.Ordinal)+marker.Length;
            int b=file.IndexOf("];",a,StringComparison.Ordinal);
            var packets=file[a..b].Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
            check(packets.Length==24 && first.SequenceEqual(draw(true)),
                "static probe export writes six faces per level and leaves gameplay shading unchanged");
            bool upward=true,downward=true,interval=true,lit=false;
            for(int level=0;level<4;level++)
            {
                var g=new ProbeVolume(level);
                for(int face=4;face<=5;face++)
                {
                    int span=g.Layers*ProbeVolume.Height*ProbeVolume.Width*4;
                    var px=Decode(packets[6*level+face],span);
                    for(int z=0;z<g.Layers;z++)
                    {
                        int q=g.Resolution,x=ProbeVolume.Width/2+q/2,y=z*ProbeVolume.Height+ProbeVolume.Height/2+q/2;
                        int at=4*(x+y*ProbeVolume.Width);
                        float d=(float)px[at+3],band=(float)px[at+span+3],open=(float)px[at+2*span+3];
                        if(face==4){upward&=d==0 && band==0 && open==1;continue;}
                        float expected=g.Center(Vector3.Zero,0,0,z).Z*MathF.Sqrt(1+2f/(q*q));
                        downward&=Math.Abs(d-expected)<.025f;
                        float axial=g.Center(Vector3.Zero,0,0,z).Z;
                        interval&=axial>=g.Start && axial<g.End
                            ?band==d && open==0 && px[at]==px[at+2*span]:band==0;
                        lit|=(float)px[at]>.001f;
                    }
                }
            }
            check(upward && downward && lit,"six-face export distinguishes open sky from a lit floor across 15 physical Z slices");
            check(interval,"a local hit stops parent light and an out-of-band floor leaves the segment empty");
        }
        finally
        {
            if(Directory.Exists(path))Directory.Delete(path,true);
        }
    }
}
