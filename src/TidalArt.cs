using System.Numerics;

namespace StardewPBR;

// A Back tile can paint the sea floor while Buildings paints a solid
// crossing the surface. Keep those contacts separate, including in the
// detached review layouts. Coordinates here are absolute map tiles.
internal sealed class TidalArt
{
    const string island="island_tilesheet_1", second="outdoorsTileSheet2";
    internal const int BeachWater=-2;
    internal const float BedDrop=5;
    internal enum Shape : byte { Deck, Rail, Timber, Root, Cliff, Boulder, Skerry }
    internal readonly Shape Form;
    internal readonly int Level;
    readonly bool[] mask=new bool[256];
    readonly float[] heights=new float[17*17];
    internal bool Solid(int x,int y)=>mask[(y&15)*16+(x&15)];
    internal bool Elevated=>Form is Shape.Rail or Shape.Deck;
    internal Kind Material=>Form is Shape.Cliff or Shape.Boulder or Shape.Skerry?Kind.Ridge:Kind.Wood;
    internal int Surface=>Form==Shape.Rail?12:2;
    internal Terrain.BankCell Cell(int u,int v)
    {
        int j=v*17+u;
        return new(heights[j],heights[j+1],heights[j+18],heights[j+17]);
    }

    TidalArt(Shape form,int level,Func<int,int,bool> cut,Func<int,int,float>? z=null)
    {
        Form=form;Level=level;
        for(int j=0;j<256;j++)mask[j]=cut(j%16,j/16);
        if(z!=null)for(int j=0;j<heights.Length;j++)heights[j]=z(j%17,j/17);
    }

    internal static bool NeedsInk(string source,bool review,string family,int id)=>
        review && family=="beach" && id is 284 or 285 ||
        source=="Farm_Island" && (family==island && id is 524 or 525 or 556 or 557 or
            >=616 and <=618 or 948 or 949 or 980 or 981 or 1012 or 1013 ||
            family==second && id is >=544 and <=551 or >=560 and <=567 or >=640 and <=647 or
                >=656 and <=663 or >=676 and <=678 or 628) ||
        source=="Island_SE" && (family=="island_tilesheet_2" && id is 0 or 1 or 2 or 32 or 33 or 34 or 64 or 65 or 66 ||
            family=="outdoorsTileSheet" && id is 873 or 874);

    internal static void Read(WorldGeometry world,TerrainSpriteMap map,TileInfo[] tiles,int columns,int ox,int oy,
        bool beach,bool southeast,bool review)
    {
        if(!beach && !southeast && !review)return;
        if(beach)
        {
            // The cap can be outside the camera while the dry approach
            // remains visible. Keep the endpoints in absolute map space.
            for(int row=Math.Max(0,oy-4);row<Math.Min(map.Height,oy+tiles.Length/columns+10);row++)
            for(int col=Math.Max(0,ox-7);col<Math.Min(map.Width,ox+columns+7);col++)
            {
                if(map.Tile(col,row,"Back2",second) is not (>=656 and <=663))continue;
                int right=col+1;
                while(map.Tile(right,row,"Back2",second) is >=656 and <=663)right++;
                int end=map.Tile(right,row,"Buildings")==366?right+1:right;
                (world.CoastalCrests??=new()).Add(((col-ox)*16,(end-ox)*16,(row-oy-3)*16));
                col=right-1;
            }
        }
        for(int i=0;i<tiles.Length;i++)
        {
            int x=i%columns+ox,y=i/columns+oy;
            var t=tiles[i];
            if(t.Deck || t.SurfaceZ.HasValue || t.Material!=null && !(review && t.Material==Kind.Water))continue;
            int level=t.WaterZ??(beach?BeachWater:Terrain.DefaultWater);
            var piece=Match(map,x,y,level,beach,southeast,review);
            if(piece==null)continue;
            (world.Tidal??=new())[i]=piece;
            tiles[i]=t with {Water=true,WaterZ=level,NorthBank=0};
        }
    }

