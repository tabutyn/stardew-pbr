using Microsoft.Xna.Framework;
using xTile.Tiles;

namespace StardewPBR;

// The mod hands off detached MonoGame colors. Offline tools decode the
// same mip without a graphics device. Neither path needs a live texture
// or map reference once the shoreline and its neighbouring tiles are read.
internal class ShoreAtlas
{
    internal readonly int Width,Height;
    internal readonly string Name;
    internal readonly Color[]? Art;
    internal Color[]? Shore;

    internal ShoreAtlas(int width,int height,string name,Color[]? art)
    {
        Width=width;Height=height;
        Name=name.Replace((char)92,'/').ToLowerInvariant();
        Art=art;
    }

    internal string? WinterReference=>Name switch {
        "maps/winter_outdoorstilesheet"=>"Maps/spring_outdoorsTileSheet",
        "maps/winter_outdoorstilesheet2"=>"Maps/spring_outdoorsTileSheet2",
        "maps/winter_beach"=>"Maps/spring_beach",
        "maps/winter_town"=>"Maps/spring_town",
        _=>null
    };
}

internal sealed class ShorePlan
{
    internal const int Margin=3;
    readonly int w,h;
    readonly WorldGeometry world;
    readonly TerrainLayout layout;
    readonly bool standard;

    internal bool OpenBed(int cell)=>forestWater?[cell]==true;
    internal bool Paints(int cell,ShoreAtlas atlas,int u,int v)
    {
        bool Matches(ShoreArt? stamp)=>stamp is { } bank && bank.Source==atlas &&
            u==bank.Id%bank.Columns*16 && v==bank.Id/bank.Columns*16;
        return coast.TryGetValue(cell,out var edge) && (Matches(edge.Art) || Matches(edge.Cap));
    }

    readonly record struct ShoreArt(ShoreAtlas Source,int Columns,int Id,string Family);
    readonly record struct Coast(Dry Edges,int Level,ShoreArt? Art,ShoreArt? Cap,ShoreArt? Rock,bool OpenSea,
        ShoreArt? Deck=null,ShoreArt? Pad=null,Dry Timber=0);
    readonly Dictionary<int,Coast> coast=new();
    readonly Dictionary<(int X,int Y),Coast> coastBorder=new();
    ShoreAtlas? shoreGround;
    bool[]? forestWater;
    bool TownBanks=>layout==TerrainLayout.Town;

    internal static void Prepare(MapTerrain.Source location,MapWindow region,WorldGeometry world,
        TerrainSpriteMap terrainSprites,TileInfo[] tiles)
    {
        if(location.Standard || location.Riverland)world.InlandWater=Terrain.FarmWater;
        TidalArt.Read(world,terrainSprites,tiles,(region.Width+15)/16,region.X/16,region.Y/16,
            location.BeachFarm,location.Name=="IslandSouthEast",false);
        world.BeachTide=(location.BeachFarm || location.Name=="Beach") && tiles.Any(t=>t.WaterZ==TidalArt.BeachWater);
    }

