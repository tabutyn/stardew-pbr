using System.Numerics;

namespace StardewPBR;

internal sealed partial class Terrain
{
    internal readonly SpriteLandscape? Landscape;
    internal readonly record struct TileInstance(SpriteTile Asset,SpriteTile.Piece Part,Vector3 Offset)
    {
        internal SpriteLayer? Source {get;init;}=null;

        // Only the original shelf owns this attachment. A sculpt,
        // alternate terrain role or different support uses its own body.
        internal SpriteTile.Piece? Flank
        {
            get
            {
                bool corner=CliffSpan.Corner(Asset.Key);
                if(!corner && Asset.Key is not {Family:"outdoorsTileSheet",Id:391 or 394 or 416 or 419})return null;
                if(Asset!=SpriteTile.Get(Asset.Key) || Part.Model.Vertices!=Asset.Model.Vertices)return null;
                int dir=Asset.Kind==ReliefKind.EastHigh?-1:1;
                int rise=corner?(int)CliffSpan.Rise(Asset.Key.Id/CliffSpan.Stride):SpriteTile.Rise;
                // Alpha can hide the entire last grass column. The side
                // belongs to the surviving shelf, not to that paint edge.
                foreach(var p in Part.Panels)
                    if(p.A.Z==rise && p.B.Z==rise)return TerrainCatalog.Body(new(TerrainCatalog.Flank,dir*rise));
                return null;
            }
        }
    }

    int layerX,layerY,portalRear;
    bool PortalSurface(int x,int y)=>portalRear!=0 && x+layerX is >=BackwoodsPortal.West and <BackwoodsPortal.East &&
        y+layerY>=portalRear && y+layerY<BackwoodsPortal.Foot;
    // These are independent sources of support, not a priority order for
    // visible paint. A track can pass under a ceiling or across a deck.
    [Flags]
    internal enum SupportKind : byte { Native=0,Track=1,Opening=2,Deck=4,Grade=8,Bank=16,Rock=32,Explicit=64 }
    internal static SupportKind Supports(in TileInfo t)
    {
        var kind=t.TrackSupport==0?SupportKind.Native:SupportKind.Track;
        if(t.MineCeiling || t.CliffOpening || t.TunnelSide!=0 || t.IslandCavern || t.IslandCavernShrub)
            kind|=SupportKind.Opening;
        if(t.BeachPier || t.MeadowBridge || t.MeadowBridgeLanding)kind|=SupportKind.Deck;
        if(t.QuarryLanding || t.WestGorgeLanding || t.QuarryShoulder || t.NativeGrade!=null ||
            t.NativeWalk!=null || t.HilltopShoulder || t.GroveTerrace || t.GroveEastShelf || t.GroveSand ||
            t.IslandSandCrossing || t.IslandEastShelf || t.TreehouseTread || t.EastApron || t.IslandWestLanding)
            kind|=SupportKind.Grade;
        if(t.GorgeBed || t.MeadowCreek || t.HilltopCreek || t.FourCornersPond || t.IslandOutlet ||
            t.IslandOutletShell || t.IslandShore)kind|=SupportKind.Bank;
        if(t.GorgeSpur || t.QuarryEastSide || t.BusStopBluff || t.MeadowCliff || t.WildernessRim ||
            t.RiverlandRim!=0 || t.WildernessPerimeter || t.FourCornersWest || t.FourCornersCenter ||
            t.IslandTrailReturn || t.IslandEastReturn || t.TreehouseWall || t.ArchFoot!=0 ||
            t.IslandSoutheastCliff)kind|=SupportKind.Rock;
        if(t.SiteSurface || t.SurfaceZ.HasValue || t.Material.HasValue)kind|=SupportKind.Explicit;
        return kind;
    }
    internal static bool SiteOwned(TileInfo t)=>Supports(t)!=SupportKind.Native;
    static bool NeedsSupport(TileInfo t)=>(Supports(t)&~SupportKind.Track)!=0;

