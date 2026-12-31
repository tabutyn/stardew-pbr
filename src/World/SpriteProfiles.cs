using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Preserve the painted silhouette before the next batch can cover it.
// Zero is transparent. The other values encode the sprite's own luminance,
// never the colour of a foreground actor, lighting overlay or shadow.
internal sealed class SpriteProfiles
{
    readonly int width,height;
    byte[]? stone;
    readonly Dictionary<int,Stamp> shapes=new();
    readonly Dictionary<Sprite,Structure?> cliffMeshes=new();
    internal SpriteProfiles(int width,int height)=>(this.width,this.height)=(width,height);

    readonly Dictionary<int,int> grassRim=new();

    readonly HashSet<int> riverlandCrown=new(),riverlandLip=new(),islandSoutheastStone=new();
    internal IEnumerable<int> RiverlandCrown=>riverlandCrown;
    internal IEnumerable<int> RiverlandLip=>riverlandLip;
    internal bool RiverlandLipAt(int i)=>riverlandLip.Contains(i);
    internal void RiverlandCap(int x,int y)
    {
        if((uint)x<(uint)width && (uint)y<(uint)height)riverlandCrown.Add(y*width+x);
    }
    internal void RiverlandFace(int x,int y)
    {
        if((uint)x<(uint)width && (uint)y<(uint)height)riverlandLip.Add(y*width+x);
    }
    internal StreamArch? IslandSoutheastArch;
    internal CliffReliefField? IslandSoutheastRelief;
    internal SpriteProfiles? IslandSoutheastInk;
    internal bool IslandSoutheastStoneAt(int i)=>islandSoutheastStone.Contains(i);
    internal void IslandSoutheastStone(int x,int y)
    {
        if((uint)x<(uint)width && (uint)y<(uint)height)islandSoutheastStone.Add(y*width+x);
    }
    internal void GrassEdge(int x,int y)
    {
        if((uint)x>=width || (uint)y>=height)return;
        int key=y/16*width+x;
        if(!grassRim.TryGetValue(key,out int earlier) || y<earlier)grassRim[key]=y;
    }
    internal int GrassEdge(int x,int tileRow,int fallback)=>grassRim.GetValueOrDefault(tileRow*width+x,fallback);

    // These mine minerals share the native weed interaction but have
    // solid stone silhouettes between the ordinary leaf atlas slots.
    internal static bool CrystalDebris(string? id)=>FieldStone.Crystal(id)!=Boulder.None;

    internal static bool RockTile(int tile)
    {
        if(MapGeometry.IsCliff(tile) || CliffTaper.IsRock(tile) || tile is 291 or 316 or 341 or 296 or 321 or 346 or 371 or 396 or 399 or 391 or 394 or 416 or 419 or 438 or 439 or 445 or 447 or 448
            or 1341 or 1343 or 1344 or 1366 or 1368 or 1369 or 1391 or 1393 or 1394
            or >=1742 and <=1745 or >=1767 and <=1770 or >=1792 and <=1795 or 1817 or 1820)return true;
        for(int j=0;j<=4;j++)
            if(tile+25*j is 365 or 366 or 369 or 370 or 442 or 443 or >=539 and <=544)return true;
        return false;
    }
    // A covered plank still casts a shadow. The water/ground draw order
    // alone can't distinguish an open seam from a hidden part of a board.
    readonly HashSet<int> plankPixels=new(),deckTiles=new(),sewerWater=new(),pierSand=new();
    internal void SewerWet(int x,int y)
    {
        if((uint)x<width && (uint)y<height)sewerWater.Add(y*width+x);
    }
    internal bool SewerWetAt(int x,int y)=>sewerWater.Contains(y*width+x);
    internal bool PierSand(int x,int y)=>pierSand.Contains(y*width+x);
    internal void DeckSample(int x,int y,bool opaque,bool sand=false)
    {
        if((uint)x>=width || (uint)y>=height)return;
        deckTiles.Add(y/16*((width+15)/16)+x/16);
        if(opaque)plankPixels.Add(y*width+x);
        if(sand)pierSand.Add(y*width+x);
    }
    internal bool? Plank(int x,int y)=>deckTiles.Contains(y/16*((width+15)/16)+x/16)
        ?plankPixels.Contains(y*width+x):null;

    // A projected cap may cover the water tile behind it. Link its
    // opaque samples to the toe of the measured wall below.
    readonly Dictionary<int,int> cliffCaps=new();
    internal IReadOnlyDictionary<int,int> CliffCaps=>cliffCaps;
    internal int CliffCapToe(int i)=>cliffCaps.GetValueOrDefault(i,-1);
    internal void CliffCap(int i,int toe)=>cliffCaps[i]=toe;

    readonly Dictionary<int,CliffReliefField?> vineWalls=new();
    internal IReadOnlyDictionary<int,CliffReliefField?> VineWalls=>vineWalls;
    internal void VineWall(int footCell,CliffReliefField? relief=null)=>vineWalls[footCell]=relief;

    // Separate turf on the upper cap from the stone underneath it. Only
    // the source tile participates, before shadows and foliage are drawn.
    readonly HashSet<int> turf=new();
    internal bool Turf(int x,int y)=>(uint)x<width && (uint)y<height && turf.Contains(y*width+x);
    internal void Stone(int x,int y,byte tone,bool grass=false)
    {
        if((uint)x>=width || (uint)y>=height)return;
        int i=y*width+x;
        (stone??=new byte[width*height])[i]=tone;
        if(grass)turf.Add(i);else turf.Remove(i);
    }
    internal byte Sample(int x,int y)=>stone!=null && (uint)x<width && (uint)y<height?stone[y*width+x]:(byte)0;

    // Only turf connected to the upper cap can move the rim. Allow a
    // palette highlight inside the cap if a neighbouring column supports
    // it. Once rock begins, green flecks are paint on that rock.
    internal int Lip(int x,int first,int limit,int fallback)
    {
        int y=first;
        while(y<limit && Sample(x,y)==0)y++;
        if(y>=limit)return fallback;
        int lip=y;
        for(;y<limit;y++)
        {
            if(Turf(x,y)){lip=y+1;continue;}
            if(Sample(x,y)==0 || y+1>=limit || !Turf(x,y+1) ||
                !(Turf(x-1,y) || Turf(x+1,y)))break;
        }
        return lip>first && Turf(x,lip-1)?lip:fallback;
    }

