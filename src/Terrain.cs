using System.Numerics;

namespace StardewPBR;

// The map's water footprint can extend under a deck. Only visible water
// can receive reflected pixels. Heights are in source texels (16 per tile).
internal readonly record struct TileInfo(bool Water, bool Deck=false, int? SurfaceZ=null,
    int? WaterZ=null, Kind? Material=null, int CliffFoot=0, int Stair=0, bool Walkable=false, int Side=0, byte TaperFoot=0, byte GrassRim=0, byte ArchFoot=0,
    bool CliffOpening=false, int DesertToe=0, bool DesertGrade=false, bool DesertRim=false, bool DesertNorth=false, bool HiddenStairCheek=false, bool EastApron=false,
    bool DesertSouth=false, bool DesertMesa=false, bool TreehouseTread=false, bool OrbitBackdrop=false, bool TreehouseLong=false, bool TreehouseWall=false,bool GorgeBed=false,bool QuarryLanding=false,bool WestGorgeLanding=false,bool IslandWestLanding=false,bool MineCeiling=false,bool BeachPier=false,bool SewerChannel=false,bool QuarryShoulder=false,bool ForestFarmRim=false,bool QuarryUpperToe=false,bool QuarryEastSide=false,byte TunnelSide=0,bool IslandOutlet=false,byte BackwoodsBand=0,byte RailBluffBand=0,bool IslandTrailReturn=false,bool IslandSandCrossing=false,bool IslandCavern=false,bool IslandCavernShrub=false,bool IslandShore=false,bool IslandEastShelf=false,bool IslandEastReturn=false,bool HilltopShoulder=false,int NorthBank=0,bool Molten=false,
    short? NativeWalk=null, WalkLevels.Grade? NativeGrade=null, GroundRelief.Finish GroundFinish=default,CliffProfile? Cliff=null,bool StairCrown=false,bool DrainLip=false,bool GroveTerrace=false,bool GroveSand=false,bool HilltopCreek=false,bool GorgeSpur=false,bool TownTerrace=false,bool TownStoneStairs=false,bool NativeFlat=false,bool WildernessRim=false,bool MeadowCliff=false,WalkLevels.NativeStair? NativeStair=null,bool BeachEastReturn=false,byte RiverlandRim=0,bool WildernessPerimeter=false,bool IslandOutletShell=false,bool FourCornersCenter=false,bool FourCornersPond=false,bool BusStopBluff=false,bool MeadowCreek=false,bool FourCornersWest=false,bool IslandSoutheastCliff=false,bool CalderaLava=false,bool GroveEastShelf=false,bool MeadowBridge=false,bool MeadowBridgeLanding=false,bool TownStoneDeck=false,bool SiteSurface=false,bool PairedApproach=false,bool TimberDeck=false,bool LakeGorge=false,bool BusStopRim=false);

// All coordinates are local source pixels. Top and Bottom are screen
// boundaries. The two cheek walls may terminate at different world Y.
internal readonly record struct GroundRamp(int Left,int Right,int Top,int Bottom,int Shelf,int Low,
    int LeftFoot,int RightFoot)
{
    // The first nine rows of the upper cap are dirt on all four sheets.
    public const int CapInset=9;
    // The surrounding terrace and the first board have different heights.
    // Keep fractional values all the way to picking and shadow geometry.
    public float High {get;init;}=Shelf;
    internal float Ease {get;init;}=0;
    internal static float ApproachEase(float span,float rise,Reconstruction calibration)=>
        Math.Clamp(span-rise*(1+calibration.ZScale),0,span*.5f);

    public float Z(float screenY)=>Low+Grade(screenY-Top,Bottom-Top,High-Low,Ease);

    internal static float Grade(float t,float span,float rise,float ease)
    {
        if(t<=0)return rise;
        if(t>=span)return 0;
        if(ease<=0)return (span-t)*rise/span;
        // Keep the middle at the calibrated grade. Absorb any extra
        // painted length in a smooth transition at either end.
        float d=Math.Min(t,span-t);
        float run=d<ease?d*d/(2*ease):d-.5f*ease;
        float z=run*rise/(span-ease);
        return t<span*.5f?rise-z:z;
    }
}

internal sealed partial class Terrain
{
    internal const int ShadowOwner=-100000;
    readonly HashSet<int> waterfallArchRock=new();
    internal IEnumerable<int> WaterfallArchRock=>waterfallArchRock.Where(i=>!Edited(i));
    internal bool WaterfallRock(int i)=>waterfallArchRock.Contains(i) && !Edited(i);
    readonly int w,h,columns,terraceRise;
    readonly TileInfo[] tiles;
    readonly bool nativeLandings;
    internal readonly bool HasOrbitBackdrop,HasMeadowCreek;
    readonly bool[]? orbitMatte;
    readonly RimApproaches? rim;
    WorldBuilder.Grid<short> elevation;
    // 0 horizontal, 1..5 vertical face, 6 stair, 8 traced stone,
    // 9 diagonal, 10 return, 11 plank, 12 profile knot, 13 exposed path,
    // 14 sloped bank, 15 an incline with both longitudinal and lateral grades,
    // 16 a wall whose foundation spans an inclined ground surface.
    // Keep the per-pixel storage bounded.
    WorldBuilder.Grid<byte> face;
    public readonly List<GroundRamp> Ramps=new();
    readonly byte[] distance;
    short[] floor;
    Dictionary<int,ShadowGap> cliffGaps=new();
    public readonly List<int> WaterPixels = new();
    public bool HasWater => WaterPixels.Count!=0;
    public const int DefaultWater = -8;
    // Vertically shallow banks leave the original projected rock run intact.
    internal const int FarmWater = -4;
    readonly int inlandWater;

    internal static bool BridgeLanding(int back,int west,int east)=>
        back is 488 or 585 or 587 or 589 && east==779 || back is 178 or 227 or 587 or 589 && west==782;

    // The span defines the entrance. Both edges of a narrow plank path
    // need a dry shoulder, even if the shore atlas marks the dirt wet.
    // Never extend this test along the channel beside a middle board.
    internal static bool PathLanding(int back,int x,int y,Func<int,int,int> wall)
    {
        if(back<0 || back>=720)return false;
        // At a flared exit the 212/259 bank turns a second tile
        // away from the last board. Seat only its dry path, leaving
        // the bank, the board cutouts and the river at their own levels.
        for(int side=-1;side<=1;side+=2)
            if(wall(x,y-1)==212 && wall(x+side,y-1)==259 &&
               wall(x+2*side,y-1) is 884 or 885 &&
               wall(x+2*side,y-2) is 859 or 860)return true;
        for(int d=-1;d<=1;d++)
        {
            if(wall(x+1,y+d)==779 && wall(x+2,y+d) is 780 or 781 ||
               wall(x-1,y+d)==782 && wall(x-2,y+d) is 780 or 781 ||
               BridgeHead(x+d,y+1,wall) ||
               wall(x+d,y-1) is 884 or 885 && wall(x+d,y-2) is 834 or 859 or 860)return true;
        }
        return false;
    }

    static bool BridgeHead(int x,int y,Func<int,int,int> wall)=>
        wall(x,y)==809 && (wall(x,y+1) is 834 or 859 or 860 ||
            wall(x,y+1) is 910 or 885 && wall(x,y+2) is 859 or 860 && wall(x,y+3) is 884 or 885);

    // A terminal plank has a dry shoulder beside the end grain. A
    // middle board has open water on both sides. Measure the neighbouring
    // span before constraining any edge of a shoreline mesh.
    internal static Dry TimberShoulder(int x,int y,Func<int,int,int> wall)
    {
        bool End(int u,int v)=>wall(x,y+v)==(u>0?779:782) && wall(x+u,y+v) is 780 or 781;
        bool Tip(int u,int v)=>v>0?BridgeHead(x+u,y,wall):
            wall(x+u,y) is 884 or 885 && wall(x+u,y-1) is 834 or 859 or 860;
        Dry edges=0;
        if(End(1,-1)||End(-1,-1))edges|=Dry.N;
        if(End(1,1)||End(-1,1))edges|=Dry.S;
        if(Tip(-1,1)||Tip(-1,-1))edges|=Dry.W;
        if(Tip(1,1)||Tip(1,-1))edges|=Dry.E;
        return edges;
    }

    // 834 repeats as many times as the channel requires. Look through
    // the run in the full map, including the part outside this capture.
    internal static bool TimberSpan(int x,int y,int height,Func<int,int,int> wall)
    {
        if(wall(x,y)!=834)return BridgeTile(wall(x,y));
        int top=y,bottom=y;
        while(top>0 && wall(x,top-1)==834)top--;
        while(bottom+1<height && wall(x,bottom+1)==834)bottom++;
        return top>0 && bottom+1<height && wall(x,top-1)==809 && wall(x,bottom+1) is 884 or 885;
    }

    internal static bool BridgeTile(int id)=>id is >=779 and <=782 or 809 or 834 or 859 or 860 or 884 or 885 or 910;
    // Sparse screen-space coverage, independent of the river floor. The
    // underside follows the art ray so even a one-pixel gap stays open.
    readonly Dictionary<int,int> planks=new();
    readonly int[] deckLevels;
    internal IEnumerable<KeyValuePair<int,int>> Planks=>planks;
    internal bool Plank(int i)=>face[i]==11;
    internal float Bed(int i)=>Plank(i)?WaterLevel(i%w,i/w):Height(i);
    internal bool BlocksDeck(float x,float y,float z,Vector3 ray)=>BlocksDeck(x,y,z,ray,out _);

    internal bool BlocksDeck(float x,float y,float z,Vector3 ray,out float height)
    {
        height=0;
        if(deckLevels.Length==0)return false;
        // Clip the segment to the slab before traversing projected texels.
        // A steep ray can cross both faces between two ordinary march steps.
        foreach(int level in deckLevels)
        {
            float min=level-1;
            if(MathF.Min(z,z+ray.Z)>=level || MathF.Max(z,z+ray.Z)<=min)continue;
            float a=0,b=1;
            if(ray.Z!=0)
            {
                float u=(min-z)/ray.Z,v=(level-z)/ray.Z;
                a=MathF.Max(a,MathF.Min(u,v));
                b=MathF.Min(b,MathF.Max(u,v));
            }
            float dx=ray.X,dy=ray.Y-ray.Z;
            float sx=x+a*dx,sy=y-z+a*dy;
            int col=(int)MathF.Floor(sx),row=(int)MathF.Floor(sy);
            int stepX=Math.Sign(dx),stepY=Math.Sign(dy);
            float tx=dx==0?float.PositiveInfinity:a+(col+(dx>0?1:0)-sx)/dx;
            float ty=dy==0?float.PositiveInfinity:a+(row+(dy>0?1:0)-sy)/dy;
            while(a<b)
            {
                float next=MathF.Min(tx,ty);
                if(next>a && (uint)col<w && (uint)row<h &&
                   Plank(row*w+col) && elevation[row*w+col]==level)
                {
                    height=level;
                    return true;
                }
                if(next>=b)break;
                if(tx==next){col+=stepX;tx+=MathF.Abs(1/dx);}
                if(ty==next){row+=stepY;ty+=MathF.Abs(1/dy);}
                a=next;
            }
        }
        return false;
    }

