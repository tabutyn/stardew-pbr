namespace StardewPBR;

// Coordinates are absolute map tiles. The packed colours are detached copies
// of 16 x 16 source frames. A preview can share this object with play, even
// after a map reload or a change of animation phase.
internal enum TerrainLayout : byte { Legacy,Town,Forest,Outdoor }
internal enum TerrainRole : byte { Ground,Base,Wall,Crest }

internal readonly record struct TerrainSprite(string Family,string Layer,int Id,TerrainRole Role)
{
    internal bool Water {get;init;}=false;
    internal string Label=>Role.ToString();

    // xTile can use different separators, seasons and case for the same
    // native art. A custom atlas with a different row stride is unrelated.
    internal static string SheetFamily(string path,int columns)
    {
        string family=ShoreCatalog.Family(path);
        if(family.Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
            return columns==25?"outdoorsTileSheet":"custom/"+path;
        if(family.Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase))
            return columns==16?"outdoorsTileSheet2":"custom/"+path;
        if(family.Equals("island_tilesheet_1",StringComparison.OrdinalIgnoreCase))
            return columns==32?"island_tilesheet_1":"custom/"+path;
        if(family.Equals("town",StringComparison.OrdinalIgnoreCase))
            return columns==32?"town":"custom/"+path;
        return family;
    }

    internal static TerrainRole Room(int row,int top,int bottom)=>
        row*16<=top?TerrainRole.Crest:(row+1)*16>=bottom?TerrainRole.Base:TerrainRole.Wall;

    // Resolve before sampling alpha. The scanner, the Atlas and live
    // capture must all request the same ink on a structural layer.
    internal static TerrainRole Classify(string source,string family,int columns,string layer,int x,int y,int id,
        TerrainLayout layout=TerrainLayout.Legacy)
    {
        const TerrainRole ground=TerrainRole.Ground,wall=TerrainRole.Wall,crest=TerrainRole.Crest,foot=TerrainRole.Base;
        if(family=="outdoorsTileSheet")
        {
            if(columns!=25)return ground;
            bool back=layer.StartsWith("Back",StringComparison.Ordinal);
            if(!back || layout!=TerrainLayout.Legacy)
            {
                var role=SpriteTile.NativeRole(new(family,id));
                if(role!=ground)return role;
            }
            if(!back && id is 1684 or 1709)return id==1684?wall:foot;
        }
        if(family=="outdoorsTileSheet2")
        {
            if(columns!=16 || SurfaceArt.Boulder(family,id) || id is 612 or 613 or 628 or 736 or 737 or 752 or 753 or 768 or 769)return ground;
            var role=SpriteTile.NativeRole(new(family,id));
            if(role!=ground)return role;
        }
        if(family=="island_tilesheet_1" && columns==32)return SpriteTile.NativeRole(new(family,id));
        if(!CliffAtlas.Target(source,family,layer,x,y,id))return ground;
        return family switch {
            "DesertTiles" when id is >=119 and <=122=>crest,
            "DesertTiles" when id is 41 or >=167 and <=170=>foot,
            "outdoorsTileSheet2" when source=="Summit" || id is 449 or 450 or 465 or 466=>crest,
            _=>wall
        };
    }
}

internal sealed partial class TerrainSpriteMap
{
    internal readonly int Width,Height;
    readonly int[] heads;
    readonly record struct Node(TerrainSprite Sprite,int Sheet,int Below,uint[]? Ink,bool Animated,bool Visible,uint[]? Profile);
    readonly Node[] entries;

