using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Both floating leaves and swimmers use the actual painted silhouette.
// Adjacent cells share corners. Transparent openings pass light to the bed.
internal abstract class WaterMesh
{
    internal readonly record struct Face(int A,int B,int C,uint Ink);
    internal readonly Vector3[] Points;
    internal readonly Face[] Faces;
    protected WaterMesh(uint[] atlas,int width,int left,int top,int size,int alpha)
    {
        var corners=new Dictionary<int,int>();
        var points=new List<Vector3>();
        var faces=new List<Face>();
        int Vertex(int x,int y)
        {
            int key=x+y*(size+1);
            if(corners.TryGetValue(key,out int known))return known;
            corners.Add(key,points.Count);
            points.Add(new(x,y,0));
            return points.Count-1;
        }
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            uint color=atlas[(top+y)*width+left+x];
            if((color>>24)<alpha)continue;
            int a=Vertex(x,y),b=Vertex(x+1,y),c=Vertex(x+1,y+1),d=Vertex(x,y+1);
            faces.Add(new(a,b,c,color));
            faces.Add(new(a,c,d,color));
        }
        Points=points.ToArray();
        Faces=faces.ToArray();
    }
}

internal sealed class LilyPad : WaterMesh
{
    internal static bool Sprite(int id)=>id is >=1293 and <=1296 or >=1318 and <=1321;
    internal readonly int Level;
    internal LilyPad(int x,int y,int level,uint[] art,bool ice=false):base(art,16,0,0,16,255)
    {
        Level=level;
        // Opaque winter floes ride above the liquid. Keep their
        // footprint on the native ray and the bed at its own height.
        float z=ice?level+1:level;
        for(int i=0;i<Points.Length;i++)Points[i]+=new Vector3(x,y+z,z);
    }
}

internal sealed class SwimMesh : WaterMesh
{
    readonly float[] relief;
    internal SwimMesh(uint[] atlas,int width,int frame)
        :base(atlas,width,frame%(width/24)*24,frame/(width/24)*48,24,80)
    {
        int columns=width/24;
        int left=frame%columns*24,top=frame/columns*48;
        relief=new float[Points.Length];
        if(Points.Length==0)return;

        // Average the four painted cells at each shared corner. Missing
        // neighbours round the rim of a fin. Small brightness changes give
        // scale detail without sampling the next aquarium animation frame.
        float Height(int x,int y)
        {
            if((uint)x>=24 || (uint)y>=24)return 0;
            uint ink=atlas[(top+y)*width+left+x];
            if((ink>>24)<80)return 0;
            float luma=((ink&255)+2*((ink>>8)&255)+((ink>>16)&255))/(4f*255);
            return .85f+.24f*luma;
        }
        // Center the painted extent, including asymmetric fins, so the
        // school can reverse without the sprite jumping across its frame.
        float cx=(Points.Min(p=>p.X)+Points.Max(p=>p.X))*.5f;
        float cy=(Points.Min(p=>p.Y)+Points.Max(p=>p.Y))*.5f;
        for(int i=0;i<Points.Length;i++)
        {
            int x=(int)Points[i].X,y=(int)Points[i].Y;
            relief[i]=(Height(x-1,y-1)+Height(x,y-1)+Height(x-1,y)+Height(x,y))*.25f;
            float u=Points[i].X-cx,v=Points[i].Y-cy;
            // The broad face lies close to the water plane. Keep the
            // crown shallow and each painted cell one full pixel wide.
            float z=.85f*Max(0,1-u*u/144-v*v/64)-.08f*v;
            Points[i]=new(u,v+z,z);
        }
    }

