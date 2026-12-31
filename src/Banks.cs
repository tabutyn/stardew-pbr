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
    // A terrace translates both world Y and Z by the same amount.
    // Keep the shared shore mesh and its local water depth unchanged.
    short[]? shoreLevels;
    internal int ShoreLevel(int x,int y)=>shoreLevels?[y/16*columns+x/16]??0;
    internal int WaterLevel(int x,int y)=>Tile(x,y).WaterZ??(inlandWater+ShoreLevel(x,y));

    // A near bank hides up to one water depth of the bed in the
    // original view. Start each lowered tile with its local bed so a
    // gap in the projected samples cannot cast a shadow up to level 3.
    // Actual slopes, landings and exposed water overwrite this first pass.
    void FillLowerBeds(int first,int end)
    {
        if(shoreLevels==null)return;
        for(int j=0;j<shoreLevels.Length;j++)
        {
            int offset=shoreLevels[j];
            if(offset>=0)continue;
            int x=j%columns*16,y=j/columns*16+offset;
            int left=Math.Max(x,first),right=Math.Min(x+16,end);
            if(left>=right)continue;
            short bed=(short)(offset+inlandWater);
            for(int row=Math.Max(0,y+inlandWater);row<Math.Min(h,y+16);row++)
                floor.AsSpan(row*w+left,right-left).Fill(bed);
        }
    }

    internal BankCell Shore(int i)
    {
        var c=banks[i];
        if(shoreLevels==null)return c;
        int z=ShoreLevel(i%w,i/w);
        return z==0?c:new(c.A+z,c.B+z,c.C+z,c.D+z);
    }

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
        bool yard=scene.Frame.World.ReviewBasin!=null || CoastAt(x,y)!=null;
        if(!yard && (!NativeRiser(i) || Tile(x,y).NorthBank==0))return normal;
        float Luma(int j)
        {
            uint ink=scene.ShoreLayers?.At(j).Rock??0;
            if(ink==0)ink=OrbitArt.Rgb(scene.Frame,j);
            return (.213f*(byte)ink+.715f*(byte)(ink>>8)+.072f*(byte)(ink>>16))/255f;
        }
        float Paint(int px,int py)
        {
            int j=py*w+px;
            return (uint)px<w && (uint)py<h &&
                (yard?Bank(j):Tile(px,py).NorthBank!=0 && NativeRiser(j)) &&
                scene.Frame.Owner[i]==scene.Frame.Owner[j] &&
                Math.Abs(py+Shore(j).Center-y-Shore(i).Center)<=1.5f?Luma(j):Luma(i);
        }
        float dx=Paint(x-1,y)-Paint(x+1,y);
        float dz=Paint(x,y+1)-Paint(x,y-1);
        return Vector3.Normalize(normal+.25f*new Vector3(dx,0,dz));
    }

    // Distance to the waterline in world XY, with a rise of four for
    // every five pixels inland. Eliminate the unknown world Y from
    // dx²+(dy+rise)²=(1.25*rise)². Precompute the bounded footprint once.
    static readonly (int X,int Y,float Z)[] kernel=BuildKernel(1.25f,DefaultWater);
    static readonly (int X,int Y,float Z)[] farmKernel=BuildKernel(1.25f,FarmWater);
    static readonly (int X,int Y,float Z)[] farmGentleKernel=BuildKernel(2.5f,FarmWater);
    static readonly (int X,int Y,float Z)[] gentleKernel=BuildKernel(2.5f,DefaultWater);
    static (int,int,float)[] BuildKernel(float run,int inlandWater)
    {
        float c=run*run-1;
        int reach=(int)MathF.Ceiling(-inlandWater*run);
        var result=new List<(int,int,float)>();
        for(int y=-reach+inlandWater;y<=reach+inlandWater;y++)
        for(int x=-reach;x<=reach;x++)
        {
            float rise=(y+MathF.Sqrt(y*y+c*(x*x+y*y)))/c;
            if(rise < -inlandWater)result.Add((x,y,inlandWater+rise));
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
        int level=reviewChannel?ReviewRiver.WaterLevel:inlandWater;
        bool Default(int i)=>Tile(i%w,i/w) is {SurfaceZ:null} tile &&
            (reviewChannel
                ?tile.WaterZ==level && tile.Material==Kind.Water
                :tile.WaterZ==null && tile.Material==null);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(!Wet(i) || !Default(i) || Plank(i) || Bank(i) || CoastAt(x,y)!=null)continue;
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
                if(!Wet(j) || !Default(j) || face[j]!=0 || CoastAt(x,end)!=null || Graded(x,end))break;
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
        // Evaluate the same map-space vertices even at capture boundaries.
        // Changing the wave frame must never change the receiving plane.
        var area=frame.Area;
        int top=Math.Max(0,basin.North-area.Y),bottom=Math.Min(h,basin.South-area.Y);
        for(int y=top;y<bottom;y++)
        for(int x=0;x<w;x++)
        {
            if(!Tile(x,y).Water)continue;
            int i=y*w+x;
            int u=x+area.X,v=y+area.Y;
            var cell=basin.Sample(u,v);
            bool submerged=cell.Center<0;
            distance[i]=submerged?byte.MaxValue:(byte)0;
            elevation[i]=(short)MathF.Floor(cell.Center);
            if(cell.A==cell.B && cell.B==cell.C && cell.C==cell.D)continue;
            face[i]=14;
            banks.Add(i,cell);
        }
    }

    ShoreTile?[]? coast;
    internal ShoreTile? CoastAt(int x,int y)=>coast?[y/16*columns+x/16];

    // Keep the editor's original, per-pixel path anywhere a brush touched
    // a tile. WithEdits clones the terrain, so detach the lookup first.
    void RespectCoastEdits()
    {
        if(coast==null || editedGround==null)return;
        coast=(ShoreTile?[])coast.Clone();
        for(int j=0;j<coast.Length;j++)
        {
            if(coast[j]==null)continue;
            int first=j/columns*16*w+j%columns*16;
            for(int v=0;v<16;v++)
                if(editedGround.AsSpan(first+v*w,16).Contains(true)){coast[j]=null;break;}
        }
    }

    void BuildCoast(ShoreTile?[] pieces)
    {
        coast=pieces;
        for(int j=0;j<pieces.Length;j++)
        {
            if(pieces[j] is not { } mesh)continue;
            int x=j%columns*16,y=j/columns*16;
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)
            {
                int i=(y+v)*w+x+u;
                // The middle Meadowlands plank shares a tile with the
                // bank beneath it. Build both without lowering the deck.
                if(Plank(i))continue;
                if(CaveFace(i))
                {
                    // Ground under a cave wall can carry water on Back.
                    // Render the remaining shoreline cells individually,
                    // since one full-tile panel would cut through the rock.
                    if(ReferenceEquals(coast,pieces))coast=(ShoreTile?[])pieces.Clone();
                    coast[j]=null;
                    distance[i]=0;
                    continue;
                }
                if(WaterfallRock(i))
                {
                    distance[i]=0;
                    continue;
                }
                var cell=mesh.Sample(u,v);
                distance[i]=cell.Center<0?byte.MaxValue:(byte)0;
                elevation[i]=(short)MathF.Floor(cell.Center);
                if(cell.Center==0 || cell.Center==mesh.Level)
                {
                    if(waterfallArchRock.Count!=0 && Tile(x+u,y+v).IslandOutlet)face[i]=0;
                    continue;
                }
                face[i]=14;
                banks[i]=cell;
            }
        }
    }

    // Only wet/dry boundaries seed the distance field. Ignore floating
    // decorations and bridge planks when finding the underlying shore.
    void BuildBanks(Frame f)
    {
        if(f.World.Coast is { } pieces)BuildCoast(pieces);
        if(f.World.ReviewBasin is { } basin)
        {
            BuildReviewBasin(f,basin);
            return;
        }
        if(WaterPixels.Count==0)return;
        // Forest water stamps own the full bank, including the inside
        // corners. A second distance ramp at a foam or bed gap cuts into
        // the neighbouring lawn and leaves unmatched vertices at turns.
        if(Landscape!=null && f.World.ForestBluffs)return;
        var authored=Landscape==null?f.ElevationEdits?.Surfaces?.PondBanks:null;
        if(coast!=null && authored is {Length:>0})
        {
            // Legacy broad pond grades are a fallback for the whole
            // basin. Seeding them again in the inner deep-water tiles
            // pushes a second slope through an already fitted shoreline.
            bool Fitted(MapRegion area)
            {
                for(int i=0;i<coast.Length;i++)
                    if(coast[i]!=null && area.Intersects(f.Area.X+i%columns*16,f.Area.Y+i/columns*16,16,16))
                        return true;
                return false;
            }
            authored=authored.Where(r=>!Fitted(r)).ToArray();
        }
        bool EditedShore(int x,int y)=>authored?.Any(r=>r.Contains(f.Area.X+x,f.Area.Y+y))==true;
        if(f.PlumbBanks || tiles.Any(tile=>tile.NorthBank!=0))
            BuildShoreCourses(f,authored);
        if(f.PlumbBanks && authored is not {Length:>0})return;
        int stride=w+1;
        var grade=inlandWater==FarmWater?(f.PlumbBanks?farmGentleKernel:farmKernel):
            (f.PlumbBanks?gentleKernel:kernel);
        var vertices=new Dictionary<int,float>();
        bool Wet(int i)=>distance[i]!=0 && Tile(i%w,i/w).Water;
        bool Default(int i)=>Tile(i%w,i/w) is {WaterZ:null,SurfaceZ:null,Material:null};
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(!Wet(i) || !Default(i) || Bank(i) || CoastAt(x,y)!=null || f.PlumbBanks && !EditedShore(x,y))continue;
            // A suspended deck has a wet bed but is not an exposed lake
            // edge. Its submerged pixels must not pull the path down.
            if(Tile(x,y).TimberDeck)continue;
            if(!Plank(i))elevation[i]=(short)inlandWater;
            if((x==0 || Wet(i-1)) && (x==w-1 || Wet(i+1)) &&
               (y==0 || Wet(i-w)) && (y==h-1 || Wet(i+w)))continue;
            for(int v=y;v<=y+1;v++)
            for(int u=x;u<=x+1;u++)
            {
                if(vertices.GetValueOrDefault(v*stride+u)==inlandWater)continue;
                foreach(var (dx,dy,z) in grade)
                {
                    int px=u+dx,py=v+dy;
                    if((uint)px>w || (uint)py>h)continue;
                    int j=py*stride+px;
                    if(vertices.GetValueOrDefault(j)>z)vertices[j]=z;
                }
            }
        }
        bool Eligible(int i)=>CoastAt(i%w,i/w)==null && face[i]==0 && elevation[i]==0 && Default(i) && !Wet(i) &&
            // The measured bank is the whole slope. The broad fallback
            // kernel can reach through it into the next dry tile.
            !(coast!=null && i+16*w<h*w && CoastAt(i%w,i/w+16)!=null && !Tile(i%w,i/w).Water) &&
            (EditedShore(i%w,i/w) || !f.PlumbBanks && !NativeCap(i%w,i/w)) &&
            (Landscape!=null || f.Sprites[f.Owner[i]].Kind is not (Kind.Ridge or Kind.Ledge or Kind.DiagonalRidge));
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
                if(Tile(a,b).MeadowBridgeLanding)
                {
                    // Blend out the bank under the end grain of the plank.
                    // The neighbouring dry edge keeps its riverward slope.
                    float Seat(int x,int y,float z)=>z*(1-MeadowlandCliffs.BridgeLandingWeight(x+f.Area.X,y+f.Area.Y));
                    cell=new(Seat(a,b,cell.A),Seat(a+1,b,cell.B),Seat(a+1,b+1,cell.C),Seat(a,b+1,cell.D));
                    if(cell==default)continue;
                }
                face[i]=14;
                banks.Add(i,cell);
                elevation[i]=(short)MathF.Floor(cell.Center);
            }
        }
    }
}
