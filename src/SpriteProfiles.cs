using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Preserve the painted silhouette before the next batch can cover it.
// Zero is transparent. The other values encode the sprite's own luminance,
// never the colour of a foreground actor, lighting overlay or shadow.
internal sealed class SpriteProfiles
{
    readonly int width,height;
    byte[]? stone;
    readonly Dictionary<int,Stamp> shapes=new();
    internal SpriteProfiles(int width,int height)=>(this.width,this.height)=(width,height);

    internal static bool RockTile(int tile)
    {
        if(MapGeometry.IsCliff(tile) || tile is 296 or 321 or 346 or 371 or 396 or 447 or 448)return true;
        for(int j=0;j<=4;j++)
            if(tile+25*j is 365 or 366 or 369 or 370 or 442 or 443 or >=539 and <=544)return true;
        return false;
    }
    internal void Stone(int x,int y,byte tone)
    {
        if((uint)x<width && (uint)y<height)(stone??=new byte[width*height])[y*width+x]=tone;
    }
    internal byte Sample(int x,int y)=>stone!=null && (uint)x<width && (uint)y<height?stone[y*width+x]:(byte)0;

    // Follow a single contiguous column from inside a known rock stack.
    // Constrain the search to its own rim and toe, even on stacked terraces.
    internal bool Trace(int x,int top,int end,out int rim,out int toe)
    {
        rim=top;toe=end;
        if(stone==null || end-top<12)return false;
        int mid=(top+end)/2;
        if(Sample(x,mid)==0)return false;
        int a=mid,b=mid+1;
        while(a>top-10 && Sample(x,a-1)!=0)a--;
        while(b<end+10 && Sample(x,b)!=0)b++;
        if(b-a<(end-top)*.6f)return false;
        if(Abs(a-top)<=9)rim=a;
        if(Abs(b-end)<=9)toe=b;
        return true;
    }

    internal sealed class Stamp
    {
        public readonly int Left,Top,W,H;
        readonly byte[] pixels;
        public Stamp(int left,int top,int w,int h)
        {
            Left=left;Top=top;W=w;H=h;pixels=new byte[W*H];
        }
        public void Set(int x,int y,byte tone)
        {
            x-=Left;y-=Top;
            if((uint)x<W && (uint)y<H)pixels[y*W+x]=tone;
        }
        public byte[] Crop(Sprite s)
        {
            var result=new byte[s.Width*s.Height];
            for(int y=0;y<s.Height;y++)
                Array.Copy(pixels,(s.Y-Top+y)*W+s.X-Left,result,y*s.Width,s.Width);
            return result;
        }
    }
    internal Stamp? Shape(int id,int left,int top,int w,int h)
    {
        if(w is <1 or >128 || h is <1 or >128)return null;
        if(!shapes.TryGetValue(id,out var stamp))shapes[id]=stamp=new(left,top,w,h);
        return stamp;
    }

    internal void Fit(Proxy[] proxies,bool farmCliffs)
    {
        // Share meshes across identical debris, but keep mirrored or
        // recoloured shapes independent. This cache lives for one build.
        var cache=new Dictionary<(Kind,int,int,string),Structure>();
        for(int id=0;id<proxies.Length;id++)
        {
            var p=proxies[id];var s=p.Art;
            if(s.Width<1 || s.Height<1 || p.Mesh!=null)continue;
            if(farmCliffs && p.Form==Form.Cliff && stone!=null)
            {
                if(Cliff(p) is Structure cliff)proxies[id]=p with { Mesh=cliff };
                continue;
            }
            if(!shapes.TryGetValue(id,out var stamp) || s.X<stamp.Left || s.Y<stamp.Top ||
                s.X+s.Width>stamp.Left+stamp.W || s.Y+s.Height>stamp.Top+stamp.H)continue;
            var pixels=stamp.Crop(s);
            var key=(s.Kind,s.Width,s.Height,Convert.ToBase64String(pixels));
            if(!cache.TryGetValue(key,out var mesh))
                cache[key]=mesh=Foliage(s.Width,s.Height,pixels,s.Kind==Kind.Twig);
            proxies[id]=p with { Mesh=mesh,Depth=mesh.Depth,Front=s.Y+s.Height,
                Form=s.Kind==Kind.Twig?Form.Branch:Form.Shrub };
        }
    }

