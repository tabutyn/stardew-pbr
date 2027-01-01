using System.Numerics;
using System.Text.Json;

namespace StardewPBR;

// Source-space instructions are the editable asset. Each occurrence must match
// the entire drawing, including layer and atlas stride, before using the grid.
internal sealed record SpritePattern(string Id,string Name,string Map,bool Floor,bool Repeat,
    SpritePattern.Member[] Members,SpritePattern.Step[] Steps)
{
    internal sealed record Member(int X,int Y,string Layer,string Sheet,int Columns,int Tile);
    internal sealed record Step(string Shape,string Action,float[] Points,float Width,float Amount,float Bevel,
        float Angle,bool Join=false);
    internal int Left()=>Members.Min(m=>m.X);
    internal int Top()=>Members.Min(m=>m.Y);
    internal int Width()=>16*(Members.Max(m=>m.X)+1-Left());
    internal int Height()=>16*(Members.Max(m=>m.Y)+1-Top());

    internal void Validate()
    {
        static bool Text(string? s)=>!string.IsNullOrWhiteSpace(s) && s.Length<=160 && !s.Any(char.IsControl);
        if(!Text(Id) || !Text(Map) || !Text(Name) || Members is not {Length:>0 and <=256} ||
            Steps is not {Length:<=512} || Floor && (Members.Length!=1 || !Repeat) ||
            Members.Any(m=>m==null || (uint)m.X>4095 || (uint)m.Y>4095 || (uint)m.Tile>65535 ||
                m.Columns is <1 or >4096 || !Text(m.Layer) || !Text(m.Sheet) ||
                !(m.Layer.StartsWith("Back") || m.Layer.StartsWith("Buildings") || TerrainSpriteMap.Foreground(m.Layer))) ||
            Members.DistinctBy(m=>(m.X,m.Y,m.Layer)).Count()!=Members.Length || Width()>512 || Height()>512)
            throw new InvalidDataException("Invalid sprite drawing");
        int w=Width(),h=Height();
        long work=0;
        foreach(var s in Steps)
        {
            if(s==null || s.Shape is not ("Line" or "Polygon" or "Pixels") ||
               s.Action is not ("Top" or "Front" or "Slope" or "Raise" or "Inset" or "Bulge" or "Grass 1" or "Grass 2" or "Snow 1" or "Snow 2") ||
               s.Points is not {Length:>=2 and <=131072} || s.Points.Length%2!=0 ||
               s.Shape=="Polygon" && s.Points.Length<6 || !float.IsFinite(s.Width+s.Amount+s.Angle+s.Bevel) ||
               s.Width is <.25f or >64 || Math.Abs(s.Amount)>128 || s.Bevel is <0 or >32 || s.Angle is <0 or >90)
                throw new InvalidDataException("Invalid stencil operation");
            float l=w,r=0,t=h,b=0;
            for(int i=0;i<s.Points.Length;i+=2)
            {
                float x=s.Points[i],y=s.Points[i+1];
                if(!float.IsFinite(x+y) || x<0 || y<0 || x>w || y>h ||
                    s.Shape=="Pixels" && (x>=w || y>=h || x!=(int)x || y!=(int)y))
                    throw new InvalidDataException("Stencil outside the drawing");
                l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
            }
            float pad=s.Shape=="Line"?s.Width:0;
            work+=s.Shape=="Pixels"?s.Points.Length:(long)(r-l+pad+3)*(long)(b-t+pad+3)*s.Points.Length;
            if(work>80000000)throw new InvalidDataException("Simplify the stencil");
        }
    }

    // A plain stamp needs no control lattice. For sculpted surfaces the
    // samples describe displacement, independent of the emitted topology.
    // Thin grooves and individual pixel extrusions may split an interior
    // vertex to make a hard step. They never split the tile boundary.
    internal sealed record Grid(int Width,int Height,float[] Z,Dictionary<int,float> Cuts)
    {
        internal int Index(int u,int v)=>v*(Width+1)+u;
        internal float HeightAt(int u,int v)=>Z.Length==0?0:Z[Index(u,v)];
        internal Vector3 Point(int x,int y,int k)
        {
            int u=x+(k is 1 or 2?1:0),v=y+(k>=2?1:0);
            float z=HeightAt(u,v)+Cuts.GetValueOrDefault(4*(y*Width+x)+k);
            return new(u,v+z,z);
        }
    }

    internal Grid Compile()
    {
        Validate();
        int w=Width(),h=Height();
        if(Steps.All(s=>s.Amount==0 && s.Action is "Raise" or "Top" or "Inset" or "Bulge"))
            return new(w,h,Array.Empty<float>(),new());
        var z=new float[(w+1)*(h+1)];
        var grid=new Grid(w,h,z,new());
        var touched=new int[z.Length];
        int step=0;
        foreach(var s in Steps)Apply(s);
        if(z.Any(v=>!float.IsFinite(v)||Math.Abs(v)>768) ||
           grid.Cuts.Any(pair=>Math.Abs(grid.Point(pair.Key/4%w,pair.Key/4/w,pair.Key%4).Z)>768))
            throw new InvalidDataException("Excessive depth");
        return grid;

        void Apply(Step s)
        {
            // Existing clients can round-trip an unassigned outline as
            // an ordinary zero-displacement stroke without new file types.
            if(s.Action=="Raise" && s.Amount==0)return;
            step++;
            var p=s.Points;
            float l=w,r=0,t=h,b=0;
            for(int i=0;i<p.Length;i+=2)
            {
                l=Math.Min(l,p[i]);r=Math.Max(r,p[i]);
                t=Math.Min(t,p[i+1]);b=Math.Max(b,p[i+1]);
            }
            float rad=s.Shape=="Line"?s.Width*.5f:0;
            if(s.Shape=="Pixels"){r++;b++;}
            // New edge-aligned seams have their lowest point on the line.
            // Old half-pixel grooves retain their original cut cells.
            bool seam=s.Shape=="Line" && rad<=.5f && s.Action=="Inset" && p.All(v=>v==MathF.Truncate(v));
            float angle=s.Action=="Front"?90:s.Action=="Slope"?s.Angle:0;
            float theta=angle*MathF.PI/180;
            // Keep vertical planes exactly vertical, including a long row of joined panels.
            float slope=angle switch {0=>0,45=>.5f,90=>1,_=>MathF.Sin(theta)/(MathF.Cos(theta)+MathF.Sin(theta))};
            float lift=s.Amount;
            if(s.Join && s.Action is "Front" or "Slope" or "Top")
            {
                // The first vertex is a shared hinge. Read its most recent
                // adjoining plane before applying this operation.
                int x=(int)MathF.Round(p[0]),y=(int)MathF.Round(p[1]);
                float edge=z[grid.Index(x,y)];
                lift+=edge-(b-y)*slope;
            }
            HashSet<int>? bridges=null;
            if(s.Shape=="Polygon" && (s.Bevel>0 || s.Action=="Bulge"))
            {
                var segments=new Dictionary<(float,float,float,float),int>();
                for(int i=0,j=p.Length-2;i<p.Length;j=i,i+=2)
                {
                    if(segments.TryGetValue((p[i],p[i+1],p[j],p[j+1]),out int other))
                    {
                        (bridges??=new()).Add(i);
                        bridges.Add(other);
                    }
                    segments[(p[j],p[j+1],p[i],p[i+1])]=i;
                }
            }
            float Distance(float x,float y)
            {
                bool inside=false;
                float best=float.MaxValue;
                var q=new Vector2(x,y);
                for(int i=0,j=s.Shape=="Polygon"?p.Length-2:0;i<p.Length;j=i,i+=2)
                {
                    if(bridges?.Contains(i)==true)continue;
                    var a=new Vector2(p[j],p[j+1]);
                    var d=new Vector2(p[i],p[i+1])-a;
                    float f=d==Vector2.Zero?0:Math.Clamp(Vector2.Dot(q-a,d)/d.LengthSquared(),0,1);
                    best=Math.Min(best,Vector2.DistanceSquared(q,a+f*d));
                    if((a.Y>y)!=(p[i+1]>y) && a.X+d.X*(y-a.Y)/d.Y>x)inside=!inside;
                }
                float distance=MathF.Sqrt(best);
                return s.Shape=="Line"?rad-distance:inside?distance:-distance;
            }
            HashSet<int>? selected=null;
            void Pixel(int x,int y,float distance)
            {
                int cell=y*w+x;
                if(selected!=null && !selected.Add(cell))return;
                for(int k=0;k<4;k++)
                {
                    int u=x+(k is 1 or 2?1:0),v=y+(k>=2?1:0);
                    int i=grid.Index(u,v);
                    bool cut=s.Shape!="Polygon" && u%16!=0 && v%16!=0;
                    if(!cut && touched[i]==step)continue;
                    touched[i]=step;
                    int corner=4*cell+k;
                    float before=z[i]+(cut?grid.Cuts.GetValueOrDefault(corner):0);
                    float inset=distance;
                    if(s.Shape!="Pixels" && !(s.Shape=="Line" && rad<=.5f) && (s.Bevel>0 || s.Action=="Bulge"))
                        inset=Math.Max(0,Distance(u,v));
                    float weight=s.Bevel==0?1:Math.Clamp(inset/s.Bevel,0,1);
                    float value=s.Action switch {
                        "Raise"=>before+s.Amount,
                        "Inset"=>before-Math.Abs(s.Amount),
                        "Bulge"=>before+s.Amount*MathF.Sin(1.5707963f*Math.Clamp(inset/Math.Max(.5f,
                            s.Shape=="Line"?rad:Math.Min(r-l,b-t)*.5f),0,1)),
                        _=>lift+(b-v)*slope
                    };
                    if(seam)weight*=Math.Clamp(Distance(u,v)/rad,0,1);
                    float after=before+(value-before)*weight;
                    if(cut)grid.Cuts[corner]=after-z[i];
                    else z[i]=after;
                }
            }
            if(s.Shape=="Pixels")
            {
                selected=new();
                for(int i=0;i<p.Length;i+=2)Pixel((int)p[i],(int)p[i+1],.5f);
                return;
            }
            for(int y=Math.Max(0,(int)(t-rad));y<Math.Min(h,b+rad);y++)
            for(int x=Math.Max(0,(int)(l-rad));x<Math.Min(w,r+rad);x++)
            {
                float d=Distance(x+.5f,y+.5f);
                if(d>=0 || seam && d>=-.71f)Pixel(x,y,d);
            }
        }
    }
}

