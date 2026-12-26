using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Orthographic inspection camera. Keep a constant pixel scale while orbiting
// so edge-on sheets and the depth of the footprint can be compared directly.
internal readonly record struct Orbit(float Yaw,float Elevation)
{
    public bool Active=>Elevation!=0;
    public Orbit Rotate(float yaw,float pitch)=>new(((Yaw+yaw)%360+360)%360,
        Math.Clamp((Active?Elevation:35)+pitch,15,85));
}

// Measure from mouse-down, not from the most recently rendered frame.
// A slow render can skip intermediate poses without losing mouse travel.
internal readonly record struct OrbitDrag(Orbit Start,int X,int Y)
{
    public bool Moved(int x,int y)=>Abs(x-X)>=4 || Abs(y-Y)>=4;
    public Orbit At(int x,int y)=>Start.Rotate((X-x)*.32f,(y-Y)*.25f);
}

internal sealed class Survey
{
    readonly int w,h;
    readonly float[] depth;
    readonly uint[] pixels;
    readonly float sin,cos,up,forward,scale;
    readonly bool normals;

    public float Scale=>scale;
    public float[] Depth=>depth;

    public Survey(int w,int h,Orbit view,bool normals,uint[] pixels,float[]? reuse=null)
    {
        this.w=w;this.h=h;this.pixels=pixels;this.normals=normals;
        depth=reuse??new float[w*h];
        sin=Sin(view.Yaw*PI/180);cos=Cos(view.Yaw*PI/180);
        up=Sin(view.Elevation*PI/180);forward=Cos(view.Elevation*PI/180);
        scale=Min(w,h)/(Sqrt((float)w*w+(float)h*h)+32);
    }

    public Vector3 Project(Vector3 p)
    {
        float x=p.X-w*.5f,y=p.Y-h*.5f,d=x*sin+y*cos;
        return new(w*.5f+scale*(x*cos-y*sin),h*.5f+scale*(d*up-p.Z*forward),d*forward+p.Z*up);
    }

    // Invert the projection using the frontmost point in the *visible*
    // depth buffer. A new drag can pivot on a roof, a wall or a cutout.
    public Vector3? SurfaceAt(int x,int y)
    {
        if((uint)x>=w || (uint)y>=h)return null;
        float z=depth[y*w+x];
        if(!float.IsFinite(z))return null;
        float a=(x+.5f-w*.5f)/scale,b=(y+.5f-h*.5f)/scale;
        float d=b*up+z*forward;
        return new Vector3(a*cos+d*sin+w*.5f,d*cos-a*sin+h*.5f,z*up-b*forward);
    }

    static uint Pack(Vector3 c)=>0xff000000u|(uint)c.X|((uint)c.Y<<8)|((uint)c.Z<<16);
    uint Shade(Vector3 normal,float z)
    {
        if(normals)return Pack(Scene.EncodeNormal(normal));
        float v=112+Vector3.Dot(normal,new Vector3(-47,33,71))+Min(34,z*.48f);
        return Pack(new(v*.91f,v*.98f,v*1.06f));
    }

