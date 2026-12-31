using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal static class SurfaceCursor
{
    internal static bool Active;
    internal static bool Inspect;

    // Orbit uses the depth and surface IDs paired with the presented
    // colour buffer. The next scene can have a different crop or map.
    static void Describe(SpriteBatch batch,Scene scene,System.Numerics.Vector3 hit,NoteSurface? owner,Vector2 pointer)
    {
        int x=(int)MathF.Floor(hit.X),y=(int)MathF.Floor(hit.Y-hit.Z);
        if((uint)x>=scene.W || (uint)y>=scene.H)return;
        var area=scene.Frame.Area;
        var tile=$"Tile {(x+area.X)/16}, {(y+area.Y)/16}   Z {hit.Z:0.00}";
        if(owner!=null)tile+=$"   {owner.Design??owner.Kind} #{owner.Owner}";
        string label=tile;
        if(scene.Terrain is { } land)
        {
            int i=y*scene.W+x;
            string shape=land.Plank(i)?"Deck":land.Bank(i)?"Bank":land.Visible(i)?"Water":
                land.IsRamp(i)?"Ramp":land.IsFace(i)?"Rock":land.CrossGrade(i)?"Grade":"Ground";
            string method=land.Instanced(x,y)?"Tile mesh":land.GradedCourse(i)?"Panel":land.Traced(i)?"Trace":"Grid";
            var source=land.SourceAt(i).ToString();
            string input=land.ContributorAt(i);
            if(input!=source)source+=" / "+input;
            label+=$"\n{shape}   {method}   {source}\nTerrain Z {land.Height(i):0.00}   Foot Z {land.Support(x,y+1):0.00}";
        }
        var font=Game1.smallFont;
        var measure=font.MeasureString(label);
        int width=Game1.uiViewport.Width;
        float size=Math.Min(.9f,(width-48)/Math.Max(1,measure.X));
        if(size<=0)return;
        int left=pointer.X<width*.5f?width-(int)MathF.Ceiling(measure.X*size)-32:12;
        int top=pointer.Y<160?Math.Max(12,Game1.uiViewport.Height-(int)(measure.Y*size)-150):16;
        batch.Draw(Game1.staminaRect,new Rectangle(left,top,(int)MathF.Ceiling(measure.X*size)+20,
            (int)MathF.Ceiling(measure.Y*size)+16),new Color(14,24,34)*.94f);
        batch.DrawString(font,label,new Vector2(left+10,top+8),new Color(207,252,235),
            0,Vector2.Zero,size,SpriteEffects.None,0);
    }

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

    public static void Draw(SpriteBatch batch,Scene scene,int x,int y,Vector2 pointer,float scale,
        Cutout[]? actors=null)
    {
        var hit=scene.Pick(x,y,actors);
        if(Inspect)
        {
            var owner=hit.Owner<0 && actors!=null && -1-hit.Owner<actors.Length
                ?NoteSurface.Actor(actors[-1-hit.Owner],scene.Frame.Area,-1-hit.Owner)
                :NoteSurface.Static(scene,hit.Owner,hit.Form.ToString());
            Describe(batch,scene,hit.Point,owner,pointer);
        }
        var origin=pointer-new Vector2(x+.5f,y+.5f)*scale;
        void Pixel(int u,int v,Color color)=>ScreenPixel(batch,origin.X+u*scale,origin.Y+v*scale,scale,color);
        const int stampWidth=Scene.CursorStampSize,half=stampWidth/2;
        Span<byte> stamp=stackalloc byte[stampWidth*stampWidth];
        scene.CursorStamp(hit,actors,stamp);
        if(!stamp.Contains((byte)2)){DrawPointer(batch,pointer,scale);return;}
        for(int i=0;i<stamp.Length;i++)
            if(stamp[i]>0)Pixel(x+i%stampWidth-half,y+i/stampWidth-half,stamp[i]==2?new Color(255,244,174):new Color(54,31,22));
    }

    internal static bool DrawOrbit(SpriteBatch batch,Survey survey,int x,int y,Vector2 center,float scale)
    {
        const int size=Scene.CursorStampSize;
        Span<byte> stamp=stackalloc byte[size*size];
        if(!survey.CursorStamp(x,y,stamp))return false;
        if(Inspect && survey.SurfaceAt(x,y) is { } hit)
            Describe(batch,survey.DisplayedScene,hit,survey.SurfaceOwner(x,y),center);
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
