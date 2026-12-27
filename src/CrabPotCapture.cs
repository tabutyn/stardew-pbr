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
                actorPass?.RecordBasket(texture,position,frame,effects==SpriteEffects.FlipHorizontally,tint);
        }
        batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
    }

    internal sealed partial class ActorPass
    {
        readonly ConditionalWeakTable<Texture2D,Dictionary<(int X,int Y,bool Mirror),PropShape?>> basketModels=new();

        internal void RecordBasket(Texture2D tex,Vector2 position,Rectangle frame,bool mirror,Color tint)
        {
            var v=Game1.viewport;
            if(position.X<-640 || position.Y<-640 || position.X>v.Width+640 || position.Y>v.Height+640)return;
            var local=(new Vector2(v.X,v.Y)+position)/4-new Vector2(Area.X,Area.Y);
            Quads.Add(new(tex,default,local,new(16,0),new(0,16),new(frame.X,frame.Y),
                new(mirror?-16:16,16),tint,Basket:true));
        }

        void ReadBasket(Quad q)
        {
            int x=(int)q.Uv.X,y=(int)q.Uv.Y;
            var key=(x,y,q.Span.X<0);
            var shapes=basketModels.GetOrCreateValue(q.Texture);
            if(!shapes.TryGetValue(key,out var shape))
            {
                var ink=cache.GetValue(q.Texture,Alpha);
                if(ink.Length==0)return;
                var paint=new uint[256];
                for(int v=0;v<16;v++)
                for(int u=0;u<16;u++)paint[v*16+u]=ink[(y+v)*q.Texture.Width+x+u].PackedValue;
                shape=PlacedShape.Fit(Kind.Prop,Design.CrabPot,0,0,16,16,key.Item3,paint);
                shapes[key]=shape;
            }
            if(shape==null)return;
            int left=CrabBasket.ScreenOrigin(q.Origin.X),top=CrabBasket.ScreenOrigin(q.Origin.Y);
            sheets.Add(shape.Place(left,top,support:(left+8,top+8)));
        }
    }
}
