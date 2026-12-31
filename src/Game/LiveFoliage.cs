using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace StardewPBR;

// Keep the ground behind a moving plant in the static capture. Register the
// replacement first so an unknown sheet can still use the existing fallback.
internal sealed partial class LiveObjects
{
    readonly record struct LeafArt(Texture2D Texture,Rectangle Source,bool Flip,bool Bush);
    sealed class Leaf
    {
        internal DrawPose Pose;
        internal LeafArt Key;
        internal Cutout Body=null!;
        internal int Seen;
    }
    readonly Dictionary<(TerrainFeature Owner,int Part),Leaf> foliage=new();
    readonly Dictionary<LeafArt,PropShape?> leafModels=new();
    readonly Dictionary<Texture2D,Color[]> leafPixels=new();
    readonly ObjectSheets foliageSheets=new();
    readonly List<(TerrainFeature Owner,int Part)> hiddenLeaves=new();
    bool foliageDirty;
    int drawNumber;

    void BeginFoliage()=>drawNumber++;

    PropShape? LeafShape(LeafArt key)
    {
        if(leafModels.TryGetValue(key,out var shape))return shape;
        var t=key.Texture;
        var r=key.Source;
        if(t.IsDisposed || t.Format!=SurfaceFormat.Color || !t.Bounds.Contains(r) ||
            (long)t.Width*t.Height>4194304)return null;
        if(!leafPixels.TryGetValue(t,out var pixels))
            leafPixels[t]=pixels=ShadowTextures.Pixels(t);
        var rgba=new uint[r.Width*r.Height];
        for(int y=0;y<r.Height;y++)
        for(int x=0;x<r.Width;x++)rgba[y*r.Width+x]=pixels[(r.Y+y)*t.Width+r.X+x].PackedValue;
        var shrub=key.Bush?ShrubGeometry.Frame(r.X,r.Y,r.Width,r.Height):default;
        var orchard=!key.Bush && r.Height==64?OrchardGeometry.Match(t.Width,t.Height,r.X,r.Y,key.Flip):default;
        return leafModels[key]=PropShape.Fit(key.Bush?Kind.Bush:Kind.FruitTree,r.Width,r.Height,
            rgba,key.Flip,shrub:shrub,orchard:orchard,foot:OrchardGeometry.Height);
    }

    internal bool Foliage(object owner,Texture2D t,Rectangle r,bool flip,DrawPose draw,bool background)
    {
        var plant=(TerrainFeature)owner;
        bool bush=plant is Bush;
        int part=0;
        if(bush)
        {
            if(t!=Bush.texture.Value || r.Width is <16 or >64 || r.Height is <16 or >64)return false;
        }
        else
        {
            if(r.Width!=48 || r.Height is <16 or >80)return false;
            var piece=TreeRelief.Orchard(r.X,r.Y,r.Width,r.Height);
            if(piece==TreeRelief.OrchardPiece.Litter)return false;
            part=piece==TreeRelief.OrchardPiece.Trunk?1:0;
        }
        var id=(plant,part);
        var key=new LeafArt(t,r,flip,bush);
        if(foliage.TryGetValue(id,out var leaf) && leaf.Key==key && leaf.Pose==draw)
        {
            if(InspectMotion)drawLabels[leaf.Body]=Label(owner,r);
            leaf.Seen=drawNumber;
            return background;
        }
        if(LeafShape(key) is not { } model)return false;
        int x=DrawPose.Pixel(draw.Origin.X),y=DrawPose.Pixel(draw.Origin.Y);
        int root=(int)plant.Tile.Y*16+16-area.Y;
        var anchor=((int)plant.Tile.X*16+8-area.X,root);
        var body=model.Place(x,y,support:anchor);
        // A fruit crown ends one tile above its root. The separately drawn
        // trunk remains upright as the crown pivots or disappears.
        if(!bush)body.AnchorY=Math.Max(root,body.Y);
        if(!draw.Translation)body=model.Pose(body,draw);
        leaf??=new();
        leaf.Key=key;
        leaf.Pose=draw;
        if(InspectMotion)drawLabels[body]=Label(owner,r);
        leaf.Body=body;
        leaf.Seen=drawNumber;
        foliage[id]=leaf;
        foliageDirty=true;
        return background;
    }

    Cutout[] IncludeFoliage(Cutout[] source,View view)
    {
        // Do not mistake viewport culling for removal. A whole plant or a
        // single part (e.g. crown after chopping) can vanish between draws.
        // View includes a lighting apron beyond what the game submits.
        var viewport=Game1.viewport;
        int left=(int)Math.Ceiling(viewport.X/4d)-area.X,top=(int)Math.Ceiling(viewport.Y/4d)-area.Y;
        int right=(viewport.X+viewport.Width)/4-area.X,bottom=(viewport.Y+viewport.Height)/4-area.Y;
        hiddenLeaves.Clear();
        foreach(var (id,leaf) in foliage)
        {
            if(leaf.Seen==drawNumber)continue;
            var p=leaf.Body;
            if(p.Left>=left && p.Left+p.Width<=right && p.Y-p.Height>=top && p.Y<=bottom)
                hiddenLeaves.Add(id);
        }
        foreach(var id in hiddenLeaves)foliage.Remove(id);
        if(foliageDirty || hiddenLeaves.Count!=0)
        {
            foliageSheets.Replace(foliage.Values.Select(l=>l.Body));
            foliageDirty=false;
        }
        return foliageSheets.Include(source,view);
    }
}