    // Take neighbours from the location, including outside the capture.
    // Never infer a new shore at the camera boundary or from moving foam.
    internal ShorePlan(MapTerrain.Source location,MapWindow region,WorldGeometry world,SpriteProfiles profiles,
        TileInfo[] tileData,TerrainSpriteMap terrainSprites,Func<string,ShoreAtlas> read)
    {
        this.world=world;layout=terrainSprites.Layout;standard=location.Standard;
        bool islandFarmLayout=location.BeachFarm;
        w=region.Width;h=region.Height;
        if(location.Map.GetLayer("Back") is not { } floor)return;
        var upper=location.Map.GetLayer("Buildings");
        var front=location.Map.GetLayer("Front");
        var canopy=location.Map.GetLayer("AlwaysFront");
        bool nativeForest=world.ForestBluffs && location.Name=="Forest";
        bool caldera=tileData.Any(tile=>tile.CalderaLava);
        bool grove=tileData.Any(tile=>tile.GroveTerrace);
        bool meadow=tileData.Any(tile=>tile.MeadowCreek);
        var art=new Dictionary<(TileSheet,int,bool),ShoreArt?>();
        var seaInk=new Dictionary<(TileSheet,int,bool),bool>();
        int columns=(w+15)/16,rows=(h+15)/16,ox=region.X/16,oy=region.Y/16;
        Tile? Upper(int x,int y)=>upper!=null && (uint)x<upper.LayerWidth && (uint)y<upper.LayerHeight
            ?upper.Tiles[x,y]:null;
        bool meadowCrossing=meadow && MeadowlandCliffs.CreekBridge(25,20,(x,y)=>
            MapTerrain.FirstFrame(Upper(x,y)) is {TileSheet:{SheetWidth:25} sheet} stamp &&
            ShoreCatalog.Family(sheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)
                ?stamp.TileIndex:-1);
        int TownFrame(xTile.Layers.Layer? layer,int x,int y)=>
            layer!=null && (uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
            layer.Tiles[x,y] is {TileSheet:{SheetWidth:32} s} t && TownUpgradeArt.Sheet(s.ImageSource)?t.TileIndex:-1;
        bool DryAt(int x,int y)
        {
            if((uint)x>=floor.LayerWidth || (uint)y>=floor.LayerHeight)return false;
            int tx=x-ox,ty=y-oy;
            if((uint)tx<columns && (uint)ty<rows)
                return tileData[ty*columns+tx] is {Water:false,CalderaLava:false};
            if(Upper(x,y)==null && !MapTerrain.AuthoredSurface(floor.Tiles[x,y]) &&
                Terrain.PathLanding(MapTerrain.Stone(floor.Tiles[x,y]),x,y,
                    (u,v)=>MapTerrain.Stone(MapTerrain.FirstFrame(Upper(u,v)))))return true;
            if(caldera)return !MapTerrain.CalderaFloor(floor.Tiles[x,y]) ||
                MapTerrain.AuthoredSurface(floor.Tiles[x,y]) || MapTerrain.AuthoredSurface(Upper(x,y));
            if(layout==TerrainLayout.Town && !MapTerrain.AuthoredSurface(floor.Tiles[x,y]) &&
                !MapTerrain.AuthoredSurface(Upper(x,y)) && TownDetails.BridgeDeckTile(x,y,
                    (a,b)=>TownFrame(floor,a,b),(a,b)=>TownFrame(upper,a,b),(a,b)=>TownFrame(front,a,b)))return false;
            bool Pond(Tile? t)=>t!=null && DesertPond.Tile(t.TileSheet.ImageSource,t.TileIndex);
            return !location.Water(x,y) && !(location.Name=="Desert" &&
                (Pond(floor.Tiles[x,y]) || Pond(Upper(x,y))));
        }

        if(tileData.Any(t=>t.Water && !t.Molten && !t.SewerChannel))
        {
            // Snapshot the same seasonal sand/soil and stationary water
            // grains that back the bank. The worker never opens an asset.
            var margin=world.DryMargin=new();
            for(int ty=-2;ty<rows+2;ty++)
            for(int tx=-2;tx<columns+2;tx++)
                if(((uint)tx>=columns || (uint)ty>=rows) && DryAt(ox+tx,oy+ty))margin.Add((tx,ty));
            TileSheet? outdoor=null,sand=null;
            foreach(var sheet in location.Map.TileSheets)
            {
                string family=ShoreCatalog.Family(sheet.ImageSource).ToLowerInvariant();
                if(family=="outdoorstilesheet" && sheet.SheetWidth==25)outdoor??=sheet;
                if(family=="beach" || family=="island_tilesheet_1")sand??=sheet;
            }
            bool coastSand=world.BeachTide || location.Name is "Beach" or "BeachNightMarket";
            var source=coastSand?sand??outdoor:outdoor;
            if(source!=null)
            {
                bool island=source==sand && ShoreCatalog.Family(source.ImageSource).Equals("island_tilesheet_1",StringComparison.OrdinalIgnoreCase);
                var atlas=read(source.ImageSource);
                uint[] TileInk(ShoreAtlas tex,int id)
                {
                    var ink=new uint[256];
                    if((tex.Shore??tex.Art) is not { } pixels || tex.Width<16)return ink;
                    int cols=tex.Width/16,u=id%cols*16,v=id/cols*16;
                    if(v+16<=tex.Height)
                        for(int i=0;i<256;i++)ink[i]=pixels[(v+i/16)*tex.Width+u+i%16].PackedValue;
                    return ink;
                }
                var rocks=outdoor==null?new uint[256]:
                    TileInk(read(outdoor.ImageSource),ShoreCap.NorthFace);
                world.BottomArt=new(TileInk(atlas,source==outdoor?226:island?39:24),rocks,
                    TileInk(atlas,source==outdoor?1246:island?197:75),coastSand);
            }
        }

        ShoreArt? Sprite(Tile? placed,bool pondRock=false)
        {
            if(placed==null)return null;
            var t=MapTerrain.FirstFrame(placed)!;
            var sheet=t.TileSheet;
            int id=t.TileIndex;
            var key=(sheet,id,pondRock);
            if(art.TryGetValue(key,out var cached))return cached;
            bool cooling=caldera && sheet.SheetWidth==9 && CalderaArt.CoolingRim(sheet.ImageSource,id);
            string family=cooling?"volcano_caldera":ShoreCatalog.Family(sheet.ImageSource).ToLowerInvariant();
            if(sheet.SheetWidth<=0 || id<0 ||
                !(pondRock?ShoreFit.PondRock(family,id):cooling || ShoreCatalog.Known(family,id)))return art[key]=null;
            var atlas=read(sheet.ImageSource);
            return art[key]=new ShoreArt(atlas,sheet.SheetWidth,id,family);
        }

        bool SeaInk(Tile tile,bool clear)
        {
            var sheet=tile.TileSheet;
            if(sheet.SheetWidth!=32 || tile is AnimatedTile ||
                !ShoreCatalog.Family(sheet.ImageSource).Equals("island_tilesheet_1",StringComparison.OrdinalIgnoreCase))return false;
            int frame=tile.TileIndex;
            var key=(sheet,frame,clear);
            if(seaInk.TryGetValue(key,out bool found))return found;
            var atlas=read(sheet.ImageSource);
            int u=frame%32*16,v=frame/32*16;
            if(frame<0 || atlas is not {Width:512,Art:not null} || v+16>atlas.Height)return seaInk[key]=false;
            for(int row=0;row<16;row++)
            for(int col=0;col<16;col++)
            {
                uint ink=atlas.Art[(v+row)*512+u+col].PackedValue;
                if(clear?ink>>24!=0:ink>>24!=255 || WaterSurface.Reference(ink,islandAtlas:true)!=WaterSurface.Bed.Lake)
                    return seaInk[key]=false;
            }
            return seaInk[key]=true;
        }

        if(caldera)
        {
            var sheet=location.Map.TileSheets.FirstOrDefault(t=>t.SheetWidth==9 && CalderaArt.Sheet(t.ImageSource));
            if(sheet!=null && read(sheet.ImageSource) is {Width:144,Height:>=64,Art:{ } stone})
            {
                // A straight native run beside the molten basin supplies
                // the material for returned stone hidden by the art camera.
                var returned=world.CalderaRock=new uint[16*32];
                for(int row=0;row<32;row++)
                for(int col=0;col<16;col++)
                    returned[row*16+col]=stone[(2*16+row)*144+16+col].PackedValue|0xff000000u;
            }
        }
        for(int i=0;i<tileData.Length;i++)Read(i%columns,i/columns,tileData[i],true);
        if(terrainSprites.UsesAssets || caldera || grove || meadow || islandFarmLayout)
        {
            // The shore solve crosses tile boundaries. Keep both sides of
            // the joint and their immediate neighbours even in a small crop.
            for(int ring=1;ring<=Margin;ring++)
            {
                for(int x=-ring;x<columns+ring;x++)
                {
                    Border(x,-ring);
                    Border(x,rows+ring-1);
                }
                for(int y=1-ring;y<rows+ring-1;y++)
                {
                    Border(-ring,y);
                    Border(columns+ring-1,y);
                }
            }
        }
        if(coast.Values.Concat(coastBorder.Values).Any(t=>t.Art?.Family is "outdoorstilesheet" or "outdoorstilesheet2"))
        {
            var ground=location.Map.TileSheets.FirstOrDefault(t=>t.SheetWidth==25 &&
                ShoreCatalog.Family(t.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase));
            if(ground!=null)shoreGround=read(ground.ImageSource);
        }

        void Border(int tx,int ty)
        {
            int x=tx+ox,y=ty+oy;
            if((uint)x>=floor.LayerWidth || (uint)y>=floor.LayerHeight || DryAt(x,y))return;
            var back=floor.Tiles[x,y];
            var top=Upper(x,y);
            if(MapTerrain.AuthoredSurface(back) || MapTerrain.AuthoredSurface(top) || top is {TileSheet:{SheetWidth:25} sheet} &&
                ShoreCatalog.Family(sheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) &&
                Terrain.BridgeTile(top.TileIndex))return;
            int? waterZ=location.Name=="Beach" && back!=null && BeachPierArt.Sheet(back.TileSheet.ImageSource)
                ?TidalArt.BeachWater:islandFarmLayout && back!=null && ShoreCatalog.Family(back.TileSheet.ImageSource)=="island_tilesheet_1"
                ?TidalArt.BeachWater:null;
            Read(tx,ty,new(Water:!caldera,CalderaLava:caldera,WaterZ:waterZ),false);
        }

        void Read(int tx,int ty,TileInfo t,bool inside)
        {
            // The walking plane is continuous, but its visible planks
            // still need the same cutouts when the game omits a draw.
            ShoreArt? timber=null;
            if(inside && t.TimberDeck && !t.MeadowBridge &&
                MapTerrain.FirstFrame(Upper(tx+ox,ty+oy)) is { } span)
            {
                var boardArt=new ShoreArt(read(span.TileSheet.ImageSource),
                    25,span.TileIndex,"outdoorstilesheet");
                timber=boardArt;
                VisitDeck(boardArt,(u,v,solid)=>profiles.DeckSample(tx*16+u,ty*16+v,solid));
            }
            if(!t.Water && !t.CalderaLava || t.Deck && !t.MeadowBridge && timber==null || t.SewerChannel || t.Molten || t.SurfaceZ!=null ||
                t.Material is not (null or Kind.Water))return;
            int x=tx+ox,y=ty+oy;
            if((uint)x>=floor.LayerWidth || (uint)y>=floor.LayerHeight)return;
            int level=t.WaterZ??world.InlandWater;
            if(level is >=0 or < -10)return;
            if(inside && world.Tidal?.ContainsKey(ty*columns+tx)==true)
            {
                coast[ty*columns+tx]=new(0,level,null,null,null,true);
                return;
            }
            if(world.Fall?.Curtain(tx*16,ty*16)!=null)return;
            var edges=ShoreTile.Neighbours(x,y,DryAt);
            var above=Upper(x,y);
            var back=floor.Tiles[x,y];
            bool Clear(xTile.Layers.Layer? layer)=>layer==null || x>=layer.LayerWidth ||
                y>=layer.LayerHeight || layer.Tiles[x,y]==null;
            bool submerged=false;
            if(inside && back is {TileSheet:{SheetWidth:25} bedSheet} &&
                LakeDecor.Frame(back.TileIndex) && (above==null || LilyPad.Sprite(above.TileIndex)) &&
                ShoreCatalog.Family(bedSheet.ImageSource).Equals("outdoorstilesheet",StringComparison.OrdinalIgnoreCase))
            {
                var sheetArt=read(bedSheet.ImageSource);
                int frame=back.TileIndex,u=frame%25*16,v=frame/25*16;
                if(sheetArt.Art is { } raw && v+16<=sheetArt.Height && u+16<=sheetArt.Width)
                {
                    world.BedArt.Add(LakeDecor.Cut(tx*16,ty*16,frame,
                        j=>raw[(v+j/16)*sheetArt.Width+u+j%16].PackedValue));
                    submerged=true;
                }
            }
            if(!submerged && nativeForest && edges==0 && above==null && Clear(front) && Clear(canopy) &&
                back is {TileSheet:{SheetWidth:25} sheet} &&
                ShoreCatalog.Family(sheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) &&
                back.TileIndex is >=1227 and <=1324 && !ShoreFit.PondRock("outdoorstilesheet",back.TileIndex))
            {
                // The river interior carries a floor texture even when the
                // seasonal water draw is clipped. It is still one plane.
                if(inside)(forestWater??=new bool[tileData.Length])[ty*columns+tx]=true;
                return;
            }
            if(t.CalderaLava)
            {
                // Native cooling rock draws over the animated molten sheet.
                // Every exposed opening uses the same signed lava floor.
                var rim=Sprite(above);
                var lava=new Coast(edges,level,rim,null,null,rim==null);
                if(inside)coast[ty*columns+tx]=lava;
                else coastBorder[(tx,ty)]=lava;
                return;
            }
            // The two seasonal rock sheets recur in Town, on the Farm
            // and along other rivers, including interior wet cells.
            var rock=Sprite(back,true);
            // On a bridge end the Back course is still present between
            // planks. Only borrow geometry from an identified bank.
            if(timber!=null && rock==null)return;
            ShoreArt? pad=null;
            // Read the active Buildings frame, not the first frame of the
            // rippling border. Only the native pond atlas has these IDs.
            if(above is {TileSheet:{SheetWidth:25} padSheet} && LilyPad.Sprite(above.TileIndex) &&
                ShoreCatalog.Family(padSheet.ImageSource).Equals("outdoorstilesheet",StringComparison.OrdinalIgnoreCase))
                pad=new(read(padSheet.ImageSource),25,above.TileIndex,"outdoorstilesheet");
            bool belowCliff=terrainSprites.UsesAssets && terrainSprites.RockOverBed(x,y) ||
                inside && profiles.WetCliffs.Any(cliff=>cliff.Contains(tx*16,ty*16));
            // The tip of a submerged pair has no dry neighbour of its
            // own. Its stone colours must not seed another island.
            bool submergedTip=y>0 && back is {TileSheet:{SheetWidth:16} shoal} &&
                floor.Tiles[x,y-1] is { } start && start.TileSheet==shoal &&
                ShoreCatalog.Family(shoal.ImageSource).Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase) &&
                ShoreFit.SubmergedTip(start.TileIndex,back.TileIndex,above==null?-1:MapTerrain.Stone(above));
            bool seaFloor=back is {TileSheet:{SheetWidth:17} coastSheet} &&
                BeachPierArt.Sheet(coastSheet.ImageSource) && BeachPierArt.BedRock(back.TileIndex);
            if(seaFloor && inside)
            {
                var texture=read(back!.TileSheet.ImageSource);
                int col=back.TileIndex%17*16,row=back.TileIndex/17*16;
                if((texture.Shore??texture.Art) is { } stone && texture.Height>=row+16 && texture.Width>=col+16)
                {
                    uint Sample(int j)=>stone[(row+j/16)*texture.Width+col+j%16].PackedValue;
                    (world.BedStone??=new(w,h)).Stamp(tx*16,ty*16,Sample);
                    world.BedArt.Add(LakeDecor.Cut(tx*16,ty*16,back.TileIndex,Sample));
                }
            }
            bool openRiver=seaFloor || submergedTip || submerged || world.Fall?.PoolTile(tx*16,ty*16)==true ||
                back!=null && ShoreFit.OpenBed(ShoreCatalog.Family(back.TileSheet.ImageSource),
                    back.TileSheet.SheetWidth,back.TileIndex,above!=null) || layout==TerrainLayout.Town && edges==0 &&
                back is {TileSheet:{SheetWidth:25} riverSheet,TileIndex:>=1227 and <=1324} &&
                ShoreCatalog.Family(riverSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) &&
                (above==null || ShoreCatalog.Family(above.TileSheet.ImageSource).Equals("Shadows",StringComparison.OrdinalIgnoreCase));
            if(edges==0 && !openRiver && !(TownBanks && above?.TileIndex is 940 or 949) &&
                rock==null && pad==null && !belowCliff && Sprite(above)==null &&
                (!(islandFarmLayout) || above==null))return;
            // Uncatalogued water uses the same shared edges without
            // guessing which of its decorations represents the bank.
            var sprite=timber!=null?null:Sprite(above)??(rock==null?Sprite(back):null);
            // Only a registered bank profile supplies dry land below a
            // transparent cliff. A rippling floor or a second layer of
            // rock must leave the cutouts open to the bed underneath.
            bool bank=sprite is {Family:"outdoorstilesheet",Columns:25} shore && ShoreCap.NorthBank(shore.Id);
            bool openSea=openRiver || belowCliff && !bank || sprite==null && back!=null && SeaInk(back,false) &&
                (above==null || SeaInk(above,true));
            if(world.Fall?.Inlet(tx*16,ty*16) is >0)openSea=false;
            var cap=sprite?.Family=="beach" && front!=null && x<front.LayerWidth && y<front.LayerHeight
                ?Sprite(front.Tiles[x,y]):null;
            // A mitred parapet stamp contains shore, air and stone.
            // Keep its soil on the approach even over a fully wet Back.
            if(TownBanks && above is {TileSheet:{SheetWidth:32} town,TileIndex:940 or 949} rail &&
                TownUpgradeArt.Sheet(town.ImageSource) &&
                TownDetails.BridgeDeckTile(x,y+1,(u,v)=>TownFrame(floor,u,v),
                    (u,v)=>TownFrame(upper,u,v),(u,v)=>TownFrame(front,u,v)))
                cap=new(read(town.ImageSource),32,rail.TileIndex,"town");
            ShoreArt? deck=timber;
            if(meadowCrossing && (inside?t.MeadowBridge:x==25 && y==20) && above is { } board)
            {
                deck=new(read(board.TileSheet.ImageSource),
                    board.TileSheet.SheetWidth,MeadowlandCliffs.CreekBridgeMiddle,"outdoorstilesheet");
                if(inside && deck is { } plank)
                    VisitDeck(plank,(u,v,solid)=>profiles.DeckSample(tx*16+u,ty*16+v,solid));
            }
            // There is no downstream receiver beyond the map. A final
            // painted lip must not bend down towards imaginary water.
            if(y+1==floor.LayerHeight && sprite!=null && !openSea)edges|=Dry.S;
            Dry shoulder=0;
            if(!openSea && sprite is {Family:"outdoorstilesheet"} && edges!=0 && deck==null)
                shoulder=Terrain.TimberShoulder(x,y,(a,b)=>MapTerrain.Stone(MapTerrain.FirstFrame(Upper(a,b))));
            var stamp=new Coast(edges,level,sprite,cap,submergedTip || seaFloor?null:rock,openSea,deck,pad,shoulder);
            if(inside)coast[ty*columns+tx]=stamp;
            else coastBorder[(tx,ty)]=stamp;
        }
    }

