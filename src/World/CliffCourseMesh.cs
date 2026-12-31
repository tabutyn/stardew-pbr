namespace StardewPBR;

internal sealed partial class Terrain
{
    // Build the *whole* registered set of sprites on the detached atlas.
    // The only elevation inputs are the landings. A clipped viewport reads
    // the same vertices, including the row just beyond each visible edge.
    internal sealed class CliffCourseMesh
    {
        internal readonly TownCliffCourses.Band Site;
        readonly int stride;
        readonly float[] vertices;
        readonly float[] ends;
        readonly bool[] covered;
        readonly int[] back;
        internal int Back(int col)=>back[col-Site.Left];

        internal bool Owns(int col)=>col>=Site.Left && col<Site.Right && covered[(col-Site.Left)/16];

        internal BankCell Cell(int col,int row)
        {
            // The front layer hides the ground beyond a rear crest.
            // Keep its exact pixel cut. A shared slope here would stretch
            // one row of grass down the entire back of the wall.
            int cut=Back(col);
            if(cut!=0 && row<cut)return new(Site.Base,Site.Base,Site.Base,Site.Base);
            int i=(row-Site.Top)*stride+col-Site.Left;
            return new(vertices[i],ends[i],ends[i+stride],vertices[i+stride]);
        }

        internal CliffCourseMesh(TownCliffCourses.Band site,int[] frames,Func<int,int,int,uint> ink,HashSet<uint> turf)
        {
            Site=site;
            int width=site.Right-site.Left,height=site.Bottom-site.Top,cols=width/16;
            int low=site.Base,high=low+TownTerraces.Terrace;
            stride=width;
            vertices=new float[stride*(height+1)];
            ends=new float[vertices.Length];
            covered=new bool[cols];
            back=new int[width];
            var cache=new Dictionary<CliffArt,CliffProfile>();

            var left=new float[height+1];
            var right=new float[height+1];
            for(int tx=0;tx<cols;tx++)
            {
                int col=site.Left+tx*16;
                var stacks=new List<(int Bottom,CliffProfile Model)>();
                // Only the actual north map boundary may omit a crest.
                // A cropped camera always gets the whole stack above it.
                for(int ty=site.Top==0?2:3;ty<height/16;ty++)
                {
                    int Above(int n)=>ty>=n?frames[(ty-n)*cols+tx]:-1;
                    if(CliffArt.Match(Above(0),Above,northEdge:ty==2) is not { } art)continue;
                    if(!cache.TryGetValue(art,out var model))cache[art]=model=new(art,ink,turf);
                    stacks.Add(((ty+1)*16,model));
                }
                bool rear=site==TownApproaches.West || site==TownApproaches.Southeast;
                if(!rear && stacks.Count==0 && !Enumerable.Range(0,height/16)
                    .Any(row=>frames[row*cols+tx] is 391 or 394 or 416 or 419))continue;
                covered[tx]=true;
                for(int u=0;u<16;u++)
                {
                    int x=tx*16+u;
                    Array.Fill(right,(float)(rear?low:high));
                    for(int y=0;y<height;y+=16)
                    {
                        int id=frames[(y/16)*cols+tx];
                        if(rear && id is 412 or 413 or 414 or 415 or 438 or 439)
                        {
                            // The turf continues south from the first connected
                            // opaque run. Specks above it aren't a second crest.
                            int start=16;
                            while(start>0 && ink(id,u,start-1)>>24>=128)start--;
                            if(start==16)continue;
                            if(back[x]==0 && (y+start==0 || right[y+start-1]<=low))
                                back[x]=site.Top+y+start;
                            Array.Fill(right,(float)high,y+start,height+1-y-start);
                        }
                        if(site==TownApproaches.RiverRun)continue;
                        bool turn=site==TownApproaches.NorthSpur && id is 316 or 341 or 366;
                        if(turn || id is 391 or 394 or 416 or 419 or 369)
                        {
                            bool outer=(id is 391 or 416 || turn)?u==0:u==15;
                            if(turn && outer)Array.Copy(left,y,right,y,17);
                            else Array.Fill(right,(float)(outer?low:high),y,17);
                        }
                    }

                    foreach(var (bottom,model) in stacks)
                    {
                        int origin=bottom-64;
                        // A 544 without its 444 cap is also used as infill
                        // between two slopes. At that joint and at the boards
                        // the neighbouring solid closes the open end. Continue
                        // only the last real section across the transparent lip.
                        int sample=u;
                        bool infill=model.Art.Cap<0 || site==TownApproaches.RiverRun && tx<cols-1;
                        if((infill && model.Art.Foot==544) || TownApproaches.StairEnd(site,col))
                            while(model.Columns[sample]==null && sample!=8)sample+=Math.Sign(8-sample);
                        if(model.Columns[sample] is not { } slice)
                        {
                            // The outside of a cap is open to the adjacent
                            // lane, never a rectangular block of invisible rock.
                            Array.Fill(right,(float)low,Math.Max(0,origin-16),height+1-Math.Max(0,origin-16));
                            continue;
                        }
                        var section=new CliffSection(origin+slice.Lip,origin+slice.Toe,high,low,
                            CliffArt.Edge(model.Art.Foot,bottom,sample+.5f),bottom,model,sample,origin);
                        int begin=Math.Max(0,Math.Min(origin,section.Lip));
                        for(int y=begin;y<=height;y++)right[y]=section.Z(y);
                    }

                    // Each shared edge has one pair of vertices. Y-Z is the
                    // source row, so a drop > 1 would fold the mesh back on
                    // itself. Keep the real toe fixed by clipping from below.
                    for(int y=height-1;y>=0;y--)right[y]=Math.Min(right[y],right[y+1]+1);
                    // A side sprite has two independent surfaces. Share
                    // ordinary wall vertices only within each surface.
                    bool join=x>0 && Owns(col+u-1);
                    bool split=u is 1 or 15 && Enumerable.Range(0,height/16).Any(r=>
                        u==1?frames[r*cols+tx] is 391 or 416 or 316 or 341 or 366:
                            frames[r*cols+tx] is 394 or 419 or 369);
                    for(int y=0;y<=height;y++)
                    {
                        int i=y*stride+x;
                        bool across=join && !split && (back[x-1]==0 || site.Top+y>=back[x-1]);
                        vertices[i]=across?(left[y]+right[y])*.5f:right[y];
                        if(across)ends[i-1]=vertices[i];
                        ends[i]=right[y];
                    }
                    (left,right)=(right,left);
                }
            }

            // A 294..369 return joins two different courses. Its outer edge
            // shares the neighbouring foot while its inner edge stays on the
            // high terrace until the next crest. Keep a single cross section
            // along the alternating 394/419 trims. Taking the maximum of two
            // independent height fields leaves a hollow behind the corner.
            if(site==TownApproaches.RiverRun)
            for(int tx=cols-2;tx>=0;tx--)
            {
                int At(int row)=>frames[row*cols+tx];
                int corner=Enumerable.Range(3,height/16-3).FirstOrDefault(row=>
                    (At(row-3),At(row-2),At(row-1),At(row))==(294,319,344,369));
                if(corner==0)continue;
                int line=corner+1;
                while(line<height/16 && At(line)==369)line++;
                if(line>=height/16 || At(line) is not (394 or 419))continue;
                int start=tx*16;
                for(int y=0;y<=height;y++)
                {
                    int i=y*stride+start;
                    // The outer texel rests on the next course. Its
                    // neighbor keeps the shelf without a connecting strip.
                    vertices[i+15]=ends[i+15]=vertices[i+16]=vertices[i+17];
                }
            }
        }
    }

