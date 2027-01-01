using System.Collections.Concurrent;
using System.Numerics;
using static StardewPBR.Terrain;

namespace StardewPBR;

// A layer chooses which asset is exposed. It never changes the asset's shape.
// The capture has already normalized seasonal names and checked atlas widths.
internal readonly record struct SpriteKey(string Family,int Id);
internal enum ReliefKind : byte { Floor, Face, Cap, EastHigh, WestHigh, SouthHigh, Flight }

internal sealed partial class SpriteTile
{
    internal static readonly int Rise=Reconstruction.Game.CliffRise;
    static readonly ConcurrentDictionary<SpriteKey,SpriteTile> library=new();
    internal static SpriteTile Get(SpriteKey key)=>library.GetOrAdd(key,static k=>new(k));
    // Only actual terrain sheets have stable keys for cross-map assignments.
    // Exclude helper layers, derived bodies, custom strides and stair flights.
    internal static bool CanAssign(SpriteKey key)=>(uint)key.Id<4096 &&
        key.Family is ("outdoorsTileSheet" or "outdoorsTileSheet2" or "town" or "beach" or
            "island_tilesheet_1" or "island_tilesheet_2" or "DesertTiles" or "DesertTiles_Extended" or "Waterfalls") &&
        Profile(key).Kind!=ReliefKind.Flight;

    // A registered body keeps its shape when its contact is corrected.
    // Share a single immutable instance across all placements of the same ID.
    static readonly ConcurrentDictionary<(SpriteKey Key,TerrainRole Role),SpriteTile> corrected=new();
    internal static SpriteTile Get(SpriteKey key,TerrainRole role)
    {
        var original=Get(key);
        if(original.Role==role)return original;
        if(!CanAssign(key) || !Enum.IsDefined(typeof(TerrainRole),role))
            throw new InvalidDataException("Expected a terrain sprite and valid role.");
        return corrected.GetOrAdd((key,role),static k=>new(k.Key,k.Role));
    }

    internal readonly SpriteKey Key;
    internal readonly ReliefKind Kind;
    internal readonly CliffBoundary? Boundary;
    internal readonly int Row;
    internal readonly TerrainRole Role;
    internal readonly Piece Body;
    internal IndexedModel Model=>Body.Model;
    internal bool Barrier=>Role!=TerrainRole.Ground;
    internal bool Front=>Barrier && (Role!=TerrainRole.Crest || Kind is ReliefKind.Face or ReliefKind.Cap);
    // A crest can wrap down the side of several front-facing stamps.
    // Its last socket closes the course without classifying it as a base.
    internal bool StartsCourse=>Role==TerrainRole.Crest && (!Side || Row==0);
    internal bool EndsCourse=>Role==TerrainRole.Base || Side && Row==3;
    // The last stone riser shares its frame with the first cobbles.
    // This exclusive row belongs to the atlas, independent of placement.
    internal bool StoneFoot=>Key is { Family:"town",Id:998 or 999 };
    internal int TreadEnd=>StoneFoot?5:16;
    internal int ShelfDirection=>Role==TerrainRole.Crest?Shelf(Key):0;
    static int Shelf(SpriteKey key)=>key.Family!="outdoorsTileSheet"?0:key.Id switch {
        291 or 316 or 341 or 366=>1,
        294 or 319 or 344 or 369=>-1,
        _=>0
    };
    internal bool Side=>ShelfDirection!=0;
    internal readonly float Minimum,Maximum;
    internal float Top=>Cell(8,0).A;
    internal float Bottom=>Cell(8,15).D;

    // Survey and the indexed GPU buffer both use the NW-SE diagonal.
    // Keep the exact plane breaks at the lip and toe, never fit a new
    // profile to each occurrence of a rock.
    internal readonly record struct Panel(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 Normal,bool RockSide=false);
    internal ReadOnlySpan<Panel> Panels=>Body.Panels;
    readonly BankCell[]? cells;
    internal BankCell Cell(int u,int v)=>cells?[v*16+u]??default;

