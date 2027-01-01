using StardewPBR;
using System.Numerics;

// Compare the emitted triangles with original native layers. A matching
// game/Atlas fingerprint alone cannot catch a shared ownership error.
internal static class RoomChecks
{
    static readonly HashSet<RoomKey> checkedSources=new();
    static readonly HashSet<(RoomKey,string)> isolated=new();
    internal static int Sources=>checkedSources.Count;
    internal static int Views=>isolated.Count;

    // Include alternate animation frames and decoration choices absent
    // from the stock layouts. Compare each source once against the sheet.
    internal static int Catalog(Dictionary<string,Sheet> sheets)
    {
        var buffers=new HashSet<Facet[]>();
        int count=0;
        foreach(var asset in RoomSprite.All)
        {
            var key=asset.Key;
            if(asset.Faces.Length>0 && !buffers.Add(asset.Faces))
                throw new InvalidDataException($"{key} borrows another sprite's triangles");
            var art=sheets["Maps/"+key.Sheet];
            int u=key.Tile%key.Columns*16,v=key.Tile/key.Columns*16;
            bool painted=false;
            for(int j=0;j<16;j++)
            for(int i=0;i<16;i++)
            {
                byte alpha=art.Bytes[4*((v+j)*art.Width+u+i)+3];
                painted|=alpha!=0;
                if(asset.Upright.Hit(i,j,out _,out _)!=(alpha>=128))
                    throw new InvalidDataException($"{key} coverage mismatch at {i},{j}");
            }
            if(asset.Overlay!=(painted && asset.Faces.Length==0))
                throw new InvalidDataException($"{key} has inconsistent translucent paint");
            count++;
        }
        return count;
    }

