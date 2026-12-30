using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Objects;

namespace StardewPBR;

internal sealed partial class Capture
{
    static void HookCrabPots(Harmony harmony)
    {
        var draw=AccessTools.Method(typeof(CrabPot),"draw",new[]{typeof(SpriteBatch),typeof(int),typeof(int),typeof(float)});
        if(draw!=null)harmony.Patch(draw,transpiler:new HarmonyMethod(typeof(Capture),nameof(RouteCrabPots)));
    }

    static IEnumerable<CodeInstruction> RouteCrabPots(IEnumerable<CodeInstruction> instructions)=>
        RouteLayers(instructions,nameof(CrabPotLayer));

    static void CrabPotLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,Color tint,
        float angle,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        if(texture==Game1.objectSpriteSheet && texture.Format==SurfaceFormat.Color && tint==Color.White &&
            scale==4 && angle==0 && origin==Vector2.Zero &&
            effects is SpriteEffects.None or SpriteEffects.FlipHorizontally && source is { } frame && texture.Bounds.Contains(frame) &&
            CrabBasket.Frame(texture.Width/16,new(frame.X,frame.Y),new(frame.Width,frame.Height)))
        {
            // Leave the native ripple and catch bubble on their separate
            // draw calls. Only the basket has moving physical geometry.
            if(recording!=null && detached!=null)return;
            if(recording==null && !Game1.game1.takingMapScreenshot)
                actorPass?.RecordNativeProp(texture,position,frame,effects==SpriteEffects.FlipHorizontally,NativeProp.CrabBasket);
        }
        batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
    }

    // drawDebris uses a SpriteBatch oval for resource chunks and the
    // drawInMenu shadow argument for Item drops. Change only those call
    // sites, leaving the atlas and real menu rendering untouched.
    static IEnumerable<CodeInstruction> RoutePickupShadows(IEnumerable<CodeInstruction> instructions,
        System.Reflection.MethodBase original)
    {
        var locals=original.GetMethodBody()?.LocalVariables.Where(v=>v.LocalType==typeof(Debris)).ToArray();
        if(locals?.Length!=1)return instructions;
        var draw=AccessTools.Method(typeof(SpriteBatch),"Draw",new[]{typeof(Texture2D),typeof(Vector2),
            typeof(Rectangle?),typeof(Color),typeof(float),typeof(Vector2),typeof(float),typeof(SpriteEffects),typeof(float)});
        var icon=AccessTools.Method(typeof(StardewValley.Item),"drawInMenu",new[]{typeof(SpriteBatch),typeof(Vector2),
            typeof(float),typeof(float),typeof(float),typeof(StackDrawType),typeof(Color),typeof(bool)});
        return Route();

        IEnumerable<CodeInstruction> Route()
        {
            foreach(var op in instructions)
            {
                if(op.Calls(draw) || op.Calls(icon))
                {
                    var load=new CodeInstruction(System.Reflection.Emit.OpCodes.Ldloc,(short)locals[0].LocalIndex);
                    load.labels.AddRange(op.labels);
                    op.labels.Clear();
                    yield return load;
                    if(op.Calls(icon))
                        yield return CodeInstruction.Call(typeof(Capture),nameof(PickupIconShadow));
                    else
                    {
                        op.opcode=System.Reflection.Emit.OpCodes.Call;
                        op.operand=AccessTools.Method(typeof(Capture),nameof(PickupLayer));
                    }
                }
                yield return op;
            }
        }
    }

    static bool PickupIconShadow(bool native,Debris owner)=>
        native && !(FilterShadows && PickupDrops.Resolve(owner,out _,out _,out _));

    static void PickupLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,Color tint,
        float angle,Vector2 origin,float scale,SpriteEffects effects,float depth,Debris owner)
    {
        if(texture==Game1.shadowTexture && !PickupIconShadow(true,owner))return;
        batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
    }

    // The stock oval is also used by UI and effects. Intercept only the
    // placement draws, including held tabletop items and chest animations.
    internal static IEnumerable<CodeInstruction> RouteContacts(IEnumerable<CodeInstruction> instructions)=>
        RouteLayers(instructions,nameof(ContactLayer));

    static void ContactLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,Color tint,
        float angle,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        if(texture==Game1.shadowTexture && FilterShadows)return;
        batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
    }

    static IEnumerable<CodeInstruction> RouteGroundMarkers(IEnumerable<CodeInstruction> instructions)=>
        RouteLayers(instructions,nameof(GroundMarkerLayer));

    static void GroundMarkerLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,Color tint,
        float angle,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        // Only the native ready-for-collection balloon. Leave the
        // game's inventory, title, Original and screenshot tints alone.
        if(texture==Game1.mouseCursors && source is {X:141,Y:465,Width:20,Height:24} &&
            tint.A>0 && FilterShadows && recording==null)tint=Color.White;
        // The oval is a separate draw shared with unrelated objects.
        if(texture==Game1.shadowTexture && FilterShadows)return;
        if((texture==Game1.mouseCursors || texture==Game1.mouseCursors_1_6) && texture.Format==SurfaceFormat.Color &&
            tint==Color.White && scale==4 && angle==0 && origin==new Vector2(8,8) &&
            effects is SpriteEffects.None or SpriteEffects.FlipHorizontally && source is { } frame && texture.Bounds.Contains(frame))
        {
            var marker=GroundMarker.Match(texture==Game1.mouseCursors_1_6,frame.X,frame.Y,frame.Width,frame.Height);
            if(marker!=NativeProp.None)
            {
                if(recording!=null && detached!=null)return;
                if(recording==null && !Game1.game1.takingMapScreenshot)
                    actorPass?.RecordNativeProp(texture,position-origin*scale,frame,effects==SpriteEffects.FlipHorizontally,marker);
            }
        }
        batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
    }

    internal sealed partial class ActorPass
    {
        readonly ConditionalWeakTable<Texture2D,Dictionary<(int X,int Y,bool Mirror,NativeProp Kind),PropShape?>> nativeProps=new();

        internal void RecordNativeProp(Texture2D tex,Vector2 position,Rectangle frame,bool mirror,NativeProp kind)
        {
            var v=Game1.viewport;
            if(position.X<-640 || position.Y<-640 || position.X>v.Width+640 || position.Y>v.Height+640)return;
            var local=(new Vector2(v.X,v.Y)+position)/4-new Vector2(Area.X,Area.Y);
            Quads.Add(new(tex,default,local,new(frame.Width,0),new(0,frame.Height),new(frame.X,frame.Y),
                new(mirror?-frame.Width:frame.Width,frame.Height),Color.White,kind));
        }

        void ReadNativeProp(Quad q)
        {
            int x=(int)q.Uv.X,y=(int)q.Uv.Y;
            int width=(int)q.Right.X,height=(int)q.Down.Y;
            bool mirror=q.Span.X<0;
            var key=(x,y,mirror,q.Prop);
            var shapes=nativeProps.GetOrCreateValue(q.Texture);
            if(!shapes.TryGetValue(key,out var shape))
            {
                var ink=cache.GetValue(q.Texture,Alpha);
                if(ink.Length==0)return;
                var paint=new uint[width*height];
                for(int v=0;v<height;v++)
                for(int u=0;u<width;u++)paint[v*width+u]=ink[(y+v)*q.Texture.Width+x+u].PackedValue;
                shape=q.Prop==NativeProp.CrabBasket
                    ?PlacedShape.Fit(Kind.Prop,Design.CrabPot,0,0,width,height,mirror,paint)
                    :GroundMarker.Fit(q.Prop,width,mirror,paint);
                shapes[key]=shape;
            }
            if(shape==null)return;
            int left=CrabBasket.ScreenOrigin(q.Origin.X),top=CrabBasket.ScreenOrigin(q.Origin.Y);
            int foot=top+(q.Prop==NativeProp.CrabBasket?8:10);
            sheets.Add(shape.Place(left,top,support:(left+8,foot)));
        }
    }
}
