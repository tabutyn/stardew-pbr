using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using xTile.Tiles;

namespace StardewPBR;

internal sealed partial class Capture
{
    // Only this step touches xTile. Read past the camera so both ends of a
    // flight or a crest above the viewport still constrain the same level.
    readonly TerrainSpriteMap terrainSprites;

    TerrainSpriteMap ReadTerrainSprites(GameLocation location,Func<Texture2D,Atlas> read)
    {
        var map=location.Map;
        bool town=location.Name=="Town" || ReviewYard.CliffSource(location.Name)?.Region=="Town" ||
            location.Name=="Temp" && map.DisplayWidth==130*64 && map.DisplayHeight==110*64 &&
                map.Layers.Any(l=>l.Id=="Back" && l.Tiles[74,30]?.TileIndex==736 && l.Tiles[75,30]?.TileIndex==737);
        bool forest=world.ForestBluffs;
        // Gate layouts by native sheet, dimensions and landmarks. A custom
        // map with the same location name can have entirely different art.
        var layout=LayoutFor(map,town,forest,Standard,location.Name=="Backwoods" ||
            ReviewYard.CliffSource(location.Name)?.Source=="Backwoods",outdoorsMap,out farmCourses);
        var builder=new TerrainSpriteMap.Builder(map.DisplayWidth/64,map.DisplayHeight/64,layout);
        bool layered=layout!=TerrainLayout.Legacy;
        string source=ReviewYard.CliffSource(location.Name)?.Source ??
            Terrain.MapAsset(location.mapPath.Value??location.Name);
        var sheets=new Dictionary<TileSheet,(int Key,string Family)>();
        var stamps=new Dictionary<(TileSheet,int),Func<int,int,uint>?>();
        var atlases=new Dictionary<TileSheet,Atlas?>();
        // The four outdoor atlases share structural cutouts. Frost,
        // leaves and antialiasing are paint, never new steps in a cliff.
        var shapes=new Dictionary<TileSheet,Atlas?>();
        var profiles=new Dictionary<(TileSheet,int),Func<int,int,uint>?>();
        Func<int,int,uint>? Profile(TileSheet sheet,int id,int columns)
        {
            if(!layered)return null;
            if(profiles.TryGetValue((sheet,id),out var cached))return cached;
            if(!shapes.TryGetValue(sheet,out var atlas))
            {
                string path=sheet.ImageSource.Replace((char)92,'/');
                string name=path[(path.LastIndexOf('/')+1)..];
                string season=name.Split('_')[0].ToLowerInvariant();
                if(name.Length>season.Length && season is "summer" or "fall" or "winter" &&
                    (name[(season.Length+1)..].Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) ||
                     name[(season.Length+1)..].Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase)))
                {
                    string reference=path[..(path.Length-name.Length)]+"spring"+name[season.Length..];
                    try { atlas=read(Game1.content.Load<Texture2D>(reference)); }
                    catch(Microsoft.Xna.Framework.Content.ContentLoadException) { atlas=null; }
                }
                shapes[sheet]=atlas;
            }
            int u=id%columns*16,v=id/columns*16;
            if(atlas?.Art is { } data && atlas.Width==columns*16 && v+16<=atlas.Height)
                cached=(a,b)=>data[(v+b)*atlas.Width+u+a].PackedValue;
            return profiles[(sheet,id)]=cached;
        }
        foreach(var layer in map.Layers)
        {
            string name=layer.Id;
            if(!name.StartsWith("Back",StringComparison.Ordinal) &&
                !name.StartsWith("Buildings",StringComparison.Ordinal) &&
                !name.StartsWith("Front",StringComparison.Ordinal) &&
                !name.StartsWith("AlwaysFront",StringComparison.Ordinal))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                var drawn=layer.Tiles[x,y];
                if(MapTerrain.FirstFrame(drawn) is not { } tile || tile.TileIndex<0)continue;
                var sheet=tile.TileSheet;
                int columns=sheet.SheetWidth,id=tile.TileIndex;
                if(columns<=0)continue;
                if(!sheets.TryGetValue(sheet,out var info))
                {
                    string family=ShoreCatalog.Family(sheet.ImageSource);
                    if(family.Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
                        family=columns==25?"outdoorsTileSheet":sheet.ImageSource;
                    if(family.Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase))
                        family=columns==16?"outdoorsTileSheet2":sheet.ImageSource;
                    sheets[sheet]=info=(sheets.Count,family);
                }
                var role=TerrainSprite.Classify(source,info.Family,columns,name,x,y,id);
                if(layered && SpriteTile.Get(new(info.Family,id)) is {Barrier:true} tileAsset)role=tileAsset.Role;
                if(wallpaper!=null)
                {
                    int u=id%columns*16,v=id/columns*16;
                    // Reuse the registered wall footprint, including the
                    // greenhouse rear panes on Back and its two side bays.
                    if(mapBuildings.Match(sheet.ImageSource,x,y,x*16,y*16,u,v,16,16) is { } room &&
                        IndoorWall.Model(room.Design))
                        role=TerrainSprite.Room(y,room.Top,room.Bottom);
                    else if(wallpaper.Border(sheet.ImageSource,x,y,u,v).Trim is { } trim)
                        role=trim.Side!=IndoorWall.Side.Front?TerrainRole.Wall:TerrainRole.Crest;
                    else if(wallpaper.Match(sheet.ImageSource,x,y,u,v) is { } span)
                        role=TerrainSprite.Room(y,span.Top,span.Bottom);
                }
                // Keep native floor art below rock cutouts, even when a
                // stair or floor is only a few pixels wide in this tile.
                // The static foreground also supplies its true alpha on
                // assembled maps, even when it has no terrain role.
                bool cover=layered && drawn is not AnimatedTile && TerrainSpriteMap.Foreground(name);
                Func<int,int,uint>? ink=null;
                if((cover || layered && name=="Back" || role!=TerrainRole.Ground || TidalArt.NeedsInk(source,shoreReview,info.Family,id)) &&
                    !stamps.TryGetValue((sheet,id),out ink))
                {
                    if(!atlases.TryGetValue(sheet,out var atlas))
                    {
                        // A custom display device may own the sheet without
                        // registering it as a loadable game asset.
                        try { atlas=read(Game1.content.Load<Texture2D>(sheet.ImageSource)); }
                        catch(Microsoft.Xna.Framework.Content.ContentLoadException) { atlas=null; }
                        atlases[sheet]=atlas;
                    }
                    int u=id%columns*16,v=id/columns*16;
                    if(atlas?.Art is { } art && u+16<=atlas.Width && v+16<=atlas.Height)
                        ink=(a,b)=>art[(v+b)*atlas.Width+u+a].PackedValue;
                    stamps[(sheet,id)]=ink;
                }
                builder.Add(x,y,new(info.Family,name,id,role),info.Key,drawn is AnimatedTile,ink,
                    ink!=null && name!="Back"?Profile(sheet,id,columns):null);
            }
        }
        return builder.Finish();
    }

    internal static TerrainLayout LayoutFor(xTile.Map map,bool town,bool forest,bool standard,
        bool backwoods,bool outdoorsMap,out bool farmCourses)
    {
        var walls=map.GetLayer("Buildings");
        var back=map.GetLayer("Back");
        int Outdoor(xTile.Layers.Layer? grid,int x,int y,bool trim=false)
        {
            if(grid==null || (uint)x>=grid.LayerWidth || (uint)y>=grid.LayerHeight ||
                MapTerrain.FirstFrame(grid.Tiles[x,y]) is not { } tile)return -1;
            string family=ShoreCatalog.Family(tile.TileSheet.ImageSource);
            return tile.TileSheet.SheetWidth==25 && family.Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) ||
                trim && tile.TileSheet.SheetWidth==16 && family.Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase)
                ?tile.TileIndex:-1;
        }
        int Wall(int x,int y)=>Outdoor(walls,x,y);
        SpriteKey? Stone(int x,int y)
        {
            int id=Outdoor(walls,x,y,true);
            return id<0?null:new SpriteKey(walls!.Tiles[x,y].TileSheet.SheetWidth==25
                ?"outdoorsTileSheet":"outdoorsTileSheet2",id);
        }
        farmCourses=standard && walls!=null && walls.LayerWidth*16==StandardFarmLines.Width &&
            walls.LayerHeight*16==StandardFarmLines.Height && StandardFarmLines.Native(Wall);
        bool trail=backwoods &&
            back!=null && back.LayerWidth*16==BackwoodsLines.Width && back.LayerHeight*16==BackwoodsLines.Height &&
            BackwoodsTrail.Native((x,y)=>Outdoor(back,x,y,true),Wall);
        return town?TerrainLayout.Town:forest?TerrainLayout.Forest:farmCourses?TerrainLayout.Farm:
            trail?TerrainLayout.Backwoods:outdoorsMap && walls!=null && back!=null &&
                TerrainSpriteMap.HasCourses(walls.LayerWidth,walls.LayerHeight,Stone)
                ?TerrainLayout.Outdoor:TerrainLayout.Legacy;
    }
}
