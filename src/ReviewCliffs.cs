using Microsoft.Xna.Framework.Graphics;
using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;
using TileSize=xTile.Dimensions.Size;

namespace StardewPBR;

internal sealed partial class ReviewYard
{
    internal static bool IsCliffMap(string name)=>SavedMapName(name).StartsWith(MapPrefix+CliffAssembly.Prefix,StringComparison.Ordinal);
    internal static bool IsHillside(string name)=>SavedMapName(name)==MapPrefix+CliffAssembly.Hillside;
    bool CliffPages=>sections.Count>0 && sections.All(page=>page.Cliff!=null);

    IEnumerable<Section> CliffAssemblies()=>CliffAssembly.Build().Select(cliff=>
        new Section(cliff.Key,$"{CliffAssembly.Category} · {cliff.Label}",Array.Empty<(Exhibit,bool)>(),Cliff:cliff));

    List<Section> CliffSections()
    {
        Reload();
        return CliffAssemblies().OrderBy(Priority).ToList();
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
