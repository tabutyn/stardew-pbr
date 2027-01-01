using System.Numerics;
using static System.MathF;
using static StardewPBR.Surface;

namespace StardewPBR;

internal sealed record Frame(int Width, int Height, byte[] Rgb, int[] Owner,
    Sprite[] Sprites, Vector2[] Torches,Cutout[]? Trees=null,TileInfo[]? Tiles=null,MapWindow Area=default,
    bool PlumbBanks=false,uint[]? Underlay=null)
{
    // Inferred vertical distance between adjacent walkable terraces.
    public int TerraceRise { get; init; }=WalkLevels.Rise;
    internal IReadOnlyDictionary<int,SpriteOrigin>? ReviewSources {get;init;}
    internal byte[]? TurfHeights {get;init;}
    internal bool FixedTerraces {get;init;}
    internal WaterSurface.Bed[]? ShoreReference {get;init;}
    internal TerrainSpriteMap? TerrainSprites {get;init;}
    internal bool Indoors {get;init;}
    // Partial captures may carry detached ridge sprites instead of a landscape.
    internal bool DetachedCliffs {get;init;}
    public Reconstruction Reconstruction { get; init; }
    public WorldGeometry World { get; init; }=new();
    public Cutout[] Railings { get; init; }=Array.Empty<Cutout>();
    public SpriteProfiles? Profiles { get; init; }
    public SuspensionSpan[] Suspensions {get;init;}=Array.Empty<SuspensionSpan>();
}

// The silhouette belongs to the complete sprite, even if an overlapping
// foreground tree hides some of its pixels in the final colour buffer.
internal sealed class Cutout
{
    public readonly int X,Y;
    public readonly int Width,Height,OffsetX,OffsetY;
    // The camera and the surface atlas can visit the same poses in different
    // orders. Keep the token with the pose, including snapshots. The shader
    // only compares tokens within one voxel and FP32 holds 24 integer bits.
    static int nextPose;
    internal readonly int PoseKey=1+(System.Threading.Interlocked.Increment(ref nextPose)&0xffffff);
    internal int SourceTexel(int x,int y)=>(Y-y-1)*Width+x-Left;
    public int Lift {get;internal set;}
    readonly byte[] alpha;
    uint[]? color;
    public bool IsFarmer {get;set;}
    internal bool IsHeldTool {get;set;}
    internal bool IsCarried {get;init;}
    internal GateBody? Gate;
    internal FenceStamp? RailArt;
    internal ActorVolume? Volume {get;set;}
    internal bool CliffRoot;
    internal bool Flame;
    internal Vector3 ShadowTransmission;
    public int AnchorX {get;set;}
    public int AnchorY {get;set;}
    // Source identity follows the posed cutout, even after it moves
    // off the tile where it was spawned.
    internal string? ReviewId,ReviewAsset;
    internal int ProxyOwner {get;set;}=-1;
    internal bool TerrainRoot {get;set;}
    internal bool RootFrame {get;init;}
    internal bool CompleteArt {get;init;}
    internal bool OrchardFruit;
    internal GroundAccent Accent;
    internal WildTreeProfile WildTree;
    internal OrchardStyle Orchard;
    // A fruit sheet sits in front of its crown but uses the root's ground.
    internal int? PanelY;
    internal (int X,int Y)? SupportAnchor {get;set;}
    internal void SeatHooves(int jump)
    {
        // Sample the terrain at the animal's collision footprint but
        // project the silhouette from its lowest painted hoof.
        SupportAnchor=(AnchorX,AnchorY);
        AnchorY=Y+Math.Max(0,jump);
    }
    internal int PlaneY=>PanelY??AnchorY;
    internal Cutout Snapshot()=>(Cutout)MemberwiseClone();
    public void Paint(int x,int y,uint rgba)
    {
        Paint(x,y);
        if(!Covers(x,y))return;
        color??=new uint[alpha.Length];
        color[(Y-y-1)*Width+x-X+Width/2]=rgba;
    }
    public uint Pixel(int x,int y)=>color!=null && Covers(x,y)?color[(Y-y-1)*Width+x-X+Width/2]:0;
    internal Material MaterialAt(int x,int y)=>SurfaceFinish(Pixel(x,y),Prop?.MetalAt(x-Left,Y-y)==true);
    internal Material SurfaceFinish(uint ink,bool metal)=>MachinePaint.Matte(Prop?.Design??Design.None)
        ?new Material(0,.97f):Scene.ReviewMaterial(Prop?.Kind??Kind.Farmer,ink,metal);
    public int Top {get;private set;}
    internal int Left=>X-Width/2;
    internal ReadOnlySpan<byte> Silhouette=>alpha.AsSpan(0,Width*Top);
    internal PropShape? Prop {get;}
    readonly bool shared;
    // Place an immutable icon at a machine without copying its texels
    // or changing the anchor of another machine using the same art.
    internal Cutout PlaceIcon(int x,int bottom,int anchor)=>
        new(this,x-X,bottom-Y,null){AnchorY=anchor};

    internal Cutout(Cutout art,int left,int top,PropShape? prop)
    {
        AnchorX=X=left+art.X;
        AnchorY=Y=top+art.Y;
        Width=art.Width;Height=art.Height;Top=art.Top;
        alpha=art.alpha;color=art.color;shared=true;
        Prop=prop;ReviewId=art.ReviewId;ReviewAsset=art.ReviewAsset;
    }

