using System.Numerics;

namespace StardewPBR;

// Snapshot these on the game thread. A zero entry in Frame.Owner means
// "not visible from here", never "there is no object at this tile".
internal sealed class WorldGeometry
{
    internal readonly List<PatternPlacement> Patterns=new();
    internal Dictionary<int,uint>? PatternBacking;
    internal readonly Dictionary<(int X,int Y,string Layer),PatternPlacement> PatternAt=new();
    internal readonly Dictionary<int,ObjectAsset> Objects=new();
    // A building may have several independently painted owners. The native
    // footprint is stable through repainting, capture offsets and roof fades.
    internal int BuildingFallbackDraws;
    internal readonly Dictionary<int,(int X,int Y)> BuildingRoots=new();
    internal readonly HashSet<int> StencilOwners=new();
    internal readonly HashSet<int> ActiveScreens=new();
    internal readonly HashSet<int> TorchFlames=new();
    internal readonly HashSet<Vector2> Campfires=new();
    public uint[]? Rock, RockPaint, RailPaint, PortalStone;
    internal OutsideGround? OutsideGround;
    internal WindowLight FrontGlass=WindowLight.Empty;
    internal int WallRise;
    internal CeilingRoom[] CeilingRooms=Array.Empty<CeilingRoom>();
    internal IEnumerable<MountedPanel> Panels(CeilingLamp lamp)=>CeilingRooms.SelectMany(r=>r.Place(lamp));
    internal LakeSediment? BottomArt;
    internal RiverStone? BedStone;
    internal readonly List<LakeDecor> BedArt=new();
    internal RiverFall? Fall;
    internal readonly List<(int X,int Y,uint[] Ink)> PadArt=new();
    internal readonly HashSet<(int X,int Y)> IceFloes=new();
    internal int InlandWater=Terrain.DefaultWater;
    internal HashSet<(int X,int Y)>? DryMargin;
    internal bool ForestBluffs;
    internal ShoreTile?[]? Coast;
    internal Dictionary<int,TidalArt>? Tidal;
    internal List<(int Left,int Right,int Row)>? CoastalCrests;
    internal bool BeachTide {get;set;}
    internal uint[]? CalderaRock;
    internal readonly Dictionary<int,byte[]> ShoreToes=new();
    internal byte[]? MineWallPaint;
    internal CaveCourses? CaveCourses;
    internal ushort[]? CaveSprite;
    internal (int Width,int Height,byte[] Paint,bool Skull)? EntryRoom;
    internal bool CenterWarehouse, Maze;
    internal readonly List<(int X,int Y,int Height)> MazeLights=new();