    // A large rigid shell must have a single support. Prefer the
    // continuous landing under its front half. The rear roof projection
    // can overlap a higher field, and a single central cell can be a step.
    internal (int X,int Y)? Foundation(Proxy proxy)
    {
        var art=proxy.Art;
        if(Landscape==null || art.Width<48 || art.FurnitureFoot!=null ||
            art.Kind is not (Kind.House or Kind.Barn or Kind.Shed or Kind.Stable or Kind.Glasshouse))return null;
        int front=(int)proxy.Front,mid=art.X+art.Width/2;
        var samples=new Dictionary<int,(int Count,int X,int Y)>();
        for(int depth=0;depth<=Math.Min(32,proxy.Depth/2);depth+=8)
        for(int x=art.X+8;x<art.X+art.Width;x+=16)
        {
            int y=front-depth;
            if((uint)x>=w || y<=0 || y>h)continue;
            int i=(y-1)*w+x;
            if(IsFace(i) || IsRamp(i) || Bank(i) || OpenWater(i) || Plank(i))continue;
            float z=BareSupport(x,y);
            if(z!=MathF.Round(z) || z!=Height(i))continue;
            var s=samples.GetValueOrDefault((int)z);
            if(s.Count==0 || Math.Abs(mid-x)+depth<Math.Abs(mid-s.X)+front-s.Y)
                (s.X,s.Y)=(x,y);
            samples[(int)z]=(s.Count+1,s.X,s.Y);
        }
        var best=samples.Values.OrderByDescending(s=>s.Count).ThenByDescending(s=>s.Y).FirstOrDefault();
        return best.Count>=3?(best.X,best.Y):null;
    }

    // A planted trunk and every pose of its crown share one foundation.
    // If the contact is painted across a steep toe, look just ahead of
    // it for the first dry, level majority across the root footprint.
    internal (int X,int Y) PlantedFoot(int x,int foot)
    {
        if((uint)x>=w || (uint)(foot-1)>=h || !IsFace((foot-1)*w+x) && !Tile(x,foot-1).Water)return (x,foot);
        for(int y=foot;y<=Math.Min(h,foot+12);y++)
        {
            int low=-1,mid=-1,high=-1;
            for(int u=Math.Max(0,x-4);u<=Math.Min(w-1,x+4);u+=2)
            {
                int i=(y-1)*w+u;
                if(IsFace(i) || IsRamp(i) || Tile(u,y-1).Water)continue;
                low=mid;mid=high;high=u;
                if(low>=0 && high-low<=6 && Math.Abs(Support(low,y)-Support(mid,y))<=1 &&
                    Math.Abs(Support(high,y)-Support(mid,y))<=1)return (mid,y);
            }
        }
        return (x,foot);
    }

    // Keep projection, picking and layer paint on the same source of
    // support. An explicit map height is independent of editor annotations.
    bool[]? reserved;
    bool[]? covered;
    bool Reserved(int x,int y)=>reserved?[y/16*columns+x/16]==true;

    void ReserveSurfaces(Frame frame,bool composite)
    {
        for(int i=0;i<tiles.Length;i++)
        {
            var tile=tiles[i];
            // Track beds have their own lower support. Explicit surfaces,
            // doors and water still keep their layer. An inferred site height
            // cannot displace a structural sprite, reviewed or otherwise.
            int tx=frame.Area.X/16+i%columns,ty=frame.Area.Y/16+i/columns;
            if(!tile.Water && !tile.Deck && !tile.CliffOpening &&
                !tile.MineCeiling && !tile.SurfaceZ.HasValue && frame.TerrainSprites is { } map &&
                (map.HasAssignment(tx,ty) || Landscape?.At(tx,ty).Asset is {Barrier:true}))continue;
            if(tile.TrackSupport!=0 || (composite && NeedsSupport(tile)) || (tile.SiteSurface && tile.SurfaceZ.HasValue && !tile.Water && !tile.Deck))
                (reserved??=new bool[tiles.Length])[i]=true;
        }
    }