    static TidalArt? Match(TerrainSpriteMap map,int x,int y,int level,bool beach,bool southeast,bool review)
    {
        const string rock="outdoorsTileSheet",stone="island_tilesheet_2";
        int Id(string layer,string family)=>map.Tile(x,y,layer,family);
        uint? At(string layer,string family,int u,int v)=>map.Pixel(layer,x*16+u,y*16+v,family);
        bool Has(string layer,string family)=>At(layer,family,0,0).HasValue;
        bool Opaque(string layer,string family,int u,int v)=>At(layer,family,u,v)>>24>=200;
        if(review && Id("Buildings","beach") is 284 or 285 && Has("Buildings","beach"))
            return new(Shape.Deck,level,(u,v)=>Opaque("Buildings","beach",u,v));

        if(southeast)
        {
            int id=Id("Buildings",stone);
            if(id is 0 or 1 or 2 or 32 or 33 or 34 or 64 or 65 or 66 && Has("Buildings",stone))
            {
                // One rounded cap spans the entire 3 x 3 outcrop.
                int a=id%32,b=id/32;
                if(map.Tile(x-a+1,y-b+1,"Buildings",stone)==33)
                    return new(Shape.Boulder,level,(u,v)=>Opaque("Buildings",stone,u,v),
                        (u,v)=>Dome(a*16+u,b*16+v,24,24,23,21,10));
            }
            if(y==28 && x is >=34 and <=38)
                foreach(string layer in new[]{"AlwaysFront","Front"})
                    if(Id(layer,rock) is 873 or 874 && Has(layer,rock))
                    {
                        int a=Id(layer,rock)-873;
                        return new(Shape.Skerry,level,(u,v)=>Opaque(layer,rock,u,v),
                            (u,v)=>Dome(a*16+u,v,16,0,16,14,7));
                    }
            return null;
        }
        if(!beach)return null;
        int back=Id("Back",island),top=Id("Buildings",island);
        if(back is 948 or 949 or 980 or 981 && Has("Back",island))
        {
            int a=(back-948)%32,b=(back-948)/32;
            bool Wood(int u,int v)
            {
                if(top is 1012 or 1013 && Opaque("Buildings",island,u,v))return true;
                uint c=At("Back",island,u,v)??0;
                // Exclude the teal bed and the painted underwater shadow.
                return c>>24>=200 && (c&255)>((c>>16)&255);
            }
            return new(Shape.Root,level,Wood,(u,v)=>Math.Max(level+.1f,
                level+23-(b*16+v)*.74f-2*MathF.Pow((a*16+u-16)/16f,2)));
        }
        if(x is >=50 and <=54 && y is >=95 and <=102)
        {
            if(top is 524 or 525 or 556 or 557 && Has("Buildings",island))
                return new(Shape.Rail,level,(u,v)=>Opaque("Buildings",island,u,v));
            if(back is >=549 and <=554 or >=581 and <=583)
                return new(Shape.Deck,level,(_,_)=>true);
            if(top is >=616 and <=618 && Has("Buildings",island))
                return new(Shape.Timber,level,(u,v)=>Opaque("Buildings",island,u,v),
                    (_,v)=>Math.Max(level+.1f,2-v*.48f));
        }

        // The last two stone courses alternate between Buildings and
        // Back2. Anchor to the first submerged row, even outside a crop.
        int toe=-1;
        for(int dy=-1;dy<=3;dy++)
        {
            int frame=map.Tile(x,y+dy,"Back2",second);
            if(frame is >=656 and <=663){toe=y+dy;break;}
        }
        // The 366 return has a wash in place of the submerged row.
        // Continue its neighbour's cut.
        if(toe<0)
            for(int dy=0;dy<=3;dy++)
                if(map.Tile(x,y+dy,"Buildings")==366 && map.Tile(x-1,y+dy,"Back2",second)==657)
                {toe=y+dy;break;}
        if(toe<0)return null;
        int baseId=Id("Back2",second),upper=Id("Buildings",second);
        bool baseRock=baseId is >=640 and <=647 or >=656 and <=663 or >=676 and <=678 or 628;
        bool frontRock=upper is >=544 and <=551 or >=560 and <=567;
        bool cliff=Id("Buildings",rock) is 290 or 291 or 315 or 316 or 341 or 342 or 366 or
            367 or 368 or 392 or 393 or 466 or 467 or 468 or 469 or 491 or 492 or 493 or 494;
        if(!(baseRock && Has("Back2",second) || frontRock && Has("Buildings",second) ||
             cliff && Has("Buildings",rock)))return null;
        // A side cap over dry ground must leave the ground in place.
        bool landing=back<0 && cliff && toe-y==3 && Id("Buildings",rock) is 290 or 291 or 467 or 468;
        if(!baseRock && !frontRock && back<0 && !landing)return null;
        bool Stone(int u,int v)=>landing || cliff && Opaque("Buildings",rock,u,v) ||
            frontRock && Opaque("Buildings",second,u,v) || baseRock && Opaque("Back2",second,u,v);
        // A bend can advance by a complete tile between two columns.
        // Both columns use the same midpoint at that seam. Interpolate
        // the face position before clamping the wall to the high shelf.
        int Edge(int dx)
        {
            for(int offset=-1;offset<=1;offset++)
                if(map.Tile(x+dx,toe+offset,"Back2",second) is >=656 and <=663)
                    return offset*8;
            return 0;
        }
        int left=Edge(-1),right=Edge(1);
        return new(Shape.Cliff,level,Stone,(u,v)=>
            Math.Clamp((toe-y)*16+12-v+left+(right-left)*(u/16f),level+.1f,WalkLevels.Rise));

        float Dome(int u,int v,float cx,float cy,float rx,float ry,float height)
        {
            float dx=(u-cx)/rx,dy=(v-cy)/ry;
            return level+Math.Max(.1f,height*(1-dx*dx-dy*dy));
        }
    }
}

