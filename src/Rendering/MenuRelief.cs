using System.Numerics;

namespace StardewPBR;

internal enum MenuLayer { Backdrop, Cloud, Scenery, Panel, Icon, Ink, Publisher, Bird, Title }
internal enum TitleStage { None, Logo, Fade, Birds, Menu }

internal readonly record struct TitleShot(TitleStage Stage,float Visibility,float? Focus)
{
    // The world has already passed through the lens before menus draw.
    // Only the animated title sequence needs its own camera. Reprojecting
    // a composed panel smears thin glyphs even with neutral text depths.
    internal bool UseLens=>Stage is TitleStage.Logo or TitleStage.Birds;

    internal static TitleShot Frame(bool logo,int white,int duration,bool bird,bool menu)
    {
        if(logo)return new(TitleStage.Logo,1,0);
        if(white>=duration && duration>0)return new(TitleStage.Fade,0,0);
        if(menu)return new(TitleStage.Menu,1,0);
        float alpha=duration>0?Math.Clamp(1-white/(float)duration,0,1):1;
        return bird || white>0?new(TitleStage.Birds,alpha,-300):default;
    }
    internal bool Allows(MenuLayer layer)=>Stage switch
    {
        TitleStage.Logo=>layer==MenuLayer.Publisher,
        TitleStage.Fade=>false,
        _=>true
    };
}
internal enum MenuArt { None, TitleButtons, Gold }

internal readonly record struct MenuSprite(uint[] Pixels,int Width,int Height,Vector2 At,Vector2 Right,
    Vector2 Down,Vector2 Uv,Vector2 Span,float Opacity,MenuLayer Layer,MenuClip Clip=default,MenuArt Art=MenuArt.None);
internal readonly record struct MenuClip(int Left,int Top,int Right,int Bottom);

// The menu is drawn by Stardew. Sample its native sprite layers in paint
// order to derive the separate material and lens fields without a screen
// readback. One cell represents a small group of presentation pixels.
internal sealed class MenuRelief
{
    internal readonly record struct Sample(Vector3 Normal,Material Material,float Depth,bool Ink,bool Coin=false,bool Portrait=false);
    internal readonly int Width,Height,Step;
    internal readonly Sample[] Cells;
    internal bool HasSurface {get;private set;}
    internal int Version {get;private set;}

    // The title cloud atlas also holds the foreground trees and publisher art.
    internal static bool TitleCloudFrame(float y,float span)=>Math.Max(y,y+span)<=540.01f;

    // The three silver nail shades only occur on the 23 nail heads in
    // the native title lettering. Source coordinates survive menu scaling.
    static bool Nail(int x,int y,uint paint)=>x is >=26 and <375 && y is >=26 and <170 &&
        (paint&0xffffff) is 0xb8c6e0 or 0x717c91 or 0xedf3ff;

    internal static bool CurrencyFrame(int x,int y,int width,int height)=>
        x==193 && y==373 && width==9 && height is 9 or 10;

