using System.Numerics;

namespace StardewPBR;

internal sealed partial class Terrain
{
    // Four shared corners in the projected grid, clockwise from northwest.
    // A projected row v corresponds to world Y = v + Z.
    internal readonly record struct BankCell(float A,float B,float C,float D)
    {
        public float Top=>(A+B)*.5f;
        public float Bottom=>(C+D)*.5f;
        public float Center=>(A+C)*.5f;
        public Vector3 Normal
        {
            get
            {
                float dx=(B+C-A-D)*.5f,dy=Bottom-Top;
                return Vector3.Normalize(new Vector3(-dx,-dy,1+dy));
            }
        }
    }
    readonly Dictionary<int,BankCell> banks=new();
    internal bool Bank(int i)=>face[i]==14;
    internal BankCell Shore(int i)=>banks[i];

    readonly HashSet<int> nativeRisers=new();
    internal bool NativeRiser(int i)=>nativeRisers.Contains(i);
    internal bool NativeCap(int x,int y)=>ReviewRiver.NorthCap(Tile(x,y).NorthBank,x,y);
    bool NativeCrest(int x,int y)
    {
        int rows=ReviewRiver.CapRows(Tile(x,y).NorthBank,x%16);
        return rows!=0 && y%16==rows || y%16==0 && y>0 &&
            ReviewRiver.CapRows(Tile(x,y-1).NorthBank,x%16)==16;
    }

    Vector3 BankNormal(Scene scene,int i,int x,int y,Vector3 normal)
    {
        if(!NativeRiser(i) || Tile(x,y).NorthBank==0)return normal;
        float Luma(int j)
        {
            uint ink=scene.ShoreLayers?.At(j).Rock??0;
            if(ink==0)ink=OrbitArt.Rgb(scene.Frame,j);
            return (.213f*(byte)ink+.715f*(byte)(ink>>8)+.072f*(byte)(ink>>16))/255f;
        }
        float Paint(int px,int py)
        {
            int j=py*w+px;
            return (uint)px<w && (uint)py<h && Tile(px,py).NorthBank!=0 &&
                NativeRiser(j) && scene.Frame.Owner[i]==scene.Frame.Owner[j] &&
                Math.Abs(py+Shore(j).Center-y-Shore(i).Center)<=1.5f?Luma(j):Luma(i);
        }
        float dx=Paint(x-1,y)-Paint(x+1,y);
        float dz=Paint(x,y+1)-Paint(x,y-1);
        return Vector3.Normalize(normal+.25f*new Vector3(dx,0,dz));
    }

    // Distance to the waterline in world XY, with a rise of four for
    // every five pixels inland. Eliminate the unknown world Y from
    // dx²+(dy+rise)²=(1.25*rise)². Precompute the bounded footprint once.
    static readonly (int X,int Y,float Z)[] kernel=BuildKernel(1.25f);
    static readonly (int X,int Y,float Z)[] gentleKernel=BuildKernel(2.5f);
    static (int,int,float)[] BuildKernel(float run)
    {
        float c=run*run-1;
        int reach=(int)MathF.Ceiling(-DefaultWater*run);
        var result=new List<(int,int,float)>();
        for(int y=-reach+DefaultWater;y<=reach+DefaultWater;y++)
        for(int x=-reach;x<=reach;x++)
        {
            float rise=(y+MathF.Sqrt(y*y+c*(x*x+y*y)))/c;
            if(rise < -DefaultWater)result.Add((x,y,DefaultWater+rise));
        }
        return result.ToArray();
    }

