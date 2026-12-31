using StardewPBR;
using xTile.Tiles;

// Feed complete installed layer stacks to the same assembler used in play.
// The JSON contains measurements, never pixels from the game.
static class Replay
{
    internal static IEnumerable<object> Check(SortedDictionary<string,xTile.Map> maps,
        SortedDictionary<string,Sheet> sheets,IEnumerable<string> selected,bool final=false,bool returns=false)
    {
        var sites=selected.GroupBy(s=>final?s:s.Split(' ')[0]);
        foreach(var group in sites)
        {
            string name=group.Key;
            var map=maps[name];
            if(map.GetLayer("Buildings") is not { } walls || map.GetLayer("Back")==null)continue;
            int w=walls.LayerWidth,h=walls.LayerHeight;
            SpriteKey? Wall(int x,int y)=>walls.Tiles[x,y] is { } t?
                new(ShoreCatalog.Family(t.TileSheet.ImageSource),t.TileIndex):null;
            var layout=name switch {
                "Maps/Farm"=>TerrainLayout.Farm,"Maps/Town"=>TerrainLayout.Town,
                "Maps/Backwoods"=>TerrainLayout.Backwoods,"Maps/Forest"=>TerrainLayout.Forest,
                _=>TerrainSpriteMap.HasCourses(w,h,Wall)?TerrainLayout.Outdoor:TerrainLayout.Legacy
            };
            // A map without a stock cliff stack may still have measured
            // returns, paving or turf. Exercise the non-layered path too.
            if(layout==TerrainLayout.Legacy && (!final || !map.TileSheets.Any(sheet=>
                ShoreCatalog.Family(sheet.ImageSource) is "outdoorsTileSheet" or "outdoorsTileSheet2" ||
                sheet.ImageSource.Contains("island_tilesheet",StringComparison.OrdinalIgnoreCase))))continue;
            var cells=final?Array.Empty<(int,int)>():group.Select(s=>s.Split(' ')[^1].Split(',')).Select(p=>(int.Parse(p[0]),int.Parse(p[1]))).Distinct().ToArray();
            foreach(string season in new[]{"spring","summer","fall","winter"})
            {
                var b=new TerrainSpriteMap.Builder(w,h,layout);
                var ids=new Dictionary<TileSheet,int>();
                foreach(var l in map.Layers)
                {
                    if(!l.Id.StartsWith("Back") && !l.Id.StartsWith("Buildings") && !TerrainSpriteMap.Foreground(l.Id))continue;
                    for(int y=0;y<l.LayerHeight;y++)
                    for(int x=0;x<l.LayerWidth;x++)
                    {
                        if(l.Tiles[x,y] is not { } t)continue;
                        var sheet=t.TileSheet;
                        if(!ids.ContainsKey(sheet))ids.Add(sheet,ids.Count);
                        string family=ShoreCatalog.Family(sheet.ImageSource);
                        if(family=="outdoorsTileSheet" && sheet.SheetWidth!=25 ||
                            family=="outdoorsTileSheet2" && sheet.SheetWidth!=16)family=sheet.ImageSource;
                        int id=t is AnimatedTile a?a.TileFrames[0].TileIndex:t.TileIndex;
                        if(id<0)continue;
                        var role=TerrainSprite.Classify(name[5..],family,sheet.SheetWidth,l.Id,x,y,id);
                        if(SpriteTile.Get(new(family,id)) is {Barrier:true} barrier)role=barrier.Role;
                        if(!sheets.TryGetValue(sheet.ImageSource.Replace("/spring_","/"+season+"_"),out var art))
                            sheets.TryGetValue(sheet.ImageSource,out art);
                        int u=id%sheet.SheetWidth*16,v=id/sheet.SheetWidth*16;
                        uint Pixel(int i,int j)=>BitConverter.ToUInt32(art!.Bytes,4*((v+j)*art.Width+u+i));
                        if(!sheets.TryGetValue(sheet.ImageSource,out var spring))spring=art;
                        uint Profile(int i,int j)=>BitConverter.ToUInt32(spring!.Bytes,4*((v+j)*spring.Width+u+i));
                        b.Add(x,y,new(family,l.Id,id,role),ids[sheet],t is AnimatedTile,
                            art!=null && u+16<=art.Width && v+16<=art.Height?Pixel:null,
                            l.Id!="Back" && spring!=null && u+16<=spring.Width && v+16<=spring.Height?Profile:null);
                    }
                }
                var built=b.Finish();
                if(final)
                {
                    yield return FinalSurface.Measure(name,season,map,built,sheets,returns);
                    continue;
                }
                var g=built.Landscape??throw new InvalidDataException(name+" missing landscape");
                int samples=0,structures=0;
                int piers=0;
                for(int y=0;y+3<h;y++)
                for(int x=0;x<w;x++)
                {
                    var face=g.At(x,y);
                    if(face.Asset?.Key.Id is not (295 or 446 or 468) ||
                        built.Tile(x,y,"Front","Waterfalls") is not (180 or 185) ||
                        g.At(x,y+3).Asset?.Key is not {Family:"outdoorsTileSheet2",Id:497 or 498})continue;
                    if(!face.Joined)throw new InvalidDataException($"{name} {season} missing pier {x},{y}");
                    piers++;
                    for(int u=0;u<16;u++)
                    for(int j=0;j<3;j++)
                    {
                        var above=g.At(x,y+j);
                        var below=g.At(x,y+j+1);
                        var a=above.Cell(u,15);
                        var btm=below.Cell(u,0);
                        if(a.D+above.Mount!=btm.A+below.Mount || a.C+above.Mount!=btm.B+below.Mount)
                            throw new InvalidDataException($"{name} {season} cascade {x},{y} row {j} column {u}");
                    }
                }
                if(layout==TerrainLayout.Forest && piers<5)
                    throw new InvalidDataException($"{name} {season} missing paired waterfall supports");
                var details=new List<string>();
                foreach(var (x,y) in cells)
                {
                    var p=g.At(x,y);
                    if(p.Asset==null)
                    {
                        if(season=="spring" && g.Approach(x,y) is {Length:256} a)
                            details.Add($"{x},{y} shelf {p.Z} {a[144].A}");
                        continue;
                    }
                    structures++;
                    float lo=float.MaxValue,hi=float.MinValue;
                    for(int j=0;j<256;j++)
                    {
                        var part=g.Layers(x,y)?.At(j);
                        var c=part?.Mesh.Cell(j%16,j/16)??p.Cell(j%16,j/16);
                        float z=part is { } q?q.Z+(q.Layer.Tile.Barrier?p.Infill:0):p.Mount;
                        if(!float.IsFinite(z+c.A+c.B+c.C+c.D))throw new InvalidDataException($"{name} {x},{y} invalid cell");
                        samples++;
                        lo=Math.Min(lo,z+c.A);hi=Math.Max(hi,z+c.A);
                    }
                    if(season=="spring")details.Add($"{x},{y} {p.Asset.Key.Id} {p.Mount:F1} [{lo:F1},{hi:F1}] "+string.Join(" ",new[]{(-1,0),(1,0),(0,-1),(0,1)}.Select(d=>g.At(x+d.Item1,y+d.Item2)).Select(a=>$"{a.Asset?.Key.Id}@{a.Mount:F1}")));
                }
                yield return new{name,season,tiles=cells.Length,structures,samples,piers,details};
            }
        }
    }
}
