using System.IO.Compression;
using System.Numerics;
using StardewPBR;
using static StardewPBR.Terrain;

if(args is ["--buildings",var target])
{
    BuildingBake.Write(target);
    return;
}
if(args.Length!=1)throw new ArgumentException("Specify the output .bin.gz file.");
var keys=TerrainCatalog.Registered().Append(TerrainCatalog.FloorGrid).ToArray();
var sections=new List<IndexedModel>();
var addresses=new Dictionary<SpriteKey,int>();
foreach(var (address,cells) in Sections.Bake())
{
    var model=TileAuthor.Mesh(cells);
    int id=sections.FindIndex(m=>m.Vertices.AsSpan().SequenceEqual(model.Vertices) &&
        m.Indices.AsSpan().SequenceEqual(model.Indices));
    if(id<0){id=sections.Count;sections.Add(model);}
    addresses.Add(address,id);
}
// Finish the archive in memory so a bad model cannot truncate the last good bake.
using var stream=new MemoryStream();
using(var archive=new GZipStream(stream,CompressionLevel.SmallestSize,leaveOpen:true))
using(var file=new BinaryWriter(archive))
{
    file.Write(TerrainCatalog.Version);
    file.Write(SpriteTile.Rise);
    // Several sprite IDs have identical bodies. Store each buffer once
    // without collapsing sprite identities or rebuilding any positions.
    var entries=keys.Select(key=>(key,model:new TileAuthor(key).Build()))
        .Concat(sections.Select((model,i)=>(key:new SpriteKey(Section.Body,i),model))).ToArray();
    var vertices=new Dictionary<string,int>(StringComparer.Ordinal);
    var triangles=new Dictionary<string,int>(StringComparer.Ordinal);
    file.Write(entries.Length);
    foreach(var (key,model) in entries)
    {
        file.Write(key.Family);
        file.Write(key.Id);
        file.Write(model.Vertices.Length);
        Buffer(vertices,w=>{foreach(var v in model.Vertices){w.Write(v.X);w.Write(v.Y);w.Write(v.Z);}});
        Buffer(triangles,w=>{foreach(int i in model.Indices)w.Write(checked((ushort)i));});
    }
    void Buffer(Dictionary<string,int> pool,Action<BinaryWriter> encode)
    {
        using var bytes=new MemoryStream();
        using(var w=new BinaryWriter(bytes))encode(w);
        var data=bytes.ToArray();
        var signature=Convert.ToBase64String(data);
        if(pool.TryGetValue(signature,out int id)){file.Write(id);return;}
        file.Write(pool.Count);
        pool.Add(signature,pool.Count);
        file.Write(data);
    }
    file.Write(addresses.Count);
    foreach(var (a,id) in addresses){file.Write(a.Family);file.Write(a.Id);file.Write(id);}
    var sides=keys.Select(k=>(key:k,planes:new TileAuthor(k).Returns()))
        .Where(p=>p.planes.Count!=0).Concat(TileAuthor.Masonry()).ToArray();
    file.Write(sides.Length);
    void Point(Vector3 p){file.Write(p.X);file.Write(p.Y);file.Write(p.Z);}
    foreach(var (key,planes) in sides)
    {
        file.Write(key.Family);file.Write(key.Id);file.Write(checked((ushort)planes.Count));
        foreach(var f in planes){Point(f.A);Point(f.B);Point(f.C);Point(f.D);file.Write(f.Floor);}
    }
}
var data=stream.ToArray();
data[9]=255; // Normalize gzip's OS field for cross-platform builds.
File.WriteAllBytes(args[0],data);
Console.WriteLine($"Baked {keys.Length-1} indexed sprites, {sections.Count} shared sections and one ground stencil grid.");

sealed class TileAuthor
{
    readonly SpriteKey Key;
    readonly ReliefKind Kind;
    readonly int Row;
    int Rise=>Key.Family==SpriteTile.Sweep?Key.Id/4096:
        Key.Family==CliffSpan.Rim?(int)CliffSpan.Rise(Key.Id/4096):
        Key.Family==SpriteTile.TallRim?2*SpriteTile.Rise:SpriteTile.Rise;

