using StardewPBR;

// Exercise the same mask and mesh routines for every seasonal copy.
// Never write sheet pixels or reconstructed art to the survey report.
static class Assemblies
{
    internal static IEnumerable<object> Check(SortedDictionary<string,xTile.Map> maps,SortedDictionary<string,Sheet> sheets)
    {
        int carts=0,meters=0,stems=0,crowns=0,beds=0,landings=0;
        var unmatched=new List<string>();
        foreach(var (asset,map) in maps)
        {
            var front=map.GetLayer("Front");
            var walls=map.GetLayer("Buildings");
            int Wall(int x,int y)
            {
                if(walls==null || (uint)x>=walls.LayerWidth || (uint)y>=walls.LayerHeight ||
                    walls.Tiles[x,y] is not {TileSheet:{SheetWidth:25} s} tile ||
                    !s.ImageSource.EndsWith("_outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))return -1;
                return tile is xTile.Tiles.AnimatedTile a?a.TileFrames[0].TileIndex:tile.TileIndex;
            }
            foreach(var l in map.Layers)
            for(int y=0;y<l.LayerHeight;y++)
            for(int x=0;x<l.LayerWidth;x++)
            {
                if(l.Tiles[x,y] is not {TileSheet:{SheetWidth:25} sheet} t ||
                    !sheet.ImageSource.EndsWith("_outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))continue;
                int id=t.TileIndex;
                if(l.Id=="Back" && walls!=null && x<walls.LayerWidth && y<walls.LayerHeight && walls.Tiles[x,y]==null)
                {
                    if(id is 1246 or 1322 && ShoreFit.OpenBed(ShoreCatalog.Family(sheet.ImageSource),25,id,false))beds++;
                    bool approach=Terrain.PathLanding(id,x,y,Wall);
                    if(approach)landings++;
                    if(asset=="Maps/Forest" && (x,y) is (38,83) or (41,78) && !approach)
                        throw new InvalidDataException($"Unseated Forest plank approach {x},{y}");
                }
                if(l.Id=="Buildings" && id is 958 or 1057)
                {
                    if(front==null || y==0 || x>=front.LayerWidth || y>front.LayerHeight ||
                        front.Tiles[x,y-1] is not { } top || top.TileSheet!=sheet || top.TileIndex!=id-25)
                        unmatched.Add($"{asset} {x},{y} {id}");
                    else if(id==958)carts++;else meters++;
                }
                if(id is 7 or 107 or 168)
                {
                    if(MapTree.FromTile(id,x,y) is not {Rows:7})throw new InvalidDataException(asset);
                    if(id==7)crowns++;else stems++;
                }
            }
        }
        yield return new{carts,meters,stems,crowns,beds,landings,unmatched};
        foreach(string season in new[]{"spring","summer","fall","winter"})
        {
            var sheet=sheets[$"Maps/{season}_outdoorsTileSheet"];
            uint Pixel(int x,int y)=>BitConverter.ToUInt32(sheet.Bytes,4*(y*sheet.Width+x));
            var lip=new ShoreFit.Contact[256];
            var ground=ShoreFit.GroundPalette(Pixel);
            for(int j=0;j<256;j++)
                lip[j]=ShoreFit.Classify("outdoorstilesheet",Pixel(237%25*16+j%16,237/25*16+j/16),ground);
            var bend=new ShoreFit();
            bend.Add(0,0,new(Dry.W,Terrain.DefaultWater,lip,Timber:Dry.S));
            bend.Solve(pond:true);
            var bank=bend.Mesh(0,0);
            float bankZ=bank.Height(2,13),channelZ=bank.Height(12,15);
            if(!(bankZ>Terrain.DefaultWater && bankZ<=0) || channelZ!=Terrain.DefaultWater)
                throw new InvalidDataException($"{season} timber end {bankZ}, {channelZ}");
            yield return new{season,bankZ,channelZ};
            foreach(var (design,first) in new[]{(Design.MapRailCart,933),(Design.MapFareMeter,1032)})
            {
                int ink=0,covered=0;
                var mask=new byte[512];
                var model=Builder.Make(design,16,32,Designs.Depth(design,16,32,0));
                for(int y=0;y<32;y++)
                for(int x=0;x<16;x++)
                {
                    if(Pixel(first%25*16+x,first/25*16+y)>>24<128)continue;
                    ink++;mask[y*16+x]=1;
                }
                var skin=SpriteSkin.Shape(model,mask,false,preserveSolid:true);
                int spill=0;
                for(int i=0;i<mask.Length;i++)
                    if(skin.Hit(i%16,i/16,out _,out _))
                    {
                        if(mask[i]!=0)covered++;else spill++;
                    }
                if(ink==0 || covered!=ink || spill!=0)
                    throw new InvalidDataException($"{season} {design}: {covered}/{ink}, {spill} outside");
                yield return new{season,model=design.ToString(),ink,covered,spill};
            }
            foreach(int column in new[]{6,16,0})
            {
                var atlas=column==0?sheets[$"Maps/{season}_outdoorsTileSheet2"]:sheet;
                int w=column switch {6=>64,16=>96,_=>112},h=112;
                var profiles=new SpriteProfiles(w,h);
                var proxy=Proxy.Build(new[]{new Sprite(Kind.Canopy,0,0,w,h)});
                var stamp=profiles.Shape(0,0,0,w,h)!;
                var ink=new bool[w*h];
                for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                {
                    int i=x+w*y;
                    if(column==0)
                    {
                        int tx=13+x/16,ty=1+y/16,id=112+x/16+y/16*16;
                        if(!maps["Maps/Mountain"].Layers.Any(l=>l.Tiles[tx,ty] is { } t &&
                            t.TileSheet.SheetWidth==16 && t.TileIndex==id))continue;
                    }
                    else if(y>=64 && Math.Abs(x+.5f-w/2)>16)continue;
                    if(atlas.Bytes[4*((y+(column==0?112:0))*atlas.Width+column*16+x)+3]<128)continue;
                    stamp.Set(x,y,160);ink[i]=true;
                }
                profiles.Fit(proxy,false);
                var mesh=proxy[0].Mesh!;
                int errors=0;
                for(int i=0;i<ink.Length;i++)
                    if(mesh.Hit(i%w,i/w,out _,out _)!=ink[i])errors++;
                var tips=new List<string>();
                foreach(var (x,y) in column switch{16=>new[]{(58,89),(37,90),(47,96)},6=>new[]{(44,103)},_=>new[]{(74,91)}})
                    tips.Add($"{x},{y} "+(mesh.Hit(x,y,out var z,out _)?z.ToString("F2"):"clear"));
                if(errors!=0 || !ink.Any(p=>p))
                    throw new InvalidDataException($"{season} tree {column}: {errors} stencil errors");
                yield return new{season,column,errors,tips};
            }
        }
    }
}
