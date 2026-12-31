using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Objects;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

internal sealed partial class LiveObjects
{
    // These belong to one staged or displayed capture. Mirror only the
    // changed keys, even while the corresponding housing is being rebuilt.
    readonly Dictionary<Vector2,StardewValley.Object> fires=new();
    readonly List<Emitter> publishedLights=new();
    readonly Dictionary<TV,(double Time,V3 Color)> colors=new();
    readonly Dictionary<(Texture2D,Rectangle),V3> screens=new();

    readonly record struct PanelSample(Texture2D Sheet,Rectangle Rect,Color Paint,Point At=default);
    readonly List<PanelSample> samples=new();
    Rectangle panel;
    Scene? marketScene;
    int market=-1;
    V3 marketColor;
    double panelTime;

    // Record only the texels drawn into the lightbox. No GetData calls
    // inside the SpriteBatch prefix. A moving actor cannot tint the panel.
    readonly List<PanelSample> flameFrames=new();
    readonly Dictionary<(int X,int Y),(double Time,V3 Color)> flameColors=new();
    bool hearthPresent;

    internal void ObserveEmitters(Texture2D tex,VertexPositionColorTexture[] vertices,int first,int end)
    {
        if(hearthPresent && tex==Game1.mouseCursors)
        {
            for(int i=first;i+3<end;i+=4)
            {
                var a=vertices[i];
                int u=(int)MathF.Round(a.TextureCoordinate.X*tex.Width);
                int v=(int)MathF.Round(a.TextureCoordinate.Y*tex.Height);
                if(!HearthArt.FlameFrame(u,v))continue;
                int px=(int)MathF.Round((Game1.viewport.X+a.Position.X)/4)-area.X;
                int py=(int)MathF.Round((Game1.viewport.Y+a.Position.Y)/4)-area.Y;
                int height=(int)MathF.Round(vertices[i+2].TextureCoordinate.Y*tex.Height)-v;
                var frame=new Rectangle(u,v,12,height);
                if(height<=0 || height>16 || !tex.Bounds.Contains(frame))continue;
                // Two independently animated flames share one socket.
                flameFrames.Add(new(tex,frame,a.Color,new(px,py)));
            }
        }
        if(market<0 || !TownUpgradeArt.Sheet(tex.Name??""))return;
        var viewport=Game1.viewport;
        for(int i=first;i+3<end;i+=4)
        {
            var a=vertices[i];var b=vertices[i+1];var d=vertices[i+2];
            int x=(int)MathF.Round((viewport.X+a.Position.X)/4)-area.X;
            int y=(int)MathF.Round((viewport.Y+a.Position.Y)/4)-area.Y;
            var clip=Rectangle.Intersect(new Rectangle(x,y,16,16),panel);
            if(clip.Width<=0 || clip.Height<=0 || MathF.Abs(b.Position.X-a.Position.X-64)>.1f ||
                MathF.Abs(d.Position.Y-a.Position.Y-64)>.1f)continue;
            int u=(int)MathF.Round(a.TextureCoordinate.X*tex.Width);
            int v=(int)MathF.Round(a.TextureCoordinate.Y*tex.Height);
            clip.Offset(u-x,v-y);
            if(tex.Bounds.Contains(clip))samples.Add(new(tex,clip,a.Color));
        }
    }

    V3 FrameTint(Texture2D sheet,Rectangle rect)
    {
        if(screens.TryGetValue((sheet,rect),out var sum))return sum;
        if(screens.Count>=256)screens.Clear();
        var pixels=new Color[rect.Width*rect.Height];
        try
        {
            sheet.GetData(0,rect,pixels,0,pixels.Length);
            foreach(var pixel in pixels)sum+=Emitter.Sample(pixel.PackedValue);
        }
        catch(Exception error)
        {
            ShadowTextures.Warn?.Invoke($"Could not sample emitting sprite {sheet.Name}. {error.Message}");
        }
        screens[(sheet,rect)]=sum;
        return sum;
    }

