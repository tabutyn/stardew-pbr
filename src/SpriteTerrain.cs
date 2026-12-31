using System.Numerics;

namespace StardewPBR;

internal sealed partial class Terrain
{
    internal readonly SpriteLandscape? Landscape;
    internal readonly record struct TileInstance(SpriteTile Asset,SpriteTile.Piece Part,Vector3 Offset)
    {
        internal SpriteLayer? Source {get;init;}=null;
    }

    int layerX,layerY,portalRear;
    bool PortalSurface(int x,int y)=>portalRear!=0 && x+layerX is >=BackwoodsPortal.West and <BackwoodsPortal.East &&
        y+layerY>=portalRear && y+layerY<BackwoodsPortal.Foot;
    internal static bool SiteOwned(TileInfo t)=>t.SiteSurface || t.MineCeiling || t.CliffOpening || t.GorgeBed ||
        t.QuarryLanding || t.WestGorgeLanding || t.QuarryShoulder || t.GorgeSpur || t.QuarryEastSide ||
        t.NativeGrade!=null || t.NativeWalk!=null || t.BusStopBluff || t.BeachPier || t.TunnelSide!=0 ||
        t.MeadowCliff || t.MeadowCreek || t.BeachEastReturn || t.WildernessRim || t.RiverlandRim!=0 ||
        t.RailBluffBand!=0 || t.WildernessPerimeter || t.HilltopCreek || t.HilltopShoulder ||
        t.GroveTerrace || t.GroveEastShelf || t.GroveSand || t.MeadowBridge || t.MeadowBridgeLanding ||
        t.FourCornersPond || t.FourCornersWest || t.FourCornersCenter ||
        t.IslandOutlet || t.IslandOutletShell || t.IslandShore || t.IslandTrailReturn || t.IslandSandCrossing ||
        t.IslandCavern || t.IslandCavernShrub || t.IslandEastReturn || t.IslandEastShelf ||
        t.TreehouseWall || t.TreehouseTread || t.EastApron || t.ArchFoot!=0 ||
        t.IslandWestLanding || t.IslandSoutheastCliff || t.SurfaceZ.HasValue || t.Material.HasValue;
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
    void ReserveSurface(int x,int y)=>(reserved??=new bool[tiles.Length])[y/16*columns+x/16]=true;
    bool Reserved(int x,int y)=>reserved?[y/16*columns+x/16]==true;

