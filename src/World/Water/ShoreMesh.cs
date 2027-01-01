using System.Numerics;

namespace StardewPBR;

// Both cameras sample the same triangles. Projected rows are Y-Z and the
// light traces the horizontal footprint, which can straddle two tile rows.
internal class ShoreMesh
{
    internal readonly record struct Panel(Vector3 A,Vector3 B,Vector3 C,Vector3 D)
    {
        internal Vector3 Normal=>Vector3.Normalize(Vector3.Cross(C-A,D-B));
    }
    internal readonly List<Panel> Panels=new();
    readonly Vector3[] samples;
    readonly sbyte[] bed;
    readonly int stride;
    readonly int left,top,level;
    protected ShoreMesh(int x,int y,int width,int height,int water)
    {
        left=x; top=y; stride=width; level=water;
        samples=new Vector3[stride*height];
        // A tile can extend north by the water depth in world space.
        bed=new sbyte[stride*(height-water)];
        Array.Fill(bed,sbyte.MaxValue);
    }

    protected void Add(Panel p)
    {
        Panels.Add(p);
        Raster(p.A,p.B,p.C);
        Raster(p.A,p.C,p.D);
    }

    // Sample the same triangles as Survey. Picking uses projected
    // coordinates, shadow rays use horizontal coordinates. Neither
    // lookup grid becomes geometry when the camera turns.
    void Raster(Vector3 a,Vector3 b,Vector3 c)
    {
        Fill(true);
        Fill(false);
        void Fill(bool projected)
        {
            float Row(Vector3 p)=>projected?p.Y-p.Z:p.Y;
            float v=Row(a),bx=b.X-a.X,by=Row(b)-v,cx=c.X-a.X,cy=Row(c)-v;
            float det=bx*cy-by*cx;
            if(det<=.0001f)return;
            float dx=((b.Z-a.Z)*cy-(c.Z-a.Z)*by)/det;
            float dy=((c.Z-a.Z)*bx-(b.Z-a.Z)*cx)/det;
            int left=(int)MathF.Min(a.X,MathF.Min(b.X,c.X));
            int top=(int)MathF.Floor(MathF.Min(v,MathF.Min(Row(b),Row(c))));
            float right=MathF.Max(a.X,MathF.Max(b.X,c.X)),bottom=MathF.Max(v,MathF.Max(Row(b),Row(c)));
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                float u=x+.5f-a.X,t=y+.5f-v;
                float r=u*cy-t*cx,s=t*bx-u*by;
                if(r<-.0001f || s<-.0001f || r+s>det+.0001f)continue;
                int i=Index(x,y);
                float z=a.Z+dx*u+dy*t;
                if(z<level+.0001f)z=level;
                if(z>-.0001f)z=0;
                if(projected)samples[i]=new(dx,dy,z);
                else
                {
                    // A vertical face projects to one horizontal sample.
                    // Its highest incident triangle is visible from above.
                    ref sbyte cell=ref bed[i-level*stride];
                    if(cell==sbyte.MaxValue || z>cell)cell=(sbyte)MathF.Floor(z);
                }
            }
        }
    }

    int Index(int x,int y)=>(y-top)*stride+x-left;
    internal int Level=>level;
    internal float Height(int x,int y)=>samples[Index(x,y)].Z;
    internal short Floor(int x,int y)=>bed[Index(x,y)-level*stride];
    internal Terrain.BankCell Sample(int x,int y)
    {
        var p=samples[Index(x,y)];
        float z=p.Z;
        if(z==0 || z==level)return new(z,z,z,z);
        // Tangent plane at the texel center for the lighting pass.
        float a=(p.X+p.Y)*.5f,b=(p.X-p.Y)*.5f;
        return new(z-a,z+b,z+a,z-b);
    }
}

[Flags]
internal enum Dry : byte { N=1,E=2,S=4,W=8,NW=16,NE=32,SE=64,SW=128 }

// The same frame can be a straight or a return depending on its neighbours.
// Cache one mesh per (stationary frame, eight neighbours, water datum).
internal sealed class ShoreTile : ShoreMesh
{
    internal static Dry Neighbours(int x,int y,Func<int,int,bool> dry)=>
        (dry(x,y-1)?Dry.N:0) | (dry(x+1,y)?Dry.E:0) |
        (dry(x,y+1)?Dry.S:0) | (dry(x-1,y)?Dry.W:0) |
        (dry(x-1,y-1)?Dry.NW:0) | (dry(x+1,y-1)?Dry.NE:0) |
        (dry(x+1,y+1)?Dry.SE:0) | (dry(x-1,y+1)?Dry.SW:0);

