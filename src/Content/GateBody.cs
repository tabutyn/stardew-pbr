using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// A gate is a suspended arm and a narrow latch. Store the solid once in
// map coordinates, independent of the ground elevation and of how much of
// the native art is hidden behind a post. Snap exactly as Fence.draw does.
internal sealed class GateBody
{
    internal readonly Timber[] Parts;
    internal readonly Vector3 MinPoint,MaxPoint;
    internal readonly bool NativeWood,ShortCap;

    internal GateBody(FenceCell cell,bool pairedStart,bool pairedEnd,FenceGrade grade=default)
    {
        NativeWood=cell.NativeWood && !cell.Gate;
        ShortCap=NativeWood && cell.MapFrame is >=358 and <=360;
        Parts=cell.Gate && cell.Links!=Links.None?Leaves(cell,pairedStart,pairedEnd):Post(cell,grade);
        MinPoint=new(float.PositiveInfinity);
        MaxPoint=new(float.NegativeInfinity);
        foreach(var part in Parts)
        {
            MinPoint=Vector3.Min(MinPoint,part.Lo with {Z=part.Lo.Z+Min(0,part.Grade)});
            MaxPoint=Vector3.Max(MaxPoint,part.Hi with {Z=part.Hi.Z+Max(0,part.Grade)});
        }
    }

    // Each post owns its half of both rails. A neighbouring gate owns
    // the whole hinge span. Use the same timbers for captured and live art.
    internal static Timber[] Post(FenceCell cell,FenceGrade grade=default)
    {
        if(cell.Material is "323" or "324" or "298")return MaterialPost(cell);
        int x=cell.PostX,y=cell.PostY;
        // Native posts are one log. The dark grain around the end
        // is paint on the level cut, not a smaller piece on top.
        bool wood=cell.NativeWood && !cell.Gate;
        var parts=new Timber[(wood?1:2)+2*BitOperations.PopCount((uint)cell.Links)];
        int i=0;
        if(wood)
        {
            int height=cell.MapFrame switch {409=>14,>0=>18,_=>cell.MapWood?24:22};
            parts[i++]=new(cell.Owner,new(x-4,y-3,-grade.Extension),new(x+4,y+5,height),cell.Ink,Oval:true);
        }
        else
        {
            parts[i++]=new(cell.Owner,new(x-2,y-2,0),new(x+2,y+2,14),cell.Ink);
            parts[i++]=new(cell.Owner,new(x-2,y-2,14),new(x+2,y+2,15),cell.Ink);
        }
        void Rail(Links dir,int dx,int dy)
        {
            if((cell.Links&dir)==0)return;
            int start=wood?3:2,along=wood?1:0;
            int ax=x+dx*start,ay=y+dy*start,bx=cell.X+dx*8,by=cell.Y+dy*8;
            if(cell.MapFrame!=0)
            {
                if(dy!=0)ax=bx=cell.X;
                if(dx!=0)ay=by=cell.Y;
                // Bring a perpendicular rail into an offset end post,
                // even when the projected joint is near its outer rim.
                if(ax!=x && dx==0)ay=y;
                if(ay!=y && dy==0)ax=x;
            }
            int rx=dx==0?1:0,ry=dy==0?1:0;
            float x0=Min(ax,bx)-rx,y0=Min(ay,by)-ry+along,x1=Max(ax,bx)+rx,y1=Max(ay,by)+ry+along;
            // The horizontal timbers occupy native rows 15–20 and 23–28
            // of the captured 40-row crop, with a two-row open gap.
            if(wood && dx!=0)y1++;
            bool legacy=cell.MapWood && cell.MapFrame==0;
            float upper=legacy?15:wood?11:8,lower=legacy?7:3;
            float north=dy<0?grade.North:0,south=dy>0?grade.South:0;
            if(north!=south)
            {
                // Span the actual post center to the shared seam. Raise
                // both Y and Z at each end to retain the same paint.
                y0=(dy<0?by:y)+along+north;
                y1=(dy>0?by:y)+along+south;
            }
            Timber Beam(float bottom,float thickness)=>new(cell.Owner,new(x0,y0,bottom+north),
                new(x1,y1,bottom+north+thickness),cell.Ink,Grade:south-north);
            parts[i++]=Beam(upper,3);
            parts[i++]=Beam(lower,wood?3:2);
        }
        Rail(Links.West,-1,0);Rail(Links.East,1,0);
        Rail(Links.North,0,-1);Rail(Links.South,0,1);
        return parts;
    }

