namespace StardewPBR;

// One plan per detached capture. Keep the global graph until the worker
// knows the calibration, without retaining xTile or any game objects.
internal sealed class TerrainPlan
{
    readonly TileInfo[] tiles;
    readonly int width;
    internal TileInfo At(int k)=>tiles[k];
    internal TileInfo? At(int x,int y)=>
        (uint)x<width && (uint)y<tiles.Length/width?tiles[y*width+x]:null;
    internal readonly bool HasCliff,Mixed;
    TerrainPlan(TileInfo[] tiles,int width)
    {
        this.tiles=tiles;
        this.width=width;
        HasCliff=tiles.Any(t=>t.Cliff!=null || t.IslandSoutheastCliff);
        Mixed=tiles.Any(Terrain.SiteOwned);
    }

    internal static TileInfo[] Crop(TileInfo[] tiles,int width,int x,int y,int w,int h)
    {
        if(width==w && tiles.Length==w*h)return tiles;
        var plan=new TerrainPlan(tiles,width);
        var crop=new TileInfo[w*h];
        for(int row=0;row<h;row++)
            Array.Copy(tiles,(row+y)*width+x,crop,row*w,w);
        for(int i=0;i<crop.Length;i++)crop[i]=crop[i] with {Plan=plan};
        return crop;
    }

    // Replay native sockets below a cut in map order. Carry their datum
    // into the visible rows, stopping at water and explicit landings.
    internal void Seed(MapWindow area,int w,int h,int rise,WorldBuilder.Grid<short> elevation)
    {
        int end=(area.Y+h)/16;
        if(end>=tiles.Length/width)return;
        for(int x=0;x<w;x+=16)
        {
            int col=(area.X+x)/16,level=0,top=tiles.Length/width*16;
            for(int y=tiles.Length/width-1;y>=end;y--)
            {
                var t=tiles[y*width+col];
                if(t.Water || t.SurfaceZ.HasValue || t.Material==Kind.Ridge)
                    level=Math.Max(0,(int)(t.SurfaceZ??0));
                if(t.NativeWalk is short landing)level=landing;
                // A side return describes the exposed edge of its neighbour.
                // It cannot support an independent course above the cut.
                if(t.CliffFoot is 0 or 365 or 366 or 369 or 370)continue;
                level=Math.Min(240,level+rise);
                top=y*16;
            }
            if(level==0 || top==tiles.Length/width*16)continue;
            for(int y=h-1;y>=0;y--)
            {
                var t=tiles[(area.Y+y)/16*width+col];
                if(t.Water || t.SurfaceZ.HasValue || t.Material==Kind.Ridge ||
                    t.NativeWalk is short z && z!=level)break;
                for(int a=x;a<Math.Min(x+16,w);a++)elevation[y*w+a]=(short)level;
                if(t.CliffFoot!=0 && y%16==0)break;
            }
        }
    }

    // A visible landing may belong to a stair whose last boards or
    // cheek feet are outside the capture. Match on the native grid.
    internal IEnumerable<(int Left,int Right,int Top)> CutFlights(MapWindow a,int w,int h)
    {
        int end=(a.Y+h)/16;
        for(int r=Math.Max(4,end-2);r<tiles.Length/width-1;r++)
        for(int c=a.X/16;c<(a.X+w)/16;c++)
        {
            if(!WalkLevels.TryForward(tiles,width,r*width+c,out var flight) ||
                r<end-1 && Math.Max(flight.LeftFoot,flight.RightFoot)<end)continue;
            int top=flight.CapRow*16+flight.TopInset-a.Y;
            int l=c*16-a.X,b=(flight.Last%width+1)*16-a.X;
            if(l<=0 || b>=w || top<=0)continue;
            bool clear=true;
            for(int row=end;row<flight.CapRow && clear;row++)
            for(int col=c;col<=flight.Last%width;col++)
                if(tiles[row*width+col] is not {Water:false,Deck:false,SurfaceZ:null,CliffFoot:0,
                    Material:null or Kind.Ground or Kind.Paving}){clear=false;break;}
            if(clear)yield return (l,b,Math.Min(h,top));
        }
    }

    internal short[]? Walk(MapWindow area,int columns,int length,int rise)
    {
        var levels=WalkLevels.Solve(tiles,width,rise);
        if(levels==null)return null;
        var result=new short[length];
        for(int i=0;i<length;i+=columns)
            Array.Copy(levels,(i/columns+area.Y/16)*width+area.X/16,result,i,columns);
        return result;
    }
}
