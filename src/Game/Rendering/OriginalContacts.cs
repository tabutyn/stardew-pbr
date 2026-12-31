using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

// In the regular Original view the game draws the unmodified sprites itself.
// A rotated Original view uses the clean terrain mesh. Replay the current
// native contact ink on its floor, without turning it into a caster or pick.
internal sealed class OriginalContacts
{
    readonly record struct Print(Texture2D Texture,Rectangle Source,int X,int Y,bool Flip,Color Tint);
    readonly List<Print> draws=new(),previous=new();
    readonly Dictionary<Texture2D,Color[]> masks=new();
    SoilPaint? published;

    internal void Begin()=>draws.Clear();

    internal void Observe(Texture2D tex,VertexPositionColorTexture[] vertices,int first,int end,MapWindow area)
    {
        bool cursor=tex==Game1.mouseCursors;
        var sheet=cursor?ShadowSheet.None:ShadowTextures.Identify(tex);
        if(!cursor && sheet==ShadowSheet.None)return;
        var v=Game1.viewport;
        var size=new Vector2(tex.Width,tex.Height);
        for(int i=first;i+3<end;i+=4)
        {
            var a=vertices[i];var b=vertices[i+1];var d=vertices[i+2];
            var start=a.TextureCoordinate*size;
            var finish=new Vector2(b.TextureCoordinate.X,d.TextureCoordinate.Y)*size;
            int x=(int)MathF.Round(Math.Min(start.X,finish.X)),y=(int)MathF.Round(start.Y);
            int w=(int)MathF.Round(Math.Abs(finish.X-start.X)),h=(int)MathF.Round(finish.Y-start.Y);
            if(cursor && !(x is 656 or 672 or 688 && y==394 && w==16 && h==16))continue;
            if(sheet==ShadowSheet.Greenhouse && !(x==112 && y is 0 or 144 && w==128 && h==144))continue;
            // A native contact has one world sample per source pixel.
            if(w<=0 || h<=0 || x<0 || x+w>tex.Width || y<0 || y+h>tex.Height ||
                Math.Abs(b.Position.X-a.Position.X-w*4)>.01f || Math.Abs(d.Position.Y-a.Position.Y-h*4)>.01f ||
                Math.Abs(b.Position.Y-a.Position.Y)>.01f || Math.Abs(d.Position.X-a.Position.X)>.01f)continue;
            int left=(int)MathF.Ceiling((v.X+a.Position.X)/4-.5f)-area.X;
            int top=(int)MathF.Ceiling((v.Y+a.Position.Y)/4-.5f)-area.Y;
            if(left>=area.Width || top>=area.Height || left+w<=0 || top+h<=0)continue;
            draws.Add(new(tex,new(x,y,w,h),left,top,start.X>finish.X,a.Color));
        }
    }

    Color[] Mask(Texture2D texture)
    {
        if(masks.TryGetValue(texture,out var ink))return ink;
        bool cursor=texture==Game1.mouseCursors;
        var rect=cursor?new Rectangle(656,394,48,16):texture.Bounds;
        try
        {
            ink=new Color[rect.Width*rect.Height];
            texture.GetData(0,rect,ink,0,ink.Length);
            var sheet=ShadowTextures.Identify(texture);
            if(!cursor && sheet!=ShadowSheet.Greenhouse)
                for(int i=0;i<ink.Length;i++)
                    if(!NativeShadowInk.Remove(sheet,i%rect.Width,i/rect.Width,ink[i].PackedValue))
                        ink[i]=default;
        }
        catch(Exception error)
        {
            ShadowTextures.Warn?.Invoke($"Could not read Original contacts for {texture.Name}. {error.Message}");
            ink=Array.Empty<Color>();
        }
        return masks[texture]=ink;
    }

    internal SoilPaint? Snapshot(MapWindow area)
    {
        if(draws.SequenceEqual(previous))return published;
        previous.Clear();
        previous.AddRange(draws);
        if(draws.Count==0)return published=null;
        var layer=new SoilPaint(area.Width,area.Height);
        foreach(var draw in draws)
        {
            var ink=Mask(draw.Texture);
            if(ink.Length==0)continue;
            bool cursor=draw.Texture==Game1.mouseCursors;
            var r=draw.Source;
            int stride=cursor?48:draw.Texture.Width;
            if(cursor)r.Offset(-656,-394);
            for(int y=0;y<r.Height;y++)
            for(int x=0;x<r.Width;x++)
            {
                var c=ink[(r.Top+y)*stride+r.Left+x];
                if(c.A==0)continue;
                var tint=draw.Tint;
                var tinted=new Color(c.R*tint.R/255,c.G*tint.G/255,c.B*tint.B/255,c.A*tint.A/255);
                layer.Stamp(draw.X+(draw.Flip?r.Width-1-x:x),draw.Y+y,tinted.PackedValue);
            }
        }
        return published=layer;
    }
}
