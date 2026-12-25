using System.Numerics;
using static System.MathF;
using static StardewPBR.Surface;

namespace StardewPBR;

internal sealed record Frame(int Width, int Height, byte[] Rgb, int[] Owner,
    Sprite[] Sprites, Vector2[] Torches);

// One texel per pixel of source artwork. World y = screen y + elevation.
internal sealed class Scene
{
    public readonly Frame Frame;
    public readonly float[] Height;
    public readonly Vector3[] Normal;
    public readonly Material[] Materials;
    public readonly byte[] Blockers;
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
                default:
                    float fraction = s.Kind==Kind.Grass?.45f:.86f;
                    z=Min(above,s.Height*fraction);
                    nx=u; ny=.72f; nz=1.1f-v;
                    break;
            }
            Normal[i]=Vector3.Normalize(new Vector3(nx+relief*dx,ny+relief*dy,Max(.03f,nz)));
            Height[i]=z;
            if (z<2 || s.Kind is Kind.Leaf or Kind.Torch) continue;
            // Ground footprint derived from the painted columns. Do not turn
            // every transparent pixel of a tree or arch into a solid wall.
            int row = Math.Min(H-1,y+(int)z);
            int depth = s.Kind==Kind.Tree ? 3 : Math.Clamp((int)(z*.18f),1,12);
            for (int j=row; j>=Math.Max(0,row-depth); --j)
            {
                int a = j*W+x;
                if (z > Blockers[a]) { Blockers[a]=(byte)Min(z,255); BlockerOwner[a]=id; }
            }
        }
    }
}
