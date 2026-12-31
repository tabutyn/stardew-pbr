using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// A root endpoint is a point on the ground viewed down the same
// orthographic ray as its painted pixel. Retain the actual contour,
// including asymmetric toes and the inset at the back of a stump.
internal sealed record RootFoot(int[] Ends,float X,float Y)
{
    // A second pair of roots flares out behind the front toes. Their
    // side pixels can join solid bark all the way to the first pair.
    internal int RearRow {get;init;}
    internal int Left {get;init;}
    internal int Right {get;init;}

    internal static RootFoot? Trace(int width,int height,byte[] mask,int band,bool stump=false)
    {
        if(width<3 || band<2)return null;
        var ends=new int[width];
        int bottom=0;
        for(int x=0;x<width;x++)
        for(int y=height;y>Math.Max(0,height-band);y--)
            if(mask[(y-1)*width+x]!=0){ends[x]=y;bottom=Math.Max(bottom,y);break;}
        // A clipped crown is not a root. Start on the lowest connected
        // run near the stem, then follow its shoulders in both directions.
        if(bottom==0 || bottom<height-Math.Min(8,band/2))return null;
        int anchor=-1;
        for(int x=0;x<width;x++)
            if(ends[x]>=bottom-1 && ends[x]>0 &&
                (anchor<0 || Abs(x+.5f-width*.5f)<Abs(anchor+.5f-width*.5f)))anchor=x;
        int l=anchor,r=anchor;
        while(l>0 && ends[l-1]>0 && Abs(ends[l-1]-ends[l])<=8)l--;
        while(r+1<width && ends[r+1]>0 && Abs(ends[r+1]-ends[r])<=8)r++;
        // A double-width trunk can fan out over three complete tiles.
        // Reject a cropped canopy by its span relative to the source
        // canvas, not by a two-tile limit on the root flare.
        if(l>=r || !stump && r-l>=Math.Max(32,width/2))return null;
        int rear=bottom;
        for(int i=0;i<width;i++)
            if(i<l || i>r)ends[i]=0;
            else rear=Math.Min(rear,ends[i]);
        // Use the first wide row of the root flare, even where no
        // transparent line separates the rear toes from the front pair.
        int rearRow=0;
        if(!stump && height>=44 && r-l>=11)
        {
            int span=r-l+1;
            int reach=Math.Min(band,Math.Clamp(span,15,27));
            for(int y=Math.Max(0,bottom-reach);y<bottom-5;y++)
            {
                int n=0;
                for(int x=l;x<=r;x++)if(mask[y*width+x]!=0)n++;
                if(n<span*.67f)continue;
                if(y>bottom-reach)rearRow=y;
                break;
            }
        }
        return new(ends,(l+r+1)*.5f,(rear+bottom)*.5f-height){RearRow=rearRow,Left=l,Right=r+1};
    }

    // The large map-tree sprites paint rear toes above the lowest
    // central toe. Follow the local lawn separately for each vertex.
    // Moving both world Y and Z keeps the bark in its exact art pixel.
    internal static Structure Drape(Structure source,Func<int,int,float> floor)
    {
        int w=source.Width,h=source.Height;
        var points=new Dictionary<Vector3,Vector3>();
        Vector3 SeatPoint(Vector3 p)
        {
            float row=p.Y-p.Z;
            if(row<=-32)return p;
            if(points.TryGetValue(p,out var result))return result;
            float bend=Math.Clamp((row+32)/9,0,1);
            float outer=Math.Clamp((Math.Abs(p.X-w*.5f)-5)/3,0,1);
            float splay=w==96?Math.Clamp((row+28)/5,0,1):Math.Clamp((row+21)/7,0,1);
            float lift=Math.Clamp(floor((int)p.X,h+(int)Round(row)),-4,4);
            float height=p.Z*(1-outer*splay)+lift+.18f;
            return points[p]=ArtCamera.Surface(p.X,row,p.Z+(height-p.Z)*bend);
        }
        var faces=new Facet[source.Faces.Length];
        for(int i=0;i<faces.Length;i++)
        {
            var f=source.Faces[i];
            var a=SeatPoint(f.A);var b=SeatPoint(f.B);var c=SeatPoint(f.C);
            if(a==f.A && b==f.B && c==f.C){faces[i]=f;continue;}
            var n=Vector3.Cross(b-a,c-a);
            faces[i]=new(a,b,c,n.LengthSquared()>1e-9f?Vector3.Normalize(n):f.Normal,f.CastsShadow);
        }
        return new(faces,w,h,source.RearDepth,true,source.ForwardDepth,separateShadowParts:true){NativeContacts=true};
    }