    internal static (ReliefKind Kind,int Row) Profile(SpriteKey key)
    {
        int id=key.Id;
        if(CliffSpan.Alternate(key))return (ReliefKind.Face,id switch {346=>2,396=>3,_=>0});
        if(CliffSpan.End(key))
        {
            int row=key.Id%CliffSpan.Stride;
            return (ReliefKind.Face,row==0?0:row==key.Id/CliffSpan.Stride-1?3:2);
        }
        if(CliffSpan.Bend(key))return (ReliefKind.Face,(id%CliffSpan.Stride) switch {
            0=>3,CliffSpan.CapRow=>0,_=>2
        });
        if(CliffSpan.Middle(key))return (ReliefKind.Face,2);
        if(CliffSpan.Corner(key))return (key.Family is CliffSpan.West or CliffSpan.UpWest?ReliefKind.WestHigh:ReliefKind.EastHigh,0);
        if(key.Family==TrackBeds.East)return (ReliefKind.EastHigh,0);
        if(key.Family==TrackBeds.West)return (ReliefKind.WestHigh,0);
        if(DoubleCourse.Variant(key))return (ReliefKind.Face,1);
        if(key.Family=="outdoorsTileSheet2")return id switch {
            // Alternate stone, vine-covered mid-wall and landing returns.
            83=>(ReliefKind.SouthHigh,0),
            0 or 1 or 2 or 6 or 7 or 8 or 16 or 17 or 22 or 23 or
                32 or 33 or 34 or 38 or 39 or >=48 and <=55 or 64 or >=66 and <=71 or 80 or 82 or 96 or 98=>(ReliefKind.Face,1),
            173 or 174 or 175 or 387 or 374 or 375 or 371 or 381=>(ReliefKind.Face,1),
            189 or 190 or 191 or 390 or 391 or 397 or 401 or 403 or 480 or 481=>(ReliefKind.Face,2),
            205 or 206 or 207 or 496=>(ReliefKind.Face,3),
            >=448 and <=451=>(ReliefKind.Face,0),
            >=464 and <=467=>(ReliefKind.Face,1),
            482 or 483=>(ReliefKind.Face,2),
            >=497 and <=499=>(ReliefKind.Face,3),
            736 or 737 or 752 or 753 or 754 or 755 or 768 or 769 or 790=>(ReliefKind.Flight,0),
            _=>default
        };
        if(key.Family=="town" && id is 932 or 963 or 964 or 998 or 999)
            return (ReliefKind.Flight,0);
        if(key.Family!="outdoorsTileSheet")return default;
        return id switch {
            288 or 289 or 337 or 338 or 339=>(ReliefKind.Flight,0),
            922=>(ReliefKind.Face,3),
            391 or 416 or 415=>(ReliefKind.EastHigh,0),
            // The tunnel return closes the upper trail around the road.
            394 or 419 or 412 or 364 or 1627 or 1652 or 1654 or 1677 or 1704=>(ReliefKind.WestHigh,0),
            317 or 389 or 390 or 413 or 414 or 437 or 438 or 439=>(ReliefKind.SouthHigh,0),
            450 or 497 or 822 or >=1633 and <=1635=>(ReliefKind.Face,0),
            >=1658 and <=1660 or >=1906 and <=1908 or 475 or 847 or 1341 or 1343 or 1344=>(ReliefKind.Face,1),
            1683 or 1685 or >=1931 and <=1933 or 500 or 1366 or 1368 or 1369=>(ReliefKind.Face,2),
            1708 or 1710 or >=1956 and <=1958 or 575 or 600 or 897 or 1370 or 1391 or 1393 or 1394=>(ReliefKind.Face,3),
            342 or 441 or 444=>(ReliefKind.Cap,-1),
            290 or 291 or 294 or 295 or 296 or 299 or 367 or 368 or 440 or 445 or 446 or >=464 and <=470=>(ReliefKind.Face,0),
            315 or 316 or 319 or 320 or 321 or 324 or 372 or 373 or 392 or 393 or 398 or 447 or 602 or 797 or 823 or >=489 and <=496=>(ReliefKind.Face,1),
            349 or 340 or 341 or 344 or 345 or 346 or 498 or 417 or 418 or 448 or >=514 and <=522=>(ReliefKind.Face,2),
            365 or 366 or 369 or 370 or 371 or 396 or 399 or 442 or 443 or 523 or >=539 and <=548=>(ReliefKind.Face,3),
            _=>default
        };
    }

    // Identical flat positions are a template. Each ID owns its buffers.
    static readonly Vector3[] square={Vector3.Zero,new(16,0,0),new(16,16,0),new(0,16,0)};
    static readonly IndexedModel flat=new(square,new[]{0,1,2,0,2,3});
    static readonly Panel[] floor={new(square[0],square[1],square[2],square[3],Vector3.UnitZ)};

    // Four equal pitches descend one complete course. Every placement of
    // this soil profile shares the same plane, including its edge vertices.
    internal static readonly float GradeDrop=Rise/4f;
    static readonly Piece EastDescent=Slope(GradeDrop,0),EastBank=Slope(Rise,0),WestBank=Slope(0,Rise);
    internal static Piece? GroundSlope(float drop)=>drop==GradeDrop?EastDescent:
        drop==Rise?EastBank:drop==-Rise?WestBank:null;

    static Piece Slope(float left,float right)
    {
        var a=new Vector3(0,left,left);
        var b=new Vector3(16,right,right);
        var c=b+Vector3.UnitY*16;
        var d=a+Vector3.UnitY*16;
        return new(new(new[]{a,b,c,d},flat.Indices),
            new[]{new Panel(a,b,c,d,Vector3.Normalize(Vector3.Cross(b-a,d-a)))});
    }

