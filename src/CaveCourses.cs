namespace StardewPBR;

// Decode complete Buildings stacks once. A placement references a reusable
// sprite mesh and a nominal course datum. Only its last tile sees the toe.
internal sealed class CaveCourses
{
    internal readonly record struct Stamp(string Sheet,int Index,byte[] Foot,byte[]? Tone=null);
    readonly int columns,rows;
    readonly CaveSpriteMesh?[] meshes;
    readonly int[] levels;
    internal int Count {get;private set;}
    readonly HashSet<LampFace> lamps=new();
    internal IEnumerable<LampFace> Lamps=>lamps;

    internal CaveCourses(int columns,int rows,Func<int,int,Stamp?> read)
    {
        this.columns=columns;
        this.rows=rows;
        meshes=new CaveSpriteMesh?[columns*rows];
        levels=new int[meshes.Length];
        var cache=new Dictionary<(string,int,CaveSpriteMesh.Rail,int,bool),CaveSpriteMesh>();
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
            bool cropped=!cap.HasValue;
            int id=cap?.Index??(neck.Index-16);
            if(cropped ? id is not (69 or 70 or 93 or 94) :
                cap!.Value.Sheet!=neck.Sheet || id is not (>=4 and <=6 or >=67 and <=76 or 93 or 94 or 111))continue;
            bool straight=id is >=73 and <=76;
            bool socket=body.Index is 65 or 66 && foot.Index==body.Index+16 && id is 69 or 94;
            if(neck.Index!=id+16 && !(straight && neck.Index is 65 or 66 or 48 or 80) &&
                !DungeonArt.Timber(id,1,neck.Index))continue;
            if(!socket && body.Index!=id+32 && !(straight && body.Index is 81 or 82 or 64 or 96) &&
                !(id is 69 or 70 && body.Index==97 || id is 93 or 94 && body.Index==113) &&
                !DungeonArt.Timber(id,2,body.Index))continue;
            if(!socket && foot.Index!=id+48 && !(straight && foot.Index==112 && body.Index==96))continue;
            tiles[0]=cap.GetValueOrDefault();tiles[1]=neck;tiles[2]=body;tiles[3]=foot;
            int depth=4;
            if(id is 68 or 69 or 70 or 93 or 94 or 111 && y+4<rows &&
                read(x,y+4) is { } end && end.Sheet==neck.Sheet && end.Index==id+64)
                tiles[depth++]=end;
            if((cropped || socket) && depth!=5)continue;
            int below=(y+depth)*columns+x;
            bool continuous=id is 68 or 111 && below<meshes.Length && meshes[below]!=null;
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
                if(tile.Index is 81 or 82 or 97 or 113 && tile.Tone is { } tones &&
                    LampFace.Locate(tile.Sheet,16,tile.Index,x*16,(y+r)*16) is { } lamp &&
                    Array.Exists(tones,t=>t>=185))lamps.Add(lamp);
                var key=(tile.Sheet,tile.Index,rail,row,r==depth-1);
                if(!cache.TryGetValue(key,out var mesh))
                    cache[key]=mesh=new(tile,rail,row,r==depth-1);
                meshes[i]=mesh;
                levels[i]=continuous?levels[below]:(y+depth)*16;
            }
            Count++;
        }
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