    static V3 LampTint(V3 rgb)=>rgb*(4.5f/MathF.Max(.12f,MathF.Max(rgb.X,MathF.Max(rgb.Y,rgb.Z))));
    void Market(Scene scene,double time)
    {
        if(scene!=marketScene)
        {
            marketScene=scene;
            samples.Clear();
            market=Array.FindIndex(scene.Proxies,p=>p.Art.Design==Design.MapMarket && p.Mesh!=null);
            if(market<0)return;
            var art=scene.Proxies[market].Art;
            panel=new(art.X+67,art.Y+70,67,16);
            V3 color=default;
            int count=0;
            for(int y=Math.Max(0,panel.Top);y<Math.Min(scene.H,panel.Bottom);y++)
            for(int x=Math.Max(0,panel.Left);x<Math.Min(scene.W,panel.Right);x++)
            {
                int i=y*scene.W+x;
                if(scene.Frame.Owner[i]!=market)continue;
                color+=Emitter.Sample(OrbitArt.Rgb(scene.Frame,i));
                count++;
            }
            marketColor=count==0?new(.76f,3.15f,4.5f):LampTint(color/count);
            panelTime=time;
        }
        if(market<0)return;
        if(samples.Count>0)
        {
            V3 sum=default;
            int count=0;
            foreach(var (sheet,rect,paint,_) in samples)
            {
                if(sheet.IsDisposed)continue;
                sum+=FrameTint(sheet,rect)*new V3(paint.R,paint.G,paint.B)/255;
                count+=rect.Width*rect.Height;
            }
            // Retain the last complete frame when a pan clips the sign.
            if(count>=panel.Width*panel.Height)
                marketColor=Emitter.Smooth(marketColor,LampTint(sum/count),time-panelTime);
            samples.Clear();
        }
        panelTime=time;
        var proxy=scene.Proxies[market];
        float z=scene.Support(proxy)+proxy.Lift;
        var origin=new V3(proxy.Art.X,proxy.Front+z,z);
        foreach(var lamp in ModelLights.Lamps(Design.MapMarket))
            publishedLights.Add(new(origin+lamp.Position,marketColor,lamp.Reach,Sign:market,ReplacedLive:true));
    }

    V3 Flame((int X,int Y) foot,V3 fallback,double seconds)
    {
        V3 sum=default;
        int frames=0;
        foreach(var (sheet,rect,paint,at) in flameFrames)
        {
            if(sheet.IsDisposed || foot.Y-at.Y!=24 || foot.X-at.X is not (9 or 3))continue;
            sum+=FrameTint(sheet,rect)*new V3(paint.R,paint.G,paint.B)/255;
            frames++;
        }
        bool found=flameColors.TryGetValue(foot,out var recent);
        // Keep the last sampled hue if the animation has left the viewport.
        if(frames==0)return found?recent.Color:fallback;
        V3 color=Emitter.FlameTint(sum/frames,fallback);
        if(found)color=Emitter.Smooth(recent.Color,color,seconds-recent.Time);
        flameColors[foot]=(seconds,color);
        return color;
    }

    void TrackLight(Vector2 tile,StardewValley.Object? item)
    {
        if(item!=null && (item.QualifiedItemId=="(O)93" || Campfire(item)))fires[tile]=item;
        else fires.Remove(tile);
    }

