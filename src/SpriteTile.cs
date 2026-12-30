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
    internal readonly SpriteKey Key;
    internal readonly ReliefKind Kind;
    internal readonly CliffBoundary? Boundary;
    internal readonly int Row;
    internal readonly TerrainRole Role;
    internal readonly Piece Body;
    internal IndexedModel Model=>Body.Model;
    internal bool Front=>Kind is ReliefKind.Face or ReliefKind.Cap;
    internal bool Barrier=>Kind is not (ReliefKind.Floor or ReliefKind.Flight);
    internal bool Toe=>Row==3 && Front;
    // The last stone riser shares its frame with the first cobbles.
    // This exclusive row belongs to the atlas, independent of placement.
    internal bool NarrowEnd=>Key.Family=="outdoorsTileSheet" && Key.Id is
        441 or 445 or 466 or 491 or 516 or 541 or 444 or 469 or 494 or 519 or 544;
    internal bool StoneFoot=>Key is { Family:"town",Id:998 or 999 };
    internal int TreadEnd=>StoneFoot?5:16;
    internal int ShelfDirection=>Key.Family!="outdoorsTileSheet"?0:Key.Id switch {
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
    internal readonly record struct Panel(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 Normal);
    internal ReadOnlySpan<Panel> Panels=>Body.Panels;
    readonly BankCell[]? cells;
    internal BankCell Cell(int u,int v)=>cells?[v*16+u]??default;

    static (ReliefKind Kind,int Row) Profile(SpriteKey key)
    {
        int id=key.Id;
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
            315 or 316 or 319 or 320 or 321 or 324 or 392 or 393 or 447 or >=489 and <=496=>(ReliefKind.Face,1),
            349 or 340 or 341 or 344 or 345 or 346 or 498 or 417 or 418 or 448 or >=514 and <=522=>(ReliefKind.Face,2),
            365 or 366 or 369 or 370 or 371 or 396 or 399 or 442 or 443 or 523 or >=539 and <=548=>(ReliefKind.Face,3),
            _=>default
        };
    }

    // Coplanar dry floor IDs share one indexed unit plane. The instance
    // retains the actual source key for paint, picking and diagnostics.
    static readonly Vector3[] square={Vector3.Zero,new(16,0,0),new(16,16,0),new(0,16,0)};
    static readonly IndexedModel flat=new(square,new[]{0,1,2,0,2,3});
    static readonly Panel[] floor={new(square[0],square[1],square[2],square[3],Vector3.UnitZ)};

    SpriteTile(SpriteKey key)
    {
        Key=key;
        (Kind,Row)=Profile(key);
        Boundary=CliffBoundary.For(key,Kind);
        Role=Kind switch {
            ReliefKind.Floor or ReliefKind.Flight=>TerrainRole.Ground,
            ReliefKind.SouthHigh or ReliefKind.Cap=>TerrainRole.Crest,
            ReliefKind.Face when Row==0=>TerrainRole.Crest,
            ReliefKind.Face when Row==3=>TerrainRole.Base,
            _=>TerrainRole.Wall
        };
        if(Kind==ReliefKind.Floor)
        {
            Body=new(flat,floor);
            return;
        }
        cells=new BankCell[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            float z=Boundary is { Rear:true } edge && v>=edge.FirstUpper(u)?Rise:0;
            if(Kind==ReliefKind.Flight)
            {
                float a=Reconstruction.Game.StairRise(Math.Max(0,TreadEnd-StairTreads.Row(key,v)));
                float b=Reconstruction.Game.StairRise(Math.Max(0,TreadEnd-StairTreads.Row(key,v+1)));
                cells[v*16+u]=new(a,a,b,b);
                continue;
            }
            cells[v*16+u]=Front || Kind is ReliefKind.EastHigh or ReliefKind.WestHigh?new(Z(u,v),Z(u+1,v),Z(u+1,v+1),Z(u,v+1)):new(z,z,z,z);
        }
        Minimum=cells.Min(c=>Math.Min(Math.Min(c.A,c.B),Math.Min(c.C,c.D)));
        Maximum=cells.Max(c=>Math.Max(Math.Max(c.A,c.B),Math.Max(c.C,c.D)));
        int margin=Turn?Inset:0;
        Body=Bake(cells,0,16,margin,16-margin);
        if(Turn)
        {
            West=Bake(cells,0,16,0,Inset);
            East=Bake(cells,0,16,16-Inset,16);
        }
        if(Front)Contacts=new(this);
    }

    static readonly ConcurrentDictionary<int,Piece> insideCorners=new();
    internal Piece InsideCorner(int lip)=>insideCorners.GetOrAdd(lip,row=>
    {
        var samples=(BankCell[])cells!.Clone();
        Array.Fill(samples,new BankCell(Rise,Rise,Rise,Rise),row*16,256-row*16);
        return Bake(samples,0,16,0,16,retain:true);
    });

    static Piece Bake(BankCell[] samples,int origin,int stride,int left,int right,bool retain=false,ulong[]? mask=null)
    {
        var builder=new MeshBuilder();
        var faces=new List<Panel>();
        BankCell Cell(int x,int y)=>samples[y*stride+x-origin];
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
            var panel=new Panel(P(x,y,c.A),P(r,y,Cell(r-1,y).B),P(r,b,Cell(r-1,b-1).C),P(x,b,Cell(x,b-1).D),c.Normal);
            faces.Add(panel);
            builder.Quad(panel.A,panel.B,panel.C,panel.D);
            bool Plane(BankCell next,int dx,int dy)
            {
                float a=c.A+dx*(c.B-c.A)+dy*(c.D-c.A);
                return next.A==a && next.B==a+(c.B-c.A) && next.D==a+(c.D-c.A) && next.C==next.B+(c.D-c.A);
            }
        }
        return new(builder.Finish(),faces.ToArray(),stride==16 && !retain?null:samples);
        static Vector3 P(int u,int v,float z)=>new(u,v+z,z);
    }

    float Z(int u,int v)
    {
        // Inverse projection: a diagonal changes the plan position of
        // both rails. It does not change the height of the plateau.
        int id=Key.Family=="outdoorsTileSheet"?Key.Id:-1;
        // The two outer texels of a grass return are the exposed
        // edge. The rest of these frames is walkable shelf.
        if(Kind==ReliefKind.EastHigh)return Math.Min(1,u*.5f)*Rise;
        if(Kind==ReliefKind.WestHigh)return Math.Min(1,(16-u)*.5f)*Rise;
        float shift=id switch {
            342 or 367 or 392 or 417 or 442=>-u*.5f,
            368 or 393 or 418 or 443=>8-u*.5f,
            299 or 324 or 349 or 922 or 440 or 464 or 489 or 514 or 539=>u*.5f,
            465 or 490 or 515 or 540=>u*.5f-8,
            296 or 321 or 346 or 371=>8-u,
            _=>0
        };
        // The last four sprites of a taper are progressively shorter.
        float height=id switch {
            470 or 495 or 520 or 545=>Rise*(1-u/64f),
            496 or 521 or 546=>Rise*(.75f-u/64f),
            522 or 547=>Rise*(.5f-u/64f),
            548=>Rise*(.25f-u/64f),
            _=>Rise
        };
        float remaining=56+shift-(Row*16+v);
        // 440 is the rock lip above either the diagonal block 324 or
        // the shorter shoulder 465. Both share its lower edge. 465
        // turns back onto the half-tile socket of 490.
        if(id==465)remaining-=8-v*.5f;
        if(id is 470 or 495 or 496 or 520 or 521 or 522 or >=545 and <=548)
            return Math.Clamp((64-Row*16-v)*Rise/64f,0,height);
        // Fixed binary fractions make adjoining sockets exactly equal.
        // Leave the turf and base planar. Shape the pictured stones
        // inside their frame, with zero displacement on all four joins.
        float t=Math.Clamp(remaining,0,56);
        float z=t<=32?t*31/32:t<=48?31+(t-32)*15/16:46+(t-48);
        float bevel=Sculpted?ReliefDepth(id,u,v):Stone(id,u,v)/32;
        float rock=Math.Clamp((z+bevel+Crown(id,u,v))*Rise/54f,0,height);
        // Half of a turn is drawn on a turf sprite. Match its outer
        // stone rim to the full face next door, and carry the flat
        // shelf all the way through the opposite edge of the tile.
        return id switch {
            291 or 316 or 341 or 366=>rock+(Rise-rock)*Math.Min(1,u*.5f),
            294 or 319 or 344 or 369=>rock+(Rise-rock)*Math.Min(1,(16-u)*.5f),
            441=>rock*Math.Min(1,u*.5f),
            444=>rock*Math.Min(1,(16-u)*.5f),
            445 or 466 or 491 or 516 or 541=>rock*EndWeight(u),
            469 or 494 or 519 or 544=>rock*EndWeight(16-u),
            _=>rock
        };
    }

    // The end frames narrow to eleven opaque columns at the rim. Keep
    // the load-bearing edge inside that common outline for the full
    // course. Otherwise every one-pixel change in alpha generates a fin
    // as tall as the wall. The outside fringe still owns its paint.
    static float EndWeight(int inset)=>Math.Clamp((inset-5)*.5f,0,1);

    // Native turf-to-stone boundaries, sampled every two columns.
    // Hold the grass horizontal up to the lip and bring the rock back
    // under it before the next row of sprites. Zero offsets on all four
    // ports keep repeated, mirrored and alternating stones interchangeable.
    static float Crown(int id,int u,int v)
    {
        if(v==0 || v==16 || u==0 || u==16)return 0;
        ReadOnlySpan<char> lip=id switch {
            467=>"023333220",
            468=>"012233320",
            446=>"022323210",
            469 or 445 or 466=>"023333210",
            _=>default
        };
        if(lip.IsEmpty)return 0;
        int x=id is 445 or 466?16-u:u;
        float cap=(lip[x/2]+lip[(x+1)/2]-2*'0')*.5f;
        return v<=cap?v:cap*(16-v)/(16-cap);
    }

    // The painted middle courses are nearly vertical. A stone can have
    // an underside in plan while its face is still single-valued in the
    // game projection. Moving Y and Z together keeps the stencil exact.
    // Keep all four ports and the two-pixel return clear for joining.
    internal bool Sculpted=>Key.Family=="outdoorsTileSheet" && Key.Id is
        445 or 446 or 447 or 448 or >=466 and <=469 or >=491 and <=494 or >=516 and <=519 or 542 or 543;

    static float ReliefDepth(int id,int u,int v)
    {
        if(u==0 || u==16 || v==0 || v==16)return 0;
        // Elliptical masses follow the broad light patches between the
        // painted fissures. The two exposed end columns are mirror images.
        float x=id is 491 or 516?16-u:u;
        float Stone(float cx,float cy,float rx,float ry,float depth)
        {
            float dx=(x-cx)/rx,dy=(v-cy)/ry;
            float t=Math.Max(0,1-dx*dx-dy*dy);
            return depth*t*t;
        }
        float z=id switch {
            491 or 494=>Stone(5.5f,5.75f,5.5f,5.75f,2.85f)+Stone(10,12.5f,4,3.5f,1.22f),
            516 or 519=>Stone(9,6,6.5f,6,3.45f)+Stone(3.5f,11,3.5f,5,1.5f),
            492=>Stone(7.5f,8.75f,7,7,3.15f)+Stone(3.5f,2.5f,3.5f,2.5f,1.15f)+
                Stone(13,4.75f,3,4.5f,1.65f),
            447 or 493=>Stone(9,3.5f,7,3.5f,1.65f)+Stone(4.5f,10.5f,4.5f,5.5f,2.2f)+
                Stone(12,11,4,5,2.05f),
            448 or 517=>Stone(8,5,6,5,2.35f)+Stone(4,11.5f,4,4.5f,1.95f)+
                Stone(13,11.5f,3,4.5f,1.5f),
            518=>Stone(10,3.5f,6,3.5f,1.65f)+Stone(3,10,3,6,2.15f)+Stone(10,11,4.5f,4.5f,1.4f),
            542=>Stone(10,4,6,4,1.8f),
            543=>Stone(8,4,7,4,1.6f),
            _=>0
        };
        return MathF.Round(z*32)/32;
    }

    // Interior relief knots for diagonal turns, in 1/32 units.
    // Trace the broad stones and clefts of the outdoor frames once.
    // Keep the perimeter at zero and limit the change between rows to
    // four units so the steepest panel cannot fold in the game camera.
    static float Stone(int id,int u,int v)
    {
        if(u==0 || v==0 || u==16 || v==16)return 0;
        return id switch {
            324=>Patch( 1,-1, 1,  3, 1, 0,  2,-1,-2),
            489=>Patch( 0,-1, 2,  0, 3,-1,  0, 2,-2),
            490=>Patch( 0, 1,-1, -1, 3, 1, -2,-1,-1),
            514=>Patch(-1, 3, 0,  0,-1, 0,  2,-2, 0),
            515=>Patch(-1, 0, 1,  3, 2,-1, -1, 0, 0),
            _=>0
        };

        float Patch(int a,int b,int c,int d,int e,int f,int g,int h,int i)
        {
            int Knot(int x,int y)=>(x,y) switch {
                (1,1)=>a,(2,1)=>b,(3,1)=>c,
                (1,2)=>d,(2,2)=>e,(3,2)=>f,
                (1,3)=>g,(2,3)=>h,(3,3)=>i,
                _=>0
            };
            int x=u/4,y=v/4,dx=u%4,dy=v%4;
            // Match the two triangles of the indexed patch.
            return ((4-Math.Max(dx,dy))*Knot(x,y)+Math.Min(dx,dy)*Knot(x+1,y+1)+
                (dx>=dy?(dx-dy)*Knot(x+1,y):(dy-dx)*Knot(x,y+1)))*.25f;
        }
    }
}