    public MenuRelief(int width,int height,bool nativePixels=false)
    {
        Step=nativePixels?1:Math.Max(4,Math.Max((width+399)/400,(height+239)/240));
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

    // Only the small currency patches need exact screen coverage. At
    // 1080p a single ordinary menu cell can be wider than a coin texel.
    internal sealed class Detail
    {
        internal readonly int X,Y;
        internal readonly MenuRelief Image;
        internal Detail(int left,int top,int width,int height)
        {
            X=left;Y=top;Image=new(width,height,nativePixels:true);
        }
        internal void Over(in MenuSprite sprite)
        {
            var clip=sprite.Clip;
            if(clip!=default)
            {
                if(clip.Right<=X || clip.Bottom<=Y || clip.Left>=X+Image.Width || clip.Top>=Y+Image.Height)return;
                clip=new(clip.Left-X,clip.Top-Y,clip.Right-X,clip.Bottom-Y);
            }
            Image.Stamp(sprite with {At=sprite.At-new Vector2(X,Y),Clip=clip});
        }
    }
    internal static Detail? CurrencyPatch(in MenuSprite sprite,int width,int height)
    {
        var (a,b,c)=(sprite.At,sprite.Right,sprite.Down);
        var lo=a+Vector2.Min(b,Vector2.Zero)+Vector2.Min(c,Vector2.Zero);
        var hi=a+Vector2.Max(b,Vector2.Zero)+Vector2.Max(c,Vector2.Zero);
        int x=Math.Max(0,(int)MathF.Floor(lo.X)),y=Math.Max(0,(int)MathF.Floor(lo.Y));
        int w=Math.Min(width,(int)MathF.Ceiling(hi.X))-x,h=Math.Min(height,(int)MathF.Ceiling(hi.Y))-y;
        return w is >0 and <=128 && h is >0 and <=128?new(x,y,w,h):null;
    }

    internal void Stamp(in MenuSprite sprite,PortraitMesh? portrait=null)
    {
        var (pixels,width,height,at,right,down,uv,span,opacity,layer,clip,art)=sprite;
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
            if(portrait!=null)
            {
                // Match MonoGame's half-open source sampling at flipped
                // boundaries. Geometry comes from this expression only.
                float u0=uv.X+fx*span.X,v0=uv.Y+fy*span.Y;
                var (n,z)=portrait.Sample(Math.Clamp(u0,sx,sx+.99999f),Math.Clamp(v0,sy,sy+.99999f));
                var xy=tangent*(n.X*MathF.Sign(span.X))+bitangent*(n.Y*MathF.Sign(span.Y));
                var finish=new Material(0,.58f+.28f*(1-Brightness(paint)));
                Cells[index]=new(new(xy,n.Z),finish,z*right.Length()/portrait.Width,false,Portrait:true);
                HasSurface=true;
                continue;
            }
            float relief=Brightness(paint);
            float dx=Brightness(pixels[sy*width+Math.Min(sx+1,maxX)])-
                Brightness(pixels[sy*width+Math.Max(sx-1,minX)]);
            float dy=Brightness(pixels[Math.Min(sy+1,maxY)*width+sx])-
                Brightness(pixels[Math.Max(sy-1,minY)*width+sx]);
            var gradient=tangent*dx*MathF.Sign(span.X)+bitangent*dy*MathF.Sign(span.Y);
            float reliefStrength=layer is MenuLayer.Backdrop or MenuLayer.Cloud ? .6f : 1.85f;
            var normal=Vector3.Normalize(new Vector3(-gradient*reliefStrength,1));
            byte red=(byte)paint,green=(byte)(paint>>8),blue=(byte)(paint>>16);
            var kind=layer switch
            {
                MenuLayer.Icon=>Kind.Machine,
                MenuLayer.Panel=>Kind.Wood,
                MenuLayer.Scenery when blue>red+25=>Kind.Water,
                MenuLayer.Scenery=>Kind.Rock,
                _=>Kind.Ground
            };
            bool polished=art==MenuArt.Gold;
            bool nail=art==MenuArt.TitleButtons && Nail(sx,sy,paint);
            bool chicken=art==MenuArt.TitleButtons && sx is >=248 and <=266 &&
                sy is >=222 and <=237 or >=280 and <=295;
            var material=polished?new Material(1,.13f):nail?new Material(.94f,.28f):
                chicken?new Material(0,1):Surface.Estimate(kind,red,green,blue,Math.Min(1,gradient.Length()));
            if(nail || polished)
                normal=Vector3.Normalize(new Vector3(-gradient*(nail?.45f:.68f),1));
            float depth=layer switch {MenuLayer.Backdrop=>-960,MenuLayer.Cloud=>-800,MenuLayer.Scenery=>-620,
                MenuLayer.Panel=>0,_=>110};
            if(layer is MenuLayer.Publisher or MenuLayer.Title)depth=0;
            else if(layer==MenuLayer.Bird)depth=-300;
            else if(layer!=MenuLayer.Cloud)depth+=relief*38;
            Cells[index]=new(normal,material,depth,false,polished);
            HasSurface=true;
        }
    }

    internal static float Brightness(uint rgba)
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
        if(sample.Portrait)
        {
            // Soft key above the dialogue and a closer pointer light.
            float key=Math.Max(0,Vector3.Dot(sample.Normal,new(-.48f,-.60f,.64f)));
            var l=Vector3.Normalize(new Vector3(scaled,Math.Max(.18f,.34f-sample.Depth/radius)));
            float diffuse=Math.Max(0,Vector3.Dot(sample.Normal,l));
            float highlight=Lighting.MetalSpecular(sample.Normal,l,Vector3.UnitZ,0,sample.Material.Rough,diffuse);
            return (Math.Min(1,.59f+.34f*key+.26f*falloff*diffuse),
                .026f*key+falloff*(.04f*diffuse+Math.Min(.12f,.42f*highlight)));
        }
        if(falloff==0)return (.86f,0);
        var direction=Vector3.Normalize(new Vector3(scaled,.96f));
        float incidence=Math.Max(0,Vector3.Dot(sample.Normal,direction));
        float spec=Lighting.MetalSpecular(sample.Normal,direction,Vector3.UnitZ,
            sample.Material.Metal,sample.Material.Rough,incidence);
        float reflection=sample.Coin?Math.Min(.82f,spec*.24f):
            sample.Material.Metal>.9f?Math.Min(.47f,spec*.14f):Math.Min(.20f,spec*.068f);
        return (Math.Min(1,.86f+falloff*incidence*.16f),sample.Material.Rough==1?0:falloff*(incidence*.027f+reflection));
    }
}
