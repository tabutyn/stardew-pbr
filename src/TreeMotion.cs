using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// A mature wild tree draws two different pieces at the tile's south edge.
// The lower 16x32 frame stays planted while the 48x96 frame swings from
// (24,96). Use the same tree models as the map capture, in local space.
internal sealed class TreeMotion
{
    const int W=WildTreeGeometry.Width,H=WildTreeGeometry.Height;
    readonly Cutout paint;
    readonly PropShape standing;
    readonly Lazy<Structure> moving;
    readonly Lazy<PropShape> trunk;
    PropShape? detached;
    internal PropShape Trunk=>trunk.Value;
    internal readonly PropShape Stump;

    internal TreeMotion(WildTreeProfile profile,uint[] crown,uint[] stump)
    {
        paint=Art(W,H,crown,profile.Mirror,out var mask);
        paint.WildTree=profile;
        // Build the moving pieces only on first use for this atlas frame.
        moving=new(()=>WildTreeGeometry.Build(profile,W,H,0,0,mask,detached:true,bark:Bark(paint)));
        // The two native layers overlap by several rows. Stencil their
        // union once at rest so an internal seam cannot cast a shadow.
        var joined=(uint[])crown.Clone();
        for(int i=0;i<stump.Length;i++)
        {
            int j=(i/16+H-32)*W+16+i%16;
            if((joined[j]>>24)<128)joined[j]=stump[i];
        }
        var whole=Art(W,H,joined,profile.Mirror,out var silhouette);
        whole.WildTree=profile;
        standing=Body(whole,WildTreeGeometry.Build(profile,W,H,0,0,silhouette,detached:true,bark:Bark(whole)));
        var foot=Art(16,32,stump,profile.Mirror,out var cut);
        // The standing lower frame is bark. A cut disk here would
        // sit directly under the upper stem and receive a circular
        // shadow even in grazing light. Keep the authored stem section
        // in its native (16,64) crop until the crown breaks free.
        trunk=new(()=>Body(foot,WildTreeGeometry.Build(profile,16,32,16,0,cut,detached:true)));
        var wood=new List<Facet>();
        PlantGeometry.Stem(wood,new(8,-4,0),new(8,-4,10),6,4);
        Stump=Body(foot,PlantGeometry.Stencil(wood,16,32,cut,minimumHeight:.25f,
            tree:true,physicalStencil:true));
    }

    static Cutout Art(int width,int height,uint[] pixels,bool flip,out byte[] mask)
    {
        var art=new Cutout(width/2,height,width,height);
        mask=new byte[width*height];
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            uint c=pixels[y*width+(flip?width-1-x:x)];
            if((c>>24)<128)continue;
            art.Paint(x,y,c);
            mask[y*width+x]=1;
        }
        return art;
    }

    static bool[] Bark(Cutout art)
    {
        var bark=new bool[W*H];
        for(int y=H/2;y<H;y++)
        for(int x=0;x<W;x++)
            bark[y*W+x]=PlantGeometry.IsBark(art.Pixel(x,y));
        return bark;
    }

    static PropShape Body(Cutout art,Structure mesh)=>new(art,
        new(new(Kind.Tree,0,0,art.Width,art.Height),Form.Shrub,art.Height,mesh.Depth,mesh),
        foliage:true,ownPaint:true);

    internal PropShape? Base(float angle,bool cut,bool removed)=>
        removed?null:cut?Stump:Abs(angle)<.00001f?null:Trunk;

    internal Cutout Pose(int x,int foot,float angle,Cutout? last=null,bool cut=false)
    {
        if(Abs(angle)<.00001f)
        {
            var body=cut?(detached??=Body(paint,moving.Value)):standing;
            return body.Place(x-W/2,foot-H,last);
        }
        var upright=moving.Value;
        float c=Cos(angle),s=Sin(angle);
        int left=(int)Floor(Min(0,s*H)-Abs(c)*W/2),right=(int)Ceiling(Max(0,s*H)+Abs(c)*W/2);
        int top=(int)Floor(Min(0,-c*H)-Abs(s)*W/2),bottom=(int)Ceiling(Max(0,-c*H)+Abs(s)*W/2);
        int width=right-left,height=bottom-top;
        var art=new Cutout(width/2,height,width,height);
        for(int v=0;v<height;v++)
        for(int u=0;u<width;u++)
        {
            float dx=left+u+.5f,dy=top+v+.5f;
            int a=(int)Floor(W/2+c*dx+s*dy),b=(int)Floor(H-s*dx+c*dy);
            if(paint.Covers(a,b))art.Paint(u,v,paint.Pixel(a,b));
        }

        // Rotate the authored triangles around the actual draw pivot.
        // Keep depth through the crown. Clamp low branches along the
        // viewing ray to meet the floor without moving a projected pixel.
        Vector3 Turn(Vector3 p)
        {
            float dx=p.X-W/2,dy=p.Y-p.Z,row=s*dx+c*dy;
            // Keep a thin layer of bark and leaves above the contact
            // plane. Exactly coplanar triangles lose to the ground.
            float z=Max(.25f,p.Y-row);
            return new(c*dx-s*dy-left,row+z-bottom,z);
        }
        var faces=new Facet[upright.WorldFaces.Length];
        for(int i=0;i<faces.Length;i++)
        {
            var f=upright.WorldFaces[i];
            var a=Turn(f.A);var b=Turn(f.B);var d=Turn(f.C);
            var n=Vector3.Cross(b-a,d-a);
            if(Vector3.Dot(Vector3.Cross(f.B-f.A,f.C-f.A),f.Normal)<0)n=-n;
            faces[i]=new(a,b,d,n.LengthSquared()>1e-12f?Vector3.Normalize(n):Vector3.UnitZ,f.CastsShadow);
        }
        var mesh=new Structure(faces,width,height,upright.RearDepth+bottom,true,
            Math.Max(1,upright.ForwardDepth),separateShadowParts:true){NativeContacts=true};
        return Body(art,mesh).Place(x+left,foot+top,support:(x,foot));
    }
}