    // Call only for covered texels. Resources and moving bodies share the
    // same art-camera projection while supplying their own local surfaces.
    int SurfaceIndex(int x,int y)=>(y-Y+Height)*Width+x-Left;
    // The farmer's paint can sit between texels. Keep the indexed mesh,
    // orbit view and lighting receivers on the same quarter-pixel phase.
    internal Vector3 BodyOffset=>Volume==null?default:new(OffsetX*.25f,OffsetY*.25f,0);
    public float LocalHeight(int x,int y)=>
        RailArt!=null?RailArt.Depth[SurfaceIndex(x,y)]:
        Gate?.Height(x,y,out _)??(Prop?.Height(x-Left,y-Y+Height)+(AnchorY-Y))??(AnchorY-y-.5f+(Volume is { } body?body.DepthAt(x,y)+body.ShiftAt(x,y):0));
    internal Vector3 ShadingNormal(int x,int y,Reconstruction camera,Vector3 face)
    {
        if(Prop?.HasRelief!=true || face.Y+face.Z<=.001f || !Covers(x,y))return face;
        int u=x-Left,v=y-Y+Height;
        if(Vector3.Dot(face,Prop.Normal(u,v))<.995f)return face;
        return Prop.Detail(u,v,face,camera);
    }
    public Vector3 LocalNormal(int x,int y)
    {
        if(RailArt!=null)return RailArt.Normal(SurfaceIndex(x,y));
        if(Gate is { } gate){gate.Height(x,y,out var normal);return normal;}
        return Prop?.Normal(x-Left,y-Y+Height)??Volume?.NormalAt(x,y)??Vector3.UnitY;
    }
    public Cutout(int x,int y,int width=64,int height=112,int lift=0,int dx=0,int dy=0)
    {
        X=x;Y=y;AnchorX=x;AnchorY=y;Width=width;Height=height;Lift=lift;
        OffsetX=dx;OffsetY=dy;
        alpha=new byte[width*height];
    }
    public void Paint(int x,int y)
    {
        if(shared)throw new InvalidOperationException("Shared item textures are immutable.");
        int u=x-X+Width/2,v=Y-y-1;
        if((uint)u>=Width || (uint)v>=Height)return;
        alpha[v*Width+u]=1;
        Top=Math.Max(Top,v+1);
    }
    public bool Covers(int x,int y)
    {
        int u=x-X+Width/2,v=Y-y-1;
        return (uint)u<Width && (uint)v<Top && alpha[v*Width+u]!=0;
    }
    // Horizontal spans keep the true holes between leaves in oblique views.
    public IEnumerable<(int Left,int Right,int Z)> Rows()
    {
        for(int v=0;v<Top;v++)
        for(int u=0;u<Width;)
        {
            if(alpha[v*Width+u]==0){u++;continue;}
            int start=u;
            while(u<Width && alpha[v*Width+u]!=0)u++;
            yield return (X-Width/2+start,X-Width/2+u,v);
        }
    }
    // The sheet stands in the world X/Z plane. Its horizontal axis stays
    // fixed. Project each row away from the emitter, anchored at the feet.
    // A bounded shear avoids infinite projections above a low point light.
    // Forward mapping stays defined when the whole sheet is edge-on.
    public void Project(float[] buffer,int w,int h,float lightX,float lightY,float altitude,float radius,float softness,
        PropShape.Shadows? stamps=null,bool directional=false)
    {
        if(altitude<=Lift)return;
        // The same hinge can have several sprite centres. Its shadow
        // must remain stable when the gate enters or leaves the viewport.
        float dx=(Gate!=null?AnchorX:X)-lightX,dy=AnchorY+Lift-lightY,dist=Sqrt(dx*dx+dy*dy);
        if(Top==0 || dist>=radius)return;
        float scale=1/Max(1,Max(altitude,dist*(Gate!=null?.65f:Max(.65f,Top/82f))));
        float sx=dx*scale,sy=dy*scale;
        if(Gate!=null)
        {
            Gate.Project(buffer,w,h,sx,sy,softness*scale*.16f,
                directional?null:new Vector3(lightX+.5f,lightY+.5f,altitude));
            return;
        }
        if(Prop!=null)
        {
            float edge=softness*scale*.16f;
            int rise=AnchorY-Y,top=AnchorY-Prop.RearDepth;
            if(rise!=0 || stamps==null || !stamps.TryCast(Prop,buffer,h,Left,top,sx,sy,edge))
                Prop.Project(buffer,w,h,Left,top,sx,sy,edge,rise);
            return;
        }
        if(IsHeldTool && Volume!=null)
        {
            Volume.ProjectTool(this,buffer,w,h,sx,sy);
            return;
        }
        int samples=Math.Max(1,(int)Ceiling(Max(Abs(sx),Abs(sy))));
        int origin=X-Width/2;
        for(int v=0;v<Top;v++)
        {
            float amount=(.97f-.16f*v/Top);
            float blur=Min(1,softness*v*scale*.33f);
            for(int j=0;j<samples;j++)
            {
                float z=Lift+v+(j+.5f)/samples;
                float rise=z+AnchorY-Y;
                int baseRow=AnchorY+Lift+(int)Floor(rise*sy);
                int baseLeft=origin+(int)Floor(rise*sx+.5f);
                bool hooves=v<7 && Volume?.OffsetFeet==true;
                if(!hooves && (uint)baseRow>=h)continue;
                int start=hooves?0:Math.Max(0,-baseLeft),end=hooves?Width:Math.Min(Width,w-baseLeft);
                for(int u=start;u<end;u++)
                {
                    if(alpha[v*Width+u]==0)continue;
                    int row=baseRow,left=baseLeft;
                    if(hooves)
                    {
                        float shift=Volume!.ShiftAt(origin+u,Y-v-1);
                        row=AnchorY+Lift+(int)Floor(shift+(rise+shift)*sy);
                        left=origin+(int)Floor((rise+shift)*sx+.5f);
                        if((uint)row>=h || (uint)(left+u)>=w)continue;
                    }
                    int i=row*w+left+u;
                    buffer[i]=Max(buffer[i],amount);
                    if(Volume is { } body)
                    {
                        // The classically projected sample is the centre of
                        // the actor. Project the body along the same capped
                        // shear, including the space between front and back.
                        float depth=body.DepthAt(origin+u,Y-v-1);
                        float spreadX=sx*depth,spreadY=(1+sy)*depth;
                        int width=(int)Floor(Max(Abs(spreadX),Abs(spreadY))+.5f);
                        for(int k=1;k<=width;k++)
                        {
                            float t=(float)k/width;
                            int cx=(int)Round(t*spreadX),cy=(int)Round(t*spreadY);
                            int x=left+u;
                            if((uint)(x+cx)<w && (uint)(row+cy)<h)
                            {
                                int a=i+cx+cy*w;
                                buffer[a]=Max(buffer[a],amount);
                            }
                            if((uint)(x-cx)<w && (uint)(row-cy)<h)
                            {
                                int b=i-cx-cy*w;
                                buffer[b]=Max(buffer[b],amount);
                            }
                        }
                    }
                    if(blur<=.01f)continue;
                    float edge=amount*blur*.46f;
                    if(left+u>0)buffer[i-1]=Max(buffer[i-1],edge);
                    if(left+u+1<w)buffer[i+1]=Max(buffer[i+1],edge);
                    // At grazing incidence keep contact one source pixel wide.
                    edge*=Min(1,Abs(sy)*3);
                    if(row>0)buffer[i-w]=Max(buffer[i-w],edge);
                    if(row<h-1)buffer[i+w]=Max(buffer[i+w],edge);
                }
            }
        }
    }
}

// One texel per pixel of source artwork. World y = screen y + elevation.
internal sealed class Scene
{
    public readonly Frame Frame;
    internal readonly RoomFinishes? RoomPaint;
    internal volatile Emitter[]? LiveEmitters;
    internal readonly Emitter[] WallLights=Array.Empty<Emitter>();
    internal readonly int WallHeight,CeilingHeight;
    internal int PanelHeight=>CeilingHeight-CeilingPanel.Drop;
    internal IEnumerable<Emitter> FixedLights=>WallLights.Concat(Frame.World.Panels(RenderSettings.Current.Ceiling).SelectMany(
        panel=>CeilingPanel.Samples(panel,RenderSettings.Current.Ceiling,PanelHeight)));
    internal readonly WorldRenderer World;
    public readonly Terrain? Terrain;
    public readonly Reflections? Water;
    internal readonly ShorePaint? ShoreLayers;
    public readonly FenceGeometry Fences;
    public Cutout[] Signs {get; internal set;}
    readonly IReadOnlyDictionary<int,Cutout> sceneSigns;
    // An upright sheet occupies one Y coordinate with sparse X/Z coverage.
    // Keep an index for rays hitting vertical faces and newly revealed ground.
    readonly Dictionary<int,List<(Cutout Sheet,float Level)>> panels=new();
    readonly bool[] thin;
    readonly Dictionary<int,(int Owner,float Bottom)> overhangs=new();
    readonly Dictionary<int,(int Owner,ShadowGap Gap)> openings=new();
    internal void OpenTerrainBelow(int i,float bottom)
    {
        if(BlockerOwner[i]==StardewPBR.Terrain.ShadowOwner && Blockers[i]>bottom)
            overhangs[i]=(StardewPBR.Terrain.ShadowOwner,bottom);
    }

