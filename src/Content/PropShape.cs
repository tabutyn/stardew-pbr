using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// One per item art variant in a location. Instances share their immutable
// source pixels, triangle mesh, front hits and overhead shadow columns.
internal sealed partial class PropShape
{
    readonly Cutout art;
    readonly Proxy model;
    readonly Structure mesh;
    readonly ShadowSpans? spans;
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Structure,ShadowSpans> sharedSpans=new();
    internal readonly float[]? DepthStamp;
    readonly Vector2[]? relief;
    internal bool HasRelief=>relief!=null;

    internal Vector3 Detail(int u,int v,Vector3 face,Reconstruction camera)
    {
        if(relief==null)return face;
        var d=relief[v*art.Width+u];
        if(Upholstery!=null)face=Upholstery.CushionNormal(u,v,face);
        return ArchitecturalRelief.Apply(face,d.X,d.Y,camera,Kind==Kind.Grass?
            ArchitecturalRelief.Finish.Blades:ArchitecturalRelief.Finish.Building);
    }

    // Shared across placements of this rotated or mirrored frame. Keep
    // relief inside each silhouette, clear of transparent gaps.
    static Vector2[] SpriteRelief(Cutout art)
    {
        var result=new Vector2[art.Width*art.Height];
        static float Tone(uint c)=>((byte)c*.26f+(byte)(c>>8)*.56f+(byte)(c>>16)*.18f)/255;
        float Read(int x,int y,float center)=>art.Covers(x,y)?Tone(art.Pixel(x,y)):center;
        for(int v=0;v<art.Height;v++)
        for(int u=0;u<art.Width;u++)
        {
            int x=art.Left+u,y=art.Y-art.Height+v;
            if(!art.Covers(x,y))continue;
            float c=Tone(art.Pixel(x,y));
            result[v*art.Width+u]=new(Read(x-1,y,c)-Read(x+1,y,c),Read(x,y-1,c)-Read(x,y+1,c));
        }
        return result;
    }
    public Form Form=>model.Form;
    internal Design Design=>model.Art.Design;
    internal Kind Kind=>model.Art.Kind;
    internal bool NativeContacts=>mesh.NativeContacts;
    internal Boulder Mineral=>mesh.Mineral;
    internal MachinePaint? MachineTexture { get; }
    internal ShippingLid.Material? LidPaint { get; }
    internal UpholsteryArt? Upholstery { get; }
    internal bool MetalAt(int x,int rise)=>MachinePaint.MetalTexel(model.Art.Design,art.Width,x,rise,model.Art.Turn) ||
        mesh.Mineral!=Boulder.None && FieldStone.Polished(mesh.Mineral,art.Pixel(art.Left+x,art.Y-rise));
    public int Depth=>mesh.Depth;
    internal int RearDepth=>mesh.RearDepth;
    internal int ForwardDepth=>mesh.ForwardDepth;
    internal float Top=>Max(0,mesh.Center.Z+mesh.Radius.Z);