    internal IEnumerable<Vector3> FlamePositions(Terrain? terrain)
    {
        foreach(var (x,y,height) in MazeLights)
        {
            float z=height+(terrain?.Support(x,y+height)??0);
            yield return new Vector3(x+.5f,y+.5f+z,z);
        }
    }
    internal CenterRoomArt.Layout CenterLayout;
    internal bool[]? OrbitMatte;
    internal JunglePaint[]? Jungle;
    internal bool[]? CavernPaint;
    internal HashSet<int>? CavernPlants;
    internal Dictionary<int,string>? TownPlants;
    internal byte[]? SummitPaint, SummitCollar;
    public RimApproaches? Rim;
    internal readonly List<(int Left,int Right,int Start,int Rise)> ShelfApproaches=new();
    internal GorgeSpan[] GorgeSpans=Array.Empty<GorgeSpan>();
    public readonly Dictionary<int,Cutout> Paint = new();
    internal readonly Dictionary<int,int[]> TownFenceStamps=new();
    internal readonly Dictionary<int,PetBowlPaint> PetBowls=new();
    internal readonly Dictionary<int,BedArt> Beds=new();
    internal readonly Dictionary<int,BookcaseArt> Bookcases=new();
    internal readonly Dictionary<int,DresserArt> Dressers=new();
    internal readonly Dictionary<int,UpholsteryArt> Upholstered=new();
    internal readonly Dictionary<int,AquariumArt> Aquariums=new();
    internal readonly Dictionary<int,IndoorPlantLayout> IndoorPlants=new();
    internal readonly HashSet<int> FixtureGlazing=new();
    internal bool GreenhouseInterior;
    internal readonly Dictionary<int,FixtureArt> Fixtures=new();
    internal readonly Dictionary<int,HearthArt> Hearths=new();
    internal readonly Dictionary<int,Cutout> PlacardInk=new();
    internal readonly Dictionary<int,Cutout> TapperBark=new();
    internal readonly Dictionary<int,(int X,int Y)> TreeMounts=new();
    internal readonly Dictionary<(int X,int Y,string Layer),RoomPiece> RoomTiles=new();
    internal RoomClearance? Clearance;
    internal readonly Dictionary<RoomFixture,int> RoomFixtures=new();
    internal IReadOnlyDictionary<(string Sheet,int Height),uint[]>? RoomLinings;
    internal readonly Dictionary<int,RoomPiece> RoomParts=new();
    internal readonly Dictionary<(int X,int Y),RoomSprite> RoomFloorExtensions=new();
    internal readonly Dictionary<int,IndoorWall.Trim> RoomTrim=new();
    internal readonly Dictionary<int,IndoorWall.Span> WallMounts=new();
    public readonly Dictionary<int,Cutout> Signs = new();
    internal readonly HashSet<int> ScenerySigns=new();
    public readonly Dictionary<(int,int),FenceCell> Fences = new();
    public readonly HashSet<int> FenceOwners = new();

    // Extend an owner's box once per horizontal span. Large connected
    // surfaces otherwise rewrite the same Sprite for every single pixel.
    internal static Sprite[] Bounds(int width,int height,int[] owners,IReadOnlyList<Kind> kinds)
    {
        var sprites=new Sprite[kinds.Count];
        for(int id=0;id<sprites.Length;id++)sprites[id]=new(kinds[id],width,height,0,0);
        for(int y=0;y<height;y++)
        {
            int row=y*width;
            for(int x=0;x<width;)
            {
                int start=x,id=owners[row+x++];
                while(x<width && owners[row+x]==id)++x;
                ref var s=ref sprites[id];
                int left=Math.Min(s.X,start),top=Math.Min(s.Y,y);
                int right=s.Width==0?x:Math.Max(s.X+s.Width,x);
                s=new(s.Kind,left,top,right-left,y+1-top);
            }
        }
        return sprites;
    }

    public void Fence(FenceCell cell)
    {
        Fences[(cell.X,cell.Y)]=cell;
        FenceOwners.Add(cell.Owner);
    }

    // Two 20-pixel backdrops on adjacent 16-pixel tiles share a plane.
    // Keep both borders and the pointer, without resizing the product.
    public void FitBackdrop(int id)=>Signs[id]=NarrowBackdrop(Signs[id]);

    internal static Cutout NarrowBackdrop(Cutout source)
    {
        var target=new Cutout(source.X,source.Y,16,source.Height)
            {AnchorX=source.AnchorX,AnchorY=source.AnchorY};
        for(int y=source.Y-source.Height;y<source.Y;y++)
        for(int x=-8;x<8;x++)
        {
            int u=x switch { < -3=>x-2, > 2=>x+2, _=>x };
            uint color=source.Pixel(source.X+u,y);
            if(color!=0)target.Paint(target.X+x,y,color);
        }
        return target;
    }

    // A product and the balloon are one opaque paper cutout. Two
    // displaced cards would exchange order looking from behind, and
    // let the icon drift off the balloon at a grazing angle.
    internal static Cutout ProductCard(Cutout back,Cutout item)
    {
        var result=new Cutout(0,0,back.Width,back.Height);
        for(int y=-back.Height;y<0;y++)
        for(int x=-back.Width/2;x<back.Width/2;x++)
        {
            uint ink=IconInk(back.Pixel(x,y),item.Pixel(x,y+6),uint.MaxValue);
            uint a=ink>>24;
            if(a<128)continue;
            uint Channel(int bit)=>Math.Min(255u,(((ink>>bit)&255)*255+a/2)/a);
            result.Paint(x,y,0xff000000u|Channel(0)|Channel(8)<<8|Channel(16)<<16);
        }
        return result;
    }