internal sealed partial class Terrain
{
    // The water mesh continues through the silhouette. Only the exposed
    // perimeter descends to the seabed. Never extrude a pixel by itself.
    internal readonly List<(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 Normal,bool Rock)> TidalSides=new();
    Dictionary<int,TidalArt>? tidal;
    bool beachTide;
    internal IEnumerable<(Vector3 A,Vector3 B,Vector3 C,Vector3 D)> Seabed()
    {
        if(!beachTide && tidal==null)yield break;
        for(int j=0;j<tiles.Length;j++)
        {
            bool solid=tidal?.ContainsKey(j)==true;
            if(!solid && (!beachTide || tiles[j].WaterZ!=TidalArt.BeachWater || !tiles[j].Water))continue;
            int x=j%columns*16,y=j/columns*16,level=WaterLevel(x,y);
            // Separate the bed from the water. Sample the shared
            // distance field at corners, never at the tile center.
            Vector3 Point(int u,int v)
            {
                float d=distance[Math.Min(v,h-1)*w+Math.Min(u,w-1)];
                bool hard=false;
                if(tidal!=null)
                    for(int r=Math.Max(0,v/16-1);r<=Math.Min((h-1)/16,v/16);r++)
                    for(int c=Math.Max(0,u/16-1);c<=Math.Min(columns-1,u/16);c++)
                        hard|=tidal.ContainsKey(r*columns+c);
                return new(u,v+level,level-(hard?TidalArt.BedDrop:.3f+(TidalArt.BedDrop-.3f)*ShoreFit.SandGrade(d)));
            }
            int end=Math.Min(w,x+16),bottom=Math.Min(h,y+16);
            yield return (Point(x,y),Point(end,y),Point(end,bottom),Point(x,bottom));
        }
    }