    void ReserveSurfaces(bool composite)
    {
        for(int i=0;i<tiles.Length;i++)
        {
            var tile=tiles[i];
            if((composite && SiteOwned(tile)) || (tile.SiteSurface && tile.SurfaceZ.HasValue && !tile.Water && !tile.Deck))
                (reserved??=new bool[tiles.Length])[i]=true;
        }
        if(composite && HasElevationEdits)
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
                if(Edited(y*w+x))(reserved??=new bool[tiles.Length])[y/16*columns+x/16]=true;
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
                if(p.Asset!=null || p.Transition!=null || world.Layers(x,y)!=null ||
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
            return IsFace(y*w+x) || tile.Cliff!=null || tile.RailBluffBand==RailBasin.Rim;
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
    internal bool LayerPaint(int x,int y)=>SplitAt(x,y) ||
        Landscape!=null && !Reserved(x,y) && Landscape.ContinuedFloor((x+layerX)/16,(y+layerY)/16);
    internal bool LayerAt(int x,int y,out SpriteLayer layer)
    {
        layer=default;
        if(Landscape==null || (uint)x>=w || (uint)y>=h)return false;
        if(Reserved(x,y))return false;
        int tx=(x+layerX)/16,ty=(y+layerY)/16,i=y*w+x;
        if(distance[i]!=0 || Plank(i) || Bank(i) || CoastAt(x,y)!=null || PortalSurface(x,y))return false;
        if(Landscape.Layers(tx,ty) is { } split)layer=split.At(LayerPixel(x,y)).Layer;
        else
        {
            if(Landscape.Source(tx,ty) is not { } source || !source.Tile.Barrier && !source.Tile.StoneFoot && !IsRamp(i) && !Landscape.ContinuedFloor(tx,ty))return false;
            layer=source;
        }
        return layer.Ink!=null;
    }
    internal bool LayerMaterial(int x,int y,out Material material)
    {
        material=default;
        if(!LayerAt(x,y,out var layer))return false;
        material=Scene.ReviewMaterial(layer.MaterialKind(IsRamp(y*w+x)),layer.Color(LayerPixel(x,y)));
        return true;
    }
    internal int LayerPixel(int x,int y)=>((y+layerY)&15)*16+((x+layerX)&15);

    // The first covered row is the start of the hidden ground. Its end
    // is the vertical plane of the rear wall, in world coordinates. Keep
    // the sampled paths for floor queries, side closures and both renderers.
    internal readonly record struct RearStrip(Vector3[] West,Vector3[] East)
    {
        // Interpolate Z only. Interpolating all three components can
        // move an integer column off the common edge by a float ulp.
        internal static Vector3 AtY(Vector3 a,Vector3 b,float y)=>
            new(a.X,y,a.Z+(b.Z-a.Z)*((y-a.Y)/(b.Y-a.Y)));

        internal static float Height(Vector3[] path,float y)
        {
            for(int j=1;j<path.Length;j++)
            {
                var a=path[j-1];
                var b=path[j];
                if(y>b.Y)continue;
                if(y<=a.Y)return a.Z;
                if(y==b.Y)return b.Z;
                return AtY(a,b,y).Z;
            }
            return path[^1].Z;
        }

        internal int Count=>Math.Max(West.Length,East.Length)-1;
        internal (Vector3 A,Vector3 B,Vector3 C,Vector3 D) Quad(int index)
        {
            int w=West.Length-1,e=East.Length-1;
            return (West[Math.Min(index,w)],East[Math.Min(index,e)],
                East[Math.Min(index+1,e)],West[Math.Min(index+1,w)]);
        }
    }

    readonly Dictionary<int,RearStrip> stairFloors=new();
    internal bool StairFloor(int i,out RearStrip floor)=>stairFloors.TryGetValue(i,out floor);
    readonly Dictionary<int,Vector3[]> rearCorners=new();
    internal bool RearCorner(int i,out Vector3[] path)=>rearCorners.TryGetValue(i,out path!);

    Vector3[] HiddenPath(Vector3 start,int lip,float wall,SpriteLandscape.Stair? flight)
    {
        var end=new Vector3(start.X,wall,start.Z);
        if(!flight.HasValue || lip+layerY>=flight.Value.Top || start.Y>=wall)
            return new[]{start,end};
        var run=flight.Value;
        var path=new List<Vector3>{start};
        // Sample on the very same rows as the exposed approach. Adjacent
        // triangles then share vertices right up to the fractional cut.
        for(int row=lip+1;;row++)
        {
            float z=run.Approach((int)start.X+layerX,row+layerY);
            var next=new Vector3(start.X,row+z,z);
            var last=path[^1];
            if(next.Y<=last.Y)continue;
            if(next.Y>=wall)
            {
                path.Add(next.Y==wall?next:RearStrip.AtY(last,next,wall));
                return path.ToArray();
            }
            path.Add(next);
        }
    }

    internal readonly List<TileInstance> Instances=new();
    bool[]? instanced;
    internal bool Instanced(int x,int y)=>instanced?[y/16*columns+x/16]==true;

    // Height view, foot support and the two renderers all read this
    // translated slice of the same map. Partial cells at a capture edge
    // use the ordinary patch emitter with the asset's original corners.
    void ProjectLandscape(Frame frame,SpriteLandscape world,bool composite=false)
    {
        if(!composite)ReserveSurfaces(false);
        var area=frame.Area;
        layerX=area.X;layerY=area.Y;
        if(frame.World.PortalStone!=null)portalRear=BackwoodsPortal.Rear(frame.Reconstruction.CliffRise);
        if(!composite && (frame.Profiles!=null || frame.World.Coast!=null))BuildBanks(frame);
        if(frame.Profiles?.TownRiverInk!=null)PrepareTownPool(area);
        var detached=DetachedFill(world,area);
        var skins=LandscapeTiers(frame,world) is { } levels?new SpriteTile.GroundSkins(levels,w,h):null;
        instanced=new bool[tiles.Length];
        var turns=new List<(int X,int Y,bool West,Vector3[] Path,int SideEnd)>();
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
            // A snow skin is a shared Back-sprite mesh. Never emboss
            // a bridge seat, inclined approach or superimposed object.
            SpriteTile.Piece? snow=null;
            if(whole && !grade && !approach && asset==null && split==null && placement.Transition==null &&
                source is {Ink:{ } paint,Tile.Kind:ReliefKind.Floor} && surface!=null &&
                Tile(left,top) is {GroundFinish:GroundRelief.Finish.Snow,Water:false,Deck:false,SurfaceZ:null} &&
                CoastAt(left,top)==null &&
                (top+16>=h || Tile(left,top+16).SurfaceZ==null) &&
                (top==0 || Tile(left,top-16).SurfaceZ==null) &&
                (left+16>=w || Tile(left+16,top).SurfaceZ==null) &&
                (left==0 || Tile(left-16,top).SurfaceZ==null))
                snow=SpriteTile.Powder(paint);
            var skin=skins!=null && left>=0 && top>=0 && !approach && asset==null && !grade &&
                placement.Transition==null && split==null?skins.Fit(left,top,snow):snow;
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
                    banks.Remove(i);
                }
                else if(spill!=null)
                {
                    // Continue solid rock immediately behind the falling
                    // sheet. Keep both pools out of the vertical strip.
                    float high=spill.Point(0,y-spill.Y).Z-.25f;
                    float low=spill.Point(0,y+1-spill.Y).Z-.25f;
                    distance[i]=0;
                    SetHilltopCell(x,y,new(high,high,low,low),true);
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
                        elevation[i]+=level;
                    }
                    whole=false;
                    continue;
                }
                if(asset==null && placement.Transition==null)
                {
                    int index=(y-top)*16+x-left;
                    if(apron!=null && index<apron.Length)
                        SetHilltopCell(x,y,apron[index],false);
                    else if(grade)
                    {
                        int u=x-left,row=y+area.Y;
                        SetHilltopCell(x,y,new(landing.Z(u,row),landing.Z(u+1,row),
                            landing.Z(u+1,row+1),landing.Z(u,row+1)),false);
                    }
                    else if(skin!=null)
                    {
                        var c0=skin.Cell(x-left,y-top);
                        SetHilltopCell(x,y,new(z+c0.A,z+c0.B,z+c0.C,z+c0.D),false);
                    }
                    else if(composite)SetHilltopFlat(x,y,z);
                    else elevation[i]=(short)z;
                    continue;
                }
                if(falls)distance[i]=0;
                if(split!=null)
                {
                    ref readonly var part=ref split.At((y-top)*16+x-left);
                    var a=part.Mesh.Cell(x-left,y-top);
                    float level=part.Z+(part.Layer.Tile.Barrier?placement.Infill:0);
                    // The sprite mask selects colour. A fragment of rock
                    // paint on the approach still has a walkable floor.
                    bool ground=run.HasValue && asset?.Boundary is { } boundary &&
                        (boundary.Rear || boundary.South>=0);
                    if(part.Stair && (!ground || y+area.Y>=run!.Value.Top) &&
                        a.A==a.B && a.C==a.D && (a.A>a.D || a.A==a.D && a.A>0 &&
                            world.OnStep(tx,ty,y+area.Y)))SetIncline(i,level+a.A,level+a.D);
                    else SetHilltopCell(x,y,new(a.A+level,a.B+level,a.C+level,a.D+level),
                        !ground && part.Layer.Tile.Barrier);
                    continue;
                }
                var c=placement.Cell(x-left,y-top);
                float mount=placement.Mount;
                SetHilltopCell(x,y,new(c.A+mount,c.B+mount,c.C+mount,c.D+mount),asset!=null);
            }
            if((placement.Return??asset?.Boundary) is { Rear:true } edge)
            {
                // Keep the concealed lower floor and the vertical back
                // keyed to the same native break as the visible shelf.
                for(int u=0;u<16;u++)
                {
                    int v=run is { } steps && split!=null && source is { } rock
                        ?rock.Lip(edge,steps,u):edge.FirstUpper(u);
                    int x=left+u,y=top+v;
                    if(v>=16 || (uint)x>=w || y<=0 || y>=h)continue;
                    int i=y*w+x;
                    if(Bank(i) || Bank(i-w) || Plank(i) || Plank(i-w) || distance[i]!=0 || distance[i-w]!=0)continue;
                    float shelf=run.HasValue || placement.Transition!=null?GroundEdge(i,x,y,-.5f).Top.Z:z+SpriteTile.Rise;
                    if(!run.HasValue && Height(i)!=shelf)continue;
                    float lower=HasCorners(i-w)?Corners(i-w).Bottom:Height(i-w);
                    if(lower>=shelf)continue;
                    stairShoulderBacks[i]=(int)MathF.Round(shelf);
                    // Front-layer turf is painted OVER feet still on the
                    // path behind it. Only the actor support changes here.
                    if(!run.HasValue && source?.Source.Layer=="Front")
                        for(int j=y;j<Math.Min(h,top+16);j++)
                            farmFeet[j*w+x]=(short)MathF.Round(lower);
                    if(!run.HasValue && !edge.Turn)continue;
                    var west=GroundEdge(i-w,x,y-1,-.5f).Bottom;
                    var east=GroundEdge(i-w,x+1,y-1,.5f).Bottom;
                    var strip=new RearStrip(HiddenPath(west,y,y+shelf,run),HiddenPath(east,y,y+shelf,run));
                    if(run.HasValue)stairFloors[i]=strip;
                    if(!edge.Turn)continue;
                    int corner=left+edge.South;
                    if((uint)corner>=w || corner==0 || x!=(edge.South==CliffBoundary.Right?corner-1:corner))continue;
                    var path=x<corner?strip.East:strip.West;
                    // The outside of a closed return is still a rock
                    // wall after the lower surface emerges behind it.
                    int sideEnd=y;
                    if(run is { } flight)
                    {
                        var side=x<corner?flight.East:flight.West;
                        int port=x<corner?flight.X+flight.Width+side.Span:flight.X-side.Span;
                        if(side.Closed && corner+area.X==port)sideEnd+=side.SouthRun;
                    }
                    turns.Add((corner,y,x<corner,path,sideEnd));
                }
            }
            if(!whole || grade)continue;
            if(split!=null)
            {
                instanced[top/16*columns+left/16]=true;
                if(split.TurnSurface is { } turn)
                {
                    Instances.Add(new(asset!,turn,new(left,top+z,z)){Source=source});
                    continue;
                }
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
                Instances.Add(new(asset,skin??placement.FittedFace??placement.Transition??asset.Body,origin){Source=source});
                if(asset.Turn && placement.FittedFace==null)
                {
                    Instances.Add(new(asset,placement.West??asset.West!,origin){Source=source});
                    Instances.Add(new(asset,placement.East??asset.East!,origin){Source=source});
                }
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

        // The neighbouring ground can be a falling tread or a rising
        // field. Follow it until it actually crosses the wall in world Y.
        foreach(var (x,y,west,path,sideEnd) in turns)
        for(int row=y;row<h;row++)
        {
            int i=row*w+x;
            var side=GroundEdge(west?i:i-1,x,row,west?-.5f:.5f);
            if(row>=sideEnd && side.Top.Y>=path[^1].Y)break;
            rearCorners[i]=path;
            if(row+1>=sideEnd && side.Bottom.Y>=path[^1].Y)break;
        }
    }
}