    internal TileAuthor(SpriteKey key)
    {
        Key=key;
        (Kind,Row)=SpriteTile.Profile(key);
    }

    internal IndexedModel Build()=>Mesh(Cells());
    BankCell[] Cells()
    {
        var key=Key;
        var Boundary=CliffBoundary.For(SpriteTile.RimSource(key),Kind);
        bool Front=Kind is ReliefKind.Face or ReliefKind.Cap;
        int TreadEnd=key is {Family:"town",Id:998 or 999}?5:16;
        var cells=new BankCell[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            // A turned sweep exits at the outer corner. Give the final texel
            // to the high field all the way to the lateral join. Extending
            // the low socket into the landing would split flat soil.
            if(v==15 && Key.Family==SpriteTile.Sweep && Boundary is {Rear:true})
            {
                cells[v*16+u]=new(Rise,Rise,Rise,Rise);
                continue;
            }
            float z=Boundary is { Rear:true } edge && v>=edge.FirstUpper(u)?Rise:0;
            // Keep both endpoints of a texel on its own side of the cut.
            // Different heights at the same source X are separate vertices.
            // Nothing joins them along the game's projection ray.
            if(Boundary is {Rear:true} turn && (turn.LowerPort>=0 || turn.North>=0))
            {
                bool incoming=turn.North>=0;
                bool alongSide=incoming?v<CliffBoundary.Lip:turn.Turn?v>=CliffBoundary.Lip:
                    v==15;
                int side=incoming?turn.North:turn.LowerPort;
                if(alongSide)z=Outside(side==CliffBoundary.Right?15-u:u)?0:Rise;
                cells[v*16+u]=new(z,z,z,z);
                continue;
            }
            if(Kind==ReliefKind.Flight)
            {
                float a=Reconstruction.Game.StairRise(Math.Max(0,TreadEnd-StairTreads.Row(key,v)));
                float b=Reconstruction.Game.StairRise(Math.Max(0,TreadEnd-StairTreads.Row(key,v+1)));
                cells[v*16+u]=new(a,a,b,b);
                continue;
            }
            cells[v*16+u]=Front || Kind is ReliefKind.EastHigh or ReliefKind.WestHigh?new(Z(u,v,u),Z(u+1,v,u),Z(u+1,v+1,u),Z(u,v+1,u)):new(z,z,z,z);
        }
        return cells;
    }

    // Author the solid sides from the ports of each reusable asset.
    // Neither map placement nor visibility/alpha participates in this pass.
    // At a rear lip the lower floor continues under the terrace until the
    // vertical plane through the upper socket. A side faces along +/- X.
    // Modular end stones. The leading upper corner is the datum, with
    // depth into the hillside and a vertical face down to the foundation.
    internal static IEnumerable<(SpriteKey key,List<TerrainCatalog.ReturnFace> planes)> Masonry()
    {
        // Side liners and floor form an open section. No panel crosses
        // the route taken by a train. +Y looks toward the track.
        int z=RailStationArt.Clearance;
        var walls=new List<TerrainCatalog.ReturnFace>{
            new(new(16,0,0),new(0,0,0),new(0,0,z),new(16,0,z),false),
            new(new(0,32,0),new(16,32,0),new(16,32,z),new(0,32,z),false),
        };
        yield return (CliffBlock.Lining,walls);
        // Only the hidden continuation of the track needs a floor.
        // The sleeper instance and the foot of the wall own the rest.
        yield return (CliffBlock.Bore,new(walls){
            new(new(0,0,0),new(16,0,0),new(16,32,0),new(0,32,0),true)});
        for(int length=1;length<=CliffBlock.Limit;length*=2)
        for(int height=1;height<=CliffBlock.Limit;height*=2)
        {
            Vector3 a=new(0,-length,-height),b=new(0,0,-height),c=new(),d=new(0,-length,0);
            Vector3 corner=new(0,0,-height),across=new(length,0,0);
            yield return (CliffBlock.Key(CliffBlock.Front,length,height),
                new(){new(corner,Vector3.Zero,across,corner+across,false)});
            yield return (CliffBlock.Key(1,length,height),new(){new(a,b,c,d,false)});
            yield return (CliffBlock.Key(-1,length,height),new(){new(b,a,d,c,false)});
        }
    }

