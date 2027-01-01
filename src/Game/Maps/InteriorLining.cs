namespace StardewPBR;

internal sealed partial class InteriorBuilder
{
    readonly List<RoomPiece> lining=new();
    readonly Dictionary<(string Sheet,int Height),uint[]> finishes=new();

    // A unique mural may have no repeated panel to use for its
    // returns. Bind clean plank samples once, before viewport clipping.
    void ReadLinings(xTile.Map map,Func<string,RoomKey,uint[]?> pixels)
    {
        // The same tilesheet can contain several trim families. Sample
        // each actual wall height once, even in a mixed-height room.
        foreach(var part in Pieces)
        {
            if(part.Trim is not { } trim)continue;
            var key=part.Asset.Key;
            var style=(key.Sheet,trim.Height);
            if(finishes.ContainsKey(style) || RoomBorder.Lining(key) is not { } patches ||
                patches.Sum(p=>p.Rows)!=trim.Height)continue;
            var sheet=map.GetLayer(part.Layer).Tiles[part.X,part.Y].TileSheet;
            var strip=new uint[16*trim.Height];
            int row=0;
            foreach(var patch in patches)
            {
                if(pixels(sheet.ImageSource,key with {Tile=patch.Tile}) is not { } ink)break;
                for(int y=0;y<patch.Rows;y++,row++)
                for(int x=0;x<16;x++)
                    strip[strip.Length-(row+1)*16+x]=ink[16*(y+patch.Top)+patch.Left+x%patch.Width];
            }
            if(row*16==strip.Length)finishes.Add(style,strip);
        }
    }

    readonly Dictionary<(int X,int Y),uint[]> motifFloors=new();

    // Preserve the original surface behind an object painted directly
    // onto it. Both layers can contain the same stamp. Either draw order
    // must produce the same material on the shared wall owner.
    void LineMotifs(xTile.Map map,Func<string,RoomKey,uint[]?> pixels)
    {
        foreach(var ((x,y),stack) in pieces)
        for(int k=0;k<stack.Count;k++)
        {
            var part=stack[k];
            if(part.Fixture is not { } fixture || Builder.Room(fixture.Model) is not { } model)continue;
            string sheet=map.GetLayer(part.Layer).Tiles[x,y].TileSheet.ImageSource;
            var key=part.Asset.Key;
            if(part.Layer=="Back" && model.Layers!=null &&
                model.Layers.FirstOrDefault(m=>m.Source==key && m.X==x-fixture.Left/16 && m.Y==y-fixture.Top/16).Underlay is int floorTile &&
                pixels(sheet,key with {Tile=floorTile}) is { } patchInk)
                motifFloors[(x,y)]=patchInk;
            if(model.Motif==null && model.FloorMark==null || pixels(sheet,key) is not { } ink)continue;
            if(model.FloorMark is { } shadow)
            {
                // A transparent drawing may include its own drop shadow.
                // Transfer just those texels onto the existing floor.
                for(int i=0;i<256;i++)
                {
                    if(ink[i]>>24<128 || !shadow(key.Tile/key.Columns*16+i/16,ink[i]))continue;
                    if(!motifFloors.TryGetValue((x,y),out var patch))
                        motifFloors[(x,y)]=patch=new uint[256];
                    patch[i]=ink[i];
                }
                continue;
            }
            var mask=model.Motif!;
            var wood=mask.Floor<0?null:pixels(sheet,key with {Tile=mask.Floor});
            if(!part.Standing && part.Layer!="Back")
            {
                // The opaque floor already exists below this layer.
                // Keep adjoining artwork in the same stamp on that
                // floor, without drawing a second copy of the fitting.
                for(int i=0;i<256;i++)
                {
                    if(ink[i]>>24<128 || mask.Owns(x*16+i%16-fixture.Left,y*16+i/16-fixture.Top))continue;
                    if(!motifFloors.TryGetValue((x,y),out var patch))
                        motifFloors[(x,y)]=patch=new uint[256];
                    patch[i]=ink[i];
                }
                continue;
            }
            var wall=mask.Wall<0?null:pixels(sheet,key with {Tile=mask.Wall});
            for(int i=0;i<256;i++)
            {
                int u=i%16,v=i/16;
                int px=x*16+u-fixture.Left,py=y*16+v-fixture.Top;
                if(!mask.Owns(px,py))continue;
                if(mask.Underpaint!=null)ink[i]=ink[mask.Underpaint(px,py)];
                else if(mask.Sample!=null)
                {
                    bool floor=!part.Standing ||
                        part.Panel.Hit(u,v,out float level,out var normal) && level<=0 && normal.Z>.9f;
                    ink[i]=(floor?wood:wall)?[mask.Sample(px,py,floor)]??ink[i];
                }
                else if(!part.Standing)ink[i]=wood?[i]??ink[i];
                else if(part.Panel.Hit(u,v,out float z,out var n))
                    ink[i]=(z<=0 && n.Z>.9f?wood:wall)?[i]??ink[i];
            }
            if(!part.Standing)motifFloors[(x,y)]=ink;
            else stack[k]=part with {Backing=ink};
        }
    }

