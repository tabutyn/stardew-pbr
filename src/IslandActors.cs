using HarmonyLib;
using Microsoft.Xna.Framework;
using System.Reflection.Emit;
using StardewValley;
using Microsoft.Xna.Framework.Graphics;
using StardewValley.BellsAndWhistles;

namespace StardewPBR;

internal sealed partial class Capture
{
    static bool IslandAtlas(string? name)
    {
        if(name==null || !name.StartsWith("LooseSprites",StringComparison.OrdinalIgnoreCase) ||
            name.Length<13 || name[12] is not ('/' or '\\'))return false;
        var asset=name.AsSpan(13);
        return asset.Equals("parrots",StringComparison.OrdinalIgnoreCase) ||
            asset.Equals("sandduggy",StringComparison.OrdinalIgnoreCase) ||
            asset.Equals("gembird",StringComparison.OrdinalIgnoreCase);
    }

    // These native draws aren't Character or FarmAnimal draws. Preserve
    // the actual ground point before the game raises the pose for flight.
    static void HookIslandActors(Harmony harmony)
    {
        void Patch(Type type,string draw,string prefix)
        {
            if(AccessTools.Method(type,draw,new[]{typeof(SpriteBatch)}) is { } target)
                harmony.Patch(target,prefix:new HarmonyMethod(typeof(Capture),prefix));
        }
        Patch(typeof(Bird),nameof(Bird.Draw),nameof(KeepPerchingBird));
        Patch(typeof(OverheadParrot),nameof(OverheadParrot.drawAboveFrontLayer),nameof(KeepOverheadBird));
        Patch(typeof(OverheadParrot),nameof(OverheadParrot.draw),nameof(KeepOverheadShadow));
        Patch(typeof(ParrotUpgradePerch.Parrot),nameof(ParrotUpgradePerch.Parrot.Draw),nameof(KeepUpgradeBird));
        Patch(typeof(ParrotUpgradePerch),nameof(ParrotUpgradePerch.Draw),nameof(KeepPerchBird));
        Patch(typeof(SandDuggy),nameof(SandDuggy.Draw),nameof(KeepSandDuggy));
        void Layered(Type type,string name,string prefix)
        {
            if(AccessTools.Method(type,name,new[]{typeof(SpriteBatch)}) is { } target)
                harmony.Patch(target,prefix:new HarmonyMethod(typeof(Capture),prefix),
                    transpiler:new HarmonyMethod(typeof(Capture),nameof(RouteIslandQuads)));
        }
        Layered(typeof(ParrotPlatform.Parrot),nameof(ParrotPlatform.Parrot.Draw),nameof(TrackRopeBird));
        Layered(typeof(IslandGemBird),nameof(IslandGemBird.Draw),nameof(KeepGemBird));
    }

    static bool TrackIslandActor(Texture2D? texture,Vector2 foot,Vector2 drawn,float pad=4,bool clipAtFoot=true)
    {
        if(texture==null || !IslandAtlas(texture.Name))return true;
        if(backgroundOnly)return false;
        actorPass?.IslandAnchor(texture,foot,drawn+new Vector2(0,pad*4),clipAtFoot);
        return true;
    }

    static bool KeepPerchingBird(Bird __instance)
    {
        if(!backgroundOnly && actorPass==null)return true;
        var p=__instance.position;
        float flight=__instance.flyArcHeight*MathF.Sin(MathF.PI*__instance.pathPosition);
        return TrackIslandActor(__instance.context.GetTexture(),p,p-new Vector2(0,flight));
    }

    static bool KeepOverheadBird(OverheadParrot __instance,Texture2D ____texture) =>
        !backgroundOnly && actorPass==null ||
        TrackIslandActor(____texture,__instance.GetShadowPosition(),__instance.GetDrawPosition());

    static bool KeepOverheadShadow(Texture2D ____texture) =>
        !backgroundOnly && actorPass==null || !IslandAtlas(____texture?.Name);

    static bool KeepUpgradeBird(ParrotUpgradePerch.Parrot __instance)
    {
        if(!backgroundOnly && actorPass==null)return true;
        var p=__instance.position;
        return TrackIslandActor(__instance.texture,p,p-new Vector2(0,__instance.height*4));
    }

    static bool KeepPerchBird(ParrotUpgradePerch __instance)
    {
        if(!backgroundOnly && actorPass==null)return true;
        var tile=__instance.tilePosition.Value;
        var p=new Vector2(tile.X*64+32,tile.Y*64-64);
        return TrackIslandActor(__instance.texture,p+new Vector2(0,128),p);
    }

