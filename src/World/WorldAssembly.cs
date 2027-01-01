using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Immutable map patches shared by the art camera, free camera and lights.
internal sealed class WorldMesh
{
    internal readonly record struct Patch(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 N,bool UnderDeck,bool Unpainted=false,bool RockSide=false,bool PaintHiddenGround=false,bool Liquid=false,bool Transmits=false,uint FixtureInk=0,bool Authored=false);
    internal readonly HashSet<Terrain.TileInstance> ReplacedFloors=new();
    internal readonly Dictionary<PatternPlacement,(int Start,int End)> Patterns=new();
    // Only merged patches need per-texel paint. Single cells and cut
    // connectors retain their original constant ink.
    internal readonly Dictionary<int,PatternPlacement> PatternPaint=new();
    internal readonly List<Patch> Ground=new();
    internal readonly List<ModelInstance> Flanks=new();
    internal int AssetStart,AssetEnd;
    internal readonly Dictionary<Vector3,Vector3> CoastNormals=new();
    internal Scene? Source;
    internal readonly record struct Batch(int Start,int End,Vector3 Center,Vector3 Radius);
    internal readonly List<Batch> Batches=new();
    // The capture visits nearby columns together. Preserve draw order
    // while rejecting entire runs outside a zoomed inspection window.
    internal void Finish(Scene scene)
    {
        Batches.Clear();
        for(int i=0;i<Ground.Count;)
        {
            int start=i,end=Math.Min(i+32,Ground.Count);
            Vector3 lo=Ground[i].A,hi=lo;
            for(;i<end;i++)
            {
                var p=Ground[i];
                lo=Vector3.Min(lo,Vector3.Min(Vector3.Min(p.A,p.B),Vector3.Min(p.C,p.D)));
                hi=Vector3.Max(hi,Vector3.Max(Vector3.Max(p.A,p.B),Vector3.Max(p.C,p.D)));
            }
            Batches.Add(new(start,end,(lo+hi)*.5f,(hi-lo)*.5f));
        }
        Source=scene;
    }
}

// Only this producer assembles the world. The cache is keyed by the
// immutable scene, so changing camera pose cannot produce a different mesh.
internal sealed partial class WorldAssembly : WorldPrimitives
{
    readonly int w,h;
    WorldMesh mesh=null!;
    MeshBuilder bake=null!;
    WorldAssembly(Scene source){scene=source;w=source.W;h=source.H;}

    internal static WorldMesh Assemble(Scene source)
    {
        var build=new WorldAssembly(source){mesh=new()};
        build.BuildGround(source);
        build.mesh.Finish(source);
        return build.mesh;
    }

