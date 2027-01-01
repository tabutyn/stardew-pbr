using System.IO.Compression;
using System.Numerics;
using static StardewPBR.IndoorWall;

namespace StardewPBR;

// Coordinates on the sheet identify the asset. A layer and a map cell
// identify a drawing of it. Neither the room nor the neighbors are keys.
internal readonly record struct RoomKey(string Sheet,int Columns,int Tile)
{
    internal bool Mural=>(Sheet,Columns) is ("mermaid_house_tiles",9) or ("qinutroom_tilesheet",14) or
        ("masterycavetilesheet",15) or ("submarine_tilesheet",24);
    internal bool Paper=>Sheet=="walls_and_floors" && Columns==16 && Tile<336;
    // The timber end panels replace the last wallpaper row on Buildings.
    internal bool PanelFoot=>Sheet=="farmhouse_tiles" && Columns==12 && Tile is 204 or 205 or 206;
    internal bool Skirt=>Paper && Tile%48>=32 || PanelFoot;
    internal string Assignment(string layer)=>$"room/{Columns}/{layer}/{this}";
    // A dry wooden deck has a rigid top even at the last pixel
    // next to water. The wet bank solver may only act outside it.
    internal bool Dock=>Sheet=="boattunneltiles" && Columns==10;
    internal bool Planks=>Dock &&
        Tile is >=61 and <=67 or >=71 and <=77 or >=94 and <=96 or >=104 and <=106 or 113;
    internal bool DockEdge=>Dock && Tile is >=61 and <=67 or >=94 and <=96;
    internal bool Flooring=>Sheet=="walls_and_floors" && Columns==16 && Tile>=336;
    public override string ToString()=>Sheet+"#"+Tile;
}

internal readonly record struct FloorEdge(int Rows);

internal sealed class RoomSprite
{
    internal readonly RoomKey Key;
    // Source XY, origin at bottom left. Upright is a rigid quarter turn
    // of these same triangles, cached for the CPU contact/lighting API.
    internal readonly Facet[] Faces;
    internal Facet[] Floor {get;private set;}
    internal readonly int Inset;
    internal readonly bool Overlay,Glazed,Full;
    readonly Lazy<Structure> vertical;
    internal Structure Upright=>vertical.Value;
    internal RoomSprite(RoomKey key,Facet[] faces,int inset,bool overlay)
    {
        Key=key;Faces=faces;Floor=key.Planks?Deck(key,faces):faces;Inset=inset;Overlay=overlay;
        Full=faces.Length==2 && faces[0].A==new Vector3(0,-16,0) &&
            faces[0].C==new Vector3(16,0,0) && faces[1].B==new Vector3(0,0,0);
        Glazed=faces.Any(f=>!f.CastsShadow);
        vertical=new(()=>{
            Vector3 Up(Vector3 p)=>new(p.X,-inset,-p.Y-inset);
            var model=new Structure(faces.Select(f=>new Facet(Up(f.A),Up(f.B),Up(f.C),Vector3.UnitY,f.CastsShadow)).ToArray(),
                16,16,inset+1,raisedParts:true){NativeContacts=Glazed};
            model.StampUprightEdges();
            return model;
        });
    }

    // A recessed threshold exposes just the leading rows of the
    // existing board. Its UV origin and the native Back remain fixed.
    readonly Dictionary<FloorEdge,Facet[]> ends=new();
    internal Facet[] End(FloorEdge edge)
    {
        if(!Full || edge.Rows is <=0 or >=16)throw new ArgumentException("Invalid floor end");
        lock(ends)
        {
            if(ends.TryGetValue(edge,out var part))return part;
            Vector3 Cut(Vector3 p)=>p with {Y=Math.Min(p.Y,edge.Rows-16)};
            return ends[edge]=Floor.Select(f=>new Facet(Cut(f.A),Cut(f.B),Cut(f.C),f.Normal,f.CastsShadow)).ToArray();
        }
    }

    void ClipFloor(BinaryReader reader)
    {
        var runs=reader.ReadBytes(32);
        if(!Full)return;
        var patches=new List<Facet>();
        for(int y=0;y<16;)
        {
            int left=runs[2*y],right=runs[2*y+1],top=y++;
            while(y<16 && left==runs[2*y] && right==runs[2*y+1])y++;
            if(left>=right)continue;
            if(top==0 && y==16 && left==0 && right==16)return;
            var a=new Vector3(left,top-16,0);var b=new Vector3(right,y-16,0);
            patches.Add(new(a,new(right,top-16,0),b,Vector3.UnitZ));
            patches.Add(new(b,new(left,y-16,0),a,Vector3.UnitZ));
        }
        // A completely black stamp can still be selected in the Atlas.
        // The room's exterior mask omits it from the floor.
        if(patches.Count>0)Floor=patches.ToArray();
    }

