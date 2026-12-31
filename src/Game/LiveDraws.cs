using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using System.Reflection;
using System.Reflection.Emit;
using ItemObject=StardewValley.Object;
using V2=System.Numerics.Vector2;

namespace StardewPBR;

internal sealed partial class Capture
{
    // Observe at the call site. The sorted SpriteBatch no longer knows which
    // instance drew a quad. Keep the original call for all later transpilers.
    internal static void HookMotion(Harmony harmony,IMonitor monitor)
    {
        var observe=new HarmonyMethod(typeof(Capture),nameof(ObserveMotion)){priority=Priority.First};
        foreach(var type in new[]{typeof(ItemObject),typeof(ColoredObject),typeof(Chest),typeof(IndoorPot),
            typeof(Furniture),typeof(ResourceClump),typeof(GiantCrop),typeof(Grass),typeof(Tree),
            typeof(Bush),typeof(FruitTree)})
        foreach(var method in AccessTools.GetDeclaredMethods(type))
        {
            if(method.Name!="draw" || method.IsStatic || method.IsAbstract ||
                method.GetParameters().FirstOrDefault()?.ParameterType!=typeof(SpriteBatch))continue;
            try{harmony.Patch(method,transpiler:observe);}
            catch(Exception ex){monitor.Log($"Native motion unavailable for {type.Name}.{method.Name}. {ex.Message}",LogLevel.Warn);}
        }
    }

    static IEnumerable<CodeInstruction> ObserveMotion(IEnumerable<CodeInstruction> instructions,ILGenerator generator)
    {
        var observers=new[]{nameof(ObservePoint),nameof(ObserveRectangle)}.Select(name=>AccessTools.Method(typeof(Capture),name));
        var calls=observers.ToDictionary(method=>AccessTools.Method(typeof(SpriteBatch),"Draw",
            method.GetParameters().Skip(1).Select(p=>p.ParameterType).ToArray()),
            method=>(Method:method,Args:method.GetParameters().Skip(1).Select(p=>generator.DeclareLocal(p.ParameterType)).ToArray()));
        foreach(var op in instructions)
        {
            if(op.opcode!=OpCodes.Callvirt || op.operand is not MethodInfo method || !calls.TryGetValue(method,out var hook))
            {
                yield return op;
                continue;
            }
            // Leave the batch on the stack. Only private background captures
            // can omit a layer, and only after a replacement has been fitted.
            var submit=generator.DefineLabel();
            var end=generator.DefineLabel();
            for(int i=hook.Args.Length-1;i>=0;i--)
            {
                var save=new CodeInstruction(OpCodes.Stloc,hook.Args[i]);
                if(i==hook.Args.Length-1)save.MoveLabelsFrom(op);
                yield return save;
            }
            yield return new(OpCodes.Ldarg_0);
            foreach(var local in hook.Args)yield return new(OpCodes.Ldloc,local);
            yield return new(OpCodes.Call,hook.Method);
            yield return new(OpCodes.Brfalse,submit);
            yield return new(OpCodes.Pop);
            yield return new(OpCodes.Br,end);
            yield return new CodeInstruction(OpCodes.Nop).WithLabels(submit);
            foreach(var local in hook.Args)yield return new(OpCodes.Ldloc,local);
            yield return op;
            yield return new CodeInstruction(OpCodes.Nop).WithLabels(end);
        }
    }

    static bool ObserveRectangle(object owner,Texture2D texture,Rectangle dest,Rectangle? source,Color tint,
        float angle,Vector2 origin,SpriteEffects effects,float depth)=>
        source is {Width:>0,Height:>0} r && Observe(owner,texture,r,new(dest.X,dest.Y),origin,
            new((float)dest.Width/r.Width,(float)dest.Height/r.Height),angle,effects,tint);
    static bool ObservePoint(object owner,Texture2D texture,Vector2 position,Rectangle? source,Color tint,
        float angle,Vector2 origin,float scale,SpriteEffects effects,float depth)=>
        source is { } r && Observe(owner,texture,r,position,origin,new(scale),angle,effects,tint);

    static bool Observe(object owner,Texture2D tex,Rectangle source,Vector2 at,Vector2 origin,
        V2 scale,float angle,SpriteEffects effects,Color tint)
    {
        bool background=recording!=null && backgroundOnly;
        var objects=background?detached:recording==null?actorPass?.Objects:null;
        if(objects==null || tint.A<32 || tex==Game1.shadowTexture || tex==Game1.mouseCursors ||
            tex==Game1.mouseCursors_1_6 || source.Width<8 || source.Height<8 ||
            !background && Game1.game1.takingMapScreenshot)return false;
        var v=Game1.viewport;
        var area=background?captureArea:actorPass!.Area;
        var pivot=new V2((at.X+v.X)*.25f-area.X,(at.Y+v.Y)*.25f-area.Y);
        var pose=DrawPose.From(pivot,new(origin.X,origin.Y),scale*.25f,angle);
        if(!pose.Safe)return false;
        if(owner is Bush plant && objects.Potted(plant))
        {
            if(!background)objects.Motion(owner,tex,source,pose);
            return false;
        }
        if(owner is Bush or FruitTree)
            return objects.Foliage(owner,tex,source,(effects&SpriteEffects.FlipHorizontally)!=0,pose,background);
        if(!background)objects.Motion(owner,tex,source,pose);
        return false;
    }
}

