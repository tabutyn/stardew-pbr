using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Each cascade paints its animated layers over a continuous rock course.
// Keep those texels on a separate folded surface. Y-Z stays equal to the
// native sprite row along the feeder, over the lip and into the spray.
internal sealed class RiverFall
{
    internal const int FrameCount=17,Interval=100;
    int Upper=SpriteTile.Rise+Terrain.DefaultWater,Lower=Terrain.DefaultWater;
    internal RiverFall? Next {get;init;}
    internal bool Wide=>Rows==112;
    // Two native waterfall strips have interchangeable centres. Walk
    // to the terminal column and check the impact row below it. The
    // caller verifies the duration and every animation before taking ink.
    internal static int WidthAt(Func<int,int,int> frame,int x,int y)
    {
        int start=frame(x,y);
        if(start is not (145 or 409))return 0;
        int right=x+1;
        while(frame(right,y)-start is 1 or 2)right++;
        if(frame(right,y)!=start+3)return 0;
        for(int row=1;row<=6;row++)
            if(frame(x,y+row)!=start+36*row || frame(right,y+row)!=start+3+36*row)return 0;
        return right-x+3;
    }

    // These wet-backed rock stacks frame a wide curtain. The
    // waterfall sheet uses a stride of 36 between successive courses.
    internal static bool RockStack(int crest,int middle,int low,int firstFlow)=>
        (crest,middle,low,firstFlow) is (446 or 468,492,517,180 or 185) or
            (446 or 468,493,518,180 or 185) or (468,393,418,185) or
            (295,493,518,180) or (295,320,481,180);

    internal static Course Cascade(int columns)=>new(columns*16,112,22,26,80,FrameCount,Interval);

    // The two pool surfaces are one course apart. Seat the whole group
    // on map datums on the worker before the first scene is published.
    internal void Seat(MapWindow area,SpriteLandscape? land,int water)
    {
        for(var f=this;f!=null;f=f.Next)
        {
            if(!f.Wide)continue;
            int tx=(area.X+f.X+f.Span/2)/16,ty=(area.Y+f.Y)/16;
            int upper=land?.At(tx,ty).Z??0;
            int lower=land?.At(tx,ty+5).Z??0;
            if(upper-lower!=SpriteTile.Rise)upper=lower+SpriteTile.Rise;
            var delta=new Vector3(0,upper+water-f.Upper,upper+water-f.Upper);
            for(int k=0;k<f.Panels.Length;k++)
            {
                var panel=f.Panels[k];
                f.Panels[k]=panel with {A=panel.A+delta,B=panel.B+delta,C=panel.C+delta};
            }
            f.Upper=upper+water;
            f.Lower=lower+water;
        }
    }

    // The animated strip cuts through the upper cap. Its two jambs
    // use the same indexed sides as a dry course, at the painted edges.
    internal IEnumerable<CliffBlock> InletSides(int water)
    {
        if(!Wide || water>=0)yield break;
        var (left,right)=edges[16];
        if(left>right)yield break;
        int z=Upper-water;
        if(left>16 && left<32)
            foreach(var stone in SpriteLandscape.Course(X+left,Y+16+z,z,1,16,-water))yield return stone;
        if(right<Span-17 && right>=Span-32)
            foreach(var stone in SpriteLandscape.Course(X+right+1,Y+16+z,z,-1,16,-water))yield return stone;
    }

    internal RiverFall? Curtain(int x,int y)
    {
        for(var f=this;f!=null;f=f.Next)
            if(f.Wide && x>=f.X+16 && x<f.X+f.Span-16 && y>=f.Y+16 && y<f.Y+f.Contact)return f;
        return null;
    }
    // All animation frames share a stone throat at the first full
    // curtain row. The feeder and that row must share the same cutout.
    internal ushort? Inlet(int x,int y)
    {
        if(Curtain(x,y+16) is not { } fall || y!=fall.Y)return null;
        ushort mask=0;
        for(int u=0;u<16;u++)
            if(fall.ExposedBank(x+u,y+16))mask|=(ushort)(1<<u);
        return mask;
    }

