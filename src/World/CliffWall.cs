using System.Numerics;
using static StardewPBR.WorldMesh;

namespace StardewPBR;

// A wall owns a pair of terrain contacts and the range of physical
// faces between them. The contact quad itself is never rendered twice.
internal readonly record struct CliffWall(Patch Contact,int Start,int Count)
{
    // Match the two frames and texture axes used by OrbitArt.RockSide.
    internal static float Relief(float u,float z)
    {
        float v=-z;
        int x=(int)MathF.Floor(u),y=(int)MathF.Floor(v);
        int model=(y&31)<16?492:517;
        float Sample(int a,int b)=>SpriteTile.ReliefDepth(model,(x&15)+a,(y&15)+b);
        float l=Sample(0,0)*(1-(u-x))+Sample(1,0)*(u-x);
        float r=Sample(0,1)*(1-(u-x))+Sample(1,1)*(u-x);
        return l+(r-l)*(v-y);
    }

    // A side shares the same projected row at both heights. A rear
    // wall shares the same plan position instead. Join on actual world
    // endpoints so a stair, a sloping approach and a level field can
    // all meet the same course. Leave the outermost corners pinned.
    readonly record struct Edge(Vector3 From,Vector3 To,Vector3 Normal)
    {
        internal int Steps=>Math.Clamp((int)MathF.Ceiling(MathF.Abs(To.Z-From.Z)*.5f),1,64);
        internal Vector3 Sample(int i,int steps,MapWindow area,bool sculpt)
        {
            if(i==0)return From;
            if(i==steps)return To;
            var p=Vector3.Lerp(From,To,i/(float)steps);
            if(!sculpt)return p;
            // Use map coordinates, including for independently captured crops.
            float u=Normal.X!=0?p.Y+area.Y:p.X+area.X;
            float bulge=Relief(u,p.Z);
            float border=MathF.Min(MathF.Abs(p.Z-From.Z),MathF.Abs(p.Z-To.Z));
            // Recess the mortar into the solid. Even the roundest rock
            // stays behind the original silhouette, clear of the tread.
            return p-Normal*(MathF.Max(0,3.25f-bulge)*.66f*MathF.Min(1,border*.28f));
        }
    }

    static bool Rails(Patch p,out Edge a,out Edge b)
    {
        a=b=default;
        if(!p.RockSide || !p.Unpainted || p.Liquid || p.UnderDeck)return false;
        if(MathF.Abs(p.N.X)==1 && p.A.X==p.C.X && p.B.X==p.D.X && p.A.X==p.B.X)
        {
            if(p.A.Y==p.D.Y && p.B.Y==p.C.Y && p.A.Y!=p.B.Y)
            {a=new(p.A,p.D,p.N);b=new(p.B,p.C,p.N);}
            else {a=new(p.A,p.B,p.N);b=new(p.D,p.C,p.N);}
        }
        else if(MathF.Abs(p.N.Y)==1 && p.A.Y==p.D.Y && p.B.Y==p.C.Y)
        {
            a=new(p.A,p.D,p.N);b=new(p.B,p.C,p.N);
        }
        else return false;
        // Preserve the original triangulation when a seal changes
        // handedness, or the only gap is floating-point roundoff.
        float left=a.To.Z-a.From.Z,right=b.To.Z-b.From.Z;
        return left*right>=0 && MathF.Max(MathF.Abs(left),MathF.Abs(right))>.001f;
    }

    internal static void Assemble(WorldMesh mesh,int start,MapWindow area)
    {
        var ground=mesh.Ground;
        var ends=new HashSet<Edge>();
        var shared=new HashSet<Edge>();
        int stop=ground.Count;
        for(int i=start;i<stop;i++)
        {
            if(!Rails(ground[i],out var a,out var b))continue;
            if(!ends.Add(a))shared.Add(a);
            if(!ends.Add(b))shared.Add(b);
        }
        if(ends.Count==0)return;
        var joins=ground.GetRange(start,stop-start);
        ground.RemoveRange(start,stop-start);
        foreach(var contact in joins)
        {
            if(!Rails(contact,out var a,out var b)){ground.Add(contact);continue;}
            bool leftRock=shared.Contains(a),rightRock=shared.Contains(b);
            int n=a.Steps,m=b.Steps;
            // Walk both edge sample sets in order. A change in the
            // number of rows needs one triangle, not a crack or a T joint.
            int j=0,k=0,first=ground.Count;
            bool across=contact.D==b.From && contact.B==a.To;
            var left=a.From;var right=b.From;
            do
            {
                int nextA=(j+1)*m,nextB=(k+1)*n;
                var l=nextA<=nextB?a.Sample(++j,n,area,leftRock):left;
                var r=nextB<=nextA?b.Sample(++k,m,area,rightRock):right;
                var normal=Vector3.Cross(r-left,l-right);
                if(normal.LengthSquared()<1e-10f)normal=contact.N;
                else normal=Vector3.Normalize(Vector3.Dot(normal,contact.N)<0?-normal:normal);
                // Keep the source winding and the same A-C diagonal.
                var face=contact with {A=left,B=across?l:right,C=r,D=across?right:l,N=normal};
                ground.Add(face);
                left=l;right=r;
            }while(j<n || k<m);
            mesh.Walls.Add(new(contact,first,ground.Count-first));
        }
    }
}
