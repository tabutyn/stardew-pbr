using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Tools;

namespace StardewPBR;

internal sealed partial class Capture
{
    [ThreadStatic] static Tool? drawnTool;

    static void HookHeldTools(Harmony harmony)
    {
        HarmonyMethod Method(string name)=>new(typeof(Capture),name);
        foreach(var method in AccessTools.GetDeclaredMethods(typeof(Game1)).Where(m=>m.Name=="drawTool"))
        {
            if(method.GetParameters().Length==2)
                harmony.Patch(method,prefix:Method(nameof(BeginTool)),transpiler:Method(nameof(RouteHeldTool)),
                    finalizer:Method(nameof(EndTool)));
            else harmony.Patch(method,prefix:Method(nameof(KeepTransient)));
        }
        foreach(var method in AccessTools.GetDeclaredMethods(typeof(MeleeWeapon))
            .Where(m=>m.Name=="drawDuringUse" && m.IsStatic))
            harmony.Patch(method,transpiler:Method(nameof(RouteHeldTool)));
        foreach(var type in new[]{typeof(FishingRod),typeof(Slingshot),typeof(Shears),typeof(MilkPail),typeof(Pan)})
            if(AccessTools.DeclaredMethod(type,"draw",new[]{typeof(SpriteBatch)}) is MethodInfo draw)
                harmony.Patch(draw,transpiler:Method(nameof(RouteHeldTool)));
    }

    static bool BeginTool(Farmer __0,out Tool? __state)
    {
        __state=drawnTool;
        drawnTool=actorPass!=null && recording==null && __0==Game1.player && __0.UsingTool
            ?__0.CurrentTool:null;
        return recording==null;
    }

    static void EndTool(Tool? __state)=>drawnTool=__state;

    static IEnumerable<CodeInstruction> RouteHeldTool(IEnumerable<CodeInstruction> instructions)=>
        RouteLayers(instructions,nameof(ToolLayer));

    static void ToolLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,
        Color tint,float angle,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
        if(drawnTool is not { } tool || actorPass is not { } pass ||
            source is not { Width:>0 and <=32,Height:>0 and <=32 } rect || tint.A<128 ||
            !float.IsFinite(position.X+position.Y+angle+scale) || scale<=0)return;

        // Only the tool atlas. Sword flashes, fishing lines and other
        // animated effects use separate art and have no physical surface.
        if(texture!=Game1.toolSpriteSheet && texture!=Tool.weaponsTexture &&
            ItemRegistry.GetData(tool.QualifiedItemId)?.GetTexture()!=texture)return;
        if(tool is MeleeWeapon && ItemRegistry.GetData(tool.QualifiedItemId)?.GetSourceRect() is Rectangle frame &&
            frame!=rect)return;

        float cosine=MathF.Cos(angle),sine=MathF.Sin(angle);
        var x=new Vector2(cosine,sine)*(scale/4);
        var y=new Vector2(-sine,cosine)*(scale/4);
        var v=Game1.viewport;
        var topLeft=(position+new Vector2(v.X,v.Y))/4-new Vector2(pass.Area.X,pass.Area.Y)-
            x*origin.X-y*origin.Y;
        bool flipX=(effects&SpriteEffects.FlipHorizontally)!=0,flipY=(effects&SpriteEffects.FlipVertically)!=0;
        var uv=new Vector2(flipX?rect.Right:rect.X,flipY?rect.Bottom:rect.Y);
        var span=new Vector2(flipX?-rect.Width:rect.Width,flipY?-rect.Height:rect.Height);
        pass.Quads.Add(new(texture,default,topLeft,x*rect.Width,y*rect.Height,uv,span,tint,HeldTool:true));
    }

    internal sealed partial class ActorPass
    {
        void CollectHeldTool()
        {
            int dx=0,dy=0;
            foreach(var quad in Quads)
            {
                if(!quad.HeldTool)continue;
                if(points.Count==0)
                {
                    dx=PixelPatch.Offset(quad.Origin.X);
                    dy=PixelPatch.Offset(quad.Origin.Y);
                }
                AddPixels(quad,dx,dy);
            }
            FinishSheet(phaseX:dx,phaseY:dy,heldTool:true);
        }
    }
}
