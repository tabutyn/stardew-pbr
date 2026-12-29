using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly Dictionary<(int X,int Y,int Frame),(MapTree Tree,Cutout Paint)> townCanopies=new();
    bool townRiverCliff;
    readonly Dictionary<(int X,int Y),HashSet<int>> townFlow=new();
    readonly List<(int X,int Y,CliffDraw Draw)> townRiverPaint=new();

    // Only colour, animated water and tree placements live here. The
    // immutable map owns every rock and landing, including hidden layers.
    void ReadTownPaint(MapLayer walls,MapLayer? front,MapLayer? always,Func<TileSheet,Atlas> read)
    {
        Tile? At(MapLayer? layer,int x,int y)=>layer!=null && (uint)x<layer.LayerWidth &&
            (uint)y<layer.LayerHeight?layer.Tiles[x,y]:null;
        bool Sheet(TileSheet sheet,int columns,string family)=>sheet.SheetWidth==columns &&
            ShoreCatalog.Family(sheet.ImageSource).Equals(family,StringComparison.OrdinalIgnoreCase);
        int Wall(int x,int y)=>terrainSprites.Wall(x,y);
        if(!terrainOnly)ReadPlantings();
        if(region.X<TownRiverCliff.Right && region.X+w>TownRiverCliff.Left &&
            region.Y<TownRiverCliff.Bottom &&
            TownRiverCliff.Native(Wall,
                (x,y)=>At(walls,x,y) is StaticTile rock && Sheet(rock.TileSheet,16,"outdoorsTileSheet2")
                    ?rock.TileIndex:-1,
                (x,y)=>At(always,x,y) is { } tile && FlowSheet(tile.TileSheet.ImageSource) && tile.TileSheet.SheetWidth==36))
        {
            townRiverCliff=true;
            foreach(var layer in new[]{walls,front,always})
            {
                if(layer==null)continue;
                for(int y=0;y<TownRiverCliff.Bottom/16;y++)
                for(int x=TownRiverCliff.Left/16;x<TownRiverCliff.Right/16;x++)
                {
                    if(At(layer,x,y) is not { } tile)continue;
                    if(FlowSheet(tile.TileSheet.ImageSource) && tile.TileSheet.SheetWidth==36)
                    {
                        if(!townFlow.TryGetValue((x,y),out var frames))townFlow[(x,y)]=frames=new();
                        if(tile is AnimatedTile animated)
                            foreach(var frame in animated.TileFrames)frames.Add(frame.TileIndex);
                        else frames.Add(tile.TileIndex);
                    }
                    else if(layer==walls && tile is StaticTile rock &&
                        MapCliffDraw("Town",layer.Id,x,y,rock,read) is { } draw)
                        townRiverPaint.Add((x*16-TownRiverCliff.Left,y*16,draw));
                }
            }
        }

        // A tree can have a missing corner, an obscured trunk, or a
        // crown in a different layer. Recover its root from any visible
        // tile and paint only the actual cells, including off-crop ones.
        void ReadPlantings()
        {
            var seen=new HashSet<(MapTree,TileSheet)>();
            int ox=region.X/16,oy=region.Y/16;
            foreach(var layer in new[]{walls,front,always})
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
                        !Sheet(tile.TileSheet,32,"town") || !seen.Add((site,tile.TileSheet)) ||
                        read(tile.TileSheet) is not {Width:512,Height:>=496,Art:{ } ink})continue;
                    var tree=site with {X=site.X-ox,Y=site.Y-oy};
                    var paint=new Cutout(tree.X*16+tree.Width*8,(tree.Y+tree.Rows)*16,
                        tree.Width*16,tree.Rows*16){CompleteArt=true};
                    for(int y=0;y<site.Rows;y++)
                    for(int x=0;x<site.Width;x++)
                    {
                        int wx=site.X+x,wy=site.Y+y,id=(site.Row+y)*32+site.Column+x;
                        bool Match(MapLayer? source)=>At(source,wx,wy) is StaticTile part &&
                            part.TileSheet==tile.TileSheet && part.TileIndex==id;
                        if(TownStreet.Plant(wx,wy,id)!=site ||
                           !Match(front) && !Match(walls) && !Match(always))continue;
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
    }

    (MapTree Tree,Cutout Paint)? TownCanopy(Atlas atlas,int x,int y,float u,float v)=>
        townCanopies.Count!=0 && atlas.Width==512 &&
        townCanopies.TryGetValue((x,y,(int)MathF.Round(v/16)*32+(int)MathF.Round(u/16)),out var tree) &&
        TownUpgradeArt.Sheet(atlas.Name)?tree:null;

    static bool FlowSheet(string name)=>ShoreCatalog.Family(name).Equals("Waterfalls",StringComparison.OrdinalIgnoreCase);

    bool TownFlowPaint(string asset,int x,int y,int u,int v)=>townRiverCliff && FlowSheet(asset) &&
        townFlow.TryGetValue((x,y),out var frames) && frames.Contains(v/16*36+u/16);

    void FitTownPaint()=>
        profiles.TownRiverInk=FitCliffInk(townRiverPaint,TownRiverCliff.Right-TownRiverCliff.Left,TownRiverCliff.Bottom);
}
