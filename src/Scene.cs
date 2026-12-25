using System.Numerics;
using static System.MathF;
using static StardewPBR.Surface;

namespace StardewPBR;

internal sealed record Frame(int Width, int Height, byte[] Rgb, int[] Owner,
    Sprite[] Sprites, Vector2[] Torches,Cutout[]? Trees=null);

// The silhouette belongs to the complete sprite, even if an overlapping
// foreground tree hides some of its pixels in the final colour buffer.
internal sealed class Cutout
{
    public readonly int X,Y;
    public readonly int Width,Height;
    readonly byte[] alpha;
    public int Top {get;private set;}
    public Cutout(int x,int y,int width=64,int height=112)
    {
        X=x;Y=y;Width=width;Height=height;
        alpha=new byte[width*height];
    }
    public void Paint(int x,int y)
    {
        int u=x-X+Width/2,v=Y-y-1;
        if((uint)u>=Width || (uint)v>=Height)return;
        alpha[v*Width+u]=1;
        Top=Math.Max(Top,v+1);
    }
    public void Stamp(bool[] mask,int w,int h,bool value)
    {
        for(int v=0;v<Top;v++)
        {
            int y=Y-v-1;
            if((uint)y>=h)continue;
            for(int u=0;u<Width;u++)
            {
                int x=X-Width/2+u;
                if((uint)x<w && alpha[v*Width+u]!=0)mask[y*w+x]=value;
            }
        }
    }

    // The sheet stands in the world X/Z plane. Its horizontal axis stays
    // fixed. Project each row away from the emitter, anchored at the feet.
    // A bounded shear avoids infinite projections above a low point light.
    // Forward mapping stays defined when the whole sheet is edge-on.
    public void Project(float[] buffer,int w,int h,float lightX,float lightY,float altitude,float radius,float softness)
    {
        float dx=X-lightX,dy=Y-lightY,dist=Sqrt(dx*dx+dy*dy);
        if(Top==0 || dist>=radius)return;
        float scale=1/Max(altitude,dist*Max(.65f,Top/82f));
        float sx=dx*scale,sy=dy*scale;
        int samples=Math.Max(1,(int)Ceiling(Max(Abs(sx),Abs(sy))));
        int origin=X-Width/2;
        for(int v=0;v<Top;v++)
        {
            float amount=(.97f-.16f*v/Top);
            float blur=Min(1,softness*v*scale*.33f);
            for(int j=0;j<samples;j++)
            {
                float z=v+(j+.5f)/samples;
                int row=Y+(int)Floor(z*sy);
                if((uint)row>=h)continue;
                int left=origin+(int)Floor(z*sx+.5f);
                int start=Math.Max(0,-left),end=Math.Min(Width,w-left);
                for(int u=start;u<end;u++)
                {
                    if(alpha[v*Width+u]==0)continue;
                    int i=row*w+left+u;
                    buffer[i]=Max(buffer[i],amount);
                    if(blur<=.01f)continue;
                    float edge=amount*blur*.46f;
                    if(left+u>0)buffer[i-1]=Max(buffer[i-1],edge);
                    if(left+u+1<w)buffer[i+1]=Max(buffer[i+1],edge);
                    // At grazing incidence keep contact one source pixel wide.
                    edge*=Min(1,Abs(sy)*3);
                    if(row>0)buffer[i-w]=Max(buffer[i-w],edge);
                    if(row<h-1)buffer[i+w]=Max(buffer[i+w],edge);
                }
            }
        }
    }
}

// One texel per pixel of source artwork. World y = screen y + elevation.
internal sealed class Scene
{
    public readonly Frame Frame;
    public readonly Cutout[] Sheets;
    public readonly bool[] Ground;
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
        Ground=new bool[count];
        var sheets=new Cutout?[frame.Sprites.Length];
        for(int id=0;id<sheets.Length;id++)
        {
            var s=frame.Sprites[id];
            if(s.Width<=0||s.Height<=0||s.Width>128||s.Height>192)continue;
            if(s.Kind is Kind.Prop or Kind.Seedling or Kind.Decor or Kind.Plant or Kind.Mailbox
                or Kind.Animal or Kind.Farmer or Kind.Bush)
                sheets[id]=new Cutout(s.X+s.Width/2,s.Y+s.Height,s.Width,s.Height);
        }
        Sheets=(frame.Trees??Array.Empty<Cutout>()).Concat(sheets.OfType<Cutout>()).ToArray();
        var luma = new float[count];
        var rgb = frame.Rgb;
        for (int i = 0; i < count; ++i)
            luma[i] = (.213f*rgb[3*i] + .715f*rgb[3*i+1] + .072f*rgb[3*i+2]) / 255;

        float Delta(int i, int d) => (uint)(i+d)<count && frame.Owner[i+d]==frame.Owner[i] ? luma[i+d]-luma[i] : 0;
        for (int i = 0; i < count; ++i)
        {
            int x = i % W, y = i / W, id = frame.Owner[i];
            Sprite s = frame.Sprites[id];
            Ground[i]=s.Kind is Kind.Ground or Kind.Paving or Kind.Water or Kind.Leaf or Kind.Grass;
            sheets[id]?.Paint(x,y);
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
            if (z<2 || sheets[id]!=null || s.Kind is Kind.Leaf or Kind.Torch or Kind.Tree) continue;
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
