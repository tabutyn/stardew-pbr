namespace StardewPBR;

// A farmer can step a single screen pixel between two texels in the
// light field. Move only the silhouette, leaving the light on the dirt
// anchored to the world. Both blend passes use the same coverage.
internal sealed class PixelPatch
{
    public int X,Y,Width,Height;
    public uint[] Scale=Array.Empty<uint>(),Emit=Array.Empty<uint>();
    uint[] floorScale=Array.Empty<uint>(),floorEmit=Array.Empty<uint>();
    bool[] covered=Array.Empty<bool>();
    int stride,rows,dx,dy;
    internal int Dx=>dx;
    internal int Dy=>dy;
    public int Owner {get;private set;}

    // Texel centers are sampled at n+0.5, so the exact half-way case
    // belongs to the texel on the left (offset +2).
    public static int Offset(float position)=>(((int)MathF.Round(position*4)+1)&3)-1;

    public void Begin(View view,Cutout[] actors)
    {
        Owner=Width=Height=0;
        if(actors.Length==0)return;
        // Tools, loose pickups and a passing train can follow the
        // farmer. Keep the correction on the same painted body even
        // when a later sprite has a different pixel phase.
        int index=actors.Length-1;
        for(int i=index;i>=0;i--)
            if(actors[i].IsFarmer){index=i;break;}
        var farmer=actors[index];
        dx=farmer.OffsetX;dy=farmer.OffsetY;
        if((dx|dy)==0)return;
        int left=farmer.X-farmer.Width/2-view.X,top=farmer.Y-farmer.Top-view.Y;
        X=Math.Max(0,left-1);Y=Math.Max(0,top-1);
        stride=Math.Min(view.Width,left+farmer.Width+1)-X;
        rows=Math.Min(view.Height,top+farmer.Top+1)-Y;
        if(stride<=0||rows<=0)return;
        Owner=-1-index;
        int count=stride*rows;
        Width=stride*4;Height=rows*4;
        if(covered.Length<count)
        {
            covered=new bool[count];
            floorScale=new uint[count];floorEmit=new uint[count];
            Scale=new uint[count*16];Emit=new uint[count*16];
        }
        else Array.Clear(covered,0,count);
    }
    public void Remember(int x,int y,uint scale,uint emit)
    {
        int k=(y-Y)*stride+x-X;
        covered[k]=true;floorScale[k]=scale;floorEmit[k]=emit;
    }
    public void Resolve(LightWindow field)
    {
        if(Owner==0)return;
        int pitch=field.View.Width;
        for(int y=0;y<Height;y++)
        for(int x=0;x<Width;x++)
        {
            int u=(x-dx)>>2,v=(y-dy)>>2,j=y*Width+x;
            int local=(y>>2)*stride+(x>>2);
            if((uint)u<stride && (uint)v<rows && covered[v*stride+u])
            {
                int k=(Y+v)*pitch+X+u;
                Scale[j]=field.Scale[k];Emit[j]=field.Emit[k];
            }
            else if(covered[local])
            {
                Scale[j]=floorScale[local];Emit[j]=floorEmit[local];
            }
            else
            {
                int k=(Y+(y>>2))*pitch+X+(x>>2);
                Scale[j]=field.Scale[k];Emit[j]=field.Emit[k];
            }
        }
        // Identity multiply and zero add. The patch replaces both passes.
        for(int y=Y;y<Y+rows;y++)
        {
            Array.Clear(field.Scale,y*pitch+X,stride);
            Array.Fill(field.Emit,0xff000000u,y*pitch+X,stride);
        }
    }
}
