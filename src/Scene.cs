using System.Numerics;
using static System.MathF;
using static StardewPBR.Surface;

namespace StardewPBR;

internal sealed record Frame(int Width, int Height, byte[] Rgb, int[] Owner,
    Sprite[] Sprites, Vector2[] Torches,TreeShape[]? Trees=null);

// The silhouette belongs to the complete sprite, even if an overlapping
// foreground tree hides some of its pixels in the final colour buffer.
internal sealed class TreeShape
{
    public readonly int X,Y;
    const int Width=64, Height=112;
    readonly byte[] alpha=new byte[Width*Height];
    public int Top {get;private set;}
    public TreeShape(int x,int y){X=x;Y=y;}
    public void Paint(int x,int y)
    {
        int u=x-X+Width/2,v=Y-y-1;
        if((uint)u>=Width || (uint)v>=Height)return;
        alpha[v*Width+u]=1;
        Top=Math.Max(Top,v+1);
    }
    int Sample(float x,int y)
    {
        int u=(int)Floor(x+Width/2);
        return (uint)u<Width ? alpha[y*Width+u] : 0;
    }

    // Inverse-map the ground into the upright mask. This keeps gaps between
    // branches and a narrow contact shadow at the foot of the trunk.
    public void Project(float[] buffer,int w,int h,float lightX,float lightY,float altitude,float radius,float softness)
    {
        float dx=X-lightX,dy=Y-lightY,dist=Sqrt(dx*dx+dy*dy);
        if(Top==0 || dist<1 || dist>=radius)return;
        dx/=dist;dy/=dist;
        float stretch=Math.Clamp(.3f+.48f*dist/altitude,.42f,1.35f);
        float length=Top*stretch;
        float endX=X+dx*length,endY=Y+dy*length;
        int left=Math.Max(0,(int)Min(X,endX)-40),right=Math.Min(w-1,(int)Max(X,endX)+40);
        int top=Math.Max(0,(int)Min(Y,endY)-40),bottom=Math.Min(h-1,(int)Max(Y,endY)+40);
        for(int y=top;y<=bottom;y++)
        for(int x=left;x<=right;x++)
        {
            float ax=x+.5f-X,ay=y+.5f-Y;
            float along=ax*dx+ay*dy;
            if(along<0 || along>=length)continue;
            int v=Math.Min(Top-1,(int)(along/stretch));
            float across=(ay*dx-ax*dy)/(1+.17f*along/length);
            float penumbra=softness*Min(1,along/(dist+12))*.65f;
            float cover=Sample(across,v);
            if(penumbra>.25f)cover=(2*cover+Sample(across-penumbra,v)+Sample(across+penumbra,v))*.25f;
            int i=y*w+x;
            buffer[i]=Max(buffer[i],cover*(.97f-.17f*along/length));
        }
    }
}

// One texel per pixel of source artwork. World y = screen y + elevation.
internal sealed class Scene
{
    public readonly Frame Frame;
    public readonly float[] Height;
    public readonly Vector3[] Normal;
    public readonly Material[] Materials;
    public readonly byte[] Blockers;
    public readonly byte[] Clearance;
    public readonly int[] BlockerOwner;
    public readonly int W, H;

