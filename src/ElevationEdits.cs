using System.Text.Json;

namespace StardewPBR;

internal readonly record struct HeightPin(int X,int Y,float Height);
internal readonly record struct CliffEdge(int X,int Y,bool AlongX)
{
    internal (int X,int Y) Next=>(X+(AlongX?1:0),Y+(AlongX?0:1));
    internal (int X,int Y) Across=>(X-(AlongX?0:1),Y-(AlongX?1:0));

    // Snap a freehand stroke to connected quarter-tile boundaries. Repeated
    // points and reversed strokes produce the same undirected edges.
    internal static IEnumerable<CliffEdge> Trace((int X,int Y) start,(int X,int Y) end)
    {
        if(start.X>end.X || start.X==end.X && start.Y>end.Y)(start,end)=(end,start);
        int dx=Math.Abs(end.X-start.X),dy=Math.Abs(end.Y-start.Y);
        int sx=Math.Sign(end.X-start.X),sy=Math.Sign(end.Y-start.Y);
        int x=start.X,y=start.Y,ix=0,iy=0;
        while(ix<dx || iy<dy)
        {
            if(iy==dy || ix<dx && (2*ix+1)*dy<=(2*iy+1)*dx)
            {
                yield return new(Math.Min(x,x+sx),y,true);
                x+=sx;
                ix++;
            }
            else
            {
                yield return new(x,Math.Min(y,y+sy),false);
                y+=sy;
                iy++;
            }
        }
    }
}

internal sealed record ElevationEdits(HeightPin[] Pins,CliffEdge[] Edges)
{
    internal const int Cell=4;
    internal const float Lowest=-24,Highest=144;
    internal static readonly ElevationEdits Empty=new(Array.Empty<HeightPin>(),Array.Empty<CliffEdge>());
    internal bool HasEdits=>Pins.Length!=0 || Edges.Length!=0;
}

internal sealed class ElevationFiles
{
    readonly string root;
    internal ElevationFiles(string root)=>this.root=root;
    static readonly JsonSerializerOptions Json=new(){WriteIndented=true};

    string PathFor(string save,string location)=>Path.Combine(root,Uri.EscapeDataString(save),
        Uri.EscapeDataString(location)+".json");

    internal ElevationEdits Read(string save,string location)
    {
        var path=PathFor(save,location);
        if(!File.Exists(path))return ElevationEdits.Empty;
        var data=JsonSerializer.Deserialize<ElevationEdits>(File.ReadAllText(path));
        if(data?.Pins==null || data.Edges==null ||
            data.Pins.Any(p=>!float.IsFinite(p.Height) || p.Height<ElevationEdits.Lowest || p.Height>ElevationEdits.Highest))
            throw new InvalidDataException("An elevation edit file contains an invalid height or is missing its pins or edges.");
        return data;
    }

    internal void Write(string save,string location,ElevationEdits edits)
    {
        var path=PathFor(save,location);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temporary,JsonSerializer.Serialize(edits,Json));
            File.Move(temporary,path,true);
        }
        finally {if(File.Exists(temporary))File.Delete(temporary);}
    }
}