    internal List<TerrainCatalog.ReturnFace> Returns()
    {
        var parts=new List<TerrainCatalog.ReturnFace>();
        var edge=CliffBoundary.For(SpriteTile.RimSource(Key),Kind);
        // A shelf turns a front into a side. The exposed sliver of front
        // descends one row at a time, but it is not the base of the side.
        // The entire return bears on the same low datum at the far edge.
        int stone=LowCourse.Profile(Key);
        if(LowCourse.Is(Key) && stone is 368 or 371 or 373 or 374 or 384 or 387 or 389 or 390)
        {
            bool left=stone is 368 or 373 or 384 or 389;
            int x=left?CliffBoundary.Left:CliffBoundary.Right;
            int start=LowCourse.Rise;
            int end=stone switch {
                373 or 374=>start+3,
                384 or 387=>start+3,
                _=>start+16
            };
            if(stone is 373 or 374)(start,end)=(start+3,start+16);
            Vector3 a=new(x,start,0),b=new(x,end,0);
            Vector3 c=new(x,end,LowCourse.Rise),d=new(x,start,LowCourse.Rise);
            parts.Add(left?new(b,a,d,c,false):new(a,b,c,d,false));
            return parts;
        }
        // These paired lintels frame the two open floor columns. The
        // underside points down and each inner jamb faces into the cave.
        // Leave both the open end and the painted floor unobstructed.
        if(Key is {Family:"island_tilesheet_1",Id:1307 or 1308})
        {
            bool west=Key.Id==1307;
            int x=west?0:16;
            const int depth=32;
            var cell=Cells()[west?240:255];
            float z=cell.D,front=z+16,back=front-depth;
            Vector3 a=new(x,back,0),b=new(x,front,0),c=new(x,front,z),d=new(x,back,z);
            parts.Add(west?new(a,b,c,d,false):new(b,a,d,c,false));
            parts.Add(new(new(0,back,z),new(0,front,z),new(16,front,z),new(16,back,z),false));
        }
        int side=SpriteTile.Shelf(Key);
        if(side!=0)
        {
            int x=side>0?1:15;
            Vector3 a=new(x,Rise,0),b=new(x,Rise+16,0);
            Vector3 c=new(x,Rise+16,Rise),d=new(x,Rise,Rise);
            parts.Add(side<0?new(a,b,c,d,false):new(b,a,d,c,false));
            return parts;
        }
        // The last pixel of a terminal stone is already the path.
        // The adjacent vertical face still has a solid end even though
        // there is no horizontal tread from which to hang a side.
        if(SpriteTile.EndSide(Key) is not 0 and var normal)
        {
            bool east=normal>0;
            int x=east?15:1;
            var edgeCells=Cells();
            float z=edgeCells[east?14:1].A;
            float baseZ=edgeCells[240+(east?14:1)].D;
            if(z>baseZ)
            {
                Vector3 a=new(x,z-32,baseZ),b=new(x,z,baseZ),c=new(x,z,z),d=new(x,z-32,z);
                parts.Add(east?new(a,b,c,d,false):new(b,a,d,c,false));
            }
        }
        if(edge==null && !(Kind==ReliefKind.Face && SpriteTile.NativeRole(Key)==TerrainRole.Crest) &&
            !CliffSpan.End(Key))return parts;
        var cells=Cells();
        for(int y=0;y<16;y++)
        for(int x=1;x<16;x++)
        {
            var a=cells[y*16+x-1];var b=cells[y*16+x];
            if(a.B==b.A && a.C==b.D)continue;
            bool west=a.B+a.C>b.A+b.D;
            float t=west?a.B:b.A,s=west?a.C:b.D;
            float low=Math.Min(Math.Min(t,s),Math.Min(west?b.A:a.B,west?b.D:a.C));
            // A corner block stands on its own foundation, also behind
            // the adjacent front face where its visible foot is higher.
            if(Key.Family is CliffSpan.West or CliffSpan.East || CliffSpan.Grade(Key))low=0;
            if(s+1<=t || t==low && s==low)continue;
            Vector3 h0=new(x,y+t,t),h1=new(x,y+1+s,s);
            Vector3 l0=new(x,h0.Y,low),l1=new(x,h1.Y,low);
            parts.Add(west?new(l0,l1,h1,h0,false):new(l1,l0,h0,h1,false));
        }
        // A diagonal reaching the exact tile corner has a one-pixel
        // riser on the outer edge. Its mate is part of the next asset.
        // Both runs keep a level top and a vertical return all the way
        // to the common knot, including the concealed floor behind it.
        // A straight side retains its low edge through the full tile.
        bool straight=Key.Family==SpriteTile.Sweep && edge is {Rear:false};
        if(edge is not {Rear:true} && !straight)return parts;
        void End(int x,int y,bool westHigh)
        {
            Vector3 a=new(x,y+Rise,0),b=new(x,y+1+Rise,0);
            var c=b+new Vector3(0,0,Rise);var d=a+new Vector3(0,0,Rise);
            parts.Add(westHigh?new(a,b,c,d,false):new(b,a,d,c,false));
        }
        if(edge is {West:0})End(0,0,true);
        if(edge is {East:0})End(16,0,false);
        if(Key.Family==SpriteTile.Sweep && !straight)
        {
            if(edge?.LowerPort==CliffBoundary.Right)End(16,15,true);
            else End(0,15,false);
        }
        for(int y=1;y<=(straight?16:15);y++)
        for(int x=0;x<16;x++)
        {
            var north=cells[(y-1)*16+x];var south=y<16?cells[y*16+x]:new(Rise,Rise,Rise,Rise);
            if(south.A<=north.D)continue;
            float foot=north.D,top=south.A;
            Vector3 a=new(x,y+foot,foot),b=new(x+1,y+foot,foot);
            Vector3 c=new(x+1,y+top,foot),d=new(x,y+top,foot);
            parts.Add(new(a,b,c,d,true));
            parts.Add(new(d,c,new(x+1,y+top,top),new(x,y+top,top),false));
        }
        return parts;
    }

