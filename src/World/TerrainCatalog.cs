using System.IO.Compression;
using System.Numerics;
using static StardewPBR.Terrain;

namespace StardewPBR;

// Position buffers are authored offline. A placement can select triangles,
// never supply new vertex positions for a structural sprite.
internal static class TerrainCatalog
{
    internal const int Version=3;
    // These are physical parts of the straight stone shelf. Neither
    // occupies a texel in the front view, so keep them out of the grid.
    internal const string Flank="stoneFlank";
    internal static IEnumerable<SpriteKey> Flanks()
    {
        foreach(int dir in new[]{-1,1})
        {
            yield return new(Flank,dir*SpriteTile.Rise);
            for(int length=CliffSpan.Min;length<=CliffSpan.Max;length++)
                yield return new(Flank,dir*(int)CliffSpan.Rise(length));
        }
    }
    // A cutout needs a grid of selectable index pairs. An uninterrupted
    // tile still uses the two triangles of the ordinary square.
    internal static readonly SpriteKey FloorGrid=new("terrain",0);
    internal static IEnumerable<SpriteKey> Registered()
    {
        yield return new(CliffSpan.Turn,346);
        yield return new(CliffSpan.Turn,396);
        yield return new(CliffSpan.Turn,440);
        yield return new(CliffSpan.Turn,465);
        foreach(int dx in new[]{-1,1})
        for(int step=0;step<=CliffSpan.MaxStep;step++)
        for(int row=0;row<=step+1;row++)yield return CliffSpan.TurnBody(dx,step,row);
        foreach(int dx in new[]{-1,1})
        for(int step=1;step<=CliffSpan.MaxStep;step++)
        for(int row=0;row<step;row++)yield return CliffSpan.TurnStart(dx,step,row);
        for(int length=CliffSpan.Min;length<=CliffSpan.Max;length++)
        for(int row=0;row<=length;row++)
        {
            if(row<length)
            {
                yield return new(CliffSpan.UpWest,length*CliffSpan.Stride+row);
                yield return new(CliffSpan.UpEast,length*CliffSpan.Stride+row);
                yield return new(CliffSpan.LeftEnd,length*CliffSpan.Stride+row);
                yield return new(CliffSpan.RightEnd,length*CliffSpan.Stride+row);
            }
            yield return CliffSpan.Side(-1,length,row);
            yield return CliffSpan.Side(1,length,row);
        }
        foreach(string side in new[]{TrackBeds.West,TrackBeds.East})
        for(int i=-1;i<=TrackBeds.Stages;i++)yield return new(side,i);
        foreach(string family in new[]{"outdoorsTileSheet","outdoorsTileSheet2","town"})
        for(int id=0;id<4096;id++)
        {
            var key=new SpriteKey(family,id);
            if(SpriteTile.Profile(key).Kind!=ReliefKind.Floor)yield return key;
            if(CliffSpan.ThroughKey(key) is { } through)yield return through;
            if(DoubleCourse.Infill(key) is { } middle)yield return middle;
        }
    }

    static readonly Lazy<Dictionary<SpriteKey,SpriteTile.Piece>> models=new(Read);
    internal static SpriteTile.Piece Body(SpriteKey key)=>models.Value.TryGetValue(key,out var body)
        ?body:throw new InvalidDataException($"Missing terrain asset {key}. Run TerrainBake.");

    static Dictionary<SpriteKey,SpriteTile.Piece> Read()
    {
        using var stream=typeof(TerrainCatalog).Assembly.GetManifestResourceStream("StardewPBR.TerrainModels")
            ??throw new InvalidDataException("Missing terrain catalog");
        using var archive=new GZipStream(stream,CompressionMode.Decompress);
        using var file=new BinaryReader(archive);
        if(file.ReadInt32()!=Version || file.ReadInt32()!=SpriteTile.Rise)
            throw new InvalidDataException("Terrain asset version mismatch. Run TerrainBake.");
        int count=file.ReadInt32();
        var parts=new Dictionary<SpriteKey,SpriteTile.Piece>();
        for(int k=0;k<count;k++)
        {
            var key=new SpriteKey(file.ReadString(),file.ReadInt32());
            int length=file.ReadInt32();
            if(length is <4 or >1024)throw new InvalidDataException(key.ToString());
            var vertices=new Vector3[length];
            for(int j=0;j<length;j++)vertices[j]=new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
            bool flank=key.Family==Flank;
            var indices=new int[flank?6:256*6];
            for(int j=0;j<indices.Length;j++)indices[j]=file.ReadUInt16();
            if(flank)
            {
                var normal=Math.Sign(key.Id)*Vector3.UnitX;
                Vector3 Corner(int j)=>vertices[indices[j]];
                SpriteTile.Panel panel=new(Corner(0),Corner(1),Corner(2),Corner(5),normal,true);
                parts.Add(key,new(new(vertices,indices),new[]{panel}));
                continue;
            }
            var panels=new SpriteTile.Panel[256];
            var cells=new BankCell[256];
            for(int i=0;i<256;i++)
            {
                Vector3 V(int j)=>vertices[indices[6*i+j]];
                if(indices[6*i]!=indices[6*i+3] || indices[6*i+2]!=indices[6*i+4])
                    throw new InvalidDataException($"Invalid terrain diagonal for {key} at {i}");
                var cell=cells[i]=new(V(0).Z,V(1).Z,V(2).Z,V(5).Z);
                bool side=Math.Min(Math.Abs(cell.B-cell.A),Math.Abs(cell.C-cell.D))>4;
                panels[i]=new(V(0),V(1),V(2),V(5),cell.Normal,side);
            }
            parts.Add(key,new(new(vertices,indices),panels,cells));
        }
        return parts;
    }
}
