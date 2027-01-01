using System.IO.Compression;
using System.Numerics;
using static StardewPBR.Terrain;

namespace StardewPBR;

// Position buffers are authored offline. A placement can select triangles,
// never supply new vertex positions for a structural sprite.
internal static class TerrainCatalog
{
    internal const int Version=6;
    // A cutout needs a grid of selectable index pairs. An uninterrupted
    // tile still uses the two triangles of the ordinary square.
    internal static readonly SpriteKey FloorGrid=new("terrain",0);
    internal static IEnumerable<SpriteKey> Registered()
    {
        for(int length=CliffSpan.Min;length<=CliffSpan.Max;length++)
        for(int stage=0;stage<=CliffSpan.SaddleCount(length);stage++)
        {
            yield return CliffSpan.Saddle(-1,length,stage);
            yield return CliffSpan.Saddle(1,length,stage);
        }
        yield return new(CliffSpan.Turn,346);
        yield return new(CliffSpan.Turn,396);
        for(int length=CliffSpan.Min;length<=CliffSpan.Max;length++)
        for(int row=0;row<=length+2;row++)
        {
            if(row<length)
            {
                yield return CliffSpan.Approach(-1,length,row);
                yield return CliffSpan.Approach(1,length,row);
                yield return new(CliffSpan.UpWest,length*CliffSpan.Stride+row);
                yield return new(CliffSpan.UpEast,length*CliffSpan.Stride+row);
            }
            yield return CliffSpan.Side(-1,length,row);
            yield return CliffSpan.Side(1,length,row);
        }
        foreach(string side in new[]{TrackBeds.West,TrackBeds.East})
        for(int i=-1;i<=TrackBeds.Stages;i++)yield return new(side,i);
        yield return new(LowCourse.Cap,441);
        yield return new(LowCourse.Cap,444);
        yield return new(LowCourse.Cap,445);
        yield return new(LowCourse.Cap,446);
        foreach(string family in new[]{"outdoorsTileSheet","outdoorsTileSheet2","town","island_tilesheet_1"})
        for(int id=0;id<4096;id++)
        {
            var key=new SpriteKey(family,id);
            if(SpriteTile.Profile(key).Kind!=ReliefKind.Floor)yield return key;
            if(LowCourse.Is(key))continue;
            if(SpriteTile.Profile(key) is (ReliefKind.Face or ReliefKind.Cap,var row) && family is "outdoorsTileSheet" or "outdoorsTileSheet2")
            {
                if(row==3)yield return CliffSpan.BaseKey(key);
                if(family=="outdoorsTileSheet" && id is 441 or 444)
                    yield return DiagonalCourse.Part(DiagonalCourse.Cap,key,id==444?-1:1);
                int direction=DiagonalCourse.Direction(key);
                if(direction!=0)
                {
                    yield return DiagonalCourse.Part(DiagonalCourse.Cap,key,direction);
                    if(row==0)yield return new(CliffSpan.Shoulder,id);
                }
                foreach(int d in new[]{-1,1})
                {
                    if(row is 0 or 3)yield return DiagonalCourse.Incline(row==0?DiagonalCourse.Cap:DiagonalCourse.Toe,key,d);
                    yield return DiagonalCourse.Part(DiagonalCourse.Stone,key,d);
                    yield return DiagonalCourse.Part(DiagonalCourse.Toe,key,d);
                    if(row==3)yield return DiagonalCourse.Part(DiagonalCourse.Sill,key,d);
                }
                if(family=="outdoorsTileSheet" && id is 342 or 368)
                    yield return DiagonalCourse.Pair(DiagonalCourse.Cap,key,3);
                yield return DiagonalCourse.Pair(DiagonalCourse.Stone,key,DiagonalCourse.Straight);
                yield return DiagonalCourse.Pair(DiagonalCourse.Toe,key,DiagonalCourse.HighToe);
                yield return DiagonalCourse.Pair(DiagonalCourse.Toe,key,DiagonalCourse.LowToe);
                for(int half=1;half<=2;half++)
                {
                    if(family=="outdoorsTileSheet" && id==(half==1?368:342))
                        yield return DiagonalCourse.Pair(DiagonalCourse.Cap,key,half);
                    yield return DiagonalCourse.Pair(DiagonalCourse.Stone,key,half);
                    yield return DiagonalCourse.Pair(DiagonalCourse.Toe,key,half);
                }
                int first=row==0?CliffSpan.Min:row==3?1:2;
                int last=row==0?CliffSpan.Max:row==3?2:CliffSpan.Max-1;
                for(int n=first;n<=last;n++)
                {
                    yield return CliffSpan.EndKey(-1,key,n);
                    yield return CliffSpan.EndKey(1,key,n);
                }
            }
            if(SpriteTile.Rim(key))
            {
                if(CliffBoundary.CanSweep(key))
                    foreach(int rise in new[]{LowCourse.Rise,SpriteTile.Rise,SpriteTile.Rise*2})
                        yield return SpriteTile.Across(key,rise);
                yield return new(SpriteTile.TallRim,key.Id);
                yield return CliffSpan.RimKey(2,key.Id);
                for(int n=CliffSpan.Min;n<=CliffSpan.Max;n++)yield return CliffSpan.RimKey(n,key.Id);
            }
            if(CliffSpan.ThroughKey(key) is { } through)yield return through;
            if(DoubleCourse.Infill(key) is { } middle)yield return middle;
        }
    }