    // Only the outer cuts of the board drawings have end grain.
    // Stop the end at the last solid row of a partial-width sill.
    static Facet[] Deck(RoomKey key,Facet[] top)
    {
        bool left=key.Tile is 61 or 71,right=key.Tile is 96 or 106;
        if(top.Length==0 || !key.DockEdge && !left && !right)return top;
        var faces=top.ToList();
        var down=Terrain.DefaultWater*Vector3.UnitZ;
        void End(Vector3 a,Vector3 b,Vector3 n)
        {
            faces.Add(new(a,b,b+down,n));
            faces.Add(new(b+down,a+down,a,n));
        }
        float last=top.Max(f=>Math.Max(f.A.Y,Math.Max(f.B.Y,f.C.Y)));
        if(key.DockEdge)End(new(16,-16,0),new(0,-16,0),-Vector3.UnitY);
        if(left)End(new(0,-16,0),new(0,last,0),-Vector3.UnitX);
        if(right)End(new(16,last,0),new(16,-16,0),Vector3.UnitX);
        return faces.ToArray();
    }

    static readonly Lazy<Dictionary<RoomKey,RoomSprite>> assets=new(Read);
    internal static IEnumerable<RoomSprite> All=>assets.Value.Values;
    internal static RoomSprite? Find(RoomKey key)=>assets.Value.GetValueOrDefault(key);
    internal static RoomSprite Get(RoomKey key)=>Find(key)??throw new InvalidDataException($"Unbaked interior source {key}");
    // First painted row of each column, excluding the opaque matte.
    // A drawing assembles these strips only after a full stamp match.
    internal byte[] Crown {get;private init;}=Array.Empty<byte>();
    internal const int Version=5;
    readonly Dictionary<(int Height,Board Socket),Facet[]> timber=new();
    static readonly Dictionary<Trim,(int Back,int Front,Facet[] Faces)> returns=new();

    // Bind a pre-baked join to its own source once. Placement, straight
    // runs and duplicate drawings never create additional meshes.
    readonly Dictionary<Trim,Structure> rims=new();
    internal Structure Return(Trim trim)
    {
        var key=trim.GlassTile>=0?trim with {Side=Side.Front}:
            trim with {Strip=trim.Strip is { } b?b with {StraightOffset=0}:null};
        lock(rims)
        {
            if(!rims.TryGetValue(key,out var mesh))rims.Add(key,mesh=Bind(key));
            return mesh;
        }
    }

    Structure Bind(Trim trim)
    {
        // On an unregistered custom course the source cap still exists.
        // Never invent a vertical return. The installed-map audit rejects
        // every non-cutaway cap with an absent physical mesh.
        var (back,front,solid)=!trim.Cutaway && returns.TryGetValue(trim,out var part)
            ?part:(16,0,Array.Empty<Facet>());
        if(trim.Timber is { } board)
        {
            solid=timber.GetValueOrDefault((trim.Height,board))??Array.Empty<Facet>();
            back=16;front=board.Offset;
        }
        var p=new Vector3(0,trim.Height,trim.Height);
        var paint=Faces.Select(f=>new Facet(f.A+p,f.B+p,f.C+p,f.Normal)).ToArray();
        var result=new Structure(paint,16,16,back,forwardDepth:front,physicalFaces:solid);
        if(trim.Strip!=null || trim.Timber!=null)result.UsePaintedContacts();
        return result;
    }
    static Dictionary<RoomKey,RoomSprite> Read()
    {
        using var stream=typeof(RoomSprite).Assembly.GetManifestResourceStream("StardewPBR.RoomSprites")
            ??throw new InvalidDataException("Missing room sprite library");
        using var reader=new BinaryReader(new GZipStream(stream,CompressionMode.Decompress));
        if(reader.ReadInt32()!=Version)throw new InvalidDataException("Wrong room sprite library version");
        var result=new Dictionary<RoomKey,RoomSprite>();
        int count=reader.ReadInt32();
        for(int i=0;i<count;i++)
        {
            var key=new RoomKey(reader.ReadString(),reader.ReadInt32(),reader.ReadInt32());
            int inset=reader.ReadByte();
            bool overlay=reader.ReadBoolean();
            var faces=new Facet[reader.ReadUInt16()];
            Vector3 Point()=>new(reader.ReadByte(),reader.ReadByte()-16,0);
            for(int j=0;j<faces.Length;j++)faces[j]=new(Point(),Point(),Point(),Vector3.UnitZ,reader.ReadBoolean());
            var sprite=new RoomSprite(key,faces,inset,overlay){Crown=reader.ReadBytes(16)};
            if(reader.ReadBoolean())sprite.ClipFloor(reader);
            result.Add(key,sprite);
        }
        int sockets=reader.ReadInt32();
        for(int i=0;i<sockets;i++)
        {
            int Int()=>reader.ReadInt32();
            int height=Int();bool rear=reader.ReadBoolean();
            var side=(Side)reader.ReadByte();int glass=Int();
            Band? band=reader.ReadBoolean()?new Band(Int(),Int(),Int(),reader.ReadBoolean(),South:Int()):null;
            int back=Int(),front=Int();
            var faces=new Facet[Int()];
            Vector3 V()=>new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for(int j=0;j<faces.Length;j++)faces[j]=new(V(),V(),V(),V());
            returns.Add(new(height,rear,Side:side,GlassTile:glass,Strip:band),(back,front,faces));
        }
        int boards=reader.ReadInt32();
        for(int i=0;i<boards;i++)
        {
            var key=new RoomKey(reader.ReadString(),reader.ReadInt32(),reader.ReadInt32());
            int height=reader.ReadByte();
            var socket=new Board(reader.ReadByte(),reader.ReadSByte(),reader.ReadBoolean());
            var faces=new Facet[reader.ReadUInt16()];
            Vector3 Point()=>new(reader.ReadSByte(),reader.ReadSByte(),reader.ReadSByte());
            for(int j=0;j<faces.Length;j++)faces[j]=new(Point(),Point(),Point(),Vector3.Normalize(Point()));
            result[key].timber.Add((height,socket),faces);
        }
        return result;
    }
}

