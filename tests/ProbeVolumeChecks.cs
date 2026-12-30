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
        check(count==4680 && start==128,"all probe layers cover a common 3D extent out to the trace limit");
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
                    using var input=new MemoryStream(Convert.FromBase64String(packets[6*level+face].Trim('"')));
                    using var gzip=new GZipStream(input,CompressionMode.Decompress);
                    int span=g.Layers*ProbeVolume.Height*ProbeVolume.Width*4;
                    var raw=new byte[3*span*2];
                    gzip.ReadExactly(raw);
                    var px=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Half>(raw.AsSpan());
                    for(int z=0;z<g.Layers;z++)
                    {
                        int q=g.Resolution,x=ProbeVolume.Width/2+q/2,y=z*ProbeVolume.Height+ProbeVolume.Height/2+q/2;
                        int at=4*(x+y*ProbeVolume.Width);
                        float d=(float)px[at+3],band=(float)px[at+span+3],open=(float)px[at+2*span+3];
                        if(face==4){upward&=d==0 && band==0 && open==1;continue;}
                        float expected=g.Center(Vector3.Zero,0,0,z).Z*MathF.Sqrt(1+2f/(q*q));
                        downward&=Math.Abs(d-expected)<.025f;
                        interval&=expected>=g.Start && expected<g.End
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