    // Courses rise towards smaller Y. Keep all support south of the
    // first dependency, one connecting course above it and both shoulders.
    // Before that boundary the visible sprite is the only surface writer.
    void PlanSurfaces(Frame frame)
    {
        int course=(WalkLevels.Rise+15)/16*16;
        var first=Enumerable.Repeat(h,columns).ToArray();
        covered=new bool[tiles.Length];
        for(int j=0;j<tiles.Length;j++)
        {
            int x=j%columns,y=j/columns;
            var t=tiles[j];
            int tx=x+frame.Area.X/16,ty=y+frame.Area.Y/16;
            covered[j]=!Reserved(x*16,y*16) && !t.Water && !t.Deck && !t.CliffOpening && !t.MineCeiling &&
                t.SurfaceZ==null && (uint)tx<Landscape!.Width && (uint)ty<Landscape.Height &&
                Landscape.Layers(tx,ty) is not {Complete:false};
            if(first[x]==h && (!covered[j] || t.Material!=null || t.Stair!=0))
                first[x]=Math.Max(0,16*y-course);
        }
        var owned=(int[])first.Clone();
        for(int x=0;x<columns;x++)
        {
            if(x>0)owned[x]=Math.Min(owned[x],first[x-1]);
            if(x+1<columns)owned[x]=Math.Min(owned[x],first[x+1]);
        }
        // A support may be sampled across a dry/wet or placement boundary.
        // Keep its one-tile neighbourhood even under opaque tiles.
        var interior=(bool[])covered.Clone();
        for(int j=0;j<tiles.Length;j++)
        {
            if(covered[j])continue;
            int x=j%columns,y=j/columns;
            for(int v=Math.Max(0,y-1);v<=y+1 && v*columns<tiles.Length;v++)
            for(int u=Math.Max(0,x-1);u<=x+1 && u<columns;u++)
                interior[v*columns+u]=false;
        }
        world.ProtectColumns(owned,w,covered,interior);
    }

    // A surveyed cliff can replace the crest that sourced a field ramp.
    // Its downhill tail must not survive alone across the path below.
    // Walk only infill, never stairs, artist-specified grades or rock.
    HashSet<int>? DetachedFill(SpriteLandscape world,MapWindow area)
    {
        if(reserved==null)return null;
        int left=area.X/16,top=area.Y/16;
        var seen=new HashSet<int>();
        var detached=new HashSet<int>();
        var group=new List<int>();
        for(int i=0;i<tiles.Length;i++)
        {
            if(reserved[i] || !world.ShelfFill(left+i%columns,top+i/columns) || !seen.Add(i))continue;
            group.Clear();
            group.Add(i);
            bool anchored=false,cut=false;
            for(int j=0;j<group.Count;j++)
            {
                int k=group[j],x=left+k%columns,y=top+k/columns;
                var p=world.At(x,y);
                if(p.Asset!=null || world.Layers(x,y)!=null ||
                   world.Approach(x,y) is not {Length:256} grid ||
                   grid.Any(c=>Math.Max(c.Top,c.Bottom)>=p.Z+SpriteTile.Rise-.01f))anchored=true;
                Visit(x-1,y);Visit(x+1,y);Visit(x,y-1);Visit(x,y+1);
            }
            if(cut && !anchored)detached.UnionWith(group);

            void Visit(int x,int y)
            {
                if((uint)x>=world.Width || (uint)y>=world.Height || !world.ShelfFill(x,y))return;
                int k=(y-top)*columns+x-left;
                if((uint)(x-left)>=columns || y<top || k>=tiles.Length){anchored=true;return;}
                if(reserved[k])cut=true;
                else if(seen.Add(k))group.Add(k);
            }
        }
        return detached;
    }