    internal bool Blocks(int i,float z,int except,bool sheets=true,int emittingPost=int.MinValue)
    {
        int owner=BlockerOwner[i];
        if(Blockers[i]>0 && Blockers[i]>z && owner!=except && owner!=emittingPost &&
            (owner!=StardewPBR.Terrain.ShadowOwner || Terrain?.UnderCliffLip(i,z)!=true) &&
            (!overhangs.TryGetValue(i,out var raised) || raised.Owner!=owner || z>=raised.Bottom) &&
            (openings.Count==0 || !openings.TryGetValue(i,out var opening) || opening.Owner!=owner || !opening.Gap.Contains(z)))
            return true;
        if(!thin[i])return false;
        if(Fences.Blocks(i,z,except))return true;
        if(sheets && panels.TryGetValue(i,out var column))
        {
            foreach(var (s,level) in column)
                if(s.Covers(i%W,(int)Floor(s.AnchorY+level-z)))return true;
        }
        return false;
    }

    bool WallTop(Contact hit)=>Frame.Indoors && hit.Owner>=0 && hit.Normal.Z>.8f &&
        Frame.World.RoomTrim.ContainsKey(hit.Owner);

    // Only the top of a continuous planting-bed surround shares the
    // cursor outline across owners. Its light stays in world space, unlike
    // the cutaway walls at the outer edge of the room.
    bool BedTop(Contact hit)=>hit.Owner>=0 && hit.Normal.Z>.99f &&
        Proxies[hit.Owner].Art.Design==Design.MapGlassEdging;

    internal Vector3 LanternTarget(Contact contact)
    {
        if(!WallTop(contact))
        {
            var light=contact.Light;
            // A front-facing fixture can be closer to the cutaway than
            // the usual standoff. Stop inside the rail even if the far
            // end of the ray would be clear on its opposite side.
            if(Frame.Indoors && contact.Normal.Y>.95f && Frame.World.RoomTrim.Count!=0)
            {
                Vector3 from=contact.Point;
                for(int y=(int)from.Y+1;y<=light.Y+LanternMotion.Radius && y<H;y++)
                {
                    int i=y*W+(int)from.X;
                    if((uint)i>=Blockers.Length || Blockers[i]<=from.Z ||
                        !Frame.World.RoomTrim.ContainsKey(BlockerOwner[i]))continue;
                    float reach=y-from.Y-LanternMotion.Radius-.25f;
                    if(reach>0 && reach<light.Y-from.Y)
                        return Vector3.Lerp(from,light,reach/(light.Y-from.Y));
                    break;
                }
            }
            return light;
        }
        // The side cutaways are drawn in plan, the rear trim in elevation.
        // Both have the same *visible* top. Never restart from a tile's
        // front edge or switch to a floor target at a corner.
        var target=contact.Point+Vector3.UnitZ*(Contact.StandOff/Frame.Reconstruction.ZScale);
        // One rear course projects at full height. Ease out its extra Y
        // over two wall heights so the side meets the near sill in plan.
        // Use room coordinates, including in a cropped viewport.
        float run=Math.Max(0,contact.Screen.Y+Frame.Area.Y-16);
        target.Y=Math.Clamp(target.Y-Math.Min(contact.Point.Z,run*.5f),0,H-.001f);
        return target;
    }

    // Report the physical contact normal from the same column or gap used
    // by the collision check. The spring can then keep its tangent motion.
    internal bool LanternFits(Vector3 center,float radius)=>LanternClear(center,radius,false,out _);

    internal bool LanternFits(Vector3 center,float radius,out Vector3 normal)=>
        LanternClear(center,radius,true,out normal);

    // A vertical sweep has a fixed footprint. Test the complete height
    // interval once, including thin branches and separate bridge planks.
    internal bool LanternColumn(Vector3 center,float otherZ,float radius)=>
        LanternClear(center with {Z=Math.Min(center.Z,otherZ)},radius,false,out _,Math.Max(center.Z,otherZ));

    bool LanternClear(Vector3 center,float radius,bool findNormal,out Vector3 normal,float? endZ=null)
    {
        normal=Vector3.Zero;
        if(center.X<0 || center.X>=W || center.Y<0 || center.Y>=H)
        {
            normal=center.X<0?Vector3.UnitX:center.X>=W?-Vector3.UnitX:center.Y<0?Vector3.UnitY:-Vector3.UnitY;
            return false;
        }
        float rs=radius*radius,zScale=Frame.Reconstruction.ZScale;
        float closest=float.PositiveInfinity;
        Vector3 contact=Vector3.Zero;
        for(int y=Math.Max(0,(int)Floor(center.Y-radius));y<=Math.Min(H-1,(int)Floor(center.Y+radius));y++)
        for(int x=Math.Max(0,(int)Floor(center.X-radius));x<=Math.Min(W-1,(int)Floor(center.X+radius));x++)
        {
            float dx=center.X-Math.Clamp(center.X,x,x+1),dy=center.Y-Math.Clamp(center.Y,y,y+1);
            float reach=rs-dx*dx-dy*dy;
            if(reach<=0)continue;
            float half=Sqrt(reach)/zScale,low=center.Z-half,high=(endZ??center.Z)+half;
            int i=y*W+x;
            if(Terrain is { } land)
            {
                float floor=land.FloorAt(i);
                if(floor>low && !land.ClearsCliffLip(i,low,Math.Min(high,floor)))
                {
                    if(!findNormal)return false;
                    Hit(dx,dy,Math.Max(0,center.Z-floor)*zScale,Vector3.UnitZ);
                }
                if(land.BlocksDeck(x+.5f,y+.5f,low,new Vector3(0,0,high-low),out float deck))
                {
                    float z=center.Z-Math.Clamp(center.Z,deck-1,deck);
                    if(!findNormal)return false;
                    Hit(dx,dy,z*zScale,center.Z<deck-.5f?-Vector3.UnitZ:Vector3.UnitZ);
                }
            }
            else if(low<0 && !Shore.Basin[i])
            {
                if(!findNormal)return false;
                Hit(dx,dy,Math.Max(0,center.Z)*zScale,Vector3.UnitZ);
            }
            if(Blockers[i]>low && Blockers[i]>0)
            {
                int owner=BlockerOwner[i];
                float baseZ=overhangs.TryGetValue(i,out var raised) && raised.Owner==owner
                    ?raised.Bottom:float.NegativeInfinity;
                float bottom=Math.Max(low,baseZ);
                float ceiling=Blockers[i],top=Math.Min(high,ceiling);
                var gap=openings.TryGetValue(i,out var opening) && opening.Owner==owner?opening.Gap:default;
                if(top>bottom && !gap.Find(bottom,top,includeEdges:true).Exists &&
                    !(owner==StardewPBR.Terrain.ShadowOwner && Terrain?.ClearsCliffLip(i,bottom,top)==true))
                {
                    var window=gap.Find(center.Z,center.Z,includeEdges:true);
                    if(window.Exists)
                    {
                        if(bottom<window.Bottom)ceiling=window.Bottom;
                        else baseZ=window.Top;
                    }
                    float z=center.Z-Math.Clamp(center.Z,baseZ,ceiling);
                    if(!findNormal)return false;
                    Hit(dx,dy,z*zScale,Vector3.Zero);
                }
            }
            if(!thin[i])continue;
            for(float z=low;z<=high;z=Math.Min(z+.4f,high))
            {
                if(Blocks(i,z,-1))
                {
                    if(!findNormal)return false;
                    Hit(dx,dy,(center.Z-z)*zScale,Vector3.Zero);
                }
                if(z==high)break;
            }
        }
        normal=contact;
        return float.IsPositiveInfinity(closest);

        void Hit(float x,float y,float z,Vector3 fallback)
        {
            var delta=new Vector3(x,y,z);
            float d=delta.LengthSquared();
            if(d>=closest)return;
            closest=d;
            contact=d>1e-8f?delta/Sqrt(d):fallback;
        }
    }
    void FitOrchardFruit(Cutout panel)
    {
        float faceY=float.NegativeInfinity;
        float rootSupport=SheetSupport(panel);
        foreach(var proxy in Proxies)
        {
            var art=proxy.Art;
            if(art.Kind!=Kind.FruitTree || proxy.Mesh is not { } mesh ||
                art.X>=panel.Left+panel.Width || art.X+art.Width<=panel.Left ||
                art.Y>=panel.Y || art.Y+art.Height<=panel.Y-panel.Height ||
                Math.Abs(art.X+art.Width*.5f-panel.AnchorX)>25 ||
                Math.Abs(proxy.Front-panel.AnchorY)>75)continue;

            float support=Support(proxy)+proxy.Lift-rootSupport;
            foreach(var (left,right,row) in panel.Rows())
            {
                int y=panel.Y-row-1;
                for(int x=Math.Max(left,art.X);x<Math.Min(right,art.X+art.Width);x++)
                    if(mesh.Hit(x-art.X,y-art.Y,out float z,out _))
                        faceY=MathF.Max(faceY,y+.5f+z+support);
            }
        }
        panel.PanelY=(int)MathF.Ceiling((float.IsFinite(faceY)?faceY:panel.AnchorY)+.5f);
    }

