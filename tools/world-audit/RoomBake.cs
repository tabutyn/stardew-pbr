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
                var crown=new byte[16];
                Array.Fill(crown,(byte)16);
                int bottom=0;
                bool painted=false;
                for(int y=0;y<16;y++)
                for(int x=0;x<16;x++)
                {
                    int a=Alpha(x,y);
                    painted|=a!=0;
                    if(a<128)continue;
                    int p=4*((v+y)*art.Width+u+x);
                    if(crown[x]==16 && !RoomBorder.Matte(key,art.Bytes[p],art.Bytes[p+1],art.Bytes[p+2]))
                        crown[x]=(byte)y;
                    mask[x,y]=pane && GlassRoomArt.Glazing(art.Bytes[p],art.Bytes[p+1],art.Bytes[p+2])?(byte)2:(byte)1;
                    bottom=y+1;
                }
                // Wallpaper feet end at the last solid row. Shadows below
                // it remain in the native color composite on the floor.
                int inset=key.Skirt?16-bottom:0;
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
                writer.Write(crown);
                writer.Write(key.Mural);
                if(key.Mural)WriteFloor(writer,key,art,u,v);
            }
            WriteReturns(writer);
            WriteBoards(writer,keys,sheets);
        }
        File.WriteAllBytes(path,stream.ToArray());
        Console.WriteLine($"Baked {keys.Count} interior sprites");
    }

    // Follow the outside of a mural, leaving the black linework
    // between the two painted edges intact. Store scanline runs only
    // on sheets which supply their own continuous floor drawing.
    static void WriteFloor(BinaryWriter writer,RoomKey key,Sheet art,int u,int v)
    {
        for(int y=v;y<v+16;y++)
        {
            bool Ink(int x)
            {
                int k=4*(y*art.Width+x);
                return art.Bytes[k+3]>=128 && !RoomBorder.Matte(key,art.Bytes[k],art.Bytes[k+1],art.Bytes[k+2]);
            }
            int left=0,right=art.Width;
            while(left<right && !Ink(left))left++;
            while(right>left && !Ink(right-1))right--;
            writer.Write((byte)Math.Clamp(left-u,0,16));
            writer.Write((byte)Math.Clamp(right-u,0,16));
        }
    }

    // Extract each timber footprint from its own painted band. The opaque
    // black matte is background, including the space inside a U-turn.
    // Only the exposed contour gets side faces. Merge collinear runs.
    static void WriteBoards(BinaryWriter file,IEnumerable<RoomKey> keys,Dictionary<string,Sheet> sheets)
    {
        using var data=new MemoryStream();
        using var writer=new BinaryWriter(data);
        int count=0;
        foreach(var key in keys.OrderBy(k=>k.Sheet,StringComparer.Ordinal).ThenBy(k=>k.Tile))
        {
            int id=key.Sheet switch {
                "towninterior"=>key.Tile,
                "farmhouse_tiles"=>key.Tile switch {87=>2,229=>193,231=>194,_=>-1},
                _=>-1
            };
            var shape=RoomBorder.Find(key);
            var ends=RoomPerimeter.EndBoards(key).ToArray();
            if(shape==null && ends.Length==0 && !RoomPerimeter.TimberTile(id))continue;
            var art=sheets["Maps/"+key.Sheet];
            int left=16*(key.Tile%key.Columns),top=16*(key.Tile/key.Columns);
            var mask=new bool[16,16];
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
            {
                int i=((top+y)*art.Width+left+x)*4;
                mask[x,y]=art.Bytes[i+3]>=128 && RoomBorder.TimberInk(key,x,y,art.Bytes[i],art.Bytes[i+1],art.Bytes[i+2]);
            }
            int bend=RoomPerimeter.Bevel(id);
            if(bend!=0)
            {
                // Several sheets paint the wall under the sloping trim
                // on the same tile. Only the upper triangle is cap art.
                for(int y=0;y<16;y++)
                for(int x=0;x<16;x++)
                    if(y+(bend<0?x:15-x)>=15)mask[x,y]=false;
            }
            foreach(int h in ends.Length!=0?new[]{key.Sheet=="cooptiles"?32:48}:shape is { } part?new[]{part.Rise}:new[]{16,29,32,45,48,61,64})
            {
                var sockets=new HashSet<Board>();
                if(ends.Length!=0)sockets.UnionWith(ends);
                else if(shape is { } source)
                {
                    sockets.UnionWith(RoomBorder.Sockets(source));
                }
                else if(id is 2 or 10 or 2121 or 2126)sockets.Add(new(h,0,true));
                else if(id is 1 or 3 or 9 or 11 or 32 or 36 or 2123 or 2124 || bend!=0)sockets.Add(new(h,0,false));
                else
                {
                    sockets.Add(new(0,0,false));
                    sockets.Add(new(8,0,false));
                    if(id is 160 or 167 or 96 or 130)sockets.Add(new(8,-8,false));
                    if(id is 160 or 192)sockets.Add(new(h,id==160?-h:0,false));
                    if(id is 196 or 197 or 2120 or 165)sockets.Add(new(h,0,true));
                    if(id is 64 or 68 or 2152 or 2153)
                    {
                        sockets.Add(new(h,0,false));
                        sockets.Add(new(0,h%16,false));
                    }
                    if(id is 193 or 194)
                        foreach(int start in new[]{0,-h,8-h})
                        foreach(bool panel in new[]{false,true})sockets.Add(new(h,start,panel));
                }
                foreach(var board in sockets)
                {
                    var faces=BoardModel(mask,h,board,RoomBorder.Draft(key),shape?.CapDepth??16);
                    writer.Write(key.Sheet);writer.Write(key.Columns);writer.Write(key.Tile);
                    writer.Write((byte)h);writer.Write((byte)board.Offset);writer.Write((sbyte)board.Start);writer.Write(board.Panel);
                    writer.Write((ushort)faces.Count);
                    void Point(Vector3 v){writer.Write((sbyte)v.X);writer.Write((sbyte)v.Y);writer.Write((sbyte)v.Z);}
                    foreach(var f in faces){Point(f.A);Point(f.B);Point(f.C);Point(f.Normal);}
                    count++;
                }
            }
        }
        file.Write(count);
        file.Write(data.ToArray());
    }

    static List<Facet> BoardModel(bool[,] mask,int height,Board board,int draft,int capDepth)
    {
        var faces=new List<Facet>();
        bool Solid(int x,int y)=>x>=0 && x<16 && y>=board.Start && y<16 && mask[x,Math.Max(0,y)];
        Vector3 P(int x,int y)=>new(x,y+board.Offset-16,height);
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n)
        {
            faces.Add(new(a,b,c,n));faces.Add(new(c,d,a,n));
        }
        void Edge(Vector3 a,Vector3 b,Vector3 n)
        {
            var up=(height+draft)*Vector3.UnitZ;
            Quad(a-up,b-up,b,a,n);
        }
        // Keep the native coverage at pixel centers, but connect
        // successive outside steps with a single 45 degree face. Do
        // not bevel isolated pixels, sockets or one-pixel-wide details.
        var turns=new (int X,int Y)[16,16-board.Start];
        for(int y=board.Start;y<16;y++)
        for(int x=0;x<16;x++)
        {
            if(!Solid(x,y))continue;
            for(int dx=-1;dx<=1;dx+=2)
            for(int dy=-1;dy<=1;dy+=2)
            {
                bool Step(int u,int v)=>Solid(u,v) && !Solid(u+dx,v) && !Solid(u,v+dy) &&
                    (u-dx is <0 or >=16 || Solid(u-dx,v)) &&
                    (v-dy<board.Start || v-dy>=16 || Solid(u,v-dy));
                if(x+dx is <0 or >=16 || y+dy<board.Start || y+dy>=16 || !Step(x,y))continue;
                if(Step(x-dx,y+dy) || Step(x+dx,y-dy))turns[x,y-board.Start]=(dx,dy);
            }
        }
        bool Turn(int x,int y)=>turns[x,y-board.Start]!=(0,0);
        var used=new bool[16,16-board.Start];
        for(int y=board.Start;y<16;y++)
        for(int x=0;x<16;x++)
        {
            if(!Solid(x,y))continue;
            if(Turn(x,y))
            {
                var (dx,dy)=turns[x,y-board.Start];
                int u=x+(dx<0?1:0),v=y+(dy<0?1:0);
                var a=P(u,v);var b=P(u+dx,v);var c=P(u,v+dy);
                if(dx!=dy)(b,c)=(c,b);
                faces.Add(new(a,b,c,Vector3.UnitZ));
                Edge(b,c,new(dx,dy,0));
                continue;
            }
            bool Free(int i,int j)=>Solid(i,j) && !Turn(i,j) && !used[i,j-board.Start];
            if(Free(x,y))
            {
                int r=x+1,b=y+1;
                while(Free(r,y))r++;
                while(b<16 && Enumerable.Range(x,r-x).All(i=>Free(i,b)))b++;
                for(int i=x;i<r;i++)for(int j=y;j<b;j++)used[i,j-board.Start]=true;
                Quad(P(x,y),P(r,y),P(r,b),P(x,b),Vector3.UnitZ);
            }
            for(int d=-1;d<=1;d+=2)
            {
                if(!Solid(x+d,y) && (!Solid(x,y-1) || Solid(x+d,y-1) || Turn(x,y-1)))
                {
                    int b=y+1,u=d>0?x+1:x;
                    while(Solid(x,b) && !Turn(x,b) && !Solid(x+d,b))b++;
                    Edge(P(u,d>0?y:b),P(u,d>0?b:y),d*Vector3.UnitX);
                }
                if(!Solid(x,y+d) && (!Solid(x-1,y) || Solid(x-1,y+d) || Turn(x-1,y)))
                {
                    int r=x+1,v=d>0?y+1:y;
                    while(Solid(r,y) && !Turn(r,y) && !Solid(r,y+d))r++;
                    if(d>0 && y==capDepth-1 && board.Panel && capDepth<16)
                    {
                        // The rest of the same source turns down the
                        // front and meets the next upright exactly.
                        var a=P(r,v);var b=P(x,v);
                        var drop=(16-capDepth)*Vector3.UnitZ;
                        Quad(a-drop,b-drop,b,a,Vector3.UnitY);
                    }
                    else if(d>0 && y+board.Offset==15+height && board.Panel)
                    {
                        // The panel owns this side down to its foot.
                        // Recess the immersed backing behind any pilings
                        // that protrude below the painted waterline.
                        if(draft==0)continue;
                        var a=new Vector3(r,v+board.Offset-17,0);
                        var b=new Vector3(x,a.Y,0);
                        var depth=draft*Vector3.UnitZ;
                        Quad(a-depth,b-depth,b,a,Vector3.UnitY);
                    }
                    else Edge(P(d>0?r:x,v),P(d>0?x:r,v),d*Vector3.UnitY);
                }
            }
        }
        return faces;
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
