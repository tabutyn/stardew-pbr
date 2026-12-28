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

    static IEnumerable<CodeInstruction> RouteGroundMarkers(IEnumerable<CodeInstruction> instructions)=>
        RouteLayers(instructions,nameof(GroundMarkerLayer),includeObject:true);

    static void GroundMarkerLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,Color tint,
        float angle,Vector2 origin,float scale,SpriteEffects effects,float depth,StardewValley.Object item)
    {
        // The oval is a separate draw shared with unrelated objects.
        if(texture==Game1.shadowTexture && FilterShadows && IrrigationArt.Style(item.QualifiedItemId,null).Native)return;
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