    public float Support(Proxy p)=>p.Art.Level+TerrainSupport(p);

    bool UsesLandscape(Cutout panel)=>panel.TerrainRoot && Terrain?.Landscape!=null;

    internal float SheetSupport(Cutout panel)=>
        panel.CliffRoot && Terrain?.CavernRoot(panel.AnchorX,panel.AnchorY) is float root
            ?root+.5f:(UsesLandscape(panel)?0:panel.Lift)+ActorSupport(panel);

    internal float TerrainSupport(Proxy p)
    {
        if(Terrain==null)return 0;
        // All pieces of a room meet on its floor or explicitly raised
        // landing. A water cell below one board must not sink that board.
        if(p.RoomShell)return Terrain.Tile(Math.Clamp(p.Art.X,0,W-1),Math.Clamp(p.Art.Y,0,H-1)).NativeWalk??0;
        if(p.Art.FurnitureFoot is { } foot)return Terrain.Support(foot.X,foot.Y);
        if(GorgeBridge.Model(p.Art.Design) && Terrain.GorgeFoundation(p.Art.X,(int)p.Front) is float foundation)
            return foundation;
        if(p.Art.Design==Design.IslandSuspension && Terrain.SuspensionAt(p.Art.X,(int)p.Front) is { } grade)
            return grade.Foundation;
        int x=p.Art.X+p.Art.Width/2,y=(int)p.Front;
        if(BeachPierArt.MarineSupport(p.Art.Design) || p.Art.Design is Design.CrabPot or Design.CoastStack)
        {
            int row=p.Art.Design==Design.CrabPot?p.Art.Y+7:y-1;
            int u=Math.Clamp(x,0,W-1),v=Math.Clamp(row,0,H-1);
            // Planks follow the walk, independently of tide height.
            if(BeachPierArt.MarineSupport(p.Art.Design))
                return (Terrain.Tile(u,v).SurfaceZ??BeachPierArt.DeckRise)-(p.Art.Design is Design.MapPierLeft or Design.MapPierRight
                    ?BeachPierArt.SideRise:BeachPierArt.FrontRise);
            if(Terrain.Tile(u,v).Water)return Terrain.WaterLevel(u,v);
        }
        // MapGeometry supplies the foundation for each shelf and rock
        // course. A riverbed or sloped bank at its toe cannot carry it
        // below the surrounding landscape.
        if(Frame.DetachedCliffs && p.Form is Form.Cliff or Form.Plateau)
            return Terrain.Tile(Math.Clamp(x,0,W-1),Math.Clamp(y-1,0,H-1)).SurfaceZ??0;
        return Terrain.Support(x,y);
    }
    public readonly Proxy[] Proxies;
    // Distance above the local foundation, never world elevation. A
    // plateau should contain the same ground haze as the valley below.
    readonly float[] foundations;
    internal float AirHeight(int id,float z)
    {
        if((uint)id>=Proxies.Length || Proxies[id].Form is Form.Plane or Form.Cliff or Form.Plateau or Form.Water or Form.Bank)
            return 0;
        return Max(0,z-foundations[id]);
    }
    internal readonly WindowLight Windows;
    public readonly Shoreline Shore;
    public readonly Vector3[] SurfaceNormal;
    internal readonly bool HasCliffFaces;
    readonly Proxy[] porches;
    readonly Dictionary<int,Structure> rootTemplates=new();
    internal float ActorSupport(Cutout actor)
    {
        var (x,y)=actor.SupportAnchor??(actor.AnchorX,actor.AnchorY);
        if(Terrain!=null && (actor.Prop?.Kind is Kind.Tree or Kind.FruitTree or Kind.Seedling ||
            actor.TerrainRoot && actor.RailArt==null && actor.Accent==GroundAccent.None && actor.Height>=32))
            (x,y)=Terrain.PlantedFoot(x,y);
        if(actor.Prop?.Design==Design.CrabPot && Terrain?.Tile(x,y-1) is {Water:true})
            return Terrain.WaterLevel(x,y-1);
        return actor.IsFarmer || actor.IsHeldTool || actor.IsCarried?FootSupport(x,y):Terrain?.Support(x,y)??0;
    }

    internal float FootSupport(int x,int foot)
    {
        float floor=Terrain?.Support(x,foot)??0;
        foreach(var porch in porches)
        {
            var art=porch.Art;
            int u=x-art.X,v=foot-1-art.Y;
            var mesh=porch.Mesh!;
            // The exposed landing and first step are the low, upward
            // surfaces of the house mesh. Eaves and roofs cannot seat feet.
            if(mesh.Hit(u,v,out float z,out var normal) && normal.Z>.7f &&
                z>0 && z<=MathF.Min(18,mesh.Center.Z*.45f))
                floor=MathF.Max(floor,Support(porch)+z);
        }
        return floor;
    }
    internal bool CliffFace(int i)
    {
        if(Ground[i])return false;
        var proxy=Proxies[Frame.Owner[i]];
        return proxy.Form==Form.Cliff || proxy.Form==Form.Plane && Terrain?.IsFace(i)==true;
    }
    internal float ActorHeight(Cutout actor,int x,int y)=>
        actor.LocalHeight(x,y) + ActorSupport(actor);