    // Recompute in physical space after the swimming bend and depth scale.
    // The extra height affects shading alone. Neither the projected outline
    // nor the position that casts onto the bed moves.
    internal void Normals(Reconstruction camera,Vector3[] pose,Vector3[] output,bool detail)
    {
        Array.Clear(output,0,Points.Length);
        Vector3 Edge(int a,int b)
        {
            var edge=camera.Physical(pose[b]-pose[a]);
            if(detail)edge.Z+=relief[b]-relief[a];
            return edge;
        }
        foreach(var face in Faces)
        {
            var n=Vector3.Cross(Edge(face.A,face.B),Edge(face.A,face.C));
            // Reversing the fish mirrors X and reverses triangle winding.
            if(n.Z<0)n=-n;
            output[face.A]+=n;
            output[face.B]+=n;
            output[face.C]+=n;
        }
        for(int i=0;i<Points.Length;i++)output[i]=Vector3.Normalize(output[i]);
    }
}

internal readonly record struct Swimmer(SwimMesh Mesh,Vector2 Home,float Water,float Bottom,float Phase)
{
    // A slow dive independent of the turn. Leave room for the raised
    // crown and moving fins over the measured floor of the lane.
    internal float SwimDepth(float time)
    {
        float column=Water-Bottom;
        float margin=2.4f*Min(1,column/12);
        float low=Min(14,column-margin);
        return margin+(low-margin)*(.5f+.5f*Sin(.24f*time+Phase));
    }

    // Reverse only the horizontal axis at the slow ends of each pass.
    // Rolling the transverse axis would invert the fins on the return.
    internal void Pose(float time,Span<Vector3> vertices)
    {
        float cycle=time*(.48f+.023f*Phase)+Phase;
        float s=Sin(cycle),c=Cos(cycle);
        float facing=c<0?-1:1;
        Vector2 center=Home+new Vector2(13*s,.8f*c);
        float scale=Min(1,(Water-Bottom)/12);
        float z=Water-SwimDepth(time);
        for(int i=0;i<Mesh.Points.Length;i++)
        {
            var local=Mesh.Points[i];
            float bend=Max(0,-local.X-3)*.14f*Sin(7*time+Phase+.32f*local.X);
            float height=z+local.Z*scale;
            // Project the same posed mesh for the camera and bed shadows.
            // Y-Z stays at the painted row even in the shallower beach water.
            vertices[i]=new(center.X+facing*local.X,
                center.Y+local.Y-local.Z+bend+height-Water,height);
        }
    }

    // Keep the painted outline registered as a swimmer rises over a shoal.
    // The top of each camera ray is fixed by Y-Z. Limit the whole pose by
    // the first bed hit under any fin, including on the return stroke.
    internal void FitPose(float time,LakeBed bed,Span<Vector3> vertices)
    {
        Pose(time,vertices);
        float lift=0,headroom=float.PositiveInfinity;
        for(int i=0;i<Mesh.Points.Length;i++)
        {
            var p=vertices[i];
            float drop=Water-p.Z;
            var surface=new Vector3(p.X,p.Y+drop,Water);
            if(!bed.Trace(surface,new(0,1,1),Water,out var floor))continue;
            headroom=Min(headroom,drop-.15f);
            lift=Max(lift,floor.Z+.95f-p.Z);
        }
        if(lift<=0)return;
        var offset=new Vector3(0,1,1)*Min(lift,headroom);
        for(int i=0;i<Mesh.Points.Length;i++)vertices[i]+=offset;
    }
}

