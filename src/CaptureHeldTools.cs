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
        // During the north-facing impact the native game skips the entire
        // tool draw behind the farmer. Capture the active tool frame even
        // if the previous wind-up wasn't rendered (e.g. at low frame rates).
        readonly record struct ToolPose(int Facing,bool Can,Texture2D? Impact=null,int Tile=0,int TargetY=0);
        ToolPose lastTool;

        ToolPose ReadTool()
        {
            var farmer=Game1.player;
            if(!farmer.UsingTool || farmer.CurrentTool is not { } tool)return default;
            int facing=farmer.FacingDirection;
            if(facing==0 && tool is Axe or Pickaxe or Hoe &&
                farmer.FarmerSprite.currentAnimationIndex is 3 or 4)
            {
                var atlas=ItemRegistry.GetData(tool.QualifiedItemId)?.GetTexture()??Game1.toolSpriteSheet;
                int target=(int)MathF.Floor(farmer.GetToolLocation().Y/4)-Area.Y;
                return new(0,false,atlas,tool.CurrentParentTileIndex,target);
            }
            return new(facing,tool is WateringCan);
        }

        void CollectImpact(Texture2D atlas)
        {
            int tile=lastTool.Tile;
            if(atlas.IsDisposed || tile<0 || atlas.Width<16 || tile>=(atlas.Width/16)*(atlas.Height/16))return;
            int u=tile%(atlas.Width/16)*16,v=tile/(atlas.Width/16)*16;
            if(v+32>atlas.Height)return;
            var foot=Game1.player.GetBoundingBox();
            int x=foot.Center.X/4-Area.X,y=foot.Bottom/4-Area.Y;
            int reach=y-lastTool.TargetY;
            if(reach<10 || reach>32)return;

            // The native 16x32 rear tool cell contains the head followed
            // by the grip. Trim transparent rows before foreshortening it.
            AddPixels(new(atlas,default,Vector2.Zero,new(16,0),new(0,32),new(u,v),new(16,32),Color.White));
            if(points.Count==0)return;
            int top=points.Min(p=>p.Y),rows=points.Max(p=>p.Y)-top+1;
            int span=Math.Min(rows,Math.Max(4,reach-12));
            for(int i=0;i<points.Count;i++)
            {
                var p=points[i];
                points[i]=(x+p.X-8,lastTool.TargetY+(p.Y-top)*span/rows,p.Color);
            }
            FinishSheet(heldTool:true,impact:true);
        }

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
            if(points.Count==0 && HasFarmer && lastTool.Impact is { } atlas)
                CollectImpact(atlas);
            else FinishSheet(phaseX:dx,phaseY:dy,heldTool:true);
        }
    }
}
