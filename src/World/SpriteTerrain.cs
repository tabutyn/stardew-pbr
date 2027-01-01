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
    TerrainSpriteMap? mapPaint;
    bool PortalSurface(int x,int y)=>portalRear!=0 && x+layerX is >=BackwoodsPortal.West and <BackwoodsPortal.East &&
        y+layerY>=portalRear && y+layerY<BackwoodsPortal.Foot;
    internal static bool SiteOwned(TileInfo t)=>t.SiteSurface || t.MineCeiling || t.CliffOpening || t.GorgeBed ||
        t.QuarryLanding || t.WestGorgeLanding || t.QuarryShoulder || t.GorgeSpur || t.QuarryEastSide ||
        t.NativeGrade!=null || t.NativeWalk!=null || t.BeachPier || t.Section.HasValue ||
        t.WildernessRim || t.RiverlandRim!=0 ||
        t.TrackSupport!=0 || t.WildernessPerimeter || t.HilltopCreek || t.HilltopShoulder ||
        t.FourCornersPond || t.FourCornersWest || t.FourCornersCenter ||
        t.IslandOutlet || t.IslandOutletShell || t.IslandShore || t.IslandTrailReturn || t.IslandSandCrossing ||
        t.IslandCavern || t.IslandCavernShrub || t.IslandEastReturn || t.IslandEastShelf ||
        t.TreehouseWall || t.TreehouseTread || t.EastApron || t.ArchFoot!=0 ||
        t.IslandSoutheastCliff || t.SurfaceZ.HasValue || t.Material.HasValue;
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

    // SiteOwned requests native input, it does not grant exclusive ownership.
    // A solved layout includes the low fields at zero. Keep the complete
    // landing with the rock even when the camera cuts the rock out of view.
    internal static bool Reserve(TerrainSpriteMap? map,SpriteLandscape? land,int x,int y,TileInfo tile,bool composite)
    {
        if(land!=null && (uint)x<land.Width && (uint)y<land.Height && !tile.Deck &&
            !tile.CliffOpening && !tile.MineCeiling && !tile.FixedHeight)
        {
            // Water can be painted behind a dry face. ProjectLandscape clips
            // individual panels against actual banks, water and deck pixels.
            if(land.At(x,y).Asset is {Barrier:true} &&
                (!tile.Water || tile.WaterZ==null && tile.Material==null))return false;
            if(land.LowLanding(x,y) && tile.WaterZ==null && tile.Material==null)return false;
            if(!tile.Water && map?.HasAssignment(x,y)==true)return false;
            if(composite && land.LinkCount!=0 && !tile.Water && tile.Material==null &&
                tile.Section==null && tile.NativeGrade==null && tile.NativeStair==null &&
                tile.TrackSupport==0 && !tile.Molten && !tile.OrbitBackdrop &&
                land.Surface(x,y)?.Kind==ReliefKind.Floor)return false;
        }
        return composite && SiteOwned(tile) || tile.SiteSurface && tile.SurfaceZ.HasValue && !tile.Water && !tile.Deck;
    }

    void ReserveSurfaces(Frame frame,bool composite)
    {
        for(int i=0;i<tiles.Length;i++)
            if(Reserve(frame.TerrainSprites,Landscape,frame.Area.X/16+i%columns,frame.Area.Y/16+i/columns,tiles[i],composite))
                (reserved??=new bool[tiles.Length])[i]=true;
    }

    // A surveyed cliff can replace the crest that sourced a field ramp.
    // Its downhill tail must not survive alone across the path below.
    // Walk only infill, never stairs, artist-specified grades or rock.
    readonly Dictionary<int,(TerrainCatalog.ReturnFace[] Faces,System.Numerics.Vector3 Offset)> returns=new();
    internal IEnumerable<(TerrainCatalog.ReturnFace[] Faces,System.Numerics.Vector3 Offset)> Returns=>returns.Values.Concat(blocks);
    bool HasReturn(int x,int y)=>returns.ContainsKey(y*Landscape!.Width+x);
    void PlaceReturn(SpriteLandscape land,SpriteLandscape.Placement p,int x,int y,int left,int top)
    {
        if(p.Asset is not {Barrier:true} piece)return;
        if(piece.Front && land.Layers(x,y) is { } layers)
            foreach(var part in layers.Parts)
                if(part.Layer.Tile is {Boundary:{Rear:true}} lip && part.Z<p.Z && part.Z+lip.Maximum==p.Z)
                    blocks.Add((TerrainCatalog.Returns(lip.Key),new(left,top+part.Z,part.Z)));
        var faces=TerrainCatalog.Returns(piece.Key);
        // The walkable landing replaces the lower shelf and its backing.
        // Keep the stone sides where a path turns beneath an upper lip.
        if(land.ReturnAt(x,y)!=null)faces=Array.FindAll(faces,f=>f.A.X==f.C.X);
        if(faces.Length!=0)returns[y*land.Width+x]=(faces,new(left,top+p.Mount,p.Mount));
    }

    HashSet<int>? DetachedFill(SpriteLandscape world,MapWindow area,TerrainSpriteMap map,bool composite)
    {
        if(reserved==null && tiles[0].Plan==null)return null;
        int left=area.X/16,top=area.Y/16;
        var seen=new HashSet<int>();
        var detached=new HashSet<int>();
        var group=new List<int>();
        for(int i=0;i<tiles.Length;i++)
        {
            int u=left+i%columns,v=top+i/columns,first=v*world.Width+u;
            if(reserved?[i]==true || !world.ShelfFill(u,v) || !seen.Add(first))continue;
            group.Clear();
            group.Add(first);
            bool anchored=false,cut=false;
            for(int j=0;j<group.Count;j++)
            {
                int k=group[j],x=k%world.Width,y=k/world.Width;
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
                int k=y*world.Width+x;
                if(tiles[0].Plan is { } plan)
                {
                    if(Reserve(map,world,x,y,plan.At(k),composite)){cut=true;return;}
                }
                else
                {
                    int local=(y-top)*columns+x-left;
                    if((uint)(x-left)>=columns || (uint)local>=tiles.Length){anchored=true;return;}
                    if(reserved?[local]==true){cut=true;return;}
                }
                if(seen.Add(k))group.Add(k);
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
    internal IEnumerable<(int X,int Y,bool South,float Step)> DrySteps(bool includeSupported=false)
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
                    if(!includeSupported && SupportedEnd(l.Top,r.Top) && SupportedEnd(l.Bottom,r.Bottom))continue;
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
        int tx=(x+layerX)/16,ty=(y+layerY)/16,i=y*w+x;
        if(distance[i]!=0 || Plank(i) || Bank(i) || CoastAt(x,y)!=null || PortalSurface(x,y))return false;
        int pixel=LayerPixel(x,y);
        // A separate solver may own the dry floor height. Its reservation
        // cannot suppress the paint on top of the same floor.
        if(Reserved(x,y))
        {
            if(StructuralContact(x,y) || OpenWater(i) || IsRamp(i) || CutGround(i) ||
                mapPaint?.Finish(tx,ty,pixel) is not { } overlay)return false;
            layer=overlay;
            return true;
        }
        SpriteLayer? support=Landscape.Layers(tx,ty) is { } split
            ?split.Covered(pixel)?split.At(pixel).Layer:null
            :Landscape.Source(tx,ty);
        if(mapPaint?.Finish(tx,ty,pixel,support?.Source) is { } paint)
        {
            layer=paint;
            return true;
        }
        if(support is not { } source || Landscape.Layers(tx,ty)==null && !source.Tile.Barrier &&
            !source.Tile.StoneFoot && !IsRamp(i))return false;
        layer=source;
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
    readonly HashSet<int> clippedPanels=new();
    internal bool Instanced(int x,int y)=>instanced?[y/16*columns+x/16]==true ||
        clippedPanels.Count!=0 && clippedPanels.Contains(y*w+x);

    // A doorway or shoreline may replace only part of a tile. Select
    // surviving index pairs from the original placement, including any
    // layer cut. Never hand the entire tile back to the patch generator.
    void PublishCut(SpriteTile tile,SpriteTile.Piece part,SpriteLayer? layer,int x,int y,float z,Func<int,bool> keep)
    {
        var cut=part.Select(keep);
        if(cut.Panels.Length==0)return;
        Instances.Add(new(tile,cut,new(x,y+z,z)){Source=layer});
        foreach(var p in cut.Panels)clippedPanels.Add((y+p.Pixel/16)*w+x+p.Pixel%16);
    }

    // Height view, foot support and the two renderers all read this
    // translated slice of the same map. Partial cells at a capture edge
    // use the ordinary patch emitter with the asset's original corners.
    void ProjectLandscape(Frame frame,SpriteLandscape world,bool composite=false)
    {
        mapPaint=frame.TerrainSprites;
        if(!composite)ReserveSurfaces(frame,false);
        var area=frame.Area;
        layerX=area.X;layerY=area.Y;
        if(frame.World.PortalStone!=null)portalRear=BackwoodsPortal.Rear(frame.Reconstruction.CliffRise);
        if(!composite && (frame.Profiles!=null || frame.World.Coast!=null))BuildBanks(frame);
        PlaceCliffEnds(world,area);
        for(var fall=frame.World.Fall;fall!=null;fall=fall.Next)
            foreach(var side in fall.InletSides(frame.World.InlandWater))
                if(side.X>=0 && side.X<=w && side.Y-side.Z<h && side.Y>0)
                    blocks.Add((TerrainCatalog.Returns(side.Model),new(side.X,side.Y,side.Z)));
        var detached=DetachedFill(world,area,frame.TerrainSprites!,composite);
        var skins=LandscapeTiers(frame,world) is { } levels?new SpriteTile.GroundSkins(levels,w,h):null;
        instanced??=new bool[tiles.Length];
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
            if(!grade && !frame.TerrainSprites!.HasAssignment(tx,ty))
                PlaceReturn(world,placement,tx,ty,left,top);
            int shift=asset==null || LowCourse.Is(asset.Key)?placement.Z:placement.Level*SpriteTile.Rise;
            bool whole=left>=0 && top>=0 && left+16<=w && top+16<=h && (left&15)==0 && (top&15)==0;
            // A continuous Back layer may carry a rock on a higher layer.
            // Give its opaque triangles priority over the matching part of
            // the bank. The remaining cells keep their own fitted surfaces.
            bool wetRock=asset?.Barrier==true && whole && Tile(left,top).Water &&
                mapPaint!.RockOverBed(tx,ty);
            if(wetRock)
            {
                shift=world.Basin(tx,ty,shift);
                if(frame.World.Fall?.Curtain(left,top)==null && !Tile(left,top).Deck)
                    SeatWater(left,top,shift);
            }
            ShoreTile? clippedBank=null;
            bool bedLip=wetRock && !world.EndsOnLand(tx,ty);
            if(wetRock && CoastAt(left,top) is { } bank)
            {
                if(bank.Fitted)
                {
                    clippedBank=bank;
                    (cutBanks??=new ShoreTile?[tiles.Length])[top/16*columns+left/16]=bank;
                }
                if(ReferenceEquals(coast,frame.World.Coast))coast=(ShoreTile?[])coast!.Clone();
                coast![top/16*columns+left/16]=null;
            }
            bool[]? keep=null;
            bool indexed=asset?.Barrier==true && !grade;
            void Exclude(int x,int y)
            {
                whole=false;
                if(!indexed)return;
                keep??=Enumerable.Repeat(true,256).ToArray();
                keep[(y-top)*16+x-left]=false;
            }
            var apron=detached?.Contains(ty*world.Width+tx)==true?null:world.Approach(tx,ty);
            var run=world.ReturnAt(tx,ty);
            var spill=frame.World.Fall?.Curtain(left,top);
            if(spill!=null && (Tile(Math.Max(0,left),Math.Max(0,top)).FixedHeight ||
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
            if(whole && !grade && !approach && asset==null && split==null &&
                source is {Ink:{ } paint,Tile.Kind:ReliefKind.Floor} && surface!=null &&
                Tile(left,top) is {GroundFinish:GroundRelief.Finish.Snow,Water:false,Deck:false,SurfaceZ:null} &&
                CoastAt(left,top)==null &&
                (top+16>=h || Tile(left,top+16).SurfaceZ==null) &&
                (top==0 || Tile(left,top-16).SurfaceZ==null) &&
                (left+16>=w || Tile(left+16,top).SurfaceZ==null) &&
                (left==0 || Tile(left-16,top).SurfaceZ==null))
                snow=SpriteTile.Powder(paint);
            var skin=skins!=null && left>=0 && top>=0 && !approach && asset==null && !grade &&
                split==null?skins.Fit(left,top,snow):snow;
            for(int y=Math.Max(0,top);y<Math.Min(h,top+16);y++)
            for(int x=Math.Max(0,left);x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                // The tunnel spans three layers. Its arch owns this strip,
                // so leave room for the tunnel model and omit the tile body.
                if(PortalSurface(x,y)){Exclude(x,y);continue;}
                // Before lifting the upstream pool or replacing its bed,
                // preserve the opaque lip outside the animated coverage.
                bool lip=asset?.Front==true && frame.World.Fall is { } drop &&
                    drop.ExposedBank(x,y) && source is { Ink:not null } stone &&
                    stone.Solid((y-top)*16+x-left) && !Plank(i) && !Tile(x,y).Deck &&
                    !Tile(x,y).FixedHeight;
                if(lip)
                {
                    distance[i]=0;
                }
                else if(spill!=null)
                {
                    // Continue solid rock immediately behind the falling
                    // sheet. Keep both pools out of the vertical strip.
                    float high=spill.Point(0,y-spill.Y).Z;
                    float low=spill.Point(0,y+1-spill.Y).Z;
                    distance[i]=0;
                    this.world.Stage=SurfaceInput.Waterfall;
                    SurveyCell(x,y,new(high,high,low,low),true);
                    this.world.Stage=SurfaceInput.Sprite;
                    Exclude(x,y);
                    continue;
                }
                if(wetRock && !Plank(i))
                {
                    int local=(y-top)*16+x-left;
                    var overlay=split==null?source:split.Covered(local)?split.At(local).Layer:null;
                    if(overlay is {Ink:not null,Tile.Barrier:true,Source.Layer:not "Back"} && overlay.Value.Solid(local))
                    {
                        // The low side painted into a rim belongs to the
                        // underlying surface. Let a continuous bank or
                        // open bed carry it instead of cutting a dry step.
                        bool low=bedLip && (distance[i]!=0 || clippedBank!=null) && overlay.Value.Tile is {Front:false,Boundary:not null} &&
                            world.Socket(x+area.X,y+area.Y).Center<=shift;
                        if(!low)
                        {
                            lip=true;
                            distance[i]=0;
                        }
                    }
                }
                // A dry centre can sit on a sloping panel. Retain the
                // bank under the cutout right up to its painted edge.
                if(!lip && clippedBank!=null && !Plank(i) && !Bank(i) && distance[i]==0)
                {
                    this.world.Stage=SurfaceInput.Shore;
                    SetBank(i,clippedBank.Sample(x-left,y-top));
                    this.world.Stage=SurfaceInput.Sprite;
                }
                if(!lip && (Plank(i) || CoastAt(x,y)!=null || Bank(i) || distance[i]!=0))
                {
                    if(shift!=0 && !Plank(i) && Tile(x,y).WaterZ==null)
                    {
                        shoreLevels??=new short[tiles.Length];
                        // A shore follows its field. A stone's local
                        // seating adjustment cannot tilt the water.
                        short level=(short)shift;
                        shoreLevels[y/16*columns+x/16]=level;
                        elevation[i]+=level;
                    }
                    Exclude(x,y);
                    continue;
                }
                if(asset==null)
                {
                    // An actual tread occupies part of the floor stamp. Keep
                    // its support and omit the overlapping flat instance.
                    if(composite && !approach && !grade && IsRamp(i)){Exclude(x,y);continue;}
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
                var slope=world.LandingBank(tx,ty,placement,edge,run);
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
                    float shelf=run.HasValue?GroundEdge(i,x,y,-.5f).Top.Z:z+asset.Maximum;
                    if(!run.HasValue && Height(i)!=shelf)continue;
                    float lower=landingFeet.TryGetValue(i-w,out float foot)?foot:HasCorners(i-w)?Corners(i-w).Bottom:Height(i-w);
                    if(lower>=shelf)continue;
                    stairShoulderBacks[i]=(int)MathF.Round(shelf);
                    if(run is { } landingRun && frame.TerrainSprites!.BackFloor(tx,ty)!=null)
                    {
                        float HeightAt(int u,int v)
                        {
                            float ground=landingRun.Ground(area.X+u,area.Y+v);
                            return slope==null?ground:slope.At(u+area.X,v+area.Y,ground);
                        }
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
            if(!whole)
            {
                if(!indexed)continue;
                keep??=Enumerable.Repeat(true,256).ToArray();
                for(int p=0;p<256;p++)
                    keep[p]&=(uint)(left+p%16)<w && (uint)(top+p/16)<h;
                if(split==null)PublishCut(asset!,asset!.Body,source,left,top,placement.Mount,p=>keep[p]);
                else foreach(var part in split.Parts)
                    PublishCut(part.Layer.Tile,part.Mesh,part.Layer,left,top,
                        part.Z+(part.Layer.Tile.Barrier?placement.Infill:0),p=>keep[p]);
                continue;
            }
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
            Ramps.Add(new(left,left+stairs.Width,top,bottom,stairs.Low+stairs.Course,stairs.Low,bottom,bottom)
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