// Rasterize below the interface. Project each vertex to the floor along the
// light ray, then back to the water along the viewing ray. Never change the
// visible water height, cursor target, camera focus, or the fishing simulation.
internal sealed class FishLayer
{
    internal readonly record struct Texel(Vector3 Paint,float Opacity,float Shadow,float Depth,Vector3 Normal)
    {
        internal Vector3 Transmission=>new((1-Opacity)*(1-Shadow));
        internal Vector3 Color=>Paint*Opacity;
        internal uint Inspection(DisplayMode channel)
        {
            if(!ReviewLayers.IsMaterial(channel))return Encoded;
            uint value=(uint)ReviewLayers.MaterialColor(Scales,channel).X;
            return 0xff000000u|value*0x10101;
        }
        internal uint Encoded
        {
            get
            {
                var rgb=Scene.EncodeNormal(Normal);
                return 0xff000000u|(uint)rgb.X|((uint)rgb.Y<<8)|((uint)rgb.Z<<16);
            }
        }
    }
    readonly Dictionary<int,Texel> pixels=new();
    internal static readonly Material Scales=new(.22f,.38f);
    // Attenuate the submerged contribution by the water above each
    // fragment. Open fins keep their atlas alpha. The surface has its
    // own reflection and glints, independent of the presence of a fish.
    internal static float Visibility(float depth)=>.98f*Exp(-.072f*Max(0,depth-1));
    internal int Count=>pixels.Count;
    internal bool Read(int index,out Texel texel)=>pixels.TryGetValue(index,out texel);
    // Integrate premultiplied body, open water and unshadowed floor
    // separately. A shadow on the bed cannot darken the water above it.
    internal (Vector3 Color,Vector3 Transmission,float Open) Through(int index,int width,Vector2 shift)
    {
        if(shift==Vector2.Zero || width<=0)
        {
            pixels.TryGetValue(index,out var here);
            return (here.Color,here.Transmission,1-here.Opacity);
        }
        // Integrate all four taps across the silhouette, including empty
        // water. Do not wrap a displaced sample onto an adjacent scanline.
        int dx=(int)Floor(shift.X),dy=(int)Floor(shift.Y);
        float u=shift.X-dx,v=shift.Y-dy;
        int x=index%width+dx,y=index/width+dy;
        Vector3 color=default;
        float pass=1,open=1;
        Tap(x,y,(1-u)*(1-v));
        Tap(x+1,y,u*(1-v));
        Tap(x,y+1,(1-u)*v);
        Tap(x+1,y+1,u*v);
        return (color,new Vector3(pass),open);

        void Tap(int col,int row,float weight)
        {
            if(weight==0 || (uint)col>=width || row<0 || !pixels.TryGetValue(row*width+col,out var texel))return;
            color+=texel.Color*weight;
            pass-=(1-texel.Transmission.X)*weight;
            open-=texel.Opacity*weight;
        }
    }

    static float Highlight(Vector3 n,Vector3 direction,Vector3 eye)
    {
        float nl=Max(0,Vector3.Dot(n,direction));
        float spec=Lighting.MetalSpecular(n,direction,eye,Scales.Metal,Scales.Rough,nl);
        return 38*spec/(1+spec);
    }
    Vector3[] points=Array.Empty<Vector3>(),normals=Array.Empty<Vector3>();
    Vector2[] screen=Array.Empty<Vector2>();
    float[] shadowZ=Array.Empty<float>();

    internal void Render(Scene scene,View? view,Vector3 eye,float seconds,Sky sky,Vector3? lamp,bool shadows,bool detail=true,float cursorGain=1)
        =>Draw(scene,view,eye,seconds,sky,lamp,shadows,detail,cursorGain);

    internal void RenderNormals(Scene scene,View? view,Vector3 eye,float seconds)
        =>Draw(scene,view,eye,seconds,null,default,false,true,0);