    // Physical orientation belongs to the authored sockets. A turf rim
    // stays a crest through horizontal, vertical, rear and turning runs.
    internal static TerrainRole NativeRole(SpriteKey key)
    {
        var (kind,row)=Profile(key);
        return kind switch {
            ReliefKind.Floor or ReliefKind.Flight=>TerrainRole.Ground,
            ReliefKind.Face when row>0 && Shelf(key)==0=>row==3?TerrainRole.Base:TerrainRole.Wall,
            _=>TerrainRole.Crest
        };
    }

    // Previously unmodelled stamps start with the same straight course as
    // the catalog bake. Share its profile with the editor. Only the selected
    // frame supplies ink, cutouts and sculpted offsets.
    static int CourseRow(TerrainRole role)=>role switch {
        TerrainRole.Crest=>0,TerrainRole.Wall=>1,TerrainRole.Base=>3,
        _=>throw new ArgumentOutOfRangeException(nameof(role))
    };
    internal static float StarterHeight(TerrainRole role,int y)=>ProfileHeight(56-16*CourseRow(role)-y);

    internal SpriteTile(SpriteKey key,TerrainRole? role=null,Piece? sculpt=null)
    {
        Key=key;
        Role=role??NativeRole(key);
        (Kind,Row)=role==TerrainRole.Ground?(ReliefKind.Floor,0):Profile(key);
        if(Barrier && Kind==ReliefKind.Floor)
        {
            Kind=ReliefKind.Face;
            Row=CourseRow(Role);
            var z=new float[289];
            for(int v=0;v<=16;v++)Array.Fill(z,StarterHeight(Role,v),17*v,17);
            sculpt=TerrainSculpt.Sculpt(sculpt??TerrainCatalog.Body(TerrainCatalog.FloorGrid),z,null);
        }
        Boundary=Role==TerrainRole.Crest?CliffBoundary.For(key,Kind):null;
        if(Kind==ReliefKind.Floor)
        {
            Body=new(new(square.ToArray(),flat.Indices.ToArray()),floor);
            return;
        }
        Body=sculpt??TerrainCatalog.Body(key);
        cells=Body.Cells;
        Minimum=cells.Min(c=>Math.Min(Math.Min(c.A,c.B),Math.Min(c.C,c.D)));
        Maximum=cells.Max(c=>Math.Max(Math.Max(c.A,c.B),Math.Max(c.C,c.D)));
    }

    static Piece Bake(BankCell[] samples,int origin,int stride,int left,int right,bool retain=false,ulong[]? mask=null)
    {
        var builder=new MeshBuilder();
        var faces=new List<Panel>();
        BankCell Cell(int x,int y)=>samples[y*stride+x-origin];
        void Add(Panel p)
        {
            faces.Add(p);
            builder.Quad(p.A,p.B,p.C,p.D);
        }
        // Only merge affine cells. The same samples are retained for picking.
        Span<bool> covered=stackalloc bool[256];
        covered.Clear();
        if(mask!=null)
            for(int i=0;i<256;i++)covered[i]=(mask[i/64]&(1UL<<(i%64)))==0;
        for(int y=0;y<16;y++)
        for(int x=left;x<right;x++)
        {
            if(covered[y*16+x])continue;
            var c=Cell(x,y);
            int r=x+1,b=y+1;
            if(Plane(c,0,0))
            {
                while(r<right && !covered[y*16+r] && Plane(Cell(r,y),r-x,0))r++;
                while(b<16)
                {
                    int u=x;
                    while(u<r && !covered[b*16+u] && Plane(Cell(u,b),u-x,b-y))u++;
                    if(u<r)break;
                    b++;
                }
            }
            for(int v=y;v<b;v++)covered.Slice(v*16+x,r-x).Fill(true);
            // A side between a rising tread and a rigid face varies in
            // both directions. Sample its stone in wall space as well,
            // otherwise one column of stair paint stretches over it.
            bool side=Math.Min(MathF.Abs(c.B-c.A),MathF.Abs(c.C-c.D))>4;
            var panel=new Panel(P(x,y,c.A),P(r,y,Cell(r-1,y).B),P(r,b,Cell(r-1,b-1).C),P(x,b,Cell(x,b-1).D),c.Normal,side);
            Add(panel);
            bool Plane(BankCell next,int dx,int dy)
            {
                float a=c.A+dx*(c.B-c.A)+dy*(c.D-c.A);
                return next.A==a && next.B==a+(c.B-c.A) && next.D==a+(c.D-c.A) && next.C==next.B+(c.D-c.A);
            }
        }
        return new(builder.Finish(),faces.ToArray(),stride==16 && !retain?null:samples);
        static Vector3 P(int u,int v,float z)=>new(u,v+z,z);
    }

    internal static float ProfileHeight(float remaining)
    {
        // A unit of fall cancels a unit of source Y. The structural
        // wall stays vertical. The short last row lands on level soil.
        return Math.Clamp(remaining-(56-Rise),0,Rise);
    }

    internal bool Sculpted=>Front;
}
