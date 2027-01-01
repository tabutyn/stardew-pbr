using System.Numerics;

namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    // A water stamp behind a higher layer belongs to the basin. Trace
    // only the covered part of each pool, using full map coordinates so
    // the result is independent of the capture window. Different open
    // levels can indicate a waterfall. Never level across that break.
    Dictionary<int,int>? coveredWater;
    HashSet<int>? dryEnds;
    internal bool EndsOnLand(int x,int y)=>dryEnds?.Contains(y*Width+x)==true;
    internal int Basin(int x,int y,int fallback)=>coveredWater?.GetValueOrDefault(y*Width+x,fallback)??fallback;
    void SeatCoveredWater(TerrainSpriteMap map,bool[] water)
    {
        var hidden=new HashSet<int>();
        for(int i=0;i<water.Length;i++)
            if(water[i] && grid[i].Asset is {Barrier:true} && map.RockOverBed(i%Width,i/Width))
            {
                hidden.Add(i);
                if(grid[i].Asset!.Boundary is not { } edge)continue;
                // An opaque side that continues onto dry ground keeps the
                // shared socket at the land height across the boundary.
                if(edge.South>=0 && i+Width<water.Length && !water[i+Width] &&
                    grid[i+Width].Asset?.Boundary?.North==edge.South ||
                    edge.North>=0 && i>=Width && !water[i-Width] &&
                    grid[i-Width].Asset?.Boundary?.South==edge.North)
                    (dryEnds??=new()).Add(i);
            }
        var group=new List<int>();
        foreach(int start in hidden.ToArray())
        {
            if(!hidden.Remove(start))continue;
            group.Clear();group.Add(start);
            int? level=null;
            bool split=false;
            for(int k=0;k<group.Count;k++)
            {
                int i=group[k];
                if(i%Width!=0)Visit(i-1);
                if(i%Width+1<Width)Visit(i+1);
                Visit(i-Width);Visit(i+Width);
            }
            if(!split && level is int z)
                foreach(int i in group)if(grid[i].Level*SpriteTile.Rise!=z)(coveredWater??=new())[i]=z;
            void Visit(int j)
            {
                if((uint)j>=water.Length || !water[j])return;
                if(hidden.Remove(j))group.Add(j);
                else if(grid[j].Asset==null)
                {
                    level??=grid[j].Z;
                    if(grid[j].Z!=level)split=true;
                }
            }
        }
    }
}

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
    internal bool Bank(int i)=>face[i]==14;
    // A high opaque ledge can conceal the underlying water all the way
    // to its rear socket. Keep the bed at the pool level up to that rail.
    internal readonly List<(int X,int Y,int Level,int Datum)> CoveredBeds=new();
    void SeatWater(int x,int y,int datum)
    {
        int water=Tile(x,y).WaterZ??(inlandWater+datum);
        if(water<datum)CoveredBeds.Add((x,y,water,datum));
    }

    // A terrace translates both world Y and Z by the same amount.
    // Keep the shared shore mesh and its local water depth unchanged.
    short[]? shoreLevels;
    internal int ShoreLevel(int x,int y)=>shoreLevels?[y/16*columns+x/16]??0;
    // A bank's paint and normal follow the same translated shore as its
    // vertices. Recover the source position before looking up the bed.
    internal int ShoreDatum(Vector3 p)
    {
        if(shoreLevels==null)return 0;
        int x=(int)p.X,y=(int)(p.Y-p.Z);
        return (uint)x<w && (uint)y<h?ShoreLevel(x,y):0;
    }
    internal int WaterLevel(int x,int y)=>Tile(x,y).WaterZ??(inlandWater+ShoreLevel(x,y));

    // A near bank hides up to one water depth of the bed in the
    // original view. Start each shifted tile with its local bed so a
    // gap in the projected samples cannot cast a shadow up to level 3.
    // Actual slopes, landings and exposed water overwrite this first pass.
    void FillShiftedBeds(int first,int end)
    {
        if(shoreLevels==null)return;
        for(int j=0;j<shoreLevels.Length;j++)
        {
            int offset=shoreLevels[j];
            if(offset==0)continue;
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
        var c=world.Cell(i);
        if(shoreLevels==null)return c;
        int z=ShoreLevel(i%w,i/w);
        return z==0?c:new(c.A+z,c.B+z,c.C+z,c.D+z);
    }

    readonly HashSet<int> nativeRisers=new();
    internal bool NativeRiser(int i)=>nativeRisers.Contains(i);
    internal bool NativeCap(int x,int y)=>ShoreCap.NorthCap(Tile(x,y).NorthBank,x,y);
    bool NativeCrest(int x,int y)
    {
        int rows=ShoreCap.CapRows(Tile(x,y).NorthBank,x%16);
        return rows!=0 && y%16==rows || y%16==0 && y>0 &&
            ShoreCap.CapRows(Tile(x,y-1).NorthBank,x%16)==16;
    }

    Vector3 BankNormal(Scene scene,int i,int x,int y,Vector3 normal)
    {
        bool coastal=CoastAt(x,y)!=null;
        if(!coastal && (!NativeRiser(i) || Tile(x,y).NorthBank==0))return normal;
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
                (coastal?Bank(j):Tile(px,py).NorthBank!=0 && NativeRiser(j)) &&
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
    void BuildShoreCourses(Frame frame)
    {
        bool allBanks=frame.PlumbBanks;
        bool Wet(int i)=>distance[i]!=0 && Tile(i%w,i/w).Water;
        int level=inlandWater;
        bool Default(int i)=>Tile(i%w,i/w) is {SurfaceZ:null} tile &&
                tile.WaterZ==null && tile.Material==null;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(!Wet(i) || !Default(i) || Plank(i) || Bank(i) || CoastAt(x,y)!=null)continue;
            bool native=NativeCrest(x,y);
            if(!allBanks && !native)continue;
            elevation[i]=(short)level;
            if(y==0 || Wet(i-w))continue;
            int above=i-w;
            if(face[above]!=0 || elevation[above]!=0)continue;
            int toe=WaterToe(x,y,y-level,native);
            // An authored grade or obstruction can stop the wall. A
            // cropped capture clips the strip without changing its pitch.
            int end=y;
            while(end<Math.Min(toe,h))
            {
                int j=end*w+x;
                if(!Wet(j) || !Default(j) || face[j]!=0 || CoastAt(x,end)!=null)break;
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
                        tile.SurfaceZ.HasValue)break;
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
                    SurveyCell(x,row,new(a,a,b,b),false);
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
                SetBank(j,cell);
                if(native || fitted)nativeRisers.Add(j);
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

    ShoreTile?[]? coast;
    // A mixed tile still has its original bank in the openings between
    // rock triangles. Keep the mask local to this terrain snapshot.
    ShoreTile?[]? cutBanks;
    internal IEnumerable<(int X,int Y,ShoreTile Mesh)> CutBanks
    {
        get
        {
            if(cutBanks==null)yield break;
            for(int i=0;i<cutBanks.Length;i++)
                if(cutBanks[i] is {} tile)yield return (i%columns*16,i/columns*16,tile);
        }
    }
    internal bool BankInk(int x,int y)
    {
        int i=y*w+x;
        return (Bank(i) || distance[i]!=0) && !Instanced(x,y) && !Plank(i);
    }
    internal ShoreTile? CutBankAt(int x,int y)=>cutBanks?[y/16*columns+x/16] is { } cut &&
        BankInk(x,y)?cut:null;
    ShoreTile? BankSurface(int x,int y)=>CoastAt(x,y)??CutBankAt(x,y);
    internal ShoreTile? CoastAt(int x,int y)=>coast?[y/16*columns+x/16];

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
                // The deck and the bank below it share a projected tile.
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
                SetBank(i,cell);
            }
        }
    }

    // Only wet/dry boundaries seed the distance field. Ignore floating
    // decorations and bridge planks when finding the underlying shore.
    void BuildBanks(Frame f)
    {
        if(f.World.Coast is { } pieces)BuildCoast(pieces);
        if(WaterPixels.Count==0)return;
        // Forest water stamps own the full bank, including the inside
        // corners. A second distance ramp at a foam or bed gap cuts into
        // the neighbouring lawn and leaves unmatched vertices at turns.
        if(Landscape!=null && f.World.ForestBluffs)return;
        if(f.PlumbBanks || tiles.Any(tile=>tile.NorthBank!=0))
            BuildShoreCourses(f);
        if(f.PlumbBanks)return;
        int stride=w+1;
        var grade=inlandWater==FarmWater?farmKernel:kernel;
        var vertices=new Dictionary<int,float>();
        bool Wet(int i)=>distance[i]!=0 && Tile(i%w,i/w).Water;
        bool Default(int i)=>Tile(i%w,i/w) is {WaterZ:null,SurfaceZ:null,Material:null};
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(!Wet(i) || !Default(i) || Bank(i) || CoastAt(x,y)!=null)continue;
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
        // A local provisional level can depend on a wall beyond this
        // window. Use the immutable field and its exposed owner instead.
        bool ShoreFloor(int i)
        {
            int x=i%w,y=i/w;
            if(Landscape==null || Reserved(x,y))return face[i]==0 && elevation[i]==0;
            int u=(x+f.Area.X)/16,v=(y+f.Area.Y)/16;
            var place=Landscape.At(u,v);
            // The backing of an alpha-cut rock belongs to its placed
            // layer stack. A nearby water sample cannot lower that backing
            // independently of its support. Wet pixels are handled above.
            if(place.Asset is {Barrier:true})return false;
            return place.Z==0 && !Landscape.Grade(u,v,out _) && Landscape.Approach(u,v)==null &&
                Landscape.Surface(u,v)?.Kind!=ReliefKind.Flight;
        }
        bool Eligible(int i)=>CoastAt(i%w,i/w)==null && ShoreFloor(i) && Default(i) && !Wet(i) &&
            // The measured bank is the whole slope. The broad fallback
            // kernel can reach through it into the next dry tile.
            !(coast!=null && i+16*w<h*w && CoastAt(i%w,i/w+16)!=null && !Tile(i%w,i/w).Water) &&
            !NativeCap(i%w,i/w) &&
            (Landscape!=null || f.Sprites[f.Owner[i]].Kind is not (Kind.Ridge or Kind.Ledge or Kind.DiagonalRidge));
        // A native shore can turn beside a rigid, level toe. The distance
        // field only sees the open water beyond the riser, so it would
        // start lowering dry ground before the shared crest. Carry the
        // measured descent across the dry wedge, tapering by its depth at
        // the waterline. Both the riser and the water stay untouched.
        if(Landscape!=null)
        foreach(int i in nativeRisers)
        {
            int x=i%w,y=i/w;
            if(y==0 || NativeRiser(i-w) || world.Cell(i).Top!=0)continue;
            int end=y;
            while(end<h && NativeRiser(end*w+x))end++;
            if(world.Cell((end-1)*w+x).Bottom!=inlandWater)continue;
            Join(-1);
            Join(1);
            void Join(int direction)
            {
                int edge=x+(direction>0?1:0);
                for(int a=x+direction;(uint)a<w;a+=direction,edge+=direction)
                {
                    int u=a+f.Area.X,v=y+f.Area.Y-1;
                    if(Landscape.At(u/16,v/16).Asset is not {EndsCourse:true} ||
                        Landscape.Socket(u,v) is not {C:0,D:0} ||
                        !vertices.TryGetValue(end*stride+edge,out float depth))break;
                    for(int b=y;b<end;b++)
                        if(!Eligible(b*w+a))return;
                    for(int b=y;b<end;b++)
                    {
                        int k=b*stride+edge;
                        if(vertices.TryGetValue(k,out float z))
                            vertices[k]=Math.Max(z,depth*(world.Cell(b*w+x).Top/inlandWater));
                    }
                }
            }
        }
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
                SetBank(i,cell);
            }
        }
    }
}