    void Draw(Scene scene,View? view,Vector3 eye,float seconds,Sky? lighting,Vector3? lamp,bool shadows,bool detail,float cursorGain)
    {
        pixels.Clear();
        if(scene.Water is not { } water || eye.Z<=0)return;
        var school=water.Fish;
        if(school.Length==0 && water.Pads.Length==0)return;
        var calibration=scene.Frame.Reconstruction;
        var sun=calibration.Stored(lighting.GetValueOrDefault().Direction);
        var eyeSlope=new Vector2(eye.X,eye.Y)/eye.Z;
        bool Outside(float x,float y)=>view is View v && (x<v.X-96 || x>=v.X+v.Width+96 ||
            y<v.Y-96 || y>=v.Y+v.Height+96);
        void Size(int count)
        {
            if(points.Length>=count)return;
            points=new Vector3[count];
            normals=new Vector3[count];
            screen=new Vector2[count];
            shadowZ=new float[count];
        }
        void Shadows(WaterMesh mesh,float level,Swimmer? fish)
        {
            if(!shadows || lighting is not Sky sky)return;
            float sunShadow=sun.Z>.04f?Min(.45f,sky.Beam.Length()*.34f):0;
            if(sunShadow>.01f)Project(scene,mesh,level,fish,eyeSlope,sun,false,sunShadow,null);
            // At grazing angles a directional ray can leave the pool before
            // reaching the bed. Diffuse skylight still occludes under a low fish.
            // Project the same silhouette and combine by maximum, even at shore.
            if(fish!=null)
            {
                var mid=points[mesh.Points.Length/2];
                if(water.Bed.Trace(mid,Vector3.UnitZ,level,out var floor))
                {
                    float contact=.24f*Math.Clamp(1-(mid.Z-floor.Z)/9,0,1);
                    if(contact>.02f)Project(scene,mesh,level,fish,eyeSlope,Vector3.UnitZ,false,contact,null);
                }
            }
            if(cursorGain<=0 || lamp is not Vector3 source || source.Z<=level)return;
            float distance=calibration.Physical(source-points[mesh.Points.Length/2]).LengthSquared();
            float power=Max(0,1-distance/6400)/(1+distance/2000);
            if(power>.03f)Project(scene,mesh,level,fish,eyeSlope,source,true,cursorGain*power*.55f,null);
        }
        if(shadows && lighting!=null && RenderSettings.Current.On(RenderFeature.Geometry))
            foreach(var pad in water.Pads)
            {
                if(Outside(pad.Points[0].X,pad.Points[0].Y-pad.Level))continue;
                Size(pad.Points.Length);
                pad.Points.CopyTo(points,0);
                Shadows(pad,pad.Level,null);
            }
        foreach(var fish in school)
        {
            if(Outside(fish.Home.X,fish.Home.Y-fish.Water) || fish.Mesh.Points.Length==0)continue;
            Size(fish.Mesh.Points.Length);
            fish.FitPose(seconds,water.Bed,points);
            fish.Mesh.Normals(calibration,points,normals,detail);
            Shadows(fish.Mesh,fish.Water,fish);
            Project(scene,fish.Mesh,fish.Water,fish,eyeSlope,lamp.GetValueOrDefault(),false,0,lighting,lamp.HasValue?cursorGain:0);
        }
    }

    // Material inspection looks through the water at the visible body.
    // Bed shadows and open water keep the material of the surface.
    internal void OverlayInspection(Scene scene,View view,float seconds,uint[] image,int[]? owners=null)
    {
        RenderNormals(scene,view,new(0,1,1),seconds);
        foreach(var (index,texel) in pixels)
        {
            int x=index%scene.W-view.X,y=index/scene.W-view.Y;
            if((uint)x>=view.Width || (uint)y>=view.Height)continue;
            int i=y*view.Width+x;
            if(owners!=null && owners[i]<0)continue;
            image[i]=texel.Inspection(view.Mode);
        }
    }

    static bool Connected(Scene scene,Swimmer fish,int x,int y)
    {
        float dx=fish.Home.X-x-.5f,dy=fish.Home.Y-fish.Water-y-.5f;
        float distance=Abs(dx)+Abs(dy);
        // Walk by the Manhattan clearance to the nearest dry/different
        // level texel. In open water this normally takes one or two steps.
        for(float d=0;d<distance;)
        {
            int col=(int)(x+.5f+dx*(d/distance)),row=(int)(y+.5f+dy*(d/distance));
            int i=row*scene.W+col;
            int step=scene.Water!.Clearance(i);
            if(step==0 || scene.Height[i]!=fish.Water)return false;
            d+=Max(.5f,step-1);
        }
        return true;
    }