    // Keep the upper landing and the water datum fixed. Each column
    // joins the crest and the last rock pixel, so the projected height
    // determines its actual horizontal run. Short courses can ease
    // down from the landing so the rock never leans out over the water.
    void BuildShoreCourses(Frame frame,MapRegion[]? graded)
    {
        bool allBanks=frame.PlumbBanks,reviewChannel=frame.ReviewChannel;
        var window=frame.Area;
        bool Graded(int x,int y)=>graded?.Any(r=>r.Contains(window.X+x,window.Y+y))==true;
        bool Wet(int i)=>distance[i]!=0 && Tile(i%w,i/w).Water;
        int level=reviewChannel?ReviewRiver.WaterLevel:DefaultWater;
        bool Default(int i)=>Tile(i%w,i/w) is {SurfaceZ:null} tile &&
            (reviewChannel
                ?tile.WaterZ==level && tile.Material==Kind.Water
                :tile.WaterZ==null && tile.Material==null);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(!Wet(i) || !Default(i) || Plank(i) || Bank(i))continue;
            bool native=NativeCrest(x,y);
            if(!allBanks && !native)continue;
            elevation[i]=(short)level;
            if(y==0 || Wet(i-w) || Graded(x,y))continue;
            int above=i-w;
            if(face[above]!=0 || elevation[above]!=0)continue;
            int toe=WaterToe(x,y,y-level,native);
            // An authored grade or obstruction can stop the wall. A
            // cropped capture clips the strip without changing its pitch.
            int end=y;
            while(end<Math.Min(toe,h))
            {
                int j=end*w+x;
                if(!Wet(j) || !Default(j) || face[j]!=0 || Graded(x,end))break;
                end++;
            }
            if(end==y)continue;
            int seam=end==h?toe:end,len=seam-y;
            bool fitted=frame.ShoreReference!=null || native && frame.World.ShoreToes.Count!=0;
            float crest=fitted?Math.Min(0,level+.78f*len):0;
            if(crest<0)
            {
                // The short, painted corner cannot take the whole
                // rise. Ease its lip into the walkable ground above.
                int first=y;
                while(first>Math.Max(0,y-8))
                {
                    int j=(first-1)*w+x;
                    var tile=Tile(x,first-1);
                    if(face[j]!=0 || elevation[j]!=0 || Wet(j) || tile.Deck ||
                        tile.SurfaceZ.HasValue || Graded(x,first-1))break;
                    first--;
                }
                float Approach(int edge)
                {
                    float u=(edge-first)/(float)(y-first);
                    return crest*u*u*(3-2*u);
                }
                for(int row=first;row<y;row++)
                {
                    float a=Approach(row),b=Approach(row+1);
                    SetHilltopCell(x,row,new(a,a,b,b),false);
                }
            }
            float Height(int edge)
            {
                if(edge==seam)return level;
                float t=(edge-y)/(float)len;
                return crest+(level-crest)*(fitted?t*(.84f+.16f*t):t);
            }
            for(int row=y;row<end;row++)
            {
                int j=row*w+x;
                float top=Height(row),bottom=Height(row+1);
                var cell=new BankCell(top,top,bottom,bottom);
                face[j]=14;
                banks.Add(j,cell);
                if(native || fitted)nativeRisers.Add(j);
                elevation[j]=(short)MathF.Floor(cell.Center);
            }
        }