    public Contact Pick(int x,int y,Cutout[]? actors=null)
    {
        x=Math.Clamp(x,0,W-1);y=Math.Clamp(y,0,H-1);
        int i=x+y*W,id=Frame.Owner[i];
        float z=Height[i];
        Vector3? curtain=null;
        if(Frame.World.Fall is { } fall && fall.Sample(x,y,fall.Phase(Water?.SwimTime??0),
            out uint ink,out var point,out var normal) && normal.Z<1 && RiverFall.SurfaceInk(ink) && point.Z>z)
        {
            z=point.Z;
            curtain=normal;
        }
        if(actors!=null)
        {
            // A moving sheet in front of a wall wins. A sheet hidden by a
            // nearer trunk or roof must not pull the cursor off that surface.
            for(int j=0;j<actors.Length;j++)
            {
                var actor=actors[j];
                if(!actor.Covers(x,y))continue;
                float height=ActorHeight(actor,x,y);
                if(height>z){id=-1-j;z=height;}
            }
        }
        var p=new Vector3(x+.5f,y+.5f+z,z);
        if(id<0)
        {
            var a=actors![-1-id];
            return new(p,a.LocalNormal(x,y),a.Gate!=null?Form.Fence:a.Prop?.Form??Form.Cutout,id){Calibration=Frame.Reconstruction};
        }
        if(curtain is Vector3 face)return new(p,face,Form.Water,id){Calibration=Frame.Reconstruction};
        Form form=Proxies[id].Form;
        if(Terrain?.Bank(i)==true && !Ground[i] && form==Form.Plane)form=Form.Bank;
        else if(z<0 && (Terrain==null || Terrain.Tile(x,y).Water || Terrain.IsFace(i)))form=Terrain?.IsFace(i)==true || Terrain==null && z!=-Shoreline.Drop?Form.Bank:Form.Water;
        else if(Ground[i])form=Form.Plane;
        else if(form==Form.Plane && Terrain?.IsFace(i)==true)form=Form.Fence;
        return new(p,SurfaceNormal[i],form,id){Calibration=Frame.Reconstruction};
    }
    internal const int CursorStampSize=15;
    internal void CursorStamp(Contact hit,Cutout[]? actors,Span<byte> stamp)
    {
        const int size=CursorStampSize,half=size/2;
        int x=(int)Floor(hit.Screen.X),y=(int)Floor(hit.Screen.Y);
        ReadOnlySpan<int> neighbors=stackalloc int[]{-size,-1,1,size};
        stamp.Clear();
        bool followCap=WallTop(hit),followBed=BedTop(hit);
        if(hit.Form==Form.Fence)
        {
            // A narrow rail can show both owners in the same projected
            // ring, despite a depth jump where one post hides the other.
            bool crosses=false;
            for(int v=-4;v<=4;v++)
            for(int u=-4;u<=4;u++)
            {
                int d=u*u+v*v;
                if(d is <4 or >18 || (uint)(x+u)>=W || (uint)(y+v)>=H)continue;
                var sample=Pick(x+u,y+v,actors);
                if(sample.Form!=Form.Fence)continue;
                bool adjacent=Fences.Linked(hit.Owner,sample.Owner);
                if(!adjacent && sample.Owner!=hit.Owner)continue;
                stamp[(v+half)*size+u+half]=(byte)(d is >=7 and <=12?2:1);
                crosses|=adjacent;
            }
            if(crosses)return;
            stamp.Clear();
        }
        // On small props the visible disk can cross from the floor to
        // another surface even when the depth jump exceeds the radius.
        // Follow each side of the seam and keep ordinary actors separate.
        bool Small(Contact c)=>c.Form is Form.Stone or Form.Shrub or Form.Branch &&
            (c.Owner<0?actors![-1-c.Owner].Prop!=null:Proxies[c.Owner].Mesh!=null);
        if(hit.Form==Form.Plane || Small(hit))
        {
            bool floor=false,prop=false;
            for(int j=-4;j<=4;j++)
            for(int i=-4;i<=4;i++)
            {
                int d=i*i+j*j;
                if(d is <3 or >20 || (uint)(x+i)>=W || (uint)(y+j)>=H)continue;
                var p=Pick(x+i,y+j,actors);
                bool ground=p.Form==Form.Plane;
                if(!ground && !Small(p))continue;
                float bend=ground?0:Math.Min(3,Math.Abs(p.Normal.X*i+p.Normal.Y*j));
                int index=(j+half)*size+i+half;
                stamp[index]=1;
                if(d+bend is <7 or >12)continue;
                stamp[index]=2;
                floor|=ground;prop|=!ground;
            }
            if(floor && prop)return;
            stamp.Clear();
        }
        if(hit.Form is not (Form.Plane or Form.Water))
        {
            // Clip the footprint against the visible sprite. A curved face
            // can turn through a large angle within three source pixels.
            // Trace its connected interior, including a rim where it ends.
            Span<int> queue=stackalloc int[size*size];
            int head=0,tail=1;
            queue[0]=half*size+half;
            stamp[queue[0]]=3;
            while(head<tail)
            {
                int k=queue[head++];
                foreach(int offset in neighbors)
                {
                    int next=k+offset;
                    if(stamp[next]!=0)continue;
                    int u=x+next%size-half,v=y+next/size-half;
                    if((uint)u>=W || (uint)v>=H || Abs(u-x)>5 || Abs(v-y)>5)continue;
                    var p=Pick(u,v,actors);
                    bool sameFace=followCap
                        ?WallTop(p) && Abs(p.Point.Z-hit.Point.Z)<.01f
                        :followBed?BedTop(p) && Abs(p.Point.Z-hit.Point.Z)<.01f
                        :p.Owner==hit.Owner && p.Form==hit.Form;
                    if(!sameFace || Vector3.DistanceSquared(p.Point,hit.Point)>12.25f)continue;
                    stamp[next]=3;
                    queue[tail++]=next;
                }
            }
            for(int j=0;j<tail;j++)
            {
                int k=queue[j];
                foreach(int offset in neighbors)
                {
                    if(stamp[k+offset]>=2)continue;
                    stamp[k]=2;
                    stamp[k+offset]=1;
                }
            }
            for(int j=0;j<tail;j++)
                if(stamp[queue[j]]==3)stamp[queue[j]]=0;
            return;
        }
        int quadrants=0,count=0;
        for(int j=-6;j<=6;j++)
        for(int i=-5;i<=5;i++)
        {
            int u=x+i,v=y+j;
            if((uint)u>=W || (uint)v>=H)continue;
            var sample=Pick(u,v,actors);
            if(sample.Owner!=hit.Owner && (sample.Form!=Form.Plane || hit.Form!=Form.Plane))continue;
            var delta=sample.Point-hit.Point;
            // A single owner can contain both a rim and its basin.
            // Leave the ring on the same local surface as the contact.
            if(Vector3.Dot(sample.Normal,hit.Normal)<.55f ||
               Abs(Vector3.Dot(delta,hit.Normal))>1.5f)continue;
            int k=(j+half)*size+i+half;
            float distance=delta.LengthSquared();
            if(distance<7 || distance>12)
            {
                if(stamp[k]==0 && distance>=3 && distance<=20)stamp[k]=1;
                continue;
            }
            foreach(int offset in neighbors)
                if(stamp[k+offset]==0)stamp[k+offset]=1;
            stamp[k]=2;
            count++;
            if(i!=0 && j!=0)quadrants|=1<<((i<0?1:0)+(j<0?2:0));
        }
        if(quadrants==15 && count>=8)return;

        // At a steep edge, the visible part of the ring can disappear
        // into the sprite. Keep a complete reticle on the pointer's ray
        // while the lantern and contact still follow the actual geometry.
        stamp.Clear();
        for(int j=-4;j<=4;j++)
        for(int i=-4;i<=4;i++)
        {
            int d=i*i+j*j;
            if(d is >=4 and <=18)stamp[(j+half)*size+i+half]=(byte)(d is >=7 and <=12?2:1);
        }
    }