    // A fitted bank uses half-texel knots. At an integral corner
    // the diagonal runs from A to C, including on a clipped panel.
    readonly float[]? knots;
    internal bool Fitted=>knots!=null;
    internal float Corner(int u,int v)
    {
        int a=u==0?0:u==16?17:u,b=v==0?0:v==16?17:v;
        int start=b*18+a,end=start+(u is >0 and <16?1:0)+(v is >0 and <16?18:0);
        return .5f*(knots![start]+knots[end]);
    }

    // Only the boundary of the cut needs subdivision. Split both
    // triangles at their midpoints, retaining the original diagonal
    // and exact heights. A water texel is never extended under rock.
    internal IEnumerable<Panel> Exposed(Func<int,int,bool> keep)
    {
        foreach(var panel in Panels)
        {
            var (a,b,c,d)=panel;
            int left=(int)a.X,right=(int)MathF.Ceiling(c.X);
            int top=(int)(a.Y-a.Z),bottom=(int)MathF.Ceiling(c.Y-c.Z);
            bool first=keep(left,top),mixed=false;
            for(int y=top;y<bottom && !mixed;y++)
            for(int x=left;x<right;x++)
                if(keep(x,y)!=first){mixed=true;break;}
            if(!mixed)
            {
                if(first)yield return panel;
                continue;
            }
            // The grid combines only coplanar horizontal panels.
            if(a.Z==b.Z && b.Z==c.Z && c.Z==d.Z)
            {
                for(int y=top;y<bottom;y++)
                for(int x=left;x<right;x++)
                {
                    if(!keep(x,y))continue;
                    float u=Math.Max(x,a.X),v=Math.Min(x+1,c.X);
                    float n=Math.Max(y+a.Z,a.Y),s=Math.Min(y+1+a.Z,c.Y);
                    yield return new(new(u,n,a.Z),new(v,n,a.Z),new(v,s,a.Z),new(u,s,a.Z));
                }
                continue;
            }
            Vector3 n0=(a+b)*.5f,s0=(c+d)*.5f,w=(a+d)*.5f,e=(b+c)*.5f,m=(a+c)*.5f;
            if(keep(left,top))yield return new(a,n0,m,w);
            if(keep(right-1,top))yield return new(n0,b,e,m);
            if(keep(left,bottom-1))yield return new(w,m,s0,d);
            if(keep(right-1,bottom-1))yield return new(m,e,c,s0);
        }
    }

    // At a hard outlet the bank ends vertically. Both sides of
    // the joint have a vertex at the same X and different heights.
    internal ShoreTile(int level,ushort bank):base(0,0,16,16,level)
    {
        for(int u=0;u<16;)
        {
            bool Land(int x)=>(bank&(1<<x))!=0;
            int start=u,z=Land(u)?0:level;
            while(++u<16 && Land(u)==Land(start)){}
            Add(new(new(start,z,z),new(u,z,z),new(u,16+z,z),new(start,16+z,z)));
        }
    }

    // Split only where the slope changes. The end knots at 0 and 16
    // coincide across tiles, the inner knots are texel centers.
    internal ShoreTile(int level,float[] grid):base(0,0,16,16,level)
    {
        static float Knot(int i)=>i==0?0:i==17?16:i-.5f;
        Vector3 Point(int x,int y)
        {
            float z=grid[18*y+x];
            return new(Knot(x),Knot(y)+z,z);
        }
        Span<bool> used=stackalloc bool[17*17];
        used.Clear();
        for(int y=0;y<17;y++)
        for(int x=0;x<17;x++)
        {
            if(used[y*17+x])continue;
            int u=x+1,v=y+1;
            float z=grid[y*18+x];
            bool Same(int a,int b)=>grid[18*b+a]==z;
            if(Same(u,y) && Same(x,v) && Same(u,v))
            {
                while(u<17 && !used[y*17+u] && Same(u+1,y) && Same(u+1,v))u++;
                while(v<17)
                {
                    int i=x;
                    while(i<u && !used[v*17+i] && Same(i,v+1))i++;
                    if(i!=u || !Same(u,v+1))break;
                    v++;
                }
            }
            for(int b=y;b<v;b++)used.Slice(b*17+x,u-x).Fill(true);
            Add(new(Point(x,y),Point(u,y),Point(u,v),Point(x,v)));
        }
        if(Panels.Count>1)knots=grid;
    }