    readonly Dictionary<InteriorLight,Emitter?> indoorLights=new();
    readonly HashSet<V3> litSockets=new();
    // A native map pin is usually one cell below a sconce, or immediately
    // over an illuminated patch of floor. Inspect the actual cells once
    // per displayed scene and pin on the main thread.
    LampFace? FindLamp(GameLocation location,InteriorLight pin)
    {
        if(pin.Role is not (InteriorLightKind.Map or InteriorLightKind.CaveGlow))return null;
        int x=(int)(pin.Pixel.X+area.X)/16,y=(int)(pin.Pixel.Y+area.Y)/16;
        var map=location.Map;
        var front=map.GetLayer("Front");
        var front2=map.GetLayer("Front2");
        var buildings=map.GetLayer("Buildings");
        LampFace? Face(xTile.Layers.Layer? layer,int row)
        {
            if(layer==null || (uint)x>=layer.LayerWidth || (uint)row>=layer.LayerHeight ||
               layer.Tiles[x,row] is not { } tile)return null;
            LampFace? Socket(xTile.Tiles.Tile cell)
            {
                var sheet=cell.TileSheet;
                return LampFace.Locate(sheet.ImageSource,sheet.SheetWidth,cell.TileIndex,x*16-area.X,row*16-area.Y);
            }
            if(tile is not xTile.Tiles.AnimatedTile sequence)return Socket(tile);
            // The first forge frame is the bare masonry. Match the
            // sequence in authored order, independent of the loaded phase.
            foreach(var cell in sequence.TileFrames)
                if(Socket(cell) is { } lamp)return lamp;
            return null;
        }
        LampFace? At(int row)=>Face(front2,row)??Face(front,row)??Face(buildings,row);
        if((At(y)??At(y-1)??At(y+1)) is { } found)return found;
        // Some stock wall lamps (e.g. the upper bedroom in SeedShop)
        // have a marker on the floor, three rows below the wall fixture.
        for(int row=y-2;row>=y-3;row--)
            if(front!=null && (uint)x<front.LayerWidth && (uint)row<front.LayerHeight &&
               front.Tiles[x,row]?.TileIndex is 1344 or 826 && Face(front,row) is { } wall)
                return wall;
        return null;
    }

    // A lit sconce is part of the static wall. Keep one emitter per
    // physical aperture even when the game drops a transient glow pin.
    readonly List<Emitter> wallLamps=new();
    void BindWallLamps(Scene scene,GameLocation location)
    {
        wallLamps.Clear();
        if(scene.Frame.TerrainOnly || !LocalSky.Cave(location) ||
            location.Map.GetLayer("Buildings") is not { } layer)return;
        var bulbs=new HashSet<LampFace>();
        if(scene.Terrain!=null)bulbs.UnionWith(scene.Terrain.CaveBulbs.Keys);
        for(int y=Math.Max(0,area.Y/16);y<layer.LayerHeight && y*16<area.Y+scene.H;y++)
        for(int x=Math.Max(0,area.X/16);x<layer.LayerWidth && x*16<area.X+scene.W;x++)
        {
            if(layer.Tiles[x,y] is not { } tile || tile.TileIndex is not (81 or 82 or 97 or 113))continue;
            var sheet=tile.TileSheet;
            if(sheet.SheetWidth!=DungeonArt.Columns || !DungeonArt.Sheet(sheet.ImageSource) ||
                LampFace.Locate(sheet.ImageSource,sheet.SheetWidth,tile.TileIndex,x*16-area.X,y*16-area.Y)
                is not { } face)continue;
            bulbs.Add(face);
        }
        foreach(var face in bulbs)
        {
            var socket=new InteriorLight(InteriorLightKind.Map,new(face.X,face.Y));
            if(socket.CaveLamp(scene,face) is { FittedBulb:true } source)wallLamps.Add(source);
        }
    }

    void MapLights(Scene scene,GameLocation location)
    {
        bool cave=LocalSky.Cave(location);
        if(!scene.Frame.Indoors && !cave)return;
        litSockets.Clear();
        // Permanent, lit mine sockets own the point source. The game's
        // screen glow can vanish, change radius or fade during a pan.
        foreach(var lamp in wallLamps)
            if(litSockets.Add(lamp.Point))publishedLights.Add(lamp);
        if(indoorLights.Count>1024)indoorLights.Clear();
        string room=location.NameOrUniqueName;
        // Read the native list only on the game thread. In particular a
        // fireplace can start burning at dusk without any map recapture.
        foreach(var light in Game1.currentLightSources.Values)
        {
            var native=cave?InteriorLight.CavePin(room,light.onlyLocation.Value,light.Id,
                light.lightContext.Value==LightSource.LightContext.WindowLight,light.playerID.Value!=0):null;
            if((native??InteriorLight.Identify(room,light.onlyLocation.Value,light.Id,
                light.lightContext.Value==LightSource.LightContext.MapLight,
                light.playerID.Value!=0)) is not { } role)continue;
            Vector2 p=light.position.Value;
            var pin=new InteriorLight(role,new(p.X/4-area.X,p.Y/4-area.Y));
            if(!indoorLights.TryGetValue(pin,out var basis))
            {
                var face=FindLamp(location,pin);
                basis=cave?pin.CaveLamp(scene,face):pin.Fit(scene,face);
                indoorLights.Add(pin,basis);
            }
            Color c=light.color.Value;
            if(InteriorLight.Modulate(basis,new V3(c.R,c.G,c.B)/255,c.A/255f,light.radius.Value,cave)
               is { } source)
            {
                if(litSockets.Add(source.Point))publishedLights.Add(source);
            }
        }
    }

