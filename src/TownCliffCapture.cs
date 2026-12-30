using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly Dictionary<(int X,int Y,int Frame),(MapTree Tree,Cutout Paint)> townCanopies=new();
    readonly Dictionary<(int X,int Y),HashSet<int>> flowPaint=new();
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
            ReadFall(RiverFall.Left/16,0,RiverFall.Weir,4*4+6*3,front,always,read);
            foreach(var layer in new[]{walls,front,always})
            {
                if(layer==null)continue;
                for(int y=0;y<TownRiverCliff.Bottom/16;y++)
                for(int x=TownRiverCliff.Left/16;x<TownRiverCliff.Right/16;x++)
                {
                    if(At(layer,x,y) is not { } tile)continue;
                    if(FlowSheet(tile.TileSheet.ImageSource) && tile.TileSheet.SheetWidth==36)
                    {
                        if(!flowPaint.TryGetValue((x,y),out var frames))flowPaint[(x,y)]=frames=new();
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

    static Tile? FlowTile(MapLayer? layer,int x,int y)=>layer!=null && (uint)x<layer.LayerWidth &&
        (uint)y<layer.LayerHeight?layer.Tiles[x,y]:null;
    static bool FlowAsset(Tile tile)=>tile.TileSheet.SheetWidth==36 && FlowSheet(tile.TileSheet.ImageSource);

    // Recognize the curtain from its two animated columns and the splash
    // below them. No map name or absolute placement is part of the stamp.
    void ReadStreamFall(MapLayer? front,MapLayer? always,Func<TileSheet,Atlas> read)
    {
        if(front==null)return;
        // Wide sheets are positioned by the animation itself. Scan
        // full rows even when the camera clips the first column.
        int Frame(int x,int y)=>FlowTile(front,x,y) is AnimatedTile a && FlowAsset(a) &&
            a.TileFrames.Length==RiverFall.FrameCount && a.FrameInterval==RiverFall.Interval
            ?a.TileFrames[0].TileIndex:-1;
        for(int y=Math.Max(0,region.Y/16-6);y<Math.Min(front.LayerHeight,(region.Y+h+15)/16);y++)
        for(int x=1;x<front.LayerWidth;x++)
        {
            if(Frame(x,y) is not (145 or 409))continue;
            int columns=RiverFall.WidthAt(Frame,x,y);
            if(columns!=0)ReadFall(x-1,y,RiverFall.Cascade(columns),columns*7-8,front,always,read);
        }
        if(world.Fall!=null)return;
        var course=RiverFall.Stream;
        for(int y=Math.Max(1,region.Y/16-3);y<Math.Min(front.LayerHeight,(region.Y+h+15)/16+1);y++)
        for(int x=Math.Max(1,region.X/16-2);x<Math.Min(front.LayerWidth,(region.X+w+15)/16+1);x++)
        {
            bool Match(int col,int row,int id)=>FlowTile(front,x+col,y+row) is AnimatedTile a &&
                a.TileFrames.Length==course.Frames && FlowAsset(a) && a.TileFrames[0].TileIndex==id;
            if(!Match(0,0,1) || !Match(1,0,2) || !Match(0,1,37) || !Match(1,1,38) ||
                !Match(-1,2,72) || !Match(2,3,111))continue;
            if(ReadFall(x-1,y-1,course,12,front,always,read))return;
        }
    }

    // Copy both layers in native draw order. Keep the fallback paint
    // intact when a custom sheet or sequence does not match the course.
    bool ReadFall(int tx,int ty,RiverFall.Course course,int expected,MapLayer? front,MapLayer? always,
        Func<TileSheet,Atlas> read)
    {
        if(region.X>=tx*16+course.Width || region.X+w<=tx*16 ||
            region.Y>=ty*16+course.Height || region.Y+h<=ty*16)return false;
        var frames=Enumerable.Range(0,course.Frames)
            .Select(_=>new uint[course.Width*course.Height]).ToArray();
        var keys=new Dictionary<(int,int),HashSet<int>>();
        int animatedCount=0;
        bool valid=true;
        foreach(var layer in new[]{front,always})
        for(int row=0;row<course.Height/16;row++)
        for(int col=0;col<course.Width/16;col++)
        {
            var tile=FlowTile(layer,tx+col,ty+row);
            if(tile==null || !FlowAsset(tile))continue;
            if(read(tile.TileSheet) is not {Width:576,Art:{ } ink} atlas){valid=false;continue;}
            var sequence=tile as AnimatedTile;
            if(sequence!=null)
            {
                if(sequence.FrameInterval!=course.Interval || sequence.TileFrames.Length!=frames.Length)
                    {valid=false;continue;}
                animatedCount++;
            }
            for(int k=0;k<frames.Length;k++)
            {
                int id=sequence?.TileFrames[k].TileIndex??tile.TileIndex;
                if(!keys.TryGetValue((tx+col,ty+row),out var ids))keys[(tx+col,ty+row)]=ids=new();
                ids.Add(id);
                int left=id%36*16,top=id/36*16;
                if(id<0 || top+16>atlas.Height){valid=false;continue;}
                for(int v=0;v<16;v++)
                for(int u=0;u<16;u++)
                {
                    int at=(row*16+v)*course.Width+col*16+u;
                    var color=ink[(v+top)*576+left+u].PackedValue;
                    frames[k][at]=ShorePaint.Over(color,frames[k][at]);
                }
            }
        }
        if(!valid || animatedCount!=expected)return false;
        foreach(var pair in keys)flowPaint[pair.Key]=pair.Value;
        world.Fall=new(region,frames,tx*16,ty*16,course){Next=world.Fall};
        return true;
    }

    static bool FlowSheet(string name)=>ShoreCatalog.Family(name).Equals("Waterfalls",StringComparison.OrdinalIgnoreCase);

    bool FlowPaint(string asset,int x,int y,int u,int v)=>flowPaint.Count!=0 && FlowSheet(asset) &&
        flowPaint.TryGetValue((x,y),out var frames) && frames.Contains(v/16*36+u/16);

    void FitTownPaint()=>
        profiles.TownRiverInk=FitCliffInk(townRiverPaint,TownRiverCliff.Right-TownRiverCliff.Left,TownRiverCliff.Bottom);
}