    // Endpoints are a contract between adjacent cells. Only the interior
    // shoulders follow the ink. Vary the horizontal run, never the height
    // of the dry sand or the receiving water plane.
    internal ShoreTile(Dry dry,int level,uint[]? ink,int outdoorFrame=-1)
        : base(0,0,16,16,level)
    {
        if(level is < -10 or >=0)throw new ArgumentOutOfRangeException(nameof(level));
        bool Has(Dry side)=>(dry&side)!=0;
        bool west=Has(Dry.W),east=Has(Dry.E);
        // Some swamp and pond sheets bake water directly into an opaque
        // frame. For overlays, alpha is reliable even on blue-grey rock.
        bool paintedBed=ink!=null && Array.TrueForAll(ink,c=>c>>24==255);
        Span<Vector3> grid=stackalloc Vector3[36];
        ReadOnlySpan<int> columns=stackalloc int[]{0,4,6,10,12,16};
        for(int j=0;j<6;j++)
        {
            int x=columns[j],i=j*6;
            // The two inner edge knots leave room for either wall to
            // bend through a corner, even in a one-tile-wide channel.
            float seam=x==6?7.75f:x==10?8.25f:x;
            bool rim=x==0 || x==16;
            bool turn=!rim && (x<=6 && west || x>=10 && east);
            bool side=x<=4 && west || x>=12 && east;
            bool north=side || Has(Dry.N) || x<=4 && Has(Dry.NW) || x>=12 && Has(Dry.NE);
            bool south=side || Has(Dry.S) || x<=4 && Has(Dry.SW) || x>=12 && Has(Dry.SE);
            float crest=3,toe=Math.Max(13,3.25f-level),low=14,lip=15;
            float a=x,b=x;
            if(!rim)
            {
                // Offset the upper and lower contours independently. A
                // diagonal corner pivots into the adjacent side course.
                if(north && !side)
                {
                    int u=x==12?11:x;
                    crest=Cap(x);
                    toe=Mean(u,0);
                    if(toe<1)toe=13;
                    crest=Math.Clamp(crest,1,15+level-.25f);
                    toe=Math.Clamp(toe,crest-level+.25f,15);
                    a+=x<=6?.5f:-.5f;
                    b+=x<=6?-.5f:.5f;
                }
                else if(!north){crest=5.5f;toe=9;}
                if(Has(Dry.N) && turn)
                {
                    // Swing the crest round the corner before descending.
                    // The high shoulder follows the diagonal cut, while
                    // the foot has to reach the water inside this cell.
                    if(side){a=b=x;crest=13;toe=14;}
                    else
                    {
                        crest=Math.Min(9,15+level-.25f);
                        toe=15;
                        a=b=seam;
                    }
                }
                float bottom=south && !side?Mean(Math.Min(x,14),3):2;
                low=Math.Clamp(16-bottom,toe+.25f,15.25f);
                lip=Math.Min(low+.65f,15.85f);
            }
            int top=north?0:level,mid=side?0:level,end=south?0:level;
            float c=b,d=b;
            if(turn)
            {
                if(!Has(Dry.N))
                {
                    // Keep a short common tangent through the stitch.
                    // The next shoulder can then track the side artwork.
                    a=seam;
                    crest=1;
                    toe=6;
                    // A side wall needs horizontal clearance as it
                    // recedes from a shared corner on the opposite bank.
                    float SideAt(int row)
                    {
                        float width=Mean(row,x<=6?1:2);
                        if(width==0)width=6;
                        float shift=Math.Clamp((width-6)*.48f,-1,1.7f);
                        return x+(x<=6?1:-1)*((side?-.4f:.25f)+shift);
                    }
                    b=SideAt(6);
                    c=SideAt(11);
                    d=c;
                }
                if(!Has(Dry.S))
                {
                    low=Math.Max(toe+.25f,11);
                    lip=Math.Max(low+.25f,15);
                    d=seam;
                }
            }
            grid[i]=new(seam,top,top);
            grid[i+1]=new(a,crest+top,top);
            grid[i+2]=new(b,toe+mid,mid);
            grid[i+3]=new(c,low+mid,mid);
            grid[i+4]=new(d,lip+end,end);
            grid[i+5]=new(seam,16+end,end);
        }
        // A very narrow replacement sprite may turn the two contours
        // across each other. Shorten the lateral offset until BOTH the
        // camera projection and the shadow footprint are single valued.
        for(int attempt=0;attempt<=5 && !Forward(grid);attempt++)
            for(int i=0;i<grid.Length;i++)
            {
                float seam=grid[i/6*6].X;
                grid[i].X=attempt>=5?seam:(grid[i].X+seam)*.5f;
            }
        for(int x=0;x<5;x++)
        for(int y=0;y<5;y++)
        {
            int i=x*6+y;
            Add(new(grid[i],grid[i+6],grid[i+7],grid[i+1]));
        }

        float Cap(int u)
        {
            if(outdoorFrame==184)return u==6?4:3;
            if(outdoorFrame==211)return 2;
            if(ShoreCap.NorthBank(outdoorFrame))return ShoreCap.CapRows(outdoorFrame,u>8?u-1:u);
            if(ink==null)return 3;
            // First strong change from the flat painted lip to rock.
            uint c=ink[u];
            for(int y=1;y<7;y++)
            {
                uint q=ink[y*16+u];
                if(q>>24!=255 || Math.Abs((byte)c-(byte)q)+Math.Abs((byte)(c>>8)-(byte)(q>>8))+
                    Math.Abs((byte)(c>>16)-(byte)(q>>16))>=92)return y;
            }
            return 3;
        }

        float Mean(int u,int edge)
        {
            if(ink==null)return edge switch {0=>13,3=>2,_=>6};
            int sum=0;
            for(int k=u-1;k<=u+1;k++)
            for(int v=0;v<16;v++)
            {
                int p=edge switch {0=>v*16+k,1=>k*16+v,2=>k*16+15-v,_=>(15-v)*16+k};
                if(ink[p]>>24!=255 || paintedBed && WaterSurface.PaintedWater(ink[p]))break;
                sum++;
            }
            return sum/3f;
        }
    }

