using System.Numerics;

namespace StardewPBR;

// A slice is a tiled integral image, with the *entire* angular image
// of a single probe contiguous. XYZ are physical lengths. The only Z
// calibration is on entry from world space and exit to the sender chart.
internal readonly record struct ProbeVolume(int Level)
{
    internal const int Levels=4,Width=256,Height=128,Reach=128;
    internal int Pitch=>4<<Level;
    internal int Columns=>32>>Level;
    internal int Rows=>16>>Level;
    internal int Layers=>8>>Level;
    internal int Resolution=>8<<Level;
    internal int Start=>Level==0?0:2*Pitch-8;
    internal int End=>Level==Levels-1?Reach:4*Pitch-8;
    internal Vector3 Center(Vector3 corner,int x,int y,int z)=>
        corner+(new Vector3(x,y,z)+new Vector3(.5f))*Pitch;
    internal static Vector3 Corner(Vector3 target)=>
        new(MathF.Floor(target.X/4)*4-64,MathF.Floor(target.Y/4)*4-32,MathF.Floor(target.Z/4)*4);

    // Preorder with escape offsets avoids a per-ray stack in GLSL 1.50.
    // Each leaf holds the original triangles, including open holes and
    // undersides. No conversion to a height map or filled voxel columns.
    internal sealed class Tree
    {
        internal const int Row=2048;
        internal readonly Vector4[] Stream;
        internal readonly int Size,Triangles;
        readonly record struct Face(Vector3 A,Vector3 B,Vector3 C)
        {
            internal Vector3 Mid=>A+B+C;
        }
        internal Tree(ModelInstance[] models,Reconstruction camera,Vector3 corner)
        {
            Vector3 low=corner-new Vector3(Reach),high=corner+new Vector3(128,64,32)+new Vector3(Reach);
            bool Outside(Vector3 min,Vector3 max)=>max.X<low.X || min.X>high.X ||
                max.Y<low.Y || min.Y>high.Y || max.Z<low.Z || min.Z>high.Z;
            var faces=new List<Face>();
            foreach(var instance in models)
            {
                var m=instance.Model;
                Vector3 P(Vector3 v)=>camera.Physical(v+instance.Offset);
                if(Outside(P(m.Min),P(m.Max)))continue;
                for(int j=0;j<m.Indices.Length;j+=3)
                {
                    var a=P(m.Vertices[m.Indices[j]]);
                    var b=P(m.Vertices[m.Indices[j+1]]);
                    var c=P(m.Vertices[m.Indices[j+2]]);
                    if(Outside(Vector3.Min(a,Vector3.Min(b,c)),Vector3.Max(a,Vector3.Max(b,c))))continue;
                    faces.Add(new(a,b,c));
                    if(faces.Count>1_000_000)throw new InvalidOperationException("Probe volume exceeds one million nearby triangles.");
                }
            }
            Triangles=faces.Count;
            var stream=new List<Vector4>(5*faces.Count);
            if(faces.Count>0)Build(0,faces.Count);
            Size=stream.Count;
            Stream=new Vector4[Math.Max(1,(Size+Row-1)/Row)*Row];
            stream.CopyTo(Stream);

            void Build(int start,int length)
            {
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
                        stream.Add(new(f.A,0));stream.Add(new(f.B-f.A,0));stream.Add(new(f.C-f.A,0));
                    }
                }
                else
                {
                    var span=max-min;
                    float Key(Face f)=>span.Z>Math.Max(span.X,span.Y)?f.Mid.Z:span.X>span.Y?f.Mid.X:f.Mid.Y;
                    faces.Sort(start,length,Comparer<Face>.Create((a,b)=>Key(a).CompareTo(Key(b))));
                    Build(start,length/2);Build(start+length/2,length-length/2);
                }
                stream[p]=new(min-new Vector3(.0001f),stream.Count);
                stream[p+1]=new(max+new Vector3(.0001f),length<=6?length:0);
            }
        }
    }
}