    public void Draw(Scene scene)
    {
        // Invert the camera once per ground pixel. The grid is in farm
        // coordinates, and is deliberately absent from the normal pass.
        uint floor=normals?Pack(Scene.EncodeNormal(Vector3.UnitZ)):0xff342f2b;
        void Ground(int start,int end)
        {
            float inv=1/scale;
            for(int y=start;y<end;y++)
            {
                float b=(y+.5f-h*.5f)/(scale*up);
                float u0=b*sin+w*.5f,v0=b*cos+h*.5f;
                for(int x=0;x<w;x++)
                {
                    int i=y*w+x;
                    float a=(x+.5f-w*.5f)*inv;
                    float u=a*cos+u0,v=v0-a*sin;
                    if(u<0||v<0||u>=w||v>=h || scene.Shore.Basin[(int)v*w+(int)u])
                    {
                        depth[i]=float.NegativeInfinity;pixels[i]=0xff20140f;
                        continue;
                    }
                    depth[i]=b*forward;
                    pixels[i]=!normals && (u-16*Floor(u/16)<1.25f||v-16*Floor(v/16)<1.25f)?0xff493f38:floor;
                }
            }
        }
        // Ground rows do not share any pixels. Finish the disjoint bands
        // before drawing the depth-tested solids and cutouts.
        int bands=Math.Min(4,Environment.ProcessorCount/2);
        if(scene.Terrain is Terrain land)
        {
            Array.Fill(depth,float.NegativeInfinity);
            Array.Fill(pixels,0xff20140fu);
            // Only the diagonal and its two touching ground strips need
            // fractional edges. Flat runs remain batched across the map.
            bool Diagonal(int i)=>land.Slope(i)!=0 ||
                i>=w && land.Slope(i-w)!=0 || i+w<w*h && land.Slope(i+w)!=0;
            (float left,float right) Edge(int i)
            {
                float center=i/w+.5f+land.Height(i),half=land.Slope(i)*.5f;
                return (center-half,center+half);
            }
            for(int y=0;y<h;y++)
            for(int x=0;x<w;)
            {
                int first=x,i=y*w+x;
                // The full inclined surface is drawn once below.
                if(land.IsRamp(i)){x++;continue;}
                float z=land.Height(i);
                bool face=land.IsFace(i);
                if(land.Traced(i))
                {
                    var (a,b)=land.Edges(i);
                    x++;
                    Quad(new(first,y+a,a),new(x,y+a,a),new(x,y+1+b,b),new(first,y+1+b,b),land.FaceNormal(i));
                    continue;
                }
                if(Diagonal(i))
                {
                    x++;
                    if(face)
                    {
                        var (a,b)=Edge(i);
                        float low=land.Level(first,y);
                        Quad(new(first,a,low),new(x,b,low),new(x,b,low+1),new(first,a,low+1),land.FaceNormal(i));
                    }
                    else
                    {
                        var (a,b)=y>0 && land.Slope(i-w)!=0?Edge(i-w):(y+z,y+z);
                        var (c,d)=y+1<h && land.Slope(i+w)!=0?Edge(i+w):(y+z+1,y+z+1);
                        Quad(new(first,a,z),new(x,b,z),new(x,d,z),new(first,c,z),Vector3.UnitZ);
                    }
                    continue;
                }
                bool IsWater(int j)=>land.Visible(j) && scene.Frame.Sprites[scene.Frame.Owner[j]].Kind==Kind.Water;
                bool water=IsWater(i);
                while(++x<w && land.Height(y*w+x)==z && land.IsFace(y*w+x)==face && !Diagonal(y*w+x) && !land.Traced(y*w+x)
                    && !land.IsRamp(y*w+x) && IsWater(y*w+x)==water){}
                float row=y+z;
                if(face)
                    Quad(new(first,row+.5f,z-.5f),new(x,row+.5f,z-.5f),
                        new(x,row+.5f,z+.5f),new(first,row+.5f,z+.5f),Vector3.UnitY);
                else
                    Quad(new(first,row,z),new(x,row,z),new(x,row+1,z),new(first,row+1,z),Vector3.UnitZ,
                        water && !normals?Pack(Shoreline.WaterColor):null);
            }
            foreach(var ramp in land.Ramps)DrawRamp(ramp);
            // A deck is a second surface. Continue the water beneath its
            // footprint, even when the planks hide it in the game projection.
            for(int y=0;y<h;y+=16)
            for(int x=0;x<w;x+=16)
            {
                var tile=land.Tile(x,y);
                if(!tile.Deck || !tile.Water)continue;
                float z=tile.WaterZ??Terrain.DefaultWater;
                if(z>=(tile.SurfaceZ??0))continue;
                int end=Math.Min(w,x+16),bottom=Math.Min(h,y+16);
                Quad(new(x,y+z,z),new(end,y+z,z),new(end,bottom+z,z),new(x,bottom+z,z),
                    Vector3.UnitZ,normals?null:Pack(Shoreline.WaterColor));
            }
            JoinGround(land);
        }
        else if(bands<2 || w*h<250000)Ground(0,h);
        else Parallel.For(0,bands,i=>Ground(i*h/bands,(i+1)*h/bands));
        foreach(var (x,y,end) in scene.Shore.Spans)
        {
            const float z=-Shoreline.Drop;
            Quad(new(x,y,z),new(end,y,z),new(end,y+1,z),new(x,y+1,z),Vector3.UnitZ,
                normals?null:Pack(Shoreline.WaterColor));
        }
        foreach(var (x,y,dx,dy) in scene.Shore.Walls)
            Quad(new(x,y,0),new(x+dx,y+dy,0),new(x+dx,y+dy,-Shoreline.Drop),
                new(x,y,-Shoreline.Drop),new(-dy,dx,0));
        foreach(var p in scene.Proxies)
            if(p.Solid && p.Width>0 && p.Art.Height>0 && (scene.Terrain==null || scene.Frame.FarmCliffs || p.Art.Kind!=Kind.Ridge))
                Solid(p,scene.Terrain?.Support(p.Art.X+p.Art.Width/2,(int)p.Front)??0);
        foreach(var sheet in scene.Sheets)
        {
            float elevation=sheet.Lift+(scene.Terrain?.Support(sheet.X,sheet.Y)??0);
            float y=sheet.Y+elevation;
            bool tree=normals && scene.Frame.Trees!=null && Array.IndexOf(scene.Frame.Trees,sheet)>=0;
            var normal=cos<0?-Vector3.UnitY:Vector3.UnitY;
            foreach(var (l,r,row) in sheet.Rows())
            {
                float z=row+elevation;
                if(tree)
                {
                    int sy=sheet.Y-row-1;
                    for(int x=l;x<r;x++)
                    {
                        var n=normal;
                        if((uint)x<w && (uint)sy<h && TreeRelief.IsTree(scene.Frame.Sprites[scene.Frame.Owner[sy*w+x]].Kind))
                        {
                            n=scene.Normal[sy*w+x];
                            if(cos<0)n.Y=-n.Y;
                        }
                        Quad(new(x,y,z),new(x+1,y,z),new(x+1,y,z+1),new(x,y,z+1),n);
                    }
                    continue;
                }
                Quad(new(l,y,z),new(r,y,z),new(r,y,z+1),new(l,y,z+1),normal);
            }
        }
    }