    // Front and back surfaces have identical art-camera coordinates.
    // Projecting a point along (0,1,1) changes thickness without filling
    // transparent forks, leaf gaps, or the space between separate stems.
    static Structure Foliage(int w,int h,byte[] pixels,bool twig)
    {
        var faces=new List<Facet>();
        int stride=w+1;
        var front=new Vector3[stride*(h+1)];
        var back=new Vector3[front.Length];
        byte At(int x,int y)=>(uint)x<w && (uint)y<h?pixels[y*w+x]:(byte)0;
        // Distance from the nearest transparent boundary gives a local
        // radius. A narrow twig tip stays thin even at the centre of a tile.
        var distance=new int[front.Length];
        for(int y=1;y<h;y++)
        for(int x=1;x<w;x++)
        {
            int i=y*stride+x;
            if(At(x,y)!=0 && At(x-1,y)!=0 && At(x,y-1)!=0 && At(x-1,y-1)!=0)
                distance[i]=1+Math.Min(distance[i-1],distance[i-stride]);
        }
        for(int y=h;y>=0;y--)
        for(int x=w;x>=0;x--)
        {
            int i=y*stride+x;
            if(distance[i]>0)distance[i]=Math.Min(distance[i],1+Math.Min(distance[i+1],distance[i+stride]));
            float radius=distance[i];
            int count=0,sum=0;
            for(int v=y-1;v<=y;v++)
            for(int u=x-1;u<=x;u++)
            {
                byte tone=At(u,v);
                if(tone>0){sum+=tone;count++;}
            }
            float toneFactor=.8f+.45f*sum/(255f*Math.Max(1,count));
            float row=y-h;
            float center=twig?0:-row*.57f;
            float thickness=twig?Min(3.5f,.38f+radius*.92f):Min(h*.26f,.48f+Sqrt(radius)*1.6f);
            float z=Min(-row,center+thickness*toneFactor);
            front[i]=ArtCamera.Surface(x,row,z);
            back[i]=ArtCamera.Surface(x,row,Max(0,center-thickness));
        }
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(At(x,y)==0)continue;
            int a=y*stride+x,b=a+1,c=b+stride,d=a+stride;
            Quad(faces,front[a],front[b],front[c],front[d]);
            Quad(faces,back[a],back[d],back[c],back[b]);
            void Edge(int u,int v)=>Quad(faces,front[v],front[u],back[u],back[v]);
            if(At(x,y-1)==0)Edge(a,b);
            if(At(x+1,y)==0)Edge(b,c);
            if(At(x,y+1)==0)Edge(c,d);
            if(At(x-1,y)==0)Edge(d,a);
        }
        return new(faces.ToArray(),w,h,h);
    }

    static void Quad(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {
        void Tri(Vector3 p,Vector3 q,Vector3 r)
        {
            var n=Vector3.Cross(q-p,r-p);
            if(n.LengthSquared()>1e-9f)faces.Add(new(p,q,r,Vector3.Normalize(n)));
        }
        Tri(a,b,c);Tri(a,c,d);
    }

    // Standard Farm solids have a fixed-height shelf. Trace the toe
    // at every column, then vary the shoulder and rock face independently.
    Structure? Cliff(Proxy p)
    {
        var s=p.Art;
        int w=s.Width,h=s.Height;
        if(h<16 || h>256 || w>1536)return null;
        float rise=h-p.Depth;
        var faces=new List<Facet>();
        int measured=0;
        const int bands=12;
        var previous=new Vector3[bands+1];
        var next=new Vector3[bands+1];
        for(int u=0;u<=w;u++)
        {
            int x=s.X+Math.Min(u,w-1);
            int end=s.Y+h-(p.Diagonal?Math.Min(u,s.Depth):0);
            int start=p.Diagonal?end-44:s.Y;
            if(Trace(x,start,end,out int lip,out int foot))measured++;
            foot=Math.Min(end+(p.Diagonal?4:0),foot);
            float toe=foot-s.Y-h;
            float shoulder=Math.Min(toe-1,Math.Clamp(lip-s.Y-h+rise,-p.Depth,0)+(p.Diagonal?0:p.Depth*.27f));
            next[0]=new(u,-p.Depth,rise);
            for(int k=1;k<=bands;k++)
            {
                float t=(k-1f)/(bands-1);
                int y=(int)Round(lip+(foot-lip-1)*t);
                float relief=(Sample(x,y)-128)/128f*4*t*(1-t);
                next[k]=new(u,shoulder+(toe-shoulder)*t+relief,rise*(1-t));
            }
            if(u>0)
            {
                for(int j=0;j<bands;j++)Quad(faces,previous[j],next[j],next[j+1],previous[j+1]);
                Quad(faces,previous[0] with {Z=0},next[0] with {Z=0},next[0],previous[0]);
                Quad(faces,previous[bands],next[bands],next[0] with {Z=0},previous[0] with {Z=0});
            }
            if(u==0 || u==w)
                for(int j=0;j<bands;j++)
                {
                    var a=next[j];var b=next[j+1];
                    if(u==w)(a,b)=(b,a);
                    Quad(faces,a,b,b with {Z=0},a with {Z=0});
                }
            (previous,next)=(next,previous);
        }
        return measured==0?null:new(faces.ToArray(),w,h,(int)Ceiling(p.Depth));
    }
}
