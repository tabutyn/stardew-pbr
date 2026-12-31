namespace StardewPBR;

// The two jambs and the overlaid lintel are one native arch. Their
// surrounding rows vary by location, so take the depth from the map.
internal sealed class CliffMouth
{
    internal const int Width=48,Length=64,Recess=12;
    internal readonly int Left,Bottom;
    internal readonly bool Isolated;
    readonly byte[] stone;
    readonly float[] recess=new float[(Width+1)*(Length+1)];

    internal CliffMouth(int left,int bottom,Func<int,int,int,uint> ink,bool isolated=false)
    {
        Left=left;
        Bottom=bottom;
        Isolated=isolated;
        stone=ReadStone(ink);
        const int bevel=4;
        for(int y=17;y<Length;y++)
        for(int x=1;x<Width;x++)
        {
            if(!Opening(x-1,y-1) || !Opening(x,y-1) || !Opening(x-1,y) || !Opening(x,y))continue;
            float d=bevel;
            for(int v=y-bevel;v<y+bevel;v++)
            for(int u=x-bevel;u<x+bevel;u++)
            {
                if(Opening(u,v))continue;
                int dx=Math.Max(0,Math.Max(u-x,x-u-1)),dy=Math.Max(0,Math.Max(v-y,y-v-1));
                d=Math.Min(d,MathF.Sqrt(dx*dx+dy*dy));
            }
            float t=d/bevel;
            recess[y*(Width+1)+x]=Recess*t*t*(3-2*t);
        }
    }

    static readonly int[] frames={1658,1659,1660,1683,-1,1685,1708,-1,1710};

    static byte[] ReadStone(Func<int,int,int,uint> ink)
    {
        var mask=new byte[Width*Length];
        for(int y=16;y<Length;y++)
        for(int x=0;x<Width;x++)
        {
            int id=frames[(y/16-1)*3+x/16];
            if(id<0)continue;
            uint color=ink(id,x%16,y%16);
            if(color>>24<(y>=48?200:128))continue;
            mask[y*Width+x]=(byte)Math.Clamp(((color&255)+2*(color>>8&255)+(color>>16&255))/4,1,254);
        }
        // Only the actual, connected opening in the middle of the
        // stamp owns tunnel depth. Transparent gaps at the toes do not.
        for(int y=16;y<Length;y++)
        {
            int i=y*Width+Width/2;
            if(mask[i]!=0)continue;
            int west=i,east=i;
            while(west>y*Width && mask[west]==0)west--;
            while(east<(y+1)*Width-1 && mask[east]==0)east++;
            if(mask[west]==0 || mask[east]==0)continue;
            for(int x=west+1;x<east;x++)mask[x]=255;
        }
        return mask;
    }

    byte Sample(int x,int y)=>(uint)x<Width && (uint)y<Length?stone[y*Width+x]:(byte)0;
    internal bool Opening(int x,int y)=>Sample(x,y)==255;
    internal float Depth(int x,int y)=>(uint)y<=Length?recess[y*(Width+1)+x]:0;

    internal float Toe()
    {
        float total=0;
        int columns=0;
        for(int x=0;x<Width;x++)
        {
            if(Sample(x,46) is 0 or 255)continue;
            int row=47;
            while(row<Length && Sample(x,row) is not (0 or 255))row++;
            if(row<51)continue;
            total+=row;
            columns++;
        }
        return columns>0?total/columns:Length-4;
    }

    internal float Relief(int x,int y)
    {
        float sum=0,weights=0;
        for(int dy=-2;dy<=2;dy++)
        for(int dx=-2;dx<=2;dx++)
        {
            int value=Sample(x+dx,y+dy);
            if(value is 0 or 255)continue;
            int weight=3-Math.Max(Math.Abs(dx),Math.Abs(dy));
            sum+=weight*value;
            weights+=weight;
        }
        if(weights==0 || Opening(x,y))return 0;
        // Give each jamb its own rounded crown, with valleys where the
        // painted mortar is dark. Do not blur across the open passage.
        float local=sum/weights;
        float ridge=0;
        for(int v=-1;v<=0;v++)
        for(int u=-1;u<=0;u++)
        {
            int tone=Sample(x+u,y+v);
            if(tone is >0 and <255)ridge+=(tone-local)*.25f;
        }
        float baseDepth=Math.Clamp((local-108)/29f,-1.5f,2.25f);
        // Keep uniform stone and the underside of the lintel on the
        // registered plane so the clearance volume remains unchanged.
        float shape=Math.Clamp((y-26)/6f,0,1);
        return Math.Clamp(baseDepth+shape*((local-120)/26f+ridge/22f),-2.5f,4.5f);
    }
}