    internal static (int placements,int distinct,int empty,int overlays,int floors,int joins,int seams) Check(
        xTile.Map map,Scene scene,WorldMesh mesh,Dictionary<string,Sheet> sheets,byte[] layers)
    {
        var frame=scene.Frame;
        var pieces=frame.World.RoomTiles;
        int total=0,empty=0,overlays=0,floors=0,joins=0,seams=0;
        var panels=new Dictionary<(int X,int Y),RoomDraw>();
        var floorQuads=mesh.Ground.Where(p=>p.N==Vector3.UnitZ && p.A.Z==0 && p.B.Z==0 &&
            p.C.Z==0 && p.D.Z==0).Select(p=>(p.A,p.B,p.C,p.D)).ToHashSet();
        var keys=new HashSet<RoomKey>();
        for(int l=0;l<map.Layers.Count;l++)
        {
            var layer=map.Layers[l];
            string name=layer.Id;
            if(!name.StartsWith("Back") && !name.StartsWith("Buildings") && !TerrainSpriteMap.Foreground(name))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                if(MapTerrain.FirstFrame(layer.Tiles[x,y]) is not { } tile || tile.TileIndex<0)continue;
                total++;
                var a=tile.TileSheet;
                var key=new RoomKey(IndoorWall.AtlasKey(a.ImageSource),a.SheetWidth,tile.TileIndex);
                void Fail(string error)=>throw new InvalidDataException($"{key} {name} ({x},{y}) {error}");
                if(!pieces.TryGetValue((x,y,name),out var piece) || piece.Asset!=RoomSprite.Get(key))Fail("wrong source");
                keys.Add(key);
                var asset=piece.Asset;
                var art=sheets[Sheet.Key(a.ImageSource)];
                int u=key.Tile%key.Columns*16,v=key.Tile/key.Columns*16;
                int Alpha(int col,int row)=>art.Bytes[4*((v+row)*art.Width+u+col)+3];
                checkedSources.Add(key);
                if(asset.Faces.Length==0)
                {
                    if(asset.Overlay)overlays++;else empty++;
                    if(piece.Standing || piece.Trim!=null)Fail("transparent solid");
                    continue;
                }
                var draw=RoomDraw.Select(scene,piece);
                if(draw.Faces.Length==0)Fail("missing triangles");
                if(piece.Standing && (draw.Faces!=asset.Upright.WorldFaces ||
                    draw.Faces.Any(f=>f.Normal!=Vector3.UnitY)))Fail("nonvertical wall");
                if(isolated.Add((key,piece.Role)))
                {
                    var (center,diameter)=draw.Bounds();
                    const int size=48;
                    var camera=new Survey(scene.W,scene.H,new(24,35),false,new uint[size*size],
                        lens:new OrbitLens(size,size,center,new(24,24),36/diameter),
                        mesh:mesh,paint:false,calibration:Reconstruction.Game)
                        {OnlyRoomSprite=draw,PickOwners=new int[size*size]};
                    camera.Draw(scene);
                    int hits=0;
                    for(int i=0;i<size*size;i++)
                    {
                        if(camera.SurfaceAt(i%size,i/size)==null)continue;
                        hits++;
                        if(camera.PickOwners[i]!=draw.Owner)Fail("foreign geometry in solo view");
                    }
                    if(hits==0)Fail("empty solo view");
                }
                if(!key.Paper || !piece.Standing)continue;
                // Check physical edge positions after placement, across
                // wallpaper layers and at the common floor contact.
                if(piece.Course is { } course && draw.Offset.Y-asset.Inset!=course.Bottom)
                    Fail("wall moved off its course");
                panels.TryAdd((x,y),draw);
                if(key.Tile%48<32)continue;
                if(!pieces.TryGetValue((x,y,"Back"),out var floor) || !floor.Asset.Key.Flooring)continue;
                int edge=16;
                while(edge>0 && Enumerable.Range(0,16).All(i=>Alpha(i,edge-1)<128))edge--;
                if(draw.Offset.Y-asset.Inset!=y*16+edge || draw.Offset.Z!=0)Fail("foot misses the floor");
                bool exposed=false;
                for(int j=edge;j<16;j++)
                for(int i=0;i<16;i++)
                {
                    int n=(y*16+j)*scene.W+x*16+i;
                    if(layers[n]==0 || map.Layers[layers[n]-1].Id!="Back")continue;
                    if(!scene.Ground[n] || frame.World.OrbitMatte?[n]==true || scene.Height[n]!=0 ||
                        scene.SurfaceNormal[n]!=Vector3.UnitZ)Fail($"floor wraps up wall at {i},{j}");
                    exposed=true;
                    floors++;
                }
                if(exposed)
                {
                    var below=RoomDraw.Select(scene,floor);
                    var at=below.Offset;
                    for(int i=0;i<below.Faces.Length;i+=2)
                    {
                        var f=below.Faces[i];
                        if(!floorQuads.Contains((at+f.A,at+f.B,at+f.C,at+below.Faces[i+1].B)))
                            Fail($"missing published floor {floor.Asset.Key}");
                    }
                }
                joins++;
            }
        }
        if(total!=pieces.Count)throw new InvalidDataException("Unexpected interior placements");
        // Inspect the final edge vertices. Neighboring stamps on the
        // same course must meet even when they come from different layers.
        foreach(var ((x,y),a) in panels)
        {
            void Join(int dx,int dy)
            {
                if(!panels.TryGetValue((x+dx,y+dy),out var b) ||
                    a.Piece.Course!.Value.Bottom!=b.Piece.Course!.Value.Bottom) return;
                var edge=(dx!=0?x+1:y+1)*16;
                HashSet<Vector3> Ends(RoomDraw d)
                {
                    var hits=new HashSet<Vector3>();
                    void Add(Vector3 v)
                    {
                        v+=d.Offset;
                        if((dx!=0?v.X:v.Y-v.Z)==edge)hits.Add(v);
                    }
                    foreach(var f in d.Faces){Add(f.A);Add(f.B);Add(f.C);}
                    return hits;
                }
                var first=Ends(a);
                if(first.Count<2 || !first.SetEquals(Ends(b)))
                    throw new InvalidDataException($"Open seam {a.Piece.Asset.Key} ({x},{y}) to {b.Piece.Asset.Key} ({x+dx},{y+dy})");
                seams++;
            }
            Join(1,0);Join(0,1);
        }
        return (total,keys.Count,empty,overlays,floors,joins,seams);
    }
}
