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
var keys=TerrainCatalog.Registered().Append(TerrainCatalog.FloorGrid)
    .Concat(TerrainCatalog.Flanks()).ToArray();
// Finish the archive in memory so a bad model cannot truncate the last good bake.
using var stream=new MemoryStream();
using(var archive=new GZipStream(stream,CompressionLevel.SmallestSize,leaveOpen:true))
using(var file=new BinaryWriter(archive))
{
    file.Write(TerrainCatalog.Version);
    file.Write(SpriteTile.Rise);
    file.Write(keys.Length);
    foreach(var key in keys)
    {
        var model=new TileAuthor(key).Build();
        file.Write(key.Family);
        file.Write(key.Id);
        file.Write(model.Vertices.Length);
        foreach(var v in model.Vertices){file.Write(v.X);file.Write(v.Y);file.Write(v.Z);}
        foreach(var index in model.Indices)file.Write(checked((ushort)index));
    }
}
var data=stream.ToArray();
data[9]=255; // Normalize gzip's OS field for cross-platform builds.
File.WriteAllBytes(args[0],data);
Console.WriteLine($"Baked {keys.Length-1} indexed sprites and one ground stencil grid.");

sealed class TileAuthor
{
    readonly SpriteKey Key;
    readonly ReliefKind Kind;
    readonly int Row;
    static int Rise=>SpriteTile.Rise;

    internal TileAuthor(SpriteKey key)
    {
        Key=key;
        (Kind,Row)=SpriteTile.Profile(key);
    }