    // Scharr gradients keep single-pixel seams legible, while the wider
    // pair picks up the bulge across a cluster of stone pixels. Never
    // differentiate across a transparent edge or sample a foreground prop.
    internal Vector3 RockNormal(int x,int y,Vector3 n,bool side=false)
    {
        byte center=Sample(x,y);
        if(center==0 || n.Y<=0 && !side)return n;
        float Tone(int u,int v)
        {
            byte value=Sample(x+u,y+v);
            return value==0?center:value;
        }
        float Gradient(int u,int v)
        {
            float Across(int side)=>Tone(-u-side*v,-v+side*u)-Tone(u-side*v,v+side*u);
            float fine=(10*Across(0)+3*(Across(-1)+Across(1)))/16f;
            float broad=(Sample(x-u,y-v)==0 || Sample(x+u,y+v)==0)?0:
                Tone(-2*u,-2*v)-Tone(2*u,2*v);
            return (1.15f*fine+.38f*broad)/255f;
        }
        var tangent=Vector3.Normalize(new Vector3(n.Y,-n.X,0));
        var up=Vector3.Cross(tangent,n);
        return Vector3.Normalize(n+Gradient(1,0)*tangent+Gradient(0,-1)*up);
    }

    // Standard Farm builds solid proxies from longer wall runs. Resolve
    // their contacts from the same atlas profiles as the height field.
    internal readonly List<CliffMouth> CliffMouths=new();
    internal readonly List<SewerGrate> SewerGrates=new();
    internal SewerCliff? SewerCliff;
    internal SpriteProfiles? RailroadCliffs,CaveEntryInk,CalderaCrownInk;
    internal SpriteProfiles? SewerApron;
    internal SpriteProfiles? TownRiverInk;
    // Compatibility for detached frames made before the map snapshot.
    internal SpriteProfiles? TownEastInk { get; set; }
    internal readonly List<Terrain.CliffCourseMesh> TownMeshes=new();
    internal bool NativeTownTerrain { get; set; }
    internal bool TownWestReturn { get; set; }
    internal CliffProfile?[]? TownRidge { get; set; }
    internal MountainEastCliff? MountainEastCourse;
    internal MountainMineCliff? MountainMineCourse;
    internal SpriteProfiles? MountainEastInk,MountainMineInk;
    internal BusStopNorthCliff? BusStopNorthCourse;
    internal SpriteProfiles? BusStopNorthInk;
    internal readonly List<WetCliff> WetCliffs=new();
    internal readonly List<WoodlandCliffEnd> WoodlandCliffEnds=new();
    internal FlowerDanceCliffs.Cove? FlowerDanceCove;
    internal CliffReliefField? GroveCliffRelief;
    internal bool GroveEastReturn;
    internal readonly List<(TownCliffCourses.Band Band,CliffReliefField Relief,int[] Feet)> TownCliffs=new();
    internal readonly List<StairCliffBank> MountainTrailCliffs=new();
    internal readonly List<NativeCliffTurn> NativeCliffTurns=new();
    internal readonly List<(int Left,int Bottom,CliffProfile Profile)> CliffsOutsideCrop=new();
    internal readonly List<(int X,int Y,bool GrassEast)> FarmSides=new();
    internal readonly Dictionary<(int X,int Y),byte[]> FarmSideInk=new();
    internal readonly List<(int X,int Y)> FarmForeground=new();
    internal readonly List<PaintedCliffReturn> PaintedCliffReturns=new();

    readonly Dictionary<(int Column,int Row),CliffProfile> courses=new();
    internal void RegisterCliff(int column,int row,CliffProfile profile)=>courses[(column,row)]=profile;

    // Follow a single contiguous column from inside a known rock stack.
    // Constrain the search to its own rim and toe, even on stacked terraces.
    internal bool Trace(int x,int top,int end,out int rim,out int toe)
    {
        rim=top;toe=end;
        if(end-top<12 || (uint)x>=width)return false;
        if(courses.Count!=0 && end-top>=40)
        {
            int row=(end-1)/16;
            for(int j=row-1;j<=row+1;j++)
            {
                if(!courses.TryGetValue((x/16,j),out var course) ||
                    course.Columns[x%16] is not { } slice)continue;
                int first=(j-3)*16;
                int lip=first+slice.Lip,baseRow=first+slice.Toe;
                if(lip<0 || baseRow>height || Abs(lip-top)>12 || Abs(baseRow-end)>12)continue;
                rim=lip;toe=baseRow;
                return true;
            }
        }
        if(stone==null)return false;
        int mid=(top+end)/2;
        if(Sample(x,mid)==0)return false;
        int a=mid,b=mid+1;
        while(a>top-10 && Sample(x,a-1)!=0)a--;
        while(b<end+10 && Sample(x,b)!=0)b++;
        if(b-a<(end-top)*.6f)return false;
        if(Abs(a-top)<=9)rim=a;
        // A chipped front can expose more than half a tile of ground.
        // A column that still reaches the search limit may be another
        // terrace, so don't extend the foot into it.
        if(b<end+10 && b>=end-16)toe=b;
        rim=Lip(x,a,Math.Min(b,top+10),rim);
        return true;
    }

    internal enum CropForm { Ordinary, LowHead, Upright, Deep, GroundFruit, Rosette, BeanFrame, HopFrame, GrapeFrame,
        Curd, Broccoli, Melon, Pumpkin, Powdermelon, Squash, Slender, Cactus }

    internal static CropForm CropShape(string? seed,bool mature)=>mature?seed switch {
        "474"=>CropForm.Curd, "485"=>CropForm.LowHead, "BroccoliSeeds"=>CropForm.Broccoli,
        "802"=>CropForm.Cactus,
        "431" or "481" or "483" or "486" or "487" or "347" or "425" or "427" or "429"
            or "453" or "455" or "476" or "478" or "480" or "482" or "489" or "499"
            or "831" or "833" or "885" or "890"=>CropForm.Upright,
        "433" or "491" or "492"=>CropForm.Slender,
        "493" or "745"=>CropForm.Deep,
        "479"=>CropForm.Melon, "490"=>CropForm.Pumpkin, "PowdermelonSeeds"=>CropForm.Powdermelon,
        "477"=>CropForm.Rosette, "SummerSquashSeeds"=>CropForm.Squash,
        "473"=>CropForm.BeanFrame, "302"=>CropForm.HopFrame, "301"=>CropForm.GrapeFrame,
        _=>CropForm.Ordinary
    }:CropForm.Ordinary;

