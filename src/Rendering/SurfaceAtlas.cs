using System.Numerics;

namespace StardewPBR;

// One record per covered native texel. The two oriented values live in
// adjacent GPU texels. A slot is an address for this solve only. The stable
// identity is the mesh instance, face and map-space sample, never screen XY.
internal sealed partial class ProbeSolids
{
    internal const int Width=2048,Row=1024;
    readonly ProbeLattice lattice;
    readonly Scene scene;
    readonly bool enclosed;
    internal ProbeRegion Region {get;private set;}
    ProbeRegion retained;
    readonly Stack<int> unused=new(),bricks=new();
    // A page holds indices, not duplicated geometry. Only pages crossing
    // the resident boundary participate in retirement.
    const int Block=64;
    readonly List<int>?[] fixedPages;
    int PageAt(int x,int y)=>x/Block+(y/Block)*((X+Block-1)/Block);
    int stored;
    internal int ActiveCount=>Count-unused.Count-liveFree.Count;
    internal int Retained {get;private set;}
    internal readonly int X,Y,Z;
    // Conservative bounds over inserted voxels. Retired entries may keep
    // this slab wider but can never cause a newly placed body to be skipped.
    internal int Bottom {get;private set;}=int.MaxValue;
    internal int Top {get;private set;}=int.MinValue;
    internal readonly int BX,BY;
    internal readonly bool Sparse;
    internal float[] Cells;
    int used;
    // A solve can pin one GPU sheet for hundreds of frames. Per-row epochs
    // describe the union of changes since either sheet was last uploaded.
    int[] changedCells=Array.Empty<int>();
    int[] changedPaint=Array.Empty<int>();
    internal bool NewerPaint(int row,int than)=>row<changedPaint.Length && changedPaint[row]>than;
    void MarkPaint(int site)
    {
        int row=site/Row;
        EnsureReturns(row);
        MarkReturn(site);
        if(row>=changedPaint.Length)Array.Resize(ref changedPaint,row+64);
        changedPaint[row]=Epoch;
    }
    internal readonly SurfaceLinks Links;
    internal int Epoch {get;private set;}
    internal int Layout {get;private set;}
    internal bool NewerRow(int row,int than)=>row<changedCells.Length && changedCells[row]>than;
    void Mark(int index)
    {
        int row=index/Width;
        if(row>=changedCells.Length)Array.Resize(ref changedCells,Math.Max(row+64,GridRows+64));
        changedCells[row]=Epoch;
    }
    internal Vector4[] PaintData=Array.Empty<Vector4>();
    internal int Count {get;private set;}
    internal int Ceiling {get;private set;}=-1;
    internal int FixedCount {get;private set;}
    internal int Farmers {get;private set;}
    internal int Rows=>Math.Max(1,(Count+Row-1)/Row);
    internal int GridRows=>(used+Width-1)/Width;
    internal long Storage=>WorkBytes+16L*Links.Changes.Length+4L*Cells.Length+16L*PaintData.Length+4L*(unused.Count+liveFree.Count+bricks.Count)+
        4L*(fixedPages.Sum(p=>p?.Capacity??0)+(sourcePages?.Sum(p=>p?.Capacity??0)??0))+8L*(resident.Values.Sum(p=>p.Hits.Capacity)+recycled.Sum(p=>p.Hits.Capacity)+lampSites.Hits.Capacity);
    internal ProbeSolids(ProbeLattice grid,ModelInstance[] objects,Scene source,ProbeRegion region,bool underground=false)
        :this(grid,objects,source,region,underground,null) {}
    readonly bool speculative;
    ProbeSolids(ProbeLattice grid,ModelInstance[] objects,Scene source,ProbeRegion region,bool underground,List<int>?[]? index)
    {
        sourcePages=index;speculative=index!=null;
        lattice=grid;scene=source;enclosed=source.Frame.Indoors || underground;
        X=(int)grid.Span.X;Y=(int)grid.Span.Y;Z=(int)grid.Span.Z;
        Links=new(grid,X,Y);
        BX=(X+7)/8;BY=(Y+7)/8;
        fixedPages=new List<int>?[((X+Block-1)/Block)*((Y+Block-1)/Block)];
        Sparse=(long)X*Y*Z>1000000;
        used=Sparse?((BX*BY*((Z+7)/8)+Width-1)/Width)*Width:X*Y*Z;
        // At least one occupied eight-deep brick per floor tile is common.
        // Avoid successively copying the entire index while rasterising it.
        int floor=Sparse && !enclosed?Math.Min(8*region.Width*region.Height,4*1024*1024):0;
        Cells=new float[((used+floor+Width-1)/Width)*Width];
        Move(objects,region);
    }

