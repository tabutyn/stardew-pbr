using System.Numerics;

namespace StardewPBR;

// Sculpt the generic furniture volume against the complete painted alpha.
// In the tilted game camera a different Z on the same view ray does not
// move a texel. Preserve the original seat, armrest and leg openings even
// when the underlying generic model has a broader outline.
internal static class FurnitureSkin
{
    internal static void Fit(Frame frame,Proxy[] proxies)
    {
        var cache=new Dictionary<(Structure,string),Structure>();
        for(int id=0;id<proxies.Length;id++)
        {
            var proxy=proxies[id];
            var sprite=proxy.Art;
            if(sprite.Kind!=Kind.Furniture || proxy.Mesh is not { } template ||
               sprite.Width is <2 or >128 || sprite.Height is <2 or >128 ||
               !frame.World.Paint.TryGetValue(id,out var art))continue;

            var mask=new byte[sprite.Width*sprite.Height];
            int ink=0;
            for(int y=0;y<sprite.Height;y++)
            for(int x=0;x<sprite.Width;x++)
                if(art.Covers(sprite.X+x,sprite.Y+y))
                {
                    mask[y*sprite.Width+x]=1;
                    ink++;
                }
            if(ink==0)continue;
            var key=(template,Convert.ToBase64String(mask));
            if(!cache.TryGetValue(key,out var skin))
                cache[key]=skin=Shape(template,mask);
            proxies[id]=proxy with { Mesh=skin };
        }
    }

    private static Structure Shape(Structure template,byte[] mask)
    {
        int w=template.Width,h=template.Height,stride=w+1;
        var near=new float[mask.Length];
        var far=template.BackSamples();
        var closest=new int[mask.Length];
        var queue=new int[mask.Length];
        Array.Fill(closest,-1);
        int count=0;
        for(int i=0;i<mask.Length;i++)
        {
            if(!template.Hit(i%w,i/w,out near[i],out _))continue;
            closest[i]=i;
            queue[count++]=i;
        }
        if(count==0)return template;
        // Continue the nearest solid surface into a painted extension such
        // as a rolled armrest. A blank texel still contributes no faces.
        for(int i=0;i<count;i++)
        {
            int p=queue[i];
            if(p%w>0)Offer(p-1);
            if(p%w+1<w)Offer(p+1);
            if(p>=w)Offer(p-w);
            if(p+w<closest.Length)Offer(p+w);
            void Offer(int neighbor)
            {
                if(closest[neighbor]>=0)return;
                closest[neighbor]=closest[p];
                queue[count++]=neighbor;
            }
        }

        bool Painted(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        var front=new Vector3[stride*(h+1)];
        var back=new Vector3[front.Length];
        for(int y=0;y<=h;y++)
        for(int x=0;x<=w;x++)
        {
            float high=0,low=0;
            int n=0;
            for(int dv=-1;dv<=0;dv++)
            for(int du=-1;du<=0;du++)
            {
                if(!Painted(x+du,y+dv))continue;
                int texel=(y+dv)*w+x+du;
                int seed=closest[texel];
                float shift=seed/w+.5f-y;
                high+=near[seed]+shift;
                low+=far[seed]+shift;
                n++;
            }
            float z=n==0?0:Math.Clamp(high/n,0,h-y);
            float rear=n==0?0:Math.Clamp(low/n,0,Math.Max(0,z-.28f));
            int i=y*stride+x;
            front[i]=ArtCamera.Surface(x,y-h,z);
            back[i]=ArtCamera.Surface(x,y-h,rear);
        }

        // Large flat tabletops and cabinet doors need only a few facets.
        // Never merge across an alpha edge or a change in the underlying
        // profile, including the rim between a shelf and its side.
        const int patch=4;
        int columns=w/patch;
        var coarse=new bool[columns*(h/patch)];
        for(int y=patch;y+patch<h;y+=patch)
        for(int x=patch;x+patch<w;x+=patch)
        {
            int first=y*stride+x;
            bool okay=true;
            for(int dy=-1;dy<=patch && okay;dy++)
            for(int dx=-1;dx<=patch && okay;dx++)
                okay=Painted(x+dx,y+dy);
            if(!okay || !Planar(front,first) || !Planar(back,first))continue;
            coarse[y/patch*columns+x/patch]=true;
            Flatten(front,first);
            Flatten(back,first);
        }
        float Interpolate(Vector3[] points,int i,int dx,int dy)
        {
            float a=points[i].Z,b=points[i+patch].Z,c=points[i+patch*stride+patch].Z,d=points[i+patch*stride].Z;
            float u=(float)dx/patch,v=(float)dy/patch;
            return u>=v?a+(b-a)*u+(c-b)*v:a+(c-d)*u+(d-a)*v;
        }
        bool Planar(Vector3[] points,int i)
        {
            for(int y=0;y<=patch;y++)
            for(int x=0;x<=patch;x++)
                if(Math.Abs(points[i+y*stride+x].Z-Interpolate(points,i,x,y))>.3f)return false;
            return true;
        }
        void Flatten(Vector3[] points,int i)
        {
            for(int n=1;n<patch;n++)
            {
                points[i+n]=Vector3.Lerp(points[i],points[i+patch],(float)n/patch);
                points[i+n*stride]=Vector3.Lerp(points[i],points[i+patch*stride],(float)n/patch);
                int right=i+patch,bottom=i+patch*stride;
                points[right+n*stride]=Vector3.Lerp(points[right],points[right+patch*stride],(float)n/patch);
                points[bottom+n]=Vector3.Lerp(points[bottom],points[bottom+patch],(float)n/patch);
            }
        }

        var faces=new List<Facet>();
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(!Painted(x,y))continue;
            bool broad=x/patch<columns && y/patch<h/patch && coarse[y/patch*columns+x/patch];
            if(broad && (x%patch!=0 || y%patch!=0))continue;
            int step=broad?patch:1;
            int a=y*stride+x,b=a+step,d=a+stride*step,c=d+step;
            SpriteProfiles.Quad(faces,front[a],front[b],front[c],front[d]);
            SpriteProfiles.Quad(faces,back[a],back[d],back[c],back[b]);
            if(broad)continue;
            void Rim(int u,int v)=>SpriteProfiles.Quad(faces,front[v],front[u],back[u],back[v]);
            if(!Painted(x,y-1))Rim(a,b);
            if(!Painted(x+1,y))Rim(b,c);
            if(!Painted(x,y+1))Rim(c,d);
            if(!Painted(x-1,y))Rim(d,a);
        }
        return new(faces.ToArray(),w,h,template.Depth,true);
    }
}