internal sealed partial class LiveObjects
{
    readonly PoseFrame nativeFrame=new();
    readonly Dictionary<Cutout,Cutout> changes=new();
    Dictionary<Cutout,(DrawPose Pose,Cutout Body)> lastDraws=new(),nextDraws=new();
    readonly Dictionary<Grass,int> bladeIndex=new(ReferenceEqualityComparer.Instance);
    readonly HashSet<Cutout> observed=new(),hidden=new();
    internal void BeginDraws()
    {
        BeginInspection();
        changes.Clear();
        nextDraws.Clear();
        observed.Clear();
        bladeIndex.Clear();
        BeginFoliage();
    }

    internal bool Potted(Bush plant)=>pots.TryGetValue(plant.Tile,out var pot) &&
        ReferenceEquals(pot.Pose.Bush?.Source,plant) && pot.Plant!=null;

    internal void Motion(object owner,Texture2D texture,Rectangle source,DrawPose pose)
    {
        Cutout? body;
        switch(owner)
        {
            case Bush plant:
                body=pots[plant.Tile].Plant;
                break;
            case IndoorPot pot when source is {Width:16,Height:32}:
                body=pots.GetValueOrDefault(pot.TileLocation)?.Body;
                break;
            case Grass grass when source is {Width:15,Height:20}:
                int i=bladeIndex.GetValueOrDefault(grass);
                bladeIndex[grass]=i+1;
                body=Pasture.Stem(grass,i);
                break;
            case Tree tree:
                // A mature crown uses the native falling pivot in TreeMotion.
                // Its independent stump and younger saplings can jitter too.
                if(source.Width!=16 || source.Height is not (16 or 32))return;
                body=Trees.Root(tree)??Trees.Bark(tree);
                if(body?.Prop?.Kind==Kind.Tree && Trees.Root(tree)==null)return;
                break;
            case ResourceClump resource:
                body=Resources.Body(resource);
                break;
            case Furniture item:
                if(item.sourceRect.Value!=source)return;
                body=Furniture.Body(item);
                break;
            case ItemObject item:
                var tile=item.TileLocation;
                if(!ReferenceEquals(placed.GetValueOrDefault(tile),item) || source.Width!=16 ||
                    source.Height!=(item.bigCraftable.Value?32:16))return;
                if(texture!=Game1.bigCraftableSpriteSheet && texture!=Game1.objectSpriteSheet &&
                    texture!=Game1.objectSpriteSheet_2)return;
                body=pickups.GetValueOrDefault(tile);
                if(body?.Prop is { } mounted && irrigation.ContainsKey(tile))
                {
                    int lift=(int)tile.Y*16-area.Y-(int)mounted.Origin(body).Y;
                    pose=pose with {Origin=pose.Origin-lift*pose.Down};
                    source.Height+=lift;
                }
                break;
            default:return;
        }
        if(body is {Prop:null} && pose.Translation && body.Width==source.Width && body.Height==source.Height)
        {
            if(!observed.Add(body))return;
            int x=DrawPose.Pixel(pose.Origin.X)+body.Width/2,y=DrawPose.Pixel(pose.Origin.Y)+body.Height;
            if(x==body.X && y==body.Y)return;
            var icon=lastDraws.TryGetValue(body,out var old) && old.Pose==pose?old.Body:
                body.PlaceIcon(x,y,y+body.AnchorY-body.Y);
            changes[body]=icon;
            nextDraws[body]=(pose,icon);
            if(InspectMotion)drawLabels[icon]=Label(owner,source);
            return;
        }
        if(body?.Prop is not { } shape)
        {
            Missing(owner,pose,source);
            return;
        }
        if(!shape.Fits(source.Width,source.Height) || observed.Contains(body))return;
        var rest=shape.Origin(body);
        // Reject unrelated overlays (held output, stars, machine bubbles).
        if(V2.DistanceSquared(rest,pose.Origin)>Math.Max(24,source.Height)*Math.Max(24,source.Height))return;
        observed.Add(body);
        if(InspectMotion)drawLabels[body]=Label(owner,source);
        if(pose.Translation && DrawPose.Pixel(pose.Origin.X)==rest.X && DrawPose.Pixel(pose.Origin.Y)==rest.Y)return;
        var next=lastDraws.TryGetValue(body,out var prior) && prior.Pose==pose?prior.Body:shape.Pose(body,pose);
        if(next==body)return;
        if(InspectMotion)drawLabels[next]=drawLabels[body];
        changes[body]=next;
        nextDraws[body]=(pose,next);
    }

    internal Cutout[] ResolveDraws(Cutout[] source,View view)
    {
        (lastDraws,nextDraws)=(nextDraws,lastDraws);
        // A hidden item submits no quad. Resolve that state explicitly
        // without mistaking normal viewport culling for a disappearing item.
        hidden.Clear();
        foreach(var (tile,body) in pickups)
            if(placed.TryGetValue(tile,out var placedItem) && placedItem.isTemporarilyInvisible)
                hidden.Add(body);
        return nativeFrame.Publish(IncludeFoliage(source,view),changes,hidden);
    }
}