    internal bool StructuralContact(int x,int y)
    {
        if(Landscape==null)return false;
        if(Reserved(x,y))
        {
            var tile=Tile(x,y);
            return IsFace(y*w+x) || tile.Cliff!=null || tile.TrackSupport ==TrackBeds.Shelter;
        }
        return Landscape.At((x+layerX)/16,(y+layerY)/16).Asset?.Barrier==true;
    }
    // On-demand diagnostic. Compare shared vertices, not pixel centres
    // on a sloping field. Emit one record per tile border.
    internal IEnumerable<(int X,int Y,bool South,float Step)> DrySteps()
    {
        if(Landscape==null)yield break;
        bool Dry(int x,int y)
        {
            int i=y*w+x;
            return !StructuralContact(x,y) && !Bank(i) && !OpenWater(i) && !Plank(i) &&
                !IsRamp(i) && !IsFace(i) && !PortalSurface(x,y) && CoastAt(x,y)==null &&
                !Tile(x,y).Water;
        }
        for(int y=0;y<h;y+=16)
        for(int x=0;x<w;x+=16)
        for(int d=0;d<2;d++)
        {
            bool south=d==1;
            float gap=0;
            for(int k=0;k<16;k++)
            {
                int a=x+(south?k:15),b=y+(south?15:k);
                if(a+1-d>=w || b+d>=h || !Dry(a,b) || !Dry(a+1-d,b+d))continue;
                int i=b*w+a;
                if(south)
                {
                    for(int u=0;u<=1;u++)
                        gap=Math.Max(gap,Math.Abs(GroundEdge(i,a+u,b,u-.5f).Bottom.Z-
                            GroundEdge(i+w,a+u,b+1,u-.5f).Top.Z));
                }
                else
                {
                    var l=GroundEdge(i,a+1,b,.5f);
                    var r=GroundEdge(i+1,a+1,b,-.5f);
                    gap=Math.Max(gap,Math.Max(Math.Abs(l.Top.Z-r.Top.Z),Math.Abs(l.Bottom.Z-r.Bottom.Z)));
                }
            }
            if(gap>.01f)yield return ((x+layerX)/16,(y+layerY)/16,south,gap);
        }
    }
    internal bool SplitAt(int x,int y)=>Landscape?.Layers((x+layerX)/16,(y+layerY)/16)!=null &&
        !Reserved(x,y);
    internal bool LayerAt(int x,int y,out SpriteLayer layer)
    {
        layer=default;
        if(Landscape==null || (uint)x>=w || (uint)y>=h)return false;
        if(Reserved(x,y))return false;
        int tx=(x+layerX)/16,ty=(y+layerY)/16,i=y*w+x;
        if(distance[i]!=0 || Plank(i) || Bank(i) || CoastAt(x,y)!=null || PortalSurface(x,y))return false;
        if(Landscape.Layers(tx,ty) is { } split)
        {
            if(!split.Covered(LayerPixel(x,y)))return false;
            layer=split.At(LayerPixel(x,y)).Layer;
        }
        else
        {
            if(Landscape.Source(tx,ty) is not { } source || !source.Tile.Barrier && !source.Tile.StoneFoot && !IsRamp(i))return false;
            layer=source;
        }
        return layer.Ink!=null;
    }
    internal bool LayerMaterial(int x,int y,out Material material)
    {
        material=default;
        if(!LayerAt(x,y,out var layer))return false;
        material=Scene.ReviewMaterial(layer.Finish(LayerPixel(x,y),IsRamp(y*w+x)),layer.Color(LayerPixel(x,y)));
        return true;
    }
    internal int LayerPixel(int x,int y)=>((y+layerY)&15)*16+((x+layerX)&15);
    // Soil behind a return is part of the stair landing. Its plan-space
    // heights come from the same physical support used by the exposed path.
    readonly Dictionary<int,BankCell> landingSoil=new();
    readonly Dictionary<int,float> landingFeet=new();
    internal IReadOnlyDictionary<int,BankCell> LandingSoil=>landingSoil;
    internal readonly List<TileInstance> Instances=new();
    bool[]? instanced;
    internal bool Instanced(int x,int y)=>instanced?[y/16*columns+x/16]==true;

