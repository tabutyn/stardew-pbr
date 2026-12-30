using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;
using TileSize=xTile.Dimensions.Size;

namespace StardewPBR;

internal sealed partial class ReviewYard
{
    internal static bool IsCliffMap(string name)=>SavedMapName(name).StartsWith(MapPrefix+CliffAssembly.Prefix,StringComparison.Ordinal);
    internal static bool IsHillside(string name)=>SavedMapName(name)==MapPrefix+CliffAssembly.Hillside;
    bool CliffPages=>sections.Count>0 && sections.All(page=>page.Cliff!=null);

    ReviewCliffMap? nativeCliff;
    int cliffStop;

    static readonly CliffAssembly Streets=new(
        TownStreet.Stops.Select(s=>new CliffVisit(s.Label,"Town",s.X,s.Y)).ToArray(),
        TownStreet.Page,"Pelican Town",TownStreet.Stops.Select(s=>s.Id).ToArray());
    static Section TownSection()=>new(Streets.Key,Streets.Label,Array.Empty<(Exhibit,bool)>(),Cliff:Streets);
    bool InTown=>sections.Count!=0 && sections[section].Key==TownStreet.Page;

    void OpenTown()
    {
        if(Active && !InRoom && InTown)
        {
            // Same-name warps need not raise Warped. Return to the first
            // stop in place so input cannot get stuck waiting for arrival.
            if(!crossing && !editor.Editing && StardewModdingAPI.Context.IsPlayerFree)MoveToStop(-cliffStop);
            return;
        }
        Open(0,town:true);
    }

    void MoveToStop(int step)
    {
        var stops=sections[section].Cliff!.Visits;
        cliffStop=(cliffStop+step+stops.Length)%stops.Length;
        var target=stops[cliffStop];
        var foot=CliffLanding(nativeCliff!,yard!,new(target.X,target.Y));
        Game1.player.setTileLocation(new Vector2(foot.X,foot.Y));
        Game1.forceSnapOnNextViewportUpdate=true;
    }

    internal static CliffVisit? CliffSource(string name)
    {
        if(!IsCliffMap(name))return null;
        string key=SavedMapName(name)[MapPrefix.Length..];
        return key==TownStreet.Page?Streets.Visit:CliffVisit.Pages.GetValueOrDefault(key)??CliffVisit.WaterMaps.GetValueOrDefault(key)?[0];
    }

    ReviewCliffMap LoadCliff(CliffVisit visit)
    {
        var map=helper.GameContent.Load<xTile.Map>(visit.Asset);
        var art=new Dictionary<string,(int Width,Color[] Pixels)>();
        byte Alpha(string asset,int id,int pixel)
        {
            if(!art.TryGetValue(asset,out var sheet))
            {
                var texture=helper.GameContent.Load<Texture2D>(asset);
                Color[]? ink=ShadowTextures.Art(texture);
                if(ink==null)
                {
                    ink=new Color[texture.Width*texture.Height];
                    texture.GetData(ink);
                }
                art[asset]=sheet=(texture.Width,ink);
            }
            int cols=sheet.Width/16;
            int i=(id/cols*16+pixel/16)*sheet.Width+id%cols*16+pixel%16;
            return (uint)i<sheet.Pixels.Length?sheet.Pixels[i].A:(byte)0;
        }
        return new(visit,map,Game1.season.ToString().ToLowerInvariant(),Alpha);
    }

    IEnumerable<Section> CliffAssemblies()=>CliffAssembly.Native().Select(cliff=>
        new Section(cliff.Key,$"{CliffAssembly.Category} · {cliff.Label}",Array.Empty<(Exhibit,bool)>(),Cliff:cliff));

    bool WaterPages=>sections.Count>0 && sections[section].WaterTour;

    List<Section> WaterSections()
    {
        Reload();
        return CliffVisit.WaterMaps.Select(pair=>{
            var stops=pair.Value;
            return new Section(pair.Key,stops[0].Label,Array.Empty<(Exhibit,bool)>(),
                Cliff:new CliffAssembly(stops,pair.Key,stops[0].Label,Array.Empty<string>()),WaterTour:true);
        }).ToList();
    }

    List<Section> CliffSections()
    {
        Reload();
        return CliffAssemblies().ToList();
    }

    static Point CliffLanding(ReviewCliffMap map,GameLocation location,Point target)
    {
        return map.Landing(target.X,target.Y,(x,y)=>location.isTilePassable(new Vector2(x,y))) is { } foot
            ?new(foot.X,foot.Y):target;
    }

    void PlaceCliffs(xTile.Map map,TileSheet outdoor,MapLayer back,MapLayer walls,CliffAssembly layout)
    {
        string source="Maps/"+Terrain.MapAsset(outdoor.ImageSource)+"2";
        var art=helper.GameContent.Load<Texture2D>(source);
        var steps=new TileSheet("outdoors2",map,source,new TileSize(art.Width/16,art.Height/16),outdoor.TileSize);
        map.AddTileSheet(steps);
        for(int y=0;y<back.LayerHeight;y++)
        for(int x=0;x<back.LayerWidth;x++)
        {
            int frame=layout.Back(x,y);
            back.Tiles[x,y]=new StaticTile(back,frame>=736?steps:outdoor,BlendMode.Alpha,frame);
            if(layout.Rock.TryGetValue((x,y),out int id))
                walls.Tiles[x,y]=new StaticTile(walls,outdoor,BlendMode.Alpha,id);
        }
    }
}