    // Companion faces are in model space. They have no screen texel
    // address, so an alpha test cannot delete the unseen back of a rim.
    internal readonly record struct ReturnFace(Vector3 A,Vector3 B,Vector3 C,Vector3 D,bool Floor)
    {
        internal Vector3 Normal=>Vector3.Normalize(Vector3.Cross(C-A,D-B));
    }
    static readonly Dictionary<SpriteKey,ReturnFace[]> returns=new();
    internal static ReturnFace[] Returns(SpriteKey key)
    {
        _=models.Value;
        return returns.GetValueOrDefault(key)??Array.Empty<ReturnFace>();
    }
    // A rigid return can expose an upper support above a lower bed at
    // the same projected edge. Only the actual upper rail is load bearing.
    internal static bool UpperRail(SpriteTile tile,int dx,int dy,int u)
    {
        float z=tile.Maximum;
        int x=dx==0?u:dx>0?16:0;
        int y=dy==0?u:dy>0?16:0;
        Vector3 a=new(x,y+z,z),b=new(x+Math.Abs(dy),y+Math.Abs(dx)+z,z);
        foreach(var f in Returns(tile.Key))
            if(!f.Floor && (f.C==a && f.D==b || f.C==b && f.D==a))return true;
        return false;
    }

    static readonly Dictionary<SpriteKey,SpriteKey> sections=new();
    static readonly Lazy<Dictionary<SpriteKey,Lazy<SpriteTile.Piece>>> models=new(Read);
    internal static SpriteTile.Piece Body(SpriteKey key)=>models.Value.TryGetValue(key,out var body)
        ?body.Value:throw new InvalidDataException($"Missing terrain asset {key}. Run TerrainBake.");

    internal static SpriteTile? SectionAsset(SpriteKey address)
    {
        _=models.Value;
        return sections.TryGetValue(address,out var model)?SpriteTile.Get(model):null;
    }

    static Dictionary<SpriteKey,Lazy<SpriteTile.Piece>> Read()
    {
        using var stream=typeof(TerrainCatalog).Assembly.GetManifestResourceStream("StardewPBR.TerrainModels")
            ??throw new InvalidDataException("Missing terrain catalog");
        using var archive=new GZipStream(stream,CompressionMode.Decompress);
        using var file=new BinaryReader(archive);
        if(file.ReadInt32()!=Version || file.ReadInt32()!=SpriteTile.Rise)
            throw new InvalidDataException("Terrain asset version mismatch. Run TerrainBake.");
        int count=file.ReadInt32();
        var vertices=new List<byte[]>();
        var triangles=new List<byte[]>();
        byte[] Buffer(List<byte[]> pool,int size)
        {
            int id=file.ReadInt32();
            if(id==pool.Count)pool.Add(file.ReadBytes(size));
            if((uint)id>=pool.Count || pool[id].Length!=size)throw new InvalidDataException("Invalid terrain buffer");
            return pool[id];
        }
        var parts=new Dictionary<SpriteKey,Lazy<SpriteTile.Piece>>();
        for(int k=0;k<count;k++)
        {
            var key=new SpriteKey(file.ReadString(),file.ReadInt32());
            int length=file.ReadInt32();
            if(length is <4 or >1024)throw new InvalidDataException(key.ToString());
            var points=Buffer(vertices,length*12);
            var faces=Buffer(triangles,256*6*2);
            parts.Add(key,new(()=>Decode(points,faces,key)));
        }
        int aliases=file.ReadInt32();
        for(int i=0;i<aliases;i++)
            sections.Add(new(file.ReadString(),file.ReadInt32()),new(Section.Body,file.ReadInt32()));
        int sides=file.ReadInt32();
        Vector3 ReadPoint()=>new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
        for(int i=0;i<sides;i++)
        {
            var key=new SpriteKey(file.ReadString(),file.ReadInt32());
            var planes=new ReturnFace[file.ReadUInt16()];
            for(int j=0;j<planes.Length;j++)
                planes[j]=new(ReadPoint(),ReadPoint(),ReadPoint(),ReadPoint(),file.ReadBoolean());
            returns.Add(key,planes);
        }
        return parts;
    }

    static SpriteTile.Piece Decode(byte[] points,byte[] faces,SpriteKey key)
    {
        using var v=new BinaryReader(new MemoryStream(points,false));
        using var f=new BinaryReader(new MemoryStream(faces,false));
        var vertices=new Vector3[points.Length/12];
        for(int j=0;j<vertices.Length;j++)vertices[j]=new(v.ReadSingle(),v.ReadSingle(),v.ReadSingle());
        var indices=new int[256*6];
        for(int j=0;j<indices.Length;j++)indices[j]=f.ReadUInt16();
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
        return new(new(vertices,indices),panels,cells);
    }
}