    // SpriteBatch uses premultiplied texels. Preserve the base behind
    // transparent dye, then place the complete product above the bubble.
    internal static uint IconInk(uint back,uint layer,uint tint)
    {
        if(layer==0)return back;
        if(tint==uint.MaxValue && back==0)return layer;
        static uint Scale(uint x,uint y)=>(x*y+127)/255;
        uint a=Scale(layer>>24,tint>>24);
        uint Channel(int bit)=>Math.Min(255u,Scale((layer>>bit)&255,(tint>>bit)&255)+
            Scale((back>>bit)&255,255-a));
        return Channel(0) | Channel(8)<<8 | Channel(16)<<16 | (a+Scale(back>>24,255-a))<<24;
    }

    // The icon projects to its original pixel rectangle, but the two
    // planes are attached to the machine rather than rooted in the dirt.
    public void Sign(int id,Cutout panel,int center,int foot,bool item)
    {
        panel.AnchorX=center;
        panel.AnchorY=foot+(item?1:0);
        Signs[id]=panel;
    }
}

// Reuse the same snapshot on stationary frames. Prepend loose objects
// so the farmer remains last for the subpixel patch. Never edit a frame
// still in flight on the lighting or reflection worker.
internal sealed class ObjectSheets
{
    Cutout[] loose=Array.Empty<Cutout>(),visible=Array.Empty<Cutout>(),combined=Array.Empty<Cutout>();
    (int X,int Y,int W,int H)? region;
    Cutout[]? previous;
    public void Replace(IEnumerable<Cutout> items)
    {
        visible=loose=items.ToArray();
        region=null;
        previous=null;
    }
    public Cutout[] Include(Cutout[] actors,View? view=null)
    {
        // Include the light's reach beyond the viewport. Quantize the
        // bounds so ordinary walking reuses the candidate array. Orbit
        // can expose the entire scene and always gets every pickup.
        (int X,int Y,int W,int H)? next=view is {Mode:DisplayMode.Lit} v?
            (v.X/64*64-160,v.Y/64*64-160,v.Width+384,v.Height+384):null;
        if(region!=next)
        {
            visible=next is { } b?loose.Where(s=>(uint)(s.X-b.X)<b.W && (uint)(s.Y-b.Y)<b.H).ToArray():loose;
            region=next;
            previous=null;
        }
        if(visible.Length==0)return actors;
        if(PoseSnapshot.Same(previous,actors))return combined;
        PoseSnapshot.Store(ref previous,actors);
        combined=new Cutout[visible.Length+actors.Length];
        visible.CopyTo(combined,0);
        actors.CopyTo(combined,visible.Length);
        return combined;
    }
}

