namespace StardewPBR;

// A shared relief field sampled from the detached rock paint. Texel
// colors affect the rock below the lip and above the toe of a course.
internal sealed class CliffReliefField
{
    readonly int width,height,stride;
    readonly int[] tone,count,vines;
    readonly bool[] paint;

    internal CliffReliefField(int width,int height,Func<int,int,(uint Ink,bool Vine)> read,HashSet<uint> turf)
    {
        this.width=width;
        this.height=height;
        stride=width+1;
        tone=new int[stride*(height+1)];
        count=new int[tone.Length];
        vines=new int[tone.Length];
        paint=new bool[width*height];
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            var (ink,vine)=read(x,y);
            int i=(y+1)*stride+x+1;
            bool opaque=ink>>24>=200;
            paint[y*width+x]=opaque;
            bool solid=opaque && (vine || !turf.Contains(ink));
            int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
            int Sum(int[] table)=>table[i-1]+table[i-stride]-table[i-stride-1];
            count[i]=Sum(count)+(solid?1:0);
            tone[i]=Sum(tone)+(solid?(r+2*g+b)/4:0);
            vines[i]=Sum(vines)+(solid && vine && g>r+12 && g>b+8?1:0);
        }
    }

    internal bool Painted(int x,int y)=>(uint)x<width && (uint)y<height && paint[y*width+x];

    internal bool Stone(int x,int y)
    {
        if((uint)x>=width || (uint)y>=height)return false;
        int i=(y+1)*stride+x+1;
        return count[i]-count[i-1]-count[i-stride]+count[i-stride-1]>0;
    }

    int Area(int[] table,int x,int y,int radius)
    {
        int left=Math.Clamp(x-radius,0,width),right=Math.Clamp(x+radius,0,width);
        int top=Math.Clamp(y-radius,0,height)*stride,bottom=Math.Clamp(y+radius,0,height)*stride;
        return table[bottom+right]-table[bottom+left]-table[top+right]+table[top+left];
    }

    float Mean(int x,int y,int radius)=>
        Area(tone,x,y,radius)/(float)Math.Max(1,Area(count,x,y,radius));

    internal float Crown(int x,int y)=>Area(count,x,y,2)<8?0:(Mean(x,y,2)-Mean(x,y,6))*.09f;

    internal float RoundedDepth(int x,int y)
    {
        int samples=Area(count,x,y,5);
        if(samples==0)return 0;
        float relief=(Mean(x,y,5)-Mean(x,y,12))*.125f;
        return Math.Clamp(relief,-1.4f,3f)*Math.Min(1,samples/50f);
    }

    internal float Depth(int x,int y)
    {
        int near=Area(count,x,y,2);
        if(near==0)return 0;
        // Compare nearby tones rather than treating the painted fade
        // across the entire cliff as a continuous slope.
        float stone=(Mean(x,y,2)-Mean(x,y,6))*.16f+(Mean(x,y,1)-Mean(x,y,3))*.05f;
        float leaves=1.6f*Area(vines,x,y,2)/near;
        return Math.Clamp(stone+leaves,-2.1f,3.8f)*Math.Min(1,near/12f);
    }
}