    void FitTownMeshes(Frame frame)
    {
        if(frame.Profiles?.TownMeshes is not {Count:>0} meshes)return;
        var area=frame.Area;
        foreach(var mesh in meshes)
        {
            var band=mesh.Site;
            int left=Math.Max(band.Left,area.X),right=Math.Min(band.Right,area.X+w);
            int top=Math.Max(band.Top,area.Y),bottom=Math.Min(band.Bottom,area.Y+h);
            for(int col=left;col<right;col++)
            {
                if(!mesh.Owns(col))continue;
                for(int row=top;row<bottom;row++)
                {
                    int x=col-area.X,y=row-area.Y,i=y*w+x;
                    if(!HilltopDry(Tile(x,y)) || Bank(i) || IsRamp(i) || CoastAt(x,y)!=null)continue;
                    var cell=mesh.Cell(col,row);
                    bool wall=Math.Abs(cell.Top-cell.Bottom)>.15f ||
                        Math.Max(Math.Abs(cell.A-cell.B),Math.Abs(cell.C-cell.D))>.75f;
                    SetTownCell(x,y,cell,wall);
                    if(mesh.Back(col)==row)
                    {
                        // Use the same physical retaining wall and hidden
                        // floor as a Front-layer lip on the Farm.
                        farmBacks[i]=(short)band.Base;
                        for(int j=y;j<Math.Min(h,y+16-row%16);j++)farmFeet[j*w+x]=(short)band.Base;
                    }
                }
            }
        }
    }
}