    internal int Edge(int x)
    {
        int a=x>0?Ends[x-1]:0,b=x<Ends.Length?Ends[x]:0;
        return a==0?b:b==0?a:Math.Min(a,b);
    }

    internal float Weight(int x,int y)
    {
        int end=Edge(x);
        if(end==0)return 1;
        // A short rear toe can be joined to a longer foreground root
        // by opaque bark. Seat the outer flare as well as its last row.
        float radius=x<X?X-Left:Right-X;
        float side=Math.Clamp((Abs(x-X)/radius-.34f)/.28f,0,1);
        float t=Math.Clamp((end-y-side*1.5f)/5f,0,1);
        float weight=t*t*(3-2*t);
        if(RearRow>0 && y>=RearRow-6)
        {
            float down=Math.Clamp((y-RearRow+6)/6f,0,1);
            weight*=1-side*side*(3-2*side)*down*down*(3-2*down);
        }
        return weight;
    }

    // Shift complete rings together. Blend back to authored branch
    // positions above the trunk and leave fruit and crowns undisturbed.
    internal void Seat(List<Facet> faces,int height)
    {
        float x0=float.PositiveInfinity,x1=float.NegativeInfinity,y0=x0,y1=x1;
        void Read(Vector3 v)
        {
            if(v.Z>1.5f)return;
            x0=Min(x0,v.X);x1=Max(x1,v.X);y0=Min(y0,v.Y);y1=Max(y1,v.Y);
        }
        foreach(var f in faces){Read(f.A);Read(f.B);Read(f.C);}
        if(x0>x1)return;
        var delta=new Vector3(X-(x0+x1)*.5f,Y-(y0+y1)*.5f,0);
        Vector3 Shift(Vector3 v)=>v+delta*Math.Clamp(1-(v.Z-7)/21,0,1);
        for(int i=0;i<faces.Count;i++)
        {
            var f=faces[i];
            if(f.A.Z>=28 && f.B.Z>=28 && f.C.Z>=28)continue;
            var a=Shift(f.A);var b=Shift(f.B);var c=Shift(f.C);
            var n=Vector3.Cross(b-a,c-a);
            if(n.LengthSquared()<1e-10f)continue;
            faces[i]=new(a,b,c,Vector3.Normalize(Vector3.Dot(f.Normal,n)<0?-n:n),f.CastsShadow);
        }
        // Tie the solid used by side lighting and shadows to every
        // measured toe. Adjacent wedges share the exact same edge.
        var shoulder=new Vector3(X,Y,5);
        var foot=shoulder with {Z=0};
        for(int x=0;x<Ends.Length;x++)
        {
            if(Ends[x]==0)continue;
            var a=new Vector3(x,Edge(x)-height,0);
            var b=new Vector3(x+1,Edge(x+1)-height,0);
            var n=Vector3.Normalize(Vector3.Cross(a-shoulder,b-shoulder));
            faces.Add(new(shoulder,a,b,n.Z<0?-n:n));
            if(MathF.Abs(n.Z)>.0001f)faces.Add(new(foot,b,a,-Vector3.UnitZ));
        }
    }
}

internal static class PlantGeometry
{
    // Only classify the visible stem. Autumn foliage has similar colours
    // to bark and must not be pulled into a narrow central column.
    internal static bool IsBark(uint pixel)
    {
        int r=(int)(pixel&255),g=(int)(pixel>>8&255),b=(int)(pixel>>16&255);
        return pixel>>24>=128 && r>g+6 && g>=b && r>b+13;
    }