        int WaterToe(int x,int crest,int predicted,bool native)
        {
            // Read the authored rock itself when the map identifies a
            // mixed bank tile. The changing foam does not move the mesh.
            int tile=(crest-1)/16*columns+x/16;
            if(native && frame.World.ShoreToes.TryGetValue(tile,out var toe))
                return Math.Max(crest+1,(crest-1)/16*16+toe[x%16]);
            var ink=frame.ShoreReference;
            if(ink==null)return predicted;
            // Require a run of open water connected to the basin. The
            // isolated blue-grey foam in the atlas is not a waterline.
            const int run=3;
            for(int y=Math.Max(crest+1,predicted-6);y<predicted && y+run<=h;y++)
            {
                bool SameWater(int row)
                {
                    int i=row*w+x;
                    return Wet(i) && Default(i) && !Plank(i) && face[i]==0 &&
                        ink[i]==WaterSurface.Bed.Lake &&
                        frame.Sprites[frame.Owner[i]].Kind==Kind.Water &&
                        WaterSurface.PaintedWater(OrbitArt.Rgb(frame,i));
                }
                if(SameWater(y) && SameWater(y+1) && SameWater(y+2))return y;
            }
            return predicted;
        }
    }

    void BuildReviewBasin(Frame frame,ReviewRiver.Basin basin)
    {
        // The art can cross this edge, but every quad must use the same
        // four heights as its neighbors. The opacity of individual foam
        // and sand pixels does not decide where the physical bank turns.
        var area=frame.Area;
        int top=Math.Max(0,basin.North-area.Y),bottom=Math.Min(h,basin.South-area.Y);
        for(int y=top;y<bottom;y++)
        for(int x=0;x<w;x++)
        {
            if(!Tile(x,y).Water)continue;
            int i=y*w+x;
            int u=x+area.X,v=y+area.Y;
            var cell=new BankCell(basin.Height(u,v),basin.Height(u+1,v),
                basin.Height(u+1,v+1),basin.Height(u,v+1));
            bool submerged=cell.Center<0;
            distance[i]=submerged?byte.MaxValue:(byte)0;
            elevation[i]=(short)MathF.Floor(cell.Center);
            if(cell.A==cell.B && cell.B==cell.C && cell.C==cell.D)continue;
            face[i]=14;
            banks.Add(i,cell);
        }
    }

    // Only wet/dry boundaries seed the distance field. Ignore floating
    // decorations and bridge planks when finding the underlying shore.
    void BuildBanks(Frame f)
    {
        if(f.World.ReviewBasin is { } basin)
        {
            BuildReviewBasin(f,basin);
            return;
        }
        if(WaterPixels.Count==0)return;
        var authored=f.ElevationEdits?.Surfaces?.PondBanks;
        bool EditedShore(int x,int y)=>authored?.Any(r=>r.Contains(f.Area.X+x,f.Area.Y+y))==true;
        if(f.PlumbBanks || tiles.Any(tile=>tile.NorthBank!=0))
            BuildShoreCourses(f,authored);
        if(f.PlumbBanks && authored is not {Length:>0})return;
        int stride=w+1;
        var vertices=new Dictionary<int,float>();
        bool Wet(int i)=>distance[i]!=0 && Tile(i%w,i/w).Water;
        bool Default(int i)=>Tile(i%w,i/w) is {WaterZ:null,SurfaceZ:null,Material:null};
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(!Wet(i) || !Default(i) || Bank(i) || f.PlumbBanks && !EditedShore(x,y))continue;
            if(!Plank(i))elevation[i]=DefaultWater;
            if((x==0 || Wet(i-1)) && (x==w-1 || Wet(i+1)) &&
               (y==0 || Wet(i-w)) && (y==h-1 || Wet(i+w)))continue;
            for(int v=y;v<=y+1;v++)
            for(int u=x;u<=x+1;u++)
            {
                if(vertices.GetValueOrDefault(v*stride+u)==DefaultWater)continue;
                foreach(var (dx,dy,z) in f.PlumbBanks?gentleKernel:kernel)
                {
                    int px=u+dx,py=v+dy;
                    if((uint)px>w || (uint)py>h)continue;
                    int j=py*stride+px;
                    if(vertices.GetValueOrDefault(j)>z)vertices[j]=z;
                }
            }
        }
        bool Eligible(int i)=>face[i]==0 && elevation[i]==0 && Default(i) && !Wet(i) &&
            (EditedShore(i%w,i/w) || !f.PlumbBanks && !NativeCap(i%w,i/w)) &&
            f.Sprites[f.Owner[i]].Kind is not (Kind.Ridge or Kind.Ledge or Kind.DiagonalRidge);
        // Keep the distance field continuous at a cliff or landing. A
        // zero-height corner override can pull a shared water edge out
        // of the lake or reverse the next row in world space.
        foreach(int j in vertices.Keys)
        {
            int x=j%stride,y=j/stride;
            for(int b=Math.Max(0,y-1);b<=Math.Min(h-1,y);b++)
            for(int a=Math.Max(0,x-1);a<=Math.Min(w-1,x);a++)
            {
                int i=b*w+a,k=b*stride+a;
                if(!Eligible(i))continue;
                var cell=new BankCell(vertices.GetValueOrDefault(k),vertices.GetValueOrDefault(k+1),
                    vertices.GetValueOrDefault(k+stride+1),vertices.GetValueOrDefault(k+stride));
                if(cell==default)continue;
                face[i]=14;
                banks.Add(i,cell);
                elevation[i]=(short)MathF.Floor(cell.Center);
            }
        }
    }
}
