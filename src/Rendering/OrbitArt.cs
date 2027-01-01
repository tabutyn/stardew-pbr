using System.Numerics;

namespace StardewPBR;

// The live and rotated views share one art camera. The extra vertical
// magnification preserves the game's Y-Z pixels at 45 degrees.
internal readonly record struct OrbitLens(int Width,int Height,Vector3 Pivot,Vector2 Anchor,float Zoom=1)
{
    public static OrbitLens FromGame(int width,int height,Vector2 origin,Vector3 pivot)=>
        new(width,height,pivot,new Vector2(pivot.X,pivot.Y-pivot.Z)-origin);
    // Preserve the point under the orbit pivot relative to the walking
    // farmer, including the vertical translation on stairs.
    public OrbitLens Follow(Vector3 before,Vector3 after)=>this with {Pivot=Pivot+(after-before)};
    internal OrbitLens Pan(Vector2 before,Vector2 after)=>this with {Anchor=Anchor+after-before};
    public OrbitLens Approach(OrbitLens target,float fraction)
    {
        if(Pivot!=target.Pivot || Vector2.DistanceSquared(Anchor,target.Anchor)<.0001f &&
            MathF.Abs(Zoom-target.Zoom)<.0001f)return target;
        return this with {Anchor=Vector2.Lerp(Anchor,target.Anchor,fraction),Zoom=Zoom+(target.Zoom-Zoom)*fraction};
    }
    public OrbitLens Recenter(Vector3 hit,Survey camera)
    {
        var screen=camera.Project(hit);
        return this with { Pivot=hit,Anchor=new(screen.X,screen.Y) };
    }
}

internal static class OrbitArt
{
    internal const uint UnpaintedBuilding=0xff808080u;

    internal static bool Building(Sprite sprite)=>sprite.Kind is Kind.Barn or Kind.Glasshouse or Kind.Silo or
        Kind.House or Kind.Stable or Kind.Windmill or Kind.Shed ||
        Builder.MeasuredBuilding(sprite.Design) || sprite.Design is Design.MapIslandTent or Design.MapPamHouse or Design.MapTheater;

    internal static bool HasBuildingPaint(Scene scene,int owner,Vector3 point,Vector3 normal,float level)
    {
        // A ray in stored sprite coordinates runs along (0,1,1).
        // Side walls parallel to that ray have no painted surface.
        float facing=normal.Y+normal.Z;
        if(facing<=.0001f)return false;
        var projected=ArtCamera.Project(point);
        int x=(int)MathF.Floor(projected.X),y=(int)MathF.Floor(projected.Y);
        var frame=scene.Frame;
        bool captured=(uint)x<scene.W && (uint)y<scene.H && frame.Owner[y*scene.W+x]==owner;
        if(!captured && (!frame.World.Paint.TryGetValue(owner,out var atlas) || atlas.Pixel(x,y)==0))return false;

        var proxy=scene.Proxies[owner];
        if(proxy.Mesh is not { } mesh)return true;
        int row=y-(int)(proxy.Front-mesh.Height);
        if(!mesh.Comparison.Hit(x-proxy.Art.X,row,out float depth,out _))return false;
        // Compare both faces on the same source-pixel ray, accounting
        // for the local slope between this fragment and the pixel center.
        float correction=(normal.X*(x+.5f-projected.X)+normal.Y*(y+.5f-projected.Y))/facing;
        return depth<=point.Z-level-correction+.125f;
    }

