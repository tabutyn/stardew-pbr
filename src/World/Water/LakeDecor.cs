using System.Numerics;

namespace StardewPBR;

// Back supplies submerged ink. A pad, foam or shadow on a higher layer
// cannot perforate this mask or turn the substrate into a shore.
internal readonly record struct LakeDecor(int X,int Y,bool Upright,uint[] Ink)
{
    internal static bool Frame(int id)=>id is 1322 or 1323 or
        >=1186 and <=1188 or >=1211 and <=1213 or >=1237 and <=1239 or 1263 or 1264;

    internal static LakeDecor Cut(int x,int y,int id,Func<int,uint> pixel)
    {
        bool plant=id is 1322 or 1323;
        var ink=new uint[256];
        for(int i=0;i<256;i++)
        {
            uint c=pixel(i);
            if(c>>24!=255 || WaterSurface.PaintedWater(c))continue;
            // Green blades share a frame with loose gravel.
            if(plant && ((byte)(c>>8)<=(byte)c || (byte)(c>>8)<=(byte)(c>>16)))continue;
            ink[i]=c;
        }
        return new(x,y,plant,ink);
    }
}

internal sealed partial class LakeBed
{
    internal readonly record struct Detail(Vector3 A,Vector3 B,Vector3 C,Vector3 D,uint Ink,int Level);
    internal readonly List<Detail> Details=new();

    void BuildDetails(List<LakeDecor> art,Terrain land)
    {
        if(art.Count==0)return;
        var wood=new Dictionary<int,uint>();
        foreach(var tile in art)
        {
            if(tile.X<0 || tile.Y<0 || tile.X+16>width || tile.Y+16>height)continue;
            if(tile.Upright){Plant(tile,land);continue;}
            for(int i=0;i<256;i++)
                if(tile.Ink[i]!=0)wood[(tile.Y+i/16)*width+tile.X+i%16]=tile.Ink[i];
        }

        // Fit one low, rounded log across all the stamps. Shared corners
        // sample the bed and the silhouette across tile seams.
        var vertices=new Dictionary<(int,int),Vector3>();
        foreach(var (i,ink) in wood)
        {
            int x=i%width,y=i/width,level=land.WaterLevel(x,y);
            if(!land.Visible(i))continue;
            Vector3 Point(int u,int v)
            {
                if(vertices.TryGetValue((u,v),out var p))return p;
                int d=0;
                while(d<5 && Has(u-1-d,v) && Has(u+d,v) && Has(u,v-1-d) && Has(u,v+d))d++;
                float floor=Height(Math.Min(v,height-1)*width+Math.Min(u,width-1));
                float z=float.IsFinite(floor)?Math.Min(level-.6f,floor+.25f+d*.65f):level-.6f;
                return vertices[(u,v)]=new(u,v+level,z);
            }
            Details.Add(new(Point(x,y),Point(x+1,y),Point(x+1,y+1),Point(x,y+1),ink,level));
        }
        bool Has(int x,int y)=>(uint)x<width && (uint)y<height && wood.ContainsKey(y*width+x);
    }

    void Plant(LakeDecor tile,Terrain land)
    {
        int last=Array.FindLastIndex(tile.Ink,c=>c!=0);
        if(last<0)return;
        int root=tile.Y+last/16,level=land.WaterLevel(tile.X,tile.Y);
        for(int u=0;u<16;u++)
        {
            int x=tile.X+u;
            int i=root*width+x;
            if(!float.IsFinite(Height(i)) || !land.Visible(i))continue;
            for(int v=0;v<=last/16;v++)
            {
                uint c=tile.Ink[16*v+u];
                if(c==0)continue;
                Vector3 At(int col,int row)
                {
                    float floor=Height(root*width+Math.Min(col,width-1));
                    if(!float.IsFinite(floor))floor=Height(i);
                    float lift=Math.Clamp(level-floor-.5f,0,12);
                    float t=(last/16+1-row)/16f;
                    return new(col,root+.5f+level,floor+t*lift);
                }
                Details.Add(new(At(x,v),At(x+1,v),At(x+1,v+1),At(x,v+1),c,level));
            }
        }
    }
}
