using Microsoft.Xna.Framework;
using StardewPBR;
using xTile.Tiles;

// The offline equivalent of the map draw stream. Only decode the native
// stamps here. Registration, sprite placements, cutouts, fixture models, projection
// and lighting remain in the same game sources as a live capture.
internal static class InteriorFrame
{
    // A comparable receipt from the published scene, independent of
    // camera, pixel colors and the number of times an owner was drawn.
    internal sealed record Receipt(int Walls,int Trim,int Fixtures,int Triangles,int Patches,float Height,string Geometry);

    internal static Receipt Measure(Scene scene,WorldMesh world)
    {
        ulong hash=14695981039346656037UL;
        float height=0;
        int walls=0,trim=0,fixtures=0,triangles=0;
        void Add(float value)=>hash=unchecked((hash^BitConverter.SingleToUInt32Bits(value))*1099511628211UL);
        void Vertex(System.Numerics.Vector3 v)
        {
            if(!float.IsFinite(v.LengthSquared()))throw new InvalidDataException("Non-finite room geometry");
            Add(v.X);Add(v.Y);Add(v.Z);
            height=Math.Max(height,v.Z);
        }
        // A change of sheet, layer or ID is significant even when two
        // different assets have coincident geometry.
        foreach(var part in scene.Frame.World.RoomTiles.Values.Concat(
            scene.Frame.World.RoomParts.Values.Where(p=>p.Backing!=null)))
        {
            var key=part.Asset.Key;
            foreach(char c in key.Sheet)Add(c);
            Add(key.Columns);Add(key.Tile);Add(part.X);Add(part.Y);
            foreach(char c in part.Layer)Add(c);
        }
        foreach(var patch in world.Ground)
        {
            Vertex(patch.A);Vertex(patch.B);Vertex(patch.C);Vertex(patch.D);
        }
        for(int id=2;id<scene.Proxies.Length;id++)
        {
            var p=scene.Proxies[id];
            if(p.Art.Design==Design.RoomWall)walls++;
            else if(scene.Frame.World.RoomTrim.ContainsKey(id))trim++;
            else fixtures++;
            // Cutaway trim has a visible painted cap but intentionally no
            // physical wall across the player's view into the room.
            bool cutaway=scene.Frame.World.RoomTrim.TryGetValue(id,out var cap) && cap.Cutaway;
            if(p.Mesh==null || p.Mesh.Faces.Length==0 || (!cutaway && p.Mesh.WorldFaces.Length==0))
                throw new InvalidDataException($"Missing mesh for {p.Art.Design} at {p.Art.X},{p.Art.Y}");
            Add((int)p.Art.Design);Add(p.Art.X);Add(p.Front);Add(p.Art.Level);Add(p.Lift);Add(p.Depth);
            var offset=WorldPrimitives.Placement(p,p.Lift+scene.Support(p));
            foreach(var f in p.Mesh.Faces)
            {
                Vertex(f.A+offset);Vertex(f.B+offset);Vertex(f.C+offset);
            }
            foreach(var f in p.Mesh.WorldFaces)
            {
                Vertex(f.A+offset);Vertex(f.B+offset);Vertex(f.C+offset);
                Add(f.CastsShadow?1:0);
                triangles++;
            }
        }
        foreach(int id in scene.Frame.Owner)Add(id);
        return new(walls,trim,fixtures,triangles,world.Ground.Count,height,hash.ToString("x16"));
    }

    // This is an inventory of indoor inputs, not a list of model overrides.
    // Map fragments (renovations, spouse rooms) are valid inputs too.
    internal static bool Applies(xTile.Map map,string name)=>
        map.Properties.ContainsKey("WallIDs") || map.Properties.ContainsKey("FloorIDs") ||
        map.TileSheets.Any(s=>IndoorWall.AtlasKey(s.ImageSource) is
            "towninterior" or "towninterior_2" or "walls_and_floors" or "cooptiles" or "farmhouse_tiles" or
            "bathhouse_tiles" or "boattunneltiles" or "darkroom_tiles" or "elliotthousetiles" or
            "island_fieldoffice_tilesheet" or "island_hut_tilesheet" or "leotreehouse_tilesheet" or
            "mermaid_house_tiles" or "movietheater_tilesheet" or "movietheaterscreen_tilesheet" or
            "qinutroom_tilesheet" or "submarine_tilesheet" or "witchhuttiles" or "sewertiles" or "stadium_tiles") ||
        name is "Club" or "Island_CaptainRoom" or "SamShow" or "MasteryCave";