    internal static Vector3 ReviewActor(Cutout actor,int x,int y,DisplayMode mode,Reconstruction calibration=default)
    {
        uint ink=actor.Pixel(x,y);
        if(ReviewLayers.IsMaterial(mode))
        {
            var material=actor.MaterialAt(x,y);
            return ReviewLayers.MaterialColor(material,mode);
        }
        var face=actor.LocalNormal(x,y);
        var n=calibration.Normal(mode==DisplayMode.SurfaceNormals?actor.ShadingNormal(x,y,calibration,face):face);
        return mode==DisplayMode.SurfaceNormals?EncodeNormal(n):OrbitArt.Tint(ink,n);
    }
    public Vector3 Review(int i,DisplayMode mode,Cutout[]? actors=null)
    {
        if(actors!=null)
        {
            var actor=Pick(i%W,i/W,actors);
            if(actor.Owner<0)return ReviewActor(actors[-1-actor.Owner],i%W,i/W,mode,Frame.Reconstruction);
        }
        if(ReviewLayers.IsMaterial(mode))return ReviewLayers.MaterialColor(Materials[i],mode);
        var n=SurfaceNormal[i];
        if(mode==DisplayMode.SurfaceNormals)
        {
            var kind=Frame.Sprites[Frame.Owner[i]].Kind;
            bool rock=Terrain is { } terrain && !Ground[i] && (terrain.IsFace(i) || terrain.NativeRiser(i)) ||
                Frame.DetachedCliffs && Proxies[Frame.Owner[i]].Form==Form.Cliff && n.Y>.2f;
            bool detail=HasRelief(Frame.Owner[i]) || TreeRelief.IsTree(kind) || rock ||
                groundDetail && GroundRelief.Floor(this,i);
            return EncodeNormal(Frame.Reconstruction.Normal(detail?Normal[i]:n));
        }
        return OrbitArt.Tint(OrbitArt.Rgb(Frame,i),Frame.Reconstruction.Normal(n));
    }
    internal static Material ReviewMaterial(Kind kind,uint ink,bool metal=false)=>metal
        ?Material.Handle
        :Estimate(kind,(byte)ink,(byte)(ink>>8),(byte)(ink>>16),0);

    public static Vector3 EncodeNormal(Vector3 n)=>new Vector3(127.5f)+n*new Vector3(127,-127,127);
    public readonly Cutout[] Sheets;
    public readonly bool[] Ground;
    public readonly float[] Height;
    public readonly Vector3[] Normal;
    readonly ArchitecturalRelief.Finish[] finishes;

    readonly bool groundDetail;
    internal bool HasRelief(int owner)=>owner==-1?Frame.Indoors || groundDetail:
        (uint)owner<finishes.Length && finishes[owner]!=ArchitecturalRelief.Finish.None;

    // Only reuse the visible sprite's relief on the matching physical
    // surface. Never copy a window onto an occluded wall or chair legs
    // onto the floor revealed by rotating the camera.
    internal Vector3 PaintedNormal(Vector3 p,Vector3 face,int owner)
    {
        if(!HasRelief(owner))return face;
        if(face.Y+face.Z<=.001f)return face;
        int x=(int)Floor(p.X),y=(int)Floor(p.Y-p.Z);
        if((uint)x>=W || (uint)y>=H)return face;
        int i=y*W+x,visible=Frame.Owner[i];
        if(owner<0)
        {
            bool floor=groundDetail?GroundRelief.Floor(this,i):finishes[visible]==ArchitecturalRelief.Finish.Floor;
            if(!floor && Terrain?.LayerAt(x,y,out _)!=true)return face;
        }
        else if(visible!=owner)return face;
        if(Vector3.Dot(SurfaceNormal[i],face)<.995f)return face;
        var center=new Vector3(x+.5f,y+.5f+Height[i],Height[i]);
        // A hidden surface can project to exactly the same pixel. Limit
        // depth along the art camera ray, allowing for a sloped face.
        if(Abs(Vector3.Dot(p-center,face))>Math.Min(1,face.Y+face.Z))return face;
        return Normal[i];
    }
    public readonly Material[] Materials;
    public readonly byte[] Blockers;
    public readonly byte[] Clearance;
    public readonly int[] BlockerOwner;
    public readonly int W, H;

    public Scene(Frame frame):this(frame,null,null) {}