    static void VisitDeck(ShoreArt board,Action<int,int,bool> sample)
    {
        if(board.Source.Art is not { } timber)return;
        int u=board.Id%board.Columns*16,v=board.Id/board.Columns*16;
        if(u+16>board.Source.Width || v+16>board.Source.Height)return;
        for(int y=0;y<16;y++)
        for(int x=0;x<16;x++)
            sample(x,y,timber[(v+y)*board.Source.Width+u+x].A>=128);
    }

    // Build on the capture worker, from detached pixels only. A stationary
    // atlas frame is read once even for a shoreline hundreds of tiles long.
    internal void Fit(Func<int,int,bool>? hasCap=null)
    {
        if(coast.Count==0)return;
        var fitted=world.Coast=new ShoreTile?[(w+15)/16*((h+15)/16)];
        var fit=new ShoreFit();
        // Keep the inexpensive neighbour-only path on unknown sheets.
        bool nativeRock=coast.Values.Any(cell=>cell.Rock.HasValue);
        // River bends with a plank mouth use the same joined rock
        // solve as pond corners, including crops with only a painted lip.
        bool pond=(standard || TownBanks) && nativeRock ||
            layout==TerrainLayout.Forest && coast.Values.Any(c=>c.Art?.Family=="outdoorstilesheet" || c.Rock.HasValue);
        bool native=world.Fall!=null || nativeRock || coast.Values.Concat(coastBorder.Values)
            .Any(cell=>cell.Art.HasValue || cell.OpenSea || cell.Pad.HasValue);
        var fallback=new Dictionary<(Dry,int),ShoreTile>();
        HashSet<uint>? ground=null;
        if(shoreGround is { Width:400,Height:>=448 } atlas && (atlas.Shore??atlas.Art) is { } soil)
            ground=ShoreFit.GroundPalette((x,y)=>soil[y*400+x].PackedValue);
        var stamps=new Dictionary<ShoreArt,ShoreFit.Contact[]>();
        ShoreFit.Contact[]? Read(ShoreArt? source)
        {
            if(source is not { } art || art.Source.Art is not { } pixels)return null;
            if(stamps.TryGetValue(art,out var found))return found;
            int left=art.Id%art.Columns*16,top=art.Id/art.Columns*16;
            if(left+16>art.Source.Width || top+16>art.Source.Height)return null;
            var ink=new ShoreFit.Contact[256];
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)
            {
                int p=(top+v)*art.Source.Width+left+u;
                var c=pixels[p];
                if(c.A==255 && art.Source.Shore?[p] is {A:255} spring)c=spring;
                ink[v*16+u]=art.Family=="town"?ShoreFit.Abutment(c.PackedValue):
                    ShoreFit.Classify(art.Family,c.PackedValue,ground);
            }
            return stamps[art]=ink;
        }
        int columns=(w+15)/16;
        var lake=new ShoreFit.Contact[256];
        foreach(var (i,cell) in coast)
        {
            int x=i%columns*16,y=i/columns*16;
            if(x+16>w || y+16>h)continue;
            // Stationary shore profiles sit at water height. Keep the
            // exact high cap mask where a mapped wall rises out of water.
            if(hasCap?.Invoke(x,y)==true)continue;
            if(!native)
            {
                var key=(cell.Edges,cell.Level);
                if(!fallback.TryGetValue(key,out var mesh))
                    fallback[key]=mesh=new(cell.Edges,cell.Level,null);
                fitted[i]=mesh;
                continue;
            }
            Add(x/16,y/16,cell);
        }
        foreach(var ((x,y),cell) in coastBorder)Add(x,y,cell);