    // The game draws a gate on the span between two normal fence tiles.
    // Those neighbours own the masonry piers, finials and hinge posts.
    static Timber[] MaterialPost(FenceCell cell)
    {
        var parts=new List<Timber>();
        int x=cell.PostX,y=cell.PostY;
        void Piece(float left,float back,float right,float front,float low,float high,bool round=false,float taper=0)=>
            parts.Add(new(cell.Owner,new(x+left,y+back,low),new(x+right,y+front,high),cell.Ink,Oval:round,Taper:taper));
        void Ring(float r,float low,float high)=>Piece(-r,-r,r,r,low,high,true);
        bool stone=cell.Material=="323",iron=cell.Material=="324";
        if(stone)
        {
            Piece(-3,-3,3,3,0,12);
            Piece(-3,-3,3,3,12,15,taper:1);
        }
        else if(iron)
        {
            Ring(1.5f,0,12);
            Ring(1.25f,12,12.6f);
            Ring(1.92f,12.6f,13.5f);
            Ring(2,13.5f,14.5f);
            Ring(1.92f,14.5f,15.4f);
            Ring(1.25f,15.4f,16);
        }
        else Ring(3,0,15);

        void Span(Links link,int dx,int dy)
        {
            if((cell.Links&link)==0)return;
            void Rail(float a,float b,float wide,float low,float high,float taper=0)
            {
                float rx=dy==0?0:wide,ry=dx==0?0:wide;
                Piece(Min(a*dx,b*dx)-rx,Min(a*dy,b*dy)-ry,
                    Max(a*dx,b*dx)+rx,Max(a*dy,b*dy)+ry,low,high,taper:taper);
            }
            if(stone)
            {
                Rail(2,8,2,0,9);
                Rail(2,8,2,9,12,1);
            }
            else if(iron)
            {
                Rail(1,8,1,2,3.5f);
                Rail(1,8,1,10.5f,12);
                Rail(3.5f,4.5f,.65f,3,11);
                // Each half-diamond meets its neighbour on the tile seam.
                for(int k=0;k<3;k++)
                {
                    Rail(5+k,6+k,.65f,6.5f-k,8-k);
                    Rail(5+k,6+k,.65f,6+k,7.5f+k);
                }
            }
            else
            {
                Rail(2,8,1,3,5);
                Rail(2,8,1,8,11);
            }
        }
        Span(Links.West,-1,0);Span(Links.East,1,0);
        Span(Links.North,0,-1);Span(Links.South,0,1);
        return parts.ToArray();
    }

    static Timber[] Leaves(FenceCell cell,bool pairedStart,bool pairedEnd)
    {
        int x=cell.X,y=cell.Y;
        // The end posts belong to the adjoining fence tiles.
        bool alongX=(cell.Links&(Links.West|Links.East))!=0;
        int dx=alongX?1:0,dy=1-dx;
        bool first=(cell.Links&(alongX?Links.West:Links.North))!=0;
        bool last=(cell.Links&(alongX?Links.East:Links.South))!=0;
        // A single tile between posts draws two leaves, not one long
        // arm. Paired gates own one full leaf apiece. East-west runs
        // open toward the north, north-south runs toward the east.
        bool paired=pairedStart || pairedEnd;
        bool split=first && last && !paired;
        int count=split?2:1;
        int span=paired?22:split?14:16;
        var parts=new Timber[count*2];
        for(int leaf=0;leaf<count;leaf++)
        {
            int side=leaf==0 && first && !pairedStart?-1:1;
            int ax=x+side*14*dx,ay=y+side*14*dy;
            int bx=ax+(cell.Open?dy:-side*dx)*span,by=ay+(cell.Open?-dx:-side*dy)*span;
            int width=cell.Material=="323"?2:1;
            int rx=ax==bx?width:0,ry=ay==by?width:0;
            parts[leaf*2]=new(cell.Owner,new(Min(ax,bx)-rx,Min(ay,by)-ry,8),
                new(Max(ax,bx)+rx,Max(ay,by)+ry,11),cell.Ink);
            parts[leaf*2+1]=new(cell.Owner,new(bx-1,by-1,7),new(bx+1,by+1,12),0xffaeada7u);
        }
        return parts;
    }

    internal Cutout Silhouette(FenceCell cell)
    {
        int left=(int)MinPoint.X,right=(int)MaxPoint.X;
        int top=(int)(MinPoint.Y-MaxPoint.Z),bottom=(int)(MaxPoint.Y-MinPoint.Z);
        var art=new Cutout(left+(right-left)/2,bottom,right-left,bottom-top)
            {AnchorX=cell.X,AnchorY=cell.SupportY,Gate=this};
        void Fill(in Timber p)
        {
            for(int x=(int)Floor(p.Lo.X);x<p.Hi.X;x++)
            {
                var (back,front)=p.DepthAt(x+.5f);
                if(front<=back)continue;
                for(int y=(int)Ceiling(back-p.Hi.Z-.5f);y+.5f<front-p.Lo.Z;y++)
                    art.Paint(x,y,p.Ink);
            }
        }
        foreach(var part in Parts)Fill(part);
        return art;
    }