    internal void Move(ModelInstance[] objects,ProbeRegion region)
    {
        if(region==Region)return;
        Epoch++;
        Links.Move(Region,region,Epoch);
        retained=Region;
        if(enclosed)
        {
            // The ceiling is a dense rectangular suffix. A changed room
            // footprint changes its addressing, so repack that suffix.
            Layout=Epoch;
            ClearPoses();
            Count=Ceiling<0?FixedCount:Ceiling;
        }
        else CropPoses(region);
        addingLive=false;moving=null;
        Region=region;
        for(int y=retained.Top/Block;y*Block<retained.Bottom;y++)
        for(int x=retained.Left/Block;x*Block<retained.Right;x++)
        {
            int left=x*Block,top=y*Block;
            if(region.Contains(left,top) && region.Contains(left+Block-1,top+Block-1))continue;
            if(fixedPages[PageAt(left,top)] is not {} page)continue;
            int kept=0;
            foreach(int site in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(page))
            {
                var id=PaintData[site*4+3];
                int xy=(int)id.Z;
                if(region.Contains(xy%X,xy/X)){page[kept++]=site;continue;}
                var index=Cell(xy%X,xy/X,(int)id.W);
                Cells[index]=0;Mark(index);
                PaintData[site*4]=default;MarkPaint(site);
                unused.Push(site);stored--;
            }
            page.RemoveRange(kept,page.Count-kept);
        }
        Retained=stored;
        if(Sparse && retained!=default)
        {
            // Demand edges are aligned to whole bricks. Keep a partially
            // captured brick until the last of its map cells has left.
            // Only columns in the retiring footprint can own a brick.
            // Visiting the perimeter avoids a full 3-D scan on every shift.
            for(int y=retained.Top>>3;y*8<retained.Bottom;y++)
            for(int x=retained.Left>>3;x*8<retained.Right;x++)
            {
                if(x*8<region.Right && y*8<region.Bottom && x*8+8>region.Left && y*8+8>region.Top)continue;
                for(int z=0;z*8<Z;z++)
                {
                    int i=x+BX*(y+BY*z);
                    if(Cells[i]==0)continue;
                    bricks.Push((int)Cells[i]);Cells[i]=0;Mark(i);
                }
            }
        }
        if(!enclosed && TryImport(objects))
        {
            retained=default;FixedCount=Count;
            return;
        }
        var grid=lattice;
        int area=region.Width*region.Height;
        // On large outdoor maps reserve native paint slots once during
        // initial rasterisation. Streamed chunks still grow on demand.
        bool streaming=Sparse && !enclosed && !speculative && area>=262144;
        if(streaming && retained==default && (region.Width<X || region.Height<Y))reserveGrowth=true;
        Ensure(streaming && Count==0?Math.Max(area,Math.Min(3*area,2097152)):area*(enclosed?2:1));
        foreach(var part in objects)
        {
            var m=part.Model;
            Vector3 shift=part.Offset-grid.Low;
            if(m.Max.X+shift.X<region.Left || m.Max.Y+shift.Y<region.Top ||
                m.Min.X+shift.X>region.Right || m.Min.Y+shift.Y>region.Bottom)continue;
            if(m.Min.X+shift.X>=retained.Left && m.Min.Y+shift.Y>=retained.Top &&
                m.Max.X+shift.X<retained.Right && m.Max.Y+shift.Y<retained.Bottom)continue;
            var verts=m.Vertices;var ix=m.Indices;
            for(int j=0;j<ix.Length;j+=3)
                Raster(verts[ix[j]]+shift,verts[ix[j+1]]+shift,verts[ix[j+2]]+shift,part.Owner);
        }
        CompleteArt();
        if(enclosed)
        {
            // The cutaway ceiling has no camera pixels. Its own downward
            // facing sheet closes the same room as the volume boundary.
            Ceiling=Count;
            Ensure(Count+area);
            for(int y=region.Top;y<region.Bottom;y++)for(int x=region.Left;x<region.Right;x++)
                Write(new(x+.5f,y+.5f,grid.Low.Z+grid.Span.Z,6),new(.78f,.76f,.73f,0),
                    new(-Vector3.UnitZ,1),-1,0);
        }
        retained=default;
        FixedCount=Count;
    }

    bool reserveGrowth;
    void ReserveGrowth()
    {
        if(!reserveGrowth)return;
        reserveGrowth=false;
        // Include live geometry in the high water mark. Growing first
        // against just the ground can strand another large array when
        // the first crowded page arrives.
        int extra=Math.Min(Count*7/25,720896);
        int target=(Count+extra+Row-1)/Row*Row*4;
        if(PaintData.Length<target)Array.Resize(ref PaintData,target);
        int reserve=Math.Min(used/3,4096*Width)/Width*Width;
        if(used+reserve>Cells.Length)Array.Resize(ref Cells,used+reserve);
    }