    public static uint Rgb(Frame f,int i)
    {
        var rgb=f.Rgb;
        return 0xff000000u | rgb[i*3] | (uint)rgb[i*3+1]<<8 | (uint)rgb[i*3+2]<<16;
    }
    internal static uint Shore(Scene scene,int i,Vector3 normal,bool artAngle)
    {
        if(scene.ShoreLayers is not { } shore)return 0;
        var layers=shore.At(i);
        bool horizontal=normal.Z>.99f;
        if(horizontal)
        {
            if(scene.Water?.Receiver(i)!=true)return 0;
            if(artAngle)return layers.Water==0?0:layers.Composed;
            return shore.Plane(i,Rgb(scene.Frame,i));
        }
        if(layers.Rock!=0)return artAngle?layers.Composed:layers.Rock;
        if(!artAngle && scene.Water?.Receiver(i)==true)
        {
            uint dry=shore.RockAtEdge(i,scene.W,scene.H);
            if(dry!=0)return dry;
            if(scene.Frame.World.RockPaint is { } stone)
                return stone[(i%scene.W&15)+16*(i/scene.W&31)];
            return 0xff514845u;
        }
        return 0;
    }

    // Boards hide the river in the captured frame. Continue a nearby
    // patch of the same water plane when the camera looks under a span.
    internal static uint River(Scene scene,int x,int y,float z)
    {
        bool Wet(int u,int v)
        {
            if((uint)u>=scene.W || (uint)v>=scene.H)return false;
            int i=v*scene.W+u;
            return scene.Height[i]==z && scene.Water?.Receiver(i)==true;
        }
        // Continue the adjacent water tile at its native phase.
        // The floor underlay leaves the dock equipment on its own mesh.
        if(scene.Frame.World.RoomTiles.Count!=0 && Wet(x,y-16))
            return Sample(scene,-1,null,x,y-16);
        for(int d=32;d<=64;d+=16)
        {
            if(Wet(x-d,y))return Rgb(scene.Frame,y*scene.W+x-d);
            if(Wet(x+d,y))return Rgb(scene.Frame,y*scene.W+x+d);
            if(Wet(x,y-d))return Rgb(scene.Frame,(y-d)*scene.W+x);
            if(Wet(x,y+d))return Rgb(scene.Frame,(y+d)*scene.W+x);
        }
        return Shoreline.WaterColor;
    }
    // Preserve the painted colours on level ground. A soft key light
    // separates differently facing walls without drawing contours.
    public static Vector3 Tint(uint color,Vector3 n)
    {
        var rgb=new Vector3(color&255,(color>>8)&255,(color>>16)&255);
        float light=Math.Clamp(.72f-.24f*n.X+.17f*n.Y+.28f*n.Z,.47f,1.08f);
        return Vector3.Min(new Vector3(255),rgb*light+new Vector3(MathF.Max(0,light-1)*32));
    }
    // A side wall is edge-on in the game's view. Fold a narrow strip
    // of the facade around that corner instead of stretching one column.
    public static Vector2 Wall(Proxy p,Vector3 point,Vector3 normal,float level,float corner=-1)
    {
        // Only the facade was painted. Continue a strip of the siding
        // onto unseen walls, keeping the door, signs and glass on the front.
        (float Left,float Right,float Top,float Bottom) siding=p.Art.Design switch
        {
            Design.MapSaloon=>(.36f,.42f,.61f,.94f),
            Design.MapMarket=>(.108f,.153f,.53f,.93f),
            Design.MapTheater=>(.024f,.068f,.61f,.96f),
            Design.MapSwampHut=>(.06f,.13f,.65f,.84f),
            Design.MapPamHouse=>(.14f,.19f,.76f,.93f),
            Design.MapRuinedMarket=>(.12f,.17f,.55f,.91f),
            Design.MapFishShop=>(.16f,.20f,.61f,.90f),
            Design.MapClinicShops=>(.63f,.68f,.56f,.89f),
            Design.MapCommunityHall=>(.15f,.20f,.55f,.91f),
            Design.MapOasis=>(.10f,.18f,.60f,.93f),
            Design.MapSamHouse=>(.11f,.18f,.77f,.93f),
            Design.MapHaleyHouse=>(.59f,.65f,.63f,.80f),
            Design.MapAlexHouse=>(.84f,.89f,.79f,.95f),
            Design.MapMayorHouse=>(.79f,.83f,.62f,.82f),
            Design.MapMuseum=>(.87f,.91f,.59f,.88f),
            Design.MapBlacksmith=>(.15f,.29f,.54f,.71f),
            Design.MapTrailer=>(.59f,.66f,.56f,.83f),
            Design.MapBeachCabin=>(.08f,.14f,.61f,.92f),
            Design.MapLeahAnnex=>(.10f,.23f,.66f,.91f),
            Design.MapIslandRuins=>(.11f,.24f,.58f,.79f),
            Design.MapIslandCabin=>(.29f,.38f,.61f,.77f),
            Design.MapRanchWing=>(.03f,.08f,.66f,.89f),
            Design.MapRanchStable=>(.15f,.19f,.51f,.80f),
            Design.MapWizardTower=>(.17f,.23f,.56f,.83f),
            Design.MapLeahCabin=>(.07f,.14f,.58f,.84f),
            Design.MapCarpenter or Design.MapCarpenterGarage=>(.64f,.71f,.80f,.95f),
            Design.MapAdventureGuild=>(.34f,.40f,.69f,.89f),
            Design.MapSpa=>(.79f,.85f,.78f,.93f),
            _=>default
        };
        if(siding.Right>0 && point.Z-level<p.Art.Height*.54f)
        {
            float run=normal.Y<-.99f?point.X-p.Art.X:p.Front+level-point.Y;
            float width=p.Width*(siding.Right-siding.Left);
            float t=MathF.Abs(run)%(2*width);
            float u=p.Art.X+p.Width*siding.Left+MathF.Min(t,2*width-t);
            float row=Math.Clamp(p.Front+level-point.Z,p.Art.Y+p.Art.Height*siding.Top,
                p.Art.Y+p.Art.Height*siding.Bottom);
            return new(u,row);
        }
        if(corner>=0)
        {
            // Wrap paint from this part's own facade. Reaching across
            // the sprite edge gave tall chimneys a stripe of porch wood.
            float front=p.Front+level-corner;
            float distance=MathF.Abs(front-point.Y)%16;
            float u=point.X-normal.X*Math.Clamp(MathF.Min(distance,16-distance),.5f,7.5f);
            return new(Math.Clamp(u,p.Art.X+.5f,p.Art.X+p.Width-.5f),front-point.Z);
        }
        float x=point.X;
        if(p.Art.Design==Design.Greenhouse && normal.Y<-.99f)
        {
            // The front door has no rear counterpart. Continue the two
            // flanking window bays through its footprint on the back wall.
            float u=(x-p.Art.X)*112/p.Width;
            float z=point.Z-level;
            if(z>=29 && z<61 && u>=32 && u<80)
                return new(p.Art.X+35+(u-32)*.875f,p.Art.Y+5+(61-z)*1.25f);
            if(u>=32 && u<80)
            {
                float panel=16+(u-32)%16;
                x=p.Art.X+(u<56?panel:112-panel)*p.Width/112;
            }
        }
        if(MathF.Abs(normal.X)>.99f)
        {
            float width=MathF.Max(1,MathF.Min(p.Width*.32f,12));
            float t=MathF.Abs(p.Front+level-point.Y)%(2*width);
            float inset=MathF.Min(t,2*width-t);
            x=p.Art.X+(normal.X<0?inset:p.Width-inset);
        }
        return new(x,p.Front+level-point.Z);
    }
    internal static Vector2 WellRoofPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        // The art camera sees the near shingles. The same rows wrap onto
        // the reconstructed far slope without repeating the ridge texel.
        if(normal.Y>=-.25f || normal.Z<=.45f || point.Z-level<proxy.Art.Height*.60f)return uv;
        float center=proxy.Front+level-Builder.WellCenter*proxy.Depth/34f;
        return ArtCamera.Project(point with {Y=2*center-point.Y});
    }

    internal static Vector2 GoldClockPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        bool side=MathF.Abs(normal.X)>.66f && normal.Y<.45f;
        if(!side && normal.Y>=-.28f)return uv;
        float z=point.Z-level,d=proxy.Front+level-point.Y,x=point.X-proxy.Art.X;
        float along=side?d:x;
        Vector2 At(float u,float v)=>new(proxy.Art.X+u,proxy.Art.Y+v);
        // The wing edges repeat the plinth's own border. Plain gold from
        // the cap wraps around the case. Keep the numbers and gems forward.
        if(z<=7.6f)return At(5+along%37,Math.Clamp(79-z,72,78));
        if(d<8 && z>22 && z<52)return At(8+along%3,31+z%12);
        return At(15+along%17,3+z%13);
    }

    internal static Vector2 ObeliskCrown(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float z=point.Z-level,d=proxy.Front+level-point.Y;
        if(normal.Z>.99f && MathF.Abs(z-Builder.ObeliskFloor)<.02f)
        {
            // The front lip hides a short strip of the floor at the game
            // angle. Continue the exposed pattern into that strip.
            float x=(point.X-proxy.Art.X-Builder.ObeliskWidth*.5f)/Builder.ObeliskInnerWidth;
            float near=Builder.ObeliskBowlDepth-Builder.ObeliskInnerDepth*MathF.Sqrt(Math.Max(0,1-x*x));
            float visible=near+Builder.ObeliskLip-Builder.ObeliskFloor+.35f;
            return d<visible?uv with {Y=uv.Y-(visible-d)}:uv;
        }
        // Reuse the exposed inner wall on the back of the front lip.
        // Keep the spiral on the flat floor in all views.
        if(d<Builder.ObeliskBowlDepth && normal.Y<-.14f && normal.Z is >.1f and <.98f && z>=Builder.ObeliskFloor-.02f)
            return uv with {Y=uv.Y-2*(Builder.ObeliskBowlDepth-d)};
        return uv;
    }

    internal static uint ObeliskBack(Scene scene,int owner,Vector3 point,Vector3 normal,float level)
    {
        var proxy=scene.Proxies[owner];
        float d=proxy.Front+level-point.Y,x=point.X-proxy.Art.X;
        if(MathF.Abs(normal.Z)>.01f)return 0;
        int last=Builder.ObeliskWidth-1;
        float z=point.Z-level;
        uint Ink(int column)
        {
            int y=(int)Math.Clamp(Builder.ObeliskHeight-z-Builder.ObeliskToe(column),0,Builder.ObeliskHeight-1);
            return Sample(scene,owner,null,proxy.Art.X+column,proxy.Art.Y+y);
        }
        if(d<=Builder.ObeliskMiddle)
        {
            // Leave the one-pixel outline in the original projection.
            // A turned side starts just inside that painted border.
            return x<2?Ink(2):x>last-1?Ink(last-2):0;
        }
        // Continue the side colors at the same world height, using
        // adjacent texels to keep transitions around the cylinder even.
        float depth=Math.Clamp((d-Builder.ObeliskMiddle)/(Builder.ObeliskDepth-Builder.ObeliskMiddle),0,1);
        float left=2+depth*5.75f,right=last-left;
        static uint Blend(uint a,uint b,float ratio)
        {
            int Channel(int shift)=>(int)MathF.Round((a>>shift&255)*(1-ratio)+(b>>shift&255)*ratio);
            return 0xff000000u | (uint)(Channel(0)|Channel(8)<<8|Channel(16)<<16);
        }
        uint Interpolate(float u)
        {
            int i=(int)u;
            return Blend(Ink(i),Ink(i+1),u-i);
        }
        float mix=Math.Clamp((x/proxy.Width-.31f)/.38f,0,1);
        if(mix==0)return Interpolate(left);
        if(mix==1)return Interpolate(right);
        return Blend(Interpolate(left),Interpolate(right),mix);
    }

    internal static Vector2 HutPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float x=point.X-proxy.Art.X,d=proxy.Front+level-point.Y,z=point.Z-level;
        bool side=MathF.Abs(normal.X)>.53f && normal.Y<.56f;
        bool hidden=side || normal.Y<-.22f;
        if(!hidden)return uv;
        if(z<21.05f && normal.Z>-.6f)
        {
            // Continue the native bark onto the hidden sides. The dark
            // arched entry and the winter gate stay on the front.
            float course=side?d:x;
            float u=5+course%10;
            return new(proxy.Art.X+u,proxy.Art.Y+Math.Clamp(62-z,44,58));
        }
        if(z>40 && x is >19 and <30 && d is >15 and <23)return uv;
        // Fold the leaf colours from the same season across the far
        // slope. The small woody crown must not stretch into a stripe.
        float leaf=(x+d*.42f)%28;
        return new(proxy.Art.X+10+leaf,proxy.Art.Y+Math.Clamp(18+(39-z)*.73f,15,35));
    }

    internal static Vector2 HutchPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float x=point.X-proxy.Art.X,d=proxy.Front+level-point.Y,z=point.Z-level;
        Vector2 At(float u,float v)=>new(proxy.Art.X+u,proxy.Art.Y+v);
        float center=x<56?8:104;
        bool tank=MathF.Abs(x-center)<7.75f && d<8.5f && z<29;
        if(tank && (normal.Y<.2f || normal.Z<-.5f))
        {
            // Only the two real cylinders get the glass paint. Borrow a
            // front strip at the same height for the side turned away.
            float u=center+Math.Clamp(x-center,-4.5f,4.5f);
            return At(u,Math.Clamp(110.5f-z,80,109));
        }
        bool hidden=normal.Y<-.25f || (MathF.Abs(normal.X)>.62f && normal.Y<.35f);
        if(hidden && z is >=39 and <=50 && d<=14 && x is >=47 and <=65)
            return At(18+x%21,54+z%7);
        if(normal.Y<-.25f && z>=38)
        {
            // Both crowns have their own grey stone courses in the atlas.
            // Sample the appropriate course at the same height.
            if(d>=55)return At(x,Math.Clamp(50-z,0,17));
            if(d is >=13 and <=20 && x is >=44 and <=68)
                return At(x,Math.Clamp(96-z,42,57));
        }
        if(z<43 && d>=9 && hidden)
        {
            // Side and rear courses use plain stone. The door, plaque,
            // bars and luminous tanks are all on the original front.
            float along=MathF.Abs(normal.X)>.62f?d:x;
            return At(16+along%25,94+((int)MathF.Floor(112-z)&15));
        }
        return uv;
    }

    internal static Vector2 StablePaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float z=point.Z-level,d=proxy.Front+level-point.Y;
        // The painted columns end on the sill at row 77. Continue
        // their own stock down to the deck beneath the forward eave.
        float postX=point.X-proxy.Art.X;
        if(d is >=0 and <=5 && z>2 && (postX is >=1 and <=9 or >=57 and <=63))
            return new(proxy.Art.X+Math.Clamp(postX,postX<32?2:57,postX<32?7:61),
                proxy.Art.Y+Math.Clamp(79.5f-z,postX<32?46:34,76));
        if(normal.Y<-.5f && d is >=28 and <=30 && z>2 && z<61)
        {
            // The rear wall has the same board spacing and open frame.
            // Use material from the other face at the same physical height.
            float row=68-z;
            float x=point.X-proxy.Art.X;
            if(x is >=37 and <50 && row is >=35 and <47)return new(uv.X,proxy.Art.Y+row);
            return new(proxy.Art.X+16+x%20,proxy.Art.Y+47+row%13);
        }
        return uv;
    }

    internal static Vector2 MillPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        if(normal.Y>=-.25f)return uv;
        float x=point.X-proxy.Art.X;
        float z=point.Z-level;
        Vector2 At(float col,float row)=>new(proxy.Art.X+col,proxy.Art.Y+row);
        // Wrap the visible shingles around the tapered roof. On the back
        // wall and crown use plain boards so the front recess and hub
        // don't appear on the opposite side.
        if(z>=49 && z<=89 && x<47)
            return At(x,128-z-(2.5f+4.5f*(z-49)/40));
        if(z>89)return At(17+MathF.Abs(x-24)%4,Math.Clamp(121-z,1,21));
        if(x>=48 || z<5 || z>44)return uv;
        return At(9+x%6,Math.Clamp(124-z,81,118));
    }

    internal static Vector2 TheaterPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float x=point.X-proxy.Art.X,z=point.Z-level,d=proxy.Front+level-point.Y;
        Vector2 At(float u,float v)=>new(proxy.Art.X+u,proxy.Art.Y+v);
        // The native image paints the glass highlights, bulbs and lettering
        // on the viewer-facing faces. Use their adjoining unmarked material
        // on the newly exposed rims and back panels.
        if(proxy.Art.Design==Design.MapTheaterSign)
            return normal.Y<.5f && z>28?At(3+(x%4)*.5f,10+d%5):uv;
        if(proxy.Art.Design==Design.MapLimousine)
        {
            if(normal.Y<-.45f && normal.Z<.60f)return At(24+x%14,40+d%9);
            if(MathF.Abs(normal.X)>.55f && normal.Z<.45f && z>6 && d>10)
                return At(z>17?15:8,Math.Clamp(111-d,24,100));
            return uv;
        }
        if(normal.Z>.90f && z is >=73 and <=82)
            return At(176+x%9,18+d%20);
        if(x is >=93 and <=174 && d is >=26 and <=33 && z>81 && normal.Y<.35f)
            return At(x<136?109:149,Math.Clamp(133-z,29,39));
        if(x is >=13 and <=67 && d is >=18 and <=50 && z>82 && normal.Y<.15f)
            return At(20+MathF.Abs(d-33)*.6f,Math.Clamp(103-z*.68f,24,55));
        if(x is >=76 and <=181 && d is >=4 and <=11 && z>66 && normal.Y<.35f)
            return At(93+(x%5)*.5f,z>97?57:89);
        return uv;
    }

    // Extend the material on newly exposed panels using paint from the
    // matching part of the original sprite.
    internal static Vector2 TransportWall(Proxy proxy,Vector3 point,Vector3 normal,float level)
    {
        var sprite=proxy.Art;
        float z=point.Z-level,x=point.X-sprite.X,d=proxy.Front+level-point.Y;
        float row=sprite.Height-z;
        switch(sprite.Design)
        {
            case Design.MapWreck:
                return IslandArt.WreckPaint(proxy,point,level);
            case var model when MarketArt.IsBoat(model):
                return MarketArt.HiddenPaint(proxy,point,level);
            case Design.Bus:
                if(z<7)return ArtCamera.Project(point);
                if(z>=43)return new(sprite.X+65,sprite.Y+15);
                if(MathF.Abs(normal.X)>.40f)
                {
                    // Window paint wraps over the driver end. The
                    // opposite cap uses the tail panel below the rear window.
                    x=normal.X<0?3+Math.Clamp(d*.45f,1,8):
                        z>20 && z<40?119+Math.Clamp(d*.28f,0,4):126;
                }
                else if(x<32)x=32+Math.Clamp((x-14)%16,0,15);
                row=Math.Clamp(row,18,57);
                break;
            case Design.IslandBoat:
                if(z>70)return ArtCamera.Project(point);
                if(d is >=36 and <=78 && z>=16 && MathF.Abs(x-48)<32)
                {
                    // Cabin side and rear are timber from below the
                    // forward-facing glass, without its window seam.
                    x=27+MathF.Abs(x+d)%40;
                    row=145+MathF.Abs(z)%8;
                }
                else if(z<16)
                {
                    x=34+MathF.Abs(x+d)%28;
                    row=Math.Clamp(186-z,169,185);
                }
                else return ArtCamera.Project(point);
                break;
            case Design.TunnelBoat:
                if(z>51)return ArtCamera.Project(point);
                if(z>=16 && x is >60 and <129)
                {
                    x=78+MathF.Abs(x+d)%10;
                    row=62+MathF.Abs(z)%9;
                }
                else if(z<16)
                {
                    x=64+MathF.Abs(x+d)%26;
                    row=108-z*.65f;
                }
                else return ArtCamera.Project(point);
                break;
            case Design.ParrotStation:
                if(z>=33)return ArtCamera.Project(point);
                x=10+MathF.Abs(x+d)%4;
                row=Math.Clamp(row,38,58);
                break;
            default:
                return ArtCamera.Project(point);
        }
        return new(sprite.X+x,sprite.Y+row);
    }

    // A fully visible atlas tile has one rendered value per source
    // color. Reject mixed colors left by foreground art and shadows.
    internal static void ObserveRockColors(ReadOnlySpan<uint> source,ReadOnlySpan<uint> rendered,
        Dictionary<uint,uint> palette)
    {
        var colors=new Dictionary<uint,uint>();
        for(int i=0;i<source.Length;i++)
        {
            uint ink=rendered[i];
            if((colors.TryGetValue(source[i],out uint prior) || palette.TryGetValue(source[i],out prior)) &&
                ink!=prior)return;
            colors[source[i]]=ink;
        }
        if(colors.Values.Distinct().Count()<3)return;
        foreach(var (key,ink) in colors)palette[key]=ink;
    }

    // Exposed cliff sides are edge-on in the art camera. Map a whole
    // stone course along the side in world units. Its normals follow the
    // same texels, including at the seam where the course repeats.
    public static (uint Ink,Vector3 Normal) RockSide(uint[] rock,Vector3 point,Vector3 normal,uint[]? paint=null)
    {
        var tangent=MathF.Abs(normal.X)>.5f?Vector3.UnitY:Vector3.UnitX;
        int u=(int)MathF.Floor(Vector3.Dot(point,tangent));
        int v=31-(int)MathF.Floor(point.Z);
        uint Pixel(int x,int y)=>rock[(x&15)+16*(y&31)];
        static float Tone(uint color)=>
            ((color&255)+2*(color>>8&255)+(color>>16&255))*(1f/1020);
        float dy=Tone(Pixel(u-1,v))-Tone(Pixel(u+1,v));
        float dz=Tone(Pixel(u,v+1))-Tone(Pixel(u,v-1));
        return ((paint??rock)[(u&15)+16*(v&31)],Vector3.Normalize(normal+dy*tangent+dz*Vector3.UnitZ));
    }

    public static uint Sample(Scene scene,int owner,Cutout? sheet,int x,int y)
    {
        var f=scene.Frame;
        if(owner>=0 && IndoorWall.Model(f.Sprites[owner].Design))
        {
            if(scene.RoomPaint?.Face(owner,x,y) is uint coat && coat!=0)return coat;
            if(f.World.Paint.TryGetValue(owner,out var wall))
            {
                if(wall.Pixel(x,y) is uint ink && ink!=0)return ink;
                if(f.World.RoomParts.TryGetValue(owner,out var panel) && panel.Fold!=null &&
                    RoomFinishes.Reveal(wall,x,y) is uint rim && rim!=0)return rim;
            }
            if((uint)x<scene.W && (uint)y<scene.H && f.Owner[y*scene.W+x]==owner)
                return Rgb(f,y*scene.W+x);
            return 0xff808080u;
        }
        if(sheet!=null)
        {
            uint rgba=sheet.Pixel(x,y);
            if(rgba!=0)return rgba;
        }
        int w=scene.W,h=scene.H;
        // A complete object may extend past this capture. Sample the
        // uncut frame before clamping to an unrelated border texel.
        if(owner>=0 && ((uint)x>=w || (uint)y>=h) && f.World.Objects.TryGetValue(owner,out var body) &&
            body.Paint.Pixel(x,y) is uint source && source!=0)return source;
        x=Math.Clamp(x,0,w-1);y=Math.Clamp(y,0,h-1);
        int i=y*w+x;
        if(owner<0 && sheet==null &&
            (f.World.Jungle?[i]==JunglePaint.Matte || f.World.RoomTrim.Count>0) &&
            f.Underlay?[i] is uint floorInk && floorInk!=0)
            return floorInk;
        if(sheet!=null || owner==f.Owner[i])return Rgb(f,i);
        // The same shelf can be covered by several overlapping pieces
        // at one height. Whichever triangle wins, the ground art is the
        // same. Do not search a neighbouring row for its colour.
        if(owner>=0 && f.Sprites[owner].Kind==Kind.Ledge && (uint)f.Owner[i]<f.Sprites.Length &&
            f.Sprites[f.Owner[i]].Kind==Kind.Ledge && f.Sprites[owner].Level==f.Sprites[f.Owner[i]].Level)
            return Rgb(f,i);
        if(owner>=0 && f.World.Paint.TryGetValue(owner,out var atlas) && atlas.Pixel(x,y) is uint color && color!=0)
            return color;
        if(owner>=0 && scene.Proxies[owner].Form is Form.Plateau or Form.Cliff &&
            f.Underlay?[i] is uint bank && bank!=0)return bank;
        if(owner<0)
        {
            if(GorgeBridge.Model(f.Sprites[f.Owner[i]].Design))
            {
                // Tile paint hidden by the boards borrows the visible
                // gorge floor with the same native exposure and season.
                int u=GorgeBridge.BedPaintX-f.Area.X+(x&15);
                int v=GorgeBridge.BedPaintY-f.Area.Y+(y&15);
                if((uint)u<w && (uint)v<h)return Rgb(f,v*w+u);
            }
            if(scene.Proxies[f.Owner[i]].Form==Form.Plane || f.Sprites[f.Owner[i]].Kind==Kind.Ridge)return Rgb(f,i);
            if(f.Underlay?[i] is uint ground && ground!=0)return ground;
            // Orbit can reveal the floor behind a prop. A capture
            // carries its underlay, while the static reader also has
            // the original level-zero stamp at the same map pixel.
            if(f.TerrainSprites is { } map)
            {
                int u=x+f.Area.X,v=y+f.Area.Y;
                if(map.BackFloor(u/16,v/16) is { } soil &&
                    soil.Color((v&15)*16+(u&15)) is uint c && c>>24==255)return c;
            }
            if(f.Sprites[f.Owner[i]].Design==Design.MapTownFountain && f.Underlay is { } floor)
            {
                // The basin's painted water replaces its Back tiles.
                // Extend the neighboring dirt beneath that small gap.
                for(int step=8;step<=32;step*=2)
                {
                    if(x>=step && floor[i-step]!=0)return floor[i-step];
                    if(x+step<w && floor[i+step]!=0)return floor[i+step];
                    if(y>=step && floor[i-step*w]!=0)return floor[i-step*w];
                    if(y+step<h && floor[i+step*w]!=0)return floor[i+step*w];
                }
            }
            // Far-side gaps in the mine open into the unlit cave.
            return f.World.MineWallPaint!=null?0xff0b0809u:0xff53776cu;
        }
        // A previously hidden face has no unique source texels. Extend
        // only this object's own paint, never the sky or another sprite.
        for(int step=1;step<=32;step*=2)
        {
            if(x>=step && f.Owner[i-step]==owner)return Rgb(f,i-step);
            if(x+step<w && f.Owner[i+step]==owner)return Rgb(f,i+step);
            if(y>=step && f.Owner[i-step*w]==owner)return Rgb(f,i-step*w);
            if(y+step<h && f.Owner[i+step*w]==owner)return Rgb(f,i+step*w);
        }
        return 0xff647a91;
    }
}
