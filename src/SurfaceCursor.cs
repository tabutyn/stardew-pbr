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
        void Pixel(int u,int v,Color color)=>ScreenPixel(origin.X+u*scale,origin.Y+v*scale,scale,color);
        void ScreenPixel(float x,float y,float size,Color color)
        {
            int l=(int)MathF.Round(x),t=(int)MathF.Round(y);
            int r=(int)MathF.Round(x+size),b=(int)MathF.Round(y+size);
            batch.Draw(Game1.staminaRect,new Rectangle(l,t,Math.Max(1,r-l),Math.Max(1,b-t)),color);
        }
        // Show the terrain contact even when the sprite covers the floor.
        // Draw it first so the brighter picked surface stays legible.
        if(scene.CursorGround(hit) is System.Numerics.Vector2 foot)
        {
            int u=(int)MathF.Floor(foot.X),v=(int)MathF.Floor(foot.Y);
            var rim=new Color(18,49,53);
            var ink=new Color(133,232,214);
            for(int j=-4;j<=4;j++)
            for(int i=-4;i<=4;i++)
            {
                int d=i*i+j*j;
                if(d is <4 or >17)continue;
                Pixel(u+i,v+j,d is >=7 and <=11?ink:rim);
            }
        }

        // Project the same source that illuminates the scene. Give it a
        // dark rim to keep the gold marker legible over the lit hotspot.
        {
            var p=ArtCamera.Project(lantern??hit.Light);
            var span=p-hit.Screen;
            float length=span.Length();
            if(length<=28 && (!overlay.HasValue ||
                Vector2.DistanceSquared(overlay.Value,origin+new Vector2(hit.Screen.X,hit.Screen.Y)*scale)<16*scale*scale))
                for(int j=6;j<length-2;j+=2)
                    Pixel(x+(int)MathF.Round(j*span.X/length),y+(int)MathF.Round(j*span.Y/length),new Color(42,31,24));
            int u=(int)MathF.Floor(p.X),v=(int)MathF.Floor(p.Y);
            for(int j=-2;j<=2;j++)
            for(int i=-2;i<=2;i++)
                if(Math.Abs(i)+Math.Abs(j)<=2)
                    Pixel(u+i,v+j,Math.Abs(i)+Math.Abs(j)==2?new Color(61,37,22):new Color(255,172,57));
        }
        if(overlay is Vector2 pointer)
        {
            // Indoors the actual pointer stays above the cutaway and does
            // not inherit the radius or occlusion of the picked geometry.
            float size=Math.Clamp(scale*.8f,2,4);
            for(int j=-4;j<=4;j++)
            for(int i=-4;i<=4;i++)
            {
                int d=i*i+j*j;
                if(d<4 || d>18)continue;
                ScreenPixel(pointer.X+(i-.5f)*size,pointer.Y+(j-.5f)*size,size,
                    d is >=7 and <=12?new Color(255,244,174):new Color(54,31,22));
            }
            return;
        }
        // Intersect a small circle with the picked surface. Sampling the
        // proxy avoids painting a second half-ring onto distant background.
        // Build the one-pixel rim around the lit pixels even on a slope,
        // where equal-width distance bands can leave holes in the outline.
        Span<byte> stamp=stackalloc byte[15*15];
        ReadOnlySpan<int> neighbors=stackalloc int[]{-15,-1,1,15};
        stamp.Clear();
        bool drew=false;
        for(int j=-6;j<=6;j++)
        for(int i=-5;i<=5;i++)
        {
            int u=x+i,v=y+j;
            if((uint)u>=scene.W || (uint)v>=scene.H)continue;
            var sample=scene.Pick(u,v,actors);
            if(sample.Owner!=hit.Owner && (sample.Form!=Form.Plane || hit.Form!=Form.Plane))continue;
            var delta=sample.Point-hit.Point;
            int k=(j+7)*15+i+7;
            float distance=delta.LengthSquared();
            if(distance<7 || distance>12)
            {
                if(distance>=3 && distance<=20)stamp[k]=1;
                continue;
            }
            foreach(int offset in neighbors)
                if(stamp[k+offset]==0)stamp[k+offset]=1;
            stamp[k]=2;
            drew=true;
        }
        if(!drew){stamp[112]=2;stamp[111]=stamp[113]=stamp[97]=stamp[127]=1;}
        for(int i=0;i<stamp.Length;i++)
            if(stamp[i]>0)Pixel(x+i%15-7,y+i/15-7,stamp[i]==2?new Color(255,244,174):new Color(54,31,22));
    }
}