    static bool KeepSandDuggy(SandDuggy __instance)
    {
        if(!backgroundOnly && actorPass==null)return true;
        int index=__instance._localIndex;
        if((uint)index>=__instance.holeLocations.Count || __instance.whacked.Value)return true;
        var hole=__instance.holeLocations[index];
        var p=new Vector2(hole.X*64+32,hole.Y*64+32);
        return TrackIslandActor(__instance.texture,p,p,clipAtFoot:false);
    }

    static void TrackRopeBird(ParrotPlatform.Parrot __instance,ParrotPlatform ____platform)
    {
        if(actorPass==null || backgroundOnly)return;
        var offset=__instance.position*4;
        var foot=____platform.position+offset;
        var drawn=____platform.GetDrawPosition()+offset-new Vector2(0,__instance.height*4);
        TrackIslandActor(__instance.texture,foot,drawn,5);
    }

    static bool KeepGemBird(IslandGemBird __instance)
    {
        if(!backgroundOnly && actorPass==null)return true;
        var p=__instance.position.Value;
        return TrackIslandActor(__instance.texture,p,p-new Vector2(0,__instance.height.Value),0);
    }

    // The platform draws ropes in the same method as the parrot. Leave
    // those quads in the static stage and detach only the moving bird.
    // The Gem Bird's oval is replaced by its depth-aware shadow.
    static IEnumerable<CodeInstruction> RouteIslandQuads(IEnumerable<CodeInstruction> instructions)
    {
        var draw=AccessTools.Method(typeof(SpriteBatch),"Draw",new[]{typeof(Texture2D),typeof(Vector2),
            typeof(Rectangle?),typeof(Color),typeof(float),typeof(Vector2),typeof(float),typeof(SpriteEffects),typeof(float)});
        var target=AccessTools.Method(typeof(Capture),nameof(IslandLayer));
        foreach(var op in instructions)
        {
            if(op.opcode==OpCodes.Callvirt && Equals(op.operand,draw))
            {
                op.opcode=OpCodes.Call;
                op.operand=target;
            }
            yield return op;
        }
    }

    static void IslandLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,
        Color tint,float angle,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        if(backgroundOnly && IslandAtlas(texture.Name))return;
        if((actorPass!=null || backgroundOnly) && texture==Game1.shadowTexture)return;
        batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
    }

    internal sealed partial class ActorPass
    {
        readonly record struct IslandPose(Texture2D Texture,int X,int Y,Vector2 Drawn,bool ClipAtFoot);
        readonly List<IslandPose> islandAnchors=new(),previousIslandAnchors=new();
        readonly List<(Quad Draw,int Actor)> islandDraws=new();

        internal bool HasIslandActor(Texture2D texture)
        {
            if(islandAnchors.Count==0 || !IslandAtlas(texture.Name))return false;
            foreach(var pose in islandAnchors)
                if(pose.Texture==texture)return true;
            return false;
        }

        internal void IslandAnchor(Texture2D texture,Vector2 foot,Vector2 drawn,bool clipAtFoot)
        {
            if(!float.IsFinite(foot.X) || !float.IsFinite(foot.Y) ||
                !float.IsFinite(drawn.X) || !float.IsFinite(drawn.Y))return;
            var area=new Vector2(Area.X,Area.Y);
            foot=foot/4-area;
            islandAnchors.Add(new(texture,(int)MathF.Round(foot.X),(int)MathF.Round(foot.Y),drawn/4-area,clipAtFoot));
        }

        void CollectIslandActors()
        {
            if(islandAnchors.Count==0)return;
            islandDraws.Clear();
            foreach(var quad in Quads)
            {
                if(!HasIslandActor(quad.Texture))continue;
                var at=quad.Origin+new Vector2((quad.Right.X+quad.Down.X)*.5f,
                    Math.Max(quad.Right.Y,0)+Math.Max(quad.Down.Y,0));
                int winner=-1;
                float best=14*14;
                for(int i=0;i<islandAnchors.Count;i++)
                {
                    var candidate=islandAnchors[i];
                    if(candidate.Texture!=quad.Texture)continue;
                    float distance=Vector2.DistanceSquared(candidate.Drawn,at);
                    if(distance>=best)continue;
                    winner=i;
                    best=distance;
                }
                if(winner>=0)islandDraws.Add((quad,winner));
            }
            for(int i=0;i<islandAnchors.Count;i++)
            {
                var pose=islandAnchors[i];
                // Overlay and body share one silhouette and one shadow.
                foreach(var (draw,owner) in islandDraws)
                    if(owner==i)AddPixels(draw);
                FinishSheet(pose.Texture,island:pose);
            }
        }
    }
}