    internal static IndexedModel Mesh(BankCell[] cells)
    {
        // Fixed pairs per texel let a stencil select original index ranges
        // even when a single exposed pixel sits inside a flat region.
        var builder=new MeshBuilder();
        for(int i=0;i<cells.Length;i++)
        {
            int x=i%16,y=i/16;
            var c=cells[i];
            builder.Quad(new(x,y+c.A,c.A),new(x+1,y+c.B,c.B),
                new(x+1,y+1+c.C,c.C),new(x,y+1+c.D,c.D));
        }
        var model=builder.Finish();
        if(model.Indices.Length!=256*6)throw new InvalidDataException("Expected a complete tile");
        return model;
    }

    // Author both sockets in source space. A constant lip minus the
    // source row puts every wall texel at the same physical depth.
    static float ShortStone(int id,int x,int y,int column)
    {
        const int high=LowCourse.Rise,lip=3;
        int forward=LowCourse.Forward(id);
        if(forward!=id)return ShortStone(forward,16-x,y,15-column);
        static int Wall(int row)=>Math.Clamp(high+lip-row,0,high);
        int side=id is 371 or 374 or 387 or 390 or 403?15-column:column;
        return id switch {
            368 or 371 or 389 or 390=>side<CliffBoundary.Left?0:high,
            384 or 387=>side<CliffBoundary.Left?0:Wall(y),
            400 or 403=>side<CliffBoundary.Left?0:Wall(y+16),
            373 or 374=>side<CliffBoundary.Left?Wall(y):high,
            376 or 392 or 408=>Wall(y+id-376-(x+1)/2),
            377 or 393 or 409=>Wall(y+id-377-8-(x+1)/2),
            381 or 397 or 413=>Wall(y+id-381-(17-x)/2),
            380 or 396 or 412=>Wall(y+id-380-8-(17-x)/2),
            404 or 420 or 436 or 452=>Math.Clamp(SpriteTile.Rise-y-(id-404),0,SpriteTile.Rise-x),
            421 or 437 or 453=>Math.Clamp(SpriteTile.Rise-y-(id-405)+(lip*x+8)/16,0,40-x),
            438 or 454=>Wall(y+id-438-x),
            455=>Wall(y-x),
            388 or 391 or 401 or 402 or 410 or 411 or 433 or 434=>Wall(y+16),
            _=>Wall(y)
        };
    }