    internal static Structure Stencil(List<Facet> faces,int width,int height,byte[] mask,float minimumHeight=0,
        bool separateShadowParts=false,bool physicalStencil=false,bool tree=false,
        float relief=1,float floatHeight=0,bool[]? bark=null)
    {
        var roots=tree?RootFoot.Trace(width,height,mask,Math.Min(16,height/3)):null;
        roots?.Seat(faces,height);
        // Keep the authored crown depth, but cut the rotated and shadow
        // meshes to the same outline as the original-camera contacts.
        physicalStencil|=roots!=null && height>=44 && roots.Right-roots.Left>=8;
        int back=Math.Max(1,(int)Ceiling(-faces.Min(f=>Min(f.A.Y,Min(f.B.Y,f.C.Y)))));
        float peak=physicalStencil?faces.Max(f=>Max(f.A.Z,Max(f.B.Z,f.C.Z))):0;
        int front=Math.Max(0,(int)Ceiling(faces.Max(f=>Max(f.A.Y,Max(f.B.Y,f.C.Y)))));
        return SpriteSkin.Shape(new Structure(faces.ToArray(),width,height,back,true,front,separateShadowParts:separateShadowParts),mask,false,
            preserveSolid:!physicalStencil,measuredContacts:true,minimumHeight:minimumHeight,
            stenciledShadowGaps:physicalStencil && separateShadowParts,roots:roots,
            compactRuns:physicalStencil,forwardPaint:tree && physicalStencil?front:(int)Ceiling(floatHeight),
            contour:physicalStencil?Fit:null);

        // Transform both sides along the viewing ray. The image stays
        // fixed while the cast footprint follows the new profile.
        (float,float) Fit(int x,int y,float z,float rear)
        {
            float top=Min(peak,tree?z:Min(z,height-y))*relief;
            if(tree && roots!=null && y>height-26)
            {
                float lower=Math.Clamp((y-height+26)/8f,0,1);
                // Continue the stem under the canopy, narrowing the
                // projection towards the tips before RootFoot seats it.
                top=Min(top,height-y+1-lower);
            }
            if(bark!=null && y<height-24)
            {
                // Thin the crown at each alpha boundary, including windows
                // between branches. Keep its centre on the same camera ray.
                int covered=0;
                for(int v=Math.Max(0,y-1);v<=Math.Min(height-1,y);v++)
                for(int u=Math.Max(0,x-1);u<=Math.Min(width-1,x);u++)
                    if(mask[v*width+u]!=0)covered++;
                float taper=(4-covered)*.14f*Math.Clamp((height-24-y)/8f,0,1);
                float trim=Max(0,top-rear-.5f)*taper;
                top-=trim;rear+=trim;
            }
            if(bark!=null && y>=height-38 && y<height && Abs(x-width*.5f)<=9)
            {
                // Vertices sit between four texels. Include the outside
                // boundary of the last bark pixel and both edges of a bend.
                int left=Math.Min(x,width-1),row=y*width;
                if(!bark[row+left] && x>0 && bark[row+x-1])left=x-1;
                if(!bark[row+left] && y>0)
                {
                    row-=width;
                    if(!bark[row+left] && x>0 && bark[row+x-1])left=x-1;
                }
                int right=left;
                if(bark[row+left])
                {
                    while(left>0 && bark[row+left-1])left--;
                    while(right+1<width && bark[row+right+1])right++;
                    if(right-left is >=2 and <=15 && left<=width/2+3 && right>=width/2-3)
                    {
                        // Curved bark relief follows the painted bend of the stem.
                        float radius=(right-left+1)*.5f;
                        float u=(x-left-radius)/radius;
                        float arc=Sqrt(Max(0,1-u*u));
                        float weight=Math.Clamp((y-height+38)/7f,0,1);
                        top+=weight*(height-y-1+arc*Min(4,radius)-top);
                        rear+=weight*(height-y-1-arc*Min(4,radius)-rear);
                    }
                }
            }
            return (Max(0,top)+floatHeight,Math.Clamp(rear*relief,0,Max(0,top-.18f))+floatHeight);
        }
    }

