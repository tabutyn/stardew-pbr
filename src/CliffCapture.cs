using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly record struct CliffDraw(Atlas? Sheet,int Frame,bool Vine)
    {
        internal (uint Ink,bool Vine) Ink(int x,int y)
        {
            if(Sheet?.Art is not { } ink)return default;
            int cols=Sheet.Width/16,u=Frame%cols*16+x,v=Frame/cols*16+y;
            return (ink[v*Sheet.Width+u].PackedValue,Vine);
        }
    }

    readonly List<(int Cell,int Left,int Bottom,Atlas Sheet,CliffArt Art)> cliffArt=new();
    readonly List<(int X,int Y,int Toe,Atlas Sheet,int Frame)> cliffCaps=new();

    readonly Dictionary<(int X,int Y),int> vinePaint=new();
    (MapTree Tree,Atlas Sheet,Cutout Paint,HashSet<(int X,int Y)> Cells)? mountainCanopy;
    (Atlas Sheet,short[] Frames)? flowerCove;
    bool farmCourses;
    (Atlas Spring,int[] Frames,List<(int Cell,int Tile)> Overlays)? groundTiles;

    // Tile atlas and frame IDs are captured on the game thread. Never
    // sample the final scene (shadows and passing actors are transient).
    Atlas? townPavers,islandTurf,islandSand,secondaryTurf;
    readonly List<int> sandStones=new();
    readonly HashSet<int> cappedPaving=new();
    readonly List<(int Cell,int Tile,bool Town)> paving=new();

    void ReadGroundTiers(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(!outdoorsMap || location.Map.GetLayer("Back") is not { } back)return;
        int columns=(w+15)/16+2,rows=(h+15)/16+2;
        var ids=new int[columns*rows];
        Array.Fill(ids,-1);
        var outdoor=location.Map.TileSheets.Where(t=>t.SheetWidth==25 &&
            ShoreCatalog.Family(t.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)).ToHashSet();
        var secondary=location.Map.TileSheets.Where(t=>t.SheetWidth==16 &&
            ShoreCatalog.Family(t.ImageSource).Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase)).ToHashSet();
        var town=location.Map.TileSheets.Where(t=>t.SheetWidth==32 && TownUpgradeArt.Sheet(t.ImageSource)).ToHashSet();
        var islands=location.Map.TileSheets.Where(t=>t.SheetWidth==32 &&
            t.ImageSource.EndsWith("_island_tilesheet_1",StringComparison.OrdinalIgnoreCase)).ToHashSet();
        if(outdoor.Count==0 && secondary.Count==0 && town.Count==0 && islands.Count==0 && locationName!="IslandSouthEast")return;
        var overlays=new List<(int Cell,int Tile)>();
        var layers=new[]{location.Map.GetLayer("Back2"),location.Map.GetLayer("Buildings"),
            location.Map.GetLayer("Front")};
        for(int j=0;j<ids.Length;j++)
        {
            int x=Math.Clamp(region.X/16+j%columns-1,0,back.LayerWidth-1);
            int y=Math.Clamp(region.Y/16+j/columns-1,0,back.LayerHeight-1);
            // Animated flower patches have a stable floor even when their
            // blossom ink changes. Use the authored first frame on every layer.
            var frame=MapTerrain.FirstFrame(back.Tiles[x,y]);
            if(frame is { } tile && outdoor.Contains(tile.TileSheet))
            {
                ids[j]=tile.TileIndex;
                if(GroundTiers.StoneTile(tile.TileIndex,false))paving.Add((j,tile.TileIndex,false));
                // The three paving tiles under the dressed stone return
                // share the second grass tier. Other street 838s stay low.
                if(tile.TileIndex==838 && y>0 && layers.Any(l=>l!=null && x<l.LayerWidth && y<=l.LayerHeight &&
                    l.Tiles[x,y-1] is { } cap && town.Contains(cap.TileSheet) && cap.TileIndex is 972 or 980 or 981))
                    cappedPaving.Add(j);
            }
            else if(frame is { } extra && secondary.Contains(extra.TileSheet))
            {
                secondaryTurf??=read(Game1.content.Load<Texture2D>("Maps/spring_outdoorsTileSheet2"));
                ids[j]=GroundTiers.SecondaryTurf+extra.TileIndex;
            }
            else if(frame is { } grass && islands.Contains(grass.TileSheet) &&
                grass.TileIndex is >=608 and <=671)
            {
                islandTurf??=read(Game1.content.Load<Texture2D>("Maps/spring_island_tilesheet_1"));
                ids[j]=GroundTiers.IslandTurf+grass.TileIndex;
            }
            else if(back.Tiles[x,y] is { TileIndex:134 } sand && IslandArt.IsSheet(sand.TileSheet.ImageSource))
            {
                islandSand??=read(Game1.content.Load<Texture2D>("Maps/island_tilesheet_1"));
                sandStones.Add(j);
            }
            else if(frame is { } road && town.Contains(road.TileSheet) &&
                GroundTiers.StoneTile(road.TileIndex,true))
            {
                ids[j]=GroundTiers.StreetTurf+road.TileIndex;
                paving.Add((j,road.TileIndex,true));
            }
            foreach(var layer in layers)
                if(layer!=null && x<layer.LayerWidth && y<layer.LayerHeight &&
                    MapTerrain.FirstFrame(layer.Tiles[x,y]) is { } t && outdoor.Contains(t.TileSheet) &&
                    GroundTiers.GrassOverlay(t.TileIndex))
                    overlays.Add((j,t.TileIndex));
        }
        if(paving.Any(t=>t.Town))townPavers=read(Game1.content.Load<Texture2D>("Maps/spring_town"));
        if(sandStones.Count==0 && paving.Count==0 && overlays.Count==0 && !ids.Any(id=>id>=0))return;
        var spring=read(Game1.content.Load<Texture2D>("Maps/spring_outdoorsTileSheet"));
        if(spring is {Width:400,Height:>=384,Art:not null})groundTiles=(spring,ids,overlays);
    }

    byte[]? FitGroundTiers()
    {
        if(groundTiles is not { } data)return null;
        uint Ink(int id,int x,int y)
        {
            if(id>=GroundTiers.IslandTurf)
            {
                var (sheet,offset,cols)=id>=GroundTiers.StreetTurf?(townPavers,GroundTiers.StreetTurf,32):
                    id>=GroundTiers.SecondaryTurf?(secondaryTurf,GroundTiers.SecondaryTurf,16):
                    (islandTurf,GroundTiers.IslandTurf,32);
                id-=offset;
                if(sheet is not {Art:{ } art} atlas || atlas.Width!=cols*16 || id>=cols*(atlas.Height/16))return 0;
                return art[(id/cols*16+y)*atlas.Width+id%cols*16+x].PackedValue;
            }
            return (uint)id<25*(data.Spring.Height/16)
                ?data.Spring.Art![(id/25*16+y)*400+id%25*16+x].PackedValue:0;
        }
        var field=GroundTiers.Fit(w,h,data.Frames,Ink,data.Overlays);
        if(sandStones.Count>0 && islandSand is {Art:{ } sand,Width:512,Height:>=80})
            field=GroundTiers.Pave(w,h,field,sandStones.Select(j=>(j,134,false)).ToList(),
                (_,_,u,v)=>sand[(64+v)*512+96+u].PackedValue);
        if(paving.Count==0)return field;
        uint Paint(bool town,int id,int x,int y)
        {
            if(!town)return Ink(id,x,y);
            if(townPavers is not {Width:512,Art:{ } art} atlas || id>=32*(atlas.Height/16))return 0;
            return art[(id/32*16+y)*512+id%32*16+x].PackedValue;
        }
        return GroundTiers.Pave(w,h,field,paving,Paint,cappedPaving);
    }
    readonly Dictionary<(int X,int Y),int> calderaCrown=new();

    void ReadCalderaCrown(xTile.Layers.Layer walls,Func<xTile.Tiles.TileSheet,Atlas> read)
    {
        if(locationName!="Caldera" || walls.LayerWidth!=48 || walls.LayerHeight!=48 ||
            walls.Tiles[22,11] is not {TileSheet:{SheetWidth:9} native} ||
            !CalderaArt.Sheet(native.ImageSource) ||
            !CalderaCrown.Native((x,y)=>walls.Tiles[x,y] is { } tile && tile.TileSheet==native?tile.TileIndex:-1))
            return;
        var atlas=read(native);
        if(atlas is not {Width:144,Height:>=256,Art:not null})return;
        var paint=new List<(int X,int Y,CliffDraw Draw)>();
        for(int y=CalderaCrown.Top/16;y<CalderaCrown.Bottom/16;y++)
        for(int x=CalderaCrown.Left/16;x<CalderaCrown.Right/16;x++)
        {
            if(walls.Tiles[x,y] is not xTile.Tiles.StaticTile tile || tile.TileSheet!=native ||
                !CalderaCrown.Tile(x,y,tile.TileIndex))continue;
            calderaCrown.Add((x,y),tile.TileIndex);
            paint.Add((16*x-CalderaCrown.Left,16*y-CalderaCrown.Top,new CliffDraw(atlas,tile.TileIndex,false)));
        }
        profiles.CalderaCrownInk=FitCliffInk(paint,CalderaCrown.Width,CalderaCrown.Height);
    }

    void ReadMountainCanopy(GameLocation location,Func<Texture2D,Atlas> read)
    {
        const int left=13,top=1,width=7,rows=7,first=112;
        if(locationName!="Mountain" || region.X>=(left+width)*16 || region.X+w<=left*16 ||
            region.Y>=(top+rows)*16 || region.Y+h<=top*16 ||
            location.Map.GetLayer("AlwaysFront") is not {LayerWidth:>=20,LayerHeight:>=8} crown ||
            location.Map.GetLayer("Buildings") is not {LayerWidth:>=20,LayerHeight:>=8} roots ||
            location.Map.GetLayer("Front") is not {LayerWidth:>=20,LayerHeight:>=8} branches ||
            crown.Tiles[left,top] is not xTile.Tiles.StaticTile {TileIndex:first,TileSheet:{SheetWidth:16} native} ||
            !ShoreCatalog.Family(native.ImageSource).Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase))
            return;
        bool Match(xTile.Tiles.Tile? t,int id)=>t is xTile.Tiles.StaticTile && t.TileSheet==native && t.TileIndex==id;
        if(!Match(crown.Tiles[19,4],166) || !Match(branches.Tiles[14,6],193) ||
            !Match(roots.Tiles[16,7],211))return;
        var sheet=read(Game1.content.Load<Texture2D>(native.ImageSource));
        if(sheet is not {Width:256,Height:>=224,Art:{ } art})return;
        var tree=new MapTree(left-region.X/16,top-region.Y/16,width,rows,0,7);
        var paint=new Cutout(tree.X*16+width*8,(tree.Y+rows)*16,width*16,rows*16){CompleteArt=true};
        var cells=new HashSet<(int X,int Y)>();
        for(int y=0;y<rows;y++)
        for(int x=0;x<width;x++)
        {
            int col=left+x,row=top+y,id=first+y*16+x;
            if(!Match(crown.Tiles[col,row],id) && !Match(branches.Tiles[col,row],id) &&
                !Match(roots.Tiles[col,row],id))continue;
            cells.Add((col,row));
            if(terrainOnly)continue;
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)
            {
                var pixel=art[(id/16*16+v)*sheet.Width+x*16+u];
                if(pixel.A>=128)paint.Paint(tree.X*16+x*16+u,tree.Y*16+y*16+v,pixel.PackedValue);
            }
        }
        mountainCanopy=(tree,sheet,paint,cells);
    }

    MapTree? MountainCanopy(Atlas tex,int x,int y,float u,float v)
    {
        if(mountainCanopy is not { } canopy || tex.Name!=canopy.Sheet.Name ||
            !canopy.Cells.Contains((x,y)))return null;
        return MathF.Abs(u-(x-13)*16)<.01f && MathF.Abs(v-(y+6)*16)<.01f?canopy.Tree:null;
    }

    // Resolve IDs on the game thread, even when the crown is just outside
    // the capture. Refuse a mixed-sheet column or a different atlas grid.
    void ReadCliffs(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(location.Map.GetLayer("Buildings") is not { } layer)return;
        ReadMountainCanopy(location,read);
        var sheets=new Dictionary<xTile.Tiles.TileSheet,Atlas>();
        var returnWidths=new Dictionary<(Atlas Sheet,int Foot,bool North,bool Covered),float?>();
        int cols=(w+15)/16;
        var front=location.Map.GetLayer("Front");
        var always=location.Map.GetLayer("AlwaysFront");
        int Outdoor(xTile.Layers.Layer? source,int x,int y)=>
            source!=null && (uint)x<source.LayerWidth && (uint)y<source.LayerHeight &&
            source.Tiles[x,y] is xTile.Tiles.StaticTile {TileSheet:{SheetWidth:25} info} cell &&
            ShoreCatalog.Family(info.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)
                ?cell.TileIndex:-1;
        // Native festivals temporarily mount the same layout as Temp.
        bool flower=FlowerDanceCliffs.Native((x,y)=>Outdoor(layer,x,y),(x,y)=>Outdoor(front,x,y));
        Atlas Sheet(xTile.Tiles.TileSheet native)
        {
            if(!sheets.TryGetValue(native,out var sheet))
                sheets[native]=sheet=read(Game1.content.Load<Texture2D>(native.ImageSource));
            return sheet;
        }
        if(!terrainOnly && location.Map.TileSheets.Any(t=>t.SheetWidth==32 && TownUpgradeArt.Sheet(t.ImageSource)))
            ReadPlantings(location.Map.Layers,Sheet);
        ReadStreamFall(front,always,Sheet);
        if(terrainSprites.UsesAssets && !terrainSprites.Mixed)
        {
            if(terrainSprites.Layout==TerrainLayout.Town)ReadTownPaint(layer,front,always,Sheet);
            return;
        }
        ReadCalderaCrown(layer,Sheet);
        ReadGroveCliffs(layer,front,Sheet);
        ReadMountainTrailCliffs(layer,location.Map.GetLayer("Back"),front,Sheet);
        ReadNativeCliffTurns(layer,location.Map.GetLayer("Back"),Sheet);
        if(layer is {LayerWidth:65,LayerHeight:30} && region.Y<BusStopNorthCliff.Bottom &&
            region.X+w>BusStopNorthCliff.Left &&
            BusStopNorthCliff.Native((x,y)=>Outdoor(layer,x,y),(x,y)=>
                layer.Tiles[x,y] is xTile.Tiles.StaticTile {TileSheet:{SheetWidth:16} native} cell &&
                ShoreCatalog.Family(native.ImageSource).Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase)
                ?cell.TileIndex:-1))
        {
            var paint=new List<(int X,int Y,CliffDraw Draw)>();
            for(int y=0;y<BusStopNorthCliff.Bottom/16;y++)
            for(int x=BusStopNorthCliff.Left/16;x<BusStopNorthCliff.Right/16;x++)
                if(layer.Tiles[x,y] is xTile.Tiles.StaticTile stone &&
                    MapCliffDraw("BusStop",layer.Id,x,y,stone,Sheet) is { } draw)
                    paint.Add((x*16-BusStopNorthCliff.Left,y*16,draw));
            if(FitSolidCourseInk(paint,BusStopNorthCliff.Right-BusStopNorthCliff.Left,BusStopNorthCliff.Bottom) is { } north)
            {
                profiles.BusStopNorthCourse=new(north.Relief);
                profiles.BusStopNorthInk=north.Ink;
            }
        }
        if(locationName=="Railroad" && tileData.Any(t=>t.RailBluffBand!=0))
            ReadRailroadCliffArt(location.Map,Sheet);
        var forest=ReadSewerCliff(layer,front,location.Map.GetLayer("Back"),Sheet);
        var forestWalls=forest?.GetLayer("Buildings");
        var forestFront=forest?.GetLayer("Front");
        bool guided=farmCourses || world.ForestBluffs || tileData.Any(t=>t.BackwoodsBand!=0);
        if(region.Y<WoodlandCliffEnd.Bottom && region.Y+h>48 &&
            string.Equals(location.mapPath.Value?.Replace('\\','/'),"Maps/Farm_Foraging",StringComparison.OrdinalIgnoreCase) &&
            WoodlandCliffEnd.Native((x,y)=>Outdoor(layer,x,y),(x,y)=>Outdoor(location.Map.GetLayer("Back"),x,y)))
            foreach(int col in WoodlandCliffEnd.Columns)
            {
                int left=col*16-region.X;
                if(left<1 || left+16>=w || layer.Tiles[col,7] is not { } foot ||
                    Sheet(foot.TileSheet) is not {Width:400,Height:>=352,Art:{ } ink})continue;
                profiles.WoodlandCliffEnds.Add(new(col,left,(x,y)=>{
                    int id=Outdoor(layer,col,y/16);
                    return ink[(id/25*16+y%16)*400+id%25*16+x].A;
                }));
            }
        if(tileData.Any(tile=>tile.IslandSoutheastCliff))
        {
            const int reliefLeft=IslandSoutheastCliffs.ReliefLeft,reliefTop=IslandSoutheastCliffs.ReliefTop;
            if(region.X+w>reliefLeft && region.Y+h>reliefTop && region.Y<IslandSoutheastCliffs.End)
            {
                var paint=new List<(int X,int Y,CliffDraw Draw)>();
                for(int y=reliefTop/16;y<IslandSoutheastCliffs.End/16;y++)
                for(int x=reliefLeft/16;x<IslandSoutheastCliffs.Width/16;x++)
                    if(layer.Tiles[x,y] is xTile.Tiles.StaticTile stone &&
                        MapCliffDraw("Island_SE",layer.Id,x,y,stone,Sheet) is { } draw)
                        paint.Add((x*16-reliefLeft,y*16-reliefTop,draw));
                if(FitSolidCourseInk(paint,IslandSoutheastCliffs.ReliefWidth,IslandSoutheastCliffs.ReliefHeight) is { } coastal)
                {
                    profiles.IslandSoutheastRelief=coastal.Relief;
                    profiles.IslandSoutheastInk=coastal.Ink;
                }
            }
            const int archLeft=IslandSoutheastCliffs.StampLeft/16,archTop=IslandSoutheastCliffs.StampTop/16;
            if(region.X<IslandSoutheastCliffs.StampLeft+StreamArch.Width &&
                region.X+w>IslandSoutheastCliffs.StampLeft && region.Y<IslandSoutheastCliffs.StampTop+StreamArch.Height &&
                StreamArch.Matches((x,y)=>Outdoor(layer,x,y),archLeft,archTop) &&
                Sheet(layer.Tiles[archLeft,archTop].TileSheet) is {Width:400,Height:>=(1820/25+1)*16,Art:{ } stamp})
                profiles.IslandSoutheastArch=new(IslandSoutheastCliffs.StampLeft,IslandSoutheastCliffs.StampTop,(col,row)=>
                {
                    int x=col-IslandSoutheastCliffs.StampLeft,y=row-IslandSoutheastCliffs.StampTop;
                    if(y>=48 && x is >=16 and <48)return false;
                    int id=1742+y/16*25+x/16;
                    return stamp[(id/25*16+y%16)*400+id%25*16+x%16].A>=200;
                });
            for(int y=25;y<28;y++)
            for(int x=34;x<43;x++)
            {
                int left=x*16-region.X,top=y*16-region.Y;
                if((uint)left>=w || (uint)top>=h || !tileData[top/16*cols+left/16].Water ||
                    layer.Tiles[x,y] is not { } tile ||
                    !IslandSoutheastCliffs.CoastalStone(x,y,Outdoor(layer,x,y)) ||
                    Sheet(tile.TileSheet) is not {Width:400,Art:{ } coastalInk})continue;
                int u=tile.TileIndex%25*16,v=tile.TileIndex/25*16;
                if((v+16)*400>coastalInk.Length)continue;
                for(int row=0;row<16;row++)
                for(int col=0;col<16;col++)
                    if(coastalInk[(v+row)*400+u+col].A>=200)profiles.IslandSoutheastStone(left+col,top+row);
            }
        }
        if(tileData.Any(tile=>tile.RiverlandRim==RiverlandRims.NorthLip) &&
            front is {LayerWidth:>RiverlandRims.LipColumn,LayerHeight:>RiverlandRims.LipRow} &&
            Outdoor(front,RiverlandRims.LipColumn,RiverlandRims.LipRow)==RiverlandRims.LipFrame &&
            front.Tiles[RiverlandRims.LipColumn,RiverlandRims.LipRow] is { } lip &&
            Sheet(lip.TileSheet) is {Width:400,Height:>=304,Art:{ } rock})
        {
            int left=RiverlandRims.LipColumn*16-region.X,top=RiverlandRims.LipRow*16-region.Y;
            int u=RiverlandRims.LipFrame%25*16,v=RiverlandRims.LipFrame/25*16;
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
                if(rock[(v+y)*400+u+x].A>=200)profiles.RiverlandFace(left+x,top+y);
        }
        if(tileData.Any(tile=>tile.RiverlandRim==RiverlandRims.North))
            for(int y=0;y<4;y++)
            for(int x=31;x<=37;x++)
            {
                int localX=x*16-region.X,localY=y*16-region.Y;
                if(localX<0 || localX>=w || localY<0 || localY>=h)continue;
                AddCap(layer.Tiles[x,y]);
                AddCap(front?.Tiles[x,y]);

                void AddCap(xTile.Tiles.Tile? t)
                {
                    if(t is not xTile.Tiles.StaticTile {TileSheet:{SheetWidth:25} tileSheet} ||
                        !RiverlandRims.CrownTile(t.TileIndex) || Sheet(tileSheet) is not {Width:400,Art:{ } ink})return;
                    int u=t.TileIndex%25*16,v=t.TileIndex/25*16;
                    for(int row=0;row<16;row++)
                    for(int col=0;col<16;col++)
                        if(ink[(v+row)*400+u+col].A>=200)profiles.RiverlandCap(localX+col,localY+row);
                }
            }
        if(flower && region.X<FlowerDanceCliffs.CoveRight && region.X+w>FlowerDanceCliffs.CoveLeft &&
            region.Y<FlowerDanceCliffs.CoveBottom && region.Y+h>FlowerDanceCliffs.CoveApproach &&
            layer.Tiles[55,29] is { } coveFoot &&
            Sheet(coveFoot.TileSheet) is {Width:400,Height:>=400,Art:not null} cove)
        {
            const int columns=(FlowerDanceCliffs.CoveRight-FlowerDanceCliffs.CoveLeft)/16;
            const int rows=(FlowerDanceCliffs.CoveBottom-FlowerDanceCliffs.CoveTop)/16;
            var frames=new short[columns*rows];
            for(int y=0;y<rows;y++)
            for(int x=0;x<columns;x++)
            {
                int col=FlowerDanceCliffs.CoveLeft/16+x,row=FlowerDanceCliffs.CoveTop/16+y;
                frames[y*columns+x]=(short)Outdoor(layer,col,row);
            }
            flowerCove=(cove,frames);
        }
        int firstColumn=Math.Max(0,region.X/16),firstRow=Math.Max(2,region.Y/16);
        int lastColumn=Math.Min(layer.LayerWidth-1,(region.X+w+15)/16);
        int lastRow=Math.Min(layer.LayerHeight,(region.Y+h+15)/16+3);
        for(int y=firstRow;y<lastRow;y++)
        for(int x=Math.Max(1,firstColumn-1);x<Math.Min(layer.LayerWidth-1,lastColumn+1);x++)
        {
            if(layer.Tiles[x,y] is not xTile.Tiles.StaticTile {TileIndex:1394 or 541,TileSheet:{SheetWidth:25} native} foot ||
                !ShoreCatalog.Family(native.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))continue;
            int TileAt(int col,int row)=>layer.Tiles[col,row] is xTile.Tiles.StaticTile t &&
                t.TileSheet==native?t.TileIndex:-1;
            if(foot.TileIndex==1394)
            {
                if(sewerCliff is { } known && x*16-region.X==known.Grate.Left+16 &&
                    y*16-region.Y==known.Grate.Top+32)continue;
                if(SewerGrate.Matches((u,v)=>TileAt(x-1+u,y-2+v)) &&
                    Sheet(native) is {Width:400,Height:>=896,Art:not null} grate)
                    profiles.SewerGrates.Add(new((x-1)*16-region.X,(y-2)*16-region.Y,
                        (id,u,v)=>grate.Art[(id/25*16+v)*400+id%25*16+u].PackedValue));
            }
            else if(y>=3 && x+2<layer.LayerWidth && (x+2)*16<region.X+w &&
                WetCliff.Matches((u,v)=>TileAt(x+u,y-3+v),(u,v)=>location.isWaterTile(x+u,y-3+v)) &&
                Sheet(native) is {Width:400,Height:>=352,Art:not null} coast)
                profiles.WetCliffs.Add(new(x*16-region.X,(y-3)*16-region.Y,
                    (id,u,v)=>coast.Art[(id/25*16+v)*400+id%25*16+u].PackedValue));
        }
        IEnumerable<(int Cell,int X,int Y)> Candidates()
        {
            int left=region.X/16,top=region.Y/16,rows=tileData.Length/cols;
            for(int i=0;i<tileData.Length;i++)yield return (i,left+i%cols,top+i/cols);
            if(!guided)yield break;
            // Read only the neighboring stamps a guided face can reach.
            // They supply the real lower toe and the samples used to
            // smooth across a cliff tile that straddles the viewport.
            int last=Math.Min(layer.LayerHeight,top+rows+(world.ForestBluffs?8:4));
            for(int y=top+rows;y<last;y++)
            for(int x=left;x<left+cols;x++)yield return (-1,x,y);
            for(int y=top;y<last;y++)
            {
                yield return (-1,left-1,y);
                yield return (-1,left+cols,y);
            }
        }
        foreach(var (i,x,y) in Candidates())
        {
            bool outside=i<0;
            if(terrainSprites.Mixed && !outside && !Terrain.SiteOwned(tileData[i]))continue;
            int foot=outside?0:tileData[i].CliffFoot;
            if((uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight)continue;
            var tile=layer.Tiles[x,y];
            if(!outside && (farmCourses || locationName=="Backwoods"))
            {
                int u=x*16-region.X,v=y*16-region.Y;
                if(Outdoor(front,x,y) is >=412 and <=415)profiles.FarmForeground.Add((u,v));
                int side=Outdoor(layer,x,y);
                if(side is 391 or 394 or 416 or 419)
                {
                    bool east=side is 391 or 416;
                    profiles.FarmSides.Add((u,v,east));
                    if(groundTiles is { } data)
                        profiles.FarmSideInk[(u,v)]=FarmSideMesh.Trace(east,(a,b)=>
                            data.Spring.Art![(side/25*16+b)*400+side%25*16+a].PackedValue);
                }
            }
            if(!outside && !farmCourses && y>=2 && tile is xTile.Tiles.StaticTile {TileIndex:341 or 344 or 366 or 369,
                TileSheet:{SheetWidth:25} stripSheet} &&
                ShoreCatalog.Family(stripSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
            {
                int AboveStrip(int j)=>layer.Tiles[x,y-j] is xTile.Tiles.StaticTile t && t.TileSheet==stripSheet?t.TileIndex:-1;
                bool covered=(tile.TileIndex is 341 or 344) && y+1<layer.LayerHeight && layer.Tiles[x,y+1]==null &&
                    PaintedCliffReturn.CoveredFoot(tile.TileIndex,AboveStrip(2),AboveStrip(1));
                int returnFoot=covered?tile.TileIndex+25:tile.TileIndex;
                if(covered || PaintedCliffReturn.Matches(returnFoot,AboveStrip(2),AboveStrip(1)))
                {
                    var atlas=Sheet(stripSheet);
                    if(atlas is {Width:400,Height:>=352,Art:not null})
                    {
                        bool north=y==2 && !covered;
                        var key=(atlas,returnFoot,north,covered);
                        if(!returnWidths.TryGetValue(key,out var width))
                        {
                            uint Ink(int id,int u,int v)=>atlas.Art[(id/25*16+v)*atlas.Width+id%25*16+u].PackedValue;
                            returnWidths[key]=width=PaintedCliffReturn.FindGrass(returnFoot,north,Ink,CliffProfile.TurfPalette(Ink),covered);
                        }
                        if(width is >=4 and <=13)
                        {
                            int end=(i/cols+1)*16;
                            int join=flower && FlowerDanceCliffs.NorthReturn(x,y)?end+16:0;
                            profiles.PaintedCliffReturns.Add(new(i%cols*16,end,returnFoot==366,width.Value,covered,y==2,join));
                        }
                    }
                }
            }
            if(!outside && !farmCourses && tile is {TileIndex:1708} &&
                CliffMouthMap.Match(layer,front,always,x+1,y) is { } mouthSheet)
            {
                var mouth=Sheet(mouthSheet);
                if(mouth is {Width:400,Height:>=1104,Art:not null})
                    profiles.CliffMouths.Add(new(i%cols*16,(i/cols+1)*16,
                        (id,u,v)=>mouth.Art[(id/25*16+v)*400+id%25*16+u].PackedValue,
                        isolated:layer.LayerWidth==3 && layer.LayerHeight==4));
            }
            // Recognize the complete mixed-sheet stamp without adding a
            // new cliff foot to the map's walkable level graph.
            if(!outside && ReviewCliffMap.VineWall(layer,x,y))
            {
                ReadVineRelief(layer,x,y,i,Sheet);
                vinePaint[(i%cols,i/cols-2)]=697;
                vinePaint[(i%cols,i/cols-1)]=729;
            }
            if(foot==0 && !guided)continue;
            // Look past an overlay only if the whole same-atlas course
            // matches. Resolve these against the map, even across crops.
            bool hasFront=front!=null && x<front.LayerWidth && y<front.LayerHeight;
            CliffArt? Course(bool overlay)
            {
                if(tile==null || tile.TileSheet.SheetWidth!=25 ||
                    !guided && tile.TileIndex!=foot && (tile.TileIndex,foot)!=(523,543))return null;
                if(terrainSprites.Outdoor(x,y,overlay) is not { } stack)return null;
                int id=stack.Above(0);
                if(id is not (365 or 370 or 371 or 396 or 399 or 442 or 443 or 523 or >=539 and <=548 or
                    1708 or 1710 or >=1956 and <=1958))return null;
                int Above(int n)
                {
                    if(y<n)
                    {
                        int worldX=x+SewerCliff.CleanMapX,worldY=y-n+SewerCliff.CleanMapY;
                        int cap=overlay?SewerForestCell(forestFront,worldX,worldY):-1;
                        return cap>=0?cap:SewerForestCell(forestWalls,worldX,worldY);
                    }
                    return stack.Above(n);
                }
                var match=CliffArt.Match(id,Above,stack.FrontCrest,northEdge:y==2);
                if(match.HasValue)return match;
                if(flower && FlowerDanceCliffs.NorthCourse(x,y,id,Above) is { } festival)return festival;
                if(id==542 && y>=3 && layer.Tiles[x,y-3] is xTile.Tiles.StaticTile
                    {TileSheet:{SheetWidth:16} other} cover &&
                    ShoreCatalog.Family(other.ImageSource).Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase))
                    return CliffArt.UnderCover(id,Above(2),Above(1),cover.TileIndex);
                return world.ForestBluffs && y>=96?CliffArt.DoubleCourse(id,Above):null;
            }
            var match=Course(false);
            if(!match.HasValue && guided && hasFront && front!.Tiles[x,y] is { } overlay)
            {
                tile=overlay;
                match=Course(true);
            }
            if(match is not { } art || tile==null)continue;
            var sheet=Sheet(tile.TileSheet);
            int last=Math.Max(Math.Max(art.Crest,art.Cap),Math.Max(Math.Max(art.Foot,art.Lower),art.Upper));
            if(sheet is not { Width:400,Height:>=352,Art:not null } || (last/25+1)*16>sheet.Height)continue;
            cliffArt.Add((i,(x-region.X/16)*16,(y-region.Y/16+1)*16,sheet,art));
            if(outside)continue;

            // A completed course can carry a short raised platform over
            // the printed water. Identify the upper rim and the matching
            // Front crest on the same sheet before assigning any solid pixels.
            if(!hasFront || y<5 ||
                layer.Tiles[x,y-3] is not {TileIndex:259 or 413} trim || trim.TileSheet!=tile.TileSheet ||
                front!.Tiles[x,y-3] is not xTile.Tiles.StaticTile crest ||
                crest.TileSheet!=tile.TileSheet || crest.TileIndex!=art.Crest)continue;
            int FrameAt(xTile.Tiles.Tile? cell)=>cell is xTile.Tiles.StaticTile && cell.TileSheet==tile.TileSheet
                ?cell.TileIndex:-1;
            int top=FrameAt(front.Tiles[x,y-5]);
            if(top is not (413 or 414 or 438 or 439))top=FrameAt(layer.Tiles[x,y-5]);
            if(top is not (413 or 414 or 416 or 419 or 438 or 439))continue;
            bool WaterBehind(int above)=>i/cols>=above && tileData[i-above*cols].Water;
            if(!WaterBehind(3) && !WaterBehind(4) && !WaterBehind(5))continue;
            int toe=(i/cols+1)*16-4;
            AddCap(5,top);
            int middle=FrameAt(layer.Tiles[x,y-4]);
            AddCap(4,middle is 441 or 444?middle:-1);
            AddCap(3,art.Crest);
            void AddCap(int above,int frame)
            {
                int row=i/cols-above;
                if(row<0)return;
                var data=tileData[row*cols+i%cols];
                if(data.Deck || data.Molten || data.SurfaceZ.HasValue || data.Material.HasValue ||
                    data.NativeWalk.HasValue || data.NativeGrade.HasValue || data.CliffOpening)return;
                // The inner platform is solid when the native Back is
                // dry. Over water, a cap requires explicit opaque art.
                if(frame<0 && data.Water)return;
                cliffCaps.Add((i%cols*16,row*16,toe,sheet,frame));
            }
        }
    }

    static int SewerForestCell(xTile.Layers.Layer? layer,int x,int y)=>
        layer!=null && (uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
        layer.Tiles[x,y] is xTile.Tiles.StaticTile {TileSheet:{SheetWidth:25} sheet} t &&
        ShoreCatalog.Family(sheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)
            ?t.TileIndex:-1;

    xTile.Map? ReadSewerCliff(xTile.Layers.Layer walls,xTile.Layers.Layer? front,xTile.Layers.Layer? back,
        Func<xTile.Tiles.TileSheet,Atlas> read)
    {
        bool compact=walls.LayerWidth==SewerCliff.CleanMapColumns && walls.LayerHeight==SewerCliff.CleanMapRows;
        int dx=compact?SewerCliff.CleanMapX:0,dy=compact?SewerCliff.CleanMapY:0;
        int x0=region.X+16*dx,y0=region.Y+16*dy;
        if(!compact && (x0>=ForestLines.SewerApronRight || x0+w<=SewerCliff.Left || y0>=SewerCliff.ApronBottom || y0+h<=SewerCliff.Top) ||
            walls.LayerWidth<=96-dx || walls.LayerHeight<=101-dy ||
            walls.Tiles[94-dx,99-dy] is not xTile.Tiles.StaticTile {TileSheet:{SheetWidth:25} native} ||
            !ShoreCatalog.Family(native.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
            return null;

        int Cell(xTile.Layers.Layer? layer,int x,int y)=>layer!=null && (uint)(x-dx)<layer.LayerWidth &&
            (uint)(y-dy)<layer.LayerHeight &&
            layer.Tiles[x-dx,y-dy] is xTile.Tiles.StaticTile t && t.TileSheet==native?t.TileIndex:-1;
        bool restored=SewerCliff.Restored((x,y)=>Cell(walls,x,y),(x,y)=>SewerForestCell(back,x-dx,y-dy));
        if(!restored && (compact || x0>=SewerCliff.Right || y0>=SewerCliff.Bottom ||
            !SewerCliff.Native((x,y)=>Cell(walls,x,y))))return null;
        if(read(native) is not {Width:400,Height:>=896,Art:not null} atlas)return null;

        // The event overlay begins halfway up this wall. Recover the
        // adjoining native courses from the Forest map for both the
        // relief filter and atlas-stack matching near the cropped crown.
        var forest=compact?Game1.content.Load<xTile.Map>("Maps/Forest"):null;
        var forestWalls=forest?.GetLayer("Buildings");
        var forestFront=forest?.GetLayer("Front");
        var forestBack=forest?.GetLayer("Back");
        int ForestWall(int x,int y)=>SewerForestCell(forestWalls,x,y);
        if(compact && !SewerCliff.Native(ForestWall) &&
            !SewerCliff.Restored(ForestWall,(x,y)=>SewerForestCell(forestBack,x,y)))
        {
            forest=null;
            forestWalls=null;
            forestFront=null;
        }

        uint Ink(int frame,int u,int v)=>new CliffDraw(atlas,frame,false).Ink(u,v).Ink;
        var grate=new SewerGrate(SewerCliff.GrateLeft-x0,SewerCliff.GrateTop-y0,Ink);
        int cols=(SewerCliff.Right-SewerCliff.Left+15)/16,rows=(SewerCliff.Bottom-SewerCliff.Top)/16;
        var stone=new (int Wall,int Front)[cols*rows];
        for(int y=0;y<rows;y++)
        for(int x=0;x<cols;x++)
        {
            int col=SewerCliff.Left/16+x,row=SewerCliff.Top/16+y;
            int wall=row<dy?SewerForestCell(forestWalls,col,row):Cell(walls,col,row);
            int overlay=row<dy?SewerForestCell(forestFront,col,row):Cell(front,col,row);
            stone[y*cols+x]=(wall>=0 && wall/25<atlas.Height/16?wall:-1,
                SpriteProfiles.RockTile(overlay) && overlay/25<atlas.Height/16?overlay:-1);
        }
        string? season=restored?Game1.season.ToString().ToLowerInvariant():null;
        if(restored)ReadSewerApronArt(back,walls,front,dx,dy,read);
        sewerCliff=(grate,stone,cols,atlas,season,compact);
        if(compact)world.ForestBluffs=true;
        return forest;
    }

    (SewerGrate Grate,(int Wall,int Front)[] Stone,int Columns,Atlas Atlas,string? RestoredSeason,bool Compact)? sewerCliff;

    void FitSewerCliffArt()
    {
        if(sewerCliff is not { } capture)return;
        uint Ink(int frame,int x,int y)=>new CliffDraw(capture.Atlas,frame,false).Ink(x,y).Ink;
        var turf=CliffProfile.TurfPalette(Ink);
        var field=new CliffReliefField(SewerCliff.Right-SewerCliff.Left,SewerCliff.Bottom-SewerCliff.Top,(x,y)=>
        {
            if(capture.Grate.Offset(x+SewerCliff.Left-SewerCliff.GrateLeft,
                y+SewerCliff.Top-SewerCliff.GrateTop).HasValue)return default;
            var (wall,front)=capture.Stone[y/16*capture.Columns+x/16];
            uint ink=front<0?0:Ink(front,x%16,y%16);
            if(ink>>24<200 && wall>=0)ink=Ink(wall,x%16,y%16);
            return (ink,false);
        },turf);
        profiles.SewerGrates.Add(capture.Grate);
        profiles.SewerCliff=new(capture.Grate,field,capture.RestoredSeason is { } season
            ?ElevationFiles.RestoredForest(season):null,capture.Compact);
    }

    readonly List<(int X,int Y,CliffDraw Draw)> sewerApronPaint=new();
    readonly List<(int X,int Y,CliffDraw Draw)> railroadCliffPaint=new();

    void ReadSewerApronArt(xTile.Layers.Layer? back,xTile.Layers.Layer walls,xTile.Layers.Layer? front,
        int dx,int dy,Func<xTile.Tiles.TileSheet,Atlas> read)
    {
        foreach(var layer in new[]{back,walls,front})
        {
            if(layer==null)continue;
            for(int y=SewerCliff.ApronInkTop/16;y<SewerCliff.ApronInkBottom/16;y++)
            for(int x=SewerCliff.ApronInkLeft/16;x<SewerCliff.ApronInkRight/16;x++)
                if((uint)(x-dx)<layer.LayerWidth && (uint)(y-dy)<layer.LayerHeight &&
                    layer.Tiles[x-dx,y-dy] is xTile.Tiles.StaticTile tile &&
                    MapCliffDraw("Forest-SewerClean",layer.Id,x,y,tile,read) is { } draw)
                    sewerApronPaint.Add((x*16-SewerCliff.ApronInkLeft,y*16-SewerCliff.ApronInkTop,draw));
        }
    }

    void ReadRailroadCliffArt(xTile.Map map,Func<xTile.Tiles.TileSheet,Atlas> read)
    {
        // The vertical interval must include the whole native course,
        // even when the camera only sees a few rows of its stone face.
        int first=Math.Max(0,(region.X-1)/16),last=(region.X+w+1)/16;
        foreach(string name in new[]{"Back","Buildings","Front","AlwaysFront"})
        {
            if(map.GetLayer(name) is not { } layer)continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=first;x<=Math.Min(last,layer.LayerWidth-1);x++)
            {
                if(layer.Tiles[x,y] is xTile.Tiles.StaticTile tile &&
                    MapCliffDraw("Railroad",name,x,y,tile,read) is { } draw)
                    railroadCliffPaint.Add((x*16-region.X+1,y*16,draw));
            }
        }
    }

    static CliffDraw? MapCliffDraw(string map,string layer,int x,int y,xTile.Tiles.StaticTile tile,
        Func<xTile.Tiles.TileSheet,Atlas> read)
    {
        var sheet=tile.TileSheet;
        string family=ShoreCatalog.Family(sheet.ImageSource);
        int columns=family=="outdoorsTileSheet"?25:family=="outdoorsTileSheet2"?16:0;
        if(columns==0 || columns!=sheet.SheetWidth || !CliffVisit.Target(map,family,layer,x,y,tile.TileIndex))return null;
        var atlas=read(sheet);
        return atlas.Width==columns*16 && atlas.Art!=null &&
            (uint)tile.TileIndex<(uint)(columns*(atlas.Height/16))?new(atlas,tile.TileIndex,false):null;
    }

    static SpriteProfiles? FitCliffInk(List<(int X,int Y,CliffDraw Draw)> paint,int width,int height)
    {
        if(paint.Count==0)return null;
        var atlas=new SpriteProfiles(width,height);
        var main=paint.FirstOrDefault(p=>p.Draw.Sheet?.Width==400).Draw.Sheet;
        var turf=main is {Height:>=336}
            ?CliffProfile.TurfPalette((id,x,y)=>new CliffDraw(main,id,false).Ink(x,y).Ink):new HashSet<uint>();
        foreach(var (x,y,draw) in paint)
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            uint ink=draw.Ink(u,v).Ink;
            if(ink>>24<200)continue;
            int r=(byte)ink,g=(byte)(ink>>8),b=(byte)(ink>>16);
            atlas.Stone(x+u,y+v,(byte)Math.Max(1,(r+2*g+b)/4),turf.Contains(ink));
        }
        return atlas;
    }

    bool VineWallPaint(int x,int y,Atlas tex,float u,float v)=>
        tex.Width==512 && IslandArt.IsSheet(tex.Name) &&
        vinePaint.TryGetValue((x,y),out int id) && u==id%32*16 && v==id/32*16;

    void FitCliffs()
    {
        if(terrainSprites.UsesAssets && !terrainSprites.Mixed)
        {
            if(terrainSprites.Layout==TerrainLayout.Town)FitTownPaint();
            return;
        }
        FitGroveCliffs();
        FitMountainTrailCliffArt();
        FitNativeCliffArt();
        FitSewerCliffArt();
        // The neighbor columns keep the filtered crest and normal
        // continuous as the Railroad viewport moves sideways.
        if(railroadCliffPaint.Count!=0)
            profiles.RailroadCliffs=FitCliffInk(railroadCliffPaint,w+3,railroadCliffPaint.Max(p=>p.Y)+16);
        profiles.SewerApron=FitCliffInk(sewerApronPaint,SewerCliff.ApronInkRight-SewerCliff.ApronInkLeft,
            SewerCliff.ApronInkBottom-SewerCliff.ApronInkTop);
        if(flowerCove is { } cove)
        {
            const int columns=(FlowerDanceCliffs.CoveRight-FlowerDanceCliffs.CoveLeft)/16;
            uint Ink(int id,int u,int v)=>cove.Sheet.Art![(id/25*16+v)*400+id%25*16+u].PackedValue;
            uint Pixel(int x,int y)=>cove.Frames[(y-FlowerDanceCliffs.CoveTop)/16*columns+
                (x-FlowerDanceCliffs.CoveLeft)/16] is >=0 and <=600 and var id?Ink(id,x%16,y%16):0;
            profiles.FlowerDanceCove=new(Pixel,CliffProfile.TurfPalette(Ink));
        }
        if(cliffArt.Count==0)return;
        int cols=(w+15)/16;
        var cache=new Dictionary<(Atlas,CliffArt),CliffProfile>();
        var palettes=new Dictionary<Atlas,HashSet<uint>>();
        foreach(var (cell,left,bottom,sheet,art) in cliffArt)
        {
            if(!cache.TryGetValue((sheet,art),out var profile))
            {
                uint Ink(int tile,int u,int v)=>sheet.Art![(tile/25*16+v)*sheet.Width+tile%25*16+u].PackedValue;
                if(!palettes.TryGetValue(sheet,out var palette))palettes[sheet]=palette=CliffProfile.TurfPalette(Ink);
                uint Spring(int tile,int u,int v)=>groundTiles is { } data && data.Spring.Height>tile/25*16+v
                    ?data.Spring.Art![(tile/25*16+v)*400+tile%25*16+u].PackedValue:Ink(tile,u,v);
                cache[(sheet,art)]=profile=new(art,Ink,palette,Spring);
            }
            if(cell<0)
                profiles.CliffsOutsideCrop.Add((left,bottom,profile));
            else
            {
                if(Standard)profiles.RegisterCliff(cell%cols,cell/cols,profile);
                tileData[cell]=tileData[cell] with {Cliff=profile};
            }
        }
        foreach(var cap in cliffCaps)
        {
            int u=cap.Frame%25*16,v=cap.Frame/25*16;
            for(int dy=0;dy<16 && cap.Y+dy<h;dy++)
            for(int dx=0;dx<16 && cap.X+dx<w;dx++)
                if(cap.Frame<0 || cap.Sheet.Art![(v+dy)*400+u+dx].A>=200)
                    profiles.CliffCap((cap.Y+dy)*w+cap.X+dx,cap.Toe);
        }
    }
}