[Flags]
internal enum Links { None=0, West=1, East=2, North=4, South=8 }
internal readonly record struct FenceCell(int Owner,int X,int Y,Links Links,bool Gate,bool Open,uint Ink,int ReturnLength=0,bool NativeWood=false,bool MapWood=false,int MapFrame=0,string? Material=null,int? FloorY=null)
{
    // The footprint sits four pixels south of the centre of the rails.
    // Preserve the regular 16px grid for finding neighbours. The painted
    // end posts sit against opposite edges of their individual frames.
    // Rails are painted on top of other layers. Keep their visible
    // position, but anchor them on the road or the foot of the return.
    internal static int? FloorRow(TerrainSpriteMap map,int x,int y,int origin)
    {
        if(map.Tile(x,y,"Front") is >=358 and <=360 && map.Wall(x,y+1) is >=383 and <=385 &&
            map.Tile(x,y+1,"Front") is 413 or 414)return y*16+14-origin;
        if(map.Wall(x,y) is 386 or 411 && map.Wall(x,y+1)==436 &&
            map.Tile(x,y+1,"Front") is >=412 and <=415)return y*16+14-origin;
        if(map.Wall(x,y) is 386 or 411 && map.Wall(x+1,0)==466 &&
            map.Wall(x+1,3)==541 && y<4)return 4*16+1-origin;
        return null;
    }

    public int PostX=>X+(MapFrame switch {358=>-4,359 or 409=>-1,360=>4,_=>0});
    public int PostY=>Y+(MapFrame switch {361 or 411=>1,386=>4,_=>0});
    public int SupportY=>FloorY??PostY+4;
}
internal readonly record struct Timber(int Owner,Vector3 Lo,Vector3 Hi,uint Ink,int AtlasRow=-1,float Bevel=0,bool Oval=false,float Taper=0,float Grade=0)
{
    // Lo and Hi describe the north cross section. Grade is the change
    // in height at the south end of a sloped timber.
    internal float Slope=>Grade==0?0:Grade/(Hi.Y-Lo.Y);
    internal float OffsetAt(float y)=>(y-Lo.Y)*Slope;
    internal Vector3 TopNormal=>Grade==0?Vector3.UnitZ:Vector3.Normalize(new Vector3(0,-Slope,1));
    // Inset across the short axis. Equal sides form a hipped pillar cap.
    internal float CutX=>Hi.X-Lo.X<=Hi.Y-Lo.Y?Taper:0;
    internal float CutY=>Hi.Y-Lo.Y<=Hi.X-Lo.X?Taper:0;
    internal bool ContainsAt(float x,float y,float z)
    {
        float t=(z-Lo.Z)/(Hi.Z-Lo.Z);
        return x>=Lo.X+CutX*t && x<Hi.X-CutX*t && y>=Lo.Y+CutY*t && y<Hi.Y-CutY*t;
    }
    internal const int OvalSides=16;
    static readonly Vector2[] circle=Enumerable.Range(0,OvalSides).Select(i=>
    {
        float angle=i*(2*MathF.PI/OvalSides);
        return new Vector2(MathF.Cos(angle),MathF.Sin(angle));
    }).ToArray();

    // A round log is eight pixels deep. The painted cut end on
    // frames 358–360 occupies rows 3–7 only, followed by the shaft.
    internal float CapRow(float y)=>Lo.Y-Hi.Z+Math.Clamp((y-Lo.Y)*5/(Hi.Y-Lo.Y),0,4.99f);
    internal Vector3 OvalPoint(int i)
    {
        var center=(Lo+Hi)*.5f;
        var half=(Hi-Lo)*.5f;
        var v=circle[i%OvalSides];
        return new(center.X+half.X*v.X,center.Y+half.Y*v.Y,Lo.Z);
    }

    internal (float Back,float Front) DepthAt(float x)
    {
        if(!Oval)
        {
            float inset=MathF.Max(0,Bevel-MathF.Min(x-Lo.X,Hi.X-x));
            return (Lo.Y+inset,Hi.Y-inset);
        }

        float back=float.PositiveInfinity,front=float.NegativeInfinity;
        for(int i=0;i<OvalSides;i++)
        {
            var a=OvalPoint(i);var b=OvalPoint(i+1);
            if(x<Math.Min(a.X,b.X) || x>Math.Max(a.X,b.X) || a.X==b.X)continue;
            float y=a.Y+(b.Y-a.Y)*((x-a.X)/(b.X-a.X));
            back=Math.Min(back,y);
            front=Math.Max(front,y);
        }
        return (back,front);
    }

    internal bool Contains(float x,float y)
    {
        if(x<Lo.X || x>=Hi.X)return false;
        var (back,front)=DepthAt(x);
        return y>=back && y<front;
    }

    // Turn the horizontal outdoor sprite through 90 degrees. The first
    // half of the source contains the post, the second half the rails.
    public uint Sample(uint[]? pixels,Vector3 p,Vector3 normal)
    {
        if(AtlasRow<0 || pixels==null)return Ink;
        float x=p.X-Lo.X,y=p.Y-Lo.Y;
        int down=(int)MathF.Floor(Hi.Z-p.Z);
        bool post=AtlasRow==4;
        int col=post?Math.Clamp((int)(MathF.Abs(normal.X)>.5f?y*8/(Hi.Y-Lo.Y):x),0,7):
            8+((int)MathF.Floor(y)&7);
        int row=AtlasRow+Math.Clamp(down,0,post?25:5);
        uint color=pixels[row*16+col];
        return (color>>24)>=128?color:Ink;
    }
}

