using System.Numerics;

namespace StardewPBR;

// The visible surface is in artwork coordinates. The hole in the ground is
// in world coordinates. They differ by the drop along Y (screen Y = Y - Z).
internal sealed class Shoreline
{
    public const int Drop=8;
    public readonly bool[] Basin;
    public readonly List<(int X,int Y,int End)> Spans=new();
    public readonly List<(int X,int Y,int DX,int DY)> Walls=new();
    public static readonly Vector3 WaterColor=new(46,88,110);

    public Shoreline(Scene s)
    {
        int w=s.W,h=s.H;
        var f=s.Frame;
        Basin=new bool[w*h];
        // Captures with map metadata have one elevation solver for banks,
        // water and decks. The silhouette fallback is for untagged frames.
        if(s.Terrain!=null)return;
        if(!f.Sprites.Any(sprite=>sprite.Kind==Kind.Water))return;
        var wet=new bool[w*h];
        for(int i=0;i<wet.Length;i++)
        {
            var kind=f.Sprites[f.Owner[i]].Kind;
            wet[i]=kind==Kind.Water;
        }
        // A lily pad, a bright ripple or a small stone inside a water tile
        // should not turn into a separate island with its own bank.
        void Close(int start,int stride,int length)
        {
            int last=-1;
            for(int j=0;j<length;j++)
            {
                if(!wet[start+j*stride])continue;
                if(last>=0 && j-last<=17)
                    for(int k=last+1;k<j;k++)
                    {
                        int i=start+k*stride;
                        if(!s.Ground[i])wet[i]=true;
                    }
                last=j;
            }
        }
        for(int y=0;y<h;y++)Close(y*w,1,w);
        for(int x=0;x<w;x++)Close(x,w,h);
        for(int x=0;x<w;x++)
        for(int y=0;y<h;)
        {
            if(!wet[y*w+x]){y++;continue;}
            int first=y;
            while(y<h && wet[y*w+x])y++;
            int lip=Math.Max(0,first-Drop);
            // The near bank hides the last eight pixels of the water plane.
            for(int row=lip;row<y;row++)Basin[row*w+x]=true;
            for(int row=lip;row<y;row++)
            {
                int i=row*w+x;
                if(!s.Ground[i])continue;
                s.Ground[i]=false;
                if(row<first)
                {
                    s.Height[i]=first-Drop-row-.5f;
                    s.SurfaceNormal[i]=Vector3.UnitY;
                    var detail=s.Normal[i];
                    s.Normal[i]=Vector3.Normalize(new(detail.X*.38f,1,-detail.Y*.38f));
                    s.Materials[i]=new Material(0,.84f);
                }
                else
                {
                    s.Height[i]=-Drop;
                    s.SurfaceNormal[i]=Vector3.UnitZ;
                    s.Materials[i]=new Material(0,.17f);
                }
            }
        }
        // Contours belong to the basin even when viewed from the opposite
        // bank. Only the water under the artwork is hidden by foreground art.
        for(int y=0;y<h;y++)
        for(int x=0;x<w;)
        {
            if(!Basin[y*w+x]){x++;continue;}
            int left=x;
            while(x<w && Basin[y*w+x])
            {
                int i=y*w+x;
                if(y>0 && !Basin[i-w])Walls.Add((x,y,1,0));
                if(y<h-1 && !Basin[i+w])Walls.Add((x+1,y+1,-1,0));
                x++;
            }
            Spans.Add((left,y,x));
            if(left>0)Walls.Add((left,y+1,0,-1));
            if(x<w)Walls.Add((x,y,0,1));
        }
    }
}
