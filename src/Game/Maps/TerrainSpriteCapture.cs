using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using xTile.Tiles;

namespace StardewPBR;

internal sealed partial class Capture
{
    // Only this step touches xTile. Read past the camera so both ends of a
    // flight or a crest above the viewport still constrain the same level.
    internal static readonly SpriteAssignments Assignments=new(SpriteAssignments.DefaultPath);
    internal static readonly PatternStore Patterns=new();
    internal static readonly RoomLightStore Lights=new();
    internal static readonly SculptStore Sculpts=new(SculptStore.DefaultPath);
    readonly TerrainSpriteMap terrainSprites;

    TerrainSpriteMap ReadTerrainSprites(GameLocation location,Func<Texture2D,Atlas> read)
    {
        var map=location.Map;
        bool town=location.Name=="Town" ||
            location.Name=="Temp" && map.DisplayWidth==130*64 && map.DisplayHeight==110*64 &&
                map.Layers.Any(l=>l.Id=="Back" && l.Tiles[74,30]?.TileIndex==736 && l.Tiles[75,30]?.TileIndex==737);
        bool forest=world.ForestBluffs;
        var layout=MapTerrain.LayoutFor(map,town,forest,outdoorsMap);
        var assignments=Assignments.Roles;
        bool layered=layout!=TerrainLayout.Legacy || MapTerrain.HasReviewedSheet(map,assignments);
        string source=Terrain.MapAsset(location.mapPath.Value??location.Name);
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
        return MapTerrain.Decode(map,source,layout,assignments,Sculpts.Models,Read,wallpaper==null?null:RoomRole);

        TerrainRole RoomRole(TileSheet sheet,int id,int x,int y,string name,TerrainRole role)
        {
            int columns=sheet.SheetWidth;
            if(wallpaper!=null)
            {
                int u=id%columns*16,v=id/columns*16;
                var part=wallpaper.Match(sheet.ImageSource,x,y,u,v,name);
                if(part?.Trim is { } trim)
                    role=trim.Side!=IndoorWall.Side.Front?TerrainRole.Wall:TerrainRole.Crest;
                else if(part is {Standing:true,Course:{ } course})
                    role=TerrainSprite.Room(y,course.Top,course.Bottom);
            }
            return role;
        }

        (Func<int,int,uint>?,Func<int,int,uint>?) Read(TileSheet sheet,int id,int columns,string name,int x,int y,bool required)
        {
            if(!required)return default;
            if(!stamps.TryGetValue((sheet,id),out var ink))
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
            return (ink,ink!=null && name!="Back"?Profile(sheet,id,columns):null);
        }
    }
}