    float Z(int u,int v,int column)
    {
        if(LowCourse.Is(Key))return ShortStone(LowCourse.Profile(Key),u,v,column);
        // Inverse projection: a diagonal changes the plan position of
        // both rails. It does not change the height of the plateau.
        int id=SpriteTile.RimSource(Key).Family=="outdoorsTileSheet"?Key.Id:-1;
        if(DiagonalCourse.Model(Key))
        {
            var original=DiagonalCourse.Original(Key);
            int stone=original.Family=="outdoorsTileSheet"?original.Id:-1;
            float z0=(DiagonalCourse.Pitch(Key) switch {
                1=>8-u*.5f,2=>16-u*.5f,_=>DiagonalCourse.Mirrored(Key)?16-u:u
            })-v;
            float relief=ReliefDepth(stone,u,v,SpriteTile.Profile(original).Row,original.Id);
            if(DiagonalCourse.Inclined(Key))
            {
                int side=DiagonalCourse.Mirrored(Key)?16-u:u;
                return side+(Key.Family==DiagonalCourse.Toe?
                    Math.Max(0,CliffSpan.Foot-v+relief):-v+relief);
            }
            // The far abutment is half a pitch above the through
            // stone. A full diagonal meets its flat seat over two rows.
            if(DiagonalCourse.Pitch(Key)==DiagonalCourse.Straight)return 16-v+relief;
            float rail=8-u*.5f;
            if(DiagonalCourse.Pitch(Key)==DiagonalCourse.HighToe)return Math.Max(rail,z0+8+relief);
            if(DiagonalCourse.Pitch(Key)==DiagonalCourse.LowToe)return Math.Max(0,rail-v+relief);
            if(DiagonalCourse.Pitch(Key)==3)
                return Math.Min((original.Id==368?8:0)-u*.5f,z0+relief);
            if(Key.Family==DiagonalCourse.Sill)return Math.Max(0,relief*.25f);
            if(Key.Family==DiagonalCourse.Cap)return Math.Min(0,z0+relief);
            if(Key.Family==DiagonalCourse.Toe)return Math.Max(0,z0+relief);
            return z0+relief;
        }
        if(Key.Family==CliffSpan.Shoulder)
        {
            int distance=DiagonalCourse.Direction(new("outdoorsTileSheet",Key.Id))>0?u:16-u;
            return Math.Max(0,16-Math.Max(distance,v-ReliefDepth(Key.Id,u,v,0,Key.Id)));
        }
        if(CliffSpan.Alternate(Key))
        {
            int travel=Key.Id==396?16*2+u+v:16*2+v;
            float plane=Math.Max(0,Rise-travel);
            return plane==0?0:plane+ReliefDepth(Key.Id,u,v,Row,Key.Id);
        }
        if(Key.Family==CliffSpan.Base)
        {
            int frame=Key.Id<4096?Key.Id:-1;
            return Math.Max(0,CliffSpan.Foot-v+ReliefDepth(frame,u,v,Row,Key.Id));
        }
        if(CliffSpan.Middle(Key))
        {
            int frame=Key.Family==CliffSpan.Through?Key.Id:-1;
            return (16-v)*CliffSpan.Pitch/16+ReliefDepth(frame,u,v,Row,Key.Id);
        }
        if(CliffSpan.End(Key))
        {
            var original=CliffSpan.EndSource(Key);
            int frame=original.Family=="outdoorsTileSheet"?original.Id:-1;
            if(Outside(Key.Family==CliffSpan.LeftEnd?column:15-column))return 0;
            float z0=CliffSpan.Rise(CliffSpan.Remaining(Key))-v;
            float sculpt=ReliefDepth(frame,u,v,SpriteTile.Profile(original).Row,original.Id);
            if(Row==0)sculpt+=Crown(frame,u,v);
            return Math.Max(0,z0+Math.Min(sculpt,Row==0?v:float.MaxValue));
        }
        if(CliffSpan.SaddleModel(Key))
        {
            int length=Key.Id/CliffSpan.SaddleStride,stage=Key.Id%CliffSpan.SaddleStride;
            float distanceLeft=stage==0?CliffSpan.SaddleCount(length)*8:stage*8-v*.5f;
            float high=CliffSpan.Rise(length);
            return Outside(Key.Family==CliffSpan.SaddleWest?15-column:column)
                ? Math.Max(Rise,high-distanceLeft):high+Math.Min(Rise,distanceLeft);
        }
        if(CliffSpan.Corner(Key))
        {
            int length=Key.Id/CliffSpan.Stride,row=Key.Id%CliffSpan.Stride;
            if(CliffSpan.Grade(Key))
            {
                // Along the wall, the inner edge is vertical. The outer
                // grass follows a single incline to the next low crest.
                int runout=16*(length-row)-v;
                if(Outside(Key.Family==CliffSpan.WestGrade?15-column:column))return runout;
                return Rise+runout*(16*length-Rise)/(16f*length);
            }
            if(CliffSpan.Rising(Key))v=16-v;
            float high=CliffSpan.Rise(length);
            float along=row==0 ? high-(Rise-SpriteTile.ProfileHeight(56-v)):
                Math.Max(0,high-(16*row+v)*CliffSpan.Pitch/16);
            int edgeColumn=Key.Family is CliffSpan.West or CliffSpan.UpWest?15-column:column;
            if(row>length)high+=(row==length+1?1:-1)*CliffSpan.Foot*v/16;
            return Outside(edgeColumn)?along:high;
        }
        if(DoubleCourse.Variant(Key))
        {
            // Equal straight sockets on all four edges. Keep the same
            // sculpted relief as the source inside the fixed infill pitch.
            int frame=Key.Family=="rockInfill"?Key.Id:-1;
            float relief=ReliefDepth(frame,u,v,Row,Key.Id);
            return 16-v+relief;
        }
        if(Kind is ReliefKind.EastHigh or ReliefKind.WestHigh)
        {
            bool left=Kind==ReliefKind.EastHigh;
            if(Outside(left?column:15-column))
            {
                if(Key.Family is not (TrackBeds.East or TrackBeds.West))return 0;
                float along=Math.Clamp((16*Key.Id+v)/(16f*TrackBeds.Stages),0,1);
                return TrackBeds.Shelf*(1-along);
            }
            if(Key.Family is TrackBeds.East or TrackBeds.West)return TrackBeds.Shelf;
            if(id is not (391 or 394 or 416 or 419))return Rise;
            // Restrict the shallow rock detail to the shelf.
            int inset=left?u:16-u;
            float shoulder=Math.Clamp((inset-2)/2f,0,1)*Math.Clamp((6-inset)/2f,0,1);
            return Rise-shoulder*Math.Min(v,16-v)*.25f;
        }
        float shift=id switch {
            342 or 367 or 392 or 417 or 442=>-u*.5f,
            368 or 393 or 418 or 443=>8-u*.5f,
            747=>u*.5f,
            425=>16-u,
            299 or 324 or 349 or 922 or 440 or 464 or 489 or 514 or 539=>u*.5f,
            465 or 490 or 515 or 540=>u*.5f-8,
            // A descending diagonal crosses the full cell. Its north
            // and west are the upper shelf. East and south share the
            // same sixteen samples as a straight descending course.
            296 or 321 or 346 or 371=>16-u,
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
        if(id==465)remaining-=8-v*.5f;
        if(id is 470 or 495 or 496 or 520 or 521 or 522 or >=545 and <=548)
        {
            float taper=Math.Clamp((64-Row*16-v)*Rise/64f+ReliefDepth(id,u,v,Row,Key.Id)*.8f,0,height);
            return id==470?LipHeight(id,u,v,taper):taper;
        }
        // Fixed binary fractions make adjoining sockets exactly equal.
        // Leave the turf and base planar. Shape the pictured stones
        // inside their frame, with zero displacement on all four joins.
        float z=SpriteTile.ProfileHeight(remaining);
        if(id is 425 or 296 or 321 or 346 or 371)
        {
            if(z>=Rise || z<=0)return z;
            return Math.Clamp(z+ReliefDepth(id,u,v,Row,Key.Id)*Math.Min(1,(Rise-z)/3),0,Rise);
        }
        float bevel=ReliefDepth(id,u,v,Row,Key.Id);
        float rock=Math.Clamp(z+bevel+Crown(id,u,v),0,height);
        if(id is >=1906 and <=1908 or >=1931 and <=1933 or >=1956 and <=1958)
            return FarmShrine.Surface((id-1906)%25*16+u,(Row-1)*16+v,rock);
        // A turn exposes the edge of the ordinary front course.
        // The adjoining shelf and lower ground are independent planes.
        return id switch {
            747=>LipHeight(id,u,v,rock),
            440=>LipHeight(id,u,v,rock),
            291 or 316 or 341 or 366=>Outside(column)?rock:Rise,
            294 or 319 or 344 or 369=>Outside(15-column)?rock:Rise,
            441 or 445 or 466 or 491 or 516 or 541=>Outside(column)?0:rock,
            444 or 469 or 494 or 519 or 544=>Outside(15-column)?0:rock,
            _=>rock
        };
    }

    // The sloped courses have a horizontal grass shelf in plan. Use
    // the measured grass-to-rock contour, tapering back to the exact
    // four existing edge profiles so mixed neighbours still fit.
    float LipHeight(int id,int u,int v,float face)
    {
        if(u==0 || u==16 || v==0 || v==16)return face;
        ReadOnlySpan<byte> lip=id==747?
            stackalloc byte[]{0,4,4,8,14,12,12,14,15}:id==440?
            stackalloc byte[]{7,8,10,11,11,12,12,14,15}:stackalloc byte[]{0,2,6,8,9,10,11,13,15};
        float start=(lip[u/2]+lip[(u+1)/2])*.5f;
        float strength=Math.Min(1,Math.Min(u,16-u)/3f);
        float top=id==470?Rise*(1-u/64f):Rise;
        float bottom=id==470?Rise*.75f:SpriteTile.ProfileHeight(40+u*.5f);
        // Do not fold the face to reach a late lip. A projected
        // texel may span at most two units of vertical drop.
        if(id is 440 or 747)
        {
            // A short 440 sits on 324. Its turf ends later than the
            // long diagonal, while the bottom edge must still meet 324.
            start=Math.Min(start+1.5f,16-(top-bottom)/1.96f);
        }
        else start=Math.Min(start,16-(top-bottom)/1.875f);
        float t=Math.Clamp((v-start)/(16-start),0,1);
        return face+(top+(bottom-top)*t-face)*strength;
    }


    // The outer column ends on the lower surface. The adjoining
    // column keeps its entire upper edge, even at the same source X.
    static bool Outside(int inset)=>inset==0;

    // Native turf-to-stone boundaries, sampled every two columns.
    // Hold the grass horizontal up to the lip and bring the rock back
    // under it before the next row of sprites. Zero offsets on all four
    // ports keep repeated, mirrored and alternating stones interchangeable.
    static float Crown(int id,int u,int v)
    {
        if(v==0 || v==16 || u==0 || u==16)return 0;
        ReadOnlySpan<char> lip=id switch {
            290=>"011111220",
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

    // The structural plane of each middle course is vertical. A stone can have
    // an underside in plan while its face is still single-valued in the
    // game projection. Moving Y and Z together keeps the stencil exact.
    // Keep all four ports and the two-pixel return clear for joining.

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
