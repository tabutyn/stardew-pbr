using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace StardewPBR;

internal sealed partial class Capture
{
    static bool ShippingLidAtlas(string name)=>name.Equals("LooseSprites/Cursors",StringComparison.OrdinalIgnoreCase) ||
        name.Equals(@"LooseSprites\Cursors",StringComparison.OrdinalIgnoreCase);

    internal sealed partial class ActorPass
    {
        readonly Dictionary<(Texture2D Atlas,int Phase),(Color Tint,PropShape Shape)> shippingLids=new();

        bool ReadShippingLid(in Quad draw)
        {
            if(!ShippingLidAtlas(draw.Texture.Name??""))return false;
            int phase=ShippingLid.Phase(draw.Uv.X,draw.Uv.Y,draw.Span.X,draw.Span.Y);
            if(phase<0)return false;
            var key=(draw.Texture,phase);
            int left=(int)MathF.Round(draw.Origin.X)-1;
            int top=(int)MathF.Round(draw.Origin.Y);
            if(!shippingLids.TryGetValue(key,out var cached) || cached.Tint!=draw.Tint)
            {
                AddPixels(draw);
                if(points.Count==0)return true;
                var art=new Cutout(ShippingLid.Width/2,ShippingLid.Height,ShippingLid.Width,ShippingLid.Height);
                var mask=new byte[ShippingLid.Width*ShippingLid.Height];
                foreach(var point in points)
                {
                    int x=point.X-left,y=point.Y-top;
                    if((uint)x>=ShippingLid.Width || (uint)y>=ShippingLid.Height)continue;
                    art.Paint(x,y,point.Color);
                    mask[y*ShippingLid.Width+x]=1;
                }
                points.Clear();
                var atlas=cache.GetValue(draw.Texture,Alpha);
                var closed=new uint[ShippingLid.FrameWidth*ShippingLid.FrameHeight];
                var tint=draw.Tint;
                for(int y=0;y<ShippingLid.FrameHeight;y++)
                for(int x=0;x<ShippingLid.FrameWidth;x++)
                {
                    var c=atlas[(ShippingLid.AtlasY+y)*draw.Texture.Width+ShippingLid.AtlasX+x];
                    closed[y*ShippingLid.FrameWidth+x]=new Color(c.R*tint.R/255,c.G*tint.G/255,c.B*tint.B/255).PackedValue;
                }
                var mesh=SpriteSkin.Shape(ShippingLid.Mesh(phase),mask,false,preserveSolid:true,measuredContacts:true);
                var material=new ShippingLid.Material(phase,closed);
                cached=(tint,PropShape.FromArt(art,Design.ShippingBin,mesh,material));
                shippingLids[key]=cached;
            }
            sheets.Add(cached.Shape.Place(left,top));
            return true;
        }
    }
}