    internal readonly bool RearOpen,FrontOpen;
    internal Scene(Frame frame,Terrain? solvedTerrain,Scene? previous)
    {
        Frame = frame;
        int rise=Math.Max(frame.World.WallRise,frame.World.RoomTrim.Values.Select(t=>t.Height).DefaultIfEmpty().Max());
        WallHeight=rise>0?rise:RoomTransport.Height;
        bool building=frame.Indoors && (rise>0 || frame.World.CeilingRooms.Length>0);
        CeilingHeight=WallHeight+(building?CeilingPanel.Clearance:0);
        if(frame.World.RoomParts.Count>0 || frame.World.RoomTrim.Count>0)
            RoomPaint=previous?.Frame.World==frame.World?previous.RoomPaint:new RoomFinishes(frame);
        Windows=WindowLight.Read(frame);
        World=new(this);
        if(frame.Tiles!=null)Terrain=solvedTerrain??new Terrain(frame,frame.Tiles);
        if(Terrain?.HasWater==true && frame.ShoreReference!=null)ShoreLayers=ShorePaint.Build(frame,Terrain);
        W = frame.Width;
        H = frame.Height;
        int count = checked(W * H);
        Height = new float[count];
        Normal = new Vector3[count];
        finishes=Array.ConvertAll(frame.Sprites,s=>ArchitecturalRelief.Classify(s,frame.Indoors));
        Materials = new Material[count];
        Blockers = new byte[count];
        Clearance = new byte[count];
        BlockerOwner = new int[count];
        Ground=new bool[count];
        SurfaceNormal=new Vector3[count];
        Proxies=previous==null?Proxy.Build(frame.Sprites):(Proxy[])previous.Proxies.Clone();
        if(previous==null)
        {
            foreach(var (id,part) in frame.World.RoomParts)
            {
                if(!part.Standing && !part.SingleFixture)continue;
                var body=part.Panel;
                var proxy=Proxies[id];
                Proxies[id]=proxy with {Form=Form.Box,Front=proxy.Art.Y+16,Depth=body.Depth,Mesh=body,RoomShell=true};
            }
            foreach(var (id,trim) in frame.World.RoomTrim)
            {
                var proxy=Proxies[id];
                var cap=frame.World.RoomParts[id].Asset.Return(trim);
                Proxies[id]=proxy with {Form=Form.Box,Depth=cap.Depth,Mesh=cap,RoomShell=true};
            }
            frame.Profiles?.Fit(Proxies,frame.DetachedCliffs);
            SpriteSkin.Fit(frame,Proxies);
            frame.World.Clearance?.Fit(frame,Proxies);
            foreach(var (id,wall) in frame.World.WallMounts)
            {
                var p=Proxies[id];
                if(p.Mesh is not { } mesh)continue;
                int lift=IndoorWall.MountLift(wall,(int)p.Front,frame.Area.Y,mesh.RearDepth);
                var foot=((wall.Left+wall.Right)/2-frame.Area.X,wall.Bottom-frame.Area.Y);
                Proxies[id]=p with {Art=p.Art with {Level=lift,FurnitureFoot=foot}};
            }
            RearOpen=WindowWalls.Fit(frame,Proxies,Windows,false);
            FrontOpen=WindowWalls.Fit(frame,Proxies,frame.World.FrontGlass,true);
        }
        else
        {
            RearOpen=previous.RearOpen;
            FrontOpen=previous.FrontOpen;
        }
        if(Terrain!=null)
        {
            if(Terrain.Landscape!=null)
                for(int id=0;id<Proxies.Length;id++)
                {
                    var p=Proxies[id];
                    if(Terrain.Foundation(p) is { } support)
                        Proxies[id]=p with {Art=p.Art with {FurnitureFoot=support}};
                }
            // Re-evaluate on each preview. The previous scene may have had
            // a different cliff under the same unchanged sprite.
            foreach(var panel in (frame.Trees??Array.Empty<Cutout>()).Concat(frame.Railings))
            {
                int id=panel.ProxyOwner;
                if(!panel.TerrainRoot || (uint)id>=Proxies.Length)continue;
                var p=Proxies[id];
                bool onLandscape=UsesLandscape(panel);
                Proxies[id]=p with {
                    Front=p.Mesh!=null?p.Front:panel.AnchorY+(onLandscape?0:panel.Lift),
                    Art=p.Art with {Level=onLandscape?0:frame.Sprites[id].Level,
                        // A partial crown can have a very different center
                        // from the tree tile, even on the low side of a cliff.
                        FurnitureFoot=onLandscape && p.Art.Kind is Kind.Tree or Kind.Canopy or Kind.FruitTree or Kind.Seedling
                            ?Terrain.PlantedFoot(panel.AnchorX,panel.AnchorY):(panel.AnchorX,panel.AnchorY)}};
                if(panel.RootFrame && p.Mesh is {Height:112,Width:64 or 96} mesh && onLandscape)
                {
                    var original=previous?.rootTemplates.GetValueOrDefault(id)??mesh;
                    rootTemplates[id]=original;
                    float seat=Support(Proxies[id]);
                    float Ground(int u,int row)
                    {
                        int x=p.Art.X+u,foot=p.Art.Y+row;
                        if((uint)x>=W || (uint)(foot-1)>=H || Terrain.IsFace((foot-1)*W+x) ||
                           Terrain.Tile(x,foot-1).Water)return 0;
                        return Terrain.Support(x,foot)-seat;
                    }
                    Proxies[id]=Proxies[id] with {Mesh=RootFoot.Drape(original,Ground)};
                }
            }
        }
        porches=Proxies.Where(p=>p.Mesh!=null &&
            p.Art.Design is Design.House or Design.Cottage or Design.Manor or Design.Cabin or Design.Lodge or Design.MapCarpenter).ToArray();
        if(Terrain!=null && frame.Trees!=null)
            foreach(var tree in frame.Trees)
            {
                if(!tree.CliffRoot || (uint)tree.ProxyOwner>=Proxies.Length ||
                    Terrain.CavernRoot(tree.AnchorX,tree.AnchorY) is not float z)continue;
                var proxy=Proxies[tree.ProxyOwner];
                if(proxy.Mesh==null)continue;
                float local=proxy.Intersect(tree.AnchorX+.5f,tree.AnchorY-.5f).Z;
                int level=(int)MathF.Ceiling(z+.5f-local-TerrainSupport(proxy));
                Proxies[tree.ProxyOwner]=proxy with {Art=proxy.Art with {Level=level}};
            }
        if(previous==null && Terrain!=null && frame.Suspensions.Length!=0)
            for(int id=0;id<Proxies.Length;id++)
            {
                var p=Proxies[id];
                if(p.Art.Design!=Design.IslandSuspension || p.Mesh==null ||
                   Terrain.SuspensionAt(p.Art.X,(int)p.Front) is not { } slope)continue;
                Proxies[id]=p with {Mesh=slope.Fit(p.Mesh)};
            }
        if(frame.World.TreeMounts.Count>0)
        {
            var roots=new Dictionary<(int X,int Y),Cutout>();
            foreach(var tree in frame.Trees??Array.Empty<Cutout>())roots.TryAdd((tree.AnchorX,tree.AnchorY),tree);
            foreach(var (id,root) in frame.World.TreeMounts)
            {
                if(!roots.TryGetValue(root,out var bark) && !frame.World.TapperBark.TryGetValue(id,out bark))continue;
                var vessel=Proxies[id];
                Proxy? trunk=(uint)bark.ProxyOwner<Proxies.Length?Proxies[bark.ProxyOwner]:null;
                int lift=TreeCollectors.Lift(vessel,trunk,bark,TerrainSupport(vessel),
                    trunk is { } tree?Support(tree):SheetSupport(bark));
                Proxies[id]=vessel with {Art=vessel.Art with {Level=frame.Sprites[id].Level+lift}};
            }
        }
        Fences=new(W,H,frame.World,Terrain);
        var fittedSigns=new Dictionary<int,Cutout>(frame.World.Signs);
        foreach(int id in frame.World.ScenerySigns)
        {
            var panel=fittedSigns[id];
            if(!panel.OrchardFruit)continue;
            var posed=previous==null?panel:panel.Snapshot();
            FitOrchardFruit(posed);
            fittedSigns[id]=posed;
        }
        sceneSigns=fittedSigns;
        Signs=fittedSigns.Values.ToArray();
        thin=new bool[count];
        foreach(int i in Fences.Occupied)thin[i]=true;
        foundations=new float[Proxies.Length];
        var sheets=new Cutout?[frame.Sprites.Length];
        for(int id=0;id<sheets.Length;id++)
        {
            var s=frame.Sprites[id];
            if(s.Width<=0||s.Height<=0)continue;
            if(frame.World.FenceOwners.Contains(id) || frame.World.Signs.ContainsKey(id))continue;
            if(Terrain==null || frame.DetachedCliffs || s.Kind!=Kind.Ridge)
            {
                var p=Proxies[id];
                float support=foundations[id]=Support(p);
                p.Rasterize(id,W,H,Blockers,BlockerOwner,support,overhangs,openings);
            }
            if(s.Width>128||s.Height>192)continue;
            if(Proxies[id].Form==Form.Cutout && s.Kind is not (Kind.Tree or Kind.Canopy or Kind.Railing))
                // An elevated attachment (e.g. mill blades) has its own
                // image bounds but shares the picking plane of its proxy.
                sheets[id]=new Cutout(s.X+s.Width/2,s.Y+s.Height,s.Width,s.Height)
                    {AnchorY=(int)Proxies[id].Front,Flame=frame.World.TorchFlames.Contains(id)};
        }
        var flatTrees=(frame.Trees??Array.Empty<Cutout>()).Where(tree=>
            (uint)tree.ProxyOwner>=Proxies.Length || Proxies[tree.ProxyOwner].Mesh==null);
        Sheets=flatTrees.Concat(frame.Railings).Concat(sheets.OfType<Cutout>()).ToArray();
        foreach(var panel in Sheets)
        {
            if(panel.Flame)continue;
            float level=SheetSupport(panel);
            int row=(int)Floor(panel.AnchorY+level);
            if((uint)row>=H)continue;
            for(int x=Math.Max(0,panel.X-panel.Width/2);x<Math.Min(W,panel.X-panel.Width/2+panel.Width);x++)
            {
                int i=x+W*row;
                if(!panels.TryGetValue(i,out var column))panels[i]=column=new(1);
                column.Add((panel,level));thin[i]=true;
            }
        }
        var luma = new float[count];
        var rgb = frame.Rgb;
        for (int i = 0; i < count; ++i)
        {
            luma[i] = (.213f*rgb[3*i] + .715f*rgb[3*i+1] + .072f*rgb[3*i+2]) / 255;
            // Different rows can belong to the same cutout. Finish its
            // mutable height and coverage before dividing material work.
            sheets[frame.Owner[i]]?.Paint(i%W,i/W);
        }

        // Neighbour reads come only from completed colour and ownership
        // buffers. Each lane owns all surface outputs for its own rows.
        if(count>=131072 && Environment.ProcessorCount>=4)
        {
            int lanes=Math.Min(4,Environment.ProcessorCount-2);
            Parallel.For(0,lanes,lane=>BuildSurfaces(luma,lane*H/lanes,(lane+1)*H/lanes));
        }
        else BuildSurfaces(luma,0,H);
        if(frame.DetachedCliffs && frame.Profiles!=null)
            for(int i=0;i<count;i++)
                if(Proxies[frame.Owner[i]].Form==Form.Cliff && SurfaceNormal[i].Y>.2f)
                    Normal[i]=frame.Profiles.RockNormal(i%W,i/W,SurfaceNormal[i]);
        TreeRelief.Apply(this,luma);
        Shore=new Shoreline(this);
        Terrain?.Apply(this);
        if(Terrain is {CaveBulbs.Count:>0} room)
        {
            foreach(var lamp in room.CaveBulbs.Values)lamp.Apply(this);
            WallLights=room.CaveBulbs.Values.Select(lamp=>InteriorLight.Mounted(this,lamp)).ToArray();
        }
        Fences.Apply(this);
        groundDetail=!frame.Indoors && (frame.Underlay!=null || frame.Tiles!=null);
        if(groundDetail)GroundRelief.Apply(this,luma);
        for(int i=0;i<count;i++)
            if(CliffFace(i)){HasCliffFaces=true;break;}
        if(Terrain?.HasWater==true)Water=new Reflections(this);
        // Chebyshev distance to the nearest occupied column. An empty field
        // can be crossed in a single step without skipping any thin fences.
        for(int i=0;i<count;i++)Clearance[i]=thin[i] || Blockers[i]>0 || Terrain?.FloorEdge(i)==true?(byte)0:(byte)254;
        for(int pass=0;pass<2;pass++)
        {
            int step=pass==0?1:-1;
            for(int row=0;row<H;row++)
            {
                int i=pass==0?row*W:count-1-row*W;
                for(int col=0;col<W;col++,i+=step)
                {
                    int best=Clearance[i];
                    if(best==0)continue;
                    if(row>0)
                    {
                        int prev=i-step*W;
                        best=Math.Min(best,Clearance[prev]+1);
                        if(col>0)best=Math.Min(best,Clearance[prev-step]+1);
                        if(col+1<W)best=Math.Min(best,Clearance[prev+step]+1);
                    }
                    if(col>0)best=Math.Min(best,Clearance[i-step]+1);
                    Clearance[i]=(byte)best;
                }
            }
        }
    }

