using Microsoft.Xna.Framework.Graphics;
using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;
using TileSize=xTile.Dimensions.Size;

namespace StardewPBR;

internal sealed partial class ReviewYard
{
    const string ShoreKey="shoreline-";
    bool ShorePages=>sections.Count>0 && sections[0].Key.StartsWith(ShoreKey,StringComparison.Ordinal);

    IEnumerable<Exhibit> ShoreExhibits()=>entries
        .Where(p=>p.Value.Category==ShoreCatalog.Category && p.Value.ShoreJoin!=null)
        .OrderBy(p=>p.Value.Asset,StringComparer.Ordinal).ThenBy(p=>p.Value.Frame)
        .Select(p=>new Exhibit(p.Key,p.Value.Name,ShoreCatalog.Category,
            _=>new Installation(7,FrontRow*16,_=>{})));

    List<Section> ShoreSections()
    {
        Reload();
        var ordered=SpriteInventory.Queue(ShoreExhibits(),item=>item.Id,entries,comments);
        return ordered.Chunk(ExhibitsPerSection).Select((page,i)=>
            new Section(ShoreKey+(i+1),ShoreCatalog.Category,page.Select(item=>(item,true)).ToArray())).ToList();
    }

    bool ShoreHit(int x,int y)=>y>=(FrontRow-3)*16 && y<FrontRow*16 &&
        stations.Any(s=>s.Exhibit.Category==ShoreCatalog.Category && s.Covers(x));

    // Both samples have the same eight water neighbours. Leave the adjacent
    // frames off the left sample and restore them around the right sample.
    // They are native tiles of a temporary map, picked by the normal terrain
    // pipeline. No second model or screenshot is needed for the review.
    void PlaceShores(xTile.Map map,TileSheet outdoor,MapLayer back,MapLayer banks,
        IEnumerable<Station> exhibits,bool[,] wet)
    {
        var sheets=new Dictionary<string,TileSheet>(StringComparer.OrdinalIgnoreCase)
            {["Maps/spring_outdoorsTileSheet"]=outdoor};
        TileSheet Sheet(string asset)
        {
            if(sheets.TryGetValue(asset,out var sheet))return sheet;
            string source=asset;
            string current=Path.GetFileNameWithoutExtension(outdoor.ImageSource.Replace((char)92,'/'));
            if(asset.StartsWith("Maps/spring_",StringComparison.Ordinal) &&
                current.EndsWith("_outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
                source="Maps/"+current[..current.IndexOf('_')]+asset["Maps/spring".Length..];
            var texture=helper.GameContent.Load<Texture2D>(source);
            sheet=new TileSheet("bank"+sheets.Count,map,source,
                new TileSize(texture.Width/16,texture.Height/16),outdoor.TileSize);
            map.AddTileSheet(sheet);
            return sheets[asset]=sheet;
        }

        foreach(var station in exhibits)
        {
            if(station.Exhibit.Category!=ShoreCatalog.Category)continue;
            var patch=ShoreCatalog.Neighbourhood(entries[station.Exhibit.Id]);
            for(int view=0;view<2;view++)
            for(int cell=0;cell<9;cell++)
            {
                int x=station.Left+4*view+cell%3,y=FrontRow-3+cell/3;
                var frame=patch[cell];
                wet[x,y]=frame!=null;
                var tile=new StaticTile(back,outdoor,BlendMode.Alpha,frame==null?587:1246);
                tile.Properties["StardewPBR.Material"]=frame==null?"ground":"water";
                back.Tiles[x,y]=tile;
                if(frame==null)continue;
                tile.Properties["Water"]="T";
                if(frame.Length==0 || view==0 && cell!=4)continue;
                var entry=entries[frame];
                banks.Tiles[x,y]=new StaticTile(banks,Sheet(entry.Asset!),BlendMode.Alpha,entry.Frame!.Value);
            }
        }
    }
}
