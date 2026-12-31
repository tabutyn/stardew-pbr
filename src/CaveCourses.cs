namespace StardewPBR;

// Decode complete Buildings stacks once. A placement references a reusable
// sprite mesh and a nominal course datum. Only its last tile sees the toe.
internal sealed class CaveCourses
{
    internal readonly record struct Stamp(string Sheet,int Index,byte[] Foot,byte[]? Tone=null,uint Wick=0);
    internal static Stamp Sample(string sheet,int id,Func<int,(byte R,byte G,byte B,byte A)> pixel,bool basalt=false)
    {
        var foot=new byte[16];
        var tone=new byte[256];
        var darkness=DungeonArt.Backdrop(sheet);
        for(int u=0;u<16;u++)
        for(int v=15;v>=0;v--)
        {
            var art=pixel((id/16*16+v)*256+id%16*16+u);
            if(art.A<128 || !basalt && DungeonArt.Matte(darkness,art.R,art.G,art.B))continue;
            if(foot[u]==0)foot[u]=(byte)(v+1);
            tone[v*16+u]=(byte)Math.Max(1,(art.R+2*art.G+art.B)/4);
        }
        uint wick=0;
        if(!basalt && CaveLantern.Socket(id) is { } light)
        {
            int x=Math.Clamp((int)light.U,0,15),y=Math.Clamp((int)light.V,0,15);
            var p=pixel((id/16*16+y)*256+id%16*16+x);
            if(p.A>=128)wick=0xff000000u|(uint)p.R|(uint)p.G<<8|(uint)p.B<<16;
        }
        return new(sheet,id,foot,tone,wick);
    }

    readonly int columns,rows;
    readonly CaveSpriteMesh?[] meshes;
    readonly int[] levels;
    readonly ushort[] topMask,bottomMask;
    readonly Dictionary<(string,int,CaveSpriteMesh.Rail,int,bool),CaveSpriteMesh> cache=new();
    readonly Dictionary<(int,int),CaveSpriteMesh> overlays=new();
    readonly Dictionary<(CaveSpriteMesh,CaveSpriteMesh),CaveSpriteMesh> laminates=new();
    internal int Count {get;private set;}
    // A seam can have four incident sprites. Keep the best supporting
    // tile and resolve its final rail only after the layer joins.
    readonly Dictionary<LampFace,(int X,int Y,int Id)> sockets=new();
    internal IEnumerable<LampFace> Lamps=>sockets.Keys;
    internal IEnumerable<CaveLantern> Fixtures(MapWindow area)
    {
        foreach(var (key,cell) in sockets)
        {
            var tile=Mesh(cell.X,cell.Y,cell.Id)!;
            if(tile.Lantern is not { } mount)continue;
            var face=key with {X=key.X-area.X,Y=key.Y-area.Y};
            if(face.X< -8 || face.Y< -8 || face.X>=area.Width+8 || face.Y>=area.Height+8)continue;
            yield return mount.Place(tile,face);
        }
    }