    void BuildSurfaces(float[] luma,int first,int end)
    {
        var frame=Frame;
        var rgb=frame.Rgb;
        int count=frame.Owner.Length;
        float Delta(int i,int d) => (uint)(i+d)<count && frame.Owner[i+d]==frame.Owner[i] ? luma[i+d]-luma[i] : 0;
        for(int y=first;y<end;y++)
        for(int x=0;x<W;x++)
        {
            int i=y*W+x,id=frame.Owner[i];
            ref readonly var s=ref frame.Sprites[id];
            Ground[i]=s.Kind is Kind.Ground or Kind.Paving or Kind.Wood or Kind.Water or Kind.Leaf;
            float dx = (x>0?Delta(i,-1):0) - (x+1<W?Delta(i,1):0);
            float dy = Delta(i,-W) - Delta(i,W);
            ref readonly var proxy=ref Proxies[id];
            var (z,normal)=proxy.Intersect(x+.5f,y+.5f);
            bool pondWater=s.Design==Design.Pond && normal.Z>.999f && Abs(z-Builder.PondWaterZ)<.35f;
            Kind material=pondWater?Kind.Water:GorgeBridge.Model(s.Design)?Kind.Wood:s.Kind;
            var m=MachinePaint.MetalTexel(s.Design,s.Width,x-s.X,s.Y+s.Height-y) ||
                proxy.Mesh is { Mineral:not Boulder.None } stone && FieldStone.Polished(stone.Mineral,OrbitArt.Rgb(frame,i))
                ?Material.Handle
                :Estimate(material,rgb[i*3],rgb[i*3+1],rgb[i*3+2],Sat(Abs(dx)+Abs(dy)));
            if(MachinePaint.Matte(s.Design) || s.Design is Design.MapGlassPlanter or Design.RoomPalmPot or Design.MapGlassSprout or Design.MapGlassFlower)
                m=new(0,.97f);
            if(ArchitecturalRelief.HasPolish(s.Design) &&
                ArchitecturalRelief.Polished(s.Design,OrbitArt.Rgb(frame,i),x-s.X,y-s.Y))
                m=s.Design is Design.GoldClock or Design.MapWizardTower?Material.Handle:Material.Glass;
            Materials[i]=m;
            if(frame.World.FenceOwners.Contains(id))z=0;
            if(sceneSigns.TryGetValue(id,out var sign))z=sign.PlaneY-y-.5f;
            Height[i]=z+proxy.Art.Level;SurfaceNormal[i]=normal;
            if(HasRelief(id) && !pondWater && normal.Y+normal.Z>.001f &&
                !(s.Design is Design.Coop or Design.BigCoop && normal.Y>.98f))
            {
                Normal[i]=ArchitecturalRelief.Normal(frame,luma,x,y,normal,finishes[id]);
                continue;
            }
            float relief=material switch {
                Kind.Paving=>2.6f,Kind.Water=>.75f,Kind.Tree=>.92f,
                _ when normal.Y>.98f && s.Design is Design.Coop or Design.BigCoop=>.22f,
                _ when Ground[i]=>1.55f,_ when m.Metal>.32f=>.42f,_=>.79f
            };
            // Use a tangent-space gradient for detail. It cannot change
            // where the mouse or a shadow ray intersects the solid.
            if(normal==Vector3.UnitZ)
            {
                Normal[i]=Vector3.Normalize(new Vector3(dx*relief,dy*relief,1));
                continue;
            }
            Vector3 tangent=Vector3.Normalize(Vector3.Cross(new Vector3(0,1,-1),normal));
            if(!float.IsFinite(tangent.X))tangent=Vector3.UnitX;
            var detail=dx*tangent+dy*Vector3.Cross(normal,tangent);
            Normal[i]=Vector3.Normalize(normal+detail*relief);
        }
    }
}
