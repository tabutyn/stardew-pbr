using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal sealed partial class Terrain
{
    internal readonly record struct AuthoredWall(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 Normal);
    readonly record struct EditedSample(BankCell Heights,float Depth,bool Wall);
    bool[]? editedGround;
    ElevationField? editedField;
    MapWindow editedArea;
    internal List<AuthoredWall> AuthoredWalls {get;private set;}=new();
    int editedLeft,editedRight;
    // One mask for the XY footprint and the projected cells. Neighboring
    // plan edits have their own side quads, a band boundary still needs a join.
    const byte Plan=1,Projected=2,Passage=4,Shelf=8,Walkway=16,Sculpted=32,RiverCrossing=64;
    const int BaseStrip=16,PassWidth=64;
    byte[]? bandMask;
    internal bool HasElevationEdits=>editedGround!=null;
    internal bool Edited(int i)=>editedGround?[i]==true;
    bool BandAt(int x,int y)=>bandMask!=null && (uint)x<w && (uint)y<h && (bandMask[y*w+x]&Plan)!=0;
    internal bool PassageAt(int i)=>bandMask!=null && (bandMask[i]&Passage)!=0;
    internal bool WaterfallCourse(int i)=>bandMask!=null && (bandMask[i]&RiverCrossing)!=0;
    internal bool SharedEdit(int a,int b)=>Edited(a) && Edited(b) &&
        (bandMask==null || ((bandMask[a]^bandMask[b])&(Math.Abs(a-b)==1?Projected|Passage:Projected))==0 &&
            (((bandMask[a]|bandMask[b])&Shelf)==0 || Height(a)==Height(b)));
    internal bool EditedWorld(float x,float y)=>BandAt((int)Floor(x),(int)Floor(y)) || editedField?.Changed(
        Grid(x+editedArea.X),Grid(y+editedArea.Y))==true;
    static int Grid(float value)=>(int)Floor(value/ElevationField.Cell);

    internal bool ReplacesInferredCliff(Vector3 point)
    {
        if(EditedWorld(point.X,point.Y))return true;
        // A stock sprite proxy can assign a different plan depth to
        // the same painted rock. The edited stencil owns those texels.
        int x=(int)Floor(point.X),y=(int)Floor(point.Y-point.Z);
        return (uint)x<w && (uint)y<h && Edited(y*w+x);
    }

    void ApplyElevationEdits(Frame frame)
    {
        var raw=frame.ElevationEdits;
        // The live Forest and the compact review asset share the same
        // restored contour. The latter needs its original map origin.
        if(frame.World.ForestBluffs && frame.Profiles?.SewerCliff is {RestoredSurvey:{ } survey} cleanup &&
            (cleanup.Compact || raw is {NativeGuides.Length:>0}) && raw?.Authored().HasEdits!=true &&
            ApplyForestTerraces(frame with {Area=cleanup.ForestArea(frame.Area)},survey,restored:true))
            return;
        // A seasonal survey contains many edges but no authored work.
        // Use the closed regions for its fill, as for the old file with
        // only surface corrections. Do not write into the saved drawing.
        if(frame.NativeFarmCourses && (raw==null || raw.NativeGuides.Length>0 && !raw.Authored().HasEdits ||
            !frame.TerrainReview && !raw.HasEdits && raw.Surfaces!=null))
            raw=StandardFarmLines.Initial.Value;
        if(raw?.HasEdits!=true)return;
        if(raw.Stencils.Length!=0 && tiles.Any(t=>t.BackwoodsBand!=0) &&
            ApplyBackwoodsTerraces(frame,raw))return;
        var area=frame.Area;
        if(frame.World.ForestBluffs && frame.Profiles?.SewerCliff?.Compact!=true &&
            raw.Stencils.Length!=0 && ApplyForestTerraces(frame,raw))return;
        if(!raw.Authored().HasEdits)return;
        var bands=new List<CliffBand>();
        var used=new HashSet<CliffEdge>();
        bool nativeTown=frame.Profiles?.NativeTownTerrain==true;
        CliffRegions? regions=null;
        // A capture can contain the path or just the floor in front
        // of a wall whose painted face is outside the frame.
        var native=raw.NativeGuides.ToHashSet();
        var targets=raw.Fronts.Where(front=>front.TargetHeight.HasValue).ToLookup(front=>front.Edge);
        bool cove=tiles.Any(tile=>tile.IslandSoutheastCliff);
        if(raw.Stencils.Length!=0)
        {
            var network=new CliffNetwork(raw);
            raw=network.Drawing;
            foreach(var face in network.Faces())
            {
                if(face.Owners.All(native.Contains))continue;
                if(CliffBand.Measure(face) is not { } band)continue;
                // On the farm a wall outside the current capture may be
                // the only height measurement for a visible plateau.
                if(!frame.FarmCliffs && (band.Right<=area.X || band.Left>=area.X+w ||
                    band.North>=area.Y+h || band.South<=area.Y))continue;
                // A pin can steer the fill beside a known course. It
                // should never replace the whole run of native stone.
                bool rock=frame.NativeFarmCourses && frame.Reconstruction.Calibrated && MatchesCourse(band,area);
                if(!rock && raw.Pins.Any(pin=>pin.X*ElevationEdits.Cell>=band.Left && pin.X*ElevationEdits.Cell<band.Right &&
                    pin.Y*ElevationEdits.Cell>=band.North && pin.Y*ElevationEdits.Cell<band.South+192))continue;
                // Start on the field datum. A closed return on another
                // shelf can raise the entire band in the second pass.
                if(frame.FarmCliffs)
                {
                    if(rock)band.FitCourse(frame.Reconstruction.CliffRise);
                    band.Floor=0;
                    bands.Add(band);
                    continue;
                }
                // Match before consulting the drawn Base. A rough toe
                // on the upper landing must never add a second storey.
                if(!cove && BindCliffModels(frame,band,out var landing))
                {
                    used.UnionWith(band.Owners);
                    if(landing.HasValue)
                    {
                        band.Floor=landing.Value;
                        band.FitCourse(terraceRise);
                        bands.Add(band);
                    }
                    continue;
                }
                var levels=new List<float>();
                for(int x=Math.Max(band.Left,area.X);x<Math.Min(band.Right,area.X+w);x++)
                {
                    int u=x-area.X;
                    int start=(int)Ceiling(band.Bottom(x))-area.Y;
                    for(int y=start;y<start+5 && (uint)y<h;y++)
                    {
                        if(IsFace(y*w+u) || ProtectedSurface(u,y))continue;
                        levels.Add(Height(y*w+u));
                        break;
                    }
                }
                if(levels.Count==0)continue;
                levels.Sort();
                band.Floor=levels[levels.Count/2];
                if(cove && band.Left==0 && band.Right==IslandSoutheastCliffs.Width &&
                    band.South<=IslandSoutheastCliffs.End)
                {
                    band.Floor=0;
                    band.FitCourse(terraceRise);
                    foreach(var owner in face.Owners.OrderBy(edge=>edge.X))
                    foreach(var target in targets[owner])
                    {
                        int x=owner.X*ElevationEdits.Cell;
                        band.Retarget(x,x+ElevationEdits.Cell,target.TargetHeight!.Value/frame.Reconstruction.ZScale);
                    }
                }
                bands.Add(band);
            }
            if(frame.FarmCliffs && bands.Count>0)
                regions=new(network,StandardFarmLines.Width,StandardFarmLines.Height);
        }
        if(bands.Count==0 && used.Count==0)
        {
            ApplyRemaining(raw);
            return;
        }

        // Grid cuts underneath a connected face are editing handles. They
        // must not make a second cliff, even when the old preview stored
        // the base on another row. Keep independent edits and survey data.
        used.UnionWith(bands.SelectMany(b=>b.Owners));
        var stencils=raw.Stencils.ToLookup(s=>s.Edge);
        var remaining=raw.Keep(raw.Pins,Enumerable.Range(0,raw.Edges.Length).Where(i=>
        {
            var e=raw.Edges[i];
            if(used.Contains(e))return false;
            if(!stencils.Contains(e) || stencils[e].Any(s=>s.A!=s.B))return true;
            return !stencils[e].Any(s=>bands.Any(b=>s.AX>=b.Left-4 && s.AX<=b.Right+4 &&
                s.AY>=b.North && s.AY<=b.South+4));
        }).ToArray());
        ApplyRemaining(remaining);
        if(bands.Count==0)return;
        editedArea=area;
        bandMask=new byte[w*h];
        var rear=frame.FarmCliffs?RearCrests(remaining):null;
        if(frame.FarmCliffs)
        {
            // A continuing gold side carries the upper floor around the
            // end of the face. A smaller shelf enclosed on that floor
            // measures its rise from there, even on a partial capture.
            foreach(var upper in bands.Where(b=>b.HasBack && b.Left==0))
            foreach(var host in bands)
                if(host.North<=0 && host.Left<=PassWidth && host.WestEnd>upper.South && host.Left>=upper.Right &&
                    host.Left-upper.Right<=PassWidth)
                    upper.Floor=host.Rise(host.Left);
        }
        regions?.Solve(bands);
        foreach(var band in bands)ApplyBand(band,rear,regions,solid:band.MeasuredCourse);
        if(regions!=null)
        {
            LevelFarmGround(bands,raw,regions);
            FitDrawnRocks(bands,frame.Profiles);
        }

        void ApplyRemaining(ElevationEdits drawing)
        {
            // A partial outline on the native Town is a guide to the
            // existing shelf. Only a complete face or a saved pin owns
            // elevation. Plan-cell interpolation would extend a short
            // side cut into the open field or borrow a missing crop edge.
            if(nativeTown)drawing=drawing.Keep(drawing.Pins,Array.Empty<int>());
            if(drawing.Authored().HasEdits)ApplyPlanEdits(frame,drawing);
        }
    }

    // Bind the guide to existing solid geometry before doing any writes.
    // A fully covered run needs no overlay, even on a second preview. For
    // a missing stamp between models, infill starts at their lower landing.
    bool BindCliffModels(Frame frame,CliffBand band,out float? infill)
    {
        infill=null;
        if(frame.Profiles is not { } art)return false;
        var area=frame.Area;
        int first=Math.Max(area.X,band.Left),end=Math.Min(area.X+w,band.Right);
        var floors=new List<float>();
        for(int col=first;col<end;col++)
        {
            int x=col-area.X;
            float lip=band.Top(col),toe=band.Bottom(col);
            if(TownLanding(col,x,lip,toe) is { } ground)
            {
                floors.Add(ground);
                band.Bind(col);
                continue;
            }
            int row=(band.BaseRow(col)-area.Y-1)/16;
            for(int j=Math.Max(0,row-2);j<=row+2 && j*16<h;j++)
            {
                if(tiles[j*columns+x/16].Cliff is not { } model ||
                    model.Columns[x%16] is not { } slice)continue;
                int origin=(j-3)*16;
                int a=origin+slice.Lip,b=origin+slice.Toe;
                if(Abs(a+area.Y-lip)>24 || Abs(b+area.Y-toe)>24)continue;
                int contact=Math.Clamp((a+b)/2,0,h-1)*w+x;
                if(!IsFace(contact))continue;
                // The toe can have loose stones. The landing begins at
                // the end of the sprite, underneath those stones.
                int y=(j+1)*16;
                if(y>=h || IsFace(y*w+x) || ProtectedSurface(x,y))continue;
                floors.Add(Height(y*w+x));
                band.Bind(col);
                break;
            }
        }
        if(floors.Count==0)return false;
        // A clipped end, a transparent nick or a few pixels of overdraw
        // beside a registered stone must not become a second wall.
        for(int x=first;x<end;)
        {
            if(band.Bound(x)){x++;continue;}
            int a=x;
            while(x<end && !band.Bound(x))x++;
            if(x-a<=8)
            {
                for(int j=a;j<x;j++)band.Bind(j);
            }
            else if(!infill.HasValue)
            {
                floors.Sort();
                infill=floors[floors.Count/2];
            }
        }
        return true;

        // The bent returns and the weir are multi-tile solids. Their
        // cross sections can run sideways, with no floor under the toe.
        float? TownLanding(int col,int x,float lip,float toe)
        {
            foreach(var mesh in art.TownMeshes)
            {
                var site=mesh.Site;
                if(mesh.Owns(col) && lip<site.Bottom && toe>site.Top)return site.Base;
            }
            foreach(var (site,relief,feet) in art.TownCliffs)
            {
                if(col<site.Left || col>=site.Right || lip>=site.Bottom || toe<=site.Top)continue;
                if(site==TownCliffCourses.Ridge)
                {
                    // FitTownRidge owns the entire cap back to the map
                    // border. A guide can swing above the last visible
                    // stone where the second atlas obscures the turn.
                    int bottom=(feet[(col-site.Left)/16]+1)*16;
                    if(lip<=bottom+24 || band.ReturnTouches(col,site.Top,bottom))return site.Base;
                }
                // The course rectangle also contains ordinary dry land.
                // Require contact with the rock, including a clipped stamp.
                int from=Math.Max(site.Top,(int)lip-24),to=Math.Min(site.Bottom,(int)toe+24);
                for(int row=from;row<to;row++)
                    if(relief.Stone(col-site.Left,row-site.Top) ||
                        (uint)(row-area.Y)<h && IsFace((row-area.Y)*w+x))return site.Base;
            }
            if(art.TownRiverInk!=null && col>=TownRiverCliff.Left && col<TownRiverCliff.Right &&
                lip<TownRiverCliff.Bottom)return 0;
            int y=Math.Clamp((int)((lip+toe)*.5f)-area.Y,0,h-1);
            if(!Tile(x,y).TownTerrace)return null;
            var course=TownTerraces.Course(col+.5f);
            return Abs(course.Crest-lip)<=24 && Abs(course.Base-toe)<=24?0:null;
        }
    }

    bool MatchesCourse(CliffBand band,MapWindow area)
    {
        // Only adjust drawings that span a real stack. Use the same
        // allowance as the profile fit for rubble beyond the guide.
        for(int x=Math.Max(0,band.Left-area.X);x<Math.Min(w,band.Right-area.X);x++)
        {
            int col=x+area.X,end=band.BaseRow(col)-area.Y;
            int row=(end-1)/16;
            for(int j=Math.Max(0,row-1);j<=row+1 && j*16<h;j++)
                if(tiles[j*columns+x/16].Cliff?.Columns[x%16] is { } c &&
                    Abs((j-3)*16+c.Lip+area.Y-band.Top(col))<=16 && Abs((j-3)*16+c.Toe-end)<=16)
                    return true;
        }
        return false;
    }

    // A separate back crest can run behind a recessed face, as at
    // the southeast exit. Stop the shelf there instead of blending it
    // through the rim and onto the field behind it.
    static ILookup<int,int> RearCrests(ElevationEdits remaining)
    {
        var rims=remaining.CrestEdges.ToHashSet();
        return remaining.Stencils.Where(s=>rims.Contains(s.Edge) && s.AY==s.BY && s.AX!=s.BX)
            .SelectMany(s=>Enumerable.Range(Math.Min(s.AX,s.BX),Math.Abs(s.BX-s.AX)),(s,x)=>(x,s.AY))
            .ToLookup(p=>p.x,p=>p.AY);
    }

    // The Base separates two surfaces. Native cliff sprites often extend
    // several pixels past it. Retire their feet in both projections, even
    // where the stored terrain is already zero but the sprite proxy isn't.
    void LevelFarmGround(List<CliffBand> bands,ElevationEdits raw,CliffRegions regions)
    {
        var area=editedArea;
        int bottom=area.Y+h;
        // Commit exact component ownership first. Never write a guessed
        // second plan height under the outline at a junction or turn.
        var window=new MapWindow(area.X,area.Y,w,h);
        foreach(var (row,left,right,level) in regions.Flats(window))
            for(int col=left;col<right;col++)Ground(col,row,level,true);
        foreach(var (row,left,right) in regions.Margins(window,BaseStrip))
            for(int col=left;col<right;col++)
                if(Tile(col-area.X,row-area.Y).NativeWalk==null)Ground(col,row,0,true);

        foreach(var band in bands)
        {
            int first=Math.Max(area.X,band.Left),last=Math.Min(area.X+w,band.Right);
            for(int col=first;col<last;col++)
            {
                int foot=band.BaseRow(col);
                for(int row=Math.Max(foot,area.Y);row<Math.Min(bottom,foot+BaseStrip);row++)
                    Ground(col,row,band.Floor);
            }
        }

        // The path is the complement of the two facing outlines. Sample
        // both at each row, including the crest-only returns above the T.
        // Do not continue a rectangular strip through a bend or over a wall.
        var ordered=bands.OrderBy(b=>b.Left).ToArray();
        foreach(var a in ordered)
        foreach(var b in ordered)
        {
            if(b.Left<=a.Left || b.Left-a.Right is < -8 or >PassWidth)continue;
            if(b.WestEnd>0 && b.North<=0 && b.Left<=PassWidth)continue;
            int start=Math.Max(area.Y,Math.Max(a.North,b.North));
            int stop=Math.Min(bottom,Math.Min(a.South,b.South));
            for(int y=start;y<stop;y++)
            {
                int left=a.End(y),right=b.Start(y);
                if(right-left is <=0 or >PassWidth)continue;
                for(int x=Math.Max(area.X,left);x<Math.Min(area.X+w,right);x++)
                {
                    Ground(x,y,0);
                    int i=(y-area.Y)*w+x-area.X;
                    if(Edited(i) && !IsFace(i) && Height(i)==0)bandMask![i]|=Walkway;
                }
            }
        }

        // Follow both arms of a T. The western strip is on the high
        // side of a continuous Crest. Pink side Edges still descend
        // into the low path between the two front faces.
        foreach(var host in bands)
        {
            if(regions.Solved(host) || host.North>0 || host.WestEnd<=0 || host.Left>PassWidth)continue;
            float height=host.Rise(host.Left);
            for(int y=area.Y;y<Math.Min(bottom,host.WestEnd);y++)
            {
                int right=Math.Min(area.X+w,host.WestLimit(y));
                for(int x=area.X;x<right;x++)Ground(x,y,height);
            }
        }

        void Ground(int col,int row,float height,bool measured=false)
        {
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            if((bandMask![i]&(Projected|Shelf))!=0 || ProtectedSurface(x,y))return;
            if(raw.Pins.Length!=0 && editedField?.Changed(Grid(col),Grid(row))==true)return;
            if(measured)bandMask[i]|=Shelf;
            if(height==0)SetHilltopFlat(x,y,0);
            else SetHilltopCell(x,y,new(height,height,height,height),false);
            if(editedGround==null){editedGround=new bool[w*h];editedLeft=x;editedRight=x+1;}
            editedGround[i]=true;
            int worldY=(int)Floor(y+.5f+height);
            if((uint)worldY<h)bandMask[worldY*w+x]|=Plan;
            editedLeft=Math.Min(editedLeft,x);
            editedRight=Math.Max(editedRight,x+1);
        }
    }

    bool ProtectedSurface(int x,int y,bool preserveRamp=true)
    {
        var tile=Tile(x,y);
        int i=y*w+x;
        return tile.Water || tile.Molten && !IsFace(i) || tile.Deck || tile.SurfaceZ.HasValue || tile.OrbitBackdrop ||
            preserveRamp && IsRamp(i) || Bank(i) || OrbitBackdropAt(x,y);
    }

    void ApplyBand(CliffBand band,ILookup<int,int>? rearCrests,CliffRegions? regions,
        (int Top,int Foot)[]? coverage=null,bool forest=false,bool solid=false)
    {
        // The four shared vertices below feed picking, floor support,
        // shadow rays, the orbit mesh and the height editor alike.
        int first=Math.Max(0,band.Left-editedArea.X),last=Math.Min(w,band.Right-editedArea.X);
        if(first>=last || band.North>=editedArea.Y+h || (band.South<=editedArea.Y && !band.GradeFoot))return;
        bool bounded=regions?.Solved(band)==true;
        bool crossing=forest && regions!.SpansWater(band);
        // A waterfall must span the run between both signed beds. A
        // plumb cap there would replace its top rows with horizontal water.
        solid&=!crossing;
        if(editedGround==null){editedGround=new bool[w*h];editedLeft=first;editedRight=last;}
        editedLeft=Math.Min(first,editedLeft);
        editedRight=Math.Max(last,editedRight);
        AuthoredWall? previous=null;
        for(int x=first;x<last;x++)
        {
            int col=x+editedArea.X;
            if(band.Bound(col))continue;
            float top=(band.Top(col)+band.Top(col+1))*.5f;
            float foot=(band.Bottom(col)+band.Bottom(col+1))*.5f;
            bool hasFace=false;
            int? ceiling=null;
            int north=band.Back(col)??band.North;
            if(rearCrests!=null)
                foreach(int rim in rearCrests[col])
                    if(rim>north && rim<=top-32)north=rim;
            if(bounded)north=coverage?[col-band.Left].Top??(int)Floor(top);
            int start=Math.Max(0,north-editedArea.Y);
            if(start>=h)continue;
            // A painted rear rim is a hard boundary. Only blend the
            // distant end of an unmarked inland shelf.
            bool hardBack=bounded || north>band.North || band.HasBack;
            float Rear(int u)=>start>0?Height((start-1)*w+Math.Clamp(u,0,w-1)):0;
            float left=Rear(x),right=Rear(x+1);
            var west=solid?band.Solid(col):null;
            var east=solid?band.Solid(col+1):null;
            float VertexZ(int dx,int row)
            {
                var plane=dx==0?west:east;
                float z=plane?.Height(row)??band.Z(col+dx,row);
                if(band.GradeFoot && plane is { } basePlane && basePlane.Low>band.Floor)
                {
                    float delta=basePlane.Low-band.Floor;
                    float along=Math.Clamp((row-basePlane.Front+basePlane.Low)/(3*delta),0,1);
                    z-=delta*along*along*(3-2*along);
                }
                if(hardBack || start==0 || row>=north+32)return z;
                float t=(row-north)/32f;
                float rear=dx==0?left:right;
                return rear+(z-rear)*t*t*(3-2*t);
            }
            // Choose coverage at the source pixel center. A base does not
            // own the strip of native floor immediately in front of it.
            int end=Math.Min(h,(coverage?[col-band.Left].Foot??band.BaseRow(col))-editedArea.Y);
            for(int y=start;y<end;y++)
            {
                int row=y+editedArea.Y;
                bool open=band.Open(col,row);
                if(bounded ? !open && !regions!.FaceAt(band,col,row) : !band.Inside(col,row))continue;
                if(forest)
                {
                    var tile=Tile(x,y);
                    if(tile.Material!=null || tile.SurfaceZ.HasValue || tile.Deck || tile.OrbitBackdrop)continue;
                    // Stone on the Buildings layer crosses the river twice.
                    // Its wet Back tiles remain receivers in the open gap.
                    if(!crossing && (tile.Water || Bank(y*w+x) || CoastAt(x,y)!=null))continue;
                }
                // The restored trail owns the flat tiles immediately
                // below its treads, even if the Base extends farther.
                else if(ProtectedSurface(x,y) || coverage!=null && Tile(x,y).BackwoodsBand==BackwoodsTrail.Foot)continue;
                var cell=open?new BankCell(band.Floor,band.Floor,band.Floor,band.Floor):
                    new BankCell(VertexZ(0,row),VertexZ(1,row),VertexZ(1,row+1),VertexZ(0,row+1));
                bool wall=!open && row+.5f>=top && row+.5f<foot;
                if(open)
                {
                    bandMask![y*w+x]|=Passage;
                    if(ceiling==null && y>start && IsFace((y-1)*w+x))
                    {
                        // The underside stops at the back of the opening.
                        // Dropping the face to the sill here would put a
                        // second wall through the doorway in rotated views.
                        ceiling=y;
                        float a=VertexZ(0,row),b=VertexZ(1,row);
                        float bottom=MathF.Min(a,b);
                        if(bottom>band.Floor)
                        {
                            var roof=new AuthoredWall(new(x,y+a,a),new(x+1,y+b,b),
                                new(x+1,y+band.Floor,b),new(x,y+band.Floor,a),-Vector3.UnitZ);
                            AuthoredWalls.Add(roof);
                            if(band.MeasuredCourse)
                            {
                                JoinCaveRecess(previous,roof,band.Floor);
                                previous=roof;
                            }
                            for(int v=Math.Max(0,(int)Floor(y+band.Floor));v<=Math.Min(h-1,(int)Floor(y+MathF.Max(a,b)));v++)
                                cliffGaps[v*w+x]=new(band.Floor,bottom);
                        }
                    }
                }
                hasFace|=wall;
                SetHilltopCell(x,y,cell,wall);
                editedGround[y*w+x]=true;
                int worldY=(int)Floor(y+.5f+cell.Center);
                bandMask![y*w+x]=(byte)((bandMask[y*w+x]&~(Shelf|RiverCrossing))|Projected|
                    (crossing?RiverCrossing:0));
                if((uint)worldY<h)bandMask[worldY*w+x]|=Plan;
            }
            if(band.GradeFoot)
            {
                float End(CliffPlane? course)=>course is { } plane && plane.Low>band.Floor
                    ?plane.Front-plane.Low+3*(plane.Low-band.Floor)-editedArea.Y:end;
                int limit=Math.Min(h,(int)Ceiling(Math.Max(End(west),End(east))));
                for(int y=Math.Max(start,end);y<limit;y++)
                {
                    int i=y*w+x;
                    if(Height(i)!=band.Floor || ProtectedSurface(x,y) || CoastAt(x,y)!=null)continue;
                    int row=y+editedArea.Y;
                    SetHilltopCell(x,y,new(VertexZ(0,row),VertexZ(1,row),VertexZ(1,row+1),VertexZ(0,row+1)),false);
                    editedGround[y*w+x]=true;
                    bandMask![i]|=Shelf;
                }
            }
            if(!hasFace)continue;
            Vector3 Vertex(int dx,bool upper)
            {
                if(!upper && ceiling is int lintel)
                {
                    float edge=VertexZ(dx,lintel+editedArea.Y);
                    return new(x+dx,lintel+edge,edge);
                }
                if((dx==0?west:east) is { } course)
                {
                    var plane=course with {Front=course.Front-editedArea.Y};
                    return upper?plane.Lip(x+dx):plane.Foot(x+dx);
                }
                float z=band.Floor+(upper?band.Rise(col+dx):0);
                float art=upper?band.Top(col+dx):band.Bottom(col+dx);
                return new(x+dx,art-editedArea.Y+z,z);
            }
            AuthoredWalls.Add(new(Vertex(0,true),Vertex(1,true),Vertex(1,false),Vertex(0,false),Vector3.UnitY));
        }
        if(previous is { } endRoof)CloseJamb(endRoof.B,endRoof.C,band.Floor,-Vector3.UnitX);
    }

    void CloseJamb(Vector3 front,Vector3 back,float floor,Vector3 normal)
    {
        var basePoint=new Vector3(back.X,back.Y,floor);
        AuthoredWalls.Add(new(front,back,basePoint,basePoint,normal));
    }

    // The cave opening steps around the painted arch. Adjacent ceiling
    // strips end at different heights and depths. Join those exposed
    // steps and the rear of the recess, leaving the mouth clear.
    void JoinCaveRecess(AuthoredWall? previous,AuthoredWall roof,float floor)
    {
        Vector3 Foot(Vector3 p)=>new(p.X,p.Y,floor);
        if(previous is not { } prior || prior.C.X!=roof.D.X)
        {
            if(previous is { } last)CloseJamb(last.B,last.C,floor,-Vector3.UnitX);
            CloseJamb(roof.A,roof.D,floor,Vector3.UnitX);
        }
        else if(prior.C!=roof.D)
        {
            var normal=prior.C.Z<roof.D.Z?Vector3.UnitX:-Vector3.UnitX;
            AuthoredWalls.Add(new(prior.B,roof.A,roof.D,prior.C,normal));
            AuthoredWalls.Add(new(prior.C,roof.D,Foot(roof.D),Foot(prior.C),normal));
        }
        AuthoredWalls.Add(new(roof.D,roof.C,Foot(roof.C),Foot(roof.D),-Vector3.UnitY));
    }

    void ApplyPlanEdits(Frame frame,ElevationEdits raw)
    {
        raw=CliffLayout.CompleteCourses(raw);
        const int cell=ElevationField.Cell;
        var area=frame.Area;
        float zScale=frame.Reconstruction.ZScale;
        var layout=CliffLayout.Fit(raw,zScale);
        var native=raw.NativeGuides.ToHashSet();
        var toes=new Dictionary<CliffEdge,float>();
        var toePlanes=new Dictionary<CliffEdge,float>();
        foreach(var face in layout.Edits.Fronts)
        {
            var source=layout.Source(face.Edge);
            if(native.Contains(source) || layout.FrontRow(face,CliffLine.Toe,.5f) is not float toe)continue;
            int x=face.Edge.X*cell+cell/2-area.X,y=(int)Floor(toe)-area.Y;
            if((uint)x>=w || (uint)y>=h)continue;
            for(int row=y;row<Math.Min(y+5,h);row++)
            {
                int i=row*w+x;
                if(IsFace(i) || ProtectedSurface(x,row))continue;
                toes[source]=Height(i);
                if(layout.OpenMeasuredFaces.Contains(face.Edge) && !face.TargetHeight.HasValue)
                    toePlanes[source]=toe+toes[source];
                break;
            }
        }
        // These paired strokes describe a measured rise off the native
        // floor. Their first crest guess is not a lower-floor datum.
        var course=layout.FitLevels(toes);
        if(toePlanes.Count!=0 || course.Count!=0)
        {
            layout=CliffLayout.Fit(raw,zScale,toePlanes,course.Count==0?null:course);
            foreach(var face in layout.Edits.Fronts)
            {
                var source=layout.Source(face.Edge);
                if(toePlanes.TryGetValue(source,out float plane) && Abs(face.Edge.Y*cell-plane)>cell*.5f+.01f)
                    toes.Remove(source);
            }
        }
        var outline=layout.Geometry;
        // Surveyed guides can complete a drawn outline without turning
        // an untouched part of the native terrain into a height edit.
        var edits=(outline with {NativeGuides=outline.Edges.Where(edge=>native.Contains(layout.Source(edge)) ||
            layout.Returns.TryGetValue(edge,out var side) && !side.LevelGround &&
            native.Contains(layout.Source(side.Front))).ToArray()}).Authored();
        if(!edits.HasEdits)return;
        var crestLevels=CrestSketch.PerimeterLevels(outline);
        int left=Grid(area.X),top=Grid(area.Y),right=Grid(area.X+w-1),bottom=Grid(area.Y+h-1)+256/cell;
        int x0=right+1,y0=bottom+1,x1=left-1,y1=top-1;
        foreach(var pin in edits.Pins)Include(pin.X,pin.Y);
        foreach(var edge in edits.Edges){Include(edge.X,edge.Y);Include(edge.Across.X,edge.Across.Y);}
        if(x0>x1 || y0>y1)return;
        int columns=x1-x0+1,rows=y1-y0+1;

        void Include(int x,int y)
        {
            const int pad=ElevationField.Reach+8;
            if(x<left-pad || x>right+pad || y<top-pad || y>bottom+pad)return;
            x0=Math.Min(x0,Math.Max(left,x-pad));x1=Math.Max(x1,Math.Min(right,x+pad));
            y0=Math.Min(y0,Math.Max(top,y-pad));y1=Math.Max(y1,Math.Min(bottom,y+pad));
        }
        var stock=new float[columns*rows];
        var locked=new bool[stock.Length];
        var best=new float[stock.Length];
        var faceMin=new float[stock.Length];
        var faceMax=new float[stock.Length];
        Array.Fill(best,float.PositiveInfinity);
        Array.Fill(faceMin,float.PositiveInfinity);
        Array.Fill(faceMax,float.NegativeInfinity);

        for(int col=0;col<columns;col++)
        {
            int x=Math.Clamp((col+x0)*cell+cell/2-area.X,0,w-1);
            for(int y=0;y<h;y++)
            {
                int i=y*w+x;
                float z=Height(i);
                if(frame.TerrainReview && frame.Sprites[frame.Owner[i]] is {Kind:Kind.Ledge} shelf)
                    z=Max(z,MapGeometry.Lift+shelf.Level);
                float worldY=y+.5f+z+area.Y;
                int row=Grid(worldY)-y0;
                if((uint)row>=rows)continue;
                int at=row*columns+col;
                if(IsFace(i))
                {
                    // The native face is already tied to the source outline.
                    // Use its vertical course around this plan boundary.
                    if(ProtectedSurface(x,y) || frame.Profiles is { } art && art.Sample(x,y)==0)continue;
                    faceMin[at]=Min(faceMin[at],z-.5f);
                    faceMax[at]=Max(faceMax[at],z+.5f);
                    continue;
                }
                float error=Abs(worldY-((row+y0)*cell+cell*.5f));
                if(error>=best[at])continue;
                best[at]=error;
                stock[at]=z;
                locked[at]=ProtectedSurface(x,y);
            }
            int last=-1;
            for(int row=0;row<rows;row++)
            {
                int i=row*columns+col;
                if(float.IsFinite(best[i])){last=i;continue;}
                // Fill short gaps under painted rock with the nearest
                // floor. Blank map margins are kept out of the solve.
                int next=i+columns;
                while(next<stock.Length && next-i<=columns*6 && !float.IsFinite(best[next]))next+=columns;
                int near=next<stock.Length && next-i<=columns*6 && (last<0 || next-i<i-last)?next:last;
                if(near>=0 && Abs(near-i)<=columns*6)
                {
                    stock[i]=stock[near];
                    locked[i]=locked[near];
                }
                else locked[i]=true;
            }
        }

        var fronts=new Dictionary<CliffEdge,CliffFront>();
        foreach(var mark in edits.Fronts)
            if(!fronts.ContainsKey(mark.Edge) || mark.TargetHeight.HasValue)fronts[mark.Edge]=mark;
        var fittedLevels=fronts.Keys.Where(edge=>course.ContainsKey(layout.Source(edge)))
            .ToDictionary(edge=>edge,edge=>course[layout.Source(edge)]);

        CliffLayout.Levels AtEnd(CliffEdge edge,bool end)
        {
            var level=fittedLevels[edge];
            if(layout.NextGuide(edge,end) is not CliffFront neighbor ||
                !fittedLevels.TryGetValue(neighbor.Edge,out var other))return level;
            return new((level.Crest+other.Crest)*.5f,(level.Base+other.Base)*.5f);
        }

        float CourseHeight(CliffEdge edge,float u)
        {
            float middle=fittedLevels[edge].Crest;
            return u<=.5f?Mix(AtEnd(edge,false).Crest,middle,u*2):
                Mix(middle,AtEnd(edge,true).Crest,u*2-1);
        }

        var offsets=new Dictionary<(int X,int Y),(float Total,int Count)>();
        foreach(var (edge,mark) in fronts)
        {
            if(!edge.AlongX || PlanRow(mark,.5f)==null)continue;
            Add(edge.X,0);Add(edge.X+1,1);
            void Add(int x,float u)
            {
                float amount=PlanRow(mark,u)!.Value-edge.Y*cell;
                var key=(x,edge.Y);
                var old=offsets.GetValueOrDefault(key);
                offsets[key]=(old.Total+amount,old.Count+1);
            }
        }

        float? PlanRow(CliffFront front,float u)
        {
            if(fittedLevels.ContainsKey(front.Edge) && layout.FrontRow(front,CliffLine.Crest,u) is float crest)
                return crest+CourseHeight(front.Edge,u);
            if(front.TargetHeight is float target && layout.FrontRow(front,CliffLine.Crest,u) is float top)
                return top+target/zScale;
            var source=layout.Source(front.Edge);
            return toePlanes.ContainsKey(source) && toes.TryGetValue(source,out float baseZ)
                ?layout.FrontRow(front,CliffLine.Toe,u)+baseZ:null;
        }

        float Offset(int x,int y)=>offsets.TryGetValue((x,y),out var entry)?entry.Total/entry.Count:0;
        float EdgeOffset(int x,int y,float u)
        {
            float a=Offset(x,y),b=Offset(x+1,y);
            if(fronts.TryGetValue(new(x,y,true),out var mark) && PlanRow(mark,.5f) is float middle)
            {
                var line=mark.TargetHeight.HasValue || fittedLevels.ContainsKey(mark.Edge)?CliffLine.Crest:CliffLine.Toe;
                // Keep the painted contour's subcell detail.
                if(u is >0 and <1 && layout.StencilRow(mark,line,u).HasValue && PlanRow(mark,u) is float traced)
                    return traced-y*cell;
                float mid=middle-y*cell;
                return u<=.5f?Mix(a,mid,u*2):Mix(mid,b,u*2-1);
            }
            return Mix(a,b,u);
        }
        var singles=edits.SingleEdges.ToHashSet();
        float? VisibleRise(CliffEdge edge)
        {
            if(fronts.TryGetValue(edge,out var front))
            {
                var crest=layout.FrontRow(front,CliffLine.Crest,.5f);
                var toe=layout.FrontRow(front,CliffLine.Toe,.5f);
                return crest is float a && toe is float b && b-a>=2?b-a:null;
            }
            if(!edge.AlongX || singles.Contains(edge))return null;
            int row=edge.Y-y0,col=edge.X-x0;
            float rise=0;
            // Snap the face measurement to the nearest drawn row. The
            // radius is less than one tile and doesn't cross other courses.
            for(int v=Math.Max(0,row-2);v<=Math.Min(rows-1,row+1);v++)
            {
                int i=v*columns+col;
                rise=Max(rise,faceMax[i]-faceMin[i]);
            }
            return rise>=4?rise:null;
        }

        float? HeightAtGuide(CliffEdge edge,bool crest)
        {
            if(!fronts.TryGetValue(edge,out var front))return null;
            if(crest && front.TargetHeight is float target)return target/zScale;
            var row=layout.FrontRow(front,crest?CliffLine.Crest:CliffLine.Toe,.5f);
            float planY=edge.Y*cell+(PlanRow(front,.5f).HasValue?EdgeOffset(edge.X,edge.Y,.5f):0);
            return row.HasValue?planY-row.Value:null;
        }

        var field=new ElevationField(x0,y0,columns,rows,stock,locked,edits,
            zScale,VisibleRise,paintedToe:edge=>HeightAtGuide(edge,false),
            paintedCrest:edge=>HeightAtGuide(edge,true),
            selectedCrest:edge=>fronts.TryGetValue(edge,out var mark) && mark.TargetHeight is float z?z/zScale:null,
            returns:layout.Returns,perimeterCrests:crestLevels,openFaces:layout.OpenMeasuredFaces,
            courses:fittedLevels,courseEnd:AtEnd);
        if(!field.HasChanges)return;
        editedField=field;
        editedArea=area;
        editedLeft=Math.Max(0,x0*cell-area.X);
        editedRight=Math.Min(w,(x1+1)*cell-area.X);
        editedGround=new bool[w*h];

        foreach(var edge in edits.Edges.Distinct())
        {
            if(!field.Cuts(edge) || !field.Changed(edge.X,edge.Y) ||
                !field.Changed(edge.Across.X,edge.Across.Y))continue;
            for(int step=0;step<cell;step++)
            {
                var a=Point(step/(float)cell,false);
                var b=Point((step+1f)/cell,false);
                var c=Point((step+1f)/cell,true);
                var d=Point(step/(float)cell,true);
                if(a.Z==d.Z && b.Z==c.Z)continue;
                var n=edge.AlongX?Vector3.UnitY:Vector3.UnitX;
                AuthoredWalls.Add(new(a,b,c,d,a.Z+b.Z>=c.Z+d.Z?n:-n));
            }

            Vector3 Point(float along,bool positive)
            {
                var coord=positive?(edge.X,edge.Y):edge.Across;
                float u=edge.AlongX?along:positive?0:1;
                float v=edge.AlongX?positive?0:1:along;
                float offset=edge.AlongX?EdgeOffset(edge.X,edge.Y,along):
                    Offset(edge.X,edge.Y)*(1-along)+Offset(edge.X,edge.Y+1)*along;
                return new((edge.X+(edge.AlongX?along:0))*cell-area.X,
                    (edge.Y+(edge.AlongX?0:along))*cell-area.Y+offset,field.Sample(coord.Item1,coord.Item2,u,v));
            }
        }
        var front=AuthoredWalls.Where(wall=>wall.A.X!=wall.B.X && wall.Normal.Y>0)
            .ToLookup(wall=>(int)wall.A.X);
        var samples=new EditedSample[h];
        for(int x=editedLeft;x<editedRight;x++)
        {
            int col=Grid(area.X+x);
            float u=(area.X+x-col*cell)/(float)cell;
            Array.Fill(samples,new EditedSample(default,float.NegativeInfinity,false));
            bool changed=false;
            for(int row=y0;row<y0+rows;row++)
            {
                if(!field.Changed(col,row))continue;
                changed=true;
                for(int step=0;step<cell;step++)
                {
                    float v=step/(float)cell,next=(step+1f)/cell;
                    int worldY=row*cell+step-area.Y;
                    float a=field.Sample(col,row,u,v),b=field.Sample(col,row,u+1f/cell,v);
                    float c=field.Sample(col,row,u+1f/cell,next),d=field.Sample(col,row,u,next);
                    float dl=EdgeOffset(col,row,u),dr=EdgeOffset(col,row,u+1f/cell);
                    float el=EdgeOffset(col,row+1,u),er=EdgeOffset(col,row+1,u+1f/cell);
                    Raster(worldY+Mix(dl,el,v),worldY+Mix(dr,er,v),
                        worldY+1+Mix(dl,el,next),worldY+1+Mix(dr,er,next),new(a,b,c,d),false);
                }
            }
            if(!changed)continue;
            foreach(var wall in front[x])
                Raster(wall.A.Y,wall.B.Y,wall.D.Y,wall.C.Y,new(wall.A.Z,wall.B.Z,wall.C.Z,wall.D.Z),true);

            for(int y=0;y<h;y++)
            {
                var sample=samples[y];
                if(!float.IsFinite(sample.Depth) || ProtectedSurface(x,y))continue;
                int i=y*w+x;
                float old=Height(i);
                if(!field.Changed(col,Grid(y+.5f+old+area.Y)) && old>sample.Depth+.25f)continue;
                editedGround[i]=true;
                SetHilltopCell(x,y,sample.Heights,sample.Wall);
            }

            void Raster(float startLeft,float startRight,float endLeft,float endRight,BankCell z,bool wall)
            {
                float a=(startLeft+startRight)*.5f-z.Top,b=(endLeft+endRight)*.5f-z.Bottom;
                if(Abs(b-a)<.001f)return;
                int min=Math.Max(0,(int)Ceiling(Min(a,b)-.5f));
                int max=Math.Min(h-1,(int)Floor(Max(a,b)-.5f));
                for(int y=min;y<=max;y++)
                {
                    float t=(y+.5f-a)/(b-a);
                    float depth=z.Top+(z.Bottom-z.Top)*t;
                    if(samples[y].Depth>=depth)continue;
                    samples[y]=new(new BankCell(
                        At(y,startLeft,endLeft,z.A,z.D),At(y,startRight,endRight,z.B,z.C),
                        At(y+1,startRight,endRight,z.B,z.C),At(y+1,startLeft,endLeft,z.A,z.D)),depth,wall);
                }
            }
        }

        static float Mix(float a,float b,float t)=>a+(b-a)*t;

        static float At(float screen,float start,float end,float a,float b)
        {
            float p=start-a,q=end-b;
            float t=Abs(q-p)>.04f?Math.Clamp((screen-p)/(q-p),-.5f,1.5f):.5f;
            return a+(b-a)*t;
        }
    }

    internal float PlanHeight(float x,float y)
    {
        int column=(int)Floor(x),row=(int)Floor(y);
        if((uint)column>=w || (uint)row>=h)return 0;
        if(BandAt(column,row))return FloorAt(row*w+column);
        float wx=x+editedArea.X,wy=y+editedArea.Y;
        int cx=Grid(wx),cy=Grid(wy);
        return editedField?.Changed(cx,cy)==true
            ?editedField.Sample(cx,cy,wx/ElevationField.Cell-cx,wy/ElevationField.Cell-cy)
            :FloorAt(row*w+column);
    }

    internal float? AuthoredRise(float x,float sourceY)
    {
        if((uint)(int)x<w && (uint)(int)sourceY<h && PassageAt((int)sourceY*w+(int)x))return null;
        foreach(var wall in AuthoredWalls)
        {
            if(wall.Normal.Y<=0 || x<wall.A.X || x>=wall.B.X)continue;
            float t=(x-wall.A.X)/(wall.B.X-wall.A.X);
            float top=wall.A.Z+(wall.B.Z-wall.A.Z)*t;
            float low=wall.D.Z+(wall.C.Z-wall.D.Z)*t;
            float plane=wall.A.Y+(wall.B.Y-wall.A.Y)*t;
            float toe=wall.D.Y+(wall.C.Y-wall.D.Y)*t;
            if(sourceY>=plane-top-1 && sourceY<=toe-low)return top-low;
        }
        return null;
    }

    // A point at height z projects z pixels farther north than its
    // footprint. A wavy lip can therefore share a shadow column with
    // open trail. Keep the lip overhead without extruding it to the dirt.
    void TrailClearance(int i,float height)
    {
        if(height<=1 || bandMask==null || (bandMask[i]&Walkway)==0)return;
        cliffGaps[i]=new(0,height-1);
    }

    // Exclude obsolete rock before merging shadow intervals. A taller
    // tree can otherwise inherit the old shelf as its lower solid even
    // though only the crown's owner survives in the combined column.
    internal bool ReplacesBlocker(int x,int y)=>
        x>=editedLeft && x<editedRight && EditedWorld(x+.5f,y+.5f);
}