    internal CaveCourses(int columns,int rows,Func<int,int,Stamp?> read,bool basalt=false)
    {
        this.columns=columns;
        this.rows=rows;
        meshes=new CaveSpriteMesh?[columns*rows];
        levels=new int[meshes.Length];
        topMask=new ushort[meshes.Length];
        bottomMask=new ushort[meshes.Length];

        if(basalt)return;
        var tiles=new Stamp[5];
        // Start at the room floor. A corner continuing into an already
        // registered wall is the high side of the same mass of rock.
        for(int x=0;x<columns;x++)
        for(int y=rows-4;y>=0;y--)
        {
            if(meshes[(y+3)*columns+x]!=null || read(x,y+1) is not { } neck ||
                read(x,y+2) is not { } body || read(x,y+3) is not { } foot ||
                body.Sheet!=neck.Sheet || foot.Sheet!=neck.Sheet)continue;
            // At the back of a room an ascending corner can start on
            // the neck sprite. Validate the entire lower run and never
            // place a synthetic top in the empty tile above it.
            var cap=read(x,y);
            bool cropped=!cap.HasValue || Foliage(cap.Value.Index);
            int id=cropped?neck.Index-16:cap!.Value.Index;
            if(cropped ? id is not (69 or 70 or 93 or 94) :
                cap!.Value.Sheet!=neck.Sheet || id is not (>=4 and <=8 or >=67 and <=76 or 93 or 94 or 111))continue;
            bool straight=id is >=73 and <=76;
            bool socket=(body.Index is 65 or 66 or 98) && foot.Index==body.Index+16 && id is 69 or 94;
            bool roots=straight && neck.Index==98 && body.Index==114;
            if(!roots && neck.Index!=id+16 && !(straight && neck.Index is 65 or 66 or 48 or 80) &&
                !DungeonArt.Timber(id,1,neck.Index))continue;
            if(!socket && !roots && body.Index!=id+32 && !(straight && body.Index is 81 or 82 or 64 or 96) &&
                !(id is 69 or 70 or 93 or 94 && body.Index is 97 or 113) &&
                !DungeonArt.Timber(id,2,body.Index))continue;
            if(!socket && foot.Index!=id+48 && !(straight && foot.Index==112 && body.Index==96))continue;
            tiles[0]=cap.GetValueOrDefault();tiles[1]=neck;tiles[2]=body;tiles[3]=foot;
            int depth=4;
            if(id is 68 or 69 or 70 or 93 or 94 or 111 && y+4<rows &&
                read(x,y+4) is { } end && end.Sheet==neck.Sheet && end.Index==id+64)
                tiles[depth++]=end;
            if((cropped || socket) && depth!=5)continue;
            int below=(y+depth)*columns+x;
            bool continuous=id is 68 or 111 && below<meshes.Length &&
                (meshes[below]!=null || read(x,y+depth) is { } side && side.Sheet==neck.Sheet && (Return(side.Index) || side.Index is 196 or 206));
            var rail=continuous?CaveSpriteMesh.Rail.Ceiling:
                straight && neck.Index is 48 or 80?CaveSpriteMesh.Rail.Elevator:id switch {
                70 when depth==5=>CaveSpriteMesh.Rail.Rising,
                93 when depth==5=>CaveSpriteMesh.Rail.Falling,
                _=>CaveSpriteMesh.Rail.Straight
            };
            for(int r=cropped?1:0;r<depth;r++)
            {
                int i=(y+r)*columns+x;
                int row=r-(depth==5 && rail==CaveSpriteMesh.Rail.Straight?1:0);
                var tile=tiles[r];
                meshes[i]=Get(tile,rail,row,r==depth-1);
                Register(meshes[i]!,x,y+r);
                levels[i]=continuous?levels[below]:(y+depth)*16;
            }
            Count++;
        }
    }

    void Register(CaveSpriteMesh mesh,int x,int y)
    {
        if(mesh.Lantern is not { } mount)return;
        var key=mount.At(x*16,y*16);
        if(!sockets.TryGetValue(key,out var old) || mesh.Index>old.Id)
            sockets[key]=(x*16,y*16,mesh.Index);
    }

    CaveSpriteMesh Get(Stamp tile,CaveSpriteMesh.Rail rail,int row,bool last)
    {
        var key=(tile.Sheet,tile.Index,rail,row,last);
        if(!cache.TryGetValue(key,out var mesh))cache[key]=mesh=new(tile,rail,row,last);
        return mesh;
    }

    static bool Foliage(int id)=>id is >=9 and <64 && id%16>=9;
    static bool Return(int id)=>id is 68 or 84 or 100 or 116 or 132 or 148 or 164 or 180 or
        111 or 127 or 143 or 159 or 175 or 191 or 207 or 223 or 232 or 236;