    internal IndexedModel Build()
    {
        var key=Key;
        if(key.Family==TerrainCatalog.Flank)
        {
            // Constant X and a full tile in world Y, from the upper
            // shelf to its own foot. No triangles along a camera ray.
            int x=key.Id<0?1:15,h=Math.Abs(key.Id);
            int a=h+(key.Id<0?0:16),b=h+(key.Id<0?16:0);
            var side=new MeshBuilder();
            side.Quad(new(x,a,h),new(x,b,h),new(x,b,0),new(x,a,0));
            return side.Finish();
        }
        var Boundary=CliffBoundary.For(key,Kind);
        bool Front=Kind is ReliefKind.Face or ReliefKind.Cap;
        int TreadEnd=key is {Family:"town",Id:998 or 999}?5:16;
        var cells=new BankCell[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            float z=Boundary is { Rear:true } edge && v>=edge.FirstUpper(u)?Rise:0;
            // Keep both endpoints of a texel on its own side of the cut.
            // Different heights at the same source X are separate vertices.
            // Nothing joins them along the game's projection ray.
            if(Boundary is {Rear:true} turn && (turn.LowerPort>=0 || turn.North>=0))
            {
                bool incoming=turn.North>=0;
                bool alongSide=incoming?v<CliffBoundary.Lip:turn.Turn?v>=CliffBoundary.Lip:v==15;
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
        if(model.Indices.Length!=256*6)throw new InvalidDataException(key.ToString());
        return model;
    }

    float Z(int u,int v,int column)
    {
        // Inverse projection: a diagonal changes the plan position of
        // both rails. It does not change the height of the plateau.
        int id=Key.Family=="outdoorsTileSheet"?Key.Id:-1;
        if(CliffSpan.Bend(Key))
        {
            // A right-angle structural face turning one tile in plan.
            // The toe and the next stone both meet the horizontal soil.
            int step=Key.Id/CliffSpan.Stride,row=Key.Id%CliffSpan.Stride;
            float offset=step*(Key.Family==CliffSpan.GoEast?16-u:u);
            if(row>=CliffSpan.CapRow)
            {
                float down=(row-CliffSpan.CapRow)*CliffSpan.Pitch+v+offset-step*CliffSpan.Pitch;
                return Math.Min(0,ReliefDepth(-1,u,v,Row,Key.Id)-down);
            }
            float z0=CliffSpan.Foot+row*CliffSpan.Pitch-offset-v;
            return z0<=0?0:Math.Max(0,z0+ReliefDepth(-1,u,v,Row,Key.Id));
        }
        if(CliffSpan.Alternate(Key))
        {
            // In a two-piece diagonal crest the first frame drops only
            // eight rows at the west edge. Both halves share the same
            // plane, which reaches the ordinary upright at its east end.
            if(Key.Id is 440 or 465)
            {
                float down=(Key.Id==440?0:16)+v-8-u*.5f;
                float z0=Math.Clamp(Rise-down,0,Rise);
                float rock0=Math.Min(Rise,z0+ReliefDepth(Key.Id,u,v,0,Key.Id));
                return Key.Id==440?LipHeight(Key.Id,u,v,rock0,8):rock0;
            }
            int travel=Key.Id==396?16*2+u+v:16*2+v;
            float plane=Math.Max(0,Rise-travel);
            return plane==0?0:plane+ReliefDepth(Key.Id,u,v,Row,Key.Id);
        }
        if(CliffSpan.Middle(Key))
        {
            int frame=Key.Family==CliffSpan.Through?Key.Id:-1;
            return (16-v)*CliffSpan.Pitch/16+ReliefDepth(frame,u,v,Row,Key.Id);
        }
        if(CliffSpan.Corner(Key) || CliffSpan.End(Key))
        {
            int length=Key.Id/CliffSpan.Stride,row=Key.Id%CliffSpan.Stride;
            if(CliffSpan.Rising(Key))v=16-v;
            float high=CliffSpan.Rise(length);
            float along=row==0 ? high-(Rise-SpriteTile.ProfileHeight(56-v)):
                Math.Max(0,high-(16*row+v)*CliffSpan.Pitch/16);
            if(CliffSpan.End(Key))
            {
                int edge=Key.Family==CliffSpan.LeftEnd?column:15-column;
                float face=along+ReliefDepth(-1,u,v,Row,row);
                return Outside(edge)?0:Math.Max(0,face);
            }
            int edgeColumn=Key.Family is CliffSpan.West or CliffSpan.UpWest?15-column:column;
            return Outside(edgeColumn)?along:high;
        }
        if(DoubleCourse.Variant(Key))
        {
            // Equal straight sockets on all four edges. Keep the same
            // sculpted relief as the source inside the fixed infill pitch.
            int frame=Key.Family=="rockInfill"?Key.Id:-1;
            float relief=ReliefDepth(frame,u,v,Row,Key.Id);
            return (16-v)*Rise/64f+relief;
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
        if(id is 296 or 321 or 346 or 371)
        {
            if(z>=Rise || z<=0)return z;
            return Math.Clamp(z+ReliefDepth(id,u,v,Row,Key.Id)*Math.Min(1,(Rise-z)/3),0,Rise);
        }
        float bevel=ReliefDepth(id,u,v,Row,Key.Id);
        float rock=Math.Clamp((z+bevel+Crown(id,u,v))*Rise/54f,0,height);
        if(id is >=1906 and <=1908 or >=1931 and <=1933 or >=1956 and <=1958)
            return FarmShrine.Surface((id-1906)%25*16+u,(Row-1)*16+v,rock);
        // A turn exposes the edge of the ordinary front course.
        // The adjoining shelf and lower ground are independent planes.
        return id switch {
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
    float LipHeight(int id,int u,int v,float face,int extra=0)
    {
        if(u==0 || u==16 || v==0 || v==16)return face;
        ReadOnlySpan<byte> lip=id==440?
            stackalloc byte[]{7,8,10,11,11,12,12,14,15}:stackalloc byte[]{0,2,6,8,9,10,11,13,15};
        float start=(lip[u/2]+lip[(u+1)/2])*.5f;
        float strength=Math.Min(1,Math.Min(u,16-u)/3f);
        float top=id==470?Rise*(1-u/64f):Rise;
        float bottom=id==470?Rise*.75f:SpriteTile.ProfileHeight(40+extra+u*.5f)*Rise/54f;
        // Do not fold the face to reach a late lip. A projected
        // texel may span at most two units of vertical drop.
        if(id==440)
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

    // The painted middle courses are nearly vertical. A stone can have
    // an underside in plan while its face is still single-valued in the
    // game projection. Moving Y and Z together keeps the stencil exact.
    // Keep all four ports and the two-pixel return clear for joining.

    internal static float ReliefDepth(int id,int u,int v,int row=0,int frame=0)
    {
        if(u==0 || u==16 || v==0 || v==16)return 0;
        // Elliptical masses follow the broad light patches between the
        // painted fissures. The two exposed end columns are mirror images.
        float x=id is 373 or 491 or 516 or 291 or 316 or 341 or 366 or 441 or 445 or 466 or 541?16-u:u;
        float Stone(float cx,float cy,float rx,float ry,float depth)
        {
            float dx=(x-cx)/rx,dy=(v-cy)/ry;
            float t=Math.Max(0,1-dx*dx-dy*dy);
            return depth*t*t;
        }
        float z=id switch {
            // Rising and falling bends. Heights are in the same units as
            // the straight course. Each ellipse follows a painted boulder.
            // The first pair is mirrored. All six fragments repeat as
            // wall fill, with larger stones centred on their lit edges.
            372 or 373=>Stone(10,3,5,3,1.8f)+Stone(5,11,5,4,2.35f)+Stone(12,13,4,3,1.7f),
            398=>Stone(8,9,5,6,3.1f)+Stone(3,5,3,4,1.45f)+Stone(12,2,4,2,1.25f),
            602=>Stone(9,4,4,4,2.45f)+Stone(4,11,4,3,1.8f)+Stone(12,13,3,3,1.6f),
            797=>Stone(8,6,5,6,3.25f)+Stone(3,14,3,2,1.3f),
            823=>Stone(8,8,4,4,2.5f)+Stone(12,3,3,2,1.25f),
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
