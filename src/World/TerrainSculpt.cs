using System.Numerics;
using System.Text.Json;

namespace StardewPBR;

// Sprite-local authoring data. The Atlas bakes the interior and common
// boundaries once. Map assembly only selects rigid, immutable instances.
// Heights are displacements from the native profile, in stored Z units.
// A corner belongs to one junction, never to either incident edge.
internal sealed record TerrainSculpt(int Version,Dictionary<string,TerrainSculpt.Interior> Tiles,
    TerrainSculpt.Border[] Edges,TerrainSculpt.Junction[] Corners)
{
    internal sealed record Interior(string Labels,float[] Levels,float[] Relief,float[] Heights,string? Bevel=null);
    internal sealed record Border(string[] Members,float[] Heights);
    internal sealed record Junction(string[] Members,float Height);
    internal static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    internal static readonly TerrainSculpt Empty=new(1,new(),Array.Empty<Border>(),Array.Empty<Junction>());

    // 0..3 are N E S W, with increasing source X or Y. Junctions are
    // NW NE SE SW. Opposite edges have the same sample order.
    internal static int Point(int side,int i)=>side switch {0=>i,1=>16+17*i,2=>272+i,_=>17*i};
    static readonly int[] corner={0,16,288,272};

    internal Dictionary<SpriteKey,SpriteTile.Piece> Compile()
    {
        if(Version!=1 || Tiles==null || Edges==null || Corners==null)throw new InvalidDataException("Invalid mesh library");
        var grids=new Dictionary<SpriteKey,float[]>();
        var sides=new HashSet<string>();
        var ends=new HashSet<string>();
        static void Check(float[] a,int n)
        {
            if(a==null || a.Length!=n || a.Any(v=>!float.IsFinite(v) || Math.Abs(v)>128))
                throw new InvalidDataException("Invalid elevation samples");
        }
        float[] Grid(string name)
        {
            int i=name.IndexOf('#');
            if(i<1 || !int.TryParse(name[(i+1)..],out int id) || (uint)id>=4096 ||
                name!=$"{name[..i]}#{id}")
                throw new InvalidDataException("Invalid sprite name");
            var key=new SpriteKey(name[..i],id);
            if(!SpriteTile.CanAssign(key))throw new InvalidDataException("Expected a terrain sprite");
            if(!grids.TryGetValue(key,out var z))grids[key]=z=new float[289];
            return z;
        }
        (float[] Grid,int Side) Slot(string member,HashSet<string> used)
        {
            if(string.IsNullOrEmpty(member) || member.Length<4 || member[^2]!='/' ||
                member[^1] is <'0' or >'3' || !used.Add(member))throw new InvalidDataException("Invalid or duplicate contact");
            return (Grid(member[..^2]),member[^1]-'0');
        }
        foreach(var (name,tile) in Tiles)
        {
            if(tile?.Labels?.Length!=256 || tile.Labels.Any(c=>c is <'0' or >'6'))throw new InvalidDataException("Invalid material grid");
            if(tile.Bevel!=null && (tile.Bevel.Length!=256 || tile.Bevel.Any(c=>c is <'0' or >'4')))
                throw new InvalidDataException("Invalid silhouette");
            Check(tile.Levels,5);
            Check(tile.Relief,225);
            Check(tile.Heights,225);
            var z=Grid(name);
            for(int i=0;i<225;i++)z[18+i%15+17*(i/15)]=tile.Heights[i];
        }
        foreach(var edge in Edges)
        {
            if(edge?.Members is not {Length:>0})throw new InvalidDataException("Missing edge");
            Check(edge.Heights,15);
            foreach(var name in edge.Members)
            {
                var (z,side)=Slot(name,sides);
                for(int i=1;i<16;i++)z[Point(side,i)]=edge.Heights[i-1];
            }
        }
        foreach(var end in Corners)
        {
            if(end?.Members is not {Length:>0} || !float.IsFinite(end.Height) || Math.Abs(end.Height)>128)
                throw new InvalidDataException("Invalid corner");
            foreach(var name in end.Members)
            {
                var (z,side)=Slot(name,ends);
                z[corner[side]]=end.Height;
            }
        }
        return grids.ToDictionary(pair=>pair.Key,pair=>Sculpt(
            TerrainCatalog.Body(SpriteTile.NativeRole(pair.Key)==TerrainRole.Ground?TerrainCatalog.FloorGrid:pair.Key),
            pair.Value,Tiles.GetValueOrDefault($"{pair.Key.Family}#{pair.Key.Id}")));
    }

    internal static SpriteTile.Piece Sculpt(SpriteTile.Piece original,float[] delta,Interior? paint)
    {
        // Several independent vertices can project to the same brush
        // sample. Move each along the ray and keep the baked topology.
        var vertices=(Vector3[])original.Model.Vertices.Clone();
        var indices=original.Model.Indices;
        for(int i=0;i<vertices.Length;i++)
        {
            var v=vertices[i];
            int x=(int)MathF.Round(v.X),y=(int)MathF.Round(v.Y-v.Z);
            float shift=delta[y*17+x];
            vertices[i]=v+new Vector3(0,shift,shift);
        }
        var cells=new Terrain.BankCell[256];
        var panels=new SpriteTile.Panel[256];
        for(int i=0;i<256;i++)
        {
            int k=6*i;
            var a=vertices[indices[k]];var b=vertices[indices[k+1]];
            var c=vertices[indices[k+2]];var d=vertices[indices[k+5]];
            var cell=cells[i]=new(a.Z,b.Z,c.Z,d.Z);
            panels[i]=new(a,b,c,d,cell.Normal,original.Panels[i].RockSide);
        }
        return new(new(vertices,indices),panels,cells){Labels=paint?.Labels??original.Labels,Bevel=paint?.Bevel??original.Bevel};
    }
}

// Snapshots are replaced only after validating all members. Existing scenes
// retain the prior library until their replacement has been built.
internal sealed class SculptStore
{
    internal static string DefaultPath=>Path.ChangeExtension(SpriteAssignments.DefaultPath,"meshes.json");
    internal readonly string FilePath;
    internal TerrainSculpt Book {get;private set;}=TerrainSculpt.Empty;
    internal string Version {get;private set;}="";
    internal IReadOnlyDictionary<SpriteKey,SpriteTile.Piece> Models {get;private set;}=new Dictionary<SpriteKey,SpriteTile.Piece>();
    internal SculptStore(string path)=>FilePath=path;
    (long,long)? stamp;

    internal bool Refresh(bool force=false)
    {
        var file=new FileInfo(FilePath);
        var next=file.Exists?(file.LastWriteTimeUtc.Ticks,file.Length):(0L,0L);
        if(!force && next==stamp)return false;
        if(next.Item2>8388608)throw new InvalidDataException("Oversized mesh library");
        byte[] data=file.Exists?File.ReadAllBytes(FilePath):Array.Empty<byte>();
        string version=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));
        if(Version==version){stamp=next;return false;}
        var book=!file.Exists?TerrainSculpt.Empty:JsonSerializer.Deserialize<TerrainSculpt>(data,TerrainSculpt.Json)
            ??throw new InvalidDataException("Missing mesh library");
        var models=book.Compile();
        bool changed=Models.Count!=0 || models.Count!=0;
        Models=models;Book=book;Version=version;stamp=next;
        return changed;
    }
}