    // The shaded pool surface is transparent water, even when a
    // shadow or static mist layer covers the entire source tile.
    internal bool PoolTile(int x,int y)
    {
        for(var f=this;f!=null;f=f.Next)
            if(f.Wide && x>=f.X+16 && x<f.X+f.Span-16 && y==f.Y+f.Contact)return true;
        return false;
    }
    internal readonly int X,Y,Span,Rows,Lip,Contact;
    readonly int bend,interval;
    int DropY=>Contact+Lower;
    internal readonly record struct Course(int Width,int Height,int Lip,int Bend,int Contact,int Frames,int Interval);
    internal static readonly Course Stream=new(64,80,12,20,70,8,100);
    internal bool Compact=>Span==Stream.Width && Rows==Stream.Height;
    readonly uint[][] frames;
    readonly bool[] covered;
    readonly (int Left,int Right)[] edges;
    // Dim mist contributes premultiplied colour. It should never take
    // the depth, light or normals of the rock or pool behind it.
    internal static bool SurfaceInk(uint pixel)=>pixel>>24>=128;
    internal readonly record struct Panel(Vector3 A,Vector3 B,Vector3 C,Vector3 Normal,int Start,int End);
    internal readonly Panel[] Panels;

    internal RiverFall(MapWindow area,uint[][] frames,int left,int top,Course course)
    {
        X=left-area.X;Y=top-area.Y;
        Span=course.Width;Rows=course.Height;Lip=course.Lip;bend=course.Bend;
        Contact=course.Contact;interval=course.Interval;
        covered=new bool[Span*Rows];
        this.frames=frames;
        foreach(var frame in frames)
            for(int i=0;i<covered.Length;i++)covered[i]|=frame[i]>>24!=0;
        // Ignore holes *inside* the moving sheet. Outside its two
        // edges the original stone remains exposed across every phase.
        edges=new (int,int)[Rows];
        for(int v=0;v<Rows;v++)
        {
            int lo=Span,hi=-1;
            for(int u=0;u<Span;u++)
                if(covered[v*Span+u]){lo=Math.Min(lo,u);hi=u;}
            edges[v]=(lo,hi);
        }
        // One strip per projected texel over the bend. The upper
        // surface meets the vertical sheet tangentially, without a
        // single broad facet across the entire specular highlight.
        Panels=new Panel[3+bend-Lip];
        Panels[0]=Strip(0,Lip);
        for(int v=Lip;v<bend;v++)Panels[1+v-Lip]=Strip(v,v+1);
        Panels[^2]=Strip(bend,Contact);
        Panels[^1]=Strip(Contact,Rows);
        Panel Strip(int start,int end)
        {
            var a=Point(0,start);
            var b=Point(Span,start);
            var c=Point(0,end);
            return new(a,b,c,Vector3.Normalize(Vector3.Cross(b-a,c-a)),start,end);
        }
    }

    internal bool Covers(int x,int y)=>((uint)(x-X)<Span && (uint)(y-Y)<Rows && covered[(y-Y)*Span+x-X])
        || Next?.Covers(x,y)==true;
    internal bool ExposedBank(int x,int y)
    {
        int u=x-X,v=y-Y;
        if(u<16 || u>=Span-16 || v<16 || v>=Contact)return Next?.ExposedBank(x,y)==true;
        var (left,right)=edges[v];
        return left<=right && (u<left || u>right);
    }

    internal int Phase(double seconds)=>(int)(Math.Max(0,seconds)*1000/interval)%frames.Length;
    internal uint Pixel(int u,int row,int phase)=>frames[phase][row*Span+u];

    internal Vector3 Point(float u,float row)
    {
        float z=row<=Lip?Upper:row<bend?Rim(row):Max(Lower,DropY-row);
        return new(X+u,Y+row+z,z);
    }

    float Rim(float row)
    {
        // Monotone Hermite profile in Y, slope 1 at the inlet, 0
        // at the curtain. Cap the rate to keep every Z non-increasing.
        float span=bend-Lip,run=DropY-Upper-Lip;
        // With a short run the inlet tangent must also be monotone
        // in world Y. Limit both derivatives of the cubic.
        float inlet=Math.Clamp(3*run/span,0,1)-1;
        float outlet=Math.Clamp(3*(span-run)/span,0,1);
        float Vertex(float t)=>Upper+(run-span)*t*t*(3-2*t)+span*t*(1-t)*(inlet*(1-t)+outlet*t);
        // Inside a strip, use exactly the plane seen in orbit for picks and light.
        float start=Floor(row)-Lip;
        float z=Vertex(start/span);
        return z+(Vertex((start+1)/span)-z)*(row-Floor(row));
    }