    internal readonly TerrainLayout Layout;
    // Edits can only name a role. Model identity always comes from the layer.
    readonly IReadOnlyDictionary<SpriteKey,TerrainRole>? assignments;
    static SpriteTile Resolve(SpriteKey key,IReadOnlyDictionary<SpriteKey,TerrainRole>? choices)=>
        choices!=null && choices.TryGetValue(key,out var role)?SpriteTile.Get(key,role):SpriteTile.Get(key);
    readonly Dictionary<SpriteKey,SpriteTile> authored=new();
    internal SpriteTile AssetFor(SpriteKey key)=>authored.TryGetValue(key,out var body)?body:Resolve(key,assignments);
    internal SpriteTile Asset(TerrainSprite s)
    {
        var tile=AssetFor(new(s.Family,s.Id));
        return s.Role==TerrainRole.Ground && (tile.Inlay || tile.InnerTurf ||
            Layout!=TerrainLayout.Legacy && s.Layer=="Back" && tile.Front)?SpriteTile.Get(tile.Key,TerrainRole.Ground):tile;
    }
    internal bool Assigned(TerrainSprite s)=>authored.ContainsKey(new(s.Family,s.Id)) ||
        assignments?.ContainsKey(new(s.Family,s.Id))==true;
    internal bool HasAssignment(int x,int y)
    {
        if(assignments!=null || authored.Count!=0)
            for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
                if(Assigned(entries[k-1].Sprite))return true;
        return false;
    }
    readonly Lazy<SpriteLandscape>? assembly;
    internal SpriteLandscape? Landscape=>assembly?.Value;
    // Bind hard floor contacts from the complete detached plan, never
    // from just the visible rectangle. Leave the shared art cache immutable.
    internal SpriteLandscape? Assemble(TileInfo[] tiles)
    {
        if(!Mixed)return Landscape;
        var plan=tiles[0].Plan;
        if(plan==null && tiles.Length!=Width*Height)return Landscape;
        Dictionary<int,int>? floors=null;
        for(int i=0;i<Width*Height;i++)
        {
            var t=plan?.At(i)??tiles[i];
            if(t.FixedHeight && !t.Water && !t.Deck)
                (floors??=new())[i]=t.SurfaceZ.GetValueOrDefault();
        }
        return floors==null?Landscape:new SpriteLandscape(this,floors);
    }
    internal bool UsesAssets=>assembly!=null;
    // A mixed layout can contain a separate native assembly (e.g. a
    // waterfall arch or a bridge bed). Keep its captured inputs available.
    internal bool Mixed=>Layout==TerrainLayout.Outdoor;
    // Require an installed outdoor atlas with an actual stone course.
    // A stray boulder, an indoor reuse of an ID or a decorative toe
    // cannot switch the map to a structural interpretation.
    internal static bool HasCourses(int width,int height,Func<int,int,SpriteKey?> wall)
    {
        for(int x=0;x<width;x++)
        {
            int run=0;
            for(int y=0;y<height;y++)
            {
                if(wall(x,y) is not { } key || SpriteTile.Get(key) is not {Front:true} stone)
                {run=0;continue;}
                if(stone.EndsCourse && run>=2)return true;
                run=stone.EndsCourse?0:run+1;
            }
        }
        return false;
    }
    internal IEnumerable<(int X,int Y,TerrainSprite Sprite)> Stamps()
    {
        for(int i=0;i<heads.Length;i++)
        for(int k=heads[i];k!=0;k=entries[k-1].Below)
            yield return (i%Width,i/Width,entries[k-1].Sprite);
    }

    TerrainSpriteMap(int width,int height,int[] heads,Node[] entries,TerrainLayout layout,
        IReadOnlyDictionary<SpriteKey,TerrainRole>? assignments,IReadOnlyDictionary<SpriteKey,SpriteTile.Piece>? models)
    {
        this.assignments=assignments;
        if(models!=null)foreach(var (key,body) in models)
        {
            var original=Resolve(key,assignments);
            if(original.Barrier)authored[key]=new(key,original.Role,body);
        }
        Width=width;Height=height;
        this.heads=heads;
        this.entries=entries;
        Layout=layout;
        if(layout!=TerrainLayout.Legacy)
        {
            ClassifyInlays();
            assembly=new(()=>new SpriteLandscape(this));
        }
        else ResolveCourses();
        IndexFinishes();
    }

