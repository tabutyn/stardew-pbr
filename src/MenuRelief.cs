using System.Numerics;

namespace StardewPBR;

internal enum MenuLayer { Backdrop, Scenery, Panel, Icon, Ink }

internal readonly record struct MenuSprite(uint[] Pixels,int Width,int Height,Vector2 At,Vector2 Right,
    Vector2 Down,Vector2 Uv,Vector2 Span,float Opacity,MenuLayer Layer,MenuClip Clip=default);
internal readonly record struct MenuClip(int Left,int Top,int Right,int Bottom);

// The menu is drawn by Stardew. Sample its native sprite layers in paint
// order to derive the separate material and lens fields without a screen
// readback. One cell represents a small group of presentation pixels.
internal sealed class MenuRelief
{
    internal readonly record struct Sample(Vector3 Normal,Material Material,float Depth,bool Ink);
    internal readonly int Width,Height,Step;
    internal readonly Sample[] Cells;
    internal bool HasSurface {get;private set;}
    internal int Version {get;private set;}

    public MenuRelief(int width,int height)
    {
        Step=Math.Max(4,Math.Max((width+399)/400,(height+239)/240));
        Width=(width+Step-1)/Step;
        Height=(height+Step-1)/Step;
        Cells=new Sample[Width*Height];
    }

    internal void Clear()
    {
        Array.Clear(Cells);
        HasSurface=false;
        Version++;
    }

    internal void Stamp(in MenuSprite sprite)
    {
        var (pixels,width,height,at,right,down,uv,span,opacity,layer,clip)=sprite;
        float det=right.X*down.Y-right.Y*down.X;
        if(MathF.Abs(det)<.01f || opacity<.12f)return;
        var a=at/Step;var b=(at+right)/Step;var c=(at+down)/Step;var d=(at+right+down)/Step;
        var min=Vector2.Min(Vector2.Min(a,b),Vector2.Min(c,d));
        var max=Vector2.Max(Vector2.Max(a,b),Vector2.Max(c,d));
        int left=Math.Max(0,(int)MathF.Floor(min.X)),top=Math.Max(0,(int)MathF.Floor(min.Y));
        int endX=Math.Min(Width,(int)MathF.Ceiling(max.X)),endY=Math.Min(Height,(int)MathF.Ceiling(max.Y));
        if(left>=endX || top>=endY)return;
        var u=new Vector2(down.Y,-down.X)/det;
        var v=new Vector2(-right.Y,right.X)/det;
        var uvEnd=uv+span;
        int minX=Math.Clamp((int)MathF.Floor(Math.Min(uv.X,uvEnd.X)+.08f),0,width-1);
        int maxX=Math.Clamp((int)MathF.Ceiling(Math.Max(uv.X,uvEnd.X)-.08f)-1,minX,width-1);
        int minY=Math.Clamp((int)MathF.Floor(Math.Min(uv.Y,uvEnd.Y)+.08f),0,height-1);
        int maxY=Math.Clamp((int)MathF.Ceiling(Math.Max(uv.Y,uvEnd.Y)-.08f)-1,minY,height-1);
        var tangent=Vector2.Normalize(right);
        var bitangent=Vector2.Normalize(down);
        for(int y=top;y<endY;y++)
        for(int x=left;x<endX;x++)
        {
            var center=new Vector2((x+.5f)*Step,(y+.5f)*Step);
            if(clip!=default && (center.X<clip.Left || center.X>=clip.Right || center.Y<clip.Top || center.Y>=clip.Bottom))
                continue;
            var point=center-at;
            float fx=Vector2.Dot(point,u),fy=Vector2.Dot(point,v);
            if(fx<0 || fx>=1 || fy<0 || fy>=1)continue;
            int sx=Math.Clamp((int)(uv.X+fx*span.X),minX,maxX);
            int sy=Math.Clamp((int)(uv.Y+fy*span.Y),minY,maxY);
            int source=sy*width+sx;
            uint paint=pixels[source];
            if((paint>>24)*opacity<88)continue;
            int index=y*Width+x;
            if(layer==MenuLayer.Ink)
            {
                Cells[index]=Cells[index] with {Ink=true};
                continue;
            }
            float relief=Brightness(paint);
            float dx=Brightness(pixels[sy*width+Math.Min(sx+1,maxX)])-
                Brightness(pixels[sy*width+Math.Max(sx-1,minX)]);
            float dy=Brightness(pixels[Math.Min(sy+1,maxY)*width+sx])-
                Brightness(pixels[Math.Max(sy-1,minY)*width+sx]);
            var gradient=tangent*dx*MathF.Sign(span.X)+bitangent*dy*MathF.Sign(span.Y);
            var normal=Vector3.Normalize(new Vector3(-gradient*(layer==MenuLayer.Backdrop?.6f:1.85f),1));
            byte red=(byte)paint,green=(byte)(paint>>8),blue=(byte)(paint>>16);
            var kind=layer switch
            {
                MenuLayer.Icon=>Kind.Machine,
                MenuLayer.Panel=>Kind.Wood,
                MenuLayer.Scenery when blue>red+25=>Kind.Water,
                MenuLayer.Scenery=>Kind.Rock,
                _=>Kind.Ground
            };
            var material=Surface.Estimate(kind,red,green,blue,Math.Min(1,gradient.Length()));
            float depth=layer switch {MenuLayer.Backdrop=>-960,MenuLayer.Scenery=>-620,MenuLayer.Panel=>0,_=>110};
            Cells[index]=new(normal,material,depth+relief*38,false);
            HasSurface=true;
        }
    }

    static float Brightness(uint rgba)
    {
        if(rgba>>24<64)return 0;
        return ((rgba&255)*.213f+(rgba>>8&255)*.715f+(rgba>>16&255)*.072f)/255;
    }

    internal float Focus(float x,float y)
    {
        var sample=Cells[Math.Clamp((int)y/Step,0,Height-1)*Width+Math.Clamp((int)x/Step,0,Width-1)];
        return sample.Normal==Vector3.Zero || sample.Ink?0:sample.Depth;
    }

    internal float DepthAt(int x,int y,float focus)
    {
        var sample=Cells[y*Width+x];
        return sample.Ink || sample.Normal==Vector3.Zero?0:sample.Depth-focus;
    }

    internal static (float Scale,float Shine) Light(Sample sample,Vector2 fromLight,float radius)
    {
        if(sample.Ink || sample.Normal==Vector3.Zero)return (1,0);
        var scaled=fromLight/radius;
        float falloff=Surface.Sat(1-scaled.LengthSquared());
        if(falloff==0)return (.86f,0);
        var direction=Vector3.Normalize(new Vector3(scaled,.64f));
        float incidence=Math.Max(0,Vector3.Dot(sample.Normal,direction));
        float spec=Lighting.MetalSpecular(sample.Normal,direction,Vector3.UnitZ,
            sample.Material.Metal,sample.Material.Rough,incidence);
        return (Math.Min(1,.86f+falloff*incidence*.2f),
            falloff*falloff*(incidence*.042f+Math.Min(.24f,spec*.08f)));
    }
}