        void Add(int x,int y,Coast cell)
        {
            var ink=cell.OpenSea?lake:Read(cell.Art);
            if(cell.Rock is { } rock && (rock.Source.Shore??rock.Source.Art) is { } pixels)
            {
                int u=rock.Id%rock.Columns*16,v=rock.Id/rock.Columns*16;
                if(u+16<=rock.Source.Width && v+16<=rock.Source.Height)
                {
                    uint ReadRock(int j)=>pixels[(v+j/16)*rock.Source.Width+u+j%16].PackedValue;
                    // The paired rock frames straddle a tile seam. In Town
                    // the visible lower stones belong to the bank. Only blue openings expose the bed.
                    if(cell.Deck!=null || TownBanks && rock.Family=="outdoorstilesheet" &&
                        rock.Id is >=1243 and <=1245 or >=1266 and <=1270)
                        ink=ShoreFit.Pond(ink,ReadRock);
                    else
                    {
                        // Buildings describes the exposed lip. The lower
                        // Back course is submerged even under a moving pad.
                        ink??=lake;
                        (world.BedStone??=new(w,h)).Stamp(x*16,y*16,ReadRock);
                    }
                }
            }
            if(Read(cell.Cap) is { } cap)
            {
                ink=(ShoreFit.Contact[])(ink??lake).Clone();
                for(int j=0;j<256;j++)
                    if(cap[j]!=ShoreFit.Contact.Water)ink[j]=cap[j];
            }
            if(cell.Deck is { } board && ink!=null &&
                !(cell.Rock is {Family:"outdoorstilesheet"} bank && ShoreFit.BridgeBank(board.Id,bank.Id)))
            {
                // Leave the liquid plane under the board silhouette.
                // Surrounding stone remains exposed through its margins.
                var below=(ShoreFit.Contact[])ink.Clone();
                VisitDeck(board,(u,v,solid)=>{if(solid)below[v*16+u]=ShoreFit.Contact.Water;});
                ink=below;
            }

            if(cell.Pad is { } pad && pad.Source.Art is { } leaf)
            {
                int u=pad.Id%pad.Columns*16,v=pad.Id/pad.Columns*16;
                if(u+16<=pad.Source.Width && v+16<=pad.Source.Height)
                {
                    var art=new uint[256];
                    for(int j=0;j<256;j++)art[j]=leaf[(v+j/16)*pad.Source.Width+u+j%16].PackedValue;
                    if((uint)x<columns && (uint)y<(h+15)/16)
                    {
                        world.PadArt.Add((x*16,y*16,art));
                        if(Terrain.MapAsset(pad.Source.Name).Equals("winter_outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
                            world.IceFloes.Add((x*16,y*16));
                    }
                }
            }
            if(world.Fall?.Inlet(x*16,y*16) is ushort lip)
            {
                // The sides of the throat belong to the upper shelf.
                // Feed their actual silhouette to the ordinary bank fit.
                ink=new ShoreFit.Contact[256];
                for(int u=0;u<16;u++)
                    if((lip&(1<<u))!=0)
                        for(int i=u;i<256;i+=16)ink[i]=ShoreFit.Contact.Land;
                fit.Add(x,y,new(cell.Edges&~Dry.S,cell.Level,ink,Masked:Dry.S));
                return;
            }
            bool sand=world.BeachTide && cell.Level==TidalArt.BeachWater &&
                cell.Art?.Family is "island_tilesheet_1" or "beach";
            bool approach=cell.Cap is {Family:"town",Id:940 or 949};
            fit.Add(x,y,new(cell.OpenSea?0:cell.Edges,cell.Level,ink,sand,
                approach?cell.Timber|Dry.S:cell.Timber,approach));
        }
        fit.Solve(false,pond);
        var sea=new Dictionary<int,ShoreTile>();
        foreach(var (x,y) in fit.Cells)
        {
            if((uint)x>=columns || (uint)y>=(h+15)/16)continue;
            int i=y*columns+x;
            if(coast.TryGetValue(i,out var cell) && world.Fall?.Inlet(x*16,y*16) is ushort lip)
                fitted[i]=new ShoreTile(cell.Level,lip);
            else if(cell.OpenSea)
            {
                // Open ocean reaches the seam at its own height. Blending
                // it to the land above a painted cliff makes a false tier.
                if(!sea.TryGetValue(cell.Level,out var plane))
                {
                    var flat=new float[18*18];
                    Array.Fill(flat,cell.Level);
                    sea[cell.Level]=plane=new ShoreTile(cell.Level,flat);
                }
                fitted[i]=plane;
            }
            else fitted[i]=fit.Mesh(x,y);
        }
    }
}