    // Some inserts are also used as paint on unrelated structures.
    // Classify them once, before publishing the native stack to any
    // consumer. Only a strip bracketed by cliff sockets acts as stone.
    void ClassifyInlays()
    {
        bool CoveredLanding(int i)
        {
            for(int j=heads[i];j!=0;j=entries[j-1].Below)
                if(entries[j-1] is {Animated:false,Sprite:{Layer:"Buildings",Family:"outdoorsTileSheet",Id:812}} slab)
                    return (slab.Profile??slab.Ink)?.All(c=>c>>24==255)==true;
            return false;
        }
        SpriteTile? Stone(int i)
        {
            if((uint)i>=heads.Length)return null;
            for(int k=heads[i];k!=0;k=entries[k-1].Below)
                if(Asset(entries[k-1].Sprite) is {Barrier:true} tile)return tile;
            return null;
        }
        for(int i=0;i<heads.Length;i++)
        for(int k=heads[i];k!=0;k=entries[k-1].Below)
        {
            ref var node=ref entries[k-1];
            var stamp=node.Sprite;
            if(stamp.Role==TerrainRole.Ground || Assigned(stamp))continue;
            var tile=Asset(stamp);
            // A solid landing can be on the collision layer above a
            // placeholder rock. In the same atlas an open span leaves
            // the rock visible. Never cut behind a transparent board.
            if(stamp.Layer=="Back" && tile.Front && !node.Animated &&
                Tile(i%Width,i/Width,"Buildings",staticOnly:true)==812 &&
                !HasAssignment(i%Width,i/Width) && CoveredLanding(i))
            {
                node=node with {Sprite=stamp with {Role=TerrainRole.Ground}};
                continue;
            }
            // An inside corner can also finish the turf one row behind
            // the lip. Both ports must be closed before treating it as
            // paint. Never infer a missing neighbour at a map boundary.
            if(tile.InnerTurf && Foreground(stamp.Layer) && !node.Animated)
            {
                var turn=tile.Boundary!.Value;
                int dx=turn.East>=0?1:-1;
                if(i<Width || (uint)(i%Width+dx)>=Width ||
                    Stone(i-Width)?.Boundary?.LowerPort==turn.North ||
                    Stone(i+dx)?.Boundary?.Exit(-dx) is >=0)continue;
                if(Stone(i-Width+dx)?.Boundary?.Exit(-dx)!=0)continue;
                node=node with {Sprite=stamp with {Role=TerrainRole.Ground},Visible=false};
                continue;
            }
            if(!tile.Inlay)continue;
            int a=i,b=i;
            while(Stone(a-Width)?.Front==true)a-=Width;
            while(Stone(b+Width)?.Front==true)b+=Width;
            if(Stone(a)?.StartsCourse==true && Stone(b)?.EndsCourse==true)continue;
            node=node with {Sprite=stamp with {Role=TerrainRole.Ground},
                Visible=stamp.Layer.StartsWith("Back",StringComparison.Ordinal)};
        }
    }

    internal sealed class Builder
    {
        readonly int width,height;
        readonly int[] heads;
        readonly List<Node> entries=new();
        readonly Dictionary<(int Sheet,int Frame),uint[]> frames=new();

        readonly Dictionary<(int Sheet,int Frame),uint[]> profiles=new();
        readonly TerrainLayout layout;
        bool hasCorrection;
        internal Builder(int width,int height,bool assemble=false,bool forest=false)
            :this(width,height,!assemble?TerrainLayout.Legacy:forest?TerrainLayout.Forest:TerrainLayout.Town) {}

        readonly Dictionary<SpriteKey,TerrainRole>? assignments;
        readonly IReadOnlyDictionary<SpriteKey,SpriteTile.Piece>? models;
        internal Builder(int width,int height,TerrainLayout layout,
            IReadOnlyDictionary<SpriteKey,TerrainRole>? assignments=null,IReadOnlyDictionary<SpriteKey,SpriteTile.Piece>? models=null)
        {
            this.models=models;
            if(assignments?.Count>0)
            {
                // Saved choices can outlive a catalog revision. Only an
                // effective change may affect matching or activate a layer.
                foreach(var pair in assignments)
                    if(SpriteTile.NativeRole(pair.Key)!=pair.Value)
                        (this.assignments??=new()).Add(pair.Key,pair.Value);
            }
            this.width=width;this.height=height;this.layout=layout;
            heads=new int[checked(width*height)];
        }

        internal void Add(int x,int y,TerrainSprite sprite,int sheet=0,bool animated=false,
            Func<int,int,uint>? sample=null,Func<int,int,uint>? profile=null)
        {
            if((uint)x>=width || (uint)y>=height || sprite.Id<0)return;
            var key=new SpriteKey(sprite.Family,sprite.Id);
            bool assigned=models?.ContainsKey(key)==true || assignments?.ContainsKey(key)==true;
            // A partial map may lack a complete stock course. Opt it into
            // mixed terrain only when a corrected sprite actually occurs.
            hasCorrection|=assigned;
            if(!assigned && SurfaceArt.Boulder(key.Family,key.Id))sprite=sprite with {Role=TerrainRole.Ground};
            if(assigned || layout!=TerrainLayout.Legacy)
            {
                var tile=Resolve(key,assignments);
                if(tile.Barrier || assigned)
                    sprite=sprite with {Role=tile.Role};
            }
            uint[]? pixels=null;
            if(sample!=null && !frames.TryGetValue((sheet,sprite.Id),out pixels))
            {
                pixels=new uint[256];
                for(int i=0;i<256;i++)pixels[i]=sample(i%16,i/16);
                frames[(sheet,sprite.Id)]=pixels;
            }
            int index=y*width+x;
            bool visible=sprite.Role!=TerrainRole.Ground || sprite.Layer.StartsWith("Back",StringComparison.Ordinal);
            uint[]? shape=null;
            if(profile!=null && !profiles.TryGetValue((sheet,sprite.Id),out shape))
            {
                shape=new uint[256];
                for(int i=0;i<256;i++)shape[i]=profile(i%16,i/16);
                profiles[(sheet,sprite.Id)]=shape;
            }
            entries.Add(new(sprite,sheet,heads[index],pixels,animated,visible,shape));
            heads[index]=entries.Count;
        }