    internal sealed class Stamp
    {
        public readonly int Left,Top,W,H;
        internal readonly Boulder Boulder;
        internal readonly CropForm CropProfile;
        internal int CropSway;
        internal readonly FieldWoodForm Wood;
        internal readonly bool Mirrored;
        internal readonly ShrubProfile Shrub;
        internal readonly ForageForm Forage;
        internal GroundAccent Accent;
        internal WildTreeProfile Tree;
        internal OrchardStyle Orchard;
        internal (int Left,int Foot) TreeOrigin;
        readonly byte[] pixels;
        public Stamp(int left,int top,int w,int h,Boulder boulder,CropForm crop,FieldWoodForm wood,
            bool mirrored,ShrubProfile shrub,ForageForm forage)
        {
            Left=left;Top=top;W=w;H=h;Boulder=boulder;CropProfile=crop;Wood=wood;Mirrored=mirrored;Shrub=shrub;
            Forage=forage;pixels=new byte[W*H];
        }
        public void Set(int x,int y,byte tone)
        {
            x-=Left;y-=Top;
            if((uint)x<W && (uint)y<H)pixels[y*W+x]=tone;
        }
        public byte[] Crop(Sprite s)
        {
            var result=new byte[s.Width*s.Height];
            for(int y=0;y<s.Height;y++)
                Array.Copy(pixels,(s.Y-Top+y)*W+s.X-Left,result,y*s.Width,s.Width);
            return result;
        }
    }
    internal Stamp? Shape(int id,int left,int top,int w,int h,Boulder boulder=Boulder.None,
        CropForm crop=CropForm.Ordinary,FieldWoodForm wood=default,bool mirrored=false,ShrubProfile shrub=default,
        ForageForm forage=ForageForm.None)
    {
        if(w is <1 or >128 || h is <1 or >128)return null;
        if(!shapes.TryGetValue(id,out var stamp))
            shapes[id]=stamp=new(left,top,w,h,boulder,crop,wood,(crop!=CropForm.Ordinary || FieldStone.Authored(boulder) || shrub.Authored || forage!=ForageForm.None) && mirrored,shrub,forage);
        return stamp;
    }

    internal bool CaptureTree(int id,ref Sprite sprite,Cutout tree,int[] owner)
    {
        // Retain the sheet if the texture or a clipped sprite extends
        // beyond the alpha we could capture for the tree.
        // An occluded trunk can leave its last visible texel well above
        // its root. Keep the empty rows so world height stays fixed.
        // Bounds measured after compositing can exclude a whole root or
        // split a plant where an adjacent rail or leaf was drawn last.
        var fitted=sprite;
        if((tree.RootFrame || tree.CompleteArt) && sprite.Kind==Kind.Canopy)
            fitted=sprite with {X=tree.X-tree.Width/2,Y=tree.Y-tree.Height,Width=tree.Width,Height=tree.Height};
        else if(tree.Top>0 && sprite.Kind==Kind.Canopy)
        {
            int x0=sprite.X,x1=x0+sprite.Width,y0=sprite.Y;
            foreach(var (a,b,row) in tree.Rows())
            {
                x0=Math.Min(a,x0);x1=Math.Max(b,x1);y0=Math.Min(y0,tree.Y-row-1);
            }
            fitted=sprite with {X=x0,Width=x1-x0,Y=y0,Height=sprite.Height+sprite.Y-y0};
        }
        // These small clumps often have two or three transparent trailing
        // rows. Their last opaque row is the actual point of contact.
        int bottom=tree.Accent==GroundAccent.None?Math.Max(fitted.Y+fitted.Height,tree.Y):
            Math.Max(fitted.Y+fitted.Height,tree.Rows().Select(run=>tree.Y-run.Item3).DefaultIfEmpty(tree.Y).Max());
        int rows=bottom-fitted.Y;
        int right=fitted.X+fitted.Width;
        if(fitted.Width is <2 or >128 || rows is <2 or >128 ||
           right<=0 || bottom<=0 || fitted.X>=width || fitted.Y>=height ||
           !tree.CompleteArt && !tree.RootFrame && !tree.WildTree.Authored && !tree.Orchard.Authored &&
                (fitted.X<0 || fitted.Y<0 || right>width))
            return false;
        for(int y=Math.Max(0,fitted.Y);y<Math.Min(bottom,height);y++)
        for(int x=Math.Max(0,fitted.X);x<Math.Min(right,width);x++)
            if(owner[y*width+x]==id && !tree.Covers(x,y))return false;

        sprite=fitted;
        var stamp=Shape(id,sprite.X,sprite.Y,sprite.Width,rows)!;
        stamp.Accent=tree.Accent;
        stamp.Tree=tree.WildTree;
        stamp.Orchard=tree.Orchard;
        if(stamp.Tree.Authored || stamp.Orchard.Authored)
            stamp.TreeOrigin=(tree.X-WildTreeGeometry.Width/2,tree.Y);
        foreach(var (left,end,row) in tree.Rows())
        {
            int y=tree.Y-row-1;
            if(y<sprite.Y || y>=bottom)continue;
            for(int x=Math.Max(left,sprite.X);x<Math.Min(end,right);x++)
            {
                uint color=tree.Pixel(x,y);
                stamp.Set(x,y,(byte)Math.Max(1,(int)((color&255)+2*(color>>8&255)+(color>>16&255))/4));
            }
        }
        sprite=sprite with { Height=rows,Level=tree.Lift };
        return true;
    }

