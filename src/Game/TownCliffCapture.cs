using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly Dictionary<(int X,int Y,int Frame),(MapTree Tree,Cutout Paint)> townCanopies=new();
    readonly WaterfallPlan flows;
    // Seasonal town trees recur outside Town. Assemble the whole
    // planting across numbered foreground layers before clipping.
    void ReadPlantings(IEnumerable<MapLayer> all,Func<TileSheet,Atlas> read)
    {
        var layers=all.Where(l=>l.Id.StartsWith("Buildings",StringComparison.Ordinal) ||
            l.Id.StartsWith("Front",StringComparison.Ordinal) ||
            l.Id.StartsWith("AlwaysFront",StringComparison.Ordinal)).ToArray();
        var seen=new HashSet<(MapTree,TileSheet)>();
        int ox=region.X/16,oy=region.Y/16;
        foreach(var layer in layers)
        {
            if(layer==null)continue;
            int right=Math.Min(layer.LayerWidth,ox+(w+15)/16);
            int bottom=Math.Min(layer.LayerHeight,oy+(h+15)/16);
            for(int row=Math.Max(0,oy);row<bottom;row++)
            for(int col=Math.Max(0,ox);col<right;col++)
            {
                if(layer.Tiles[col,row] is not StaticTile tile ||
                    tile.TileSheet.SheetWidth!=32 ||
                    TownStreet.Plant(col,row,tile.TileIndex) is not { } site ||
                    !TownUpgradeArt.Sheet(tile.TileSheet.ImageSource) || !seen.Add((site,tile.TileSheet)) ||
                    read(tile.TileSheet) is not {Width:512,Height:>=496,Art:{ } ink})continue;
                var tree=site with {X=site.X-ox,Y=site.Y-oy};
                var paint=new Cutout(tree.X*16+tree.Width*8,(tree.Y+tree.Rows)*16,
                    tree.Width*16,tree.Rows*16){CompleteArt=true};
                for(int y=0;y<site.Rows;y++)
                for(int x=0;x<site.Width;x++)
                {
                    int wx=site.X+x,wy=site.Y+y,id=(site.Row+y)*32+site.Column+x;
                    bool Match(MapLayer? source)=>WaterfallPlan.FlowTile(source,wx,wy) is StaticTile part &&
                        part.TileSheet==tile.TileSheet && part.TileIndex==id;
                    if(TownStreet.Plant(wx,wy,id)!=site ||
                       !layers.Any(Match))continue;
                    townCanopies[(wx,wy,id)]=(tree,paint);
                    for(int v=0;v<16;v++)
                    for(int u=0;u<16;u++)
                    {
                        var px=ink[(id/32*16+v)*512+id%32*16+u];
                        if(px.A>=128)paint.Paint((tree.X+x)*16+u,(tree.Y+y)*16+v,px.PackedValue);
                    }
                }
            }
        }
    }

    (MapTree Tree,Cutout Paint)? TownCanopy(Atlas atlas,int x,int y,float u,float v)=>
        townCanopies.Count!=0 && atlas.Width==512 &&
        townCanopies.TryGetValue((x,y,(int)MathF.Round(v/16)*32+(int)MathF.Round(u/16)),out var tree) &&
        TownUpgradeArt.Sheet(atlas.Name)?tree:null;
}