    void Project(Scene scene,WaterMesh mesh,float level,Swimmer? swimmer,Vector2 eyeSlope,Vector3 light,bool point,float shadow,Sky? lighting,float cursorGain=0)
    {
        var viewRay=new Vector3(eyeSlope,1);
        var eye=Vector3.Normalize(scene.Frame.Reconstruction.Physical(viewRay));
        var bed=scene.Water!.Bed;
        for(int i=0;i<mesh.Points.Length;i++)
        {
            var p=points[i];
            if(shadow>0)
            {
                if(!bed.Trace(p,point?light-p:light,level,out var hit))
                {
                    screen[i]=new(float.NaN);
                    continue;
                }
                p=hit;
                shadowZ[i]=p.Z;
            }
            var projected=new Vector2(p.X,p.Y-level)+eyeSlope*(level-p.Z);
            // Shared edges use the same subpixel grid in both directions.
            screen[i]=new(Round(projected.X*256)/256,Round(projected.Y*256)/256);
        }
        foreach(var face in mesh.Faces)
        {
            var a=screen[face.A];var b=screen[face.B];var c=screen[face.C];
            if(!float.IsFinite(a.X+b.X+c.X))continue;
            int l=Math.Max(0,(int)Ceiling(Min(a.X,Min(b.X,c.X))-.5f));
            int r=Math.Min(scene.W-1,(int)Floor(Max(a.X,Max(b.X,c.X))-.5f));
            if(l>r)continue;
            int t=Math.Max(0,(int)Ceiling(Min(a.Y,Min(b.Y,c.Y))-.5f));
            int bottom=Math.Min(scene.H-1,(int)Floor(Max(a.Y,Max(b.Y,c.Y))-.5f));
            if(t>bottom)continue;
            var ab=b-a;var ac=c-a;
            float area=Cross(ab,ac);
            if(Abs(area)<.00001f)continue;
            // Half-open edge coverage assigns a sample on a shared edge
            // to exactly one triangle, even at the midpoint of a lane.
            float sign=area<0?-1:1;
            bool edgeA=Inclusive((c-b)*sign),edgeB=Inclusive(-ac*sign),edgeC=Inclusive(ab*sign);
            for(int y=t;y<=bottom;y++)
            for(int x=l;x<=r;x++)
            {
                var pixel=new Vector2(x+.5f,y+.5f);
                var q=pixel-a;
                float wa=Cross(c-b,pixel-b)*sign,wb=Cross(q,ac)*sign,wc=Cross(ab,q)*sign;
                if(wa<0 || wb<0 || wc<0 || wa==0 && !edgeA || wb==0 && !edgeB || wc==0 && !edgeC)continue;
                int i=y*scene.W+x;
                if(scene.Height[i]!=level || !scene.Water!.Receiver(i))continue;
                // A ray at a grazing angle may reach water again after
                // crossing a narrow spit. Reject it beyond the first bank.
                if(swimmer is Swimmer fish && !Connected(scene,fish,x,y))continue;
                // The camera may see a nearer bank in front of the fish
                // or its shadow, particularly in a low-angle orbit.
                if(!bed.Trace(new(x+.5f,y+.5f+level,level),viewRay,level,out var floor))continue;
                pixels.TryGetValue(i,out var old);
                if(shadow>0)
                {
                    float z=(shadowZ[face.A]*wa+shadowZ[face.B]*wb+shadowZ[face.C]*wc)/Abs(area);
                    if(Abs(z-floor.Z)>.8f)continue;
                    // One occlusion per light, regardless of triangle overlaps.
                    if(shadow>old.Shadow)pixels[i]=old with {Shadow=shadow};
                    continue;
                }
                var position=(points[face.A]*wa+points[face.B]*wb+points[face.C]*wc)/Abs(area);
                if(position.Z<=floor.Z || old.Opacity>0 && old.Depth>position.Z)continue;
                var n=Vector3.Normalize(normals[face.A]*wa+normals[face.B]*wb+normals[face.C]*wc);
                if(lighting is not Sky sky)
                {
                    pixels[i]=new(default,1,0,position.Z,n);
                    continue;
                }
                var illumination=sky.Ambient+sky.Beam*(.85f*Max(0,Vector3.Dot(n,sky.Direction)));
                var shine=sky.Beam*Highlight(n,sky.Direction,eye);
                if(cursorGain>0 && light.Z>level)
                {
                    var ray=scene.Frame.Reconstruction.Physical(light-position);
                    float d2=ray.LengthSquared();
                    if(d2<6400)
                    {
                        float power=(1-d2/6400)/(1+d2/2000);
                        var direction=ray/Sqrt(d2);
                        var lamp=new Vector3(1,.77f,.49f)*(cursorGain*power);
                        illumination+=lamp*Max(0,Vector3.Dot(n,direction));
                        shine+=lamp*Highlight(n,direction,eye);
                    }
                }
                illumination=Vector3.Min(new(1.35f),illumination);
                uint ink=face.Ink;
                var color=new Vector3(ink&255,(ink>>8)&255,(ink>>16)&255);
                var paint=(color*new Vector3(.69f,.89f,.97f)+new Vector3(4,16,22))*illumination;
                paint+=shine*Vector3.Lerp(Vector3.One,color/255,Scales.Metal);
                pixels[i]=new(paint,Visibility(level-position.Z)*(ink>>24)/255,old.Shadow,position.Z,n);
            }
        }
        static bool Inclusive(Vector2 edge)=>edge.Y<0 || edge.Y==0 && edge.X>0;
        static float Cross(Vector2 a,Vector2 b)=>a.X*b.Y-a.Y*b.X;
    }
}