    Scene? boundRoom;
    readonly Dictionary<(int X,int Y),RoomSocket> sockets=new();

    internal bool SyncLights(Scene scene,GameLocation location,double seconds)
    {
        if(scene.Frame.TerrainOnly)return false;
        var lights=publishedLights;
        lights.Clear();
        Market(scene,seconds);
        foreach(var (tile,item) in fires)
        {
            bool fire=Campfire(item);
            if(fire && !item.isOn.Value)continue;
            var t=new V2(16*tile.X+8-area.X,16*tile.Y+(fire?15:12)-area.Y);
            if(t.X>=0 && t.Y>=0 && t.X<scene.W && t.Y<scene.H)lights.Add(Emitter.Fire(scene,t,fire));
        }
        if(boundRoom!=scene)
        {
            boundRoom=scene;
            RoomSocket.Bind(scene,sockets);
            BindWallLamps(scene,location);
            indoorLights.Clear();
            hearthPresent=scene.Frame.World.Hearths.Count>0;
            flameColors.Clear();flameFrames.Clear();
        }
        MapLights(scene,location);
        foreach(var item in location.furniture)
        {
            if(item is not TV tv)
            {
                if(sockets.Count==0)continue;
                var foot=PlacedFurniture.Footprint(item.GetBoundingBox(),area);
                if(!sockets.TryGetValue(foot,out var socket))continue;
                int start=lights.Count;
                socket.Emit(item.QualifiedItemId,item.IsOn,item.lightSource!=null,lights);
                if(socket.Fire!=null)
                {
                    if(start==lights.Count)flameColors.Remove(foot);
                    else lights[start]=lights[start] with {Hearth=true,Color=Flame(foot,lights[start].Color,seconds)};
                }
                continue;
            }
            if(PlacedFurniture.Broadcast(tv) is not { } sprite)
            {
                colors.Remove(tv);
                continue;
            }
            // Use the broadcast itself, independent of the style and size
            // of the housing. The video sprite does not include the bezel.
            var rect=sprite.sourceRect;
            var bounds=tv.GetBoundingBox();
            int x=bounds.Center.X/4-area.X,front=bounds.Bottom/4-area.Y;
            if(x<0 || x>=scene.W || front<1 || front>scene.H)continue;
            float z=scene.FootSupport(x,front-1);
            float height=Math.Clamp(bounds.Bottom/4f-(sprite.Position.Y+rect.Height*sprite.scale*.5f)/4,5,56);
            var tint=new V3(.44f,.76f,1.15f);
            if(sprite.Texture is {IsDisposed:false} texture && rect.Width>0 && rect.Height>0 && texture.Bounds.Contains(rect))
            {
                tint=FrameTint(texture,rect)*(2.5f/(rect.Width*rect.Height));
                var paint=sprite.color;
                float alpha=Math.Clamp(sprite.alpha,0,1);
                // The switched-on phosphor stays faintly blue between
                // dark frames. A blank channel must not black out the spill.
                tint=V3.Max(tint*new V3(paint.R,paint.G,paint.B)/255,
                    new V3(.11f,.19f,.29f))*alpha;
                if(colors.TryGetValue(tv,out var last))tint=Emitter.Smooth(last.Color,tint,seconds-last.Time);
                colors[tv]=(seconds,tint);
            }
            lights.Add(new(new(x,front+3+z,height+z),tint,Lighting.TorchReach,ReplacedLive:true));
        }
        flameFrames.Clear();
        if(scene.LiveEmitters is { } previous &&
           System.Runtime.InteropServices.CollectionsMarshal.AsSpan(lights).SequenceEqual(previous))return false;
        scene.LiveEmitters=lights.ToArray();
        return true;
    }
}