    internal Vector3 FlowNormal(float row)
    {
        if(row<Lip || row>=Contact)return Vector3.UnitZ;
        if(row>=bend)return Vector3.UnitY;
        int v=(int)row-Lip;
        var a=Panels[v+1].Normal;
        var b=Panels[v+2].Normal;
        return Vector3.Normalize(Vector3.Lerp(Panels[v].Normal+a,a+b,row-MathF.Floor(row)));
    }

    internal bool Sample(int x,int y,int phase,out uint ink,out Vector3 point,out Vector3 normal)
    {
        ink=0;point=normal=default;
        int row=y-Y,u=x-X;
        if((uint)u>=Span || (uint)row>=Rows || (ink=Pixel(u,row,phase))>>24==0)
            return Next!=null && Next.Sample(x,y,phase,out ink,out point,out normal);
        point=Point(u+.5f,row+.5f);
        normal=FlowNormal(row+.5f);
        return true;
    }

    // One continuous line of pressure, clipped to the current scene.
    // The emitter never becomes the previous point in a cursor stroke.
    internal bool Impact(Scene scene,out Vector3 west,out Vector3 east)
    {
        int y=Y+Contact+3,l=Math.Max(1,X+21),r=Math.Min(scene.W-2,X+Span-21);
        west=new(l,y+Lower,Lower);east=new(r,y+Lower,Lower);
        return l<r && CursorRipples.Wet(scene,west) && CursorRipples.Wet(scene,east);
    }
}

internal sealed partial class Terrain
{
    // Lift the feeder and both banks as a single course. Only the middle
    // columns spill. Leave the water bed below the spray available for
    // reflections. A cropped capture retains the same map-space profile.
    void FitStreamFall(RiverFall stream)
    {
        int left=stream.X,right=left+stream.Span,top=stream.Y;
        const int shoulder=48;
        int first=Math.Max(0,left-shoulder),last=Math.Min(w,right+shoulder);
        int foot=top+stream.Contact;
        bool copied=false;
        for(int y=Math.Max(0,top-48);y<Math.Min(h,foot);y++)
        for(int x=first;x<last;x++)
        {
            int i=y*w+x,j=y/16*columns+x/16;
            var t=tiles[j];
            if(Instanced(x,y) || t.Deck || t.SurfaceZ.HasValue || t.WaterZ.HasValue || t.Material.HasValue || IsRamp(i))continue;
            if(y<top+16 && t.Water)
            {
                shoreLevels??=new short[tiles.Length];
                shoreLevels[j]=(short)SpriteTile.Rise;
                elevation[i]+=(short)SpriteTile.Rise;
                continue;
            }
            bool flow=x>=left+16 && x<right-16 && y>=top+16;
            if(!flow && (t.Water || Bank(i) || CoastAt(x,y)!=null))continue;
            if(flow)
            {
                if(coast?[j]!=null)
                {
                    if(!copied){coast=(ShoreTile?[])coast.Clone();copied=true;}
                    coast[j]=null;
                }
                distance[i]=0;
            }
            if(flow)
            {
                float a=stream.Point(0,y-top).Z,b=stream.Point(0,y+1-top).Z;
                SurveyCell(x,y,new(a,a,b,b),true);
                continue;
            }
            // At the outer shoulders join the existing mesh at each
            // vertex. A rectangular replacement would cut a new cliff
            // along both sides of the water.
            var west=GroundEdge(i,x,y,-.5f);
            var east=GroundEdge(i,x+1,y,.5f);
            float Z(Vector3 p,int row)
            {
                // The two full stone columns straddling the spill use
                // identical course heights. Only the next dry column
                // blends into the neighbouring terrain.
                float q=Math.Clamp((Math.Max(left-p.X,p.X-right)-32)/(shoulder-32),0,1);
                // The spray occupies both edge frames. Join the rock
                // to the same spill profile there instead of carrying
                // a second, higher waterline through the curtain.
                float t=Math.Clamp(Math.Min(p.X-left,right-p.X)/16,0,1);
                float toe=DefaultWater*(t*t*(3-2*t));
                float bank=Math.Clamp(foot-row+toe,toe,SpriteTile.Rise);
                return bank+(p.Z-bank)*(q*q*(3-2*q));
            }
            SurveyCell(x,y,new(Z(west.Top,y),Z(east.Top,y),
                Z(east.Bottom,y+1),Z(west.Bottom,y+1)),true);
        }
        WaterPixels.RemoveAll(i=>i%w>=left+16 && i%w<right-16 && i/w>=top+16 && i/w<foot && distance[i]==0);
    }
}