    // A table of 8^3 bricks avoids reserving empty air above a large map.
    // Store brick numbers, so the floating point index stays exact.
    int Cell(int x,int y,int z)
    {
        Bottom=Math.Min(Bottom,z);
        Top=Math.Max(Top,z+1);
        if(!Sparse)return x+X*(y+Y*z);
        int i=(x>>3)+BX*((y>>3)+BY*(z>>3));
        if(Cells[i]==0)
        {
            Mark(i);
            if(bricks.TryPop(out int brick))
            {
                Array.Clear(Cells,brick*512,512);
                Cells[i]=brick;
            }
            else {Cells[i]=used/512;used+=512;}
            Mark((int)Cells[i]*512);
            if(speculative && used>8*1024*1024)throw new OperationCanceledException();
            if(used>Cells.Length)Array.Resize(ref Cells,Math.Max(used+Width,Cells.Length+Math.Max(Width,Cells.Length/2/Width*Width)));
        }
        return (int)Cells[i]*512+(x&7)+8*(y&7)+64*(z&7);
    }
    void Ensure(int required)
    {
        if(speculative && required>524288)throw new OperationCanceledException();
        if(4*required<=PaintData.Length)return;
        int old=PaintData.Length/(Row*4);
        int rows=Math.Max((required+Row-1)/Row,reserveGrowth && old<2048?old*8/5:old*5/4);
        Array.Resize(ref PaintData,4*Row*rows);
    }
    // Linked hits retain crossing sheets and the surface underneath a moving
    // body. Matching triangle halves share one record along their diagonal.
    int Write(Vector4 p,Vector4 pigment,Vector4 n,int owner,int previous,int xy=0,int z=0)
    {
        Ensure(Count+1);
        int i=4*(addingLive?(liveFree.TryPop(out int slot)?slot:Count++):
            p.W!=6 && unused.TryPop(out int free)?free:Count++);
        PaintData[i]=p;PaintData[i+1]=pigment;PaintData[i+2]=n;
        PaintData[i+3]=new(previous,owner,xy,z);
        return i/4+1;
    }
    void Add(int index,Vector4 p,Vector4 dye,Vector4 normal,int owner=-1,int xy=0,int z=0)
    {
        int head=(int)Cells[index];
        if(head>0)
        {
            int a=4*(head-1);
            if((!addingLive || PaintData[a].W<=3 && PaintData[a+3].W==drawing.Id) &&
                PaintData[a+3].Y==owner && (!addingLive || PaintData[a+3].Z==xy) && Vector4.DistanceSquared(PaintData[a],p)<.00001f &&
                MathF.Abs(Vector4.Dot(PaintData[a+2] with {W=0},normal))>.999f)return;
        }
        if(addingLive)z=drawing.Id;
        int site=Write(p,dye,normal,owner,head,xy,z);
        Mark(index);MarkPaint(site-1);
        if(addingLive)
        {
            Include(new Vector3(p.X,p.Y,p.Z));
            drawing.Track(new(p.X,p.Y,p.Z));
            drawing.Hits.Add((index,site));
        }
        else
        {
            (fixedPages[PageAt(xy%X,xy/X)]??=new()).Add(site-1);stored++;
        }
        Cells[index]=site;
        if(p.W==2)Farmers++;
    }

