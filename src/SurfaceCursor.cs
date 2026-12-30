using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal static class SurfaceCursor
{
    internal static bool Active;

    public static void Hook(Harmony harmony)
    {
        // Let the game's cursor logic (UI scaling, fade, actions) run, only
        // hiding the software pointer for a frame with a drawn world ring.
        harmony.Patch(AccessTools.Method(typeof(Game1),"drawMouseCursor"),
            prefix:new HarmonyMethod(typeof(SurfaceCursor),nameof(Before)),
            postfix:new HarmonyMethod(typeof(SurfaceCursor),nameof(After)));
    }

    static void Before(out float? __state)
    {
        __state=null;
        if(!Active || Game1.activeClickableMenu!=null || !LiveLighting.Available())return;
        __state=Game1.mouseCursorTransparency;
        Game1.mouseCursorTransparency=0;
    }
    static void After(float? __state)
    {
        if(__state.HasValue)Game1.mouseCursorTransparency=__state.Value;
        Active=false;
    }

    public static void Draw(SpriteBatch batch,Scene scene,int x,int y,Vector2 origin,float scale,
        Cutout[]? actors=null,System.Numerics.Vector3? lantern=null,Vector2? overlay=null)
    {
        var hit=scene.Pick(x,y,actors);
        void Pixel(int u,int v,Color color)=>ScreenPixel(batch,origin.X+u*scale,origin.Y+v*scale,scale,color);
        // Project the same source that illuminates the scene. Give it a
        // dark rim to keep the gold marker legible over the lit hotspot.
        if(lantern is { } source)
        {
            var p=ArtCamera.Project(source);
            int u=(int)MathF.Floor(p.X),v=(int)MathF.Floor(p.Y);
            // Keep the projected diamond and the dotted line together
            // even when the pointer moves outside a cutaway room.
            var ring=overlay??origin+new Vector2(x+.5f,y+.5f)*scale;
            var delta=origin+new Vector2(u+.5f,v+.5f)*scale-ring;
            var offset=LanternMotion.DisplayOffset(new(delta.X/scale,delta.Y/scale),
                scene.Frame.Reconstruction,scene.Frame.Indoors);
            delta=new Vector2(offset.X,offset.Y)*scale;
            float distance=offset.Length();
            int dots=LanternMotion.GuideDots(distance);
            for(int i=0;i<dots;i++)
            {
                var c=ring+delta*((6+i*LanternMotion.DotPitch)/distance);
                ScreenPixel(batch,c.X-.65f*scale,c.Y-.65f*scale,1.3f*scale,new Color(42,31,24));
                if(scale>=2)ScreenPixel(batch,c.X-.25f*scale,c.Y-.25f*scale,.5f*scale,new Color(255,214,126));
            }
            for(int j=-2;j<=2;j++)
            for(int i=-2;i<=2;i++)
                if(Math.Abs(i)+Math.Abs(j)<=2)
                    ScreenPixel(batch,ring.X+delta.X+(i-.5f)*scale,ring.Y+delta.Y+(j-.5f)*scale,
                        scale,Math.Abs(i)+Math.Abs(j)==2?new Color(61,37,22):new Color(255,172,57));
        }
        if(overlay is Vector2 pointer)
        {
            // Anchor the depth contour at the UI pointer even if the cursor
            // moves past the last visible pixel of an indoor cutaway.
            origin=pointer-new Vector2(x+.5f,y+.5f)*scale;
        }
        const int stampWidth=Scene.CursorStampSize,half=stampWidth/2;
        Span<byte> stamp=stackalloc byte[stampWidth*stampWidth];
        scene.CursorStamp(hit,actors,stamp);
        if(overlay is Vector2 center && !stamp.Contains((byte)2))
        {
            DrawPointer(batch,center,scale);
            return;
        }
        for(int i=0;i<stamp.Length;i++)
            if(stamp[i]>0)Pixel(x+i%stampWidth-half,y+i/stampWidth-half,stamp[i]==2?new Color(255,244,174):new Color(54,31,22));
    }

    internal static bool DrawOrbit(SpriteBatch batch,Survey survey,int x,int y,Vector2 center,float scale)
    {
        const int size=Scene.CursorStampSize;
        Span<byte> stamp=stackalloc byte[size*size];
        if(!survey.CursorStamp(x,y,stamp))return false;
        // A twig or near-edge-on sheet may be narrower than the ring.
        if(!stamp.Contains((byte)2))DrawPointer(batch,center,scale);
        else for(int i=0;i<stamp.Length;i++)
            if(stamp[i]>0)ScreenPixel(batch,center.X+(i%size-size/2-.5f)*scale,center.Y+(i/size-size/2-.5f)*scale,
                scale,stamp[i]==2?new Color(255,244,174):new Color(54,31,22));
        return true;
    }

    internal static void DrawPointer(SpriteBatch batch,Vector2 pointer,float scale)
    {
        float size=Math.Clamp(scale*.8f,2,4);
        for(int j=-4;j<=4;j++)
        for(int i=-4;i<=4;i++)
        {
            int d=i*i+j*j;
            if(d is <4 or >18)continue;
            ScreenPixel(batch,pointer.X+(i-.5f)*size,pointer.Y+(j-.5f)*size,size,
                d is >=7 and <=12?new Color(255,244,174):new Color(54,31,22));
        }
    }

    static void ScreenPixel(SpriteBatch batch,float x,float y,float size,Color color)
    {
        int l=(int)MathF.Round(x),t=(int)MathF.Round(y);
        int r=(int)MathF.Round(x+size),b=(int)MathF.Round(y+size);
        batch.Draw(Game1.staminaRect,new Rectangle(l,t,Math.Max(1,r-l),Math.Max(1,b-t)),color);
    }
}