// The same source can be painted on a support, stand upright, or cover
// an existing object. Only placement changes. Cell coordinates are global.
internal readonly record struct RoomFixture(Design Model,int Left,int Top);
internal readonly record struct RoomPiece(RoomSprite Asset,int X,int Y,string Layer,
    IndoorWall.Span? Course=null,IndoorWall.Trim? Trim=null,RoomFixture? Fixture=null,uint[]? Backing=null,RoomFold.Panel? Fold=null,FloorEdge? Edge=null,string? Correction=null)
{
    internal Facet[] Floor=>Edge is { } edge?Asset.End(edge):Asset.Floor;
    internal int Level=>Course is { } wall?wall.Bottom-16*(Y+1)+Asset.Inset:0;
    internal bool Standing=>Fold!=null || Course!=null && Asset.Faces.Length!=0;
    // A newly marked fixture uses its own upright stamp until a complete
    // connected drawing supplies the geometry. It is never a wall support.
    internal bool SingleFixture=>Correction=="Fixture" && Fixture==null && Asset.Faces.Length>0;
    internal bool Mounted=>Standing || Trim!=null || SingleFixture;
    internal Structure Panel=>Fold?.Solid??Asset.Upright;
    internal string Role=>Correction??(Asset.Overlay?"Overlay":Asset.Faces.Length==0?"Empty":
        Trim!=null?"Trim":Standing && Fixture is { } f && Builder.Room(f.Model)?.Motif!=null?"Fixture":Standing?"Wall":Fixture!=null?"Fixture":Layer=="Back"?"Floor":"Surface");
}

// An isolated draw references an existing source buffer. Picking, orbit
// and the scanner use its true instance transform, including the wall foot.
internal readonly record struct RoomDraw(RoomPiece Piece,Facet[] Faces,Vector3 Offset,int Owner)
{
    internal static RoomDraw Select(Scene scene,RoomPiece piece)
    {
        var area=scene.Frame.Area;
        var origin=new Vector3(piece.X*16-area.X,piece.Y*16+16-area.Y,0);
        if(piece.Correction is "Overlay" or "Empty")return new(piece,Array.Empty<Facet>(),origin,-1);
        if(piece.Mounted && (piece.Role!="Fixture" || piece.SingleFixture))
        {
            foreach(var (id,part) in scene.Frame.World.RoomParts)
            {
                if(part.X!=piece.X || part.Y!=piece.Y || part.Asset!=piece.Asset)continue;
                var p=scene.Proxies[id];
                var mesh=p.Mesh!;
                var shape=mesh.WorldFaces.Length>0?mesh.WorldFaces:mesh.Faces;
                return new(piece,shape,WorldPrimitives.Placement(p,scene.Support(p)+p.Lift),id);
            }
            throw new InvalidDataException($"Unpublished interior source {piece.Asset.Key}");
        }
        if(piece.Fixture is { } fixture)
        {
            if(!scene.Frame.World.RoomFixtures.TryGetValue(fixture,out int id) ||
                scene.Proxies[id] is not {Mesh:{ } mesh} p || p.Art.Design!=fixture.Model)
                throw new InvalidDataException($"Missing fixture owner {fixture} for {piece.Asset.Key}");
            return new(piece,mesh.WorldFaces,WorldPrimitives.Placement(p,scene.Support(p)+p.Lift),id);
        }
        return new(piece,piece.Layer=="Back"?piece.Floor:piece.Asset.Faces,origin,-1);
    }

    internal (Vector3 Center,float Diameter) Bounds()
    {
        if(Faces.Length==0)return (Offset,16);
        var min=Faces[0].A;var max=min;
        void Add(Vector3 p){min=Vector3.Min(min,p);max=Vector3.Max(max,p);}
        foreach(var f in Faces){Add(f.A);Add(f.B);Add(f.C);}
        return (Offset+.5f*(min+max),(max-min).Length());
    }
}