    internal PropShape(Cutout art,Proxy model,bool foliage=false,ShippingLid.Material? lidPaint=null,bool ownPaint=false,UpholsteryArt? upholstery=null)
    {
        LidPaint=lidPaint;
        Upholstery=upholstery;
        this.art=art;
        this.model=model;
        mesh=model.Mesh!;
        if(Kind is Kind.Rock or Kind.Twig or Kind.Furniture or Kind.Grass or Kind.Chest or Kind.Machine or Kind.Drum or Kind.Box ||
            Builder.MeasuredCraftable(Design) ||
            Design is Design.SewingStation or Design.PreservesJar or Design.StardewTrophy or Design.FortuneCat)
            relief=SpriteRelief(art);
        // A closed container or machine needs its own extended paint even
        // if there is no special texture recipe for this design. Its lid
        // can project outside the sprite when seen from above or behind.
        bool solid=Kind is Kind.Chest or Kind.Machine or Kind.Drum or Kind.Box;
        if(ownPaint || solid && lidPaint==null && upholstery==null || Builder.AuthoredCraftablePaint(model.Art.Design) ||
            (model.Art.Kind is Kind.FallenLog or Kind.Stump or Kind.Rock or Kind.Plant) && mesh.NativeContacts)
            MachineTexture=MachinePaint.From(art,model.Art.Design,foliage?MachinePaint.LeafWrap.From(art,model):default,opening:model.Art.Turn);
        // Shared resources repeat many times per frame. Store one depth
        // stamp per variant, sharing its holes across all placements.
        if(model.Art.Kind is Kind.Tree or Kind.Seedling or Kind.Plant or Kind.Trellis or Kind.Grass or Kind.GiantCrop or Kind.Stump or Kind.FallenLog or Kind.Rock &&
            mesh.Width==art.Width && mesh.Height==art.Height)
        {
            DepthStamp=new float[art.Width*art.Height];
            for(int y=0;y<art.Height;y++)
            for(int x=0;x<art.Width;x++)
                DepthStamp[y*art.Width+x]=art.Covers(art.Left+x,art.Y-art.Height+y)?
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

    public static PropShape? Make(Kind kind,uint[] pixels,bool flip,SpriteProfiles.CropForm crop=default,
        Boulder boulder=Boulder.None,ShrubProfile shrub=default,ForageForm forage=ForageForm.None,
        WildTreeForm sapling=default)
    {
        int rows=kind switch
        {
            Kind.Seedling=>pixels.Length==256?16:32,
            Kind.Grass=>20,
            Kind.Plant or Kind.Trellis=>32,
            Kind.Twig or Kind.Rock or Kind.Brush=>16,
            Kind.Prop when forage!=ForageForm.None=>16,
            _=>0
        };
        int width=kind==Kind.Grass?15:16;
        if(rows==0 || pixels.Length!=width*rows)return null;
        return Fit(kind,width,rows,pixels,flip,crop,boulder:boulder,shrub:shrub,forage:forage,sapling:sapling);
    }

    internal static PropShape? CropPose(bool raised,uint[] pixels,bool flip,SpriteProfiles.CropForm crop,int sway)
    {
        var kind=raised?Kind.Trellis:Kind.Plant;
        if(sway==0 || pixels.Length!=512)return Make(kind,pixels,flip,crop);
        // Rotate the composite (including tint) about the native (8,24)
        // anchor before measuring bounds. Fit mirrors the frame afterwards.
        const int pad=FieldGrowth.Pad,w=16+2*pad,h=32+2*pad;
        var turned=new uint[w*h];
        float angle=(flip?-sway:sway)/64f,cos=Cos(angle),sin=Sin(angle);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            float dx=x+.5f-8-pad,dy=y+.5f-24-pad;
            int u=(int)Floor(8+dx*cos+dy*sin),v=(int)Floor(24-dx*sin+dy*cos);
            if((uint)u<16 && (uint)v<32)turned[y*w+x]=pixels[v*16+u];
        }
        return Fit(kind,w,h,turned,flip,crop,sway:sway);
    }

    internal static PropShape? Resource(Kind kind,int width,int height,uint[] pixels,FieldWoodForm wood=default,Boulder boulder=Boulder.None)
    {
        if(kind is not (Kind.Stump or Kind.FallenLog or Kind.GiantCrop or Kind.Rock) ||
            width is <16 or >128 || height is <16 or >128 || width%16!=0 || height%16!=0 ||
            pixels.Length!=width*height)return null;
        return Fit(kind,width,height,pixels,false,
            wood:width==32 && height==32?wood:FieldWoodForm.None,boulder:boulder);
    }

    internal static PropShape? Fit(Kind kind,int width,int rows,uint[] pixels,bool flip,
        SpriteProfiles.CropForm crop=default,FieldWoodForm wood=default,Boulder boulder=Boulder.None,
        ShrubProfile shrub=default,ForageForm forage=ForageForm.None,WildTreeForm sapling=default,int sway=0,
        OrchardStyle orchard=default,int foot=0)
    {
        var profiles=new SpriteProfiles(width,rows);
        var stamp=profiles.Shape(0,0,0,width,rows,boulder,crop,wood,mirrored:flip,shrub:shrub,forage:forage)!;
        stamp.CropSway=sway;
        stamp.Orchard=orchard;
        if(orchard.Authored)stamp.TreeOrigin=(0,foot);
        if(kind==Kind.Seedling && sapling!=default)stamp.Tree=new(sapling,flip);
        int l=width,r=0,t=rows,b=0;
        uint At(int x,int y)=>pixels[y*width+(flip?width-1-x:x)];
        bool ore=OreGeometry.Model(boulder);
        bool Solid(uint c)=>ore?OreGeometry.Solid(c):shrub.NativeGround?shrub.Solid(c):ForageArt.Solid(forage,(byte)(c>>24));
        for(int y=0;y<rows;y++)
        for(int x=0;x<width;x++)
        {
            uint c=At(x,y);
            if(!Solid(c))continue;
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
            if(Solid(At(x,y)))art.Paint(x,y,At(x,y));
        return new(art,proxies[0],foliage:sapling!=default || shrub.NativeGround || forage!=ForageForm.None && ForageArt.Surface(forage)==Form.Shrub,
            ownPaint:sapling!=default || shrub.NativeGround || forage!=ForageForm.None);
    }

    internal static PropShape FromArt(Cutout art,Design design,Structure geometry,ShippingLid.Material? lidPaint=null) =>
        new(art,new Proxy(new Sprite(Kind.Transport,art.Left,art.Y-art.Height,art.Width,art.Height,Design:design),
            Form.Box,art.Y,geometry.Depth,geometry),lidPaint:lidPaint);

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

    public Cutout Place(int left,int top,Cutout? previous=null,int rise=0,(int X,int Y)? support=null)=>
        previous is {IsCarried:false} && previous.Prop==this && previous.X==left+art.X && previous.Y==top+art.Y &&
            previous.AnchorY==top+art.Y+rise && previous.SupportAnchor==support
            ?previous:new(art,left,top,this){AnchorY=top+art.Y+rise,SupportAnchor=support};
    // Translate Y and Z together so the screen pixel Y-Z stays fixed.
    // Terrain support stays on the landing tile even at a bank or stair.
    public Cutout PlacePickup(int left,int top,int bounce=0,Cutout? previous=null)=>
        Place(left,top,previous,DropGeometry.Clearance+bounce,(left+art.X,top+art.Y+bounce));

    // The object follows the farmer's support (including raised porches)
    // while the native hand animation supplies its exact projected position.
    internal Cutout Carry(int left,int top,(int X,int Y) foot,Cutout? previous=null)
    {
        int front=Math.Max(top+art.Y+DropGeometry.Clearance,foot.Y+3);
        return previous is {IsCarried:true} && previous.Prop==this && previous.X==left+art.X &&
            previous.Y==top+art.Y && previous.SupportAnchor==foot?previous:
            new Cutout(art,left,top,this){AnchorY=front,SupportAnchor=foot,IsCarried=true};
    }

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
        static bool Slab(float a,float b,float size,ref float lo,ref float hi)
        {
            if(Abs(b)<1e-6f)return a>=0 && a<size;
            float enter=-a/b,exit=(size-a)/b;
            lo=Max(lo,Min(enter,exit));
            hi=Min(hi,Max(enter,exit));
            return lo<hi;
        }
        p.Y+=mesh.RearDepth;
        if(!Slab(p.X,d.X,mesh.Width,ref lo,ref hi) ||
           !Slab(p.Y,d.Y,mesh.Depth,ref lo,ref hi) ||
           !Slab(p.Z,d.Z,Top,ref lo,ref hi))return false;
        int count=Math.Max(1,(int)Ceiling((hi-lo)*Max(Abs(d.X),Abs(d.Y))*2));
        float step=(hi-lo)/count;
        for(int k=0;k<count;k++)
        {
            float a=lo+k*step;
            var q=p+d*(a+.5f*step);
            float low=p.Z+d.Z*(d.Z<0?a+step:a);
            int x=(int)Floor(q.X),y=(int)Floor(q.Y);
            if(mesh.BlocksColumn(x,y,Max(0,low),low+Abs(d.Z)*step))return true;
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
        // Local lights move relative to objects. Their exact projections
        // can recur as the cursor passes back across a tile. Bound those
        // entries separately from the sun, retiring old directions first.
        readonly (Structure,Vector3)[]? localKeys;
        int oldest;
        public Shadows(int width,bool local=false)
        {
            this.width=width;
            if(local)localKeys=new (Structure,Vector3)[Limit];
        }
        public void Begin(Vector3 sun)
        {
            if(sun==direction)return;
            keys.Clear();
            oldest=0;
            direction=sun;
        }

        public bool TryCast(PropShape shape,float[] mask,int h,int x,int y,float sx,float sy,float edge)
        {
            var model=shape.mesh;
            if(localKeys!=null && (shape.DepthStamp==null || model.Width*model.Depth<384))return false;
            // Reserve only the direction in which the sun projects each
            // axis. A symmetric margin excluded almost every large crop at
            // dawn, forcing the same columns to be reprojected per instance.
            int dx=(int)Ceiling(shape.Top*Abs(sx)),dy=(int)Ceiling(shape.Top*Abs(sy));
            int left=2+(sx<0?dx:0),top=2+(sy<0?dy:0);
            int w=model.Width+4+dx,rows=model.Depth+4+dy;
            // Keep original clipping semantics at the edge of a section.
            int limit=shape.spans!=null?65536:16384;
            if(x<left || y<top || x-left+w>width || y-top+rows>h || w*rows>limit)return false;
            var key=(model,new Vector3(sx,sy,edge));
            if(!keys.TryGetValue(key,out int index))
            {
                index=keys.Count;
                if(index==Limit)
                {
                    if(localKeys==null)return false;
                    index=oldest;
                    oldest=(oldest+1)%Limit;
                    keys.Remove(localKeys[index]);
                }
                if(localKeys!=null)localKeys[index]=key;
                keys.Add(key,index);
                var stamp=stamps[index]??=new();
                stamp.Clear();
                if(scratch.Length<w*rows)scratch=new float[w*rows];
                else Array.Clear(scratch,0,w*rows);
                shape.Project(scratch,w,rows,left,top,sx,sy,edge);
                for(int v=0;v<rows;v++)
                for(int u=0;u<w;u++)
                {
                    float a=scratch[v*w+u];
                    if(a>0)stamp.Add((v*width+u,a));
                }
            }
            int start=(y-top)*width+x-left;
            foreach(var (offset,amount) in stamps[index])
                mask[start+offset]=Max(mask[start+offset],amount);
            return true;
        }
    }

    readonly record struct Column(float Bottom,float Roof,ShadowGap Gap)
    {
        internal static Column Read(Structure mesh,int x,int y)=>
            new(mesh.Underside(x,y),mesh.Column(x,y),mesh.ColumnGap(x,y));
    }

    // Train bodies repeat entire runs of equal mesh columns. Compress the
    // same occupied intervals used by the ordinary projector.
    sealed class ShadowSpans
    {
        readonly record struct Run(int Left,int Right,int Row,Column Solid);
        readonly Run[] rows;
        internal ShadowSpans(Structure mesh)
        {
            var list=new List<Run>();
            for(int y=0;y<mesh.Depth;y++)
            for(int x=0;x<mesh.Width;)
            {
                int left=x;
                var column=Column.Read(mesh,x++,y);
                while(x<mesh.Width && Column.Read(mesh,x,y)==column)x++;
                if(column.Roof>0)list.Add(new(left,x,y,column));
            }
            rows=list.ToArray();
        }

        internal void Project(float[] mask,int w,int h,int left,int top,float sx,float sy,float penumbra,int rise)
        {
            foreach(var row in rows)
                ProjectColumn(mask,w,h,left+row.Left,left+row.Right,top+row.Row,sx,sy,penumbra,rise,row.Solid);
        }
    }

    internal void Project(float[] mask,int w,int h,int left,int top,float sx,float sy,float penumbra,int rise=0)
    {
        if(spans!=null)
        {
            spans.Project(mask,w,h,left,top,sx,sy,penumbra,rise);
            return;
        }
        for(int y=0;y<mesh.Depth;y++)
        for(int x=0;x<mesh.Width;x++)
        {
            var column=Column.Read(mesh,x,y);
            if(column.Roof>0)
                ProjectColumn(mask,w,h,left+x,left+x+1,top+y,sx,sy,penumbra,rise,column);
        }
    }

    static void ProjectColumn(float[] mask,int w,int h,int left,int right,int row,float sx,float sy,
        float penumbra,int rise,Column column)
    {
        float floor=column.Bottom;
        for(int i=0;i<column.Gap.Count;i++)
        {
            var opening=column.Gap.At(i);
            Interval(floor,opening.Bottom);
            floor=opening.Top;
        }
        Interval(floor,column.Roof);

        void Interval(float bottom,float top)
        {
            int steps=(int)Ceiling((top-bottom)*Max(Abs(sx),Abs(sy)));
            for(int j=0;j<=steps;j++)
            {
                float z=j==0?bottom:bottom+(top-bottom)*j/steps;
                float shadowHeight=z+rise;
                int dx=(int)Round(shadowHeight*sx),y=row+(int)Round(shadowHeight*sy);
                int l=Math.Max(0,left+dx),r=Math.Min(w,right+dx);
                if((uint)y>=h || l>=r)continue;
                int start=y*w+l,end=y*w+r;
                float value=.96f-.16f*z/column.Roof;
                for(int i=start;i<end;i++)mask[i]=Max(mask[i],value);
                float edge=Min(.38f,penumbra*shadowHeight);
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
