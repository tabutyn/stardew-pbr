using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// One per item art variant in a location. Instances share their immutable
// source pixels, triangle mesh, front hits and overhead shadow columns.
internal sealed class PropShape
{
    readonly Cutout art;
    readonly Proxy model;
    readonly Structure mesh;
    readonly ShadowSpans? spans;
    readonly bool raised;
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Structure,ShadowSpans> sharedSpans=new();
    internal readonly float[]? PlantDepth;
    public Form Form=>model.Form;
    public int Depth=>mesh.Depth;
    internal float Top=>Max(0,mesh.Center.Z+mesh.Radius.Z);

    internal PropShape(Cutout art,Proxy model)
    {
        this.art=art;
        this.model=model;
        mesh=model.Mesh!;
        raised=model.Art.Kind==Kind.Furniture ||
            model.Art.Kind is Kind.Drum or Kind.Machine && Builder.RaisedParts(model.Art.Design);
        // Small foliage repeats many times per frame. Store one depth
        // stamp per variant, sharing its holes across all placements.
        if(model.Art.Kind is Kind.Plant or Kind.Trellis or Kind.Grass &&
            mesh.Width==art.Width && mesh.Height==art.Height)
        {
            PlantDepth=new float[art.Width*art.Height];
            for(int y=0;y<art.Height;y++)
            for(int x=0;x<art.Width;x++)
                PlantDepth[y*art.Width+x]=art.Covers(art.Left+x,art.Y-art.Height+y)?
                    Height(x,y):float.NegativeInfinity;
        }
        if(model.Art.Kind==Kind.Transport)spans=sharedSpans.GetValue(mesh,shape=>new(shape));
    }

    // At a half-pixel placement a point sample can lie exactly between two
    // texels. MonoGame insets the UVs towards the middle of each frame.
    // Work in unmirrored atlas coordinates. Make applies the flip later.
    internal static int CropTexel(int pixel,int middle,bool half,bool flipped=false)
    {
        if(!half)return pixel;
        if(flipped)return pixel<middle?pixel+1:pixel;
        return pixel>middle?pixel-1:pixel;
    }

    public static PropShape? Make(Kind kind,uint[] pixels,bool flip)
    {
        int rows=kind switch
        {
            Kind.Grass=>20,
            Kind.Plant or Kind.Trellis=>32,
            Kind.Twig or Kind.Rock or Kind.Brush=>16,
            _=>0
        };
        int width=kind==Kind.Grass?15:16;
        if(rows==0 || pixels.Length!=width*rows)return null;
        var profiles=new SpriteProfiles(width,rows);
        var stamp=profiles.Shape(0,0,0,width,rows)!;
        int l=width,r=0,t=rows,b=0;
        uint At(int x,int y)=>pixels[y*width+(flip?width-1-x:x)];
        for(int y=0;y<rows;y++)
        for(int x=0;x<width;x++)
        {
            uint c=At(x,y);
            if(c>>24<128)continue;
            stamp.Set(x,y,(byte)Max(1,((c&255)+2*((c>>8)&255)+((c>>16)&255))/4));
            l=Math.Min(x,l);r=Math.Max(x+1,r);t=Math.Min(y,t);b=Math.Max(y+1,b);
        }
        if(l>=r)return null;
        var sprite=new Sprite(kind,l,t,r-l,b-t);
        var proxies=new[]{Proxy.Fit(sprite)};
        profiles.Fit(proxies,false);
        if(proxies[0].Mesh==null)return null;
        var art=new Cutout(l+sprite.Width/2,b,sprite.Width,sprite.Height);
        for(int y=t;y<b;y++)
        for(int x=l;x<r;x++)
            if(At(x,y)>>24>=128)art.Paint(x,y,At(x,y));
        return new(art,proxies[0]);
    }

    internal static PropShape FromArt(Cutout art,Design design,Structure geometry) =>
        new(art,new Proxy(new Sprite(Kind.Transport,art.Left,art.Y-art.Height,art.Width,art.Height,Design:design),
            Form.Box,art.Y,geometry.Depth,geometry));

