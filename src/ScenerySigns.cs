using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.TerrainFeatures;
using static System.MathF;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly Dictionary<(Atlas Texture,int U,int V,int Depth),Point> orchardFruit=new();
    readonly Dictionary<(int X,int Y,int Layer),int> sceneryPanels=new();
    Point? mailbox;

    // FruitTree.draw derives the fruit depth from the parent's bounding box.
    // Match that layer as well as the item texture so a dropped item using
    // the same sprite never gets attached to a tree.
    static int DepthKey(float layer)=>(int)Round(layer*1_000_000);

    void ReadOrchard(FruitTree tree,int x,int y,Func<Texture2D,Atlas> pixelsFor)
    {
        if(tree.fruit.Count==0 || tree.growthStage.Value<4 ||
            x*16<-48 || x*16>=w+48 || y*16<0 || y*16>=h+96)return;

        float layer=tree.getBoundingBox().Bottom/10000f+.002f-tree.Tile.X/1_000_000f;
        var root=new Point(x*16+8,(y+1)*16);
        foreach(var item in tree.fruit)
        {
            var data=ItemRegistry.GetDataOrErrorItem(tree.struckByLightningCountdown.Value>0?"(O)382":item.QualifiedItemId);
            var texture=data.GetTexture();
            if(texture.IsDisposed)continue;
            var source=data.GetSourceRect();
            orchardFruit[(pixelsFor(texture),source.X,source.Y,DepthKey(layer))]=root;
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
            if(!orchardFruit.TryGetValue((q.Texture,(int)Round(source.X),(int)Round(source.Y),DepthKey(q.Layer)),out root) ||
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
