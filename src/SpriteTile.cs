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
    internal bool NarrowEnd=>Key.Family=="outdoorsTileSheet" && Key.Id is
        441 or 445 or 466 or 491 or 516 or 541 or 444 or 469 or 494 or 519 or 544;
    // The last stone riser shares its frame with the first cobbles.
    // This exclusive row belongs to the atlas, independent of placement.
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
    internal readonly record struct Panel(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 Normal,bool RockSide=false);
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

    SpriteTile(SpriteKey key,bool diagonal=false)
    {
        this.diagonal=diagonal;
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

    // One shallow displacement per winter Back frame. Zero at every
    // tile port. Quantised samples let coplanar patches share triangles.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<uint[],Piece> snowSkins=new();
    internal static Piece? Powder(uint[] ink)
    {
        var piece=snowSkins.GetValue(ink,static pixels=>
        {
            var samples=new float[17*17];
            bool raised=false;
            for(int v=1;v<16;v++)
            for(int u=1;u<16;u++)
            {
                float sum=0;
                for(int b=v-1;b<=v;b++)
                for(int a=u-1;a<=u;a++)
                {
                    uint c=pixels[16*b+a];
                    int r=(byte)c,g=(byte)(c>>8),blue=(byte)(c>>16);
                    if(c>>24>=200 && blue>=180 && blue>=r-8 && g>150)
                        sum+=GroundRelief.SnowDepth(r,g,blue);
                }
                float z=MathF.Round(MathF.Max(0,sum*.25f-.16f)*8)/8;
                samples[v*17+u]=z;
                raised|=z>0;
            }
            if(!raised)return bare;
            var cells=new BankCell[256];
            for(int j=0;j<256;j++)
            {
                int i=j+j/16;
                cells[j]=new(samples[i],samples[i+1],samples[i+18],samples[i+17]);
            }
            return Bake(cells,0,16,0,16,retain:true);
        });
        return piece==bare?null:piece;
    }
    static readonly Piece bare=new(flat,floor);

    static readonly ConcurrentDictionary<(SpriteKey,int),Piece> insideCorners=new();
    internal Piece InsideCorner(int lip)=>insideCorners.GetOrAdd((Key,lip),key=>
    {
        int row=key.Item2;
        var samples=(BankCell[])cells!.Clone();
        Array.Fill(samples,new BankCell(Rise,Rise,Rise,Rise),row*16,256-row*16);
        return Bake(samples,0,16,0,16,retain:true);
    });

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
            // Some returns project 27 units of wall into one sprite
            // column. Keep its perimeter and the original pick ray fixed.
            // Split both halves, including clipped layers and transitions.
            bool Narrow(BankCell q)=>q.A==q.D && q.B==q.C && MathF.Abs(q.B-q.A)>10;
            if(Narrow(c))
            {
                bool Join(int v)=>v>=0 && v<16 && (mask==null || (mask[v/4]&(1UL<<((v%4)*16+x)))!=0)
                    && Cell(x,v)==c;
                bool above=Join(y-1),below=Join(y+1);
                float direction=MathF.Sign(c.A-c.B);
                Vector3 Sample(int column,int row,bool shared)
                {
                    float t=column/16f,z=c.A+t*(c.B-c.A);
                    float s=column%8/8f;
                    float u=x+t;
                    if(shared && s!=0)
                    {
                        float detail=CliffWall.Relief(row+z,z);
                        // Stay between the pinned columns in screen space.
                        float offset=direction*(detail-1.2f)*.21f*s*(1-s);
                        // Neighbouring vertices are 16/256 apart. Keep
                        // at least 2/256 between them even on sharp lips.
                        u+=Math.Clamp(MathF.Round(offset*256),-7,7)/256;
                    }
                    return new(u,row+z,z);
                }
                var a=Sample(0,y,above);var d=Sample(0,y+1,below);
                for(int j=1;j<=16;j++)
                {
                    var east=Sample(j,y,above);var south=Sample(j,y+1,below);
                    var n=Vector3.Normalize(Vector3.Cross(south-a,d-east));
                    Add(new(a,east,south,d,n,true));
                    a=east;d=south;
                }
                continue;
            }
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

    // A 440 over a 465 continues the half-tile descent from the
    // preceding column. Cache the paired socket once for every map.
    // A 440 over a full 324 keeps its ordinary, shorter connector.
    static readonly ConcurrentDictionary<SpriteKey,SpriteTile> diagonalJoins=new();
    internal SpriteTile LongDiagonal()=>diagonalJoins.GetOrAdd(Key,static k=>new(k,true));

    readonly bool diagonal;
    float Z(int u,int v,bool fullFace=false)
    {
        // Inverse projection: a diagonal changes the plan position of
        // both rails. It does not change the height of the plateau.
        int id=Key.Family=="outdoorsTileSheet"?Key.Id:-1;
        // The two outer texels of a grass return are the exposed
        // edge. The rest of these frames is walkable shelf.
        if(Kind is ReliefKind.EastHigh or ReliefKind.WestHigh)
        {
            float inset=Kind==ReliefKind.EastHigh?u:16-u;
            float upper=Math.Min(1,inset*.5f)*Rise;
            // Shave back the exposed rock between the turf and the two
            // edge sockets. The end rows and the grass under the tree
            // stay on the same plane across alternating side courses.
            if(id is 391 or 394 or 416 or 419)
            {
                // Keep the exposed bevel inside the four painted rock
                // columns. A recessed strip behind the edge produced a
                // second projecting wall through foreground foliage.
                float shoulder=Math.Clamp((inset-2)/2,0,1)*Math.Clamp((6-inset)/2,0,1);
                return upper-shoulder*Math.Min(v,16-v)*.25f;
            }
            return upper;
        }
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
        if(diagonal)remaining=(id==440?64:48)+u*.5f-v;
        else if(id==465)remaining-=8-v*.5f;
        if(id is 470 or 495 or 496 or 520 or 521 or 522 or >=545 and <=548)
        {
            float taper=Math.Clamp((64-Row*16-v)*Rise/64f+ReliefDepth(id,u,v,Row,Key.Id)*.8f,0,height);
            return id==470?LipHeight(id,u,v,taper):taper;
        }
        // Fixed binary fractions make adjoining sockets exactly equal.
        // Leave the turf and base planar. Shape the pictured stones
        // inside their frame, with zero displacement on all four joins.
        float z=ProfileHeight(remaining);
        float bevel=ReliefDepth(id,u,v,Row,Key.Id);
        float rock=Math.Clamp((z+bevel+Crown(id,u,v))*Rise/54f,0,height);
        if(fullFace)return rock;
        if(id is >=1906 and <=1908 or >=1931 and <=1933 or >=1956 and <=1958)
            return FarmShrine.Surface((id-1906)%25*16+u,(Row-1)*16+v,rock);
        float ReturnFace(int column)
        {
            // Continue the exposed rock through the four native frames.
            // Share the same outline at every socket so the wall never
            // doubles back as the grass bends towards the foot.
            // The return is a vertical continuation of the side
            // above the next course. Keep the shelf wide right up to
            // its two-pixel rim. Only the rock outside the rim turns
            // down to the adjacent wall. Match all four end vertices.
            // 319/344 have five columns of stone along their exposed edge.
            // A two-column turn leaves the middle of the boulder on the turf.
            float t=Math.Clamp(column/5.5f,0,1);
            t=1-(1-t)*(1-t);
            return rock+(Rise-rock)*t;
        }
        // Half of a turn is drawn on a turf sprite. Match its outer
        // stone rim to the full face next door, and carry the flat
        // shelf all the way through the opposite edge of the tile.
        return id switch {
            440=>LipHeight(id,u,v,rock),
            291 or 316 or 341 or 366=>ReturnFace(u),
            294 or 319 or 344 or 369=>ReturnFace(16-u),
            441=>rock*EndWeight(u),
            444=>rock*EndWeight(16-u),
            445 or 466 or 491 or 516 or 541=>rock*EndWeight(u),
            469 or 494 or 519 or 544=>rock*EndWeight(16-u),
            _=>rock
        };
    }

    // The sloped courses have a horizontal grass shelf in plan. Use
    // the measured grass-to-rock contour, tapering back to the exact
    // four existing edge profiles so mixed neighbours still fit.
    float LipHeight(int id,int u,int v,float face)
    {
        if(u==0 || u==16 || v==0 || v==16)return face;
        ReadOnlySpan<byte> lip=id==440?
            stackalloc byte[]{7,8,10,11,11,12,12,14,15}:stackalloc byte[]{0,2,6,8,9,10,11,13,15};
        float start=(lip[u/2]+lip[(u+1)/2])*.5f;
        float strength=Math.Min(1,Math.Min(u,16-u)/3f);
        float top=id==470?Rise*(1-u/64f):Rise;
        float bottom=id==470?Rise*.75f:ProfileHeight((diagonal?48:40)+u*.5f)*Rise/54f;
        // Do not fold the face to reach a late lip. A projected
        // texel may span at most two units of vertical drop.
        if(id==440 && !diagonal)
        {
            // A short 440 sits on 324. Its turf ends later than the
            // long diagonal, while the bottom edge must still meet 324.
            start=Math.Min(start+1.5f,16-(top-bottom)/1.96f);
        }
        else start=Math.Min(start,16-(top-bottom)/1.875f);
        float t=Math.Clamp((v-start)/(16-start),0,1);
        return face+(top+(bottom-top)*t-face)*strength;
    }

    internal static Piece CroppedDiagonal()
    {
        float H(int u,int v)=>ProfileHeight(40+u-v-u*v/32f)*Rise/54f;
        var cells=new BankCell[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
            cells[v*16+u]=new(H(u,v),H(u+1,v),H(u+1,v+1),H(u,v+1));
        return Bake(cells,0,16,0,16,retain:true);
    }

    internal static Piece ClippedCrest(float west,float east)
    {
        // A clipped-out neighbour constrains just the shared edge.
        // Continue the standing face across the centre of the boulder
        // instead of extending a single sloping plane over its crown.
        float H(int u,int v)
        {
            float ends=(west*(16-u)+east*u)/16;
            float blend=Math.Min(1,Math.Min(u,16-u)/4f);
            float rise=ends+(Math.Max(ends,15)-ends)*blend;
            return Rise+rise*(16-v)/16;
        }
        var cells=new BankCell[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
            cells[v*16+u]=new(H(u,v),H(u+1,v),H(u+1,v+1),H(u,v+1));
        return Bake(cells,0,16,0,16,retain:true);
    }

    // The two landings fix the span of a capped run. Repeated middle
    // stones use measured ports, so an extra row cannot restart a wall.
    // The interior relief stays relative to the local stone, with its
    // original scale where the two sockets have their native separation.
    internal Piece Band(float top,float bottom,SpriteLandscape.Stair? flight,int row,float mount,int side)
    {
        var cells=new BankCell[256];
        float Vertex(int u,int v)
        {
            float hi=Z(u,0,true),lo=Z(u,16,true);
            float t=hi>lo?(hi-Z(u,v,true))/(hi-lo):v/16f;
            float z=top+(bottom-top)*Math.Clamp(t,0,1);
            if(side==0)return z;
            float floor=flight?.Profile(row+v)-mount??0;
            float inset=side<0?16-u:u;
            float weight=flight.HasValue?TreadWeight(inset):EndWeight(inset);
            return z*weight+floor*(1-weight);
        }
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
            cells[v*16+u]=new(Vertex(u,v),Vertex(u+1,v),Vertex(u+1,v+1),Vertex(u,v+1));
        return Bake(cells,0,16,0,16,retain:true);
    }

    internal Piece FlightEnd(SpriteLandscape.Stair flight,int row,float mount,bool west)
    {
        var cells=new BankCell[256];
        float Vertex(int u,int v)
        {
            float tread=flight.Profile(row+v)-mount;
            float upper=Z(u,v,true);
            float weight=TreadWeight(west?16-u:u);
            return tread+Math.Max(0,upper-tread)*weight;
        }
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
            cells[v*16+u]=new(Vertex(u,v),Vertex(u+1,v),Vertex(u+1,v+1),Vertex(u,v+1));
        return Bake(cells,0,16,0,16,retain:true);
    }

    // The shared stair socket must leave all five painted tread columns clear.
    internal static float TreadWeight(float inset)=>Math.Clamp((inset-5)*.5f,0,1);

    // The end caps enter at the two-pixel side rail. Carry that port
    // down every course. The layer mask clips the opaque fringe without
    // folding the wall or displacing a tread behind it.
    static float EndWeight(float inset)=>Math.Clamp((inset-2)/1.75f,0,1);

    // Native turf-to-stone boundaries, sampled every two columns.
    // Hold the grass horizontal up to the lip and bring the rock back
    // under it before the next row of sprites. Zero offsets on all four
    // ports keep repeated, mirrored and alternating stones interchangeable.
    internal static float ProfileHeight(float remaining)
    {
        float t=Math.Clamp(remaining,0,56);
        return t<=32?t*31/32:t<=48?31+(t-32)*15/16:46+(t-48);
    }

    static float Crown(int id,int u,int v)
    {
        if(v==0 || v==16 || u==0 || u==16)return 0;
        ReadOnlySpan<char> lip=id switch {
            290=>"011111220",
            296=>"001222210",
            467=>"023333220",
            468=>"012211110",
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
    internal bool Sculpted=>Front;

    internal static float ReliefDepth(int id,int u,int v,int row=0,int frame=0)
    {
        if(u==0 || u==16 || v==0 || v==16)return 0;
        // Elliptical masses follow the broad light patches between the
        // painted fissures. The two exposed end columns are mirror images.
        float x=id is 491 or 516 or 291 or 316 or 341 or 366 or 441 or 445 or 466 or 541?16-u:u;
        float Stone(float cx,float cy,float rx,float ry,float depth)
        {
            float dx=(x-cx)/rx,dy=(v-cy)/ry;
            float t=Math.Max(0,1-dx*dx-dy*dy);
            return depth*t*t;
        }
        float z=id switch {
            // Rising and falling bends. Heights are in the same units as
            // the straight course. Each ellipse follows a painted boulder.
            342=>Stone(12,13,4,3,1.15f),
            367=>Stone(10,9,6,7,2.9f)+Stone(3,13,3,3,1.4f),
            368=>Stone(11,12,5,4,1.85f),
            392=>Stone(6,7,6,6,2.8f)+Stone(12,12,4,4,1.55f),
            393=>Stone(9,5,7,5,2.55f)+Stone(5,12,5,4,1.7f),
            417=>Stone(4,10,4,6,2.5f)+Stone(11,5,5,5,2.4f),
            418=>Stone(6,6,6,6,2.7f)+Stone(13,12,3,4,1.85f),
            442=>Stone(4,3.5f,4,3.5f,1.4f),
            443=>Stone(7,6,7,6,2.8f),
            440 or 299=>Stone(5,12,5,4,1.65f),
            464=>Stone(8,8,7,7,2.85f)+Stone(3,3,3,3,1.3f),
            465=>Stone(8,8,7,7,1.95f)+Stone(3,3,3,3,.8f),
            324 or 489=>Stone(6,9,6,7,3.1f)+Stone(12,4,4,4,1.8f),
            490=>Stone(11,8,5,7,2.9f)+Stone(4,12,4,4,1.8f),
            349 or 514=>Stone(10,8,6,7,2.9f)+Stone(4,4,4,4,1.65f),
            515=>Stone(6,6,6,6,2.65f)+Stone(13,11,3,4,1.65f),
            539 or 922=>Stone(9,5,7,5,2.35f),
            540=>Stone(12,3,4,3,1.25f),
            // Ends, shoulders and short returns. Retain the lip and the
            // lower rail even when only a small part of a stone is visible.
            296=>Stone(13,8,3,4,1.5f)+Stone(7,14,5,2.5f,1.15f),
            291 or 294=>Stone(6,13,6,3,1.4f),
            316 or 319 or 321=>Stone(5,7,5,7,2.9f)+Stone(12,13,4,3,1.2f),
            341 or 344 or 346=>Stone(7,9,7,7,3.15f)+Stone(13,3,3,3,1.25f),
            366 or 369 or 371=>Stone(5,4,5,4,1.85f),
            441 or 444=>Stone(13,8,3,7,1.7f),
            445 or 466 or 469=>Stone(5,7,5,7,2.65f)+Stone(3,14,3,2,.8f),
            541 or 544=>Stone(6,4,6,4,1.8f),
            446 or 467 or 468=>Stone(id==467?5:10,10,5,6,2.3f)+Stone(id==467?13:3,13,3,3,1.15f),
            491 or 494=>Stone(5.5f,5.75f,5.5f,5.75f,2.85f)+Stone(10,12.5f,4,3.5f,1.22f),
            516 or 519=>Stone(9,6,6.5f,6,3.45f)+Stone(3.5f,11,3.5f,5,1.5f),
            492=>Stone(7.5f,8.75f,7,7,3.15f)+Stone(3.5f,2.5f,3.5f,2.5f,1.15f)+
                Stone(13,4.75f,3,4.5f,1.65f),
            // The moss tuft has a central fan and three hanging
            // blades. All belong to the rock surface and cast from
            // the same vertices as the two exposed lower boulders.
            447=>Stone(4,12,5,5,2.30f)+Stone(12,12,5,5,2.30f)+
                Stone(8,5,6,5,2.1f)+Stone(5.5f,7,1.75f,4,1.25f)+
                Stone(8,6,1.25f,3,.75f)+Stone(11,7,1.75f,4,1.35f),
            493=>Stone(9,3.5f,7,3.5f,1.65f)+Stone(4.5f,10.5f,4.5f,5.5f,2.2f)+
                Stone(12,11,4,5,2.05f),
            448 or 517=>Stone(8,5,6,5,2.35f)+Stone(4,11.5f,4,4.5f,1.95f)+
                Stone(13,11.5f,3,4.5f,1.5f),
            518=>Stone(10,3.5f,6,3.5f,1.65f)+Stone(3,10,3,6,2.15f)+Stone(10,11,4.5f,4.5f,1.4f),
            542=>Stone(10,4,6,4,1.8f),
            543=>Stone(8,4,7,4,1.6f),
            // Less common outdoor and alternate-sheet courses use the
            // same fitted stone family, selected once per atlas frame.
            _=>row switch {
                0=>Stone(6+frame%5,10,6,6,2.25f),
                1 or 2=>Stone(6+frame%5,7,6,7,2.9f)+Stone(frame%2==0?3:13,13,3,3,1.35f),
                _=>Stone(6+frame%5,4,6,4,1.85f)
            }
        };
        return MathF.Round(z*32)/32;
    }
}