    // The same opaque lid may appear in many colors. Retain the exact
    // mesh only if the replacement has identical coverage, including holes.
    internal PropShape? Repaint(ReadOnlySpan<uint> pixels,int width,int height)
    {
        if(width<=0 || height<=0 || pixels.Length!=width*height || art.Left<0 || art.Y>height ||
            art.Left+art.Width>width || art.Y<art.Height)return null;
        var painted=new Cutout(art.X,art.Y,art.Width,art.Height);
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            uint color=pixels[y*width+x];
            bool solid=(color>>24)>=128;
            if(solid!=art.Covers(x,y))return null;
            if(solid)painted.Paint(x,y,color|0xff000000u);
        }
        return new(painted,model);
    }

    public Cutout Place(int left,int top,Cutout? previous=null,int rise=0)=>
        previous!=null && previous.Prop==this && previous.X==left+art.X && previous.Y==top+art.Y &&
            previous.AnchorY==top+art.Y+rise?previous:new(art,left,top,this){AnchorY=top+art.Y+rise};
    public Proxy At(Cutout item)=>model with {
        Art=model.Art with {X=item.Left,Y=item.Y-item.Height,
            BaseY=model.Art.BaseY==0?0:item.Y+(model.Art.BaseY-art.Y)},Front=item.Y
    };

    public float Height(int x,int y)
    {
        mesh.Hit(x,y,out float z,out _);
        return z;
    }
    public Vector3 Normal(int x,int y)=>
        mesh.Hit(x,y,out _,out var n)?n:Vector3.UnitZ;

    // Clip the ray to the object's tile before consulting the overhead
    // columns. Cast from all directions, including exactly along a row.
    public bool Blocks(Vector3 p,Vector3 d)
    {
        float lo=0,hi=1;
        static bool Slab(float a,float b,int size,ref float lo,ref float hi)
        {
            if(Abs(b)<1e-6f)return a>=0 && a<size;
            float enter=-a/b,exit=(size-a)/b;
            lo=Max(lo,Min(enter,exit));
            hi=Min(hi,Max(enter,exit));
            return lo<hi;
        }
        p.Y+=mesh.Depth;
        if(!Slab(p.X,d.X,mesh.Width,ref lo,ref hi) ||
           !Slab(p.Y,d.Y,mesh.Depth,ref lo,ref hi) ||
           !Slab(p.Z,d.Z,mesh.Height,ref lo,ref hi))return false;
        int count=Math.Max(1,(int)Ceiling((hi-lo)*Max(Abs(d.X),Abs(d.Y))*2));
        float step=(hi-lo)/count;
        for(int k=0;k<count;k++)
        {
            float a=lo+k*step;
            var q=p+d*(a+.5f*step);
            float low=p.Z+d.Z*(d.Z<0?a+step:a);
            int x=(int)Floor(q.X),y=(int)Floor(q.Y);
            if(mesh.Column(x,y)<=Max(0,low))continue;
            if(!raised || low+Abs(d.Z)*step>=mesh.Underside(x,y))return true;
        }
        return false;
    }

    // For a directional light every instance of a resource with the
    // same slope and softness casts the same translated shadow. Store
    // just its nonzero texels, including the soft edge. This cache belongs
    // to the live composition pass, never the static lighting worker.
    internal sealed class Shadows
    {
        // Wet seeds, mirrored leaves and tinted blooms can fill dozens of
        // variants at dawn. Keep room for those small silhouettes.
        const int Limit=96;
        readonly int width;
        readonly Dictionary<(Structure,Vector3),int> keys=new();
        readonly List<(int Offset,float Amount)>[] stamps=new List<(int,float)>[Limit];
        float[] scratch=Array.Empty<float>();
        Vector3 direction;
        public Shadows(int width)=>this.width=width;
        public void Begin(Vector3 sun)
        {
            if(sun==direction)return;
            keys.Clear();
            direction=sun;
        }

        public bool TryCast(PropShape shape,float[] mask,int h,int x,int y,float sx,float sy,float edge)
        {
            var model=shape.mesh;
            int pad=2+(int)Ceiling((model.Center.Z+model.Radius.Z)*Max(Abs(sx),Abs(sy)));
            int w=model.Width+2*pad,rows=model.Depth+2*pad;
            // Keep original clipping semantics at the edge of a section.
            int limit=shape.spans!=null?65536:model.Width<=16 && model.Height<=32?16384:8192;
            if(x<pad || y<pad || x-pad+w>width || y-pad+rows>h || w*rows>limit)return false;
            var key=(model,new Vector3(sx,sy,edge));
            if(!keys.TryGetValue(key,out int index))
            {
                if(keys.Count==Limit)return false;
                index=keys.Count;
                keys.Add(key,index);
                var stamp=stamps[index]??=new();
                stamp.Clear();
                if(scratch.Length<w*rows)scratch=new float[w*rows];
                else Array.Clear(scratch,0,w*rows);
                shape.Project(scratch,w,rows,pad,pad,sx,sy,edge);
                for(int v=0;v<rows;v++)
                for(int u=0;u<w;u++)
                {
                    float a=scratch[v*w+u];
                    if(a>0)stamp.Add((v*width+u,a));
                }
            }
            int start=(y-pad)*width+x-pad;
            foreach(var (offset,amount) in stamps[index])
                mask[start+offset]=Max(mask[start+offset],amount);
            return true;
        }
    }

    // The wide carriage roofs consist of runs of equal-height columns.
    // Move a run at once for each projected step. This gives the same
    // max-coverage samples and soft perimeter as individual columns.
    sealed class ShadowSpans
    {
        readonly record struct Run(int Left,int Right,int Row,float Roof);
        readonly Run[] rows;
        internal ShadowSpans(Structure mesh)
        {
            var list=new List<Run>();
            for(int y=0;y<mesh.Depth;y++)
            for(int x=0;x<mesh.Width;)
            {
                int left=x;
                float top=mesh.Column(x++,y);
                while(x<mesh.Width && mesh.Column(x,y)==top)x++;
                if(top>0)list.Add(new(left,x,y,top));
            }
            rows=list.ToArray();
        }

        internal void Project(float[] mask,int w,int h,int left,int top,float sx,float sy,float penumbra)
        {
            float stretch=Max(Abs(sx),Abs(sy));
            foreach(var row in rows)
            {
                int steps=(int)Ceiling(row.Roof*stretch);
                for(int j=0;j<=steps;j++)
                {
                    float z=j==0?0:row.Roof*j/steps;
                    int x=left+(int)Round(z*sx),y=top+row.Row+(int)Round(z*sy);
                    int l=Math.Max(0,x+row.Left),r=Math.Min(w,x+row.Right);
                    if((uint)y>=h || l>=r)continue;
                    int start=y*w+l,end=y*w+r;
                    float value=.96f-.16f*z/row.Roof;
                    for(int i=start;i<end;i++)mask[i]=Max(mask[i],value);
                    float edge=Min(.38f,penumbra*z);
                    if(edge<=.01f)continue;
                    if(l>0)mask[start-1]=Max(mask[start-1],edge);
                    if(r<w)mask[end]=Max(mask[end],edge);
                    if(y>0)
                        for(int i=start-w;i<end-w;i++)mask[i]=Max(mask[i],edge);
                    if(y+1<h)
                        for(int i=start+w;i<end+w;i++)mask[i]=Max(mask[i],edge);
                }
            }
        }
    }

    internal void Project(float[] mask,int w,int h,int left,int top,float sx,float sy,float penumbra,int rise=0)
    {
        if(spans!=null)
        {
            spans.Project(mask,w,h,left,top,sx,sy,penumbra);
            return;
        }
        for(int y=0;y<mesh.Depth;y++)
        for(int x=0;x<mesh.Width;x++)
        {
            float roof=mesh.Column(x,y);
            if(roof<=0)continue;
            // A raised seat or tabletop cannot cast from the floor.
            float bottom=raised?mesh.Underside(x,y):0;
            int steps=(int)Ceiling((roof-bottom)*Max(Abs(sx),Abs(sy)));
            for(int j=0;j<=steps;j++)
            {
                float z=j==0?bottom:bottom+(roof-bottom)*j/steps;
                int u=left+x+(int)Round((z+rise)*sx),v=top+y+(int)Round((z+rise)*sy);
                if((uint)u>=w || (uint)v>=h)continue;
                int i=v*w+u;
                mask[i]=Max(mask[i],.96f-.16f*z/roof);
                float edge=Min(.38f,penumbra*(z+rise));
                if(edge<=.01f)continue;
                if(u>0)mask[i-1]=Max(mask[i-1],edge);
                if(u+1<w)mask[i+1]=Max(mask[i+1],edge);
                if(v>0)mask[i-w]=Max(mask[i-w],edge);
                if(v+1<h)mask[i+w]=Max(mask[i+w],edge);
            }
        }
    }
}