    // Meet the top of a sea cliff from the dry side. A missing native
    // grade must not create a second cliff along the back of the cap.
    // Preserve marked terrain, other courses, stairs and water.
    void MeetCoastalCrests(Frame f,List<(int Left,int Right,int Row)> rims)
    {
        const int reach=104;
        bool Dry(int x,int y)
        {
            if((uint)x>=w || (uint)y>=h)return false;
            int i=y*w+x;
            return !Edited(i) && face[i]==0 && elevation[i]==0 && !SideCell(i) &&
                Tile(x,y) is {Water:false,Deck:false,SurfaceZ:null,NativeGrade:null,Material:null} &&
                f.TerrainSprites?.Tile((x+f.Area.X)/16,(y+f.Area.Y)/16,"Back")>=0;
        }
        int stride=w+1;
        var field=new Dictionary<int,float>();
        float Z(int x,int y)
        {
            int index=y*stride+x;
            if(field.TryGetValue(index,out float result))return result;
            int distance=reach*reach;
            foreach(var (left,right,row) in rims)
            {
                int dx=x-Math.Clamp(x,left,right),dy=y-row;
                distance=Math.Min(distance,dx*dx+dy*dy);
            }
            float t=MathF.Sqrt(distance)/reach;
            return field[index]=WalkLevels.Rise*(1-t*t*(3-2*t));
        }
        foreach(var (left,right,row) in rims)
        for(int y=Math.Max(0,row-reach);y<Math.Min(h,row+3*16);y++)
        for(int x=Math.Max(0,left-reach);x<Math.Min(w,right+reach);x++)
        {
            if(!Dry(x,y))continue;
            var cell=new BankCell(Z(x,y),Z(x+1,y),Z(x+1,y+1),Z(x,y+1));
            if(cell.Center<=0)continue;
            int i=y*w+x;
            crossGrades[i]=cell;
            face[i]=15;
            elevation[i]=(short)MathF.Floor(cell.Center);
        }
    }

    void FitTidal(Frame f)
    {
        beachTide=f.World.BeachTide;
        if(f.World.CoastalCrests is { } rims)MeetCoastalCrests(f,rims);

        if(f.World.Tidal is not { } pieces)return;
        tidal=pieces;
        foreach(var (index,piece) in pieces)
        {
            int left=index%columns*16,top=index/columns*16;
            for(int y=top;y<Math.Min(h,top+16);y++)
            for(int x=left;x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                if(Edited(i))continue;
                banks.Remove(i);
                SetHilltopFlat(x,y,piece.Level);
                distance[i]=255;
                if(!piece.Solid(x,y))continue;
                if(piece.Elevated)
                {
                    planks[i]=piece.Surface;
                    face[i]=11;
                    elevation[i]=(short)piece.Surface;
                    continue;
                }
                distance[i]=0;
                var cell=piece.Cell(x-left,y-top);
                gradedCourses[i]=cell;
                elevation[i]=(short)MathF.Floor(cell.Center);
                face[i]=16;
                wetCliffRock.Add(i);
                Vector3 Point(int u,int v,float z)=>new(x+u,y+v+z,z);
                var a=Point(0,0,cell.A);var b=Point(1,0,cell.B);
                var c=Point(1,1,cell.C);var d=Point(0,1,cell.D);
                void Rim(int dx,int dy,Vector3 p,Vector3 q)
                {
                    int nx=x+dx,ny=y+dy;
                    if((uint)nx<w && (uint)ny<h && pieces.TryGetValue(ny/16*columns+nx/16,out var neighbor) &&
                        neighbor.Form==piece.Form && neighbor.Solid(nx,ny))return;
                    // Turn the lip behind the silhouette before extending
                    // the submerged wall vertically to the horizontal bed.
                    Vector3 Water(Vector3 v)=>new(v.X,v.Y-v.Z+piece.Level,piece.Level);
                    var r=Water(q);var s=Water(p);
                    Vector3 normal=dy==0?new(dx,0,0):Vector3.Normalize(new Vector3(0,dy,-dy));
                    bool rock=piece.Material==Kind.Ridge;
                    TidalSides.Add((p,q,r,s,normal,rock));
                    TidalSides.Add((s,r,r with {Z=piece.Level-5},s with {Z=piece.Level-5},new(dx,dy,0),rock));
                }
                Rim(-1,0,a,d);Rim(1,0,b,c);Rim(0,-1,a,b);Rim(0,1,d,c);
            }
        }
    }
}