    static Vector3 Color(uint ink)=>new Vector3(ink&255,(ink>>8)&255,(ink>>16)&255)/255;
    void Static(int index,int owner,Vector3 p,Vector3 n,Vector3 face,int axis,int xy,int z)
    {
        var f=scene.Frame;
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y-p.Z);
        if(axis==2 && f.World.RoomTrim.TryGetValue(owner,out var cap) && !cap.Cutaway)y+=cap.PaintShift;
        Vector3 tint=new(.5f);
        float metal=0,rough=1;
        if((uint)x<X && (uint)y<Y)
        {
            int i=y*X+x;
            bool visible=(f.Owner[i]==owner || owner<0) && MathF.Abs(scene.Height[i]-p.Z)<1.25f &&
                MathF.Abs(Vector3.Dot(f.Reconstruction.Normal(scene.SurfaceNormal[i]),n))>.45f;
            if(f.World.Objects.TryGetValue(owner,out var asset) && asset.Paint.Pixel(x,y) is uint paint && paint!=0)
                tint=Color(paint);
            else if(visible || owner>=0 && f.Owner[i]==owner)tint=new Vector3(f.Rgb[i*3],f.Rgb[i*3+1],f.Rgb[i*3+2])/255;
            else if(axis==2 && (f.Underlay?[i]??0) is uint under && under!=0)tint=Color(under);
            if(visible)
            {
                var mat=scene.Materials[i];
                metal=mat.Metal;
                rough=SurfaceRadiometry.Finish(n,f.Reconstruction.Normal(scene.Normal[i]),mat.Rough);
            }
        }
        bool trim=f.World.RoomTrim.TryGetValue(owner,out var edge);
        bool front=trim && !edge.Rear;
        if(owner>=0 && scene.RoomPaint is {} room && (trim || f.World.RoomParts.ContainsKey(owner)))
        {
            var proxy=scene.Proxies[owner];
            uint ink=trim?room.Trim(owner,edge,p,face,scene.Support(proxy)+proxy.Lift,x,y,true):room.Wall(owner,x,y);
            if(ink!=0)tint=Color(ink);
        }
        Add(index,new(p,Finish(owner,x,y,front?7:axis==2 && MathF.Abs(p.Z)<.5f?4:5)),new(tint,metal),new(n,rough),owner,xy,z);
    }
    int Length(int axis)=>axis==0?X:axis==1?Y:Z;
    void Raster(Vector3 a,Vector3 b,Vector3 c,int owner,Cutout? art=null)
    {
        var cross=Vector3.Cross(b-a,c-a);
        var n=Vector3.Abs(cross);
        int k=n.X>n.Y?0:1;
        if(n.Z>ProbeLattice.Component(n,k))k=2;
        if(ProbeLattice.Component(n,k)<1e-7f)return;
        var normal=scene.Frame.Reconstruction.Normal(cross);
        // Material projections use the outward stored-space normal. The
        // two-sided lighting record below uses a canonical physical axis.
        var face=art?.Prop!=null || (owner>=0 && scene.RoomPaint!=null)?Vector3.Normalize(cross):default;
        if(ProbeLattice.Component(normal,k)<0)normal=-normal;
        int u=(k+1)%3,v=(k+2)%3;
        var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
        int endU=Math.Min(Length(u),(int)MathF.Ceiling(ProbeLattice.Component(hi,u)));
        int endV=Math.Min(Length(v),(int)MathF.Ceiling(ProbeLattice.Component(hi,v)));
        if(hi.X<Region.Left || hi.Y<Region.Top || lo.X>Region.Right || lo.Y>Region.Bottom ||
            lo.X>=retained.Left && hi.X<retained.Right && lo.Y>=retained.Top && hi.Y<retained.Bottom)return;
        // A narrow bevel on a solid can run between two sample columns
        // for its whole length. Move that one column onto the facet,
        // in world space. Retain the true hit and the ordinary barycentric
        // bounds. Never grow the silhouette or cross into a nearby prop.
        float SampleOffset(int axis,ref int first,ref int last)
        {
            float min=ProbeLattice.Component(lo,axis),max=ProbeLattice.Component(hi,axis);
            if(max-min>=1 || MathF.Ceiling(min-.5f)+.5f<=max)return .5f;
            float mid=(min+max)*.5f;
            first=Math.Max(first,(int)MathF.Floor(mid));
            last=Math.Min(last,(int)MathF.Floor(mid)+1);
            return mid-first;
        }
        int startU=Math.Max(0,(int)ProbeLattice.Component(lo,u));
        int startV=Math.Max(0,(int)ProbeLattice.Component(lo,v));
        float du=.5f,dv=.5f;
        if(art?.Prop!=null)
        {
            du=SampleOffset(u,ref startU,ref endU);
            dv=SampleOffset(v,ref startV,ref endV);
        }
        var f=b-a;var g=c-a;
        float inv=1/(ProbeLattice.Component(f,u)*ProbeLattice.Component(g,v)-ProbeLattice.Component(f,v)*ProbeLattice.Component(g,u));
        for(int j=startV;j<endV;j++)
        for(int i=startU;i<endU;i++)
        {
            float s=i+du-ProbeLattice.Component(a,u),t=j+dv-ProbeLattice.Component(a,v);
            float x=(s*ProbeLattice.Component(g,v)-t*ProbeLattice.Component(g,u))*inv,y=(t*ProbeLattice.Component(f,u)-s*ProbeLattice.Component(f,v))*inv;
            if(x<-.0001f || y<-.0001f || x+y>1.0001f)continue;
            int depth=(int)MathF.Floor(ProbeLattice.Component(a,k)+x*ProbeLattice.Component(f,k)+y*ProbeLattice.Component(g,k));
            if(depth==Length(k))depth--;
            if((uint)depth>=(uint)Length(k))continue;
            var p=lattice.Low+a+x*f+y*g;
            int px=k==0?depth:u==0?i:j,py=k==1?depth:u==1?i:j,pz=k==2?depth:u==2?i:j;
            if(!Region.Contains(px,py) || retained.Contains(px,py))continue;
            int index=Cell(px,py,pz);
            if(art!=null)Paint(index,art,p,normal,face);
            else Static(index,owner,p,normal,face,k,px+X*py,pz);
        }
    }
}