    // A complete course supplies the socket for interchangeable fixtures.
    // Otherwise the native atlas row is authoritative, even if a cap is
    // occluded, the foot has been mined away or the art spans two layers.
    internal static (CaveSpriteMesh.Rail Rail,int Row,bool Last)? Profile(int id,bool basalt)
    {
        const CaveSpriteMesh.Rail flat=CaveSpriteMesh.Rail.Ceiling,front=CaveSpriteMesh.Rail.Straight;
        if(basalt)
        {
            if(!VolcanoArt.Wall(id))return null;
            if(id is >=144 and <=203)return (front,id/16-9,id>=192);
            if(id is >=265 and <=319)return (front,id/16-16,id>=313);
            return (flat,0,false);
        }
        if(Return(id) || Foliage(id) || id is 77 or 78 or 79 or 95 or 156 or 174 or 189 or 190 or
            196 or 197 or 205 or 206 or >=213 and <=216 or 220 or 221 or 222 or 230 or 231)
            return (flat,0,false);
        if(id is 130 or 131 or 146 or 147 or 162 or 163)return (front,id/16-7,id>=162);
        if(id is 270 or 271 or 286)return (front,id==270?2:3,id!=270);
        if(DungeonArt.EntryWall(id))return (front,(id-299)/16,id>=347);
        if(id is >=4 and <64 && id%16 is >=4 and <=8)return (front,id/16,id>=52);
        if(id is 50 or 51)return (front,id==50?2:1,false);
        if(id is 48 or 80 or 96 or 112)return (CaveSpriteMesh.Rail.Elevator,id==48?1:id/16-4,id==112);
        if(id is 65 or 66 or 98)return (front,1,false);
        if(id is 64 or 81 or 82 or 97 or 113 or 114)return (front,2,false);
        if(id is 69 or 85 or 101 or 117 or 133)return (front,(id-69)/16-1,id==133);
        if(id is 94 or 110 or 126 or 142 or 158)return (front,(id-94)/16-1,id==158);
        if(id is 70 or 86 or 102 or 118 or 134)return (CaveSpriteMesh.Rail.Rising,(id-70)/16,id==134);
        if(id is 93 or 109 or 125 or 141 or 157)return (CaveSpriteMesh.Rail.Falling,(id-93)/16,id==157);
        if(id is >=67 and <=124 && id%16 is 3 or >=7 and <=12)return (front,id/16-4,id>=115);
        return null;
    }

    internal bool Place(int x,int y,Stamp tile,bool basalt=false)
    {
        if((uint)x>=columns || (uint)y>=rows || Profile(tile.Index,basalt) is not { } spec)return false;
        int i=y*columns+x;
        // Either layer can complete the contact at a tile boundary.
        for(int u=0;u<16;u++)
        {
            if(tile.Tone?[u]!=0)topMask[i]|=(ushort)(1<<u);
            if(tile.Tone?[240+u]!=0)bottomMask[i]|=(ushort)(1<<u);
        }
        if(meshes[i]?.Index==tile.Index)return true;
        var part=Get(tile,spec.Rail,spec.Row,spec.Last);
        if(meshes[i]==null)meshes[i]=part;
        else overlays[(i,tile.Index)]=part;
        if(!basalt)Register(part,x,y);
        return true;
    }

    // Some maps replace a stone in a column with a sprite from a
    // different row. At an incompatible join select the preceding
    // standard socket, never stretch the rock or project its toe upward.
    // Complete stacks and non-touching silhouettes are immutable.
    internal void JoinFragments()
    {
        for(int i=meshes.Length-columns-1;i>=0;i--)
        {
            if(levels[i]!=0 || meshes[i] is not { } a || meshes[i+columns] is not { } b ||
                b.Shape==CaveSpriteMesh.Rail.Ceiling || b.Course<=0 || a.Stamp.Sheet!=b.Stamp.Sheet)continue;
            for(int u=0;u<16;u++)
            {
                if((bottomMask[i]&topMask[i+columns]&(1<<u))==0 ||
                    Math.Abs(a.Cell(u,15).Bottom-b.Cell(u,0).Top)<.001f)continue;
                meshes[i]=Get(a.Stamp,b.Shape,b.Course-1,false);
                break;
            }
        }
        // Fit the second layer after the supporting socket is final.
        foreach(var (key,part) in overlays)
        {
            var support=meshes[key.Item1]!;
            if(!laminates.TryGetValue((support,part),out var fitted))
                laminates[(support,part)]=fitted=new(support,part);
            overlays[key]=fitted;
        }
    }

