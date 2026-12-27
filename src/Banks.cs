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
    // A dry lip can hide the upper end of the physical wall at the
    // original pitch. Keep that extension for the rotated views.
    readonly Dictionary<int,float> shoreWallCaps=new();
    internal bool ShoreWallCap(int i,out float top)=>shoreWallCaps.TryGetValue(i,out top);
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
                py+Shore(j).Top==y+Shore(i).Top?Luma(j):Luma(i);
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

    // Each projected row on a vertical bank changes Z by one, keeping
    // world Y constant. The review channel has a full tile of bank art.
    void BuildPlumbBanks(Frame frame,MapRegion[]? graded)
    {
        bool allPlumb=frame.PlumbBanks,reviewChannel=frame.ReviewChannel;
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
            if(!Wet(i) || !Default(i) || Plank(i))continue;
            if(face[i]==14)continue;
            bool native=NativeCrest(x,y);
            if(!allPlumb && !native)continue;
            elevation[i]=(short)level;
            if(y==0 || Wet(i-w) || Graded(x,y))continue;
            int above=i-w;
            if(face[above]!=0 || elevation[above]!=0)continue;
            int toe=WaterToe(x,y,y-level);
            int top=toe+level-y;
            for(int row=y;row<toe && row<h;row++)
            {
                int j=row*w+x;
                if(!Wet(j) || !Default(j) || face[j]!=0 || Graded(x,row))break;
                float z=top-(row-y);
                var cell=new BankCell(z,z,z-1,z-1);
                face[j]=14;
                banks.Add(j,cell);
                if(native || top!=0)nativeRisers.Add(j);
                elevation[j]=(short)MathF.Floor(cell.Center);
                if(row==y && top<0)shoreWallCaps.Add(j,0);
            }
        }

        int WaterToe(int x,int crest,int predicted)
        {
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

    // Only wet/dry boundaries seed the distance field. Ignore floating
    // decorations and bridge planks when finding the underlying shore.
    void BuildBanks(Frame f)
    {
        if(WaterPixels.Count==0)return;
        var authored=f.ElevationEdits?.Surfaces?.PondBanks;
        bool EditedShore(int x,int y)=>authored?.Any(r=>r.Contains(f.Area.X+x,f.Area.Y+y))==true;
        if(f.PlumbBanks || tiles.Any(tile=>tile.NorthBank!=0))
            BuildPlumbBanks(f,authored);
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