    // The standard pond draws a narrow blue foam stripe on the rock face,
    // separated from the water by several rows of brown pixels. A stripe
    // must not start a second wall. Keep authored surfaces and deck gaps.
    internal static void RemoveFoam(int w,int h,int[] owners,List<Kind> kinds,
        TileInfo[] tiles,int ground,ShoreTile?[]? fitted=null)
    {
        int columns=(w+15)/16;
        bool Automatic(int x,int y)=>fitted?[y/16*columns+x/16]==null && tiles[y/16*columns+x/16] is
            {Water:true,Deck:false,Material:null,WaterZ:null,SurfaceZ:null};
        for(int x=0;x<w;x++)
        {
            int last=-1,start=-1;
            for(int y=0;y<h;y++)
            {
                var kind=kinds[owners[y*w+x]];
                if(kind is not (Kind.Water or Kind.Ground) || !Automatic(x,y))
                {
                    start=last=-1;
                    continue;
                }
                if(kind!=Kind.Water)continue;
                if(last>=0 && y>last+1)
                {
                    if(last-start<5 && y-last<=32)
                        for(int row=start;row<=last;row++)owners[row*w+x]=ground;
                    else if(last-start>=5 && y-last<=9)
                    {
                        // Small brown highlights and moving leaf pixels on
                        // open water are not dry islands. Only bridge a gap
                        // in the inferred ground, never a foreground owner.
                        for(int row=last+1;row<y;row++)owners[row*w+x]=owners[last*w+x];
                        last=y;
                        continue;
                    }
                    start=y;
                }
                if(start<0)start=y;
                last=y;
            }
        }
        // Fill small enclosed patches of unclassified painted ground
        // (e.g. a complete lily pad). Never cross a dry tile or a deck.
        var seen=new System.Collections.BitArray(w*h);
        var cells=new List<int>();
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int seed=y*w+x;
            if(!Automatic(x,y) || kinds[owners[seed]]!=Kind.Ground || seen[seed])continue;
            cells.Clear();cells.Add(seed);seen[seed]=true;
            bool open=false;
            int lake=-1;
            void Visit(int u,int v)
            {
                if((uint)u>=w || (uint)v>=h || !Automatic(u,v)){open=true;return;}
                int j=v*w+u;
                if(seen[j])return;
                if(kinds[owners[j]]==Kind.Water){lake=owners[j];return;}
                if(kinds[owners[j]]!=Kind.Ground)return;
                cells.Add(j);seen[j]=true;
            }
            for(int t=0;t<cells.Count;t++)
            {
                int u=cells[t]%w,v=cells[t]/w;
                Visit(u-1,v);Visit(u+1,v);Visit(u,v-1);Visit(u,v+1);
            }
            if(!open && lake>=0 && cells.Count<=256)
                foreach(int i in cells)owners[i]=lake;
        }
    }
    // Back tiles and foreground art can have the same numeric index.
    // Accept an exact, unscaled tile from the actual map sheet only.
    internal static bool MatchesBack(string texture,string sheet,int columns,int tile,
        float x,float y,float u,float v,float du,float dv)
    {
        // MonoGame insets each UV edge by ~0.001 texels to prevent atlas
        // bleeding. Snap just this sub-texel bias before checking the grid.
        static float Snap(float n)=>MathF.Abs(n-MathF.Round(n))<=.004f?MathF.Round(n):n;
        u=Snap(u);v=Snap(v);du=Snap(du);dv=Snap(dv);
        if(columns<=0 || tile<0 || x%16!=0 || y%16!=0 || u<0 || v<0 || u%16!=0 || v%16!=0 ||
            Math.Abs(du)!=16 || Math.Abs(dv)!=16 || u/16>=columns ||
            u/16+columns*(v/16)!=tile)return false;
        return !string.IsNullOrEmpty(texture) && !string.IsNullOrEmpty(sheet) &&
               MapAsset(texture).Equals(MapAsset(sheet),StringComparison.OrdinalIgnoreCase);
    }

    internal static string MapAsset(string path)
    {
        path=path.Replace((char)92,'/');
        if(path.StartsWith("Maps/",StringComparison.OrdinalIgnoreCase))path=path[5..];
        if(path.EndsWith(".png",StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".xnb",StringComparison.OrdinalIgnoreCase))path=path[..^4];
        return path;
    }

    // The 1:1 stacks share individual tiles with trim on other maps.
    // Require the entire four-cell run for diagonals with mixed stone courses.
    internal static bool CliffStack(int foot,int lower,int upper,int crown=-1)=>
        (crown==296 && upper==321 && lower==346 && foot is 371 or 396 or 443) ||
        (foot,lower,upper,crown) is (365,517,492,290) or (539,518,493,464) or (443,448,393,368) or (542,345,320,295) ||
        (foot is 365 or 366 or 369 or 370 or 442 or 443 or >=539 and <=544) &&
        (lower==foot-25 || lower==448 && foot==542) &&
        (upper==foot-50 || upper==447 && foot is 542 or 543);

    // A sewer entrance replaces three consecutive rock courses with its
    // own art. Require the matching vertical sequence and turf cap.
    internal static bool SewerStack(int foot,int lower,int upper,int first,int cap)=>
        (foot,lower,upper,first,cap) is (1391,1366,1341,492,467) or (1394,1369,1344,493,468)
            or (1393,1368,1343,492,446) or (523,493,492,465,470);

    // The southern Island North waterfall has a continuous course of
    // stone over a cutout in the foot. Match the stacked map artwork.
    internal static byte WaterfallArch(int x,int y,Func<int,int,int> tile)
    {
        int col=tile(x,y-1)-1792;
        if((uint)col>=4)
        {
            if(tile(x,y)!=443 || tile(x+1,y-1)!=1792)return 0;
            col=-1;
        }
        int start=x-col;
        if(tile(start-1,y)!=443 || tile(start+4,y)!=542 ||
            tile(start,y)!=1817 || tile(start+3,y)!=1820)return 0;
        for(int u=0;u<4;u++)
            if(tile(start+u,y-3)!=1742+u || tile(start+u,y-2)!=1767+u ||
                tile(start+u,y-1)!=1792+u)return 0;
        return (byte)(col+2);
    }

    internal static bool OverlaidStairCheek(int trim,int middle,int upper,int side,int crown)=>
        (trim,middle,upper,side,crown)==(562,491,445,441,439);

    // The Island North office tent replaces the lower cliff tiles.
    // Read both surviving cheeks and the tent's complete entrance row.
    internal static int OverlaidTentFoot(int x,int y,Func<int,int,int> rock,
        Func<int,int,int> canvas,Func<int,int,int> front)
    {
        int col=canvas(x,y-1) switch {1167=>1,1168=>2,1169=>3,1268=>4,_=>-1};
        if(col<0 && rock(x,y-1)==516 && canvas(x+1,y-1)==1167)col=0;
        if(col<0 && rock(x,y)==541 && front(x,y-3)==466)
        {
            col=5;
            y-=3;
        }
        if(col<0)return 0;

        int left=x-col,right=left+5;
        if((rock(left,y-4),rock(left,y-3),rock(left,y-2),rock(left,y-1))!=(441,466,491,516) ||
            (rock(left+1,y-3),rock(left+2,y-3),rock(left+3,y-3),rock(left+4,y-3),rock(right,y-3))
                !=(446,468,467,290,291) ||
            (front(right,y-1),front(right,y),rock(right,y+3))!=(441,466,541))return 0;
        if((canvas(left,y),canvas(left+1,y),canvas(left+2,y),canvas(left+3,y),
                canvas(left+4,y),canvas(right,y))!=(1198,1199,1200,-1,1202,1203) ||
            rock(left+3,y)!=-1 ||
            (canvas(left+1,y-1),canvas(left+2,y-1),canvas(left+3,y-1),
                canvas(left+4,y-1),canvas(right,y-1))!=(1167,1168,1169,1268,1269))return 0;
        return col switch {0 or 5=>541,4=>365,_=>542};
    }

    // On the Hill-top Farm each diagonal spans two 16px columns. The
    // second column starts one tile higher or lower. In screen projection
    // the rim shifts eight rows per column. The last four rows of the
    // standard foot are mostly transparent soil beneath the rocks.
    internal static float FootY(int foot,int bottom,float u)=>CliffArt.Edge(foot,bottom,u);

    public static int? ParseHeight(string? value)
    {
        return int.TryParse(value,System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,out int z) && z is >=-64 and <=96 ? z : null;
    }

    // Detect the complete run, including both end caps and every tread.
    // Match the adjacent rock ends, independently of foliage or the
    // player. A dirt path or opening between unrelated cliffs stays flat.
    void ConnectRamps(int row)
    {
        int rows=h/16;
        bool Clear(int x,int y)
        {
            var t=Tile(x,y);
            return !t.Water && !t.Deck && !t.SurfaceZ.HasValue && t.Material is null or Kind.Ground or Kind.Paving
                && face[y*w+x]==0;
        }
        if(row<4 || row>=rows-1)return;
        for(int col=1;col+2<columns;col++)
        {
            if(!WalkLevels.TryForward(tiles,columns,row*columns+col,out var flight) ||
                flight.LeftFoot>=rows || flight.RightFoot>=rows)continue;
            int left=col*16,right=(flight.Last%columns+1)*16;
            if(right>=w)continue;
            int lf=(flight.LeftFoot+1)*16-4,rf=(flight.RightFoot+1)*16-4;
            bool valid=true;

            // Measure each cliff in the solved grid. Reject ambiguous
            // junctions instead of averaging incompatible landing levels.
            int Lip(int x,int foot)
            {
                int y=foot;
                while(y>0 && IsFace((y-1)*w+x))y--;
                return y;
            }
            int lt=Lip(left-1,lf),rt=Lip(right,rf);
            if(lt==0 || rt==0)continue;
            int low=Level(left-1,lf),high=Level(left-1,lt-1);
            if(high<=low || high-low!=lf-lt || low!=Level(right,rf) ||
                high!=Level(right,rt-1) || high-low!=rf-rt)continue;
            int top=flight.CapRow*16+flight.TopInset,bottom=(row+1)*16;
            if(bottom-top<=high-low)continue;
            for(int x=left;x<right && valid;x++)
            {
                if(Level(x,bottom)!=low)valid=false;
                for(int y=top-1;y<=bottom && valid;y++)
                    if(!Clear(x,y))valid=false;
            }
            if(!valid)continue;
            var ramp=new GroundRamp(left,right,top,bottom,high,low,lf,rf);
            Ramps.Add(ramp);
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)SetIncline(y*w+x,ramp.Z(y),ramp.Z(y+1));
            // Carry the plateau over the strip behind the ramp. Each
            // column stops at water, a new ledge or an authored height.
            for(int x=left;x<right;x++)
            for(int y=top-1;y>=0;y--)
            {
                if(!Clear(x,y) || (Level(left-1,y)!=high && Level(right,y)!=high))break;
                elevation[y*w+x]=(short)high;
            }
        }
    }

    // Short timber flights lead directly from the painted grass lip to
    // the landing. Their repeated two-column treads have no cap sprites.
    void ConnectShortTimberRamps(int row)
    {
        int rows=tiles.Length/columns;
        if(row<5 || row+2>=rows)return;
        TileInfo At(int x,int y)=>tiles[y*columns+x];
        bool Dry(TileInfo t)=>t is {Walkable:true,Water:false,Deck:false,
            SurfaceZ:null,Material:null or Kind.Ground or Kind.Paving,CliffFoot:0};
        int top=(row-4)*16,bottom=row*16;
        for(int col=1;col+2<columns;col++)
        {
            if(At(col,row-1).Stair!=338 || At(col+1,row-1).Stair!=312 ||
               At(col-1,row).CliffFoot!=544 || !At(col+2,row+1).HiddenStairCheek)continue;
            bool Matched(int x,int stair)=>At(x,row-5) is {Stair:0} head && Dry(head) &&
                At(x,row) is {Stair:0} foot && Dry(foot) &&
                Enumerable.Range(row-4,4).All(y=>At(x,y).Stair==stair && Dry(At(x,y)));
            if(!Matched(col,338) || !Matched(col+1,312))continue;
            int left=col*16,right=left+32;
            int leftToe=(row+1)*16-4,rightToe=leftToe+16;
            int low=Level(left,bottom),high=Level(left-1,top-1);
            if(high!=low+terraceRise || Level(left-1,leftToe)!=low ||
               Level(right,rightToe)!=low || Level(right-1,bottom)!=low)continue;
            // This cheek is hidden by native atlas art. Keep that paint on
            // its original owner and do not synthesize a rock face there.
            var ramp=new GroundRamp(left,right,top,bottom,high,low,leftToe,0);
            Ramps.Add(ramp);
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
                SetIncline(y*w+x,ramp.Z(y),ramp.Z(y+1));
            for(int y=top-1;y>=0;y--)
            {
                if(Level(left-1,y)!=high || !Dry(Tile(left,y)) || !Dry(Tile(right-1,y)))break;
                for(int x=left;x<right;x++)
                {
                    int j=y*w+x;
                    if(face[j]==0)elevation[j]=(short)high;
                }
            }
        }
    }

    // Leave the native stair paint on the same screen rows. A short
    // shoulder in the upper landing absorbs the difference in rise.
    void RefitFrontStairs(Reconstruction calibration,SpriteProfiles? art)
    {
        const int approach=48,shoulder=16;
        for(int index=0;index<Ramps.Count;index++)
        {
            var original=Ramps[index];
            int spanRows=original.Bottom-original.Top;
            int rise=original.Shelf-original.Low;
            var ramp=original with {High=original.Low+.8f*rise,
                Ease=GroundRamp.ApproachEase(spanRows,.8f*rise,calibration)};
            bool fitted=art!=null && rise==calibration.CliffRise && FitStairApproach(ramp);
            if(!fitted)
            {
                int lift=(int)MathF.Round(calibration.StairRise(spanRows));
                if(Math.Abs(lift-rise)<=1)continue;
                ramp=original with {High=original.Low+lift};
            }
            Ramps[index]=ramp;
            for(int y=ramp.Top;y<ramp.Bottom;y++)
            {
                float a=ramp.Z(y),b=ramp.Z(y+1);
                for(int x=ramp.Left;x<ramp.Right;x++)SetIncline(y*w+x,a,b);
            }

            if(fitted)continue;

            // Uncatalogued flights still have a rigid board and one
            // approach. Measure the continuous shelf across its full
            // width before touching a cell. Independent column spans
            // would pull adjacent vertices apart at any obstruction.
            bool DryShelf(int x,int y)
            {
                int i=y*w+x;
                var tile=Tile(x,y);
                return face[i]==0 && elevation[i]==original.High && !tile.Water && !tile.Deck &&
                    !tile.SurfaceZ.HasValue && !tile.Molten && tile.NativeGrade==null;
            }
            int first=ramp.Top;
            while(first>Math.Max(0,ramp.Top-approach))
            {
                int x=ramp.Left;
                while(x<ramp.Right && DryShelf(x,first-1))x++;
                if(x!=ramp.Right)break;
                first--;
            }
            if(first==ramp.Top)continue;
            bool Clear(int x)
            {
                for(int y=first;y<ramp.Top;y++)if(!DryShelf(x,y))return false;
                return true;
            }
            int left=ramp.Left,right=ramp.Right;
            while(left>0 && ramp.Left-left<shoulder && Clear(left-1))left--;
            while(right<w && right-ramp.Right<shoulder && Clear(right))right++;
            float shift=ramp.High-original.High;
            float radius=Math.Max(ramp.Top-first+shift,1.75f*Math.Abs(shift));
            var landing=new StairLanding(original.High,ramp.High,radius);
            float Z(int x,int y)=>landing.Open(y-ramp.Top,x,ramp.Left,ramp.Right,
                x<ramp.Left?ramp.Left-left:right-ramp.Right);
            for(int y=first;y<ramp.Top;y++)
            for(int x=left;x<right;x++)
                SurveyCell(x,y,new(Z(x,y),Z(x+1,y),Z(x+1,y+1),Z(x,y+1)),false);
        }
    }

    public Terrain(Frame f, TileInfo[] tiles)
    {
        w=f.Width; h=f.Height; columns=(w+15)/16;
        inlandWater=f.World.InlandWater;
        terraceRise=f.TerraceRise is >0 and <=WalkLevels.Rise?f.TerraceRise:WalkLevels.Rise;
        bool hilltop=terraceRise==WalkLevels.HilltopRise;
        // Keep map-specific measured grades and explicit landing systems.
        // Regular outdoor courses share the same physical calibration.
        if(f.Reconstruction.Calibrated && !f.FarmCliffs && !f.FixedTerraces &&
            (hilltop || terraceRise==WalkLevels.Rise) && tiles.Any(t=>t.Cliff!=null || t.IslandSoutheastCliff))
            terraceRise=f.Reconstruction.CliffRise;
        this.tiles=tiles;
        HasMeadowCreek=tiles.Any(tile=>tile.MeadowCreek);
        nativeLandings=tiles.Any(tile=>tile.NativeWalk.HasValue);
        minePaint=f.World.MineWallPaint;
        summitPaint=f.World.SummitPaint;
        orbitMatte=f.World.OrbitMatte;
        HasOrbitBackdrop=minePaint!=null || orbitMatte!=null || summitPaint!=null || tiles.Any(t=>t.OrbitBackdrop);
        rim=f.World.Rim;
        if(tiles.Length!=columns*((h+15)/16))throw new ArgumentException("Terrain size mismatch");
        int n=w*h;
        world=new WorldBuilder(n);
        elevation=world.Levels;
        face=world.Forms;
        floor=new short[n];
        distance=new byte[n];
        // The native Forest survey solves the complete connected fields
        // and stairs. A cropped walk solve can lift a bank before the
        // survey later returns its field to the correct datum.
        bool forestSurvey=f.World.ForestBluffs && f.ElevationEdits is {NativeGuides.Length:>0};
        Landscape=f.TerrainSprites?.Landscape;
        bool composite=f.TerrainSprites?.Mixed==true &&
            (tiles.Any(SiteOwned) || f.ElevationEdits?.Authored().HasEdits==true);
        bool assembled=Landscape!=null && !composite;
        var walk=assembled || f.FarmCliffs || forestSurvey?null:WalkLevels.Solve(tiles,columns,terraceRise);
        bool quarry=tiles.Any(t=>t.QuarryLanding);
        bool westGorge=tiles.Any(t=>t.WestGorgeLanding);
        bool upperQuarry=tiles.Any(t=>t.QuarryUpperToe);
        int Datum(int x,int y)
        {
            if((uint)y>=h)return -1;
            if(Tile(x,y).NativeWalk is short native)return native;
            if(quarry || westGorge || upperQuarry)
            {
                var t=Tile(x,y);
                if(t.QuarryLanding)return t.SurfaceZ??terraceRise;
                if(t.WestGorgeLanding)return t.SurfaceZ??0;
                if(t.QuarryUpperToe || t.BackwoodsBand==BackwoodsTrail.Foot)return 0;
                if(t.BackwoodsBand==BackwoodsTrail.Landing)return terraceRise;
            }
            if(Tile(x,y).RailBluffBand==RailBluff.Ledge)return terraceRise;
            return walk?[y/16*columns+x/16]??-1;
        }
        Kind At(int i)=>f.Sprites[f.Owner[i]].Kind;
        // Plumb pond banks already have a wet mask from capture. Re-reading
        // the composite here would cut the animated foreground out of the
        // pond and build another bank around those pixels.
        bool resolveBed=Landscape!=null && !f.PlumbBanks;
        for(int i=0;i<n;i++)
        {
            var tile=Tile(i%w,i/w);
            bool cap=tile.NorthBank!=0 && f.World.Coast?[i/w/16*columns+i%w/16]==null && NativeCap(i%w,i/w);
            bool water=At(i)==Kind.Water && !cap;
            if(resolveBed && tile.Water && !tile.Deck && !cap)
            {
                // Spray, actors and animated ripples may obscure the bed.
                // Their visible pixels can never carve holes in the shore.
                if(f.World.Coast?[i/w/16*columns+i%w/16] is { } bank)
                    water=bank.Height(i%w%16,i/w%16)!=0;
                else if(f.ShoreReference is { } bed)
                    water=bed[i]!=WaterSurface.Bed.Land;
                if(f.Profiles?.TownRiverInk!=null && TownRiverCliff.Falling(f.Area.X+i%w,f.Area.Y+i/w,f.World.Fall!=null))
                    water=false;
            }
            if(water && tile.Water)
            {
                WaterPixels.Add(i);
                distance[i]=255;
            }
            else if(tile.Deck || (!resolveBed && tile.Water && !cap && At(i) is not (Kind.Ground or Kind.Paving or Kind.Ridge)))
                distance[i]=255;
            if(tile.Deck && tile.Water && (tile.SurfaceZ??0)>(tile.WaterZ??inlandWater) &&
                (f.Profiles?.Plank(i%w,i/w)??!water))
            {
                planks[i]=tile.SurfaceZ??0;
                face[i]=11;
            }
            int datum=assembled?-1:Datum(i%w,i/w);
            // The basket occludes the receiver but still floats over
            // the same water plane when seen from the side.
            bool basket=tile.Water && !cap && f.Sprites[f.Owner[i]].Design==Design.CrabPot;
            elevation[i]=datum>=0?(short)datum:(short)Math.Clamp(water || basket?tile.WaterZ??inlandWater:tile.SurfaceZ??0,-64,96);
        }
        // All layouts use the same finish. A complete landscape already
        // supplied its connected levels. Mixed maps also supply measured
        // constraints for the cells that have no reusable tile placement.
        if(!assembled)
        {
            world.Stage=SurfaceInput.Course;
            CollectConstraints(f,hilltop,quarry,westGorge,upperQuarry,walk,Datum,At);
        }
        if(assembled)PlaceLandscape(f,false);
        deckLevels=planks.Values.Distinct().ToArray();
        world.Stage=SurfaceInput.Opening;
        FitPortal(f);
        world.Stage=SurfaceInput.Shore;
        if(!assembled)RespectCoastEdits();
        FitShoreSeams();
        if(!assembled)
        {
            world.Stage=SurfaceInput.Turf;
            FitFarmEdges(f);
            if(composite)ReserveSurfaces(true);
            FitGroundTiers(f);
            FitCliffGrass(f);
        }
        if(composite)PlaceLandscape(f,true);
        world.Stage=SurfaceInput.Crossing;
        FinishFloor(f);
        world.Publish();
    }

    void PlaceLandscape(Frame frame,bool mixed)
    {
        world.Stage=SurfaceInput.Sprite;
        ProjectLandscape(frame,Landscape!,mixed);
    }

    void CollectConstraints(Frame f,bool hilltop,bool quarry,bool westGorge,bool upperQuarry,
        short[]? walk,Func<int,int,int> Datum,Func<int,Kind> At)
    {
        if(!f.FarmCliffs && tiles.Any(tile=>tile.EastApron))FitIslandApron(f.Area);
        // Read the terrain underneath foliage and use the fractional
        // position of the drawn cliff edge when picking.
        bool Ridge(int x,int y)=>Tile(x,y).Material==Kind.Ridge ||
            (minePaint==null && !f.FarmCliffs && At(y*w+x)==Kind.Ridge);
        void Wall(int x,int bottom,int rise,float offset,int slope)
        {
            int low=bottom<h?elevation[bottom*w+x]:0;
            // The last few pixels of a wall tile can be soil. Where
            // available use the connected landing immediately below it.
            int landing=(bottom+15)/16*16;
            int baseLevel=Datum(x,landing);
            if(baseLevel>=0 && rise==terraceRise)
            {
                low=baseLevel;
                // The exposed strip at the bottom of a rock tile belongs
                // to the same landing as the next passable tile. Leaving
                // those rows at zero opens a trench beneath raised cliffs.
                for(int row=bottom;row<landing && row<h;row++)
                {
                    int j=row*w+x;
                    var tile=Tile(x,row);
                    if(face[j]!=0 || tile.Water || tile.Deck || tile.WestGorgeLanding || tile.SurfaceZ.HasValue || tile.Material!=null)break;
                    elevation[j]=(short)low;
                }
            }
            else if(bottom<h && slope==0 && CrossGrade(bottom*w+x))
            {
                var (left,right)=FlatEdge(Corners(bottom*w+x));
                PutCourse(x,CourseFromArt(f.Profiles,x,bottom,left,rise),
                    CourseFromArt(f.Profiles,x+1,bottom,right,rise),Datum);
                return;
            }
            int high=Math.Min(240,low+rise);
            int top=bottom-(high-low);
            byte code=slope switch {
                -2=>9,-1=>(byte)(offset>0?3:2),1=>(byte)(offset>0?5:4),_=>1
            };
            for(int row=Math.Min(bottom,h)-1;row>=Math.Max(top,0);row--)
            {
                int j=row*w+x;
                var tile=Tile(x,row);
                if(tile.Water && f.Profiles?.CliffCapToe(j)!=bottom ||
                    tile.WestGorgeLanding || tile.SurfaceZ.HasValue || tile.Material is not (null or Kind.Ridge))break;
                if(tile.CliffOpening)
                {
                    elevation[j]=(short)low;
                    face[j]=13;
                    continue;
                }
                elevation[j]=(short)(low+bottom-1-row);
                face[j]=code;
            }
            for(int row=top-1;row>=0;row--)
            {
                int j=row*w+x;
                var tile=Tile(x,row);
                if(tile.Water || tile.SurfaceZ.HasValue || Ridge(x,row))break;
                int datum=Datum(x,row);
                if(datum>=0 && datum!=high)break;
                elevation[j]=(short)high;
            }
        }
        void Arch(int x,int row,byte column)
        {
            int start=x-x%16-16*(column-1),right=start+80;
            int toe=column==1?(int)MathF.Round(FootY(443,row+1,x%16+.5f)):row-3;
            if(start<1 || right>=w || toe<terraceRise || row+16>=h ||
                Tile(start-1,row+16).CliffFoot!=442 || Tile(right,row).CliffFoot!=542)return;
            int low=Level(start-1,row+16);
            if(low!=Level(right,row) || low>=240)return;
            int high=Math.Min(240,low+terraceRise),lip=toe-(high-low);
            bool Dry(int i)
            {
                var tile=Tile(i%w,i/w);
                return distance[i]==0 && !tile.Deck && tile.SurfaceZ==null && tile.Material==null;
            }
            for(int y=lip;y<toe;y++)
            {
                int i=y*w+x;
                var tile=Tile(x,y);
                if(tile.Deck || tile.SurfaceZ.HasValue || tile.Material.HasValue ||
                    f.Profiles?.Sample(x,y) is not >0)continue;
                var shore=f.World.Coast?[(y/16)*columns+x/16];
                bool overBank=shore!=null && f.Underlay is { } ink &&
                    ink[i]!=0 && !WaterSurface.PaintedWater(ink[i]);
                if(!Dry(i) && !overBank)continue;
                elevation[i]=(short)(low+toe-y-1);
                face[i]=1;
                if(overBank)waterfallArchRock.Add(i);
            }
            // Carry the arch's shelf to the next authored course.
            // Its foot will use this landing when it is solved farther up.
            for(int y=lip-1;y>=Math.Max(0,lip-80);y--)
            {
                int i=y*w+x;
                if(!Dry(i) || Ridge(x,y))break;
                elevation[i]=(short)high;
                if(y%16==0 && Tile(x,y).CliffFoot!=0)break;
            }
        }
        // Solve each terrace across the map before the next one uphill.
        // A ramp's upper landing can itself support another cliff or ramp.
        for(int y=h-1;y>=0;y--)
        {
            for(int x=0;x<w;x++)
            {
                var cell=Tile(x,y);
                if(!f.FarmCliffs && cell.TaperFoot!=0 && y%16==15)
                {
                    int across=(cell.TaperFoot-1)*16+x%16;
                    int bottom=y-3;
                    int low=elevation[bottom*w+x];
                    var left=CourseFromArt(f.Profiles,x,bottom,low,CliffTaper.Rise(across,terraceRise),x-across);
                    var right=CourseFromArt(f.Profiles,x+1,bottom,low,CliffTaper.Rise(across+1,terraceRise),x-across);
                    PutCourse(x,left,right,Datum);
                    continue;
                }
                if(!f.FarmCliffs && cell.ArchFoot!=0 && y%16==15)
                {
                    Arch(x,y,cell.ArchFoot);
                    continue;
                }
                int foot=cell.CliffFoot;
                if(!f.FarmCliffs && foot!=0 && y%16==15)
                {
                    if(AttachedSide(x,y,foot,out _) ||
                       hilltop && HilltopShelfReturn(f.Area,x,y,foot))continue;
                    // At the west end of a diagonal the 369 tile can be
                    // the side of a shelf already raised by a lower wall.
                    // Only skip the rise if the two bases prove it exists.
                    if(foot==369 && y>=16)
                    {
                        int east=x-x%16+16;
                        if(east<w && (Tile(east,y-16).CliffFoot is 371 or 396 or 443) &&
                            Level(x,y)==Level(east,y)+terraceRise)continue;
                    }
                    // A side return can end just above another wall. If
                    // the adjacent walkable plateau already meets this
                    // column, the return is trim, not an extra floor.
                    if(foot is 365 or 366 or 369 or 370 && walk!=null)
                    {
                        int side=foot is 365 or 366?x-x%16+16:x-x%16-1;
                        if((uint)side<w && Level(x,y)>0 && Datum(side,y)==Level(x,y) &&
                            Datum(x,y+1)<0)continue;
                    }
                    float u=x%16+.5f,edge=FootY(foot,y+1,u);
                    int slope=foot switch {
                        371=>-2,396 when u<8=>-2,442 or 443=>-1,539 or 540=>1,_=>0
                    };
                    // Use the same half-open side of every exact 45° edge.
                    // Rounding ties to even alternates ownership and creates steps.
                    int end=slope==-2?(int)MathF.Floor(edge):(int)MathF.Round(edge);
                    Wall(x,end,terraceRise,edge-end,slope);
                    continue;
                }
                // Manual cliff hints can also describe short or irregular runs.
                if(!Ridge(x,y) || y+1<h && Ridge(x,y+1))continue;
                int start=y;
                while(start>0 && Ridge(x,start-1))start--;
                int rise=Math.Min(64,y+1-start);
                if(rise>=3)Wall(x,y+1,rise,0,0);
            }
            if(y%16==15)
            {
                ConnectRamps(y/16);
                ConnectShortTimberRamps(y/16);
            }
        }
        world.Stage=SurfaceInput.Landing;
        if(walk!=null)
        {
            // Landings are authoritative even when a decorative rock stack
            // one column away continued up behind an unrelated building.
            for(int i=0;i<walk.Length;i++)
            {
                int x=i%columns*16,y=i/columns*16;
                if(walk[i]>=0)
                {
                    for(int v=y;v<Math.Min(h,y+16);v++)
                    for(int u=x;u<Math.Min(w,x+16);u++)
                        if(face[v*w+u]==0)elevation[v*w+u]=walk[i];
                }
                int length=WalkLevels.RearLength(tiles,columns,i);
                if(length==0 || walk[i-columns]<0 || walk[i+length*columns]-walk[i-columns]!=terraceRise)
                    continue;
                int span=Math.Min(h-y,length*16);
                int low=walk[i-columns];
                float grade=terraceRise/(length*16f);
                for(int v=0;v<span;v++)
                for(int u=x;u<Math.Min(w,x+16);u++)
                    SetIncline((y+v)*w+u,low+v*grade,low+(v+1)*grade);
            }
        }
        world.Stage=SurfaceInput.Stone;
        if(!f.FarmCliffs && f.Profiles!=null)
        {
            foreach(var (i,toe) in f.Profiles.CliffCaps)
                if(!IsFace(i) && i/w<toe-terraceRise && !Tile(i%w,i/w).SurfaceZ.HasValue)
                    elevation[i]=(short)(Level(i%w,toe)+terraceRise);
            if(tiles.Any(t=>t.Cliff!=null))FitCliffLibrary(f.Profiles);
            TraceCliffs(f.Profiles);
            TrimOpenEnds(f.Profiles,f.Area.Y);
            foreach(var ramp in Ramps)
            {
                CutStair(f.Profiles,ramp,ramp.Left-1,-1,ramp.LeftFoot);
                if(ramp.RightFoot>0)
                    CutStair(f.Profiles,ramp,ramp.Right,1,ramp.RightFoot);
                if(hilltop)
                    FitHilltopStairCliff(f.Profiles,f.Area,ramp);
            }
        }
        world.Stage=SurfaceInput.Landmark;
        FitMineWalls(f);
        FitSummitEdges(f.World.SummitCollar);
        FitTunnelWalls(f.Area);
        FitBusStopBluffs(f);
        BuildDesertCliffs(f);
        if(tiles.Any(t=>t.TreehouseTread || t.TreehouseWall))
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                var tile=Tile(x,y);
                if(!tile.TreehouseTread && !tile.TreehouseWall)continue;
                int row=y+f.Area.Y;
                if(tile.TreehouseLong || tile.TreehouseWall)
                    SetIncline(y*w+x,IslandTreehouseArt.ConnectedHeight(row),IslandTreehouseArt.ConnectedHeight(row+1));
                else SetIncline(y*w+x,IslandTreehouseArt.Height(row),IslandTreehouseArt.Height(row+1));
            }
        world.Stage=SurfaceInput.Stone;
        if(!f.FarmCliffs)FitSideReturns(f.Profiles);
        if(hilltop && f.Profiles!=null)
        {
            FitHilltopNorthShelf(f.Profiles,f.Area);
            FitHilltopEastShelf(f.Profiles,f.Area);
        }
        // Resolve the whole shoreline where map layers are available.
        // Legacy snapshots only have a visible north wall.
        if(!f.FarmCliffs)
        {
            if(!tiles.Any(t=>t.FourCornersCenter))BuildRearApproaches();
            BuildGrassTurns(f.Profiles);
        }
        if(rim!=null)
        {
            foreach(int i in rim.Landings)
                if(face[i]==0)elevation[i]=MapGeometry.Lift;
        }
        world.Stage=SurfaceInput.Landmark;
        bool quarryEastSide=tiles.Any(t=>t.QuarryEastSide);
        if(quarry || quarryEastSide)FitQuarryRim(f,quarryEastSide);
        if(westGorge)FitWestGorgeSlope(f);
        if(tiles.Any(t=>t.IslandWestLanding))FitIslandWestLanding(f);
        if(tiles.Any(t=>t.ForestFarmRim))FitForestFarmRim(f);
        if(tiles.Any(t=>t.BackwoodsBand!=0))FitBackwoodsTrail(f.Area);
        if(tiles.Any(t=>t.RailBluffBand!=0))RailBluff.SurveyRailroad(f,new(this,nameof(RailBluff.SurveyRailroad)));
        world.Stage=SurfaceInput.Landing;
        FitNativeWalk(f);
        world.Stage=SurfaceInput.Shore;
        if(f.Profiles!=null || f.World.ReviewBasin!=null || f.World.Coast!=null)BuildBanks(f);
        else
        // The last span of dry artwork above exposed water is the bank.
        // A bridge edge and foreground occlusion must not create a new bank.
        foreach(int i in WaterPixels)
        {
            int y=i/w,x=i%w;
            if(y==0 || distance[i-w]!=0 || Tile(x,y).Deck)continue;
            int z=elevation[i];
            for(int d=1;d<=Math.Min(y,64);d++)
            {
                int j=i-d*w;
                if(face[j]!=0 || At(j) is not (Kind.Ground or Kind.Paving or Kind.Leaf)
                    || Tile(x,y-d).Deck || d>elevation[j]-z)break;
                elevation[j]=(short)(z+d-1);
                face[j]=1;
            }
        }
        world.Stage=SurfaceInput.Landmark;
        if(hilltop)FitHilltopCreek(f.Area);
        FitSecretGrove(f);
        FitTownTerraces(f);
        FitTownCliffCourses(f);
        if(tiles.Any(t=>t.IslandOutlet))FitIslandOutlet(f.Area);
        if(tiles.Any(t=>t.IslandTrailReturn))FitIslandTrailReturn(f);
        FitIslandCavern(f);
        if(tiles.Any(t=>t.IslandSandCrossing))FitIslandSandCrossing(f.Area);
        if(tiles.Any(t=>t.IslandEastShelf))FitIslandEastShelf(f.Area);
        if(tiles.Any(t=>t.IslandEastReturn))FitIslandEastReturn(f);
        if(tiles.Any(t=>t.QuarryShoulder))FitQuarryShoulder(f);
        if(upperQuarry)FitQuarryUpperJoin(f.Area);
        world.Stage=SurfaceInput.Crossing;
        suspensions=Array.ConvertAll(f.Suspensions,span=>new SuspensionGrade(span,
            BareSupport(span.Left-1,span.Top+span.Depth/2),BareSupport(span.Right,span.Top+span.Depth/2)));
        gorgeDecks=Array.ConvertAll(f.World.GorgeSpans,span=>(span,
            (uint)span.Bank<w && span.LaneCenter>0 && span.LaneCenter<=h
                ?BareSupport(span.Bank,span.LaneCenter):tiles.Any(t=>t.LakeGorge)?0:span.NativeLanding));
        FitGorgeFloor(f.Area);
        FitGorgeSpur(f.Area);
        world.Stage=SurfaceInput.Landing;
        if(f.Reconstruction.Calibrated)
        {
            RefitFrontStairs(f.Reconstruction,f.Profiles);
            if(f.Profiles!=null)
                foreach(var ramp in Ramps)
                {
                    JoinStairCheek(f.Profiles,ramp,ramp.Left-1,-1,ramp.LeftFoot);
                    JoinStairCheek(f.Profiles,ramp,ramp.Right,1,ramp.RightFoot);
                }
        }
        if(f.Profiles!=null)
        {
            FitVineWalls(f.Profiles);
            if(!f.FarmCliffs)
            {
                FitCliffMouths(f.Profiles);
                FitPaintedCliffReturns(f.Profiles,f.Area);
            }
        }
        world.Stage=SurfaceInput.Landmark;
        FitTownStoneSteps(f);
        FitWildernessRim(f.Area);
        FitWildernessPerimeter(f.Area);
        FitMeadowlandCliffs(f);
        FitNativeStairApproaches(f);
        FitFourCornersWest(f);
        FitFourCornersCenter(f);
        FitFourCornersPond();
        FitIslandTreehouseApproaches(f);
        FitMountainTrailCliffs(f);
        FitMountainEastCliff(f);
        FitMountainMineCliff(f);
        FitBusStopNorthCliff(f);
        FitCalderaCrown(f);
        FitNativeCliffTurns(f);
        if(f.Profiles is {WoodlandCliffEnds.Count:>0} woodlandEnds)TrimWoodlandEnds(woodlandEnds,f.Area.Y);
        FitBeachFarmEastReturn(f.Area);
        FitRiverlandRims(f);
        FitFlowerDanceCove(f);
        FitIslandSoutheastCliffs(f);
        FitTownRiverCliff(f);
        FitTownMeshes(f);
        // The festival conceals the path behind the cart with backdrop
        // tiles. Keep the strip attached to the same terrace as its apron.
        if(f.World.Maze && TileAtMap(42,8) && TileAtMap(44,9))
        {
            int grade=(int)Math.Round(Support(44*16+8-f.Area.X,10*16-f.Area.Y-1));
            for(int x=Math.Max(0,41*16-f.Area.X);x<Math.Min(w,46*16-f.Area.X);x++)
            for(int y=8*16-f.Area.Y;y<10*16-f.Area.Y;y++)
                if((uint)y<h && HilltopDry(Tile(x,y)) && !IsRamp(y*w+x) && !Bank(y*w+x) && Level(x,y)<grade)
                    SurveyLevel(x,y,grade);
        }
        bool TileAtMap(int x,int y)=>(uint)(x*16-f.Area.X)<w && (uint)(y*16-f.Area.Y)<h;
        world.Stage=SurfaceInput.Editor;
        ApplyElevationEdits(f);
        world.Stage=SurfaceInput.Stone;
        if(hilltop)FitHilltopShelves(f);
        if(!f.FarmCliffs && f.Profiles is {WetCliffs.Count:>0} coastal)FitWetCliffs(coastal);
        if(f.Profiles is {SewerGrates.Count:>0} sewer)FitSewerGrates(f,sewer);
        MatchReturnEdges();
        FitPaintedEnds(f);
        world.Stage=SurfaceInput.Shore;
        FitTidal(f);
    }

    void FinishFloor(Frame f)
    {
        FitBridgeApproach(f.Area);
        if(f.World.Fall is {Compact:true} stream)FitStreamFall(stream);
        int n=w*h;
        BuildFloor(f,0,w);
        // Distance to the bank, ignoring the bridge surface.
        for(int pass=0;pass<2;pass++)
        for(int k=0;k<n;k++)
        {
            int d=pass==0?-1:1,i=pass==0?k:n-1-k;
            if(distance[i]==0)continue;
            int m=distance[i];
            if((uint)(i+d*w)<n)m=Math.Min(m,distance[i+d*w]+1);
            if((uint)(i%w+d)<w)m=Math.Min(m,distance[i+d]+1);
            distance[i]=(byte)m;
        }
    }

    // Reuse the native terrain and water solve for successive edits in the
    // editor. Only the authored area needs a new floor and cliff field.
    internal Terrain WithEdits(Frame frame)
    {
        if(Landscape!=null && ReferenceEquals(Landscape,frame.TerrainSprites?.Landscape))
            return frame.TerrainSprites!.AnnotationsOnly?this:new Terrain(frame,tiles);
        // Do not overlay a new drawing on already fitted terrain.
        if(frame.World.Tidal!=null || frame.World.CoastalCrests!=null || frame.TerraceRise==WalkLevels.HilltopRise || hasTurf || HasElevationEdits || HasSewerGrates || frame.Profiles is {WetCliffs.Count:>0})return new Terrain(frame,tiles);
        var next=(Terrain)MemberwiseClone();
        next.world=new WorldBuilder(world);
        next.elevation=next.world.Levels;
        next.face=next.world.Forms;
        next.floor=(short[])floor.Clone();
        next.traced=new(traced);
        next.crossSlope=new(crossSlope);
        next.cliffGaps=new(cliffGaps);
        next.stairShoulderBacks=new(stairShoulderBacks);
        next.AuthoredWalls=new();
        next.rockCaps=new(rockCaps);
        next.ApplyElevationEdits(frame);
        next.FitPaintedEnds(frame);
        next.FitPortal(frame);
        next.RespectCoastEdits();
        if(next.HasElevationEdits || frame.TurfHeights!=null)
        {
            if(returnDetail.Count!=0)
            {
                next.returnDetail=returnDetail.ToDictionary(p=>p.Key,p=>(BankCell[])p.Value.Clone());
                next.MatchReturnEdges();
            }
            next.FitShoreSeams();
            next.FitFarmEdges(frame);
            next.FitGroundTiers(frame);
            next.FitCliffGrass(frame);
            int first=frame.TurfHeights==null?next.editedLeft:0,end=frame.TurfHeights==null?next.editedRight:w;
            for(int y=0;y<h;y++)Array.Clear(next.floor,y*w+first,end-first);
            next.BuildFloor(frame,first,end);
        }
        next.world.Publish();
        return next;
    }

    void BuildFloor(Frame f,int first,int end)
    {
        FillLowerBeds(first,end);
        List<int>? lowerFaces=null;
        // Store the level on the world XY grid. Negative water heights
        // let a ray to the bank hit land without hitting the water itself.
        for(int y=0;y<h;y++)
        for(int x=first;x<end;x++)
        {
            int i=y*w+x;
            var data=Tile(x,y);
            // Byte shadow columns cannot describe faces below zero.
            // Store their signed floor, even on rock spanning a wet tile.
            if((f.World.ForestBluffs || data.WildernessPerimeter) && GradedCourse(i) && Corners(i).Bottom<0)
            {
                (lowerFaces??=new()).Add(i);
                continue;
            }
            if(CoastAt(x,y) is { } mesh)
            {
                // A projected tile can begin up to one water depth north
                // of its map row. Write only its covered world texels.
                if(y%16==0)
                {
                    int offset=ShoreLevel(x,y);
                    int stop=Math.Min(16,h-y-offset);
                    for(int v=Math.Max(mesh.Level,-y-offset);v<stop;v++)
                    {
                        short bed=mesh.Floor(x%16,v);
                        int sourceRow=y+v;
                        if(bed==sbyte.MaxValue || (uint)sourceRow<h && Edited(sourceRow*w+x))continue;
                        // Where a vertical join spans two tile rows the
                        // higher lip also owns the shared shadow column.
                        if(v<0 && y>0 && CoastAt(x,y-1) is { } north && ShoreLevel(x,y-1)==offset)
                        {
                            short top=north.Floor(x%16,v+16);
                            if(top!=sbyte.MaxValue)bed=Math.Max(top,bed);
                        }
                        floor[(y+v+offset)*w+x]=(short)(bed+offset);
                    }
                }
                continue;
            }
            if(data.Water && f.World.ReviewBasin is { } pool && y+f.Area.Y>=pool.North && y+f.Area.Y<pool.South && !Edited(i))
            {
                floor[i]=pool.Floor(x+f.Area.X,y+f.Area.Y);
                continue;
            }
            if(data.Water && distance[i]!=0)
            {
                if(Bank(i) && (f.ReviewChannel || NativeRiser(i) || ShoreLevel(x,y)!=0))
                {
                    // Only a slope with forward run can be the floor.
                    // An undercut leaves the level bed beneath it open.
                    var cell=Shore(i);
                    WriteGrade(x,y,cell.Top,cell.Bottom);
                    continue;
                }
                int level=WaterLevel(x,y),row=y+level;
                if((uint)row<h)
                {
                    short bed=(short)level;
                    if(y%16==0 && y>0 && CoastAt(x,y-1) is { } north)
                    {
                        int offset=ShoreLevel(x,y-1);
                        int local=level-offset;
                        if(local is >= -16 and <0)
                        {
                            short top=north.Floor(x%16,local+16);
                            if(top!=sbyte.MaxValue)bed=Math.Max((short)(top+offset),bed);
                        }
                    }
                    floor[row*w+x]=bed;
                }
                // Fill the part of the bed hidden by the near bank.
                if(f.ReviewChannel && f.World.ReviewBasin==null && y+1<h && !OpenWater(i+w))
                    for(int r=Math.Max(0,row+1);r<=y;r++)floor[r*w+x]=(short)level;
            }
            else if(IsRamp(i) || HasCorners(i) && !GradedCourse(i))
            {
                if(Landscape!=null && CrossGrade(i))
                {
                    var c=Corners(i);
                    WriteSpan(x,y+c.Top,c.Top,y+.5f+c.Center,c.Center);
                    WriteSpan(x,y+.5f+c.Center,c.Center,y+1+c.Bottom,c.Bottom);
                }
                else
                {
                    var (a,b)=HasCorners(i)?(Corners(i).Top,Corners(i).Bottom):Edges(i);
                    WriteGrade(x,y,a,b);
                }
            }
            else if(!IsFace(i) && elevation[i]!=0)
            {
                int row=(int)MathF.Floor(y+.5f+Height(i));
                if((uint)row<h)
                {
                    floor[row*w+x]=elevation[i];
                    TrailClearance(row*w+x,elevation[i]);
                }
            }
        }
        // A steep crossing projects onto fewer rows than the water depth.
        // Stamp actual rock last so the downstream bed cannot bury the face.
        if(lowerFaces!=null)
            foreach(int i in lowerFaces)
            {
                var cell=Corners(i);
                int x=i%w,y=i/w;
                // The upper plane is behind the first eight rows of
                // rock in the art. Extend it up to the world-space lip.
                if(Tile(x,y).Water && (y==0 || !GradedCourse(i-w)))
                {
                    int lip=(int)MathF.Round(y+cell.Top);
                    for(int row=Math.Max(0,lip+DefaultWater);row<Math.Min(lip,h);row++)
                        floor[row*w+x]=(short)(cell.Top+DefaultWater);
                }
                WriteGrade(x,y,cell.Top,cell.Bottom);
            }
        // The lower ground runs under the projection of the rear cut.
        // Give that hidden interval the same floor as the orbit mesh.
        foreach(var (i,shelf) in stairShoulderBacks)
        {
            int x=i%w,y=i/w;
            if(x<first || x>=end || !StairShoulderBack(i))continue;
            float bottom=HasCorners(i-w)?Corners(i-w).Bottom:
                IsRamp(i-w)?Edges(i-w).Bottom:Height(i-w);
            int start=Math.Max(0,y+(int)MathF.Ceiling(bottom-.5f));
            if(StairFloor(i,out var strip))
            {
                // The vertical line through a pixel center crosses the
                // actual A-C diagonal, including the final clipped quad.
                for(int k=0;k<strip.Count;k++)
                {
                    var (a,b,c,d)=strip.Quad(k);
                    var firstEdge=(a+b)*.5f;
                    var middle=(a+c)*.5f;
                    var lastEdge=(c+d)*.5f;
                    WriteSpan(x,firstEdge.Y,firstEdge.Z,middle.Y,middle.Z);
                    WriteSpan(x,middle.Y,middle.Z,lastEdge.Y,lastEdge.Z);
                }
            }
            else for(int row=start;row<Math.Min(h,y+shelf);row++)
                floor[row*w+x]=(short)MathF.Floor(bottom);
        }

        foreach(var (i,low) in farmBacks)
        {
            int x=i%w,y=i/w;
            if(x<first || x>=end)continue;
            for(int row=Math.Max(0,y+low);row<Math.Min(h,y+elevation[i]);row++)
                floor[row*w+x]=low;
        }

        if(f.World.ForestBluffs && HasElevationEdits)
            FitDrainLip(f.Reconstruction.Calibrated?f.Reconstruction.CliffRise:WalkLevels.Rise,shadow:true);
        WriteSideFloor();
        WriteWetCliffFloor(first,end);
        WriteRiverlandCapFloor(first,end);
        WriteIslandOutletShell(f.Area,first,end);
        WriteShoreSeamFloor(first,end);
        OpenPortal(f,first,end);
        OpenCliffMouths(first,end);
        void WriteGrade(int x,int y,float a,float b)=>WriteSpan(x,y+a,a,y+1+b,b);
        void WriteSpan(int x,float start,float a,float finish,float b)
        {
            int row=Math.Max(0,(int)MathF.Ceiling(start-.5f));
            for(;row<h && row+.5f<finish;row++)
                floor[row*w+x]=(short)MathF.Floor(a+(b-a)*((row+.5f-start)/(finish-start)));
        }
    }

    public TileInfo Tile(int x,int y)=>tiles[y/16*columns+x/16];
    public int Level(int x,int y)=>elevation[Math.Clamp(y,0,h-1)*w+Math.Clamp(x,0,w-1)];
    public int FloorAt(int i)=>floor[i];
    internal bool BlocksFloor(int i,float height)=>floor[i]>height &&
        (!cliffGaps.TryGetValue(i,out var gap) || !gap.Contains(height));
    internal bool UnderCliffLip(int i,float height)=>cliffGaps.TryGetValue(i,out var gap) && gap.Contains(height);
    internal bool ClearsCliffLip(int i,float low,float high)=>cliffGaps.TryGetValue(i,out var gap) &&
        low>=gap.Bottom && high<=gap.Top;
    // This slab already has a solid and painted geometry in MapGeometry.
    // Keep its height for joining the approach and anchoring objects.
    internal bool ExistingShelf(int i)=>!Edited(i) && rim?.Landings.Contains(i)==true;
    internal bool CapCoversNativeFloor(int x,int y,float previous,float next)
    {
        if(!nativeLandings || previous<=next)return false;
        // The horizontal upper cap projects back by the height drop.
        // Close the seam on the painted row if that cap would cover a
        // portion of the measured lower landing.
        int start=Math.Max(0,(int)MathF.Ceiling(y+next-previous));
        for(int row=start;row<y;row=(row/16+1)*16)
            if(Tile(x,row).NativeWalk is short datum && datum<previous &&
                !IsFace(row*w+x) && Height(row*w+x)<previous)return true;
        return false;
    }
    public bool FloorEdge(int i)
    {
        int x=i%w;
        return (x>0 && floor[i-1]!=floor[i]) || (x<w-1 && floor[i+1]!=floor[i]) ||
               (i>=w && floor[i-w]!=floor[i]) || (i+w<floor.Length && floor[i+w]!=floor[i]);
    }
    // Fit after the landings have been solved. The two rock contours
    // may move, while the two surrounding ground levels must not.
    Dictionary<int,(float Top,float Bottom)> traced=new();
    public bool Traced(int i)=>face[i] is 8 or 10 or 12;
    public bool Knot(int i)=>face[i] is 10 or 12;
    public (float Top,float Bottom) Edges(int i)=>traced[i];

    // Build from horizontal cuts in world space. The first two units
    // drop vertically from the exact pixel rim. Return to the common
    // wall plane within the shoulder, then taper only the base to the toe.
    // Project these knots once. Height and orbit use the same segments.
    readonly record struct Rock(int Lip,int Toe,float High,float Low,float Plane)
    {
        // Work in projected rows. Give an undercut enough run to keep
        // Z decreasing, even at the deepest chip. The two short facets
        // approach the common plane with a decreasing depth gradient.
        float Upper=>Lip+High-Plane;
        float Lower=>Toe+Low-Plane;
        static int Reach(float retreat)=>Math.Max(6,(int)MathF.Ceiling(2*retreat+2));
        public int Shoulder=>Lip+2+Reach(-Upper);
        public int Base=>Toe-Reach(Lower);
        public bool Knot(int row)=>row==Lip || row==Lip+2 || row==Shoulder || row==Base ||
            2*row==Lip+2+Shoulder || 2*row==Base+Toe;

        static float Fade(float t)=>t<.5f?1-1.5f*t:.5f*(1-t);
        public float Weight(int row)
        {
            if(row<=Lip+2 || row>=Toe)return 0;
            if(row<Shoulder)return 1-Fade((row-Lip-2f)/(Shoulder-Lip-2));
            if(row>Base)return 1-Fade((Toe-row)/(float)(Toe-Base));
            return 1;
        }
        public float Z(int row)
        {
            if(row>=Toe)return Low;
            if(High>Low && Toe-Lip>1.09f*(High-Low))
                return Low+RockSection.FromFront(Lip,Toe,Low,High,Plane).Height(row);
            if(row<=Lip+2)return High-Math.Max(0,row-Lip);
            return Plane-row+(row<Shoulder?Upper:Lower)*(1-Weight(row));
        }
    }

    void StoneRow(int i,Rock rock,int y)
    {
        float a=rock.Z(y),b=rock.Z(y+1);
        face[i]=rock.Knot(y)?(byte)12:(byte)8;
        traced[i]=(a,b);
        elevation[i]=(short)MathF.Floor((a+b)*.5f);
    }

    // Width of a diagonal strip in Y, measured at row boundaries. At
    // a painted edge the column ends square. Only its middle retains
    // the original oblique wall, including the fractional centre.
    Dictionary<int,float> crossSlope=new();
    public float CrossSlope(int i)=>crossSlope.GetValueOrDefault(i);

    void TraceCliffs(SpriteProfiles art)
    {
        for(int y=15;y<h;y+=16)
        for(int x=0;x<w;x++)
        {
            int foot=Tile(x,y).CliffFoot;
            if(foot==0)continue;
            float edge=FootY(foot,y+1,x%16+.5f);
            int end=foot is 371 or 396?(int)MathF.Floor(edge):(int)MathF.Round(edge);
            int start=end-terraceRise;
            if(start<=0 || end>=h || GradedCourse((end-terraceRise/2)*w+x) ||
                !art.Trace(x,start,end,out int lip,out int toe))continue;
            float slope=Slope((end-terraceRise/2)*w+x);
            // An opaque strip continuing into unrelated tiles provides no
            // contour evidence. Retain the exact authored diagonal there.
            if(slope!=0 && (art.Sample(x,toe)!=0 ||
                art.Sample(x,lip-1)!=0 && !art.Turf(x,lip-1)))continue;
            int low=Level(x,end),high=Level(x,start-1);
            if(high-low!=terraceRise || lip<=0 || toe>=h)continue;
            int first=Math.Min(lip,start),last=Math.Max(toe,end);
            bool safe=true;
            for(int j=first;j<last;j++)
            {
                int i=j*w+x;
                var tile=Tile(x,j);
                if(tile.Water || tile.Deck || tile.SurfaceZ.HasValue || tile.Material!=null ||
                    HasCorners(i) || Traced(i) || IsRamp(i) || IsFace(i)!=(j>=start && j<end)){safe=false;break;}
            }
            if(!safe)continue;
            var rock=new Rock(lip,toe,high,low,end+low);
            if(rock.Shoulder>=rock.Base)continue;
            for(int j=first;j<last;j++)
            {
                int i=j*w+x;
                if(j<lip || j>=toe){face[i]=0;elevation[i]=(short)(j<lip?high:low);}
                else if(slope==0)StoneRow(i,rock,j);
                else
                {
                    // Keep the middle at the surveyed subpixel depth.
                    // Interpolate to the plumb cap and the exposed toe.
                    float u=rock.Weight(j),v=rock.Weight(j+1);
                    float a=rock.Z(j)+(edge-end)*u,b=rock.Z(j+1)+(edge-end)*v;
                    face[i]=rock.Knot(j)?(byte)12:(byte)8;
                    traced[i]=(a,b);
                    elevation[i]=(short)MathF.Floor((a+b)*.5f);
                    if(u!=0)crossSlope[i]=slope*u;
                }
            }
        }
    }

    // Trace inward from open air. Ignore detached pebbles on the dirt
    // but bridge a single missing texel within a continuous rock run.
    static int Margin(SpriteProfiles art,int edge,int step,int y,WoodlandCliffEnd? full=null,int origin=0)
    {
        int start=16,gap=0;
        for(int d=15;d>=0;d--)
        {
            int x=edge+step*d;
            bool opaque=full==null?art.Sample(x,y)!=0:full.Opaque(x-full.Left,y+origin);
            if(opaque){start=d;gap=0;}
            else if(++gap>=2 && start<16)break;
        }
        return start;
    }

    // A freestanding return has no stair tile to mark the void. Require a
    // verified end stack with a dry, passable path beside it and solid
    // art on its inner side. Only trim the silhouette on the exposed side.
    void TrimOpenEnds(SpriteProfiles art,int origin)
    {
        for(int row=4;row<h/16;row++)
        for(int col=0;col<w/16;col++)
        {
            int bottom=(row+1)*16,span=terraceRise+20,top=bottom-span;
            int step=Tile(col*16,bottom-1).CliffFoot switch {541=>1,544=>-1,_=>0};
            if(step==0 || top<1 || bottom+origin==WoodlandCliffEnd.Bottom &&
                art.WoodlandCliffEnds.Any(site=>site.Left==col*16))continue;
            int edge=col*16+(step==1?0:15),outer=edge-step;
            if((uint)outer>=w || Ramps.Any(r=>r.Left-1==edge || r.Right==edge))continue;
            int low=Level(outer,bottom-8);
            bool open=true;
            for(int y=top;y<bottom;y+=16)
            {
                var t=Tile(outer,y);
                if(!t.Walkable || t.Water || t.Deck || t.Stair!=0 || t.Material!=null ||
                    t.SurfaceZ.HasValue || Level(outer,y+8)!=low){open=false;break;}
            }
            if(!open)continue;
            var margin=new int[span];
            int support=0;
            for(int y=top;y<bottom;y++)
            {
                int d=Margin(art,edge,step,y);
                margin[y-top]=d;
                if(d<=8)support++;
            }
            if(support<span*3/5)continue;
            for(int d=0;d<16;d++)
            {
                int x=edge+step*d;
                if(Level(x,top-1)!=low+terraceRise || Level(x,bottom-1)!=low)continue;
                bool safe=true;
                for(int y=top;y<bottom;y+=16)
                {
                    var t=Tile(x,y);
                    if(t.Water || t.Deck || t.Walkable || t.SurfaceZ.HasValue ||
                        t.Material.HasValue || t.Stair!=0){safe=false;break;}
                }
                if(!safe)continue;
                int toe=bottom;
                while(toe>top && art.Sample(x,toe-1)==0)toe--;
                TrimOpenEndColumn(x,d,top,bottom,toe,low,margin);
            }
        }
    }
    // Sample the same complete seasonal mask even when a crop
    // leaves the turf lip outside the frame.
    void TrimWoodlandEnds(SpriteProfiles art,int origin)
    {
        int bottom=WoodlandCliffEnd.Bottom-origin,span=terraceRise+20,top=bottom-span;
        if(bottom<=0 || span>80)return;
        int first=Math.Max(0,top),end=Math.Min(h,bottom);
        foreach(var full in art.WoodlandCliffEnds)
        {
            int edge=full.Left+(full.Step<0?15:0),outer=edge-full.Step;
            if(bottom<=h && Tile(edge,bottom-1).CliffFoot!=full.Foot)continue;
            int low=Level(outer,Math.Clamp(bottom-8,0,h-1));
            bool Dry(int x,int y)=>HilltopDry(Tile(x,y)) && Tile(x,y).Stair==0;
            bool dry=true;
            for(int y=first;y<end;y+=16)
                if(!Dry(outer,y) || !Tile(outer,y).Walkable){dry=false;break;}
            if(!dry)continue;

            var margin=new int[span];
            for(int row=0;row<span;row++)margin[row]=Margin(art,edge,full.Step,row+top,full,origin);
            if(margin.Count(d=>d<=8)<span*3/5)continue;
            for(int d=0;d<16;d++)
            {
                int x=edge+d*full.Step;
                if(bottom<=h && Level(x,bottom-1)!=low)continue;
                bool safe=true;
                for(int y=first;y<end;y+=16)
                    if(!Dry(x,y)){safe=false;break;}
                if(!safe)continue;
                int toe=bottom;
                while(toe>top && !full.Opaque(x-full.Left,toe-1+origin))toe--;
                TrimOpenEndColumn(x,d,top,bottom,toe,low,margin);
            }
        }
    }

    void TrimOpenEndColumn(int x,int sideOffset,int top,int bottom,int toe,int low,int[] margin)
    {
        // A detached patch belongs to the low landing. Follow the
        // painted edge without extending the higher shelf over it.
        int first=Array.FindIndex(margin,d=>d>sideOffset);
        if(first<0 || first>=margin.Length*4/5)return;
        for(int y=top+first;y<bottom && y<h;y++)
        {
            int i=y*w+x;
            if(y>=0)traced.Remove(i);
            if(y>=toe || margin[y-top]>sideOffset)
            {
                if(y>=0)
                {
                    face[i]=13;
                    elevation[i]=(short)low;
                }
                continue;
            }

            int stop=y+1;
            while(stop<toe && margin[stop-top]<=sideOffset)stop++;
            int plane=bottom-4;
            int rise=Math.Min(terraceRise,stop-y);
            var side=new Rock(y,stop,low+rise,low,plane+low);
            bool flush=stop-y>=24 && stop<=plane && stop>=bottom-16 && side.Shoulder<side.Base;
            for(int row=Math.Max(0,y);row<Math.Min(h,stop);row++)
            {
                int j=row*w+x;
                if(flush)StoneRow(j,side,row);
                else if(stop-row>terraceRise)
                {
                    face[j]=0;
                    elevation[j]=(short)(low+terraceRise);
                    traced.Remove(j);
                }
                else SetSpur(j,low+stop-row);
            }
            y=stop-1;
        }
    }

    public bool CutGround(int i)=>face[i]==13;

    // The end caps overlap the stair art by up to one tile. Trace each
    // row outward from the opening so isolated holes inside the rock
    // cannot punch through to the path. Missing art keeps the solved wall.
    void CutStair(SpriteProfiles art,GroundRamp ramp,int edge,int step,int foot)
    {
        int start=foot-(ramp.Shelf-ramp.Low),top=ramp.Top;
        int bottom=Math.Min(h,foot+4);
        if(top<1 || foot>=h || edge+15*step<0 || edge+15*step>=w)return;
        var opening=new int[bottom-top];
        int observed=0;
        for(int y=top;y<bottom;y++)
        {
            int d=Margin(art,edge,step,y);
            opening[y-top]=d;
            if(y>=start && y<foot && d<16)observed++;
        }
        if(observed<(foot-start)*.75f)return;
        // Some sheets have no separate shoulder above the first stone.
        // Extend the first measured width back to the top of the stairs.
        int first=Array.FindIndex(opening,d=>d<16);
        Array.Fill(opening,opening[first],0,first);
        for(int d=0;d<16;d++)
        {
            int x=edge+step*d;
            bool safe=true;
            for(int y=top;y<bottom;y++)
            {
                var t=Tile(x,y);
                if(t.Water || t.Deck || t.SurfaceZ.HasValue || t.Material.HasValue || IsRamp(y*w+x))
                {safe=false;break;}
            }
            if(!safe || Level(x,top-1)!=ramp.Shelf || Level(x,bottom-1)!=ramp.Low)continue;
            // Read the rounded grass lip independently from the base.
            int lip=art.Lip(x,top,Math.Min(bottom,start+10),start);
            int toe=bottom;
            // Follow this column's own toe, even when a protruding rock
            // closer to the stair hides a recess in a horizontal scan.
            while(toe>lip && art.Sample(x,toe-1)==0)toe--;
            // A column completely outside the rock stays on the incline.
            // Otherwise let the rock meet the same grade at its last pixel.
            float Floor(float y)=>Math.Clamp(ramp.Z(y),ramp.Low,ramp.Shelf);
            var rock=new Rock(lip,toe,ramp.Shelf,ramp.Low,foot+ramp.Low);
            // A ledge reappearing below an opening has its own front.
            // Seat it at the bottom of that run, then cut straight up.
            // Extending the crest through a notch would cover the steps.
            float? front=null;
            Rock? side=null;
            // If the upper cap ends over a tread, the opening below it
            // also limits the depth of the plateau seen from overhead.
            // Project that tread back to the high landing before cutting.
            int notch=Array.FindIndex(opening,v=>v>d);
            // A full column beside an opening is still the same wall.
            // Only recut stone where a tread interrupts its silhouette.
            if(Tile(x,bottom-1).Cliff!=null && GradedCourse((foot-18)*w+x) &&
                (notch<0 || top+notch>=toe))continue;
            if(notch>0 && top+notch<ramp.Bottom)
            {
                float seat=top+notch+Floor(top+notch);
                // Allow a small horizontal stone lip. A deep overhang
                // would fill the opening above the tread in plan view.
                front=Math.Clamp(lip+ramp.Shelf,seat,seat+3);
            }
            for(int y=top;y<bottom;y++)
            {
                int i=y*w+x;
                traced.Remove(i);
                if(opening[y-top]>d || y>=toe)
                {
                    if(y>=ramp.Bottom){face[i]=0;elevation[i]=(short)ramp.Low;}
                    else SetIncline(i,Floor(y),Floor(y+1));
                }
                else
                {
                    if(y>top && opening[y-top-1]>d)
                    {
                        int stop=y+1;
                        while(stop<toe && opening[stop-top]<=d)stop++;
                        front=stop+Floor(stop);
                        // Side art can disappear and resume on the next
                        // tread. Never carry a notch down into the wall.
                        int planeY=foot+ramp.Low;
                        int high=Math.Min(ramp.Shelf,stop+ramp.Low-y);
                        var run=new Rock(y,stop,high,ramp.Low,planeY);
                        side=stop<=foot && stop>=ramp.Bottom && stop-y>=24 && run.Shoulder<run.Base?run:null;
                    }
                    if(side is Rock exposed)StoneRow(i,exposed,y);
                    else if(front is float plane)
                    {
                        float a=Math.Min(ramp.Shelf,plane-y),b=Math.Min(ramp.Shelf,plane-y-1);
                        if(a==b){face[i]=0;elevation[i]=(short)a;}
                        else {face[i]=10;traced[i]=(a,b);elevation[i]=(short)MathF.Floor((a+b)*.5f);}
                    }
                    else if(y<lip){face[i]=0;elevation[i]=(short)ramp.Shelf;}
                    else if(rock.Shoulder<rock.Base)StoneRow(i,rock,y);
                    else
                    {
                        // A thin spur has no interior to blend into.
                        float a=toe+Floor(toe)-y;
                        if(a>ramp.Shelf){face[i]=0;elevation[i]=(short)ramp.Shelf;}
                        else SetSpur(i,a);
                    }
                }
            }
        }
    }

    void SetSpur(int i,float a)
    {
        face[i]=10;
        traced[i]=(a,a-1);
        elevation[i]=(short)MathF.Floor(a-.5f);
    }

    public bool IsFace(int i)=>face[i] is >=1 and <=5 or 8 or 9 or 10 or 12 or 16;
    // Share exact row boundaries between the light field, actor anchors
    // and the rotated mesh. Only actual stair pixels need fractional storage.
    void SetIncline(int i,float a,float b)
    {
        rockCaps.Remove(i);
        traced[i]=(a,b);
        elevation[i]=(short)MathF.Floor((a+b)*.5f);
        face[i]=6;
    }
    public bool IsRamp(int i)=>face[i]==6;
    public Vector3 RampNormal(int i)
    {
        var (a,b)=Edges(i);
        return Vector3.Normalize(new Vector3(0,a-b,1-(a-b)));
    }
    public float Height(int i)=>GradedCourse(i)?CourseHeight(i):HasCorners(i)?Corners(i).Center:Traced(i)||IsRamp(i)?(traced[i].Top+traced[i].Bottom)*.5f:elevation[i]+(face[i] switch {0 or 11 or 13=>0,1=>.5f,2 or 4=>.25f,9=>1,_=>.75f});
    // Actor feet and sprite fronts are boundaries, not texel centers.
    public float Support(int x,int foot)
    {
        foreach(var bridge in suspensions)
            if(bridge.Span.ContainsFoot(x,foot))return bridge.Deck(x+.5f);
        foreach(var (span,height) in gorgeDecks)
            if(span.IncludesFoot(x,foot))return height;
        // A board gap transmits light to the water. Feet still stand
        // on the single collision plane of a verified timber crossing.
        if((uint)x<w && (uint)(foot-1)<h && Tile(x,foot-1) is {Deck:true} deck &&
            (deck.TimberDeck || deck.BeachPier))
            return deck.SurfaceZ??0;
        if(farmFeet.Count!=0 && (uint)x<w && farmFeet.TryGetValue((foot-1)*w+x,out short low))return low;
        return BareSupport(x,foot);
    }

    (GorgeSpan Span,float Height)[] gorgeDecks=Array.Empty<(GorgeSpan,float)>();
    internal float? GorgeFoundation(int left,int front)
    {
        foreach(var (span,height) in gorgeDecks)
            if(span.Left==left && span.Bottom==front)
                return height-GorgeBridge.BoardTop;
        return null;
    }

    SuspensionGrade[] suspensions=Array.Empty<SuspensionGrade>();
    internal SuspensionGrade? SuspensionAt(int left,int front)
    {
        foreach(var bridge in suspensions)
            if(bridge.Span.Left==left && bridge.Span.Bottom==front)return bridge;
        return null;
    }

    float BareSupport(int x,int foot)
    {
        int i=Math.Clamp(foot-1,0,h-1)*w+Math.Clamp(x,0,w-1);
        if(GradedCourse(i))return CourseEdges(i).Bottom;
        if(HasCorners(i))return Corners(i).Bottom;
        if(foot>0 && foot<h)
        {
            if(IsRamp(i+w))return Edges(i+w).Top;
            if(CutGround(i+w) && Tile(x,foot).CliffOpening)return elevation[i+w];
        }
        return IsRamp(i)||Traced(i)?Edges(i).Bottom:elevation[i];
    }
    public float Slope(int i)=>face[i] switch {2 or 3=>-.5f,4 or 5=>.5f,9=>-1,_=>0};
    public Vector3 FaceNormal(int i)
    {
        if(GradedCourse(i))
        {
            if(ReturnDetail(i) is not { } parts)return Corners(i).Normal;
            var n=parts[parts.Length/2].Normal;
            if((parts.Length&1)==0)n+=parts[parts.Length/2-1].Normal;
            return Vector3.Normalize(new Vector3(n.X*parts.Length,n.Y,n.Z));
        }
        if(!Traced(i))return Vector3.Normalize(new Vector3(-Slope(i),1,0));
        var (a,b)=Edges(i);
        float slope=(CrossSlope(i)+CrossSlope(i+w))*.5f;
        return Vector3.Normalize(new Vector3(-slope*(a-b),a-b,1+b-a));
    }
    public int ShoreDistance(int i)=>distance[i];
    public bool Visible(int i)=>OpenWater(i) && !Bank(i);
    internal bool OpenWater(int i)=>distance[i]>0 && !Plank(i) && Tile(i%w,i/w).Water && !(Edited(i) && IsFace(i));
    public void Apply(Scene s)
    {
        for(int i=0;i<w*h;i++)
        {
            var kind=s.Frame.Sprites[s.Frame.Owner[i]].Kind;
            int x=i%w,y=i/w;
            if(IsFace(i) && !SideCell(i))
            {
                if(Traced(i) || GradedCourse(i))
                {
                    var (a,b)=GradedCourse(i)?CourseEdges(i):Edges(i);
                    float start=y+a,end=y+1+b;
                    int first=(int)MathF.Ceiling(MathF.Min(start,end)-.5f);
                    int last=(int)MathF.Ceiling(MathF.Max(start,end)-.5f)-1;
                    if(last<first)
                    {
                        // A vertical face belongs to the last rock cell.
                        // The cell in front must stay open to grazing rays.
                        if(end>=start)StampFace(s,x,(int)MathF.Floor(start-.5f),a);
                    }
                    else
                    {
                        for(int row=Math.Max(0,first);row<=Math.Min(h-1,last);row++)
                        {
                            float t=(row+.5f-start)/(end-start);
                            float height=a+(b-a)*t;
                            if(end<start)
                            {
                                // A projecting lip can cover a lower toe
                                // without filling the open air between them.
                                int column=row*w+x;
                                float lower=floor[column];
                                cliffGaps.TryAdd(column,new(lower<height?lower:0,height));
                            }
                            else StampFace(s,x,row,height);
                        }
                    }
                }
                else
                {
                    int baseY=y+1+elevation[i]+(face[i]==9?1:0);
                    if((uint)(baseY-1)<h)
                    {
                        int edge=(baseY-1)*w+x;
                        if(Height(i)>s.Blockers[edge]){
                            s.Blockers[edge]=(byte)MathF.Ceiling(Height(i));s.BlockerOwner[edge]=ShadowOwner;
                        }
                    }
                }
            }
            if(IsFace(i) && y+1<h && CutGround(i+w) && Tile(x,y+1).MineCeiling)
            {
                // The upper cliff ends at the open passage. Keep the
                // lintel's lower edge in the visibility column.
                float bottom=HasCorners(i)?Corners(i).Bottom:Traced(i)?Edges(i).Bottom:Height(i)-.5f;
                int edge=(int)MathF.Floor(y+1+bottom);
                for(int row=Math.Max(0,edge-1);row<=Math.Min(edge,h-1);row++)
                    s.OpenTerrainBelow(row*w+x,bottom);
            }
            if(Landscape!=null && (s.Ground[i] || s.Proxies[s.Frame.Owner[i]].Form is Form.Cliff or Form.Plateau)
                && LayerAt(x,y,out var layer))
            {
                s.Height[i]=Height(i);
                s.Ground[i]=!IsFace(i);
                var n=IsFace(i)?FaceNormal(i):IsRamp(i)?RampNormal(i):HasCorners(i)?Corners(i).Normal:Vector3.UnitZ;
                int pixel=LayerPixel(x,y);
                s.SurfaceNormal[i]=n;
                s.Normal[i]=layer.Relief(pixel,n);
                s.Materials[i]=Scene.ReviewMaterial(layer.MaterialKind(IsRamp(i)),layer.Color(pixel));
            }
            else if((Edited(i) || Landscape!=null && !Bank(i) && distance[i]==0 && !Plank(i) &&
                (kind==Kind.Ridge || IsFace(i) || s.Proxies[s.Frame.Owner[i]].Form is Form.Cliff or Form.Plateau)) && (s.Ground[i] || s.Proxies[s.Frame.Owner[i]].Form is Form.Cliff or Form.Plateau))
            {
                s.Height[i]=Height(i);
                s.Ground[i]=!IsFace(i);
                var n=IsFace(i)?FaceNormal(i):IsRamp(i)?RampNormal(i):HasCorners(i)?Corners(i).Normal:Vector3.UnitZ;
                s.SurfaceNormal[i]=n;
                s.Normal[i]=s.Ground[i]?n:RockMaterialNormal(s.Frame,x,y,n);
            }
            else if(Bank(i) && s.Ground[i])
            {
                s.Ground[i]=false;
                s.Height[i]=Height(i);
                var n=s.SurfaceNormal[i]=Shore(i).Normal;
                s.Normal[i]=BankNormal(s,i,x,y,n);
                s.Materials[i]=new Material(0,.87f);
            }
            else if(CrossGrade(i) && (s.Ground[i] || !s.Frame.SeparateFarmCliffs && kind==Kind.Ridge))
            {
                // A painted ridge can be part of a fitted grass grade.
                // Preserve its fractional surface when classifying it as ground.
                var detail=s.Ground[i]?s.Normal[i]:Vector3.UnitZ;
                s.Ground[i]=true;
                s.Height[i]=Height(i);
                var n=s.SurfaceNormal[i]=Corners(i).Normal;
                s.Normal[i]=Vector3.Normalize(n+(detail-Vector3.UnitZ)*.24f);
            }
            else if(IsFace(i) && (s.Ground[i] || kind==Kind.Ridge))
            {
                s.Ground[i]=false;
                s.Height[i]=Height(i);
                var n=s.SurfaceNormal[i]=FaceNormal(i);
                s.Normal[i]=RockMaterialNormal(s.Frame,x,y,n,
                    n.X>.52f && Tile(x,y).IslandTrailReturn || n.X<-.52f && Tile(x,y).IslandEastReturn);
                s.Materials[i]=new Material(0,.84f);
            }
            else if(!s.Frame.SeparateFarmCliffs && kind==Kind.Ridge)
            {
                s.Ground[i]=true;
                s.Height[i]=elevation[i];
                s.Normal[i]=s.SurfaceNormal[i]=Vector3.UnitZ;
            }
            else if(s.Ground[i] && IsRamp(i))
            {
                s.Height[i]=Height(i);
                var n=s.SurfaceNormal[i]=RampNormal(i);
                var detail=s.Normal[i];
                s.Normal[i]=Vector3.Normalize(n+new Vector3(detail.X,n.Z*detail.Y,-n.Y*detail.Y)*.38f);
            }
            else if(s.Ground[i])
            {
                s.Height[i]=elevation[i];
                if(NativeCap(x,y))s.Normal[i]=s.SurfaceNormal[i]=Vector3.UnitZ;
            }
            else if(s.Frame.World.Signs.TryGetValue(s.Frame.Owner[i],out var sign))
                s.Height[i]+=Support(sign.AnchorX,sign.AnchorY);
            else
            {
                var proxy=s.Proxies[s.Frame.Owner[i]];
                s.Height[i]+=s.TerrainSupport(proxy);
            }
        }
        foreach(var (i,tuft) in CliffGrass)
        {
            int x=i%w,y=i/w;
            int root=(int)MathF.Floor(y+.5f+Height(i));
            int tip=(int)MathF.Floor(y+.5f+tuft.Center);
            for(int row=root;row<=tip;row++)StampFace(s,x,row,Height(i)+row-root);
            if(s.Frame.Sprites[s.Frame.Owner[i]].Kind is not (Kind.Ground or Kind.Ridge))continue;
            s.Height[i]=tuft.Center;
            s.SurfaceNormal[i]=s.Normal[i]=tuft.Normal;
            s.Materials[i]=new Material(0,.9f);
        }
    }

    void StampFace(Scene scene,int x,int row,float height)
    {
        if((uint)row>=h)return;
        int index=row*w+x;
        if(cliffGaps.TryGetValue(index,out var gap) && height<gap.Top && height>gap.Bottom)
            cliffGaps[index]=new(height,gap.Top);
        if(height<=scene.Blockers[index])return;
        scene.Blockers[index]=(byte)Math.Clamp((int)MathF.Ceiling(height),0,255);
        scene.BlockerOwner[index]=ShadowOwner;
        TrailClearance(index,Math.Max(height,floor[index]));
    }

    Vector3 RockMaterialNormal(Frame frame,int x,int y,Vector3 normal,bool side=false)
    {
        if(caveMass!=null && CaveFace(y*w+x))
            return CaveBoulders.Detail(caveMass,w+1,y*(w+1)+x,normal);
        if(frame.Profiles?.CaveEntryInk is { } cave)
            return cave.RockNormal(x+frame.Area.X,y+frame.Area.Y,normal,side);
        if(frame.Profiles?.CalderaCrownInk is { } crown)
        {
            int col=x+frame.Area.X-CalderaCrown.Left,row=y+frame.Area.Y-CalderaCrown.Top;
            if(crown.Sample(col,row)!=0)return crown.RockNormal(col,row,normal,side);
        }
        if(Tile(x,y).RailBluffBand!=0 && frame.Profiles?.RailroadCliffs is { } ink)
            return ink.RockNormal(x+1,y+frame.Area.Y,normal);
        if(frame.Profiles is {SewerCliff:{ } cliff,SewerApron:{ } apron})
        {
            var area=cliff.ForestArea(frame.Area);
            int col=x+area.X-SewerCliff.ApronInkLeft,row=y+area.Y-SewerCliff.ApronInkTop;
            if((uint)col<SewerCliff.ApronInkRight-SewerCliff.ApronInkLeft &&
                (uint)row<SewerCliff.ApronInkBottom-SewerCliff.ApronInkTop)
                return apron.Turf(col,row)?normal:apron.RockNormal(col,row,normal,side);
        }
        if(frame.Profiles?.BusStopNorthInk is { } north)
        {
            int col=x+frame.Area.X-BusStopNorthCliff.Left,row=y+frame.Area.Y;
            if((uint)col<BusStopNorthCliff.Right-BusStopNorthCliff.Left && (uint)row<BusStopNorthCliff.Bottom)
                return north.Turf(col,row)?normal:north.RockNormal(col,row,normal,side||MathF.Abs(normal.X)>.52f);
        }
        if(frame.Profiles?.IslandSoutheastInk is { } cove)
        {
            int col=x+frame.Area.X-IslandSoutheastCliffs.ReliefLeft,row=y+frame.Area.Y-IslandSoutheastCliffs.ReliefTop;
            if((uint)col<IslandSoutheastCliffs.ReliefWidth && (uint)row<IslandSoutheastCliffs.ReliefHeight)
                return cove.Turf(col,row)?normal:cove.RockNormal(col,row,normal,side||MathF.Abs(normal.X)>.52f);
        }
        if(frame.Profiles?.MountainMineInk is { } mine)
        {
            int col=x+frame.Area.X-MountainMineCliff.Left,row=y+frame.Area.Y;
            if((uint)col<MountainMineCliff.Right-MountainMineCliff.Left && (uint)row<MountainMineCliff.Bottom)
                return mine.Turf(col,row)?normal:mine.RockNormal(col,row,normal,side||MathF.Abs(normal.X)>.52f);
        }
        if(frame.Profiles?.MountainEastInk is { } mountain)
        {
            int col=x+frame.Area.X-MountainEastCliff.Left,row=y+frame.Area.Y;
            if((uint)col<MountainEastCliff.Right-MountainEastCliff.Left && (uint)row<MountainEastCliff.Bottom)
                return mountain.Turf(col,row)?normal:mountain.RockNormal(col,row,normal,side||MathF.Abs(normal.X)>.52f);
        }
        if(frame.Profiles?.TownRiverInk is { } river)
        {
            int col=x+frame.Area.X-TownRiverCliff.Left,row=y+frame.Area.Y;
            if((uint)col<TownRiverCliff.Right-TownRiverCliff.Left && (uint)row<TownRiverCliff.Bottom)
                return river.Turf(col,row)?normal:river.RockNormal(col,row,normal,side||MathF.Abs(normal.X)>.52f);
        }
        if(frame.Profiles?.TownEastInk is { } town)
        {
            var band=TownCliffCourses.EastBank;
            int col=x+frame.Area.X-band.Left,row=y+frame.Area.Y-band.Top;
            if((uint)col<band.Right-band.Left && (uint)row<band.Bottom-band.Top)
                return town.Turf(col,row)?normal:town.RockNormal(col,row,normal,side);
        }
        return frame.Profiles?.RockNormal(x,y,normal,side)??normal;
    }
}