    // Side walls are edge-on in gameplay. Join the surface boundaries
    // that separate when the inspector camera turns. A ramp has its own
    // exact side triangles, so it needs no extra connecting geometry.
    void JoinGround(Terrain land)
    {
        // Use the same fractional rim as the diagonal strips above.
        (Vector3 top,Vector3 bottom) Edge(int i,int x,int y,float side)
        {
            float Y(int j)=>j/w+.5f+land.Height(j)+side*land.Slope(j);
            if(land.Traced(i))
            {
                var pair=land.Edges(i);
                return (new(x,y+pair.Top,pair.Top),new(x,y+1+pair.Bottom,pair.Bottom));
            }
            if(land.IsFace(i))
            {
                float low=land.Level(i%w,y),row=Y(i);
                return (new(x,row,low+1),new(x,row,low));
            }
            float z=land.Height(i);
            float a=y>0 && land.Slope(i-w)!=0?Y(i-w):y+z;
            float b=y+1<h && land.Slope(i+w)!=0?Y(i+w):y+z+1;
            return (new(x,a,z),new(x,b,z));
        }
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(land.IsRamp(i))continue;
            float z=land.Height(i);
            bool wall=land.IsFace(i);
            if(x>0 && !land.IsRamp(i-1))
            {
                float other=land.Height(i-1);
                if(other!=z || land.Traced(i) || land.Traced(i-1))
                {
                    var (a,b)=Edge(i-1,x,y,.5f);
                    var (c,d)=Edge(i,x,y,-.5f);
                    if(a!=c || b!=d)Quad(a,c,d,b,other>z?Vector3.UnitX:-Vector3.UnitX);
                }
            }
            // A rear edge (for example at the far side of water) has
            // no projected area. Link the two elevations on that ray.
            if(y==0 || land.IsRamp(i-w) || land.Slope(i)!=0 || land.Slope(i-w)!=0)continue;
            float low=land.Traced(i-w)?land.Edges(i-w).Bottom:land.Height(i-w)-(land.IsFace(i-w)?.5f:0);
            float high=land.Traced(i)?land.Edges(i).Top:z+(wall?.5f:0);
            if(low==high)continue;
            Quad(new(x,y+low,low),new(x+1,y+low,low),new(x+1,y+high,high),new(x,y+high,high),
                new(0,-.7071068f,.7071068f));
        }
    }

    void DrawRamp(GroundRamp ramp)
    {
        int a=ramp.Top+ramp.High,b=ramp.Bottom+ramp.Low;
        int l=ramp.Left,r=ramp.Right,hi=ramp.High,lo=ramp.Low;
        Quad(new(l,a,hi),new(r,a,hi),new(r,b,lo),new(l,b,lo),GroundRamp.Normal);
        // Side walls close the triangular gap under the upper plateau.
        // A staggered cliff end leaves an additional rectangular section.
        void Side(int x,int foot,Vector3 n)
        {
            int end=foot+lo;
            Quad(new(x,a,hi),new(x,end,hi),new(x,end,lo),new(x,b,lo),n);
        }
        Side(l,ramp.LeftFoot,Vector3.UnitX);
        Side(r,ramp.RightFoot,-Vector3.UnitX);
    }

    // Tessellate the same footprint and height functions used for shadows.
    // Include side and rear walls hidden from the game view.
    void Solid(Proxy p,float baseZ)
    {
        if(p.Mesh!=null)
        {
            float level=p.Lift+baseZ;
            var offset=new Vector3(p.Art.X,p.Front+level,level);
            foreach(var f in p.Mesh.Faces)
                Triangle(Project(f.A+offset),Project(f.B+offset),Project(f.C+offset),
                    Shade(f.Normal,(f.A.Z+f.B.Z+f.C.Z)/3+level));
            return;
        }
        bool round=p.Form is Form.Cylinder or Form.Stone;
        int nx=p.Form==Form.Cliff?Math.Max(1,p.Art.Width/4):round?20:1;
        int ny=p.Form switch {Form.Cliff=>10,Form.Gable=>2,Form.Arch=>8,_=>round?12:1};
        // Split exactly at the diagonal's end and at the crest. No facets
        // should straddle a change of slope, even in a grazing side view.
        if(p.Diagonal){nx=p.Art.Depth<p.Width?2:1;ny=2;}
        Vector3 At(int i,int j)
        {
            float x=p.Art.X+p.Width*i/nx;
            if(p.Diagonal && i==1)x=p.Art.X+p.Art.Depth;
            var (a,b)=p.Limits(x);
            float d=p.Diagonal && j==1?a+Proxy.FaceRun:a+(b-a)*j/ny;
            return new(x,p.Front-d+baseZ,p.Roof(x,d)+baseZ);
        }
        void Wall(Vector3 a,Vector3 b,Vector3 normal)=>
            Quad(new(a.X,a.Y,baseZ),new(b.X,b.Y,baseZ),b,a,normal);
        for(int i=0;i<nx;i++)
        for(int j=0;j<ny;j++)
        {
            var a=At(i,j);var b=At(i+1,j);var c=At(i+1,j+1);var d=At(i,j+1);
            var mid=(a+b+c+d)*.25f;
            Quad(a,b,c,d,p.RoofNormal(mid.X,p.Front+baseZ-mid.Y));
            if(j==0)Wall(a,b,Vector3.Normalize(new Vector3(a.Y-b.Y,b.X-a.X,0)));
            if(j==ny-1)Wall(d,c,Vector3.Normalize(new Vector3(c.Y-d.Y,d.X-c.X,0)));
            if(!round && i==0)Wall(a,d,-Vector3.UnitX);
            if(!round && i==nx-1)Wall(b,c,Vector3.UnitX);
        }
    }

    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,uint? tint=null)
    {
        uint color=tint??Shade(normal,(a.Z+b.Z+c.Z+d.Z)*.25f);
        a=Project(a);b=Project(b);c=Project(c);d=Project(d);
        Triangle(a,b,c,color);Triangle(a,c,d,color);
    }

    void Triangle(Vector3 a,Vector3 b,Vector3 c,uint color)
    {
        var min=Vector3.Min(a,Vector3.Min(b,c));
        var max=Vector3.Max(a,Vector3.Max(b,c));
        b-=a;c-=a;
        float det=b.X*c.Y-c.X*b.Y;
        if(Abs(det)<.0001f)return;
        float inv=1/det;
        // Neighboring strips may be hundreds of pixels long but less
        // than a pixel deep. Use a screen-space edge tolerance so a
        // shared edge cannot drop a sample through float roundoff.
        float pad=.00025f*Abs(inv);
        float uPad=pad*(Abs(c.X)+Abs(c.Y)),vPad=pad*(Abs(b.X)+Abs(b.Y));
        float sumPad=pad*(Abs(b.X-c.X)+Abs(b.Y-c.Y));
        for(int y=Math.Max(0,(int)min.Y);y<=Math.Min(h-1,(int)max.Y);y++)
        for(int x=Math.Max(0,(int)min.X);x<=Math.Min(w-1,(int)max.X);x++)
        {
            float dx=x+.5f-a.X,dy=y+.5f-a.Y;
            float u=(dx*c.Y-dy*c.X)*inv,v=(dy*b.X-dx*b.Y)*inv;
            if(u < -uPad || v < -vPad || u+v>1+sumPad)continue;
            float z=a.Z+u*b.Z+v*c.Z;
            int i=y*w+x;
            if(z<=depth[i])continue;
            depth[i]=z;pixels[i]=color;
        }
    }
}
