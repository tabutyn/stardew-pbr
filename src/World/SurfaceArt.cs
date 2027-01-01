namespace StardewPBR;

internal static class SurfaceArt
{
    internal static bool Ink(string family,int id)=>Turf(family,id) || Boulder(family,id) ||
        family=="outdoorsTileSheet" && id is 780 or 781 or 812;
    // Native flat grass, dark grass and painted soil transitions. Use the
    // same stamps for color and relief, even below a canopy. Nearby tree
    // roots, flowers, fence posts and standing blades have separate owners.
    internal static bool Turf(string family,int id)=>family=="outdoorsTileSheet" && Turf(id);
    internal static bool Turf(int id)=>id is
        150 or 151 or 152 or 156 or 175 or >=177 and <=180 or >=200 and <=205 or
        225 or >=228 and <=230 or >=250 and <=256 or 261 or >=275 and <=279 or
        281 or 286 or >=300 and <=306 or 311 or >=325 and <=329 or 331 or 332 or
        >=350 and <=357 or >=375 and <=382 or >=400 and <=407 or >=420 and <=424 or 449;
    internal static bool Overlay(string layer)=>
        layer!="Back" && (layer.StartsWith("Back",StringComparison.Ordinal) ||
        layer.StartsWith("Buildings",StringComparison.Ordinal) || TerrainSpriteMap.Foreground(layer));
    internal static bool BoulderTile(int x,int y,int tile)=>(uint)x<2 && (uint)y<2 && tile==40+x+16*y;
    internal static bool Boulder(string family,int id)=>family=="outdoorsTileSheet2" && id is 40 or 41 or 56 or 57;
}
internal sealed partial class TerrainSpriteMap
{
    internal IEnumerable<RailStationArt.Arch> Arches()=>RailStationArt.Arches(Width,Height,
        (x,y)=>Tile(x,y,"AlwaysFront",staticOnly:true),(x,y)=>Tile(x,y,"Buildings",staticOnly:true));

    // A built-in fixture can occupy just part of a cliff frame. Only
    // release the pixels the fixture actually owns, including on a backing
    // course covered by a different layer. Use the unmodified atlas for
    // ownership across seasons, as in the static model capture.
    internal Dictionary<int,bool[]> FixtureMasks()
    {
        var result=new Dictionary<int,bool[]>();
        if(Tracks.Runs.Count==0)return result;
        foreach(var arch in Arches())
        for(int y=0;y<7;y++)
        for(int x=0;x<4;x++)
        {
            int u=arch.Left+x,v=arch.Top+y;
            if(HasAssignment(u,v))continue;
            for(int k=Head(u,v);k!=0;k=entries[k-1].Below)
            {
                var n=entries[k-1];
                if(n.Animated || n.Sprite.Layer is not ("Buildings" or "Front" or "AlwaysFront") ||
                    n.Sprite.Family!="outdoorsTileSheet" ||
                    !RailStationArt.Tile(arch.Design,x,y,n.Sprite.Id))continue;
                if((n.Profile??n.Ink) is { } ink)
                    result[v*Width+u]=Array.ConvertAll(ink,RailStationArt.Masonry);
                break;
            }
        }
        return result;
    }