internal static class FishHabitat
{
    internal static bool Active(string record,int time,bool rain)
    {
        var fields=record.Split('/');
        if(fields.Length<8 || fields[7]=="rainy" && !rain || fields[7]=="sunny" && rain)return false;
        var hours=fields[5].Split(' ',StringSplitOptions.RemoveEmptyEntries);
        for(int i=0;i+1<hours.Length;i+=2)
            if(int.TryParse(hours[i],out int start) && int.TryParse(hours[i+1],out int end) &&
                time>=start && time<end)return true;
        return false;
    }

    // Anchor lanes to map coordinates so recapturing a cropped view doesn't
    // re-roll the population. Keep the whole loop in the same body of water.
    static readonly int[] SearchColumns={40,27,53,33,47,37,43,31,49,35,45,29,51,39,41};

    internal static Swimmer[] Populate(Scene scene,Func<int,int,int,SwimMesh?> choose)
    {
        var list=new List<Swimmer>();
        var previous=new Dictionary<int,int>();
        var area=scene.Frame.Area;
        if(scene.Water is not { } water)return Array.Empty<Swimmer>();
        for(int row=area.Y/64;row*64<area.Y+scene.H;row++)
        for(int col=area.X/80;col*80<area.X+scene.W;col++)
        {
            int seed=unchecked((row*73856093 ^ col*19349663 ^ 62791)*1640531513)&int.MaxValue;
            // Keep existing paths first. Between the three river lanes
            // a pond may have just a few valid centers for the full stroke.
            for(int trial=0;trial<6+SearchColumns.Length*16;trial++)
            {
                int x=col*80-area.X,y=row*64-area.Y;
                if(trial<6)
                {
                    x+=26+(seed%29+trial*13)%29;
                    y+=12+(seed/29%40+trial*17)%40;
                }
                else
                {
                    int fallback=trial-6;
                    x+=SearchColumns[fallback/16];
                    y+=2+4*(fallback%16);
                }
                if(x<27 || y<15 || x+27>=scene.W || y+15>=scene.H)continue;
                if(previous.TryGetValue(col,out int last) && y-last<28)continue;
                int i=y*scene.W+x;
                float level=scene.Height[i];
                if(water.Clearance(i)<16)continue;
                bool valid=true;
                for(int k=-24;k<=24;k+=2)
                    if(water.Clearance(i+k)<16 || scene.Height[i+k]!=level){valid=false;break;}
                if(!valid)continue;
                var floor=water.Bed.Height(i);
                if(!float.IsFinite(floor) || level-floor<3 || choose(x,y,seed) is not { } mesh)continue;
                list.Add(new(mesh,new(x+.5f,y+.5f+level),level,floor,seed%628*.01f));
                previous[col]=y;
                break;
            }
        }
        return list.ToArray();
    }
}
