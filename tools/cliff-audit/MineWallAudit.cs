using StardewPBR;
using xTile.Tiles;

internal static class MineWallAudit
{
    internal static int Run(SortedDictionary<string,xTile.Map> maps,SortedDictionary<string,Sheet> sheets)
    {
        int rooms=0,stacks=0,placements=0,missing=0,meshes=0;
        int lampParts=0,lamps=0,skins=0,shaftPixels=0;
        var ids=new SortedSet<int>();
        var joints=new Dictionary<(int,int),int>();
        var stamps=new Dictionary<(string,int),CaveCourses.Stamp>();
        CaveCourses.Stamp? Read(Tile? t)
        {
            if(t==null || t.TileSheet.SheetWidth!=16)return null;
            string sheet=t.TileSheet.ImageSource.Replace((char)92,'/');
            if(!DungeonArt.TerrainSheet(sheet) && !VolcanoArt.Sheet(sheet))return null;
            return Sample(sheet,t.TileIndex);
        }
        CaveCourses.Stamp Sample(string sheet,int id)
        {
            if(stamps.TryGetValue((sheet,id),out var stamp))return stamp;
            var src=sheets[sheet];
            if(src.Width!=256 || (id/16+1)*16>src.Height)throw new InvalidDataException($"{sheet} tile {id}");
            var b=src.Bytes;
            return stamps[(sheet,id)]=CaveCourses.Sample(sheet,id,i=>
                (b[i*4],b[i*4+1],b[i*4+2],b[i*4+3]),VolcanoArt.Sheet(sheet));
        }

        foreach(var (asset,map) in maps)
        {
            bool basalt=asset=="Maps/Mines/VolcanoTemplate";
            if(!basalt && asset!="Maps/Mine" && !DungeonArt.FixedCave(asset) &&
                !(asset.StartsWith("Maps/Mines/") && int.TryParse(Path.GetFileName(asset),out _)))continue;
            if(map.GetLayer("Buildings") is not { } walls)throw new InvalidDataException(asset);
            var front=map.GetLayer("Front");
            var c=new CaveCourses(walls.LayerWidth,walls.LayerHeight,(x,y)=>{
                var t=walls.Tiles[x,y];
                if(t==null && front?.Tiles[x,y] is {TileIndex:69 or 70 or 93 or 94} lip)t=lip;
                return Read(t);
            },basalt);
            stacks+=c.Count;
            rooms++;
            var sockets=new HashSet<(int,int)>();
            var placed=new CaveCourses.Stamp?[walls.LayerWidth,walls.LayerHeight];
            foreach(string layerId in new[]{"Buildings","Front","AlwaysFront","Back"})
            {
                if(map.GetLayer(layerId) is not { } layer)continue;
                for(int y=0;y<layer.LayerHeight;y++)
                for(int x=0;x<layer.LayerWidth;x++)
                {
                    if(Read(layer.Tiles[x,y]) is not { } tile)continue;
                    int id=tile.Index;
                    if(basalt ? !VolcanoArt.Wall(id) : DungeonArt.Surface(id)!=Kind.Ridge &&
                        !(DungeonArt.SkullEntry(asset) && DungeonArt.EntryWall(id)) &&
                        id is not (4 or 5 or 6 or 20 or 21 or 22 or 36 or 37 or 38 or 50 or 51 or 52 or 53 or 54
                            or 130 or 131 or 146 or 147 or 162 or 163))continue;
                    if(!Array.Exists(tile.Tone!,t=>t>0))continue;
                    if(!basalt && id is 65 or 66 or 81 or 82 or 97 or 113)
                    {
                        lampParts++;
                        sockets.Add(id switch
                        {
                            65 or 66=>(x*16+(id==65?16:0),y*16+17),
                            81 or 82=>(x*16+(id==81?16:0),y*16+1),
                            _=>(x*16+8,y*16+8)
                        });
                    }
                    placements++;
                    placed[x,y]??=tile;
                    if(!basalt)ids.Add(id);
                    if(!c.Place(x,y,tile,basalt) || c.Mesh(16*x,16*y,id)?.Index!=id)
                    {
                        Console.WriteLine($"Unbound {asset} {layer.Id} {x},{y}: {tile.Sheet} {id}");
                        missing++;
                    }
                }
            }
            c.JoinFragments();
            var fixtures=c.Fixtures(new(0,0,walls.LayerWidth*16,walls.LayerHeight*16)).ToArray();
            if(!sockets.SetEquals(fixtures.Select(f=>(f.Face.X,f.Face.Y))) ||
                fixtures.Select(f=>f.Owner).Distinct().Count()!=sockets.Count ||
                fixtures.Any(f=>!float.IsFinite(f.Center.Z)))
                throw new InvalidDataException($"Misregistered lanterns in {asset}");
            lamps+=sockets.Count;
            for(int y=1;y<walls.LayerHeight;y++)
            for(int x=0;x<walls.LayerWidth;x++)
            {
                if(placed[x,y-1] is not { } a || placed[x,y] is not { } b)continue;
                var u=c.Mesh(16*x,16*y-1,a.Index);
                var v=c.Mesh(16*x,16*y,b.Index);
                if(u==null || v==null)continue;
                for(int j=0;j<16;j++)
                {
                    if(a.Tone![240+j]==0 || b.Tone![j]==0)continue;
                    if(u.Cell(j,15).Center>=1+v.Cell(j,0).Center)
                    {
                        var pair=(a.Index,b.Index);
                        if(!joints.ContainsKey(pair))
                            Console.WriteLine($"Reversed join in {asset} at {x},{y} between sprites {a.Index} and {b.Index}");
                        joints[pair]=joints.GetValueOrDefault(pair)+1;
                    }
                }
            }
        }
        Console.WriteLine($"Reversed contacts: {joints.Values.Sum()}");

        // Generated rooms swap palettes and insert wall fixtures at run time.
        // Exercise every declared stamp on every sheet that actually has it.
        foreach(var (name,sheet) in sheets)
        {
            bool basalt=VolcanoArt.Sheet(name);
            if(!basalt && !DungeonArt.TerrainSheet(name))continue;
            if(!basalt)
            {
                var lampsOnly=new CaveCourses(6,2,(_,_)=>null);
                foreach(int id in new[]{65,66,81,82,97,113})
                {
                    var tile=Sample(name,id);
                    if(tile.Wick==0 || !lampsOnly.Place(id switch {65 or 81=>0,66 or 82=>1,97=>3,_=>5},
                        id is 65 or 66?0:1,tile))throw new InvalidDataException($"Missing lantern piece {name} {id}");
                }
                lampsOnly.JoinFragments();
                var mounts=lampsOnly.Fixtures(new(0,0,96,32)).ToArray();
                if(mounts.Length!=3 || mounts.Any(l=>l.Center.Z<5 || l.Center.Z>49))
                    throw new InvalidDataException($"Bad lantern assembly in {name}");
                var mask=new byte[256];
                for(int i=0;i<256;i++)
                    mask[i]=(byte)(sheet.Bytes[((160+i/16)*256+208+i%16)*4+3]>=128?1:0);
                var hatch=MineShaftMouth.Fit(Builder.Make(Design.MapMineHatch,16,16,16),mask);
                for(int i=0;i<256;i++)
                {
                    if(hatch.Hit(i%16,i/16,out _,out _)!=(mask[i]!=0))
                        throw new InvalidDataException($"Bad down ladder stencil in {name}");
                    shaftPixels+=mask[i];
                }
                skins++;
            }
            int count=0;
            int capacity=sheet.Width/16*(sheet.Height/16);
            for(int id=0;id<capacity;id++)
            {
                if(basalt?!VolcanoArt.Wall(id):DungeonArt.Surface(id)!=Kind.Ridge && !ids.Contains(id))continue;
                var tile=Sample(name,id);
                if(!Array.Exists(tile.Tone!,t=>t>0))continue;
                if(CaveCourses.Profile(id,basalt) is not { } spec)
                {
                    Console.WriteLine($"Unbound palette {name} {id}");
                    missing++;
                    continue;
                }
                var mesh=new CaveSpriteMesh(tile,spec.Rail,spec.Row,spec.Last);
                for(int i=0;i<256;i++)
                {
                    var cell=mesh.Cell(i%16,i/16);
                    if(!(cell.Center>=0 && cell.Center<=MineLobbyArt.WallTop &&
                        cell.A<cell.D+1 && cell.B<cell.C+1))
                        throw new InvalidDataException($"Folded {name} {id} at {i%16},{i/16}");
                }
                count++;
            }
            Console.WriteLine($"{name}: {count} nonblank sprite meshes");
            meshes+=count;
        }
        Console.WriteLine($"{lampParts} lantern pieces, {lamps} mounted, {skins} mine palettes, {shaftPixels} opaque shaft samples");
        Console.WriteLine("Placed mine IDs: "+string.Join(", ",ids));
        Console.WriteLine($"{rooms} maps, {stacks} full stacks, {placements} nonblank placements, {meshes} palette meshes, {missing} unbound");
        if(rooms==0 || meshes==0 || missing>0 || joints.Count!=0)return 1;
        return 0;
    }
}
