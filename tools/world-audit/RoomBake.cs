using StardewPBR;
using System.Numerics;
using static StardewPBR.IndoorWall;
using System.IO.Compression;

// Offline extraction. Only geometry and source identifiers enter the mod.
// Transparent texels and soft contact paint have no physical area.
internal static class RoomBake
{
    internal static void Write(string path,IEnumerable<xTile.Map> maps,Dictionary<string,Sheet> sheets)
    {
        var keys=new HashSet<RoomKey>();
        foreach(var map in maps)
        foreach(var layer in map.Layers)
        {
            if(!layer.Id.StartsWith("Back") && !layer.Id.StartsWith("Buildings") && !TerrainSpriteMap.Foreground(layer.Id))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                void Include(xTile.Tiles.Tile tile)
                {
                    var a=tile.TileSheet;
                    if(tile.TileIndex>=0)keys.Add(new(IndoorWall.AtlasKey(a.ImageSource),a.SheetWidth,tile.TileIndex));
                }
                if(layer.Tiles[x,y] is xTile.Tiles.AnimatedTile animation)
                    foreach(var frame in animation.TileFrames)Include(frame);
                else if(layer.Tiles[x,y] is { } tile)Include(tile);
            }
        }
        // A renovation, wallpaper change or new floor can introduce an ID
        // never seen in the stock layout.
        var paper=sheets["Maps/walls_and_floors"];
        for(int i=0;i<paper.Width/16*(paper.Height/16);i++)keys.Add(new("walls_and_floors",16,i));
        using var stream=new MemoryStream();
        using(var writer=new BinaryWriter(new GZipStream(stream,CompressionLevel.SmallestSize,true)))
        {
            writer.Write(RoomSprite.Version);
            writer.Write(keys.Count);
            foreach(var key in keys.OrderBy(k=>k.Sheet,StringComparer.Ordinal).ThenBy(k=>k.Columns).ThenBy(k=>k.Tile))
            {
                var art=sheets["Maps/"+key.Sheet];
                int u=16*(key.Tile%key.Columns),v=16*(key.Tile/key.Columns);
                int Alpha(int x,int y)=>art.Bytes[4*((v+y)*art.Width+u+x)+3];
                bool pane=key.Sheet=="towninterior" && GlassRoomArt.Pane(key.Tile);
                byte[,] mask=new byte[16,16];
                int bottom=0;
                bool painted=false;
                for(int y=0;y<16;y++)
                for(int x=0;x<16;x++)
                {
                    int a=Alpha(x,y);
                    painted|=a!=0;
                    if(a<128)continue;
                    int p=4*((v+y)*art.Width+u+x);
                    mask[x,y]=pane && GlassRoomArt.Glazing(art.Bytes[p],art.Bytes[p+1],art.Bytes[p+2])?(byte)2:(byte)1;
                    bottom=y+1;
                }
                // Wallpaper feet end at the last solid row. Shadows below
                // it remain in the native color composite on the floor.
                int inset=key.Paper && key.Tile%48>=32?16-bottom:0;
                var vertices=new List<byte>();
                void Point(int x,int y){vertices.Add((byte)x);vertices.Add((byte)y);}
                for(int y=0;y<16;y++)
                for(int x=0;x<16;x++)
                {
                    byte material=mask[x,y];
                    if(material==0)continue;
                    int r=x+1,b=y+1;
                    while(r<16 && mask[r,y]==material)r++;
                    while(b<16 && Enumerable.Range(x,r-x).All(i=>mask[i,b]==material))b++;
                    for(int j=y;j<b;j++)for(int i=x;i<r;i++)mask[i,j]=0;
                    Point(x,y);Point(r,y);Point(r,b);vertices.Add((byte)(2-material));
                    Point(r,b);Point(x,b);Point(x,y);vertices.Add((byte)(2-material));
                }
                writer.Write(key.Sheet);writer.Write(key.Columns);writer.Write(key.Tile);
                writer.Write((byte)inset);writer.Write(painted && bottom==0);
                writer.Write((ushort)(vertices.Count/7));writer.Write(vertices.ToArray());
            }
            WriteReturns(writer);
        }
        File.WriteAllBytes(path,stream.ToArray());
        Console.WriteLine($"Baked {keys.Count} interior sprites");
    }

    // Offline trim library. A narrow jamb, full header and corner are
    // independent pieces. The product contains no map names or positions.
    static void WriteReturns(BinaryWriter writer)
    {
        var parts=new HashSet<Trim>();
        void Family(int height,int width,int front,int header,bool timber=false,bool stall=false)
        {
            foreach(var side in Enum.GetValues<Side>())
            {
                int l=side==Side.Left?16-width:0,r=side==Side.Right?width:16;
                void Rear(int top,bool full=false)
                {
                    foreach(bool painted in new[]{false,true})
                        parts.Add(new(height,true,Side:side,Strip:new(full?0:l,top,full?16:r,painted)));
                }
                Rear(header);
                if(timber)
                {
                    Rear(header,true);
                    Rear(-height);Rear(-height,true);
                    Rear(-height-3);Rear(-height-3,true);
                }
                if(stall){Rear(0);Rear(11);Rear(-height);}
                int start=side==Side.Front?16-front:0;
                void Edge(int top,int south)=>parts.Add(new(height,false,Side:side,Strip:new(l,top,r,South:south)));
                Edge(start,0);Edge(start,front);
                if(stall){Edge(start,front+8);Edge(start+8,0);}
            }
        }
        foreach(int height in new[]{16,29,32,45,48,61,64})
        {
            foreach(var side in Enum.GetValues<Side>())
            foreach(bool rear in new[]{false,true})
                parts.Add(new(height,rear,Side:side));
            Family(height,9,8,6,timber:true);
        }
        Family(32,7,5,9,stall:true);
        Family(48,16,16,0);
        parts.Add(new(4,false));
        parts.Add(new(48,false,Side:Side.Left,Strip:new(8,0,16)));
        parts.Add(new(48,false,Side:Side.Right,Strip:new(0,0,8)));
        foreach(int id in new[]{32,36,64,68,96,130,160,161,162,163,165,166,167})
            parts.Add(new(GlassRoomArt.RailHeight,false,GlassTile:id));
        writer.Write(parts.Count);
        foreach(var trim in parts)
        {
            var mesh=ReturnModel(trim);
            writer.Write(trim.Height);writer.Write(trim.Rear);writer.Write((byte)trim.Side);writer.Write(trim.GlassTile);
            writer.Write(trim.Strip!=null);
            if(trim.Strip is { } b)
            {
                writer.Write(b.Left);writer.Write(b.Top);writer.Write(b.Right);
                writer.Write(b.PaintedFace);writer.Write(b.South);
            }
            writer.Write(mesh.Back);writer.Write(mesh.Front);
            writer.Write(mesh.Faces.Length);
            void V(Vector3 p){writer.Write(p.X);writer.Write(p.Y);writer.Write(p.Z);}
            foreach(var face in mesh.Faces){V(face.A);V(face.B);V(face.C);V(face.Normal);}
        }
    }

    static (int Back,int Front,Facet[] Faces) ReturnModel(Trim trim)
    {
        const int width=16,depth=16;
        var physical=new List<Facet>();
        float height=trim.Height;
        int end=trim.Rear?trim.Height:trim.Strip?.South??0;
        void Quad(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
        {
            faces.Add(new(a,b,c,normal));
            faces.Add(new(c,d,a,normal));
        }
        void Top(List<Facet> faces,float left,float right,float back,float front)
        {
            var a=new Vector3(left,back,height);
            var b=new Vector3(right,back,height);
            Quad(faces,a,b,new(right,front,height),new(left,front,height),Vector3.UnitZ);
        }
        if(trim.GlassTile>=0)return GlassReturn(trim.GlassTile);
        const float thickness=4;
        float left=trim.Side==Side.Right?Math.Max(0,width-thickness):0;
        float right=trim.Side==Side.Left?Math.Min(width,thickness):width;
        float back=end-(trim.Side==Side.Front?Math.Min(thickness,depth):depth);
        if(trim.Strip is { } strip)
        {
            left=strip.Left;right=strip.Right;
            // The horizontal board moves as a unit. The two corner
            // returns extend to it without opening their northern joint.
            back=end-depth+strip.Top-(trim.Side==Side.Front?0:strip.South);
        }
        Top(physical,left,right,back,end);
        var a=new Vector3(left,back,0);
        var b=new Vector3(right,back,0);
        var c=new Vector3(right,end,0);
        var d=new Vector3(left,end,0);
        var up=Vector3.UnitZ*height;
        Quad(physical,a,b,b+up,a+up,-Vector3.UnitY);
        Quad(physical,b,c,c+up,b+up,Vector3.UnitX);
        // The adjacent vertical panel supplies the room-facing material.
        // A second gray face here would fight it at grazing angles.
        if(trim.Strip?.PaintedFace!=true)Quad(physical,c,d,d+up,c+up,Vector3.UnitY);
        Quad(physical,d,a,a+up,d+up,-Vector3.UnitX);
        return (depth,end,physical.ToArray());
    }

    static (int,int,Facet[]) GlassReturn(int id)
    {
        // The rail is painted over the last planting row. Seat its
        // physical band on the outside course beside the threshold.
        // Lengthen both returns so the corner still seals the room.
        int shift=GlassRoomArt.Setback(id);
        var faces=new List<Facet>(12);
        void Strip(float x0,float x1,float back0,float back1,float front0,float front1)
        {
            if(shift!=0)
            {
                if(id is not (160 or 167)){back0+=shift;back1+=shift;}
                front0+=shift;front1+=shift;
            }
            var a=new Vector3(x0,back0-16,0);var b=new Vector3(x1,back1-16,0);
            var c=new Vector3(x1,front1-16,0);var d=new Vector3(x0,front0-16,0);
            var up=Vector3.UnitZ*GlassRoomArt.RailHeight;
            faces.Add(new(a+up,b+up,c+up,Vector3.UnitZ));
            faces.Add(new(c+up,d+up,a+up,Vector3.UnitZ));
            Side(a,b);Side(b,c);Side(c,d);Side(d,a);
            void Side(Vector3 p,Vector3 q)
            {
                var n=Vector3.Normalize(Vector3.Cross(q-p,up));
                faces.Add(new(p,q,q+up,n));faces.Add(new(q+up,p+up,p,n));
            }
        }
        switch(id)
        {
            case 64: Strip(8,16,0,0,16,16);break;
            case 68: Strip(0,8,0,0,16,16);break;
            // The jambs bridge the two rows, each owning half of
            // the corner so no coplanar wall sits inside another.
            case 96: Strip(8,16,-8,-8,16,16);break;
            case 130: Strip(0,8,-8,-8,16,16);break;
            case 162: Strip(0,8,8,8,16,16);break;
            case 163: Strip(8,16,8,8,16,16);break;
            case 160: Strip(8,16,0,0,8,16);break;
            case 167: Strip(0,8,0,0,16,8);break;
            case 161: Strip(0,8,0,8,16,16);Strip(8,16,8,8,16,16);break;
            case 166: Strip(0,8,8,8,16,16);Strip(8,16,8,0,16,16);break;
            default: Strip(0,16,8,8,16,16);break;
        }
        return (id is 96 or 130?24:16,shift,faces.ToArray());
    }

}