// Keep horizontal rails as suspended volumes. A height field alone would
// turn every fence into a solid wall extending down to the dirt.
internal sealed class FenceGeometry
{
    public readonly List<Timber> Parts=new();
    readonly Dictionary<int,List<int>> columns=new();
    readonly Dictionary<int,(GateBody Body,float Support)> wooden=new();
    readonly Dictionary<int,HashSet<int>> links=new();
    internal bool Linked(int first,int second)=>links.TryGetValue(first,out var adjacent) && adjacent.Contains(second);
    internal bool HasNativeWood=>wooden.Count!=0;
    internal bool UsesNativeWood(int owner)=>wooden.ContainsKey(owner);
    internal bool ShortCap(int owner)=>wooden.TryGetValue(owner,out var post) && post.Item1.ShortCap;
    readonly int width;
    public FenceGeometry(int w,int h,WorldGeometry data,Terrain? land)
    {
        width=w;
        var grades=FenceGrade.Solve(data,c=>land?.Support(c.PostX,c.SupportY)??0);
        foreach(var cell in data.Fences.Values)
        {
            int x=cell.X,y=cell.Y;
            var grade=grades[(x,y)];
            float z=grade.Level;
            void Box(float ax,float ay,float bx,float by,float low,float high,uint ink,float bevel=0,bool oval=false,float taper=0,float tilt=0)
            {
                var a=new Vector3(Math.Min(ax,bx),Math.Min(ay,by)+z,z+low);
                var b=new Vector3(Math.Max(ax,bx),Math.Max(ay,by)+z,z+high);
                int id=Parts.Count;
                int row=cell.ReturnLength==0?-1:low switch { 0=>4, 14=>10, _=>18 };
                Parts.Add(new(cell.Owner,a,b,ink,row,bevel,oval,taper,tilt));
                for(int v=Math.Max(0,(int)a.Y);v<Math.Min(h,b.Y);v++)
                for(int u=Math.Max(0,(int)a.X);u<Math.Min(w,(int)b.X);u++)
                {
                    int i=v*w+u;
                    if(!columns.TryGetValue(i,out var list))columns[i]=list=new(2);
                    list.Add(id);
                }
            }
            if(cell.ReturnLength>0)
            {
                int end=y+cell.ReturnLength;
                Box(x-4,y-3,x+4,y+3,0,26,cell.Ink);
                Box(x-4,end-3,x+4,end+3,0,26,cell.Ink);
                Box(x-3,y,x+3,end,6,12,cell.Ink);
                Box(x-3,y,x+3,end,14,20,cell.Ink);
                continue;
            }
            void Add(in Timber part)=>Box(part.Lo.X,part.Lo.Y,part.Hi.X,part.Hi.Y,part.Lo.Z,part.Hi.Z,part.Ink,part.Bevel,part.Oval,part.Taper,part.Grade);
            if(cell.Gate && cell.Links!=Links.None)
            {
                int dx=(cell.Links&(Links.West|Links.East))!=0?16:0,dy=16-dx;
                var gate=new GateBody(cell,
                    data.Fences.TryGetValue((x-dx,y-dy),out var a) && a.Gate,
                    data.Fences.TryGetValue((x+dx,y+dy),out var b) && b.Gate);
                foreach(var part in gate.Parts)Add(part);
                continue;
            }
            Links connected=Links.None;
            void Link(Links dir,int dx,int dy)
            {
                if((cell.Links&dir)==0 ||
                    !data.Fences.TryGetValue((x+dx*16,y+dy*16),out var other) || other.Gate)return;
                connected|=dir;
                if(cell.NativeWood && other.NativeWood)
                {
                    if(!links.TryGetValue(cell.Owner,out var adjacent))links.Add(cell.Owner,adjacent=new());
                    adjacent.Add(other.Owner);
                }
            }
            Link(Links.West,-1,0);Link(Links.East,1,0);
            Link(Links.North,0,-1);Link(Links.South,0,1);
            var body=new GateBody(cell with {Links=connected},false,false,grade);
            foreach(var part in body.Parts)Add(part);
            if((cell.NativeWood || cell.Material is "323" or "324" or "298") && !cell.Gate)wooden.Add(cell.Owner,(body,z));
        }
    }
    public IEnumerable<int> Occupied=>columns.Keys;
    public bool Blocks(int i,float z,int except)
    {
        if(columns.TryGetValue(i,out var list))
            foreach(int index in list)
            {
                var p=Parts[index];
                float local=z-p.OffsetAt(i/width+.5f);
                if(p.Owner!=except && local>=p.Lo.Z && local<p.Hi.Z &&
                   (p.Taper==0 || p.ContainsAt(i%width+.5f,i/width+.5f,z)) &&
                   (p.Bevel==0 && !p.Oval || p.Contains(i%width+.5f,i/width+.5f)))return true;
            }
        return false;
    }

