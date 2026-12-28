using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using xTile.Tiles;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly record struct ShoreArt(Atlas Source,int Columns,int Id,string Family);
    readonly record struct Coast(Dry Edges,int Level,ShoreArt? Art,ShoreArt? Cap,ShoreArt? Rock,bool OpenSea);
    readonly Dictionary<int,Coast> coast=new();
    Atlas? shoreGround;

    // Take neighbours from the location, including outside the capture.
    // Never infer a new shore at the camera boundary or from moving foam.
    void ReadCoast(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(location.Map.GetLayer("Back") is not { } floor)return;
        var upper=location.Map.GetLayer("Buildings");
        var front=location.Map.GetLayer("Front");
        var art=new Dictionary<(TileSheet,int,bool),ShoreArt?>();
        var seaInk=new Dictionary<(TileSheet,int,bool),bool>();
        int columns=(w+15)/16,ox=region.X/16,oy=region.Y/16;
        Tile? Upper(int x,int y)=>upper!=null && (uint)x<upper.LayerWidth && (uint)y<upper.LayerHeight
            ?upper.Tiles[x,y]:null;
        bool DryAt(int x,int y)
        {
            if((uint)x>=floor.LayerWidth || (uint)y>=floor.LayerHeight)return false;
            int tx=x-ox,ty=y-oy;
            if((uint)tx<columns && (uint)ty<(h+15)/16)return !tileData[ty*columns+tx].Water;
            bool Pond(Tile? t)=>t!=null && DesertPond.Tile(t.TileSheet.ImageSource,t.TileIndex);
            return !location.isWaterTile(x,y) && !(location.Name=="Desert" &&
                (Pond(floor.Tiles[x,y]) || Pond(Upper(x,y))));
        }

        ShoreArt? Sprite(Tile? placed,bool pondRock=false)
        {
            if(placed==null)return null;
            var t=placed is AnimatedTile animation && animation.TileFrames.Length>0?animation.TileFrames[0]:placed;
            var sheet=t.TileSheet;
            int id=t.TileIndex;
            var key=(sheet,id,pondRock);
            if(art.TryGetValue(key,out var cached))return cached;
            string family=ShoreCatalog.Family(sheet.ImageSource).ToLowerInvariant();
            if(sheet.SheetWidth<=0 || id<0 ||
                !(pondRock?ShoreFit.PondRock(family,id):ShoreCatalog.Known(family,id)))return art[key]=null;
            var atlas=read(Game1.content.Load<Texture2D>(sheet.ImageSource));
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
            var atlas=read(Game1.content.Load<Texture2D>(sheet.ImageSource));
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

        for(int i=0;i<tileData.Length;i++)
        {
            var t=tileData[i];
            if(!t.Water || t.Deck || t.SewerChannel || t.Molten || t.SurfaceZ!=null ||
                t.Material is not (null or Kind.Water))continue;
            int x=i%columns+ox,y=i/columns+oy;
            if((uint)x>=floor.LayerWidth || (uint)y>=floor.LayerHeight ||
                reviewBank!=null && y>=ReviewYard.WaterStart)continue;
            int level=t.WaterZ??Terrain.DefaultWater;
            if(level is >=0 or < -10)continue;
            var edges=ShoreTile.Neighbours(x,y,DryAt);
            // The yard also shows isolated wetland plants. Their solid
            // pixels interrupt reflections even in the middle of a pool.
            var rock=Standard?Sprite(floor.Tiles[x,y],true):null;
            bool belowCliff=profiles.WetCliffs.Any(cliff=>cliff.Contains(i%columns*16,i/columns*16));
            if(edges==0 && rock==null && !belowCliff && (!shoreReview || Upper(x,y)==null))continue;
            // Uncatalogued water uses the same shared edges without
            // guessing which of its decorations represents the bank.
            var above=Upper(x,y);
            var back=floor.Tiles[x,y];
            var sprite=Sprite(above)??Sprite(back);
            // An entirely wet Back frame remains open even next to a
            // collision tile whose atlas cell contains no visible ink.
            bool openSea=belowCliff || sprite==null && back!=null && SeaInk(back,false) &&
                (above==null || SeaInk(above,true));
            var cap=sprite?.Family=="beach" && front!=null && x<front.LayerWidth && y<front.LayerHeight
                ?Sprite(front.Tiles[x,y]):null;
            coast[i]=new(edges,level,sprite,cap,rock,openSea);
        }
        if(coast.Values.Any(t=>t.Art?.Family is "outdoorstilesheet" or "outdoorstilesheet2"))
        {
            var ground=location.Map.TileSheets.FirstOrDefault(t=>t.SheetWidth==25 &&
                ShoreCatalog.Family(t.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase));
            if(ground!=null)shoreGround=read(Game1.content.Load<Texture2D>(ground.ImageSource));
        }
    }

    // Build on the capture worker, from detached pixels only. A stationary
    // atlas frame is read once even for a shoreline hundreds of tiles long.
    void FitCoast(ElevationEdits? edits)
    {
        if(coast.Count==0)return;
        var fitted=world.Coast=new ShoreTile?[tileData.Length];
        var fit=new ShoreFit();
        // Keep the inexpensive neighbour-only path on unknown sheets.
        bool pond=coast.Values.Any(cell=>cell.Rock.HasValue);
        bool native=shoreReview || pond || coast.Values.Any(cell=>cell.Art.HasValue || cell.OpenSea);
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
                ink[v*16+u]=ShoreFit.Classify(art.Family,c.PackedValue,ground);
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
            if(cliffCaps.Any(cap=>cap.X==x && cap.Y==y))continue;
            // Older Farm drafts request a broad distance field around the
            // pond. Use that fallback only where no native painted shore
            // is available. A real brush override still wins in Terrain.
            if(!native && edits?.Surfaces?.PondBanks.Any(
                r=>r.Intersects(x+region.X,y+region.Y,16,16))==true)continue;
            if(!native)
            {
                var key=(cell.Edges,cell.Level);
                if(!fallback.TryGetValue(key,out var mesh))
                    fallback[key]=mesh=new(cell.Edges,cell.Level,null);
                fitted[i]=mesh;
                continue;
            }
            var ink=cell.OpenSea?lake:Read(cell.Art);
            if(cell.Rock is { } rock && (rock.Source.Shore??rock.Source.Art) is { } pixels)
            {
                int u=rock.Id%rock.Columns*16,v=rock.Id/rock.Columns*16;
                if(u+16<=rock.Source.Width && v+16<=rock.Source.Height)
                    ink=ShoreFit.Pond(ink,j=>pixels[(v+j/16)*rock.Source.Width+u+j%16].PackedValue);
            }
            if(ink!=null && Read(cell.Cap) is { } cap)
            {
                ink=(ShoreFit.Contact[])ink.Clone();
                for(int j=0;j<256;j++)
                    if(cap[j]!=ShoreFit.Contact.Water)ink[j]=cap[j];
            }
            // A missing diagonal in a review assembly is explicitly
            // open water. Unknown game tiles retain a geometric fallback.
            if(shoreReview && cell.Art==null)ink=lake;
            fit.Add(x/16,y/16,new(cell.OpenSea?0:cell.Edges,cell.Level,ink));
        }
        fit.Solve(shoreReview,pond);
        var sea=new Dictionary<int,ShoreTile>();
        foreach(var (x,y) in fit.Cells)
        {
            int i=y*columns+x;
            if(coast.TryGetValue(i,out var cell) && cell.OpenSea)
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