        internal TerrainSpriteMap Finish()=>new(width,height,(int[])heads.Clone(),entries.ToArray(),
            hasCorrection && layout==TerrainLayout.Legacy?TerrainLayout.Outdoor:layout,hasCorrection?assignments:null,models);
    }

    int Head(int x,int y)=>(uint)x<Width && (uint)y<Height?heads[y*Width+x]:0;

    internal static bool NeedsInk(string layer,bool animated,bool hasBack)=>
        layer=="Back" || !animated && (Foreground(layer) || layer=="Buildings" && !hasBack);

    internal static bool Foreground(string layer)=>layer.StartsWith("Front",StringComparison.Ordinal) ||
        layer.StartsWith("AlwaysFront",StringComparison.Ordinal);

    // One bit per segment along the projected native tile boundary.
    // Only opaque, permanent ink above the structural owner counts.
    // No dependence on camera, animation phase, actors or review filters.
    internal readonly record struct Cover(ushort North,ushort East,ushort South,ushort West);
    internal Cover BorderCover(int i,TerrainSprite? owner)
    {
        int north=0,east=0,south=0,west=0;
        for(int k=heads[i];k!=0;k=entries[k-1].Below)
        {
            ref readonly var node=ref entries[k-1];
            if(node.Sprite==owner)break;
            if(node.Animated || (node.Profile??node.Ink) is not { } ink || !Foreground(node.Sprite.Layer))continue;
            for(int j=0;j<16;j++)
            {
                if(ink[j]>>24==255)north|=1<<j;
                if(ink[16*j+15]>>24==255)east|=1<<j;
                if(ink[240+j]>>24==255)south|=1<<j;
                if(ink[16*j]>>24==255)west|=1<<j;
            }
        }
        return new((ushort)north,(ushort)east,(ushort)south,(ushort)west);
    }

    internal int Tile(int x,int y,string layer,string family="outdoorsTileSheet",bool staticOnly=false)
    {
        for(int k=Head(x,y);k!=0;)
        {
            ref readonly var node=ref entries[k-1];
            if(node.Sprite.Layer==layer && node.Sprite.Family==family && !(staticOnly && node.Animated))
                return node.Sprite.Id;
            k=node.Below;
        }
        return -1;
    }

    // Ignore a declassified cliff when matching structural patterns.
    // All other matches use the original frame number.
    internal int ModelId(int x,int y,string layer,string family="outdoorsTileSheet",bool staticOnly=false)
    {
        int id=Tile(x,y,layer,family,staticOnly);
        return id>=0 && assignments!=null && assignments.TryGetValue(new(family,id),out var role)
            && role==TerrainRole.Ground?-1:id;
    }

    // Read a specific source layer even when a foreground decoration
    // covers it. Missing atlas data is different from transparent ink.
    internal uint? Pixel(string layer,int x,int y,string family="outdoorsTileSheet")
    {
        if(x<0 || y<0)return null;
        for(int k=Head(x/16,y/16);k!=0;)
        {
            ref readonly var node=ref entries[k-1];
            if(node.Sprite.Layer==layer && node.Sprite.Family==family)
                return node.Ink?[(y%16)*16+x%16];
            k=node.Below;
        }
        return null;
    }