    // Height view, foot support and the two renderers all read this
    // translated slice of the same map. Partial cells at a capture edge
    // use the ordinary patch emitter with the asset's original corners.
    void ProjectLandscape(Frame frame,SpriteLandscape world,bool composite=false)
    {
        var area=frame.Area;
        layerX=area.X;layerY=area.Y;
        if(frame.World.PortalStone!=null)portalRear=BackwoodsPortal.Rear(frame.Reconstruction.CliffRise);
        if(!composite && (frame.Profiles!=null || frame.World.Coast!=null))
        {
            this.world.Rule=SurfaceRule.Shore;
            BuildBanks(frame);
        }
        this.world.Rule=SurfaceRule.Sprite;
        if(frame.Profiles?.TownRiverInk!=null)PrepareTownPool(area);
        var detached=DetachedFill(world,area);
        var skins=LandscapeTiers(frame,world) is { } levels?new SpriteTile.GroundSkins(levels,w,h):null;
        instanced=new bool[tiles.Length];
        for(int ty=Math.Max(0,area.Y/16);ty<world.Height && ty*16<area.Y+h;ty++)
        for(int tx=Math.Max(0,area.X/16);tx<world.Width && tx*16<area.X+w;tx++)
        {
            var placement=world.At(tx,ty);
            var asset=placement.Asset;
            var split=world.Layers(tx,ty);
            var source=world.Source(tx,ty);
            int z=placement.Z;
            bool grade=world.Grade(tx,ty,out var landing);
            var surface=world.Surface(tx,ty);
            int left=tx*16-area.X,top=ty*16-area.Y;
            if(Reserved(Math.Max(0,left),Math.Max(0,top)))continue;
            bool whole=left>=0 && top>=0 && left+16<=w && top+16<=h && (left&15)==0 && (top&15)==0;
            var apron=detached?.Contains(top/16*columns+left/16)==true?null:world.Approach(tx,ty);
            var run=world.ReturnAt(tx,ty);
            var spill=frame.World.Fall?.Curtain(left,top);
            if(spill!=null && (Tile(Math.Max(0,left),Math.Max(0,top)).SiteSurface ||
                Tile(Math.Max(0,left),Math.Max(0,top)).Deck))spill=null;
            bool approach=apron!=null;
            SpriteLandscape.Stair? tread=null;
            if(asset==null && whole)
            {
                foreach(var flight in world.Flights)
                {
                    if(tx*16<flight.X || tx*16>=flight.X+flight.Width || ty*16>=flight.Bottom ||
                        ty*16+16<=flight.Top)continue;
                    approach=true;
                    if(ty*16>=flight.Top && surface?.Kind==ReliefKind.Flight &&
                        ty*16+surface.TreadEnd==Math.Min(flight.Bottom,ty*16+16))
                        tread=flight;
                    break;
                }
            }
            var skin=skins!=null && left>=0 && top>=0 && !approach && asset==null && !grade &&
                split==null?skins.Fit(left,top):null;
            for(int y=Math.Max(0,top);y<Math.Min(h,top+16);y++)
            for(int x=Math.Max(0,left);x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                // The tunnel spans three layers. Its arch owns this strip,
                // so leave room for the tunnel model and omit the tile body.
                if(PortalSurface(x,y)){whole=false;continue;}
                // Before lifting the upstream pool or replacing its bed,
                // preserve the opaque lip outside the animated coverage.
                bool lip=asset?.Front==true && frame.World.Fall is { } drop &&
                    drop.ExposedBank(x,y) && source is { Ink:not null } stone &&
                    stone.Solid((y-top)*16+x-left) && !Plank(i) && !Tile(x,y).Deck &&
                    !Tile(x,y).SiteSurface && !Tile(x,y).SurfaceZ.HasValue;
                if(lip)
                {
                    distance[i]=0;
                }
                else if(spill!=null)
                {
                    // Continue solid rock immediately behind the falling
                    // sheet. Keep both pools out of the vertical strip.
                    float high=spill.Point(0,y-spill.Y).Z-.25f;
                    float low=spill.Point(0,y+1-spill.Y).Z-.25f;
                    distance[i]=0;
                    SurveyCell(x,y,new(high,high,low,low),true);
                    whole=false;
                    continue;
                }
                bool falls=asset!=null && frame.Profiles?.TownRiverInk!=null && TownRiverCliff.Falling(x+area.X,y+area.Y,frame.World.Fall!=null);
                if(!lip && (LiftPool(x,y,x+area.X,y+area.Y) || Plank(i) || CoastAt(x,y)!=null || !falls && (Bank(i) || distance[i]!=0)))
                {
                    if(placement.Level<0 && !Plank(i) && Tile(x,y).WaterZ==null)
                    {
                        shoreLevels??=new short[tiles.Length];
                        // A shore follows its field. A stone's local
                        // seating adjustment cannot tilt the water.
                        short level=(short)(placement.Level*SpriteTile.Rise);
                        shoreLevels[y/16*columns+x/16]=level;
                        this.world.MountBed(i,level);
                    }
                    whole=false;
                    continue;
                }
                if(asset==null)
                {
                    int index=(y-top)*16+x-left;
                    if(apron!=null && index<apron.Length)
                        SurveyCell(x,y,apron[index],false);
                    else if(grade)
                    {
                        int u=x-left,row=y+area.Y;
                        SurveyCell(x,y,new(landing.Z(u,row),landing.Z(u+1,row),
                            landing.Z(u+1,row+1),landing.Z(u,row+1)),false);
                    }
                    else if(skin!=null)
                    {
                        var c0=skin.Cell(x-left,y-top);
                        SurveyCell(x,y,new(z+c0.A,z+c0.B,z+c0.C,z+c0.D),false);
                    }
                    else if(composite)SurveyLevel(x,y,z);
                    else elevation[i]=(short)z;
                    continue;
                }
                if(falls)distance[i]=0;
                if(split!=null)
                {
                    if(!split.Covered((y-top)*16+x-left))continue;
                    ref readonly var part=ref split.At((y-top)*16+x-left);
                    var a=part.Mesh.Cell(x-left,y-top);
                    float level=part.Z+(part.Layer.Tile.Barrier?placement.Infill:0);
                    // The sprite mask selects colour. A fragment of rock
                    // paint on the approach still has a walkable floor.
                    bool ground=run.HasValue && asset?.Boundary is { } boundary &&
                        (boundary.Rear || boundary.South>=0);
                    // A solid lip can be painted across the stair opening.
                    // Keep its indexed surface and the approach's independent support.
                    if(run is { } approachRun && asset?.Boundary is {Rear:true} lipEdge &&
                        y-top<lipEdge.FirstUpper(x-left) && part.Layer.Tile.Barrier)
                        landingFeet[i]=approachRun.Surface(x+area.X,y+area.Y).Bottom;
                    if(part.Stair && (!ground || y+area.Y>=run!.Value.Top) &&
                        a.A==a.B && a.C==a.D && (a.A>a.D || a.A==a.D && a.A>0 &&
                            world.OnStep(tx,ty,y+area.Y)))SetIncline(i,level+a.A,level+a.D);
                    else SurveyCell(x,y,new(a.A+level,a.B+level,a.C+level,a.D+level),
                        !ground && part.Layer.Tile.Barrier);
                    continue;
                }
                var c=placement.Cell(x-left,y-top);
                float mount=placement.Mount;
                SurveyCell(x,y,new(c.A+mount,c.B+mount,c.C+mount,c.D+mount),asset!=null);
            }
            if(asset?.Boundary is { Rear:true } edge)
            {
                // The native shelf break anchors the lower floor, even
                // where a layer above conceals the walking surface.
                for(int u=0;u<16;u++)
                {
                    int v=run is { } steps && split!=null && source is { } rock
                        ?rock.Lip(edge,steps,u):edge.FirstUpper(u);
                    int x=left+u,y=top+v;
                    if(v>=16 || (uint)x>=w || y<=0 || y>=h)continue;
                    int i=y*w+x;
                    if(Bank(i) || Bank(i-w) || Plank(i) || Plank(i-w) || distance[i]!=0 || distance[i-w]!=0)continue;
                    float shelf=run.HasValue?GroundEdge(i,x,y,-.5f).Top.Z:z+SpriteTile.Rise;
                    if(!run.HasValue && Height(i)!=shelf)continue;
                    float lower=landingFeet.TryGetValue(i-w,out float foot)?foot:HasCorners(i-w)?Corners(i-w).Bottom:Height(i-w);
                    if(lower>=shelf)continue;
                    stairShoulderBacks[i]=(int)MathF.Round(shelf);
                    if(run is { } landingRun && frame.TerrainSprites!.BackFloor(tx,ty)!=null)
                    {
                        float HeightAt(int u,int v)=>landingRun.Ground(area.X+u,area.Y+v);
                        int start=Math.Max(0,y+(int)MathF.Ceiling(lower-.5f));
                        for(int v0=start;v0<Math.Min(h,y+shelf);v0++)
                            landingSoil[v0*w+x]=new(HeightAt(x,v0),HeightAt(x+1,v0),
                                HeightAt(x+1,v0+1),HeightAt(x,v0+1));
                    }
                    // Front-layer turf is painted OVER feet still on the
                    // path behind it. Only the actor support changes here.
                    if(!run.HasValue && source?.Source.Layer=="Front")
                        for(int j=y;j<Math.Min(h,top+16);j++)
                            farmFeet[j*w+x]=(short)MathF.Round(lower);
                }
            }
            if(!whole)continue;
            if(asset==null && split==null && surface?.Kind==ReliefKind.Floor)
            {
                if(apron is {Length:256} && apron[0].A is float height &&
                    apron.All(c=>c.A==height && c.B==height && c.C==height && c.D==height))
                {
                    instanced[top/16*columns+left/16]=true;
                    Instances.Add(new(surface,surface.Body,new(left,top+height,height)){Source=source});
                    continue;
                }
                if(apron==null && grade && landing.Crest==landing.Start &&
                    SpriteTile.GroundSlope(landing.Left-landing.Right) is { } slope)
                {
                    instanced[top/16*columns+left/16]=true;
                    float low=Math.Min(landing.Left,landing.Right);
                    Instances.Add(new(surface,slope,new(left,top+low,low)){Source=source});
                    continue;
                }
            }
            if(grade)continue;
            if(split!=null)
            {
                instanced[top/16*columns+left/16]=true;
                foreach(var part in split.Parts)
                {
                    float mount=part.Z+(part.Layer.Tile.Barrier?placement.Infill:0);
                    Instances.Add(new(part.Layer.Tile,part.Mesh,new(left,top+mount,mount)){Source=part.Layer});
                }
                continue;
            }
            float offset=placement.Mount;
            if(tread.HasValue)
            {
                asset=surface;
                offset=tread.Value.Profile(ty*16+16);
            }
            else if(!approach && surface?.Kind==ReliefKind.Floor)asset??=surface;
            if(asset!=null)
            {
                instanced[top/16*columns+left/16]=true;
                var origin=new Vector3(left,top+offset,offset);
                Instances.Add(new(asset,skin??asset.Body,origin){Source=source});
            }
        }
        WaterPixels.RemoveAll(i=>distance[i]==0);
        foreach(var stairs in world.Flights)
        {
            int left=stairs.X-area.X,top=stairs.Top-area.Y,bottom=stairs.Bottom-area.Y;
            if(left>=w || left+stairs.Width<=0 || top>=h || bottom<=0)continue;
            if(Reserved(Math.Max(left,0),Math.Max(top,0)))continue;
            Ramps.RemoveAll(r=>r.Left<left+stairs.Width && r.Right>left && r.Bottom>top && r.Top<bottom);
            Ramps.Add(new(left,left+stairs.Width,top,bottom,stairs.Low+SpriteTile.Rise,stairs.Low,bottom,bottom)
                {High=stairs.Low+stairs.Rise});
            for(int y=Math.Max(0,top);y<Math.Min(h,bottom);y++)
            {
                float a=stairs.Profile(y+area.Y),b=stairs.Profile(y+area.Y+1);
                for(int x=Math.Max(0,left);x<Math.Min(w,left+stairs.Width);x++)
                {
                    int i=y*w+x;
                    if(Reserved(x,y) || world.At((area.X+x)/16,(area.Y+y)/16).Asset!=null || distance[i]!=0 || Bank(i) || Plank(i))continue;
                    SetIncline(i,a,b);
                }
            }
        }

    }
}