    internal void Fit(Proxy[] proxies,bool farmCliffs)
    {
        // Share meshes across identical debris, but keep mirrored or
        // recoloured shapes independent. This cache lives for one build.
        var cache=new Dictionary<(Kind,int,int,Boulder,int,int,CropForm,FieldWoodForm,ShrubProfile,ForageForm,bool,WildTreeProfile,OrchardStyle,(int,int),GroundAccent,FieldGrowth.CactusAxis,string),Structure>();
        for(int id=0;id<proxies.Length;id++)
        {
            var p=proxies[id];var s=p.Art;
            if(s.Width<1 || s.Height<1 || p.Mesh!=null)continue;
            if(farmCliffs && p.Form==Form.Cliff && !p.Descending)
            {
                if(CliffMesh(p) is Structure cliff)proxies[id]=p with { Mesh=cliff };
                continue;
            }
            if(!shapes.TryGetValue(id,out var stamp) || s.X<stamp.Left || s.Y<stamp.Top ||
                s.X+s.Width>stamp.Left+stamp.W || s.Y+s.Height>stamp.Top+stamp.H)continue;
            var pixels=stamp.Crop(s);
            var offset=stamp.Boulder==Boulder.None && stamp.Wood==FieldWoodForm.None && !stamp.Shrub.NativeGround && stamp.Forage==ForageForm.None
                ?(0,0):(s.X-stamp.Left,s.Y-stamp.Top);
            var treeOffset=stamp.Tree.Authored || stamp.Orchard.Authored?(s.X-stamp.TreeOrigin.Left,stamp.TreeOrigin.Foot-s.Y-s.Height):default;
            var cactus=stamp.CropProfile==CropForm.Cactus
                ?FieldGrowth.CactusAxis.From(stamp,s):default;
            var key=(s.Kind,s.Width,s.Height,stamp.Boulder,offset.Item1,offset.Item2,stamp.CropProfile,
                stamp.Wood,stamp.Shrub,stamp.Forage,stamp.Mirrored,stamp.Tree,stamp.Orchard,treeOffset,stamp.Accent,cactus,Convert.ToBase64String(pixels));
            if(!cache.TryGetValue(key,out var mesh))
                cache[key]=mesh=stamp.Tree.Authored
                    ?WildTreeGeometry.Build(stamp.Tree,s.Width,s.Height,treeOffset.Item1,treeOffset.Item2,pixels)
                    :stamp.Orchard.Authored
                    ?OrchardGeometry.Build(stamp.Orchard,s.Width,s.Height,treeOffset.Item1,treeOffset.Item2,pixels)
                    :stamp.Wood!=FieldWoodForm.None
                    ?FieldWood.Build(stamp.Wood,s.Width,s.Height,offset.Item1,offset.Item2,pixels)
                    :FieldStone.Authored(stamp.Boulder)
                        ?FieldStone.Build(stamp.Boulder,s.Width,s.Height,offset.Item1,offset.Item2,pixels,stamp.Mirrored)
                    :stamp.Forage!=ForageForm.None
                        ?ForageArt.Build(stamp.Forage,s.Width,s.Height,offset.Item1,offset.Item2,pixels,stamp.Mirrored)
                    :stamp.Shrub.Grass!=GrassForm.None
                        ?GrassArt.Build(stamp.Shrub.Grass,s.Width,s.Height,offset.Item1,offset.Item2,pixels,stamp.Mirrored)
                    :stamp.Shrub.Tuft!=TuftForm.None
                        ?GroundTuft.Build(stamp.Shrub.Tuft,s.Width,s.Height,offset.Item1,offset.Item2,pixels,stamp.Mirrored)
                    :stamp.Shrub.Authored
                        ?ShrubGeometry.Build(stamp.Shrub,s.Width,s.Height,pixels,stamp.Mirrored)
                        :FieldGrowth.Sculpted(stamp.CropProfile)
                        ?FieldGrowth.Build(s.Width,s.Height,pixels,stamp.CropProfile,stamp.Mirrored,
                            form=>Foliage(s.Width,s.Height,pixels,s.Kind,Boulder.None,0,0,form))
                        :Foliage(s.Width,s.Height,pixels,s.Kind,stamp.Boulder,offset.Item1,offset.Item2,stamp.CropProfile,stamp.Accent,cactus);
            if(stamp.Forage==ForageForm.CopperOre)mesh.Mineral=Boulder.OreCopper;
            else if(FieldStone.Authored(stamp.Boulder))mesh.Mineral=stamp.Boulder;
            var form=stamp.Accent==GroundAccent.Pebble?Form.Stone:
                stamp.Accent==GroundAccent.Driftwood?Form.Branch:stamp.Forage!=ForageForm.None?ForageArt.Surface(stamp.Forage):
                s.Kind switch { Kind.Twig or Kind.Stump or Kind.FallenLog=>Form.Branch, Kind.Rock=>Form.Stone, _=>Form.Shrub };
            proxies[id]=p with { Mesh=mesh,Depth=mesh.Depth,Front=s.Y+s.Height,Form=form };
        }
    }