    internal CaveSpriteMesh? Mesh(int x,int y,int index)
    {
        var part=Mesh(x,y);
        if(index<0 || part?.Index==index)return part;
        return overlays.GetValueOrDefault(((y>>4)*columns+(x>>4),index))??part;
    }

    internal CaveSpriteMesh? Mesh(int x,int y)=>
        (uint)x<columns*16 && (uint)y<rows*16?meshes[(y>>4)*columns+(x>>4)]:null;

    // At a step in the room outline a cap may sit directly beside
    // another wall's toe. These are two distinct contacts on the same
    // projection ray. Give each incident strip its own edge all the
    // way to the next opening. JoinGround closes the space between them.
    internal bool[]? Seams(byte[] paint,int width,int height,int mapX,int mapY)
    {
        bool[]? split=null;
        const byte stone=MineLobbyArt.Rock;
        for(int x=16-(mapX&15);x<width;x+=16)
        {
            int start=0;
            bool step=false;
            for(int y=0;y<=height;y++)
            {
                int i=y*width+x;
                if(y==height || paint[i-1]!=stone && paint[i]!=stone)
                {
                    if(step)
                    {
                        split??=new bool[(width+1)*(height+1)];
                        for(int v=start;v<=y;v++)split[v*(width+1)+x]=true;
                    }
                    start=y+1;
                    step=false;
                }
                else if(!step && paint[i-1]==stone && paint[i]==stone)
                {
                    int a=Toe(x+mapX-1,y+mapY),b=Toe(x+mapX,y+mapY);
                    step=a>0 && b>0 && Math.Abs(a-b)>=32;
                }
            }
        }
        return split;
    }

    internal int Toe(int x,int y)
    {
        if((uint)x>=columns*16 || (uint)y>=rows*16)return 0;
        return levels[(y>>4)*columns+(x>>4)];
    }
}

// A directed run has one support edge. South-facing stone rises from its
// foot towards the back. Returns face whichever side contains the room.
// A short visible lip continues vertically in CaveWalls. All positions
// here are still in the game's projection, where world Y = row + Z.
internal static class CavePerimeter
{
    // The matte color also occurs inside individual boulders. Only
    // regions open to the exterior or containing real negative space
    // should grow a return. Preserve the original pixels for the camera.
    internal static bool[] OpenSpace(byte[] paint,int width,int height)
    {
        var outside=new bool[paint.Length];
        var work=new Queue<int>();
        for(int seed=0;seed<paint.Length;seed++)
        {
            if(paint[seed]!=MineLobbyArt.Void || outside[seed])continue;
            int x=seed%width;
            if(x>0 && x<width-1 && seed>=width && seed<paint.Length-width &&
                (paint[seed-1]!=MineLobbyArt.Void || paint[seed+1]!=MineLobbyArt.Void ||
                 paint[seed-width]!=MineLobbyArt.Void || paint[seed+width]!=MineLobbyArt.Void))continue;
            Visit(seed);
            while(work.TryDequeue(out int i))
            {
                if(i>=width)Visit(i-width);
                if(i<paint.Length-width)Visit(i+width);
                if(i%width>0)Visit(i-1);
                if(i%width+1<width)Visit(i+1);
            }
        }
        return outside;

        void Visit(int i)
        {
            if(outside[i] || paint[i]!=MineLobbyArt.Void)return;
            outside[i]=true;
            work.Enqueue(i);
        }
    }