    public void Apply(Scene scene)
    {
        // The capture owns the native silhouette, including the top
        // pixels just past a cut corner. Give those pixels fence depth
        // instead of leaving them on the background floor.
        var cells=scene.Frame.World.Fences;
        foreach(var cell in cells.Values)
        {
            int id=cell.Owner;
            if(!wooden.TryGetValue(id,out var post))continue;
            var body=post.Body;
            // Side returns share a sprite. The rows above this cap are
            // the previous upright's bark, even on a descending run.
            var previous=post;
            int capStart=int.MinValue;
            if(cell.MapWood && cell.MapFrame is 386 or 411 &&
                cells.TryGetValue((cell.X,cell.Y-16),out var north) && Linked(id,north.Owner) &&
                wooden.TryGetValue(north.Owner,out previous))
                capStart=(int)(body.Parts[0].Lo.Y-body.Parts[0].Hi.Z);
            var art=scene.Frame.Sprites[id];
            int left=Math.Min(art.X,(int)body.MinPoint.X-2);
            int right=Math.Max(art.X+art.Width,(int)body.MaxPoint.X+2);
            int top=Math.Min(art.Y,(int)(body.MinPoint.Y-body.MaxPoint.Z)-2);
            int bottom=Math.Max(art.Y+art.Height,(int)body.MaxPoint.Y+2);
            for(int y=Math.Max(0,top);y<Math.Min(scene.H,bottom);y++)
            for(int x=Math.Max(0,left);x<Math.Min(width,right);x++)
            {
                int i=y*width+x;
                if(scene.Frame.Owner[i]!=id)continue;
                var surface=y<capStart?previous:post;
                scene.Height[i]=surface.Body.Height(x,y,out var normal)+surface.Support;
                scene.SurfaceNormal[i]=scene.Normal[i]=normal;
            }
        }
        foreach(var p in Parts)
        {
            if(UsesNativeWood(p.Owner))continue;
            for(int y=Math.Max(0,(int)MathF.Floor(p.Lo.Y-p.Hi.Z));y<Math.Min(scene.H,p.Hi.Y-p.Lo.Z);y++)
            for(int x=Math.Max(0,(int)p.Lo.X);x<Math.Min(width,p.Hi.X);x++)
            {
                int i=y*width+x;
                if(UsesNativeWood(scene.Frame.Owner[i]) || !scene.Frame.World.FenceOwners.Contains(scene.Frame.Owner[i]))continue;
                float front=p.Hi.Y-y-.5f;
                float z=MathF.Min(front,p.Hi.Z);
                if(z<scene.Height[i])continue;
                scene.Height[i]=z;
                scene.SurfaceNormal[i]=scene.Normal[i]=front>p.Hi.Z?Vector3.UnitZ:Vector3.UnitY;
            }
        }
    }
}