    // Native sprites can extend a few pixels past the physical arm.
    // Clamp those pixels to the nearest edge instead of projecting the
    // entire gate onto a plane through the centre of its tile.
    internal float Height(int x,int y,out Vector3 normal)
    {
        float best=float.PositiveInfinity,height=0;
        normal=Vector3.UnitZ;
        foreach(var part in Parts)
        {
            float dx=Max(0,Max(part.Lo.X-x-.5f,x+.5f-part.Hi.X));
            var (back,edge)=part.DepthAt(Math.Clamp(x+.5f,part.Lo.X+.001f,part.Hi.X-.001f));
            float dy=Max(0,Max(back-part.Hi.Z-y-.5f,y+.5f-edge+part.Lo.Z+part.Grade));
            float distance=dx*dx+dy*dy;
            float front=edge-y-.5f;
            // A five-row painted cap wraps an eight-unit cylinder. Only
            // compress its texture in Orbit. Lowering the receiver here
            // embeds the first ring of bark inside its own shadow caster.
            float top=part.Hi.Z;
            if(part.Grade!=0)
            {
                float across=(y+.5f-back+top)/(edge-back-part.Grade);
                top+=part.Grade*Math.Clamp(across,0,1);
            }
            float z=front>=top?top:Max(front,part.Lo.Z+part.Grade);
            if(distance>best || distance==best && z<=height)continue;
            best=distance;
            height=z;
            normal=front>=top?part.TopNormal:Vector3.UnitY;
            if(part.Taper>0)
            {
                float dz=part.Hi.Z-part.Lo.Z;
                float t=(front-part.Lo.Z)/(dz+part.CutY);
                float side=Math.Min(x+.5f-part.Lo.X,part.Hi.X-x-.5f);
                float tx=part.CutX>0?side/part.CutX:1;
                if(Math.Min(t,tx)<1)
                {
                    height=part.Lo.Z+Math.Clamp(Math.Min(t,tx),0,1)*dz;
                    normal=Vector3.Normalize(tx<t?new Vector3(x+.5f<part.Lo.X+part.CutX?-dz:dz,0,part.CutX)
                        :new Vector3(0,dz,part.CutY));
                }
            }
            if(part.Oval && front<part.Hi.Z)
            {
                var middle=(part.Lo+part.Hi)*.5f;
                normal=Vector3.Normalize(new Vector3(x+.5f-middle.X,edge-middle.Y,0));
            }
        }
        return height;
    }

    internal bool Blocks(Vector3 p,Vector3 ray)
    {
        static bool Slab(float a,float b,float low,float high,ref float from,ref float to)
        {
            if(Abs(b)<1e-6f)return a>=low && a<high;
            float t0=(low-a)/b,t1=(high-a)/b;
            from=Max(from,Min(t0,t1));to=Min(to,Max(t0,t1));
            return from<to;
        }
        bool Cross(in Timber bar)
        {
            float from=.00001f,to=.99999f;
            if(!Slab(p.X,ray.X,bar.Lo.X,bar.Hi.X,ref from,ref to) ||
               !Slab(p.Y,ray.Y,bar.Lo.Y,bar.Hi.Y,ref from,ref to) ||
               !Slab(p.Z-bar.OffsetAt(p.Y),ray.Z-bar.Slope*ray.Y,bar.Lo.Z,bar.Hi.Z,ref from,ref to))return false;
            if(bar.Oval)
            {
                for(int i=0;i<Timber.OvalSides;i++)
                {
                    var a=bar.OvalPoint(i);var edge=bar.OvalPoint(i+1)-a;
                    float side=edge.X*(p.Y-a.Y)-edge.Y*(p.X-a.X);
                    float advance=edge.X*ray.Y-edge.Y*ray.X;
                    if(!Slab(side,advance,0,float.PositiveInfinity,ref from,ref to))return false;
                }
                return true;
            }
            if(bar.Taper>0)
            {
                float dz=bar.Hi.Z-bar.Lo.Z;
                var k=new Vector2(bar.CutX,bar.CutY)/dz;
                float z=p.Z-bar.Lo.Z;
                return Slab(p.X-k.X*z,ray.X-k.X*ray.Z,bar.Lo.X,float.PositiveInfinity,ref from,ref to) &&
                    Slab(p.X+k.X*z,ray.X+k.X*ray.Z,float.NegativeInfinity,bar.Hi.X,ref from,ref to) &&
                    Slab(p.Y-k.Y*z,ray.Y-k.Y*ray.Z,bar.Lo.Y,float.PositiveInfinity,ref from,ref to) &&
                    Slab(p.Y+k.Y*z,ray.Y+k.Y*ray.Z,float.NegativeInfinity,bar.Hi.Y,ref from,ref to);
            }
            return bar.Bevel==0 ||
                Slab(p.X+p.Y,ray.X+ray.Y,bar.Lo.X+bar.Lo.Y+bar.Bevel,bar.Hi.X+bar.Hi.Y-bar.Bevel,ref from,ref to) &&
                Slab(p.X-p.Y,ray.X-ray.Y,bar.Lo.X-bar.Hi.Y+bar.Bevel,bar.Hi.X-bar.Lo.Y-bar.Bevel,ref from,ref to);
        }
        foreach(var part in Parts)if(Cross(part))return true;
        return false;
    }

