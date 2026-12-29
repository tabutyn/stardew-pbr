using System.Numerics;

namespace StardewPBR;

// A side course has two different coordinates along its length. Read
// the crest in projected rows, then drop each sample at fixed world Y.
// The clipped ends stay on the projecting rays of the adjoining tiles.
internal sealed class FarmSideMesh : ShoreMesh
{
    internal const int Width=8;
    internal readonly int Left,Top,High,Length,VisiblePanels;

    internal static byte[] Trace(bool east,Func<int,int,uint> ink)
    {
        var line=new byte[16];
        for(int y=0;y<16;y++)
        {
            int u=0;
            for(;u<14;u++)
            {
                uint c=ink(east?15-u:u,y);
                int g=(int)(c>>8&255);
                if(c>>24<128 || g<=(c&255) || g<=(c>>16&255)+8)break;
            }
            line[y]=(byte)Math.Clamp(u,9,14);
        }
        return line;
    }

    internal FarmSideMesh(int left,int top,bool east,int high,int low,List<byte> line)
        :base(0,0,Width,line.Count,low-high)
    {
        (Left,Top,High,Length)=(left,top,high,line.Count);
        int rise=high-low;
        float Rim(int y)
        {
            int At(int i)=>line[Math.Clamp(i,0,Length-1)];
            // Keep the projecting horn on the outer stair cap, even
            // where its brightest part is only one source pixel wide.
            float smooth=(At(y-2)+3*At(y-1)+3*At(y)+At(y+1))/8f;
            return Math.Min(14.4f,smooth+Math.Max(0,Math.Max(At(y-1),At(y))-12)*.6f)-Width;
        }
        Vector3 P(float u,int y,int z)=>new(east?Width-u:u,y,z);
        Vector3 Lip(int y)=>P(Rim(y),y,0);
        // A slight outward batter exposes the stone to the game camera.
        // Both endpoints of each vertical line follow the same contour.
        Vector3 Wall(int y,int z)
        {
            float t=-z/(float)rise;
            // Rounded stone turns out from the turf then seats at the toe.
            float rim=Rim(y),swell=(6.75f-rim)*.085f*4*t*(1-t);
            return P(Math.Min(6.95f,rim+(6.75f-rim)*t+swell),y,z);
        }
        Panel Oriented(Vector3 a,Vector3 b,Vector3 c,Vector3 d)=>
            east?new(b,a,d,c):new(a,b,c,d);
        void Strip(Vector3 a,Vector3 b,Vector3 c,Vector3 d)=>Add(Oriented(a,b,c,d));
        for(int v=0;v<Length;v++)
        {
            int y=v-rise;
            Strip(Wall(y,-rise),P(Width,y,-rise),P(Width,y+1,-rise),Wall(y+1,-rise));
        }
        for(int y=-rise;y<Length;y++)
        {
            Vector3 Upper(int v)=>Wall(v,Math.Min(0,v));
            Vector3 Lower(int v)=>Wall(v,Math.Max(-rise,v-Length));
            Strip(Upper(y),Lower(y),Lower(y+1),Upper(y+1));
        }
        for(int y=0;y<Length;y++)
            Strip(P(0,y,0),Lip(y),Lip(y+1),P(0,y+1,0));
        VisiblePanels=Panels.Count;
        // The southern end disappears behind the next course at the
        // game angle. Finish the drop down to its real toe in orbit.
        for(int y=Length-rise;y<Length;y++)
        {
            AddHidden(Oriented(Wall(y,y-Length),Wall(y,-rise),
                Wall(y+1,-rise),Wall(y+1,y+1-Length)));
            AddHidden(Oriented(Wall(y,-rise),P(Width,y,-rise),P(Width,y+1,-rise),Wall(y+1,-rise)));
        }
    }
}

internal sealed partial class Terrain
{
    internal List<FarmSideMesh> SideRuns {get;private set;}=new();
    bool[]? sideCells;
    internal bool SideCell(int i)=>sideCells!=null && sideCells[i];

    void FitSideRuns(Frame frame,SpriteProfiles art)
    {
        SideRuns=new();
        sideCells=null;
        // Join the whole run before fitting. A repeated tile must not
        // restart its extrusion at each 16-pixel seam.
        var rows=new List<byte>();
        int left=0,top=0,high=0,low=0;
        bool east=false;
        void Finish()
        {
            if(rows.Count==0)return;
            var side=new FarmSideMesh(left,top,east,high,low,rows);
            SideRuns.Add(side);
            sideCells??=new bool[w*h];
            for(int y=0;y<rows.Count;y++)
            for(int x=0;x<FarmSideMesh.Width;x++)
            {
                int i=(top+y)*w+left+x;
                sideCells[i]=true;
                float z=side.Height(x,y)+high;
                bool wall=z>low && z<high;
                if(!wall)SetHilltopCell(left+x,top+y,new(z,z,z,z),false);
                else
                {
                    // Use the mesh intersection for the pick, and its
                    // tangent for lighting. Shadow columns use Floor().
                    var c=side.Sample(x,y);
                    SetRockCourseCell(i,new(c.A+high,c.B+high,c.C+high,c.D+high));
                }
            }
            rows.Clear();
        }
        foreach(var (tx,ty,reverse) in art.FarmSides.OrderBy(s=>s.X).ThenBy(s=>s.Y))
        {
            if(tx<0 || tx+16>w)continue;
            art.FarmSideInk.TryGetValue((tx,ty),out var ink);
            int dx=reverse?-1:1,start=reverse?tx+15:tx;
            int x0=reverse?tx:tx+8;
            for(int y=Math.Max(0,ty);y<Math.Min(h,ty+16);y++)
            {
                int i=y*w+start;
                int outside=(uint)(start+16*dx)<w?16:15;
                int a=elevation[i+8*dx],b=elevation[i+outside*dx];
                if(a-b<24 || a-b>64)continue;
                bool clear=true;
                for(int u=8;u<=outside;u++)
                {
                    int j=i+dx*u;
                    if(IsFace(j) || IsRamp(j) || HasCorners(j) || elevation[j]!=b && elevation[j]!=a ||
                        ProtectedSurface(j%w,y)){clear=false;break;}
                }
                if(!clear)continue;
                if(frame.TurfHeights!=null)a+=GroundTiers.StepHeight;
                if(x0!=left || reverse!=east || a!=high || b!=low || y!=top+rows.Count)Finish();
                if(rows.Count==0)(left,top,east,high,low)=(x0,y,reverse,a,b);
                rows.Add(ink?[y-ty]??11);
            }
        }
        Finish();
    }

    void WriteSideFloor()
    {
        foreach(var side in SideRuns)
        for(int y=side.Level;y<side.Length;y++)
        for(int x=0;x<FarmSideMesh.Width;x++)
        {
            int row=side.Top+side.High+y;
            if((uint)row>=h)continue;
            short z=side.Floor(x,y);
            if(z!=sbyte.MaxValue)floor[row*w+side.Left+x]=(short)(side.High+z);
        }
    }
}