internal sealed class PatternStore
{
    internal readonly string FilePath;
    internal SpritePattern[] Drawings {get;private set;}=Array.Empty<SpritePattern>();
    internal string Version {get;private set;}="";
    (long,long)? stamp;
    internal PatternStore(string? file=null)=>FilePath=file??Path.ChangeExtension(SpriteAssignments.DefaultPath,"patterns.json");

    internal static void Check(SpritePattern[] book)
    {
        if(book==null || book.Length>4096 || book.Any(d=>d==null) || book.DistinctBy(d=>d.Id).Count()!=book.Length)
            throw new InvalidDataException("Invalid drawing library");
        foreach(var d in book)d.Validate();
    }

    internal bool Refresh(bool force=false)
    {
        var file=new FileInfo(FilePath);
        var next=file.Exists?(file.LastWriteTimeUtc.Ticks,file.Length):(0L,0L);
        if(!force && next==stamp)return false;
        if(next.Item2>8388608)throw new InvalidDataException("Oversized drawing library");
        byte[] data=file.Exists?File.ReadAllBytes(FilePath):Array.Empty<byte>();
        string version=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));
        if(Version==version){stamp=next;return false;}
        var book=file.Exists?JsonSerializer.Deserialize<SpritePattern[]>(data,TerrainSculpt.Json)
            ??throw new InvalidDataException("Missing drawings"):Array.Empty<SpritePattern>();
        Check(book);
        bool changed=Drawings.Length!=0 || book.Length!=0;
        Drawings=book;Version=version;stamp=next;
        return changed;
    }
}