    internal static (MapBuildings,InteriorBuilder) Layout(xTile.Map map,string name,IReadOnlyDictionary<string,string>? choices=null)
    {
        string location=name.StartsWith("CommunityCenter_",StringComparison.Ordinal)?"CommunityCenter":name;
        var sites=new MapBuildings(map,location,
            house:map.TileSheets.Any(s=>IndoorWall.AtlasKey(s.ImageSource)=="farmhouse_tiles"),
            animalHouse:map.TileSheets.Any(s=>AnimalRoomArt.Sheet(s.ImageSource)),
            slime:name=="SlimeHutch",library:name=="ArchaeologyHouse");
        var room=new InteriorBuilder(map,sites,infer:!MasteryCaveArt.Native("Maps/"+name),choices:choices);
        return (sites,room);
    }

    internal static Frame Build(xTile.Map map,string name,Frame input,Func<string,Sheet?> texture,byte[] layers,
        IReadOnlyDictionary<string,string>? choices=null)
    {
        var (sites,room)=Layout(map,name,choices);
        int w=input.Width,h=input.Height;
        var area=input.Area;
        var world=input.World;
        room.ReadSurfaces(map,path=>
        {
            if(texture(Sheet.Key(path)) is not { } sheet)return null;
            return (x,y)=>BitConverter.ToUInt32(sheet.Bytes,4*(y*sheet.Width+x));
        });
        InteriorBuilder.Prepare(world,sites,area,room,decoratable:false);
        bool chamber=MasteryCaveArt.Native("Maps/"+name);
        if(chamber)world.MineWallPaint=new byte[w*h];
        var floors=new MapBuildings.Floor[w/16*(h/16)];
        var bare=new bool[w*h];
        Array.Fill(bare,true);
        var rgb=input.Rgb;
        var owners=input.Owner;
        var sprites=input.Sprites.ToList();
        var placed=new Dictionary<(int X,int Y,RoomKey Key),int>();
        var fixtures=new Dictionary<MapBuildings.Site,int>();
        var textures=new Dictionary<Sheet,Color[]>();
        var matte=world.OrbitMatte;
        var underlay=input.Underlay??new uint[w*h];
        int Place(RoomPiece part)
        {
            var key=(part.X,part.Y,part.Asset.Key);
            if(placed.TryGetValue(key,out int id))return id;
            placed.Add(key,id=sprites.Count);
            sprites.Add(InteriorBuilder.Place(world,id,area,part));
            return id;
        }
        int Fixture(MapBuildings.Site site,Sheet art)
        {
            if(fixtures.TryGetValue(site,out int index))return index;
            fixtures[site]=index=sprites.Count;
            world.RoomFixtures.Add(site.Fixture,index);
            if(!textures.TryGetValue(art,out var ink))
                textures[art]=ink=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Color>(art.Bytes).ToArray();
            var (paint,b)=sites.Paint(site,area,ink,art.Width);
            world.Paint[index]=paint;
            MapBuildings.BindPaint(world,index,site.Design,paint);
            sprites.Add(new(MapBuildings.KindOf(site.Design),b.X,b.Y,b.Width,b.Height,b.Bottom,
                Depth:room.FixtureDepth(site),Design:site.Design,
                Level:sites.FixtureLift(site.Design,site.Left,site.Top,site.Bottom)));
            return index;
        }
        room.Register(area,Place);
        var sheets=new Dictionary<TileSheet,Sheet?>();
        // xTile files can store Front first. The game paints by role.
        // Preserve original layer numbers for the Atlas picker.
        foreach(int l in Enumerable.Range(0,map.Layers.Count).OrderBy(i=>
            map.Layers[i].Id.StartsWith("Back")?0:map.Layers[i].Id.StartsWith("Buildings")?1:
            map.Layers[i].Id.StartsWith("Front")?2:3))
        {
            var layer=map.Layers[l];
            string key=layer.Id;
            if(!key.StartsWith("Back") && !key.StartsWith("Buildings") && !TerrainSpriteMap.Foreground(key))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                int left=x*16-area.X,top=y*16-area.Y;
                if(left>=w || top>=h || left+16<=0 || top+16<=0)continue;
                if(MapTerrain.FirstFrame(layer.Tiles[x,y]) is not { } tile || tile.TileIndex<0)continue;
                var atlas=tile.TileSheet;
                string sheet=Sheet.Key(atlas.ImageSource);
                if(key=="Back")floors[y*(w/16)+x]=new(atlas.ImageSource,atlas.SheetWidth,tile.TileIndex);
                if(!sheets.TryGetValue(atlas,out var art))sheets[atlas]=art=texture(sheet);
                int u=tile.TileIndex%atlas.SheetWidth*16,v=tile.TileIndex/atlas.SheetWidth*16;
                if(art==null || u+16>art.Width || v+16>art.Height)
                    throw new InvalidDataException($"{name} {key} ({x},{y}) missing {sheet} #{tile.TileIndex}");
                var site=sites.Match(sheet,x,y,left,top,u,v,16,16);
                if(site is { } shell && (shell.Design==Design.MapWizardRoomRune || IndoorWall.Model(shell.Design)))site=null;
                var piece=world.RoomTiles[(x,y,key)];
                var border=room.Border(sheet,x,y,u,v);
                int index=site is { } fixture?Fixture(fixture,art):piece.Standing || piece.Trim!=null?Place(piece):0;
                for(int j=0;j<16;j++)
                for(int i=0;i<16;i++)
                {
                    int px=left+i,py=top+j;
                    if((uint)px>=w || (uint)py>=h)continue;
                    int n=py*w+px;
                    int offset=4*((v+j)*art.Width+u+i);
                    var color=new Color{PackedValue=BitConverter.ToUInt32(art.Bytes,offset)};
                    if(color.A==0)continue;
                    if(sites.FieldOffice && FieldOfficeArt.Sheet(sheet) && FieldOfficeArt.Matte(color.R,color.G,color.B))
                    {
                        if(matte!=null)matte[n]=true;
                        owners[n]=0;
                        continue;
                    }
                    for(int c=0;c<3;c++)rgb[3*n+c]=(byte)Math.Min(255,
                        art.Bytes[offset+c]+(rgb[3*n+c]*(255-color.A)+127)/255);
                    if(key=="Back")bare[n]=(color.PackedValue&0xffffffu)==0;
                    // Preserve the paint seen under solid fixtures. Keep
                    // unassigned detail in the composite until it has an owner.
                    if(index==0 && (key=="Back" || owners[n]<=1 || border.Underlay))
                        underlay[n]=0xff000000u|(uint)(rgb[3*n]|rgb[3*n+1]<<8|rgb[3*n+2]<<16);
                    if(color.A<128 && site==null)continue;
                    if(chamber && MasteryCaveArt.Sheet(sheet) && v<MasteryCaveArt.Height)
                    {
                        byte surface=MasteryCaveArt.Surface(px,py,color.R,color.G);
                        world.MineWallPaint![n]=surface;
                        if(surface==MineLobbyArt.Rock)input.Profiles?.Stone(px,py,(byte)Math.Max(1,(color.R+2*color.G+color.B)/4),false);
                    }
                    int id=index;
                    if(site is { } part)
                    {
                        if(!MapBuildings.SolidInk(part,y*16+j,color))continue;
                        if(!MapBuildings.Owns(part,u+i,v+j,color))
                        {
                            if(!MapBuildings.SharesPanel(part.Design) || !piece.Standing)continue;
                            id=Place(piece);
                        }
                    }
                    if(id!=0)
                    {
                        world.Paint[id].Paint(px,py,color.PackedValue);
                        if(sites.CanvasFloor(sprites[id].Design,px+area.X,py+area.Y,underlay[n]) &&
                            art.Width==FieldOfficeArt.Columns*16 && FieldOfficeArt.Sheet(sheet))
                        {
                            int sample=4*FieldOfficeArt.MatSample(px+area.X,py+area.Y);
                            if(sample+4<=art.Bytes.Length)underlay[n]=BitConverter.ToUInt32(art.Bytes,sample);
                        }
                    }
                    else if(key!="Back" && owners[n]>1 && !border.Underlay)
                    {
                        // A second coat on a wall, such as a painted frame,
                        // belongs to the same plane as the underlying panel.
                        id=owners[n];
                        if(sprites[id].Design==Design.RoomWall)world.Paint[id].Paint(px,py,color.PackedValue);
                    }
                    else if(owners[n]==1)id=1;
                    if(matte!=null)
                    {
                        if(sprites[id].Design==Design.RoomWall || room.Hidden(px+area.X,py+area.Y))matte[n]=true;
                        else if(!room.HasWalls)matte[n]=sites.Behind(sprites[id].Design,py);
                    }
                    owners[n]=id;
                    layers[n]=checked((byte)(l+1));
                }
            }
        }
        if(matte!=null)sites.FinishBackdrop(matte,area,floors,i=>bare[i],i=>(rgb[3*i]|rgb[3*i+1]|rgb[3*i+2])==0);
        if(chamber)DungeonArt.CutDetachedStone(world.MineWallPaint!,w,h);
        room.FinishFloor(world,area,underlay);
        return input with {Indoors=true,Sprites=sprites.ToArray(),Underlay=underlay};
    }
}
