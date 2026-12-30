using System.Numerics;

namespace StardewPBR;

// A slice is a tiled integral image, with the *entire* angular image
// of a single probe contiguous. XYZ are physical lengths. The only Z
// calibration is on entry from world space and exit to the sender chart.
internal readonly record struct ProbeVolume(int Level,ProbeBox? Live=null)
{
    internal const int Levels=4,Width=256,Height=128,DetailStep=4;
    internal int Pitch=>(Live?.Step??DetailStep)<<Level;
    internal int Columns=>(Live?.X??32)>>Level;
    internal int Rows=>(Live?.Y??16)>>Level;
    internal int Layers=>8>>Level;
    internal int Resolution=>(Live.HasValue?4:8)<<Level;
    // Face-normal distances. A 90 degree square at Pitch/2 touches
    // its neighbours on both axes. The finest cell also owns the origin.
    internal int Start=>Level==0?0:Pitch/2;
    internal int End=>Pitch;
    internal int Reach=>Live?.Reach??(DetailStep<<(Levels-1));
    internal Vector3 Center(Vector3 corner,int x,int y,int z)=>
        corner+(new Vector3(x,y,z)+new Vector3(.5f))*Pitch;
    internal static Vector3 Corner(Vector3 target)=>
        new(MathF.Floor(target.X/4)*4-64,MathF.Floor(target.Y/4)*4-32,MathF.Floor(target.Z/4)*4);

    static int Pack(Material m)=>(int)MathF.Round(Math.Clamp(m.Metal,0,1)*255)+256*(int)MathF.Round(Math.Clamp(m.Rough,0,1)*255);
    internal static Vector4[] Paint(Scene scene,CancellationToken cancel=default)
    {
        var f=scene.Frame;
        var map=new Vector4[scene.W*scene.H];
        for(int i=0;i<map.Length;i++)
        {
            if((i&8191)==0)cancel.ThrowIfCancellationRequested();
            var ink=OrbitArt.Rgb(f,i);
            map[i]=new(scene.Height[i],ink&0xffffff,Pack(scene.Materials[i]),f.Owner[i]);
        }
        return map;
    }

    // Preorder with escape offsets avoids a per-ray stack in GLSL 1.50.
    // Each leaf holds the original triangles, including open holes and
    // undersides. No conversion to a height map or filled voxel columns.
    internal sealed class Tree
    {
        internal const int Row=2048;
        internal readonly Vector4[] Stream;
        internal readonly int Size,Triangles;
        readonly record struct Face(Vector3 A,Vector3 B,Vector3 C,int Owner)
        {
            internal Vector3 Mid=>A+B+C;
        }
        internal Tree(ModelInstance[] models,Reconstruction camera,Vector3 corner,Scene? scene=null,
            Vector3? extent=null,CancellationToken cancel=default,int reach=DetailStep<<(Levels-1))
        {
            Vector3 low=corner-new Vector3(reach),high=corner+(extent??new Vector3(128,64,32))+new Vector3(reach);
            bool Outside(Vector3 min,Vector3 max)=>max.X<low.X || min.X>high.X ||
                max.Y<low.Y || min.Y>high.Y || max.Z<low.Z || min.Z>high.Z;
            var faces=new List<Face>();
            foreach(var instance in models)
            {
                cancel.ThrowIfCancellationRequested();
                var m=instance.Model;
                Vector3 P(Vector3 v)=>camera.Physical(v+instance.Offset);
                if(Outside(P(m.Min),P(m.Max)))continue;
                for(int j=0;j<m.Indices.Length;j+=3)
                {
                    var a=P(m.Vertices[m.Indices[j]]);
                    var b=P(m.Vertices[m.Indices[j+1]]);
                    var c=P(m.Vertices[m.Indices[j+2]]);
                    if(Outside(Vector3.Min(a,Vector3.Min(b,c)),Vector3.Max(a,Vector3.Max(b,c))))continue;
                    faces.Add(new(a,b,c,instance.Owner));
                    if(faces.Count>1_000_000)throw new InvalidOperationException("Probe volume exceeds one million nearby triangles.");
                }
            }
            Triangles=faces.Count;
            var stream=new List<Vector4>(5*faces.Count);
            if(faces.Count>0)Build(0,faces.Count);
            Size=stream.Count;
            Stream=new Vector4[Math.Max(1,(Size+Row-1)/Row)*Row];
            stream.CopyTo(Stream);

            // Cache a material for each face, including surfaces behind
            // the camera-visible layer. Use the same covered-floor and
            // unpainted architecture rules as orbit. A large visible face
            // still resolves individual source texels at the actual hit.
            (int Rgb,int Finish,int Owner) Surface(Face f)
            {
                var point=camera.Stored(f.Mid/3);
                int x=(int)MathF.Floor(point.X),y=(int)MathF.Floor(point.Y-point.Z);
                if(scene==null)return (0x808080,210*256,-1);
                var frame=scene.Frame;
                int id=(uint)f.Owner<frame.Sprites.Length?f.Owner:-1;
                int i=Math.Clamp(y,0,scene.H-1)*scene.W+Math.Clamp(x,0,scene.W-1);
                int visible=frame.Owner[i];
                var normal=Vector3.Cross(camera.Stored(f.B-f.A),camera.Stored(f.C-f.A));
                if(normal.LengthSquared()>1e-12f)normal=Vector3.Normalize(normal);
                bool architecture=id>=0 && OrbitArt.Building(frame.Sprites[id]);
                uint color;
                if(architecture && !OrbitArt.HasBuildingPaint(scene,id,point,normal,scene.Support(scene.Proxies[id])+scene.Proxies[id].Lift))
                    color=OrbitArt.UnpaintedBuilding;
                else if((uint)visible>=frame.Sprites.Length && id<0)
                    color=frame.Underlay?[i] is uint under && under!=0?under:0xff808080u;
                else color=OrbitArt.Sample(scene,id,null,x,y);
                var finish=id==visible && id>=0 ? scene.Materials[i]:
                    StardewPBR.Surface.Estimate(id<0?Kind.Ground:frame.Sprites[id].Kind,
                        (byte)color,(byte)(color>>8),(byte)(color>>16),0);
                return ((int)(color&0xffffff),Pack(finish),architecture?-id-2:id);
            }

            void Build(int start,int length)
            {
                cancel.ThrowIfCancellationRequested();
                int p=stream.Count;
                var min=new Vector3(float.MaxValue);
                var max=new Vector3(float.MinValue);
                for(int j=start;j<start+length;j++)
                {
                    var f=faces[j];
                    min=Vector3.Min(min,Vector3.Min(f.A,Vector3.Min(f.B,f.C)));
                    max=Vector3.Max(max,Vector3.Max(f.A,Vector3.Max(f.B,f.C)));
                }
                stream.Add(default);stream.Add(default);
                if(length<=6)
                {
                    for(int j=start;j<start+length;j++)
                    {
                        var f=faces[j];
                        var paint=Surface(f);
                        stream.Add(new(f.A,paint.Rgb));
                        stream.Add(new(f.B-f.A,paint.Finish));
                        stream.Add(new(f.C-f.A,paint.Owner));
                    }
                }
                else
                {
                    var span=max-min;
                    float Axis(Vector3 v)=>span.Z>Math.Max(span.X,span.Y)?v.Z:span.X>span.Y?v.X:v.Y;
                    float Key(Face f)=>Axis(f.Mid);
                    // Partition once per level. Avoid sorting the entire
                    // landscape again at every node when the view moves.
                    var pivot=Axis(min+max)*1.5f;
                    int mid=start;
                    for(int j=start;j<start+length;j++)
                        if(Key(faces[j])<pivot)
                        {
                            if(mid!=j)(faces[mid],faces[j])=(faces[j],faces[mid]);
                            mid++;
                        }
                    if(mid-start<length/8+1 || start+length-mid<length/8+1)
                    {
                        faces.Sort(start,length,Comparer<Face>.Create((a,b)=>Key(a).CompareTo(Key(b))));
                        mid=start+length/2;
                    }
                    Build(start,mid-start);
                    Build(mid,start+length-mid);
                }
                stream[p]=new(min-new Vector3(.0001f),stream.Count);
                stream[p+1]=new(max+new Vector3(.0001f),length<=6?length:0);
            }
        }
    }
}