    protected override void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,bool underDeck=false,bool unpainted=false,bool rockSide=false,bool paintHiddenGround=false,bool liquid=false,bool transmits=false,uint fixtureInk=0,bool authored=false)
    {
        if(mesh!=null)
            mesh.Ground.Add(new(a,b,c,d,normal,underDeck,unpainted,rockSide,paintHiddenGround,liquid || underDeck,transmits,fixtureInk,authored));
        else if(!transmits)bake.Quad(a,b,c,d);
    }
    protected override void Cap(Vector3 a,Vector3 b,Vector3 c,Vector3 n,float height)=>bake.Face(a,b,c);
    protected override void BodyFace(Vector3 a,Vector3 b,Vector3 c,Vector3 phase,uint ink)=>bake.Face(a+phase,b+phase,c+phase);

    void Panel(Cutout s)
    {
        if(s.Volume is { } volume)
        {
            EmitBody(s,volume,s.AnchorY+scene.ActorSupport(s),s.BodyOffset);
            return;
        }
        float support=scene.SheetSupport(s);
        if(s.Gate!=null){Gate(s,support);return;}
        float y=s.PlaneY+support;
        foreach(var (l,r,row) in s.Rows())Strip(l,r,y,row+y-s.Y,Vector3.UnitY);
    }

    void BuildGround(Scene scene)
    {
        if(scene.Terrain is Terrain land)
        {
            mesh.CoastNormals.Clear();
            var area=scene.Frame.Area;
            // Only the diagonal and its two touching ground strips need
            // fractional edges. Flat runs remain batched across the map.
            bool Diagonal(int i)=>land.Slope(i)!=0 ||
                i>=w && land.Slope(i-w)!=0 || i+w<w*h && land.Slope(i+w)!=0;
            (float left,float right) Edge(int i)
            {
                float center=i/w+.5f+land.Height(i),half=land.Slope(i)*.5f;
                return (center-half,center+half);
            }
            // A flat plateau can span hundreds of rows. Its artwork is
            // indexed in world space, so combining adjacent strips is exact.
            bool backdrop=land.HasOrbitBackdrop;
            HashSet<int>? removed=null;
            foreach(var hatch in scene.Proxies)
            {
                if(hatch.Art.Design!=Design.MapMineHatch || hatch.Mesh==null)continue;
                var at=Placement(hatch,hatch.Lift+scene.Support(hatch));
                removed??=new();
                for(int v=Math.Max(0,hatch.Art.Y);v<Math.Min(h,hatch.Art.Y+16);v++)
                for(int u=Math.Max(0,hatch.Art.X);u<Math.Min(w,hatch.Art.X+16);u++)removed.Add(v*w+u);
                for(int k=0;k<MineShaftMouth.Sides;k++)
                    Quad(at+MineShaftMouth.Square(k),at+MineShaftMouth.Square(k+1),
                        at+MineShaftMouth.Lip(k+1),at+MineShaftMouth.Lip(k),Vector3.UnitZ);
            }
            // Publish native interior floors tile by tile. A board under a
            // wall keeps its whole horizontal mesh, including its hidden end.
            // Water, stairs and other non-planar supports retain their own bodies.
            bool[]? roomFloor=null;
            DrawPatterns(land,area,ref roomFloor);
            if(scene.Frame.World.RoomTiles.Count!=0 && scene.Frame.World.MineWallPaint==null)
            {
                roomFloor??=new bool[w*h];
                var extensions=scene.Frame.World.RoomFloorExtensions;
                var floors=scene.Frame.World.RoomTiles.Values.Where(piece=>piece.Layer=="Back" &&
                    !piece.Mounted && piece.Correction is not ("Overlay" or "Empty") && !extensions.ContainsKey((piece.X,piece.Y)));
                foreach(var piece in floors.Concat(extensions.Select(e=>new RoomPiece(e.Value,e.Key.X,e.Key.Y,"Back"))))
                {
                    if(piece.Asset.Faces.Length==0)continue;
                    int left=piece.X*16-area.X,top=piece.Y*16-area.Y;
                    if(left<0 || top<0 || left+16>w || top+16>h || land.Tile(left,top).Water)continue;
                    bool exposed=false,plane=true;
                    for(int row=0;row<16 && plane;row++)
                    for(int col=0;col<16;col++)
                    {
                        int x=left+col,y=top+row,j=y*w+x;
                        if(roomFloor[j] || land.Height(j)!=0 || land.IsFace(j) || land.IsRamp(j) || land.HasCorners(j) || land.Instanced(x,y))
                        {plane=false;break;}
                        if(!backdrop || !land.OrbitBackdropAt(x,y))exposed=true;
                    }
                    if(!plane || !exposed)continue;
                    var at=new Vector3(left,top+16,0);
                    var faces=piece.Floor;
                    for(int i=0;i<faces.Length;i+=2)
                        Quad(at+faces[i].A,at+faces[i].B,at+faces[i].C,at+faces[i+1].B,faces[i].Normal);
                    // The last visible water texel projects north of a
                    // level pier. Continue its plane to the submerged end.
                    if(piece.Asset.Key.DockEdge && top>0 && land.Tile(left,top-1).Water)
                    {
                        int level=land.WaterLevel(left,top-1);
                        if(level<0)Quad(new(left,top+level,level),new(left+16,top+level,level),
                            new(left+16,top,level),new(left,top,level),Vector3.UnitZ,underDeck:true);
                    }
                    for(int row=0;row<16;row++)Array.Fill(roomFloor,true,(top+row)*w+left,16);
                }
            }
            bool BackdropAt(int x,int y)=>roomFloor?[y*w+x]==true || removed?.Contains(y*w+x)==true || land.Instanced(x,y) || backdrop && land.OrbitBackdropAt(x,y) || Fitted(x,y);
            bool Fitted(int x,int y)=>land.CoastAt(x,y)!=null;
            var runs=new Dictionary<(int,int,float,bool),int>();
            var inclinedRuns=new Dictionary<(int,int,float,float),int>();
            var wallRuns=new Dictionary<(int,int),int>();
            for(int y=0;y<h;y++)
            for(int x=0;x<w;)
            {
                if(Fitted(x,y))
                {
                    if(y%16==0)
                    {
                        int level=land.ShoreLevel(x,y);
                        var offset=new Vector3(x,y+level,level);
                        foreach(var p in land.CoastAt(x,y)!.Panels)
                        {
                            Vector3 n=p.Normal;
                            Quad(p.A+offset,p.B+offset,p.C+offset,p.D+offset,n,
                                liquid:n.Z>.99999f && p.A.Z==land.CoastAt(x,y)!.Level);
                            if(n.Z>=.9999f)continue;
                            // Accumulate in map coordinates so the clay
                            // highlight crosses a boundary between frames.
                            var normals=mesh.CoastNormals;
                            void Sum(Vector3 v)=>normals[v+offset]=normals.GetValueOrDefault(v+offset)+n;
                            Sum(p.A);Sum(p.B);Sum(p.C);Sum(p.D);
                        }
                    }
                    x+=16;
                    continue;
                }
                int first=x,i=y*w+x;
                if(land.ExistingShelf(i) || BackdropAt(x,y)){x++;continue;}
                if(land.HasCorners(i))
                {
                    var cell=land.Corners(i);
                    float topRight=cell.B,bottomRight=cell.C;
                    x++;
                    bool across=land.CrossGrade(i) && cell.A==cell.D && cell.B==cell.C;
                    if(across)
                    {
                        float change=cell.B-cell.A;
                        while(x<w && !BackdropAt(x,y) && land.CrossGrade(y*w+x))
                        {
                            var next=land.Corners(y*w+x);
                            if(next.A!=topRight || next.A!=next.D || next.B!=next.C ||
                                next.B-next.A!=change)break;
                            topRight=next.B;
                            bottomRight=next.C;
                            x++;
                        }

                        {
                            var key=(first,x,cell.A,topRight);
                            if(inclinedRuns.TryGetValue(key,out int previous))
                            {
                                var strip=mesh.Ground[previous];
                                if(strip.D.Y==y+cell.A)
                                {
                                    mesh.Ground[previous]=strip with {
                                        C=new(x,y+1+bottomRight,bottomRight),D=new(first,y+1+cell.D,cell.D)};
                                    continue;
                                }
                            }
                            inclinedRuns[key]=mesh.Ground.Count;
                        }
                    }
                    else if(cell.A==cell.B && cell.C==cell.D && !land.Bank(i))
                    {
                        while(x<w && !BackdropAt(x,y) &&
                            (land.CrossGrade(y*w+x) || land.GradedCourse(y*w+x)) &&
                            land.Corners(y*w+x)==cell)x++;
                    }
                    var a=new Vector3(first,y+cell.A,cell.A);
                    var b=new Vector3(x,y+topRight,topRight);
                    var c=new Vector3(x,y+1+bottomRight,bottomRight);
                    var d=new Vector3(first,y+1+cell.D,cell.D);
                    // Store the actual vertical panel once. A turn, ledge,
                    // gap or relief sample terminates the solid at its seam.
                    if(land.GradedCourse(i) && a.Y==d.Y && b.Y==c.Y &&
                        cell.A-cell.D==1 && topRight-bottomRight==1)
                    {
                        var key=(first,x);
                        if(wallRuns.TryGetValue(key,out int previous))
                        {
                            var panel=mesh.Ground[previous];
                            if(panel.D==a && panel.C==b && panel.N==cell.Normal)
                            {
                                mesh.Ground[previous]=panel with {C=c,D=d};
                                continue;
                            }
                        }
                        wallRuns[key]=mesh.Ground.Count;
                    }
                    Quad(a,b,c,d,cell.Normal);
                    continue;
                }
                // Batch only identical stair spans. A rock can project
                // over the edge of one tread and recede on the next.
                if(land.IsRamp(i))
                {
                    var (a,b)=land.Edges(i);
                    while(++x<w && !BackdropAt(x,y) && land.IsRamp(y*w+x) && land.Edges(y*w+x)==(a,b)){}
                    Quad(new(first,y+a,a),new(x,y+a,a),new(x,y+1+b,b),new(first,y+1+b,b),land.RampNormal(i));
                    continue;
                }
                if(land.Plank(i))
                {
                    float waterZ=land.Bed(i);
                    while(++x<w && !BackdropAt(x,y) && land.Plank(y*w+x) && land.Bed(y*w+x)==waterZ){}
                    Quad(new(first,y+waterZ,waterZ),new(x,y+waterZ,waterZ),
                        new(x,y+1+waterZ,waterZ),new(first,y+1+waterZ,waterZ),Vector3.UnitZ,true);
                    continue;
                }
                float z=land.Height(i);
                bool face=land.IsFace(i);
                if(land.Traced(i))
                {
                    x++;
                    if(!land.Knot(i) && land.Traced(i-w))continue;
                    int end=y+1;
                    while(end<h && !land.Knot(end*w+first) && land.Traced(end*w+first))end++;
                    float a=land.Edges(i).Top,b=land.Edges((end-1)*w+first).Bottom;
                    // Keep each diagonal's fractional wall plane between
                    // the two independent pixel-cut silhouettes. A centre
                    // seam keeps the picked texel exact on twisted shoulders.
                    float u=land.CrossSlope(i),v=land.CrossSlope(end*w+first);
                    var n=land.FaceNormal((y+end-1)/2*w+first);
                    Vector3 Top(float t)=>new(first+.5f+t,y+a+t*u,a);
                    Vector3 Bottom(float t)=>new(first+.5f+t,end+b+t*v,b);
                    if(u==v)Quad(Top(-.5f),Top(.5f),Bottom(.5f),Bottom(-.5f),n);
                    else
                    {
                        Quad(Top(-.5f),Top(0),Bottom(0),Bottom(-.5f),n);
                        Quad(Top(0),Top(.5f),Bottom(.5f),Bottom(0),n);
                    }
                    continue;
                }
                if(Diagonal(i))
                {
                    x++;
                    if(face)
                    {
                        // All rows on this vertical strip have identical
                        // XY edges. Emit the full face once, including a
                        // break if an override interrupts the stack.
                        float slope=land.Slope(i);
                        if(y>0 && land.IsFace(i-w) && slope==land.Slope(i-w) &&
                            land.Level(first,y-1)==land.Level(first,y)+1)continue;
                        int bottom=y;
                        while(bottom+1<h && land.IsFace((bottom+1)*w+first) &&
                            land.Slope((bottom+1)*w+first)==slope &&
                            land.Level(first,bottom+1)==land.Level(first,bottom)-1)bottom++;
                        var (a,b)=Edge(i);
                        float low=land.Level(first,bottom),high=land.Level(first,y)+1;
                        Quad(new(first,a,low),new(x,b,low),new(x,b,high),new(first,a,high),land.FaceNormal(i));
                    }
                    else
                    {
                        var (a,b)=y>0 && land.Slope(i-w)!=0?Edge(i-w):(y+z,y+z);
                        var (c,d)=y+1<h && land.Slope(i+w)!=0?Edge(i+w):(y+z+1,y+z+1);
                        Quad(new(first,a,z),new(x,b,z),new(x,d,z),new(first,c,z),Vector3.UnitZ);
                    }
                    continue;
                }
                bool IsWater(int j)=>land.Visible(j) &&
                    (scene.Frame.Sprites[scene.Frame.Owner[j]].Kind==Kind.Water);
                bool water=IsWater(i);
                while(++x<w && !BackdropAt(x,y) && land.Height(y*w+x)==z && land.IsFace(y*w+x)==face && !Diagonal(y*w+x) && !land.Traced(y*w+x)
                    && !land.IsRamp(y*w+x) && !land.HasCorners(y*w+x) && !land.Plank(y*w+x) &&
                    !land.ExistingShelf(y*w+x) && IsWater(y*w+x)==water){}
                float row=y+z;
                if(face)
                    Quad(new(first,row+.5f,z-.5f),new(x,row+.5f,z-.5f),
                        new(x,row+.5f,z+.5f),new(first,row+.5f,z+.5f),Vector3.UnitY);
                else
                {
                    var key=(first,x,z,water);
                    if(runs.TryGetValue(key,out int previous))
                    {
                        var strip=mesh.Ground[previous];
                        if(strip.D.Y==row)
                        {
                            mesh.Ground[previous]=strip with {C=new(x,row+1,z),D=new(first,row+1,z)};
                            continue;
                        }
                    }
                    runs[key]=mesh.Ground.Count;
                    Quad(new(first,row,z),new(x,row,z),new(x,row+1,z),new(first,row+1,z),Vector3.UnitZ,liquid:water);
                }
            }
            // Native pad ink already occupies the surface. Include the
            // exact opaque triangles in the shared caster mesh as well.
            if(scene.Water is { } pond)
                foreach(var pad in pond.Pads)
                for(int k=0;k<pad.Faces.Length;k+=2)
                {
                    var f=pad.Faces[k];
                    Quad(pad.Points[f.A],pad.Points[f.B],pad.Points[f.C],pad.Points[pad.Faces[k+1].C],Vector3.UnitZ);
                }
            foreach(var (left,right,start,rise) in scene.Frame.World.ShelfApproaches)
            {
                int back=start+rise;
                Quad(new(left,start,0),new(right,start,0),new(right,back,0),new(left,back,0),Vector3.UnitZ);
            }
            // The stream passes through the opening under this rock.
            // Keep its fitted bed and draw the native stone in front of it.
            foreach(var course in land.WaterfallArchRock.GroupBy(i=>i/w))
            {
                int y=course.Key;
                var columns=course.Select(i=>i%w).OrderBy(x=>x).ToArray();
                for(int i=0;i<columns.Length;)
                {
                    int start=columns[i++],end=start+1;
                    float z=land.Height(y*w+start);
                    while(i<columns.Length && columns[i]==end && land.Height(y*w+end)==z){i++;end++;}
                    float row=y+z+.5f;
                    Quad(new(start,row,z-.5f),new(end,row,z-.5f),new(end,row,z+.5f),new(start,row,z+.5f),Vector3.UnitY);
                }
            }
            foreach(var course in land.RiverlandCapOverWater.GroupBy(i=>i/w))
            {
                int y=course.Key;
                var columns=course.Select(i=>i%w).OrderBy(x=>x).ToArray();
                for(int i=0;i<columns.Length;)
                {
                    int start=columns[i++],end=start+1;
                    float z=land.Height(y*w+start);
                    while(i<columns.Length && columns[i]==end && land.Height(y*w+end)==z){i++;end++;}
                    float row=y+z;
                    Quad(new(start,row,z),new(end,row,z),new(end,row+1,z),new(start,row+1,z),Vector3.UnitZ);
                }
            }
            DrawIslandOutletShell(land,area);
            DrawMountainMineArch(scene,land,area);
            if(scene.Frame.Profiles?.IslandSoutheastArch is { } arch)
                DrawStreamArchRoof(land,area,IslandSoutheastCliffs.StampLeft,
                    IslandSoutheastCliffs.StampLeft+StreamArch.Width,x=>land.IslandSoutheastRoof(x,arch));
            foreach(var (index,cell) in land.LandingSoil)
            {
                int x=index%w,y=index/w;
                var a=new Vector3(x,y,cell.A);var b=new Vector3(x+1,y,cell.B);
                var c=new Vector3(x+1,y+1,cell.C);var d=new Vector3(x,y+1,cell.D);
                Quad(a,b,c,d,Vector3.Normalize(Vector3.Cross(c-a,d-b)),unpainted:true,paintHiddenGround:true);
            }
            // A coastal jamb may occupy the foreground where the sea
            // mesh supplies the layer behind it.
            if(land.HasWetCliff && scene.Frame.Profiles is { } coastArt)
                foreach(var cliff in coastArt.WetCliffs)
                {
                    const int z=Terrain.DefaultWater;
                    int left=Math.Max(0,cliff.Left),right=Math.Min(w,cliff.Left+WetCliff.Width);
                    int bottom=Math.Min(h,cliff.Top+WetCliff.Length);
                    // The two exposed ocean strips continue under the
                    // occupied parts of the same native rock footprint.
                    for(int y=Math.Max(0,cliff.Top);y<bottom;y+=16)
                    for(int x=left;x<right;x+=16)
                    {
                        if(land.Tile(x,y).Water)continue;
                        int end=Math.Min(right,x+16),front=Math.Min(bottom,y+16);
                        Quad(new(x,y+z,z),new(end,y+z,z),new(end,front+z,z),new(x,front+z,z),
                            Vector3.UnitZ,underDeck:true);
                    }
                }
            foreach(int i in land.WetCliffFaces)
            {
                int x=i%w,y=i/w;
                if(!Fitted(x,y))continue;
                var cell=land.Corners(i);
                Quad(new(x,y+cell.A,cell.A),new(x+1,y+cell.B,cell.B),
                    new(x+1,y+1+cell.C,cell.C),new(x,y+1+cell.D,cell.D),cell.Normal);
            }
            foreach(var (i,tuft) in land.CliffGrass)
            {
                int x=i%w,y=i/w;
                Vector3 At(int u,int v,float z)=>new(x+u,y+v+z,z);
                var a=At(0,0,tuft.A);var b=At(1,0,tuft.B);
                var c=At(1,1,tuft.C);var d=At(0,1,tuft.D);
                Quad(a,b,c,d,tuft.Normal);
            }
            DrawDeck(land);
            mesh.AssetStart=mesh.Ground.Count;
            foreach(var lamp in land.CaveBulbs.Values)
            foreach(var panel in CaveLantern.Panels)
            {
                var p=lamp.Center;
                Quad(p+panel.A,p+panel.B,p+panel.C,p+panel.D,panel.N,transmits:panel.Glass,
                    fixtureInk:panel.Glass?lamp.Wick:panel.N.Z>0?0xff637889u:0xff353138u);
            }
            var mountedSides=new HashSet<ModelInstance>();
            foreach(var body in land.Instances)
            {
                if(mesh.ReplacedFloors.Count!=0 && mesh.ReplacedFloors.Contains(body))continue;
                var (_,part,offset)=body;
                foreach(var p in part.Panels)
                    Quad(p.A+offset,p.B+offset,p.C+offset,p.D+offset,p.Normal,rockSide:p.RockSide);
                if(body.Flank is not { } side)continue;
                var instance=new ModelInstance(side.Model,offset);
                if(!mountedSides.Add(instance))continue;
                mesh.Flanks.Add(instance);
                foreach(var p in side.Panels)
                    Quad(p.A+offset,p.B+offset,p.C+offset,p.D+offset,p.Normal,rockSide:true);
            }
            mesh.AssetEnd=mesh.Ground.Count;
        }
        else if(scene.Shore.Spans.Count==0)
            Quad(new(0,0,0),new(w,0,0),new(w,h,0),new(0,h,0),Vector3.UnitZ);
        else
        {
            for(int y=0;y<h;y++)
            for(int x=0;x<w;)
            {
                if(scene.Shore.Basin[y*w+x]){x++;continue;}
                int first=x;
                while(++x<w && !scene.Shore.Basin[y*w+x]){}
                Quad(new(first,y,0),new(x,y,0),new(x,y+1,0),new(first,y+1,0),Vector3.UnitZ);
            }
        }
        foreach(var (x,y,end) in scene.Shore.Spans)
        {
            const float z=-Shoreline.Drop;
            Quad(new(x,y,z),new(end,y,z),new(end,y+1,z),new(x,y+1,z),Vector3.UnitZ);
        }
        foreach(var (x,y,dx,dy) in scene.Shore.Walls)
            Quad(new(x,y,0),new(x+dx,y+dy,0),new(x+dx,y+dy,-Shoreline.Drop),
                new(x,y,-Shoreline.Drop),new(-dy,dx,0));
    }

    void DrawDeck(Terrain land)
    {
        // Extrude a board along the projection ray. Only its exposed
        // perimeter needs caps. The underside stops well above the water.
        var down=new Vector3(0,-1,-1);
        foreach(var (i,level) in land.Planks)
        {
            int x=i%w,y=i/w;
            bool Same(int j)=>land.Plank(j) && land.Height(j)==level;
            if(x>0 && Same(i-1))continue;
            int end=x+1;
            while(end<w && Same(y*w+end))end++;
            var a=new Vector3(x,y+level,level);
            var b=new Vector3(end,y+level,level);
            var c=b+Vector3.UnitY;var d=a+Vector3.UnitY;
            Quad(a,b,c,d,Vector3.UnitZ);
            Quad(d+down,c+down,b+down,a+down,-Vector3.UnitZ);
            Quad(a,d,d+down,a+down,-Vector3.UnitX);
            Quad(b,c,c+down,b+down,Vector3.UnitX);
            for(int u=x;u<end;u++)
            {
                var start=new Vector3(u,y+level,level);
                var stop=start+Vector3.UnitX;
                var normal=new Vector3(0,.7071068f,-.7071068f);
                if(y==0 || !Same((y-1)*w+u))Quad(start,stop,stop+down,start+down,-normal);
                start.Y++;stop.Y++;
                if(y+1==h || !Same((y+1)*w+u))Quad(start,stop,stop+down,start+down,normal);
            }
        }
    }

    // Tessellate the same footprint and height functions used for shadows.
}