    // A cabinet or fireplace sometimes replaces every copy of the
    // baseboard in the map. Continue the wall that carries it. Keep the
    // extra instance out of the native layer index and the object's mask.
    void LinePanels(xTile.Map map,RoomPerimeter plan,Func<string,RoomKey,uint[]?> pixels)
    {
        var coverage=new Dictionary<(RoomSprite Asset,int Rows),bool>();
        bool Covers(RoomSprite sprite,int rows)
        {
            var key=(sprite,rows);
            if(coverage.TryGetValue(key,out bool full))return full;
            for(int j=0;j<rows;j++)
            for(int i=0;i<16;i++)
                if(!sprite.Upright.Hit(i,j,out _,out _))return coverage[key]=false;
            return coverage[key]=true;
        }

        foreach(var ((x,header),(_,trim)) in plan.Caps)
        {
            if(trim.Timber is not {Panel:true})continue;
            int top=16*(header+1),seat=top+trim.PanelHeight;
            for(int y=header+1;y*16<seat;y++)
            {
                if(!pieces.TryGetValue((x,y),out var stack) ||
                    stack.Any(p=>p.Correction=="Floor") && !stack.Any(p=>p.Standing))continue;
                int rows=Math.Min(16,seat-y*16);
                bool Seated(RoomPiece p)=>p.Standing && p.Course?.Bottom==seat;
                if(stack.Any(p=>Seated(p) && Covers(p.Asset,rows)))continue;
                if(!stack.Any(p=>p.Fixture!=null || Seated(p) && !p.Asset.Glazed))continue;
                bool Joint()
                {
                    for(int j=0;j<rows;j++)
                    for(int i=0;i<16;i++)
                        if(!stack.Any(p=>Seated(p) && p.Asset.Upright.Hit(i,j,out _,out _)))return false;
                    return true;
                }
                if(stack.Count(Seated)>1 && Joint())continue;
                bool Extend(RoomKey key)
                {
                    if(key.Flooring || stack.Any(p=>p.Asset.Key==key) ||
                        RoomSprite.Find(key) is not {Glazed:false} asset ||
                        asset.Inset!=16-rows || !Covers(asset,rows))return false;
                    var sheet=map.TileSheets.FirstOrDefault(s=>s.SheetWidth==key.Columns &&
                        IndoorWall.AtlasKey(s.ImageSource)==key.Sheet);
                    if(sheet==null || pixels(sheet.ImageSource,key) is not { } ink ||
                        !ink.Any(p=>(p&0xffffffu)!=0))return false;
                    lining.Add(new(asset,x,y,"",new(x*16,top,x*16+16,seat),Backing:ink));
                    return true;
                }

                // Reuse the next course when the two preceding wall
                // stamps are consecutive drawings on the same sheet.
                bool Continue()
                {
                    if(y<header+3 || !pieces.TryGetValue((x,y-1),out var mid) ||
                        !pieces.TryGetValue((x,y-2),out var first))return false;
                    foreach(var p in mid)
                    {
                        var k=p.Asset.Key;
                        if(!p.Standing || p.Course?.Bottom!=seat ||
                            !(k.Paper || k.Sheet=="towninterior") ||
                            !first.Any(q=>q.Standing && q.Asset.Key==(k with {Tile=k.Tile-k.Columns})))continue;
                        if(Extend(k with {Tile=k.Tile+k.Columns}))return true;
                    }
                    return false;
                }
                if(Continue())continue;

                // Other wallpapers are split across sheets. Search only
                // along this uninterrupted run, stopping at its corners.
                bool Along(int step)
                {
                    for(int col=x+step;plan.Caps.TryGetValue((col,header),out var neighbor) &&
                        neighbor.Trim is {Timber:{Panel:true}} panel && panel.PanelHeight==trim.PanelHeight;col+=step)
                    {
                        if(!pieces.TryGetValue((col,y),out var course))break;
                        foreach(var p in course)
                            if(p.Standing && p.Course?.Bottom==seat &&
                                p.Layer is "Back" or "Buildings" && Extend(p.Asset.Key))return true;
                    }
                    return false;
                }
                if(!Along(-1))Along(1);
            }
        }
    }
}