    // Paint over existing ground is independent of the course solver.
    // Keep the original layer order and preserve holes in the paint.
    readonly Dictionary<int,List<SpriteLayer>> finishes=new();
    void IndexFinishes()
    {
        for(int cell=0;cell<heads.Length;cell++)
        for(int k=heads[cell];k!=0;k=entries[k-1].Below)
        {
            ref readonly var n=ref entries[k-1];
            var s=n.Sprite;
            if(s.Layer=="Buildings" && s.Family=="outdoorsTileSheet2" && s.Id==40 &&
                Patch(cell%Width,cell/Width,n.Sheet) is { } rock)rocks.Add((cell%Width,cell/Width,rock));
            if(n.Animated || n.Ink==null || s.Role!=TerrainRole.Ground || !SurfaceArt.Overlay(s.Layer))continue;
            if(!SurfaceArt.Turf(s.Family,s.Id) && !(s.Family=="outdoorsTileSheet" &&
                s.Id is 412 or 415 or 812 && !Assigned(s)))continue;
            if(!finishes.TryGetValue(cell,out var layers))finishes.Add(cell,layers=new());
            layers.Add(new(s,Asset(s),n.Ink,n.Profile));
        }
    }
    // A map object can be authored as four tiles. Require the full
    // atlas rectangle in one layer and sheet. The Back remains walkable
    // terrain at its own height, including any stairs behind this prop.
    readonly List<(int X,int Y,uint[] Ink)> rocks=new();
    internal IReadOnlyList<(int X,int Y,uint[] Ink)> Boulders=>rocks;
    internal bool BoulderAt(int x,int y)=>rocks.Any(r=>(uint)(x-r.X)<2 && (uint)(y-r.Y)<2);
    internal Frame PlaceObjects(Frame f)
    {
        if(rocks.Count==0)return f;
        var sprites=f.Sprites.ToList();
        var profiles=f.Profiles??new SpriteProfiles(f.Width,f.Height);
        foreach(var (x,y,ink) in rocks)
        {
            int left=x*16-f.Area.X,top=y*16-f.Area.Y;
            if(left>=f.Width || top>=f.Height || left+32<=0 || top+32<=0)continue;
            int id=sprites.Count;
            var stamp=profiles.Shape(id,left,top,32,32)!;
            sprites.Add(new(Kind.Rock,left,top,32,32,top+32));
            for(int p=0;p<ink.Length;p++)
            {
                uint c=ink[p];
                if(c>>24<128)continue;
                int u=left+p%32,v=top+p/32;
                stamp.Set(u,v,(byte)Math.Max(1u,((c&255)+2*((c>>8)&255)+((c>>16)&255))/4));
                if((uint)u>=f.Width || (uint)v>=f.Height)continue;
                int i=v*f.Width+u;
                if(f.Sprites[f.Owner[i]].Kind is Kind.Ground or Kind.Paving or Kind.Ridge)
                    f.Owner[i]=id;
            }
        }
        return f with {Sprites=sprites.ToArray(),Profiles=profiles};
    }
    uint[]? Patch(int x,int y,int sheet)
    {
        var pixels=new uint[32*32];
        for(int v=0;v<2;v++)
        for(int u=0;u<2;u++)
        {
            int k=Head(x+u,y+v);
            while(k!=0 && entries[k-1].Sprite.Layer!="Buildings")k=entries[k-1].Below;
            if(k==0)return null;
            var n=entries[k-1];
            if(n.Sheet!=sheet || n.Animated || n.Ink==null || n.Sprite.Family!="outdoorsTileSheet2" ||
                !SurfaceArt.BoulderTile(u,v,n.Sprite.Id) || Assigned(n.Sprite))return null;
            for(int j=0;j<16;j++)Array.Copy(n.Ink,j*16,pixels,(v*16+j)*32+u*16,16);
        }
        return pixels;
    }

    internal bool HasFinish(int x,int y,int id)=>finishes.TryGetValue(y*Width+x,out var list) &&
        list.Any(l=>l.Source.Id==id);
    internal IEnumerable<(int X,int Y,List<SpriteLayer> Layers)> Finishes()
    {
        foreach(var (index,list) in finishes)yield return (index%Width,index/Width,list);
    }
    // Native layer order is part of the map, including custom layers.
    // A structural stamp occludes turf only where its stencil won.
    internal SpriteLayer? Finish(int x,int y,int pixel,TerrainSprite? support=null)
    {
        if(finishes.TryGetValue(y*Width+x,out var layers))
            foreach(var layer in layers)
            {
                if(!layer.Solid(pixel))continue;
                if(support is not { } owner || owner.Layer=="Back")return layer;
                for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
                {
                    var source=entries[k-1].Sprite;
                    if(source==layer.Source)return layer;
                    if(source==owner)return null;
                }
            }
        return null;
    }
}
