using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Immutable map patches shared by the art camera, free camera and lights.
internal sealed class WorldMesh
{
    internal readonly record struct Patch(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 N,bool UnderDeck,bool Unpainted=false,bool RockSide=false,bool PaintHiddenGround=false,bool Liquid=false,bool Transmits=false,uint FixtureInk=0);
    internal readonly List<Patch> Ground=new();
    internal int AssetStart,AssetEnd;
    internal readonly List<CliffWall> Walls=new();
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

    protected override void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,bool underDeck=false,bool unpainted=false,bool rockSide=false,bool paintHiddenGround=false,bool liquid=false,bool transmits=false,uint fixtureInk=0)
    {
        if(mesh!=null)
            mesh.Ground.Add(new(a,b,c,d,normal,underDeck,unpainted,rockSide,paintHiddenGround,liquid || underDeck,transmits,fixtureInk));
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
            bool BackdropAt(int x,int y)=>removed?.Contains(y*w+x)==true || land.Instanced(x,y) || land.SideCell(y*w+x) || backdrop && land.OrbitBackdropAt(x,y) || Fitted(x,y);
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
                    if(land.GradedCourse(i) && land.ReturnDetail(i) is { } parts)
                    {
                        for(int j=0;j<parts.Length;j++)
                        {
                            var part=parts[j];
                            float l=first+j/(float)parts.Length,r=first+(j+1)/(float)parts.Length;
                            // Each part spans a fraction of a projected pixel.
                            var n=part.Normal;
                            n.X*=parts.Length;
                            Quad(new(l,y+part.A,part.A),new(r,y+part.B,part.B),
                                new(r,y+1+part.C,part.C),new(l,y+1+part.D,part.D),Vector3.Normalize(n));
                        }
                        continue;
                    }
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
                            land.ReturnDetail(y*w+x)==null && land.Corners(y*w+x)==cell)x++;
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
                Quad(new(right,back,0),new(left,back,0),new(left,back,rise),new(right,back,rise),-Vector3.UnitY);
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
            if(land.HasRiverlandCrownWall)DrawRiverlandCrown(land,area);
            DrawIslandOutletShell(land,area);
            DrawMountainMineArch(scene,land,area);
            if(scene.Frame.Profiles?.IslandSoutheastArch is { } arch)
                DrawStreamArchRoof(land,area,IslandSoutheastCliffs.StampLeft,
                    IslandSoutheastCliffs.StampLeft+StreamArch.Width,x=>land.IslandSoutheastRoof(x,arch));
            foreach(var side in land.TidalSides)
                Quad(side.A,side.B,side.C,side.D,side.Normal,unpainted:true,rockSide:side.Rock);
            foreach(var seam in land.ShoreSeams)
                Quad(seam.A,seam.B,seam.C,seam.D,seam.Normal,unpainted:true,rockSide:true);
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
                        if(land.Tile(x,y).Water || land.Edited(y*w+x))continue;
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
            foreach(var side in land.SideRuns)
            {
                var offset=new Vector3(side.Left,side.Top+side.High,side.High);
                for(int j=0;j<side.Panels.Count;j++)
                {
                    var panel=side.Panels[j];
                    Quad(panel.A+offset,panel.B+offset,panel.C+offset,panel.D+offset,panel.Normal,
                        unpainted:j>=side.VisiblePanels,rockSide:panel.Normal.Z<.8f,paintHiddenGround:true);
                }
            }
            foreach(var (i,tuft) in land.CliffGrass)
            {
                int x=i%w,y=i/w;
                var stone=land.Corners(i);
                Vector3 At(int u,int v,float z)=>new(x+u,y+v+z,z);
                var a=At(0,0,tuft.A);var b=At(1,0,tuft.B);
                var c=At(1,1,tuft.C);var d=At(0,1,tuft.D);
                Quad(a,b,c,d,tuft.Normal);
                // Close the silhouette once, leaving internal seams shared.
                var edge=Vector3.Normalize(new Vector3(0,-1,1));
                if(!land.CliffGrass.ContainsKey(i-w))Quad(a,b,At(1,0,stone.B),At(0,0,stone.A),edge);
                if(!land.CliffGrass.ContainsKey(i+w))Quad(d,c,At(1,1,stone.C),At(0,1,stone.D),-edge);
                if(x==0 || !land.CliffGrass.ContainsKey(i-1))Quad(a,d,At(0,1,stone.D),At(0,0,stone.A),-Vector3.UnitX);
                if(x==w-1 || !land.CliffGrass.ContainsKey(i+1))Quad(b,c,At(1,1,stone.C),At(1,0,stone.B),Vector3.UnitX);
            }
            foreach(var wall in land.AuthoredWalls)
                if(wall.Normal.Y<=0)Quad(wall.A,wall.B,wall.C,wall.D,wall.Normal);
            DrawDeck(land);
            {
                int start=mesh.Ground.Count;
                JoinGround(scene,land,area,scene.Frame.PlumbBanks,
                    scene.Frame.World.PortalStone==null?-1:BackwoodsPortal.East-area.X);
                CliffWall.Assemble(mesh!,start,area);
            }
            foreach(var edge in land.CaveWalls())
            {
                // Turn from the painted silhouette into the continuous
                // wall within six units. Extending individual notches to
                // the ceiling produces long needles along the near rim.
                static Vector3 Shoulder(Vector3 p,Vector3 cap)=>cap with {Z=Math.Min(cap.Z,p.Z+6)};
                var a=Shoulder(edge.A,edge.D);
                var b=Shoulder(edge.B,edge.C);
                if(a!=edge.D || b!=edge.C)
                    Quad(a,b,edge.C,edge.D,edge.N,unpainted:true,rockSide:true);
                Quad(edge.A,edge.B,b,a,edge.N,unpainted:true,rockSide:true);
            }
            mesh.AssetStart=mesh.Ground.Count;
            foreach(var lamp in land.CaveBulbs.Values)
            foreach(var panel in CaveLantern.Panels)
            {
                var p=lamp.Center;
                Quad(p+panel.A,p+panel.B,p+panel.C,p+panel.D,panel.N,transmits:panel.Glass,
                    fixtureInk:panel.Glass?lamp.Wick:panel.N.Z>0?0xff637889u:0xff353138u);
            }
            foreach(var (_,part,offset) in land.Instances)
                foreach(var p in part.Panels)
                    Quad(p.A+offset,p.B+offset,p.C+offset,p.D+offset,p.Normal,rockSide:p.RockSide);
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

    void DrawRiverlandCrown(Terrain land,MapWindow area)
    {
        var outline=RiverlandRims.CrownWalls;
        float z=land.RiverlandCrownLevel;
        for(int i=1;i<outline.Length;i++)
        {
            var rear=outline[i-1];
            var front=outline[i];
            float start=Math.Max(rear.Row,area.Y),end=Math.Min(front.Row,area.Y+h);
            if(start>=end)continue;
            Side(rear.Left,front.Left,false);
            Side(rear.Right,front.Right,true);

            void Side(int from,int to,bool east)
            {
                if(Math.Max(from,to)<area.X || Math.Min(from,to)>area.X+w)return;
                float dx=(to-from)/(float)(front.Row-rear.Row);
                Vector3 At(float y)=>new(
                    Math.Clamp(from+dx*(y-rear.Row)-area.X,0,w),y-area.Y+z,z);
                var n=Vector3.Normalize(new Vector3(1,-dx,0));
                Wall(At(start),At(end),east?n:-n);
            }
        }
        var lip=outline[^1];
        int next=(RiverlandRims.LipColumn+1)*16;
        if(lip.Right<area.X+w && next>area.X && lip.Row<area.Y+h && RiverlandRims.LipEnd>area.Y)
        {
            float endZ=RiverlandRims.LipZ(RiverlandRims.LipEnd,(int)z);
            var a=new Vector3(lip.Right-area.X,lip.Row+z-area.Y,z);
            var b=new Vector3(next-area.X,RiverlandRims.LipEnd+endZ-area.Y,endZ);
            var normal=Vector3.Normalize(new Vector3(b.Y-a.Y,a.X-b.X,0));
            Wall(a,b,normal);
        }
        if(area.Y==0)
        {
            int left=Math.Max(0,outline[0].Left-area.X),right=Math.Min(w,outline[0].Right-area.X);
            if(left<right)Wall(new(left,z,z),new(right,z,z),-Vector3.UnitY);
        }

        void Wall(Vector3 a,Vector3 b,Vector3 n)=>
            Quad(a with {Z=Terrain.DefaultWater},b with {Z=Terrain.DefaultWater},b,a,n,unpainted:true,rockSide:true);
    }

    // Side walls are edge-on in gameplay. Join the surface boundaries
    // that separate when the inspector camera turns. At a bridge only
    // the river bed participates in these joins, never the raised boards.
    // A projected row spans both sides of the rear plane. Split it
    // at the wall and at the hidden floor, leaving open air above that
    // floor. A diagonal connection here projects a fin past the corner.
    void CornerSide(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int row,Vector3[] path)
    {
        bool west=a.Z>c.Z;
        if(!west){(a,c)=(c,a);(b,d)=(d,b);}
        Vector3 n=west?Vector3.UnitX:-Vector3.UnitX;
        float wall=path[^1].Y;
        if(c.Y>=wall || d.Y<=c.Y)
        {
            if(a!=c || b!=d)Quad(a,c,d,b,n,unpainted:true,rockSide:true);
            return;
        }
        // Above the physical cut the grass meets a plumb wall. Below
        // it only differences between the two ground profiles need rock.
        var start=new Vector3(a.X,wall,wall-row);
        var end=d.Y<=wall?d:Terrain.RearStrip.AtY(c,d,wall);
        if(d.Y<=wall)
            Quad(a,start,start with {Z=wall-row-1},b,n,unpainted:true,rockSide:true);
        else
        {
            Quad(a,start,end,b,n,unpainted:true,rockSide:true);
            Quad(end,d,b,b,n,unpainted:true,rockSide:true);
        }
        CloseToPath(c,end,path,n);
    }

    // Split at every vertex of the hidden path. Where the two
    // profiles agree, no side triangle or shadow caster exists.
    void CloseToPath(Vector3 c,Vector3 end,Vector3[] path,Vector3 n)
    {
        var low=c;
        var high=c with {Z=Terrain.RearStrip.Height(path,c.Y)};
        for(int k=1;k<path.Length;k++)
        {
            var p=path[k];
            if(p.Y<=low.Y)continue;
            bool last=p.Y>=end.Y;
            var next=last?end:Terrain.RearStrip.AtY(c,end,p.Y);
            var other=last?next with {Z=Terrain.RearStrip.Height(path,next.Y)}:p;
            if(Math.Abs(high.Z-low.Z)>.0001f || Math.Abs(other.Z-next.Z)>.0001f)
                Quad(high,low,next,other,high.Z+other.Z>low.Z+next.Z?n:-n,unpainted:true,rockSide:true);
            if(last)break;
            low=next;
            high=other;
        }
    }

    // Adjacent columns of a painted turn can begin on different rows.
    // Between their two wall planes the longer concealed approach is
    // exposed along one side. Close it down to the actual graded floor.
    bool JoinRearStrip(Terrain land,int neighbor,int stride,int row,int tileRow,int delta,Vector3[] path,Vector3 crest)
    {
        var normal=delta<0?Vector3.UnitX:-Vector3.UnitX;
        int first=neighbor-tileRow*stride;
        for(int k=0;k<16;k++)
        {
            int index=first+k*stride;
            if(!land.StairFloor(index,out var other) || !land.StairShoulderBack(index))continue;
            var beside=delta<0?other.East:other.West;
            if(Math.Abs(beside[^1].Y-(row-tileRow+k)-crest.Z)>.001f)continue;
            float start=beside[^1].Y;
            if(start<path[0].Y)return false;
            for(int j=1;j<path.Length;j++)
            {
                var a=path[j-1];
                var b=path[j];
                if(b.Y<=start)continue;
                if(a.Y<start)a=Terrain.RearStrip.AtY(a,b,start);
                Quad(a,b,b with {Z=crest.Z},a with {Z=crest.Z},normal,unpainted:true,rockSide:true);
            }
            return true;
        }
        return false;
    }

    void HiddenApproach(Terrain.RearStrip strip)
    {
        for(int k=0;k<strip.Count;k++)
        {
            var (a,b,c,d)=strip.Quad(k);
            var cross=Vector3.Cross(c-a,d-b);
            if(cross.Z>0)
                Quad(a,b,c,d,Vector3.Normalize(cross),unpainted:true,paintHiddenGround:true);
        }
    }

    void JoinGround(Scene scene,Terrain land,MapWindow area,bool plumbBanks,int portalEdge)
    {
        // Use the same fractional rim as the diagonal strips above.
        (Vector3 top,Vector3 bottom) Edge(int i,int x,int y,float side)=>land.GroundEdge(i,x,y,side);
        bool backdrop=land.HasOrbitBackdrop;
        bool Fitted(int x,int y)=>land.CoastAt(x,y)!=null;
        var caps=scene.Frame.Profiles;
        bool raisedCliff=caps?.CliffCaps.Count>0;
        bool caves=land.HasCaveCourses;
        bool returns=land.HasPaintedReturns;
        bool wetCliffs=land.HasWetCliff;
        var mine=caps?.MountainMineCourse;
        bool MineStone(int i)=>!land.Edited(i) && mine!.ArchRock(i%w+area.X,i/w+area.Y);
        bool CoastalCut(int a,int b)=>wetCliffs && (land.WetCliffRock(a) || land.WetCliffRock(b)) ||
            mine!=null && MineStone(a)!=MineStone(b);
        bool CliffCap(int i)=>raisedCliff && caps!.CliffCapToe(i)>=0 && !land.Edited(i);
        bool LowerSide(int low,int high)=>!land.IsFace(low) && land.Bed(low)+8<land.Bed(high);
        // The fitted bank and the raised field can meet along a source
        // row at different heights. Connect their actual world edges
        // without spreading the bank over the painted grass.
        if(scene.Frame.TerraceRise==WalkLevels.HilltopRise)
        for(int y=Math.Max(0,448-area.Y);y<Math.Min(h,608-area.Y);y++)
        for(int x=Math.Max(0,160-area.X);x<Math.Min(w,528-area.X);x++)
        {
            if(!land.Tile(x,y).HilltopCreek || backdrop && land.OrbitBackdropAt(x,y))continue;
            int i=y*w+x;
            if(x>0 && Fitted(x,y)!=Fitted(x-1,y))
            {
                var (a,b)=land.ShoreEdge(i-1,x,y,.5f);
                var (c,d)=land.ShoreEdge(i,x,y,-.5f);
                if(a!=c || b!=d)Quad(a,c,d,b,a.Z+b.Z>c.Z+d.Z?Vector3.UnitX:-Vector3.UnitX);
            }
            if(y==0 || Fitted(x,y)==Fitted(x,y-1))continue;
            var (_,left)=land.ShoreEdge(i-w,x,y-1,-.5f);
            var (_,right)=land.ShoreEdge(i-w,x+1,y-1,.5f);
            var (nearLeft,_)=land.ShoreEdge(i,x,y,-.5f);
            var (nearRight,_)=land.ShoreEdge(i,x+1,y,.5f);
            if(left==nearLeft && right==nearRight)continue;
            var normal=Vector3.Cross(nearRight-left,nearLeft-right);
            if(normal.LengthSquared()>0)Quad(left,right,nearRight,nearLeft,Vector3.Normalize(normal.Z<0?-normal:normal));
        }
        // A vertical back and its hidden floor replace a diagonal join.
        // At either end of that run the neighbour can still have a
        // diagonal, especially where the stair paint meets a broken toe.
        // Seal the triangular difference once at each exposed end.
        Vector3 endFloor=default,endFoot=default,endCrest=default;
        void FinishBack()
        {
            if(endFloor!=endFoot && endFloor.X<w)
                Quad(endFloor,endFoot,endCrest,endCrest,Vector3.UnitX,unpainted:true,rockSide:true);
        }
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(land.SideCell(y*w+x) || backdrop && land.OrbitBackdropAt(x,y) || Fitted(x,y))continue;
            int i=y*w+x;
            float z=land.Bed(i);
            bool wall=land.IsFace(i);
            bool bank=land.Bank(i);
            // The opaque parts of the near-bank tiles move the dry edge
            // a few texels into the channel. Close those small steps at
            // their world-space position instead of stretching a join
            // back to the projected water row.
            if(x>0 && raisedCliff && CliffCap(i)!=CliffCap(i-1) &&
                (CliffCap(i)?LowerSide(i-1,i):LowerSide(i,i-1)))
            {
                bool west=CliffCap(i-1);
                var (a,b)=Edge(west?i-1:i,x,y,west?.5f:-.5f);
                float foot=land.Bed(west?i:i-1);
                Quad(a with {Z=foot},b with {Z=foot},b,a,west?Vector3.UnitX:-Vector3.UnitX,unpainted:true,rockSide:true);
            }
            else if(x>0 && !(x==portalEdge &&
                y+area.Y is >=BackwoodsPortal.Top and <BackwoodsPortal.Foot) &&
                !land.SideCell(i-1) && !Fitted(x-1,y) && !CoastalCut(i,i-1) && (!land.SharedEdit(i,i-1) || land.CapJoint(i,i-1)) && !(bank && land.Bank(i-1) && !land.NativeRiser(i) && !land.NativeRiser(i-1)) && (!backdrop || !land.OrbitBackdropAt(x-1,y)))
            {
                float other=land.Bed(i-1);
                bool oldShelf=land.ExistingShelf(i)||land.ExistingShelf(i-1);
                bool shoreTurn=bank || land.Bank(i-1);
                if((!oldShelf || shoreTurn || land.CrossGrade(i) || land.CrossGrade(i-1)) &&
                    (shoreTurn || other!=z || land.Slope(i)!=land.Slope(i-1) || land.Traced(i) || land.Traced(i-1) ||
                    land.CrossGrade(i) || land.CrossGrade(i-1) || land.GradedCourse(i) || land.GradedCourse(i-1)))
                {
                    bool pair=land.Traced(i) && land.Traced(i-1);
                    if(pair && !land.Knot(i) && !land.Knot(i-1) && land.Traced(i-w) && land.Traced(i-w-1))continue;
                    var (a,b)=Edge(i-1,x,y,.5f);
                    var (c,d)=Edge(i,x,y,-.5f);
                    if(pair)
                    {
                        int end=y+1;
                        while(end<h && !land.Knot(end*w+x) && !land.Knot(end*w+x-1) && land.Traced(end*w+x) && land.Traced(end*w+x-1))end++;
                        b=Edge((end-1)*w+x-1,x,end-1,.5f).bottom;
                        d=Edge((end-1)*w+x,x,end-1,-.5f).bottom;
                    }
                    // Two diagonal strips already share a vertical line.
                    // Different row cuts on that line have no side area.
                    if(land.Landscape!=null && land.RearCorner(i,out var foot))
                    {
                        CornerSide(a,b,c,d,y,foot);
                        // A cap can replace a tread at the very next row.
                        // The join between those rows also has a side,
                        // clipped against the same concealed ground.
                        bool west=a.Z>c.Z;
                        var from=west?d:b;
                        if(y+1<h && from.Y<foot[^1].Y)
                        {
                            var to=Edge((west?i:i-1)+w,x,y+1,west?-.5f:.5f).top;
                            // When the high side ends on a tread before
                            // the concealed floor reaches the wall, close
                            // the remaining wedge on that same shared ray.
                            var far=Edge((west?i-1:i)+w,x,y+1,west?.5f:-.5f).top;
                            if(far==to && far.Y<=from.Y+.0001f)to=west?b:d;
                            if(to.Y>from.Y+.0001f)
                            {
                                if(to.Y>foot[^1].Y)to=Terrain.RearStrip.AtY(from,to,foot[^1].Y);
                                CloseToPath(from,to,foot,west?Vector3.UnitX:-Vector3.UnitX);
                            }
                        }
                    }
                    else if(!(a.Y==b.Y && a.Y==c.Y && a.Y==d.Y) && (a!=c || b!=d))
                    {
                        bool stone=!shoreTurn && (land.Landscape!=null
                            ?land.StructuralContact(x,y) || land.StructuralContact(x-1,y)
                            :wall || land.IsFace(i-1) ||
                            land.Tile(x,y).Cliff!=null || land.Tile(x-1,y).Cliff!=null || land.FarmBack(i));
                        Quad(a,c,d,b,other>z?Vector3.UnitX:-Vector3.UnitX,
                            unpainted:stone || caves && (land.CaveCourse(i) || land.CaveCourse(i-1)),rockSide:stone);
                    }
                }
            }
            if(y>0 && land.SideCell(i-w))continue;
            if(y>0 && raisedCliff && CliffCap(i)!=CliffCap(i-w) &&
                (CliffCap(i)?LowerSide(i-w,i):LowerSide(i,i-w)))
            {
                bool north=CliffCap(i-w);
                var (topLeft,bottomLeft)=north?Edge(i-w,x,y-1,-.5f):Edge(i,x,y,-.5f);
                var (topRight,bottomRight)=north?Edge(i-w,x+1,y-1,.5f):Edge(i,x+1,y,.5f);
                var a=north?bottomLeft:topLeft;
                var b=north?bottomRight:topRight;
                int lower=north?i:i-w;
                int lowerRow=lower/w;
                float foot=land.Bed(lower);
                // A shallow bank sample can sit above the lake. Keep the
                // continuation beneath the raised cap on the liquid plane
                // so it cannot cover the exposed water on the same ray.
                if(foot<0 && land.Tile(x,lowerRow).Water)
                    foot=Math.Min(foot,land.WaterLevel(x,lowerRow));
                Quad(a with {Z=foot},b with {Z=foot},b,a,north?Vector3.UnitY:-Vector3.UnitY,unpainted:true,rockSide:foot>=0);
                // The water or low shelf extends beneath the projected
                // crest until it meets the foot of this vertical return.
                Quad(new(x,y+foot,foot),new(x+1,y+foot,foot),
                    b with {Z=foot},a with {Z=foot},Vector3.UnitZ,underDeck:foot<0,unpainted:foot>=0);
                continue;
            }
            // Rock cutouts turn into the bank horizontally. Close the
            // remaining height with a plumb riser, never a camera-facing
            // diagonal. Other boundaries include the rear of the river.
            if(y==0 || Fitted(x,y-1) || CoastalCut(i,i-w) || land.SharedEdit(i,i-w) && !land.CapJoint(i,i-w) ||
                bank || land.Bank(i-w) || land.Slope(i)!=0 || land.Slope(i-w)!=0 ||
                backdrop && land.OrbitBackdropAt(x,y-1))continue;
            if((land.ExistingShelf(i)||land.ExistingShelf(i-w)) && !land.CrossGrade(i) && !land.CrossGrade(i-w))continue;
            // The chamber owns its joins. Only close a real stone/floor
            // boundary, on its shared ray. A box here extends over the
            // next turn or across a passage in the original camera.
            if(land.CaveFace(i) || land.CaveFace(i-w))
            {
                if(land.CaveContact(i,i-w))
                {
                    var (_,left)=Edge(i-w,x,y-1,-.5f);
                    var (_,right)=Edge(i-w,x+1,y-1,.5f);
                    var (lo,_)=Edge(i,x,y,-.5f);
                    var (hi,_)=Edge(i,x+1,y,.5f);
                    if(left!=lo || right!=hi)
                    {
                        var n=Vector3.Normalize(new Vector3(0,1,-1));
                        Quad(left,right,hi,lo,land.CaveFace(i)?-n:n,unpainted:true,rockSide:true);
                    }
                }
                continue;
            }
            // These measured rims and shaped treads keep joins on the
            // shared painted row so a flat cap cannot cover the original face.
            var current=land.Tile(x,y);
            var above=land.Tile(x,y-1);
            bool paintedSeam=land.Landscape!=null || current.TownTerrace || above.TownTerrace ||
                current.HilltopCreek || above.HilltopCreek ||
                current.GroveTerrace || above.GroveTerrace ||
                current.WildernessRim || above.WildernessRim || current.MeadowCliff || above.MeadowCliff ||
                current.BeachEastReturn || above.BeachEastReturn ||
                current.ForestFarmRim || above.ForestFarmRim ||
                current.IslandSoutheastCliff || above.IslandSoutheastCliff;
            bool shapedStair=land.IsRamp(i) &&
                    (current.NativeStair!=null || current.NativeGrade is {Shape:not WalkLevels.GradeShape.FullTile}) ||
                land.IsRamp(i-w) &&
                    (above.NativeStair!=null || above.NativeGrade is {Shape:not WalkLevels.GradeShape.FullTile});
            if(land.FarmBack(i) || land.CrossGrade(i) || land.CrossGrade(i-w) || land.GradedCourse(i) || land.GradedCourse(i-w) ||
                land.Landscape!=null && z>land.Bed(i-w) && land.StairShoulderBack(i))
            {
                var (_,b)=Edge(i-w,x,y-1,-.5f);
                var (_,c)=Edge(i-w,x+1,y-1,.5f);
                var (d,_)=Edge(i,x,y,-.5f);
                var (e,_)=Edge(i,x+1,y,.5f);
                if(b==d && c==e)continue;
                bool cavern=land.CavernCourse(i) || land.CavernCourse(i-w);
                if(cavern && (land.CavernOpening(i) && land.CutGround(i) ||
                    land.CavernOpening(i-w) && land.CutGround(i-w)))continue;
                // A one-pixel turn in a drawn side stays on its shared
                // ray. Boxing it back to the other shelf creates a long
                // horizontal sliver in front of the exposed wall.
                bool side=land.Edited(i) && land.Edited(i-w) &&
                    (land.FittedRockColumns>0 || scene.Frame.NativeFarmCourses || land.Tile(x,y).BackwoodsBand!=0);
                bool cave=caves && (land.CaveCourse(i) || land.CaveCourse(i-w));
                bool fittedReturn=returns && (land.PaintedReturnCell(i) || land.PaintedReturnCell(i-w) ||
                    land.CoversPaintedReturn(x,y,d.Z-b.Z) || land.CoversPaintedReturn(x,y,e.Z-c.Z));
                bool retainingCut=land.StairShoulderBack(i) || land.FarmBack(i);
                if(!retainingCut && (side || land.CapJoint(i,i-w) || cavern || cave || fittedReturn || paintedSeam || shapedStair ||
                    land.OutletGrade(i) || land.OutletGrade(i-w) ||
                    land.WaterfallCourse(i) || land.WaterfallCourse(i-w) ||
                    land.CrossGrade(i) && land.Tile(x,y).IslandSandCrossing ||
                    land.CrossGrade(i-w) && land.Tile(x,y-1).IslandSandCrossing))
                {
                    // Cap the exposed joint on its shared projected row.
                    // A horizontal shelf here would cover upstream rock
                    // and open water in the original view.
                    Vector3 n=Vector3.Normalize(new Vector3(0,1,-1));
                    Quad(b,c,e,d,b.Z+c.Z>d.Z+e.Z?n:-n,unpainted:cave || fittedReturn,
                        rockSide:land.SplitAt(x,y) || land.SplitAt(x,y-1));
                    continue;
                }
                var f=new Vector3(d.X,d.Y,b.Z);
                var g=new Vector3(e.X,e.Y,c.Z);
                // The backing at the turn of a vine face has no
                // visible game texels. Keep its join behind the painted
                // crest when the native camera looks down the same ray.
                bool hiddenVineTurn=land.VineFace(i) || land.VineFace(i-w);
                // The original camera sees only the painted rear lip.
                // Its underside and the new vertical wall exist in orbit.
                bool rearRock=land.FarmBack(i) && !scene.Frame.NativeFarmCourses ||
                    land.Landscape!=null && land.StairShoulderBack(i);
                if(rearRock && land.StairFloor(i,out var floor))
                {
                    HiddenApproach(floor);
                    f=floor.West[^1];
                    g=floor.East[^1];
                }
                else Quad(b,c,g,f,Vector3.UnitZ,unpainted:hiddenVineTurn || rearRock,paintHiddenGround:rearRock);
                Quad(f,g,e,d,b.Z+c.Z>d.Z+e.Z?Vector3.UnitY:-Vector3.UnitY,
                    unpainted:hiddenVineTurn || rearRock,rockSide:rearRock);
                // At the ends of a rear stair cut, the lower plane runs
                // behind the shoulder. Close its triangle against the
                // side wall, where the projected edges meet at a point.
                if(retainingCut)
                {
                    if(x>0 && !land.StairShoulderBack(i-1) && !land.FarmBack(i-1) && b!=f && !land.RearCorner(i,out _) &&
                        !(land.StairFloor(i,out var westStrip) && JoinRearStrip(land,i-1,w,y,(y+area.Y)&15,-1,westStrip.West,d)))
                        Quad(b,f,d,d,-Vector3.UnitX,unpainted:rearRock,rockSide:rearRock);
                    if(x+1<w && !land.StairShoulderBack(i+1) && !land.FarmBack(i+1) && c!=g && !land.RearCorner(i+1,out _) &&
                        !(land.StairFloor(i,out var eastStrip) && JoinRearStrip(land,i+1,w,y,(y+area.Y)&15,1,eastStrip.East,e)))
                        Quad(c,g,e,e,Vector3.UnitX,unpainted:rearRock,rockSide:rearRock);
                }
                continue;
            }
            float low=land.Traced(i-w)||land.IsRamp(i-w)?land.Edges(i-w).Bottom:land.Bed(i-w)-(land.IsFace(i-w)?.5f:0);
            float high=land.Traced(i)||land.IsRamp(i)?land.Edges(i).Top:z+(wall?.5f:0);
            if(Math.Abs(low-high)<.0001f)continue;
            if(land.Landscape!=null && high>low && !land.OpenWater(i) && !land.OpenWater(i-w) &&
                (land.StructuralContact(x,y) || land.StructuralContact(x,y-1)))
            {
                // The far edge is a retaining wall. Extend the hidden floor
                // to the back of its foot instead of leaning the wall
                // along a camera ray. Both panels enter the shadow mesh.
                var a=new Vector3(x,y+low,low);
                var b=new Vector3(x,y+high,low);
                var c=new Vector3(x,y+high,high);
                var dx=Vector3.UnitX;
                Quad(a,a+dx,b+dx,b,Vector3.UnitZ,unpainted:true);
                Quad(b,b+dx,c+dx,c,-Vector3.UnitY,unpainted:true,rockSide:true);
                if(a!=endFloor || c!=endCrest)
                {
                    FinishBack();
                    if(x>0)Quad(a,b,c,c,-Vector3.UnitX,unpainted:true,rockSide:true);
                }
                endFloor=a+dx;endFoot=b+dx;endCrest=c+dx;
                continue;
            }
            if(returns && (land.PaintedReturnCell(i) || land.PaintedReturnCell(i-w) ||
                land.CoversPaintedReturn(x,y,high-low)))
            {
                // A shelf generated across this seam would cover the
                // painted side higher up. The hidden joint stays on
                // the shared native projection of the two endpoints.
                var a=new Vector3(x,y+low,low);
                var b=new Vector3(x,y+high,high);
                var dx=Vector3.UnitX;
                var n=Vector3.Normalize(new Vector3(0,1,-1));
                Quad(a,a+dx,b+dx,b,low>high?n:-n,unpainted:true);
                continue;
            }
            // A narrow part of the painted tent return meets the lower
            // sand on this very row. A forward cap would extend over it.
            bool sandTurn=land.Tile(x,y).IslandSandCrossing &&
                IslandSandCrossing.TurnRow(x+area.X,y+area.Y);
            if(!paintedSeam && !sandTurn && !shapedStair && (land.Traced(i) || land.Traced(i-w) || land.IsRamp(i) || land.IsRamp(i-w) ||
                land.CutGround(i) || land.CutGround(i-w)) && !land.CapCoversNativeFloor(x,y,low,high))
            {
                var a=new Vector3(x,y+low,low);
                var b=new Vector3(x,y+high,high);
                var turn=new Vector3(x,b.Y,a.Z);
                var dx=Vector3.UnitX;
                Quad(a,a+dx,turn+dx,turn,low>high?-Vector3.UnitZ:Vector3.UnitZ);
                Quad(turn,turn+dx,b+dx,b,low>high?Vector3.UnitY:-Vector3.UnitY);
                Quad(a,turn,b,b,-Vector3.UnitX);
                Quad(a+dx,turn+dx,b+dx,b+dx,Vector3.UnitX);
                continue;
            }
            // Natural Standard Farm shore walls stand vertically. The
            // water remains level; the lip meets the dry ground at Z=0.
            bool upperWater=land.OpenWater(i-w),lowerWater=land.OpenWater(i);
            int waterLevel=land.WaterLevel(x,upperWater?y-1:y);
            if(plumbBanks && upperWater!=lowerWater &&
                (high==0 && low==waterLevel || low==0 && high==waterLevel))
            {
                float top=Math.Max(low,high),bottom=Math.Min(low,high);
                float toe=y;
                var n=lowerWater?Vector3.UnitY:Vector3.Normalize(new Vector3(0,-(top-bottom),y-toe));
                Quad(new(x,y,top),new(x+1,y,top),new(x+1,toe,bottom),new(x,toe,bottom),n);
            }
            else Quad(new(x,y+low,low),new(x+1,y+low,low),new(x+1,y+high,high),new(x,y+high,high),
                new(0,-.7071068f,.7071068f),rockSide:land.SplitAt(x,y) || land.SplitAt(x,y-1));
        }
        FinishBack();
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
