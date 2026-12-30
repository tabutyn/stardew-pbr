using System.Numerics;

namespace StardewPBR;

// Straight shoreline courses from the Riverland farm's outdoor atlas.
internal static class ReviewRiver
{
    internal const int WaterLevel=Terrain.FarmWater;
    internal const int Left=3;
    internal const int NorthFace=184;
    internal const int AtlasColumns=25;
    internal const int ArtSize=16;

    // A connected surface around the pool. The two rims have independent XY
    // coordinates. A longer run of rock pushes the toe into the channel
    // while both the sand and the water stay on their respective planes.
    internal sealed class Basin : ShoreMesh
    {
        internal const int Start=Left*ArtSize;
        internal readonly int North,South,End;
        internal Basin(int width,int north,int south,Func<int,uint[]> tileInk)
            : base(Start,north,width-Start*2,south-north,WaterLevel,blend:true)
        {
            North=north;
            South=south;
            End=width-Start;
            // Batch the same tile shapes as the normal map for the long
            // demonstration channel. Keep common vertices in map space
            // so that a cropped camera does not introduce a new end cap.
            int cols=width/16,first=north/16,last=south/16;
            var shapes=new Dictionary<(int,Dry),ShoreTile>();
            bool DryAt(int x,int y)=>!Wet(x,y,cols,first,last);
            for(int y=first;y<last;y++)
            for(int x=Left;x<cols-Left;x++)
            {
                int id=Art(x,y,cols,first,last).Bank;
                var mask=ShoreTile.Neighbours(x,y,DryAt);
                if(!shapes.TryGetValue((id,mask),out var mesh))
                    shapes[(id,mask)]=mesh=new(mask,WaterLevel,id<0?null:tileInk(id),id);
                var offset=new Vector3(x*16,y*16,0);
                foreach(var p in mesh.Panels)
                    Add(new(p.A+offset,p.B+offset,p.C+offset,p.D+offset));
            }
        }
    }

    internal readonly record struct Tile(int Back,int Bank,int Wave=-1);

    internal static bool Wet(int x,int y,int width,int top,int bottom)=>
        x>=Left && x<width-Left && y>=top && y<bottom;

    internal static Tile Art(int x,int y,int width,int top,int bottom)
    {
        bool west=x==Left,east=x==width-Left-1;
        if(!Wet(x,y,width,top,bottom))
        {
            // Riverland's dry dirt carries the sand color up to the lip.
            bool approach=x>=Left-1 && x<=width-Left &&
                (y==top-1 || y==bottom);
            return new(approach?587:175,-1);
        }
        if(y==top)
        {
            if(west)return new(1243,183,1182);
            if(east)return new(1245,185,1184);
            return x%4<2?new(1244,NorthFace,1183):new(1244,211,1210);
        }
        // These two turns start with the six-pixel edge of the side
        // tiles. The isolated 212/213 caps leave a notch at this seam.
        if(y==bottom-1)return new(1246,west?258:east?260:259);
        if(west)return new(1246,233,1232);
        if(east)return new(1246,235,1290);
        return new(1246,-1);
    }

    // Count the horizontal sand rows from the top of the authored tile.
    // The alternate frames change the water foam underneath this edge.
    static readonly byte[] westCap={16,16,15,14,12,11,10,9,8,7,6,5,4,4,3,3};
    internal static bool NorthBank(int tile)=>tile is 183 or NorthFace or 185 or 211;
    internal static int CapRows(int tile,int column)=>tile switch
    {
        183=>westCap[column],
        185=>westCap[ArtSize-1-column],
        NorthFace or 211=>3,
        _=>0
    };
    internal static bool NorthCap(int tile,int x,int y)=>y%ArtSize<CapRows(tile,x%ArtSize);
}
