namespace StardewPBR;

// Ground art is flat. Each tile stores a premultiplied swatch, shared by
// plots with the same native dirt, moisture and fertilizer frames.
internal sealed class SoilPaint
{
    readonly int columns,rows;
    readonly uint[]?[] tiles;
    internal SoilPaint(int width,int height)
    {
        columns=(width+15)/16;
        rows=(height+15)/16;
        tiles=new uint[columns*rows][];
    }

    // A survey may still be sampling the last frame on another thread.
    // Copy the references only once, at the first actual edit in a batch.
    SoilPaint(SoilPaint old)
    {
        columns=old.columns;
        rows=old.rows;
        tiles=(uint[]?[])old.tiles.Clone();
    }

    internal static void Edit(ref SoilPaint next,SoilPaint published,int x,int y,uint[]? swatch)
    {
        if((uint)x>=next.columns || (uint)y>=next.rows)return;
        int i=y*next.columns+x;
        if(ReferenceEquals(next.tiles[i],swatch))return;
        if(ReferenceEquals(next,published))next=new(published);
        next.tiles[i]=swatch;
    }

    // Only on a fresh, unpublished contact layer. The next frame may
    // still be reading the previous layer from a survey worker.
    internal void Stamp(int x,int y,uint ink)
    {
        if((uint)(x>>4)>=columns || (uint)(y>>4)>=rows)return;
        var tile=tiles[(y>>4)*columns+(x>>4)]??=new uint[256];
        int i=(y&15)*16+(x&15);
        tile[i]=Over(ink,tile[i]);
    }

    internal static uint Over(uint ink,uint below)
    {
        uint weight=255-(ink>>24);
        if(weight==0)return ink;
        if(weight==255)return below;
        uint result=0;
        for(int i=0;i<32;i+=8)
            result|=Math.Min(255u,((ink>>i)&255)+(((below>>i)&255)*weight+127)/255)<<i;
        return result;
    }

    public uint Sample(int x,int y,uint ground)
    {
        if((uint)(x>>4)>=columns || (uint)(y>>4)>=rows)return ground;
        var plot=tiles[(y>>4)*columns+(x>>4)];
        return plot==null?ground:Over(plot[(y&15)*16+(x&15)],ground);
    }
}