    // Front and back surfaces have identical art-camera coordinates.
    // Projecting a point along (0,1,1) changes thickness without filling
    // transparent forks, leaf gaps, or the space between separate stems.
    static Structure Foliage(int w,int h,byte[] pixels,Kind shape,Boulder boulder,int offsetX,int offsetY,CropForm cropForm,GroundAccent accent=default,
        FieldGrowth.CactusAxis cactus=default)
    {
        if(shape==Kind.Plant && cropForm==CropForm.GroundFruit)
            return FieldGrowth.GroundFruit(w,h,pixels,leaves=>
                Foliage(w,h,leaves,shape,Boulder.None,0,0,CropForm.LowHead));

        bool twig=shape==Kind.Twig || accent==GroundAccent.Driftwood, brush=shape==Kind.Brush;
        if(accent is GroundAccent.Pebble or GroundAccent.Snow)shape=Kind.Rock;
        bool crop=shape==Kind.Plant, trellis=shape==Kind.Trellis, grass=shape==Kind.Grass;
        bool tree=shape is Kind.FruitTree or Kind.Tree or Kind.Canopy or Kind.Seedling;
        bool stone=shape==Kind.Rock;
        var faces=new List<Facet>();
        int stride=w+1;
        var front=new Vector3[stride*(h+1)];
        var back=new Vector3[front.Length];
        byte At(int x,int y)=>(uint)x<w && (uint)y<h?pixels[y*w+x]:(byte)0;
        var groundContour=twig || brush?GroundContour(w,h,pixels):null;
        // Distance from the nearest transparent boundary gives a local
        // radius. A narrow twig tip stays thin even at the centre of a tile.
        var distance=new int[front.Length];
        for(int y=1;y<h;y++)
        for(int x=1;x<w;x++)
        {
            int i=y*stride+x;
            if(At(x,y)!=0 && At(x-1,y)!=0 && At(x,y-1)!=0 && At(x-1,y-1)!=0)
                distance[i]=1+Math.Min(distance[i-1],distance[i-stride]);
        }
        bool rooted=accent==GroundAccent.None && (shape is Kind.Tree or Kind.FruitTree or Kind.Stump or Kind.Seedling ||
            shape==Kind.Canopy && (h>=56 || h>w || h>=32 && w<=32));
        int rootBand=shape==Kind.Stump?Math.Min(17,Math.Max(6,h/2)):Math.Min(w>=80 || shape==Kind.Canopy && w==64 && h==112?27:19,h/4);
        var roots=rooted?RootFoot.Trace(w,h,pixels,rootBand,shape==Kind.Stump):null;
        // Native Town tree 782 has two tiers of root tips. The rear toes
        // reach the soil 15 rows above the center toe, even with connected
        // bark between those tiers. Keep the crown's full 4x7 frame.
        bool spur=shape==Kind.Canopy && w==64 && h==112 && roots!=null &&
            roots.Ends.Count(end=>end>0) is >=24 and <=31;
        if(spur)
        {
            // Both upper toes have reached the grass by the first wide
            // flare, before the connected lower bark narrows again.
            int rear=roots!.RearRow>0?roots.RearRow:h-21;
            roots=roots with {Y=(roots.Ends.Max()+rear)*.5f-h,RearRow=rear};
        }
        int rootToe=roots?.Ends.Max()??0;
        var trunk=tree?new (float Center,float Radius)[h+1]:Array.Empty<(float,float)>();
        if(tree)
        {
            for(int y=Math.Max(0,h-35);y<=h;y++)
            {
                // A smoothed row width defines a rounded trunk rather
                // than two flat faces divided at the brightest bark pixel.
                float left=0,right=0;
                int rows=0;
                for(int v=Math.Max(0,y-2);v<Math.Min(h,y+2);v++)
                {
                    int l=w,r=-1;
                    for(int x=Math.Max(0,w/2-12);x<Math.Min(w,w/2+13);x++)
                    {
                        if(At(x,v)==0)continue;
                        l=Math.Min(l,x);r=x;
                    }
                    if(r<l)continue;
                    left+=l;right+=r+1;rows++;
                }
                if(rows>0)trunk[y]=((left+right)/(2*rows),(right-left)/(2*rows));
            }
        }

        const int crownLimit=18;
        for(int y=h;y>=0;y--)
        for(int x=w;x>=0;x--)
        {
            int i=y*stride+x;
            if(groundContour!=null)
            {
                float width=Sqrt(groundContour[i]);
                float rise,baseZ;
                if(twig)
                {
                    // Two sides meet at the bark edge. Thick portions
                    // rest on the dirt while the narrow tips taper.
                    rise=.14f+Min(3.35f,1.65f*width);
                    baseZ=Max(0,.14f-.35f*width);
                }
                else
                {
                    // Leaves fan away from the root. Preserve low, thin
                    // tips and put the height in the middle of the rosette.
                    float u=(x-w*.5f)/(w*.5f),v=(y-h*.55f)/(h*.55f);
                    float root=Max(0,1-Sqrt(u*u+v*v));
                    float stemLift=.24f+4.2f*root;
                    float leaf=Min(.95f,.64f*width);
                    rise=stemLift+leaf;
                    baseZ=Max(0,stemLift-leaf-Math.Clamp((root-.43f)*3.2f,0,1)*stemLift);
                }
                float artRow=y-h,top=Min(-artRow,rise);
                front[i]=ArtCamera.Surface(x,artRow,top);
                back[i]=ArtCamera.Surface(x,artRow,Min(top,baseZ));
                continue;
            }
            if(distance[i]>0)distance[i]=Math.Min(distance[i],1+Math.Min(distance[i+1],distance[i+stride]));
            float radius=distance[i];
            int count=0,sum=0;
            for(int v=y-1;v<=y;v++)
            for(int u=x-1;u<=x;u++)
            {
                byte tone=At(u,v);
                if(tone>0){sum+=tone;count++;}
            }
            float toneFactor=.8f+.45f*sum/(255f*Math.Max(1,count));
            float row=y-h;
            // Crop leaves rise from a narrower footprint than bushes.
            // A trellis stands upright with a shallow gap behind its posts.
            float center=-row*(trellis?.90f:grass?.77f:crop?.72f:.57f);
            float thickness=trellis?Min(1.6f,.38f+radius*.35f):
                grass?Min(1.7f,.26f+radius*.56f):
                crop?Min(h*.25f,.45f+Sqrt(radius)*1.3f):Min(h*.26f,.48f+Sqrt(radius)*1.6f);
            if(crop)
            {
                switch(cropForm)
                {
                    case CropForm.LowHead:
                        center=-row*.33f;
                        thickness=Min(w*.33f,.55f+Sqrt(radius)*1.75f);
                        break;
                    case CropForm.Upright:
                    case CropForm.Slender:
                        center=-row*.985f;
                        thickness=Min(-row*.44f,(cropForm==CropForm.Slender?.45f:.88f)*(.48f+Sqrt(radius)));
                        break;
                    case CropForm.Deep:
                        center=-row*.61f;
                        thickness=Min(w*.41f,.95f+Sqrt(radius)*2.65f);
                        break;
                    case CropForm.Rosette:
                    {
                        float crown=1-Abs(2f*x/w-1);
                        center=-row*(.37f+.17f*crown);
                        thickness=Min(w*.29f,.42f+Sqrt(radius)*(1.05f+1.1f*crown));
                        toneFactor=1;
                        break;
                    }
                }
            }
            if(trellis && cropForm is CropForm.BeanFrame or CropForm.HopFrame or CropForm.GrapeFrame)
            {
                // Keep wood skinny where it lines the vine. Inside the
                // frame, broad attached leaves can spread forward.
                float u=(float)x/w;
                float span=cropForm==CropForm.BeanFrame?Abs(u-.5f)*4:Min(u,1-u)*8;
                float leaf=Min(1,span)*Math.Clamp(radius*.63f,0,1);
                if(cropForm==CropForm.GrapeFrame && y<=3)leaf=0;
                center=-row*(.92f-.10f*leaf);
                thickness=Min(4.4f,.46f+leaf*(.92f+2.05f*Sqrt(radius)));
            }
            if(shape is Kind.Stump or Kind.FallenLog)
            {
                // Seat broken wood along the base before rounding its top.
                center=-row*(shape==Kind.Stump?.68f:.37f);
                thickness=Min(h*.27f,.42f+radius*.92f);
            }
            if(shape==Kind.GiantCrop)
            {
                // Large vegetables sit on the dirt with rounded shoulders,
                // unlike ordinary crops that stand over slender stems.
                center=-row*.48f;
                thickness=Min(w*.28f,.8f+Sqrt(radius)*3.0f);
            }
            if(stone)
            {
                // A rock's shoulder sits around its ground footprint.
                // Keep chipped margins thin and give broad surfaces depth.
                center=-row*.46f;
                thickness=Min(h*.29f,.48f+radius*.93f);
                if(boulder!=Boulder.None)
                {
                    // The mine pile is several separate rocks, with depth at
                    // their painted shoulders and shallow joins between them.
                    float lobe=BoulderRelief.At(boulder,x+offsetX,y+offsetY);
                    thickness=Max(thickness,lobe*Math.Clamp(radius*.25f,0,1));
                    center+=2*lobe/Math.Max(1,w);
                    toneFactor=.95f+.18f*sum/(255f*Math.Max(1,count));
                }
            }
            if(tree)
            {
                // Keep the lower trunk near the roots. Crown thickness
                // follows nearby gaps so branches and small saplings stay lean.
                float crown=Math.Clamp((-row/h-.19f)*4,0,1);
                var (trunkCenter,trunkRadius)=trunk[y];
                if(roots!=null)trunkCenter+=(roots.X-trunkCenter)*(1-crown);
                float u=trunkRadius>.01f?(x-trunkCenter)/trunkRadius:0;
                float stem=trunkRadius>.01f
                    ?.14f+Min(3.55f,.46f*trunkRadius)*Sqrt(Max(0,1-u*u))
                    :Min(2.6f,.35f+radius*.5f);
                float canopy=Min(w*.30f,.8f+Sqrt(radius)*3.8f);
                thickness=Min(crownLimit,Min(-row*.55f,stem+(canopy-stem)*crown));
                center=Max(0,-row+(roots?.Y??0));
                toneFactor=1+(toneFactor-1)*crown;
            }
            // A canopy spreads forward of the trunk as well as behind it.
            // Shifting Z and Y by the same amount retains the painted view.
            float z=Min(-row+(tree?crownLimit:0),center+thickness*toneFactor);
            float rearZ=Max(0,center-thickness);
            if(boulder==Boulder.RailClosure)
            {
                // Mountain.draw covers the open treads with a separate
                // 64x80 sprite only while the pass is blocked. Its face
                // stands on the lower field. Give the rear enough depth
                // to intersect the boards, leaving the open flight intact.
                float rise=-row;
                z=Max(0,rise-1.5f);
                rearZ=Max(0,rise-40);
            }
            if(boulder==Boulder.Glittering)
            {
                // A stream blockage sits on the submerged bed but its
                // crown wedges into the arch. Retain the rounded front
                // and carry the solid rear behind the opening. Moving
                // along the art ray preserves every painted contact.
                float rise=-row;
                float join=Math.Clamp(rise/StreamArch.Depth,0,1);
                float shoulder=BoulderRelief.At(boulder,x+offsetX,y+offsetY);
                z=rise+join*(-Terrain.DefaultWater-4+Math.Min(4,shoulder*.36f));
                rearZ=Min(rearZ,Max(0,z-StreamArch.Depth));
            }
            if(cropForm==CropForm.Cactus)
                (z,rearZ)=cactus.Section(x,y,h,radius);
            if(accent==GroundAccent.Snow)
            {
                // One rounded mound centred on the footprint. Keep its
                // base on the floor and its silhouette on the camera ray.
                z=Min(h*.43f,Sqrt(Max(0,radius)*h*.48f));
                rearZ=0;
            }
            if(accent is GroundAccent.Bush or GroundAccent.Flower)
            {
                // Put the foremost painted row at the toe and lean the
                // crown gently away from it. The rear surface and front
                // follow the same holes but have independent thickness.
                float rise=-row;
                float inset=accent==GroundAccent.Flower?.08f:.14f;
                float spread=Min(rise*.32f,.4f+radius*.85f);
                z=rise*(1-inset);
                rearZ=Max(0,z-spread);
            }
            if(roots!=null)
            {
                float lift=roots.Weight(x,y);
                if(spur && y>h-29)
                {
                    float side=Math.Clamp((Math.Abs(x-roots.X)-4f)/4f,0,1);
                    float toe=Math.Clamp((y-roots.RearRow+8)/8f,0,1);
                    lift*=1-side*toe*toe*(3-2*toe);
                }
                // The central root projects in front of the narrower
                // stem and the rear pair. Move both coordinates down
                // the camera ray, preserving the actual alpha holes.
                if(shape==Kind.Canopy && roots.RearRow>0)
                {
                    float tip=rootToe;
                    float r=Math.Clamp((y-roots.RearRow)/Max(1,tip-roots.RearRow),0,1);
                    float centerToe=Max(0,1-Math.Abs(x-roots.X)/6);
                    z+=centerToe*4*r*(1-r)*2.5f;
                }
                z*=lift;rearZ*=lift;
            }
            front[i]=ArtCamera.Surface(x,row,z);
            back[i]=ArtCamera.Surface(x,row,rearZ);
        }
        // Use larger facets through the interior of tall crowns. Leave
        // a pixel around holes and silhouettes at full resolution. Shared
        // edges are straightened on both grids so the lit skin stays closed.
        const int patch=4;
        int columns=w/patch;
        var coarse=boulder!=Boulder.None || shape is Kind.Tree or Kind.Canopy or Kind.FruitTree?new bool[columns*(h/patch)]:null;
        if(coarse!=null)
        {
            void Edge(Vector3[] surface,int a,int step)
            {
                var start=surface[a];var end=surface[a+patch*step];
                for(int i=1;i<patch;i++)
                    surface[a+i*step]=Vector3.Lerp(start,end,(float)i/patch);
            }
            for(int y=patch;y+patch<h;y+=patch)
            for(int x=patch;x+patch<w;x+=patch)
            {
                if(roots!=null && y+patch>=h-rootBand)continue;
                bool interior=true;
                for(int v=-1;v<=patch && interior;v++)
                for(int u=-1;u<=patch && interior;u++)
                    interior=At(x+u,y+v)!=0;
                if(!interior)continue;

                coarse[y/patch*columns+x/patch]=true;
                int a=y*stride+x;
                Edge(front,a,1);Edge(front,a+patch*stride,1);
                Edge(front,a,stride);Edge(front,a+patch,stride);
                Edge(back,a,1);Edge(back,a+patch*stride,1);
                Edge(back,a,stride);Edge(back,a+patch,stride);
            }
        }
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(At(x,y)==0)continue;
            if(coarse!=null && x/patch<columns && y/patch<h/patch && coarse[y/patch*columns+x/patch])
            {
                if(x%patch!=0 || y%patch!=0)continue;
                int ul=y*stride+x,ur=ul+patch,ll=ul+patch*stride,lr=ll+patch;
                Quad(faces,front[ul],front[ur],front[lr],front[ll]);
                Quad(faces,back[ul],back[ll],back[lr],back[ur]);
                continue;
            }
            int a=y*stride+x,b=a+1,c=b+stride,d=a+stride;
            Quad(faces,front[a],front[b],front[c],front[d]);
            Quad(faces,back[a],back[d],back[c],back[b]);
            void Edge(int u,int v)=>Quad(faces,front[v],front[u],back[u],back[v]);
            if(At(x,y-1)==0)Edge(a,b);
            if(At(x+1,y)==0)Edge(b,c);
            if(At(x,y+1)==0)Edge(c,d);
            if(At(x-1,y)==0)Edge(d,a);
        }
        return tree && !twig
            ? new Structure(faces.ToArray(),w,h,Math.Min(h,Math.Max(crownLimit,rootBand)),true,crownLimit,separateShadowParts:shape==Kind.Canopy)
            : new Structure(faces.ToArray(),w,h,h,brush || crop || trellis || grass,
                forwardDepth:boulder==Boulder.Glittering?-Terrain.DefaultWater:0,
                separateShadowParts:cropForm==CropForm.Cactus){NativeContacts=cropForm==CropForm.Cactus};
    }

    // Measure the 16px debris silhouettes against their actual pixel
    // edges. Equal thickness in both axes keeps diagonal branches round.
    static float[] GroundContour(int w,int h,byte[] pixels)
    {
        var edges=new List<(Vector2 A,Vector2 Direction)>();
        bool Solid(int x,int y)=>(uint)x<w && (uint)y<h && pixels[y*w+x]!=0;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(!Solid(x,y))continue;
            if(!Solid(x,y-1))edges.Add((new(x,y),Vector2.UnitX));
            if(!Solid(x,y+1))edges.Add((new(x,y+1),Vector2.UnitX));
            if(!Solid(x-1,y))edges.Add((new(x,y),Vector2.UnitY));
            if(!Solid(x+1,y))edges.Add((new(x+1,y),Vector2.UnitY));
        }
        var radius=new float[(w+1)*(h+1)];
        for(int y=0;y<=h;y++)
        for(int x=0;x<=w;x++)
        {
            if(!Solid(x,y) || !Solid(x-1,y) || !Solid(x,y-1) || !Solid(x-1,y-1))continue;
            float best=float.PositiveInfinity;
            foreach(var (a,direction) in edges)
            {
                var delta=new Vector2(x,y)-a;
                float along=Math.Clamp(Vector2.Dot(delta,direction),0,1);
                best=Min(best,(delta-direction*along).LengthSquared());
            }
            radius[y*(w+1)+x]=Sqrt(best);
        }
        return radius;
    }

    internal static void Quad(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool castsShadow=true)
    {
        void Tri(Vector3 p,Vector3 q,Vector3 r)
        {
            var n=Vector3.Cross(q-p,r-p);
            if(n.LengthSquared()>1e-9f)faces.Add(new(p,q,r,Vector3.Normalize(n),CastsShadow:castsShadow));
        }
        Tri(a,b,c);Tri(a,c,d);
    }

    // Keep the same mesh for ownership, contact and shadow sampling.
    // A 296 stack retreats one unit per column. Its top tile is opaque
    // grass, so the diagonal's rise must come from the map arrangement.
    internal Structure? CliffMesh(Proxy p)
    {
        var s=p.Art;
        if(p.Form!=Form.Cliff || p.Descending || s.Height is <16 or >256 || s.Width>1536)
            return null;
        if(cliffMeshes.TryGetValue(s,out var prior))return prior;
        if(s.CliffLintel)return cliffMeshes[s]=Lintel(p);
        if(stone==null || p.Diagonal && (s.Depth<1 || s.Depth>s.Width || p.Depth<s.Depth+Proxy.FaceRun))
            return cliffMeshes[s]=Plumb(p);
        return cliffMeshes[s]=p.Diagonal?Cliff(p):Straight(p);
    }

    // When the capture cannot see the rock, retain a vertical face rather
    // than falling back to a sloped roof. The cap and foot share the same
    // world-space edge; a diagonal run turns that edge in XY only.
    static Structure Plumb(Proxy p)
    {
        int w=p.Art.Width,h=p.Art.Height;
        float rise=p.Art.CliffRise>0?p.Art.CliffRise:Math.Max(1,h-p.Depth);
        var faces=new List<Facet>();
        for(int x=0;x<w;x++)
        {
            float F(float u)=>p.Diagonal?-Math.Min(u,p.Depth):0;
            float a=F(x),b=F(x+1),depth=Math.Max(1,p.Depth);
            var left=new Vector3(x,a-depth,rise);
            var right=new Vector3(x+1,b-depth,rise);
            var west=new CliffPlane(a,0,rise);
            var east=new CliffPlane(b,0,rise);
            var frontRight=east.Lip(x+1);
            var frontLeft=west.Lip(x);
            var footLeft=west.Foot(x);
            var footRight=east.Foot(x+1);
            Quad(faces,left,right,frontRight,frontLeft);
            Quad(faces,frontLeft,frontRight,footRight,footLeft);
            Quad(faces,footLeft,footRight,right with {Z=0},left with {Z=0});
            Quad(faces,left with {Z=0},right with {Z=0},right,left);
            if(x==0)Quad(faces,left with {Z=0},left,frontLeft,footLeft);
            if(x==w-1)Quad(faces,footRight,frontRight,right,right with {Z=0});
        }
        return new(faces.ToArray(),w,h,(int)Math.Ceiling(p.Depth));
    }

    // Stencil the two exposed sides independently at each art row.
    // A gap open to air can separate the upper shelf from a low outcrop.
    // Keep holes enclosed by the silhouette on the painted surface.
    Structure? Straight(Proxy p)
    {
        var s=p.Art;
        int w=s.Width,h=s.Height;
        var left=new int[h];
        var right=new int[h];
        for(int y=0;y<h;y++)
        {
            int a=0,b=w;
            while(a<b && Sample(s.X+a,s.Y+y)==0)a++;
            while(b>a && Sample(s.X+b-1,s.Y+y)==0)b--;
            left[y]=a;right[y]=b;
        }
        var faces=new List<Facet>();
        var toes=s.PlumbCourse?new int[w]:null;
        if(toes!=null)
            for(int x=0;x<w;x++)
            {
                int last=h;
                while(last>0 && Sample(s.X+x,s.Y+last-1)==0)last--;
                if(Trace(s.X+x,s.Y,s.Y+h,out _,out int foot))last=Math.Min(last,foot-s.Y);
                toes[x]=last;
            }
        for(int x=0;x<w;x++)
        {
            int first=0,last=h;
            while(first<last && Sample(s.X+x,s.Y+first)==0)first++;
            while(last>first && Sample(s.X+x,s.Y+last-1)==0)last--;
            int rim=first;
            if(Trace(s.X+x,s.Y,s.Y+h,out int grass,out int foot))
            {
                last=Math.Min(last,foot-s.Y);
                rim=Math.Max(first,grass-s.Y);
            }
            bool Inside(int y)=>y>=first && y<last && x>=left[y] && x<right[y];
            int row=0;
            while(row<h)
            {
                if(!Inside(row)){row++;continue;}
                int start=row++;
                while(row<h && Inside(row))row++;
                int stop=row;
                float rise=s.PlumbCourse?Min(s.CliffRise,stop-start):
                    s.CliffRise>0?Min(s.CliffRise+6,stop-Math.Clamp(rim,start,stop-1)):
                    Min(h-p.Depth,stop-start-.5f);
                float back=start+rise-h,front=stop-h;
                // The source silhouette cuts the cap on both sides. The
                // face below it is plumb at the measured toe, at every Z.
                var a=new Vector3(x,back,rise);
                var b=new Vector3(x,front,rise);
                var c=new Vector3(x,front,0);
                var d=new Vector3(x,back,0);
                var dx=Vector3.UnitX;
                // Adjacent silhouettes can end on different rows. Share
                // the wall plane at their seam while retaining each paint row.
                float Shift(int neighbour)
                {
                    if(toes==null || (uint)neighbour>=w || toes[neighbour]==0 ||
                        Math.Abs(toes[neighbour]-stop)>8)return 0;
                    return (toes[neighbour]-stop)*.5f;
                }
                var leftShift=Shift(x-1)*new Vector3(0,1,1);
                var rightShift=Shift(x+1)*new Vector3(0,1,1);
                var b0=b+leftShift;
                var b1=b+dx+rightShift;
                var c0=c+leftShift;
                var c1=c+dx+rightShift;
                Quad(faces,a,a+dx,b1,b0);
                Quad(faces,b0,b1,c1,c0);
                Quad(faces,d,c0,c1,d+dx);
                Quad(faces,d,d+dx,a+dx,a);
                Quad(faces,d,a,b0,c0);
                Quad(faces,c1,b1,a+dx,d+dx);
            }
        }
        return faces.Count==0?Plumb(p):new(faces.ToArray(),w,h,(int)Ceiling(p.Depth));
    }

    Structure? Lintel(Proxy p)
    {
        var s=p.Art;
        var faces=new List<Facet>();
        int count=0;
        for(int x=0;x<s.Width;x++)
        {
            int row=0;
            while(row<s.Height)
            {
                if(Sample(s.X+x,s.Y+row)==0){row++;continue;}
                int start=row++;
                while(row<s.Height && Sample(s.X+x,s.Y+row)!=0)row++;
                // The cap is supported by the adjacent full columns. Its
                // underside stays above the passage and lets light through.
                float top=s.CliffRise>0?s.CliffRise:MapGeometry.Lift,bottom=top-(row-start);
                float front=start+top-s.Height,back=front-16;
                var a=new Vector3(x,back,top);
                var b=new Vector3(x,front,top);
                var c=new Vector3(x,front,bottom);
                var d=new Vector3(x,back,bottom);
                var dx=Vector3.UnitX;
                Quad(faces,a,a+dx,b+dx,b);
                Quad(faces,b,b+dx,c+dx,c);
                Quad(faces,d,c,c+dx,d+dx);
                Quad(faces,d,d+dx,a+dx,a);
                Quad(faces,d,a,b,c);
                Quad(faces,c+dx,b+dx,a+dx,d+dx);
                count++;
            }
        }
        // The lower foreground tile shifts the sprite's anchor
        // forward. Include the lintel's rear footprint in shadow space.
        int crown=s.CliffRise>0?s.CliffRise:MapGeometry.Lift;
        int rearDepth=Math.Max(0,s.Height-crown+16);
        if(count==0)
        {
            // Keep the opening below an unseen cap clear.
            var a=new Vector3(0,-16,crown);var b=new Vector3(s.Width,-16,crown);
            var c=new Vector3(s.Width,0,crown);var d=new Vector3(0,0,crown);
            var down=new Vector3(0,0,-8);
            Quad(faces,a,b,c,d);Quad(faces,d+down,c+down,b+down,a+down);
            Quad(faces,d,c,c+down,d+down);Quad(faces,b,a,a+down,b+down);
            Quad(faces,a,d,d+down,a+down);Quad(faces,c,b,b+down,c+down);
        }
        return new(faces.ToArray(),s.Width,s.Height,rearDepth,raisedParts:true,forwardDepth:crown);
    }

    Structure? Cliff(Proxy p)
    {
        var s=p.Art;
        int w=s.Width,h=s.Height;
        if(h<16 || h>256 || w>1536)return null;
        if(!p.Diagonal || s.PlumbCourse)return Straight(p);
        float rise=h-p.Depth;
        var faces=new List<Facet>();
        int measured=0;
        var previous=new Vector3[3];
        var next=new Vector3[3];
        int cap=Math.Min(w,((s.X+s.Depth+15)/16)*16-s.X);
        // The end tile may have a fully transparent outer column. It
        // contributes neither a tall rectangle in orbit nor a shadow.
        bool Empty(int col)
        {
            for(int row=s.Y;row<s.Y+h-s.Depth;row++)
                if(Sample(s.X+col,row)!=0)return false;
            return true;
        }
        int extent=w;
        while(extent>cap && s.X+extent<=width && Empty(extent-1))extent--;
        var toes=new float[extent];
        var starts=new float[extent];
        for(int u=0;u<extent;u++)
        {
            int x=s.X+u;
            float expected=p.Front-Min(u+.5f,s.Depth);
            int end=(int)Ceiling(expected);
            toes[u]=expected-p.Front;
            starts[u]=-p.Depth;
            if(!Trace(x,end-MapGeometry.Lift-(int)Proxy.FaceRun,end,out _,out int foot))continue;
            measured++;
            // Limit alpha noise at the bend. Adjacent tiles can share
            // opaque pixels above or below the actual cliff.
            toes[u]=Math.Min(0,Math.Clamp(foot-expected,-4,6)+expected-p.Front);
            if(u<cap)continue;
            int row=s.Y;
            while(row<end-20 && Sample(x,row)==0)row++;
            starts[u]=row-s.Y-p.Depth;
        }
        for(int u=0;u<=extent;u++)
        {
            // Interpolate the two texel centers at their shared edge.
            // No jump at an atlas boundary or the end of the run.
            int l=Math.Max(0,u-1),r=Math.Min(extent-1,u);
            float front=-Math.Min(u,s.Depth);
            // Retain positive ground run even for a chipped toe.
            float toe=u==0?0:Max(front-2.75f,(toes[l]+toes[r])*.5f);
            float back=Math.Min(front-Proxy.FaceRun,(starts[l]+starts[r])*.5f);
            next[0]=new(u,back,rise);
            next[1]=new(u,toe,rise);
            next[2]=new(u,toe,0);
            if (u>0)
            {
                Quad(faces,previous[0],next[0],next[1],previous[1]);
                Quad(faces,previous[1],next[1],next[2],previous[2]);
                Quad(faces,previous[0] with {Z=0},previous[2],next[2],next[0] with {Z=0});
                Quad(faces,previous[0] with {Z=0},next[0] with {Z=0},next[0],previous[0]);
            }
            if(u==0)Quad(faces,next[0] with {Z=0},next[0],next[1],next[2]);
            if(u==extent)Quad(faces,next[2],next[1],next[0],next[0] with {Z=0});
            (previous,next)=(next,previous);
        }
        return measured==0?Plumb(p):new(faces.ToArray(),w,h,(int)Ceiling(p.Depth));
    }
}
