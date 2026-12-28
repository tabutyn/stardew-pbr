using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly List<(TownCliffCourses.Band Band,Atlas Atlas,int[] Frames,int[] Feet)> townCourses=new();
    readonly Dictionary<(int X,int Y,int Frame),(MapTree Tree,Cutout Paint)> townCanopies=new();
    bool townSouth,townMaze,townEast;
    bool townRiverCliff;
    readonly Dictionary<(int X,int Y),HashSet<int>> townFlow=new();
    readonly List<(int X,int Y,CliffDraw Draw)> townRiverPaint=new();

    void ReadTownCliffs(MapLayer walls,MapLayer? front,MapLayer? always,Func<TileSheet,Atlas> read,bool townMap)
    {
        Tile? At(MapLayer? layer,int x,int y)=>layer!=null && (uint)x<layer.LayerWidth &&
            (uint)y<layer.LayerHeight?layer.Tiles[x,y]:null;
        bool Sheet(TileSheet sheet,int columns,string family)=>sheet.SheetWidth==columns &&
            ShoreCatalog.Family(sheet.ImageSource).Equals(family,StringComparison.OrdinalIgnoreCase);
        int Rock(MapLayer? layer,int x,int y)=>layer==null?-1:terrainSprites.Tile(x,y,layer.Id,staticOnly:true);
        int Wall(int x,int y)=>terrainSprites.Wall(x,y);
        bool north=TownCliffCourses.NorthSite(Wall);
        profiles.TownWestReturn=townMap && north && TownCliffCourses.RidgeSite(Wall) && TownTerraces.WestSite(Wall);
        townSouth=TownCliffCourses.SouthSite(Wall);
        townMaze=TownCliffCourses.MazeSite(Wall,(x,y)=>Rock(always,x,y));
        if(north)
        {
            if(townMap && TownCliffCourses.RidgeSite(Wall))Course(TownCliffCourses.Ridge);
            else Course(TownCliffCourses.NorthLower);
            Course(TownCliffCourses.NorthUpper);
        }
        if(townSouth)Course(TownCliffCourses.South);
        if(!terrainOnly && townMap)ReadPlantings();
        if(townMaze)Course(TownCliffCourses.Maze);
        townEast=TownCliffCourses.EastSite(Wall);
        if(townEast)Course(TownCliffCourses.EastBank);
        profiles.NativeTownTerrain=townMap && TownRailShelf.Native(Wall);
        if(profiles.NativeTownTerrain)Course(TownRailShelf.Band);
        if(townEast && townMap && TownApproaches.SpurSite(Wall))Course(TownApproaches.NorthSpur);
        if(profiles.TownWestReturn)Course(TownApproaches.WestReturn);
        if(townMap && TownApproaches.RiverSite(Wall))Course(TownApproaches.RiverRun);
        else if(townMap && TownApproaches.BendSite(Wall))Course(TownApproaches.RiverBend);
        if(townMap && TownApproaches.RoadSite(Wall))Course(TownApproaches.Road);
        if(townMap && TownApproaches.WestSite(Wall))Course(TownApproaches.West);
        if(townMap && TownApproaches.SoutheastSite(Wall,(x,y)=>Rock(front,x,y)))Course(TownApproaches.Southeast);
        if(townMap && TownApproaches.StepSite(Wall))Course(TownApproaches.Steps);
        if(region.X<TownRiverCliff.Right && region.X+w>TownRiverCliff.Left &&
            region.Y<TownRiverCliff.Bottom &&
            TownRiverCliff.Native(Wall,
                (x,y)=>At(walls,x,y) is StaticTile rock && Sheet(rock.TileSheet,16,"outdoorsTileSheet2")
                    ?rock.TileIndex:-1,
                (x,y)=>At(always,x,y) is { } tile && FlowSheet(tile.TileSheet.ImageSource) && tile.TileSheet.SheetWidth==36))
        {
            townRiverCliff=true;
            Course(TownApproaches.Passage);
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

        void Course(TownCliffCourses.Band band)
        {
            bool east=band==TownCliffCourses.EastBank;
            if(region.X>=band.Right || region.X+w<=band.Left || region.Y>=band.Bottom || region.Y+h<=band.Top ||
                (east?At(walls,115,13):band==TownRailShelf.Band?At(walls,126,83):
                    band==TownApproaches.Southeast?At(front,124,97):
                    band==TownCliffCourses.Ridge?At(walls,5,14):At(walls,band.Left/16,band.Foot)) is not StaticTile foot ||
                read(foot.TileSheet) is not {Width:400,Height:>=352,Art:not null} atlas)return;
            int left=band.Left/16,top=band.Top/16,columns=(band.Right-band.Left)/16;
            int rows=(band.Bottom+15)/16-top;
            var frames=new int[columns*rows];
            for(int y=0;y<rows;y++)
            for(int x=0;x<columns;x++)
            {
                int col=x+left,row=y+top;
                int id=Wall(col,row);
                if(row==band.Foot-3 && band==TownCliffCourses.Maze && Rock(always,col,row) is var crest && crest>=0)
                    id=crest;
                if(band==TownApproaches.Southeast && Rock(front,col,row) is 439 or 413)
                    id=Rock(front,col,row);
                // Keep the back lip and both ends of a corner. These frames
                // are not full front-facing rock tiles on their own.
                frames[y*columns+x]=id>=0 && (SpriteProfiles.RockTile(id) ||
                    TownApproaches.Registered(band) && id is >=412 and <=415)?id:-1;
            }
            var feet=Enumerable.Range(left,columns).Select(col=>Wall(col,band.Foot)).ToArray();
            if(band==TownCliffCourses.Ridge)
            {
                // Use the actual lowest rock in each stack, even if the
                // viewport clips off the stone at the foot of the wall.
                for(int i=0;i<columns;i++)
                {
                    int y=rows-1;
                    while(y>=4 && Wall(i+left,y) is not (369 or 370 or 371 or 396 or
                        442 or 443 or 523 or >=539 and <=544))y--;
                    if(y<4){Course(TownCliffCourses.NorthLower);return;}
                    feet[i]=y;
                }
            }
            townCourses.Add((band,atlas,frames,feet));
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

    void FitTownCliffArt()
    {
        profiles.TownRiverInk=FitCliffInk(townRiverPaint,TownRiverCliff.Right-TownRiverCliff.Left,TownRiverCliff.Bottom);
        foreach(var (band,atlas,frames,feet) in townCourses)
        {
            uint Ink(int frame,int x,int y)=>atlas.Art![(frame/25*16+y)*400+frame%25*16+x].PackedValue;
            int width=band.Right-band.Left,columns=width/16;
            int offset=band.Top%16;
            (uint,bool) Pixel(int x,int y)
            {
                y+=offset;
                int id=frames[y/16*columns+x/16];
                return (id>=0?Ink(id,x%16,y%16):0,false);
            }
            var turf=CliffProfile.TurfPalette(Ink);
            if(TownApproaches.Registered(band))
            {
                profiles.TownMeshes.Add(new(band,frames,Ink,turf));
                continue;
            }
            var field=new CliffReliefField(width,band.Bottom-band.Top,Pixel,turf);
            if(band==TownCliffCourses.Ridge)
            {
                var cache=new Dictionary<CliffArt,CliffProfile>();
                profiles.TownRidge=new CliffProfile?[columns];
                for(int i=0;i<columns;i++)
                {
                    int Above(int n)=>frames[(feet[i]-n)*columns+i];
                    if(CliffArt.Match(Above(0),Above) is not { } stamp)continue;
                    if(!cache.TryGetValue(stamp,out var model))
                        cache[stamp]=model=new(stamp,Ink,turf);
                    profiles.TownRidge[i]=model;
                }
            }
            profiles.TownCliffs.Add((band,field,feet));
            if(band==TownCliffCourses.EastBank)
            {
                var paint=new List<(int X,int Y,CliffDraw Draw)>();
                for(int y=0;y<frames.Length/columns;y++)
                for(int x=0;x<columns;x++)
                    if(frames[y*columns+x]>=0)
                        paint.Add((16*x,16*y-offset,new(atlas,frames[y*columns+x],false)));
                profiles.TownEastInk=FitCliffInk(paint,width,band.Bottom-band.Top);
            }
        }
    }
}