    static bool Forward(ReadOnlySpan<Vector3> grid)
    {
        static bool Valid(Vector3 a,Vector3 b,Vector3 c)
        {
            var n=Vector3.Cross(b-a,c-a);
            return n.Z>.001f && n.Z+n.Y>.001f;
        }
        for(int x=0;x<5;x++)
        for(int y=0;y<5;y++)
        {
            int i=x*6+y;
            if(!Valid(grid[i],grid[i+6],grid[i+7]) || !Valid(grid[i],grid[i+7],grid[i+1]))return false;
        }
        return true;
    }
}

// The inventory stores a 3 x 3 example in reading order. A dash is dry,
// a dot is plain water, and a number reuses the selected frame's sheet.
internal static class ShoreCatalog
{
    internal const string Category="Shoreline";
    static readonly string[] seasons={"spring_","summer_","fall_","winter_"};
    internal static string Family(string asset)
    {
        string file=Terrain.MapAsset(asset);
        foreach(string prefix in seasons)
            if(file.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return file[prefix.Length..];
        if(file.StartsWith("Mines/mine",StringComparison.OrdinalIgnoreCase))return "mine";
        return file;
    }

    internal static string?[] Neighbourhood(SpriteEntry sprite)
    {
        string[] fields=sprite.ShoreJoin!.Split(' ');
        if(fields.Length!=9)throw new InvalidDataException("Expected nine shoreline cells.");
        string local="shore:"+Family(sprite.Asset!)+":";
        return Array.ConvertAll(fields,token=>token switch
        {
            "-"=>null,"."=>"",_=>token.Contains(':')?"shore:"+token:local+token
        });
    }

    static readonly Lazy<HashSet<string>> known=new(()=>
    {
        return SpriteCatalog.Packaged().Where(p=>p.Value.Category==Category)
            .Select(p=>p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
    });
    internal static bool Known(string family,int id)=>known.Value.Contains($"shore:{family}:{id}");
}