    internal static float[] Build(byte[] paint,int width,int height,CaveCourses? courses,int mapX,int mapY)
    {
        const byte rock=MineLobbyArt.Rock,floor=MineLobbyArt.Floor;
        const float ceiling=MineLobbyArt.WallTop;
        int stride=width+1;
        var vertices=new float[stride*(height+1)];
        var sides=new bool[paint.Length];
        for(int x=0;x<width;x++)
        for(int start=0;start<height;)
        {
            if(paint[start*width+x]!=rock){start++;continue;}
            int end=start+1;
            while(end<height && paint[end*width+x]==rock)end++;
            bool south=end<height && paint[end*width+x]==floor;
            bool north=start>0 && paint[(start-1)*width+x]==floor;
            for(int y=start;y<end;y++)
            {
                if(courses?.Mesh(x+mapX,y+mapY) is { } tile)
                {
                    var cell=tile.Cell(x+mapX,y+mapY);
                    Set(x,y,cell.A,cell.B,cell.C,cell.D);
                    continue;
                }
                if(!south && !north){sides[y*width+x]=true;continue;}
                int foot=end;
                bool rear=!south;
                float a=MineLobbyArt.Rise(rear?y-start:foot-y,.88f);
                float b=MineLobbyArt.Rise(rear?y+1-start:foot-y-1,.88f);
                Set(x,y,a,a,b,b);
            }
            start=end;
        }
        // Follow each side separately, even across a one-pixel corridor.
        // The outer contour carries the remainder of the face up to 44.
        for(int y=0;y<height;y++)
        for(int left=0;left<width;)
        {
            int row=y*width;
            if(paint[row+left]!=rock){left++;continue;}
            int right=left+1;
            while(right<width && paint[row+right]==rock)right++;
            bool west=left>0 && paint[row+left-1]==floor;
            bool east=right<width && paint[row+right]==floor;
            float At(int u)=>west || east?ceiling*Math.Min(west?u-left:int.MaxValue,east?right-u:int.MaxValue)/
                Math.Max(1,(right-left)/(west && east?2f:1f)):0;
            for(int x=left;x<right;x++)
                if(sides[row+x])Set(x,y,At(x),At(x+1),At(x+1),At(x));
            left=right;
        }
        // A vertical return may use a different stamp above the bend.
        // Solve its approach to the cap *from* the known assembly. A
        // symmetric low-pass here carves channels across an otherwise
        // level top wherever the adjacent strip is foreshortened.
        if(courses!=null)
        for(int x=0;x<=width;x++)
        {
            float required=0;
            for(int y=height-1;y>=0;y--)
            {
                int i=y*width+x,j=y*stride+x;
                bool left=x>0 && paint[i-1]==rock,right=x<width && paint[i]==rock;
                if(!left && !right){required=0;continue;}
                required=Math.Max(0,required-.88f);
                if((y+mapY)%16==0 && vertices[j]>=ceiling &&
                    (left && courses.Toe(mapX+x-1,mapY+y)>=mapY+y+50 ||
                     right && courses.Toe(mapX+x,mapY+y)>=mapY+y+50))
                    required=ceiling;
                if(required>0)vertices[j]=Math.Max(required,vertices[j]);
            }
        }
        return vertices;

        // Only incident stone can contribute a corner. The floor on the
        // opposite side of a vertical seam has its own vertices at zero.
        void Set(int x,int y,float a,float b,float c,float d)
        {
            int j=y*stride+x;
            vertices[j]=Math.Max(vertices[j],a);
            vertices[j+1]=Math.Max(vertices[j+1],b);
            vertices[j+stride+1]=Math.Max(vertices[j+stride+1],c);
            vertices[j+stride]=Math.Max(vertices[j+stride],d);
        }
    }
}
