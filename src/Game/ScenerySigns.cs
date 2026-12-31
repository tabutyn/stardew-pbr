using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.TerrainFeatures;
using static System.MathF;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly Dictionary<(Atlas Texture,int U,int V,int X,int Y),Point> orchardFruit=new();
    readonly Dictionary<(int X,int Y),Cutout> orchardTrees=new();
    readonly Dictionary<(int X,int Y,int Layer),int> sceneryPanels=new();
    Point? mailbox;

    // The screenshot batch flattens sprite depth. Match the tree's native
    // fruit slots and item texture to retain the parent of each draw.
    static int PixelKey(float position)=>(int)Round(position*4);

    void ReadOrchard(FruitTree tree,int x,int y,Func<Texture2D,Atlas> pixelsFor)
    {
        if(x*16<-48 || x*16>=w+48 || y*16<0 || y*16>=h+96)return;
        if(tree.growthStage.Value<4)return;
        orchardTrees[(x,y)]=MapGeometry.TreeAt(x,y);
        if(tree.fruit.Count==0)return;

        var root=new Point(x*16+8,(y+1)*16);
        float tile=tree.Tile.X;
        float scatter=tile*200%64;
        for(int slot=0;slot<Math.Min(3,tree.fruit.Count);slot++)
        {
            var data=ItemRegistry.GetDataOrErrorItem(tree.struckByLightningCountdown.Value>0?"(O)382":tree.fruit[slot].QualifiedItemId);
            var texture=data.GetTexture();
            if(texture.IsDisposed)continue;
            var source=data.GetSourceRect();
            var (dx,dy)=slot switch
            {
                0=>(-16+scatter/8,-48-tile%64/12),
                1=>(8f,-64+tile*232%64/12),
                _=>(scatter/12,-40+scatter/12)
            };
            orchardFruit[(pixelsFor(texture),source.X,source.Y,PixelKey(x*16+dx),PixelKey(y*16+dy))]=root;
        }
    }

    int? MailLayer(Draw q,float width,float height)
    {
        if(mailbox is not Point tile || !q.Texture.Cursors)return null;
        int u=(int)Round(q.Uv.X),v=(int)Round(q.Uv.Y);
        if((u,v)==(141,465) && Abs(width-20)<.1f && Abs(height-24)<.1f &&
            Abs(q.Origin.X-tile.X)<.1f && Abs(q.Origin.Y-(tile.Y-36))<=1.1f)return 0;
        if((u,v)==(189,423) && Abs(width-15)<.1f && Abs(height-13)<.1f &&
            Abs(q.Origin.X-(tile.X+2))<.1f && Abs(q.Origin.Y-(tile.Y-30))<=1.1f)return 1;
        return null;
    }

    int ScenerySign(Draw q,Vector2 lo,Vector2 hi)
    {
        if(q.Texture.Art==null || q.Right.Y!=0 || q.Down.X!=0)return -1;
        var source=Vector2.Min(q.Uv,q.Uv+q.Span);
        var mail=MailLayer(q,hi.X-lo.X,hi.Y-lo.Y);
        Point root;
        if(mail.HasValue)
        {
            var tile=mailbox.GetValueOrDefault();
            root=new Point(tile.X+8,tile.Y+16);
        }
        else
        {
            if(!orchardFruit.TryGetValue((q.Texture,(int)Round(source.X),(int)Round(source.Y),PixelKey(lo.X),PixelKey(lo.Y)),out root) ||
               Abs(lo.X-root.X)>32 || root.Y-lo.Y is <35 or >88)return -1;
        }

        int left=(int)Floor(lo.X),top=(int)Floor(lo.Y),right=(int)Ceiling(hi.X),bottom=(int)Ceiling(hi.Y);
        var key=(left,top,mail??2);
        if(sceneryPanels.TryGetValue(key,out int id))return id;
        sceneryPanels.Add(key,id=kinds.Count);
        kinds.Add(Kind.Decor);
        var panel=new Cutout(left+(right-left)/2,bottom,right-left,bottom-top){OrchardFruit=!mail.HasValue};
        world.Sign(id,panel,root.X,root.Y,mail==1);
        // Keep ground support at the mailbox tile for both halves.
        if(mail.HasValue)
        {
            panel.AnchorY=root.Y;
            panel.PanelY=root.Y-8+mail.Value;
        }
        world.ScenerySigns.Add(id);
        return id;
    }
}