    public void Project(float[] mask,int width,int height,float sx,float sy,float softness,Vector3? source=null)
    {
        // At a point light the two halves of a horizontal rail used
        // to shear away from one another at the join. Both halves now
        // project each shared edge from the same world coordinate.
        static float Shift(float edge,float lamp,float z,float altitude)
        {
            float delta=edge-lamp;
            return z*delta/Max(1,Max(altitude,.65f*Abs(delta)));
        }
        void Cast(in Timber p)
        {
            bool beam=NativeWood && source.HasValue && !p.Oval;
            int steps=(int)Ceiling((p.Hi.Z-p.Lo.Z)*(beam?1.55f:Max(Abs(sx),Abs(sy))));
            for(int j=0;j<=steps;j++)
            {
                float z=steps==0?p.Lo.Z:p.Lo.Z+(p.Hi.Z-p.Lo.Z)*j/steps;
                int dx=(int)Round(z*sx),dy=(int)Round(z*sy);
                int left=Math.Max(0,(int)Floor(p.Lo.X)+dx),right=Math.Min(width,(int)Ceiling(p.Hi.X)+dx);
                int top=Math.Max(0,(int)Floor(p.Lo.Y)+dy),bottom=Math.Min(height,(int)Ceiling(p.Hi.Y)+dy);
                if(beam && source is { } lamp)
                {
                    int X(float u)=>(int)Round(u+Shift(u,lamp.X,z,lamp.Z));
                    int Y(float v)=>(int)Round(v+Shift(v,lamp.Y,z,lamp.Z));
                    left=Math.Max(0,X(p.Lo.X));right=Math.Min(width,X(p.Hi.X));
                    top=Math.Max(0,Y(p.Lo.Y));bottom=Math.Min(height,Y(p.Hi.Y));
                }
                float edge=Min(.52f,softness*z);
                for(int y=top;y<bottom;y++)
                for(int x=left;x<right;x++)
                {
                    if(p.Taper>0 && !p.ContainsAt(x-dx+.5f,y-dy+.5f,z))continue;
                    if((p.Bevel!=0 || p.Oval) && !p.Contains(x-dx+.5f,y-dy+.5f))continue;
                    int k=y*width+x;
                    mask[k]=Max(mask[k],.86f);
                    if(x==left && x>0)mask[k-1]=Max(mask[k-1],edge);
                    if(x==right-1 && x+1<width)mask[k+1]=Max(mask[k+1],edge);
                    if(y==top && y>0)mask[k-width]=Max(mask[k-width],edge);
                    if(y==bottom-1 && y+1<height)mask[k+width]=Max(mask[k+width],edge);
                }
            }
        }
        foreach(var part in Parts)Cast(part);
    }
}

// Native post art and its front hits repeat across the entire run. The
// placement and ray geometry stay local to each specific post.
internal sealed class FenceStamp
{
    readonly Cutout source;
    internal readonly float[] Depth;
    readonly Vector3[] normals;

    internal FenceStamp(Cutout art)
    {
        source=art;
        Depth=new float[art.Width*art.Height];
        normals=new Vector3[Depth.Length];
        for(int v=0;v<art.Height;v++)
        for(int u=0;u<art.Width;u++)
        {
            int x=art.Left+u,y=art.Y-art.Height+v,i=v*art.Width+u;
            if(!art.Covers(x,y)){Depth[i]=float.NegativeInfinity;continue;}
            Depth[i]=art.Gate!.Height(x,y,out var n);
            normals[i]=n;
        }
    }

    internal Vector3 Normal(int i)=>normals[i];
    internal Cutout Place(FenceCell cell,GateBody body)=>
        new(source,cell.X-source.AnchorX,cell.SupportY-source.AnchorY,null)
            {AnchorX=cell.X,AnchorY=cell.SupportY,Gate=body,RailArt=this};
}
