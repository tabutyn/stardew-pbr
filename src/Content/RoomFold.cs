using System.Numerics;

namespace StardewPBR;

// Some murals paint the cap, upright and floor in a single drawing.
// Each section gives the two fold lines in source pixels. Varying the
// foot turns the wall in plan. Varying the distance to the cap changes
// the height. Each 16-pixel source keeps its own immutable triangles.
internal sealed class RoomFold
{
    internal readonly record struct Point(int X,float Rim,float Foot);
    internal sealed record Panel(Structure Solid,int Thickness,int? Edge);
    readonly Dictionary<int,Panel> panels=new();

    internal RoomFold(RoomDrawing image,int thickness,params Point[] profile)
    {
        if(thickness<=0 || profile.Length<2 || profile[0].X!=0 || profile[^1].X!=image.Columns*16 ||
            profile.Any(p=>p.Rim<0 || p.Foot<p.Rim+thickness || p.Foot>16*image.Rows))
            throw new ArgumentException("Invalid wall section");
        for(int i=0;i<image.Tiles.Length;i++)
        {
            if(image.Tiles[i]<0)continue;
            int x=i%image.Columns*16,y=i/image.Columns*16;
            if(Build(x,y,thickness,profile) is { } mesh)
                panels.Add(image.Tiles[i],new(mesh,thickness,x==0?0:x+16==profile[^1].X?15:null));
        }
    }

    // A lower course beyond the wall seat can use a band on the
    // preceding stamp as the start of a ledge. Only flat, full-width
    // paint may form that turn. Do not bridge cutouts or door jambs.
    static readonly Dictionary<RoomKey,RoomFold?> ledges=new();
    internal static RoomFold? Ledge(RoomSprite lip,RoomSprite toe)
    {
        var key=lip.Key;
        if(!toe.Full || toe.Key!=(key with {Tile=key.Tile+key.Columns}) ||
            lip.Inset!=0 || lip.Full || lip.Glazed || toe.Glazed)return null;
        lock(ledges)
        {
            if(ledges.TryGetValue(key,out var found))return found;
            return ledges[key]=Read();
        }
        RoomFold? Read()
        {
            int start=0;
            bool Ink(int x,int y)=>lip.Upright.Hit(x,y,out _,out _);
            while(start<16 && !Ink(0,start))start++;
            if(start==0 || start==16)return null;
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
                if(Ink(x,y)!=(y>=start))return null;
            return new(new RoomDrawing(Design.RoomWall,1,key.Tile,toe.Key.Tile),16,
                new(0,start,32),new(16,start,32));
        }
    }

    internal Panel? Find(int tile)=>panels.GetValueOrDefault(tile);

    static Structure? Build(int left,int top,int thickness,Point[] profile)
    {
        var surface=new List<Facet>();
        var solid=new List<Facet>();
        var rear=new Vector3(0,-thickness,0);
        int bottom=top+16;
        float start=0,end=0;
        void Quad(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outside)
        {
            void Triangle(Vector3 u,Vector3 v,Vector3 w)
            {
                var n=Vector3.Cross(v-u,w-u);
                if(n.LengthSquared()<1e-8f)return;
                n=Vector3.Normalize(n);
                faces.Add(new(u,v,w,Vector3.Dot(n,outside)<0?-n:n));
            }
            Triangle(a,b,c);
            Triangle(c,d,a);
        }

        // Use the same stations on both sides of every tile seam.
        // Clip the three bands independently so floor paint never
        // appears on the vertical surface or vice versa.
        for(int k=1;k<profile.Length;k++)
        {
            var a=profile[k-1];var b=profile[k];
            if(a.X>=b.X)throw new ArgumentException("Unordered wall section");
            int l=Math.Max(left,a.X),r=Math.Min(left+16,b.X);
            if(l>=r)continue;
            var cuts=new SortedSet<float>{l,r};
            void Cut(float v,float w,int at)
            {
                if(v==w)return;
                float x=a.X+(at-v)*(b.X-a.X)/(float)(w-v);
                if(x>l && x<r)cuts.Add(x);
            }
            foreach(int v in new[]{top,bottom})
            {
                Cut(a.Rim,b.Rim,v);
                Cut(a.Rim,b.Rim,v-thickness);
                Cut(a.Foot,b.Foot,v);
            }
            Vector3 Edge(float x,int band)
            {
                float t=(x-a.X)/(b.X-a.X);
                float rim=a.Rim+t*(b.Rim-a.Rim),foot=a.Foot+t*(b.Foot-a.Foot);
                float seam=rim+thickness;
                float v=band switch
                {
                    0=>Math.Max(top,rim),1=>Math.Min(bottom,seam),
                    2=>Math.Max(top,seam),3=>Math.Min(bottom,foot),
                    4=>Math.Max(top,foot),_=>bottom
                };
                float z=band<2?foot-seam:band<4?foot-v:0;
                return new(x-left,v-bottom+z,z);
            }
            float x0=l;
            foreach(float x1 in cuts.Skip(1))
            {
                for(int j=0;j<6;j+=2)
                {
                    var p=Edge(x0,j);var q=Edge(x1,j);var s=Edge(x0,j+1);var t=Edge(x1,j+1);
                    if((s.Y-p.Y)+(t.Y-q.Y)+(p.Z-s.Z)+(q.Z-t.Z)<.0001f)continue;
                    var normal=j==2?Vector3.UnitY:Vector3.UnitZ;
                    Quad(surface,p,q,t,s,normal);
                    if(j!=2)continue;
                    Quad(solid,p+rear,s+rear,t+rear,q+rear,-normal);
                    // An interior cross section closes a tile only
                    // where another wall band continues directly above.
                    // Otherwise the painted lip owns the upper surface.
                    if(Math.Abs(p.Y-p.Z+16)<.0001f && Math.Abs(q.Y-q.Z+16)<.0001f)
                        Quad(solid,p+rear,q+rear,q,p,Vector3.UnitZ);
                    Quad(solid,s,t,t+rear,s+rear,-Vector3.UnitZ);
                    if(x0==0)Quad(solid,p,s,s+rear,p+rear,-Vector3.UnitX);
                    if(x1==profile[^1].X)Quad(solid,q,q+rear,t+rear,t,Vector3.UnitX);
                }
                x0=x1;
            }
        }
        if(surface.All(f=>f.A.Z==0 && f.B.Z==0 && f.C.Z==0))return null;
        solid.AddRange(surface);
        foreach(var f in solid)
        {
            start=MathF.Min(start,MathF.Min(f.A.Y,MathF.Min(f.B.Y,f.C.Y)));
            end=MathF.Max(end,MathF.Max(f.A.Y,MathF.Max(f.B.Y,f.C.Y)));
        }
        return new(surface.ToArray(),16,16,Math.Max(1,(int)MathF.Ceiling(-start)),true,
            forwardDepth:(int)MathF.Ceiling(end),physicalFaces:solid.ToArray()){NativeContacts=true};
    }
}