    // Seat a shaped pickup without moving its painted projection.
    internal static void Seat(List<Facet> faces)
    {
        float bottom=faces.Min(f=>Min(f.A.Z,Min(f.B.Z,f.C.Z)));
        if(MathF.Abs(bottom)<.0001f)return;
        var shift=new Vector3(0,-bottom,-bottom);
        for(int i=0;i<faces.Count;i++)
        {
            var f=faces[i];
            faces[i]=f with {A=f.A+shift,B=f.B+shift,C=f.C+shift};
        }
    }

    internal static void Mirror(List<Facet> faces,float edgeSum)
    {
        Vector3 Flip(Vector3 p)=>p with {X=edgeSum-p.X};
        for(int i=0;i<faces.Count;i++)
        {
            var f=faces[i];
            faces[i]=new(Flip(f.A),Flip(f.C),Flip(f.B),f.Normal with {X=-f.Normal.X},f.CastsShadow);
        }
    }

    // A curved blade has a thin underside and a raised midrib. Its
    // width is perpendicular to growth in the ground plane.
    internal static void Blade(List<Facet> faces,Vector3 start,Vector3 end,float breadth,float arch)
    {
        var across=Vector3.Normalize(Vector3.Cross(end-start,Vector3.UnitZ));
        var middle=Vector3.Lerp(start,end,.52f)+Vector3.UnitZ*arch;
        var shoulder=Vector3.Lerp(start,end,.79f)+Vector3.UnitZ*(arch*.74f);
        var raised=Vector3.UnitZ*.3f;
        var thin=Vector3.UnitZ*.23f;
        Band(start,0,middle,breadth);
        Band(middle,breadth,shoulder,breadth*.58f);
        Band(shoulder,breadth*.58f,end,0);

        void Band(Vector3 a,float wa,Vector3 b,float wb)
        {
            var l=a+across*wa;var r=a-across*wa;
            var nextL=b+across*wb;var nextR=b-across*wb;
            SpriteProfiles.Quad(faces,l,nextL,b+raised,a+raised);
            SpriteProfiles.Quad(faces,a+raised,b+raised,nextR,r);
            SpriteProfiles.Quad(faces,a-thin,b-thin,nextL,l);
            SpriteProfiles.Quad(faces,r,nextR,b-thin,a-thin);
        }
    }

    internal static void Stem(List<Facet> faces,Vector3 start,Vector3 end,float baseRadius,float tipRadius)
    {
        const int sides=10;
        Vector3 Point(Vector3 center,float radius,int i)
        {
            float angle=i*Tau/sides;
            return center+new Vector3(Cos(angle)*radius,Sin(angle)*radius,0);
        }
        for(int i=0;i<sides;i++)
        {
            var a=Point(start,baseRadius,i);
            var b=Point(start,baseRadius,i+1);
            var c=Point(end,tipRadius,i+1);
            var d=Point(end,tipRadius,i);
            SpriteProfiles.Quad(faces,a,b,c,d);
            faces.Add(new(start,b,a,-Vector3.UnitZ));
            faces.Add(new(end,d,c,Vector3.UnitZ));
        }
    }

    internal static void Lobe(List<Facet> faces,Vector3 center,Vector3 radii)
    {
        const int rings=5,sides=10;
        Vector3 Point(int ring,int side)
        {
            float phi=ring*PI/rings,theta=side*Tau/sides;
            return center+radii*new Vector3(Sin(phi)*Cos(theta),Sin(phi)*Sin(theta),-Cos(phi));
        }
        for(int ring=0;ring<rings;ring++)
        for(int i=0;i<sides;i++)
            SpriteProfiles.Quad(faces,Point(ring,i),Point(ring,i+1),Point(ring+1,i+1),Point(ring+1,i));
    }
}