    internal bool RockOverBed(int x,int y)=>BedCover(x,y)!=null;
    internal SpriteTile? BedCover(int x,int y)
    {
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            var stamp=entries[k-1].Sprite;
            if(stamp.Layer!="Back" && entries[k-1].Ink!=null && Asset(stamp) is {Barrier:true} tile)return tile;
        }
        return null;
    }

    internal int Wall(int x,int y)=>Tile(x,y,"Buildings",staticOnly:true);

    int Find(int x,int y,string layer,int sheet)
    {
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            ref readonly var node=ref entries[k-1];
            if(node.Sprite.Layer==layer && node.Sheet==sheet)return k;
        }
        return 0;
    }

    // One sheet identity per stack. Cross-layer trim must be explicitly
    // requested. A frame number from a different sheet is never a match.
    internal readonly record struct Course(TerrainSpriteMap Map,int X,int Y,int Sheet,bool Overlay)
    {
        internal int Frame(int n,string layer,bool fixedOnly=false)
        {
            int k=Map.Find(X,Y-n,layer,Sheet);
            if(k==0)return -1;
            ref readonly var node=ref Map.entries[k-1];
            return fixedOnly && node.Animated?-1:node.Sprite.Id;
        }

        internal int Above(int n)
        {
            int front=Overlay?Frame(n,"Front"):-1;
            return front>=0?front:Frame(n,"Buildings");
        }
        internal int FrontCrest=>Frame(3,"Front",true);
    }

    internal Course? Outdoor(int x,int y,bool overlay=false)
    {
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            ref readonly var node=ref entries[k-1];
            if(node.Sprite.Layer==(overlay?"Front":"Buildings") && node.Sprite.Family=="outdoorsTileSheet")
                return new(this,x,y,node.Sheet,overlay);
        }
        return null;
    }

    // Resolve the role before publishing the snapshot. Some outdoor
    // frames are infill on one course and its crest on another. Galleries
    // cut from continuous stone have no special cap sprite, so only mark
    // the ends of an unbroken face with at least one intervening wall.
    void ResolveCourses()
    {
        for(int y=0;y<Height;y++)
        for(int x=0;x<Width;x++)
        for(int k=Head(x,y);k!=0;k=entries[k-1].Below)
        {
            ref readonly var node=ref entries[k-1];
            var stamp=node.Sprite;
            if(stamp.Family=="outdoorsTileSheet" && stamp.Layer=="Buildings" && stamp.Role==TerrainRole.Base)
            {
                var stack=new Course(this,x,y,node.Sheet,false);
                if(CliffArt.Match(stamp.Id,stack.Above,stack.FrontCrest,northEdge:y==2) is not { } art)continue;
                for(int n=1;n<=4;n++)
                {
                    int id=art.At(n);
                    if(id<0)continue;
                    string layer=stack.Above(n)==id?"Buildings":"Front";
                    int index=Find(x,y-n,layer,node.Sheet);
                    if(index!=0 && entries[index-1].Sprite.Id==id && !SpriteTile.Get(new(stamp.Family,id)).Side)
                        Set(index,n>=3?TerrainRole.Crest:TerrainRole.Wall);
                }
            }
            else if(stamp.Role==TerrainRole.Wall &&
                stamp.Family is "mine" or "cave" or "bugLandTiles" or "Mines/volcano_dungeon" or "Mines/volcano_caldera")
            {
                int sheet=node.Sheet;
                int Rock(int row)
                {
                    int at=Find(x,row,stamp.Layer,sheet);
                    return at!=0 && entries[at-1].Sprite.Role!=TerrainRole.Ground?at:0;
                }
                if(Rock(y-1)!=0 || Rock(y+1)==0 || Rock(y+2)==0)continue;
                int end=y+2;
                while(Rock(end+1)!=0)end++;
                Set(k,TerrainRole.Crest);
                Set(Rock(end),TerrainRole.Base);
            }
        }

        void Set(int k,TerrainRole role)
        {
            ref var node=ref entries[k-1];
            node=node with { Sprite=node.Sprite with {Role=role},Visible=true };
        }
    }

    internal int? OutdoorFoot(int x,int y)
    {
        if(Outdoor(x,y) is not { } stack)return null;
        int id=stack.Above(0);
        var stamp=entries[Find(x,y,"Buildings",stack.Sheet)-1].Sprite;
        // A descending crest also meets the lower landing. The map adapter
        // must agree with the connected solver at that physical socket.
        if(!Asset(stamp).EndsCourse)return 0;
        return Terrain.CliffStack(id,stack.Above(1),stack.Above(2),
            id is 365 or 371 or 396 or 443 or 539 or 542?stack.Above(3):-1)?id:0;
    }

    // Honor holes down to the next terrain sprite. Furniture and trees
    // never replace the stone below them. Unknown sheets retain their
    // ground identity but cannot create a cliff from a coincident number.
    internal TerrainSprite? At(int x,int y,out uint ink)
    {
        ink=0;
        if(x<0 || y<0)return null;
        int pixel=(y&15)*16+(x&15);
        for(int k=Head(x/16,y/16);k!=0;)
        {
            ref readonly var node=ref entries[k-1];
            k=node.Below;
            var sprite=node.Sprite;
            if(!node.Visible)continue;
            if(node.Ink!=null)
            {
                uint value=node.Ink[pixel];
                if(value>>24<128)continue;
                ink=value;
            }
            return sprite;
        }
        return null;
    }
}
