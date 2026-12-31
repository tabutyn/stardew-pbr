namespace StardewPBR;

// Stardew already reads each chunk into a managed array before writing a
// screenshot. Accept only complete, left-to-right rows in our own capture.
// Unexpected layouts leave the original in-memory PNG path available.
internal sealed class MapReadback<T> where T:struct
{
    readonly int width,height;
    int nextX,nextY,rowHeight;
    bool failed;
    public T[] Pixels {get;}
    public bool Complete=>!failed && nextX==0 && nextY==height;

    public MapReadback(int width,int height)
    {
        this.width=width;
        this.height=height;
        Pixels=new T[checked(width*height)];
    }

    public void Copy(int x,int y,int w,int h,ReadOnlySpan<T> pixels)
    {
        if(failed)return;
        if(x!=nextX || y!=nextY || w<=0 || h<=0 || w>width-x || h>height-y ||
            pixels.Length!=w*h || (x!=0 && rowHeight!=h))
        {
            failed=true;
            return;
        }
        if(x==0)rowHeight=h;
        for(int row=0;row<h;row++)
            pixels.Slice(row*w,w).CopyTo(Pixels.AsSpan((y+row)*width+x,w));
        nextX+=w;
        if(nextX==width)
        {
            nextX=0;
            nextY+=h;
        }
    }
}