    public Scene(Frame frame)
    {
        Frame = frame;
        W = frame.Width;
        H = frame.Height;
        int count = checked(W * H);
        Height = new float[count];
        Normal = new Vector3[count];
        Materials = new Material[count];
        Blockers = new byte[count];
        Clearance = new byte[count];
        BlockerOwner = new int[count];
        var luma = new float[count];
        var rgb = frame.Rgb;
        for (int i = 0; i < count; ++i)
            luma[i] = (.213f*rgb[3*i] + .715f*rgb[3*i+1] + .072f*rgb[3*i+2]) / 255;

        float Delta(int i, int d) => (uint)(i+d)<count && frame.Owner[i+d]==frame.Owner[i] ? luma[i+d]-luma[i] : 0;
        for (int i = 0; i < count; ++i)
        {
            int x = i % W, y = i / W, id = frame.Owner[i];
            Sprite s = frame.Sprites[id];
            float dx = (x>0?Delta(i,-1):0) - (x+1<W?Delta(i,1):0);
            float dy = Delta(i,-W) - Delta(i,W);
            var m = Estimate(s.Kind, rgb[i*3], rgb[i*3+1], rgb[i*3+2], Sat(Abs(dx)+Abs(dy)));
            Materials[i] = m;
            float u = 2*(x-s.X+.5f)/s.Width-1, v = (y-s.Y+.5f)/s.Height;
            float above = Max(0,s.Y+s.Height-y-.5f);
            float nx=0, ny=0, nz=1, z=0, relief=1.35f;
            switch (s.Kind)
            {
                case Kind.Ground: case Kind.Paving: case Kind.Water:
                    z = s.Kind==Kind.Water ? 0 : .9f*luma[i];
                    relief = s.Kind==Kind.Paving ? 2.6f : 1.55f;
                    break;
                case Kind.Ridge: case Kind.Fence: case Kind.Canopy:
                    z = (s.Kind==Kind.Ridge?18:s.Kind==Kind.Fence?8:22)*(.65f+.35f*luma[i]);
                    ny=.6f;
                    break;
                case Kind.Chest: case Kind.Machine: case Kind.Prop: case Kind.Rock:
                    // Fit an arched cap to the occupied sprite. Preserve the
                    // front plane below its seam, including the metal straps.
                    float cap = s.Kind==Kind.Chest?.51f:.36f;
                    float arc = Sat(v/cap);
                    z = Min(above,s.Height*(1-cap*.47f));
                    nx = .22f*u + (m.Metal>.32f ? .14f*Math.Sign(dx) : 0);
                    ny = Sin(arc*1.57f); nz = Cos(arc*1.57f) + .10f*m.Metal;
                    relief = m.Metal>.32f?.4f:.83f;
                    break;
                case Kind.Barn: case Kind.House: case Kind.Shed: case Kind.Glasshouse:
                case Kind.Stable: case Kind.Silo: case Kind.Windmill:
                    float roof = s.Kind==Kind.Silo?.26f:.5f;
                    bool wall = v>=roof;
                    z=Min(above,s.Height*(1-roof*.58f));
                    nx=s.Kind==Kind.Silo?u:wall?0:u*.83f;
                    ny=wall?1:.27f; nz=wall?.13f:1;
                    relief=.62f;
                    break;
                case Kind.Leaf: z=2; break;
                case Kind.Tree:
                    z=above*.8f;
                    nx=u*(v>.63f?2.2f:1);ny=.72f;nz=.98f-.72f*v;
                    relief=.92f;
                    break;
                default:
                    float fraction = s.Kind==Kind.Grass?.45f:.86f;
                    z=Min(above,s.Height*fraction);
                    nx=u; ny=.72f; nz=1.1f-v;
                    break;
            }
            Normal[i]=Vector3.Normalize(new Vector3(nx+relief*dx,ny+relief*dy,Max(.03f,nz)));
            Height[i]=z;
            if (z<2 || s.Kind is Kind.Leaf or Kind.Torch or Kind.Tree) continue;
            // Ground footprint derived from the painted columns. Do not turn
            // every transparent pixel of a tree or arch into a solid wall.
            int row = Math.Min(H-1,y+(int)z);
            int depth = Math.Clamp((int)(z*.18f),1,12);
            for (int j=row; j>=Math.Max(0,row-depth); --j)
            {
                int a = j*W+x;
                if (z > Blockers[a]) { Blockers[a]=(byte)Min(z,255); BlockerOwner[a]=id; }
            }
        }
        // Chebyshev distance to the nearest occupied column. An empty field
        // can be crossed in a single step without skipping any thin fences.
        for(int i=0;i<count;i++)Clearance[i]=Blockers[i]>0?(byte)0:(byte)254;
        for(int pass=0;pass<2;pass++)
        for(int j=0;j<count;j++)
        {
            int i=pass==0?j:count-j-1;
            int dir=pass==0?-1:1;
            int best=Clearance[i];
            int prev=i+dir*W;
            if((uint)prev<count)
            {
                best=Math.Min(best,Clearance[prev]+1);
                if(i%W>0)best=Math.Min(best,Clearance[prev-1]+1);
                if(i%W<W-1)best=Math.Min(best,Clearance[prev+1]+1);
            }
            if(dir<0?i%W>0:i%W<W-1)best=Math.Min(best,Clearance[i+dir]+1);
            Clearance[i]=(byte)best;
        }
    }
}