internal sealed partial class Survey
{
    internal double AnimationTime {get;init;}

    // Project each planar span once. Its two triangles have the same
    // affine UV transform in an orthographic view. Test the animated
    // stencil before writing depth, so the stone and water remain visible
    // through openings and a nearer actor always wins.
    void DrawFall()
    {
        if(scene.Frame.World.Fall is not { } fall || WaterMode==WaterView.Hidden)return;
        for(var current=fall;current!=null;current=current.Next)DrawCourse(current);
    }

    void DrawCourse(RiverFall fall)
    {
        int phase=fall.Phase(AnimationTime);
        foreach(var panel in fall.Panels)
        {
            var a=Project(panel.A);
            var b=Project(panel.B)-a;
            var c=Project(panel.C)-a;
            float det=b.X*c.Y-b.Y*c.X;
            if(Abs(det)<.0001f)continue;
            int left=Math.Max(0,(int)Floor(a.X+Min(b.X,0)+Min(c.X,0)));
            int right=Math.Min(rw,(int)Ceiling(a.X+Max(b.X,0)+Max(c.X,0)));
            int top=Math.Max(0,(int)Floor(a.Y+Min(b.Y,0)+Min(c.Y,0)));
            int bottom=Math.Min(rh,(int)Ceiling(a.Y+Max(b.Y,0)+Max(c.Y,0)));
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                float dx=x+.5f-a.X,dy=y+.5f-a.Y;
                float u=(dx*c.Y-dy*c.X)/det,v=(dy*b.X-dx*b.Y)/det;
                if(u<0 || u>=1 || v<0 || v>=1)continue;
                int row=panel.Start+(int)(v*(panel.End-panel.Start));
                uint ink=fall.Pixel((int)(u*fall.Span),row,phase);
                // Faint spray still contributes colour, but like live picks and
                // light receivers it must not replace the underlying surface.
                bool surface=RiverFall.SurfaceInk(ink);
                if(ink>>24==0 || (!surface && (normals || materialChannel || channel==DisplayMode.Mesh)))continue;
                float z=a.Z+u*b.Z+v*c.Z;
                int i=y*rw+x;
                bool foam=panel.Start==0 || panel.Start==fall.Contact;
                var normal=fall.FlowNormal(panel.Start+v*(panel.End-panel.Start));
                // The wet face shares the stone vertices. Resolve the
                // coplanar paint here without recessing the solid wall.
                if(z+(foam?.05f:.001f)<depth[i])continue;
                if(WaterMode==WaterView.Transparent && channel!=DisplayMode.Original)
                    ink=(ink>>1)&0x7f7f7f7fu;
                if(normals)pixels[i]=Pack(Scene.EncodeNormal(calibration.Normal(normal)));
                else if(materialChannel)pixels[i]=Pack(ReviewLayers.MaterialColor(new(0,.18f),channel));
                else if(channel==DisplayMode.Mesh)pixels[i]=Pack(OrbitArt.Tint(0xffcf9970u,normal));
                else pixels[i]=ShorePaint.Over(ink,pixels[i]);
                if(foam || !surface)continue;
                depth[i]=z;
                if(fragmentNormal==null)continue;
                fragmentOwner![i]=-1;
                fragmentNormal[i]=normal;
                fragmentMetal![i]=false;
            }
        }
    }
}
