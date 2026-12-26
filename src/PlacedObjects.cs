using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly WorldGeometry world=new();
    readonly Dictionary<(int,int),int> objects=new();
    readonly Dictionary<(int,int),int> outputs=new();
    readonly Dictionary<(int,int),int> icons=new();

    // Neither toggling a gate nor collecting a product removes its machine
    // from the location's object dictionary. Refresh only on a state change.
    internal static int State(GameLocation location)
    {
        var state=new HashCode();
        foreach(var (tile,item) in location.objects.Pairs)
        {
            if(item is Fence f)
            {
                state.Add(tile);state.Add(f.isGate.Value);
                state.Add(f.gatePosition.Value==Fence.gateOpenedPosition);
                state.Add(f.health.Value>0);
            }
            else if(item.readyForHarvest.Value)
            {
                state.Add(tile);state.Add(item.heldObject.Value?.QualifiedItemId);
            }
        }
        return state.ToHashCode();
    }

    // Read the actual placed entities before considering their draw calls.
    // Keep local atlas pixels so a rock revealed from the side never reads
    // the overlapping tree's paint from the composited map.
    void ReadObjects()
    {
        foreach(var (tile,obj) in farm.objects.Pairs)
        {
            int x=(int)tile.X-region.X/16,y=(int)tile.Y-region.Y/16;
            int left=x*16,top=y*16;
            if(left<0 || top<0 || left>=w || top>=h)continue;
            int Add(Kind k)
            {
                int id=kinds.Count;
                kinds.Add(k);
                objects[(x,y)]=id;
                return id;
            }
            if(obj is Fence fence)
            {
                int id=Add(Kind.Fence);
                bool gate=fence.isGate.Value;
                Links links=Links.None;
                void Connect(int dx,int dy,Links bit)
                {
                    if(farm.objects.TryGetValue(tile+new Vector2(dx,dy),out var next) &&
                       next is Fence peer && peer.health.Value>0 && fence.health.Value>0 &&
                       (gate || peer.isGate.Value || peer.ItemId==fence.ItemId || peer.countsForDrawing(fence.ItemId)))links|=bit;
                }
                Connect(-1,0,Links.West);Connect(1,0,Links.East);
                Connect(0,-1,Links.North);Connect(0,1,Links.South);
                uint ink=fence.ItemId switch {
                    "323"=>0xff878792u,"324"=>0xff937d71u,"298"=>0xff426098u,_=>0xff3a527fu
                };
                world.Fence(new(id,left+8,top+9,links,gate,fence.gatePosition.Value==Fence.gateOpenedPosition,ink));
                silhouettes[id]=new Rectangle(left,top-5,16,16);
                continue;
            }
            bool stone=obj.IsBreakableStone() || obj.Name=="Stone";
            if(!stone && !obj.bigCraftable.Value)continue;
            var data=ItemRegistry.GetData(obj.QualifiedItemId);
            if(data==null)continue;
            var tex=data.GetTexture();
            var rect=data.GetSourceRect();
            if(rect.Width!=16 || rect.Height is not (16 or 32) || tex.IsDisposed ||
                !tex.Bounds.Contains(rect))continue;
            var art=Pixels(tex).art;
            if(art==null)continue;
            var kind=stone?Kind.Rock:Classify("tilesheets/craftables",rect.X,rect.Y,rect.Height,x,y,obj)??Kind.Box;
            int owner=Add(kind);
            var layer=new Cutout(left+8,top+16,16,rect.Height);
            int l=16,r=0,u=rect.Height,b=0;
            for(int v=0;v<rect.Height;v++)
            for(int j=0;j<16;j++)
            {
                var color=art[(v+rect.Y)*tex.Width+rect.X+j];
                if(color.A<128)continue;
                layer.Paint(left+j,top+16-rect.Height+v,color.PackedValue);
                l=Math.Min(l,j);r=Math.Max(r,j+1);u=Math.Min(u,v);b=Math.Max(b,v+1);
            }
            if(r>l)
            {
                world.Paint[owner]=layer;
                silhouettes[owner]=new Rectangle(left+l,top+16-rect.Height+u,r-l,b-u);
                if(!stone)
                {
                    var model=Designs.Craft(rect.Y/32*(tex.Width/16)+rect.X/16,obj.Name,obj is StardewValley.Objects.Chest);
                    if(model!=Design.None)designs[owner]=model;
                }
            }
            if(obj.readyForHarvest.Value && obj.heldObject.Value!=null)outputs[(x,y)]=owner;
        }
    }

    // Resolve the output relative to its actual parent, including the
    // game's small bobbing offset. Two consecutive colored-object layers
    // share one panel. Do not treat the product as another placed object.
    readonly Dictionary<(int,int),Point> bubbles=new();
    void LocateBubble(Quad q)
    {
        if(q.Texture!=Game1.mouseCursors || MathF.Round(q.Uv.X)!=141 || MathF.Round(q.Uv.Y)!=465 ||
            MathF.Abs(q.Right.X-20)>.1f || MathF.Abs(q.Down.Y-24)>.1f)return;
        int cx=(int)MathF.Round(q.Origin.X+10),y=(int)MathF.Round(q.Origin.Y);
        var key=(cx/16,(int)MathF.Round((y+29)/16f));
        if(outputs.ContainsKey(key))bubbles[key]=new(cx,y);
    }

    int Sign(Quad q,Vector2 lo,Vector2 hi)
    {
        if(bubbles.Count==0 || hi.X-lo.X>21 || hi.Y-lo.Y>25)return -1;
        int cx=(int)MathF.Round((lo.X+hi.X)/2),top=(int)MathF.Round(lo.Y);
        var key=(cx/16,(int)MathF.Round((top+28)/16f));
        if(!bubbles.TryGetValue(key,out var bubble) || Math.Abs(cx-bubble.X)>1)return -1;
        bool back=q.Texture==Game1.mouseCursors && MathF.Round(q.Uv.X)==141 && MathF.Round(q.Uv.Y)==465;
        if(!back && (Math.Abs(top-bubble.Y-2)>1 || MathF.Abs(hi.X-lo.X-16)>.1f || MathF.Abs(hi.Y-lo.Y-16)>.1f))return -1;
        var stamp=(outputs[key],back?0:1);
        if(!icons.TryGetValue(stamp,out int id))
        {
            icons[stamp]=id=kinds.Count;
            kinds.Add(Kind.Decor);
            var panel=new Cutout(bubble.X,bubble.Y+24,20,24);
            world.Sign(id,panel,bubble.X,key.Item2*16+12,!back);
        }
        return id;
    }

    (string name,Color[]? art) Pixels(Texture2D tex)
    {
        if(!masks.TryGetValue(tex,out var data))
        {
            Color[]? art=null;
            if(tex.Format==SurfaceFormat.Color && (long)tex.Width*tex.Height<=16777216)
            {
                art=new Color[tex.Width*tex.Height];tex.GetData(art);
            }
            masks.Add(tex,data=((tex.Name??"").Replace((char)92,'/').ToLowerInvariant(),art));
        }
        return data;
    }
}
