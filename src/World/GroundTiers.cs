namespace StardewPBR;

// Height belongs to the painted region, never the brightness of an
// individual blade. Read the same Back tiles through the spring palette
// in every season so tint, snow, moving shade and props cannot move feet.
internal static class GroundTiers
{
    internal const int Units=16;
    internal const int IslandTurf=10000,SecondaryTurf=20000,StreetTurf=30000;
    internal const int StepHeight=2;
    // Leave room for the half-pixel slope limiter to finish inside the
    // wall mask, past the last grass vertex. Stone itself never moves.
    internal const int EdgePadding=2*StepHeight;

    internal static bool StoneTile(int id,bool town)=>town
        ?id is >=608 and <=611 or >=640 and <=643 or >=672 and <=675 or >=704 and <=707
            or 736 or 737 or 738 or 768 or 769 or 770
        :id is 812 or 838 or 206 or 463 or 589;

    // Spring palette of the cobbled street, dressed curb and square
    // outdoor blocks, in packed RGBA. Mortar and the surrounding grass
    // stay at grade. The diamond highlights are part of the same stone.
    internal static int StoneHeight(bool town,int id,uint ink)
    {
        if((ink>>24)<200)return 0;
        uint rgb=ink&0xffffff;
        if(!town && id==134)return rgb switch {0x639bcc=>20,0x5680b2=>16,0x485d8e=>10,0x35436b=>5,_=>0};
        if(!town && id is 206 or 463 or 589)
            return rgb switch { 0x27b3f7 or 0x24afef=>8,0x26aff2 or 0x22acec=>5,0x23aeee or 0x23aded=>3,_=>0 };
        if(!town)return rgb switch {0x5c7a92=>12,0x479ac3=>16,0x88b7cb=>20,0x575777=>4,_=>0};
        bool rim=id<736 || id==738;
        if(rgb is 0x628aa2 or 0x6c9aa9 or 0x78abc3 or 0x547384)
            return rim?44:24;
        if(rgb==0x456780)return rim?32:15;
        return rim && rgb is 0x3c515f or 0x495777 or 0x313d47?18:0;
    }

    // A vertex has four neighbouring texels, even at a tile corner.
    // Keep two rows and one texel of halo so a cropped capture samples
    // exactly the same drift as the full landscape.
    internal static void Snow(byte[] field,int w,int h,Func<int,int,uint[]?> paint)
    {
        var above=new float[w+2];
        var row=new float[w+2];
        var strips=new uint[]?[(w>>4)+2];
        for(int y=-1;y<=h;y++)
        {
            if(y==-1 || (y&15)==0)
                for(int j=0;j<strips.Length;j++)strips[j]=paint(j-1,y>>4);
            for(int x=-1;x<=w;x++)
            {
                var tile=strips[(x>>4)+1];
                if(tile==null){row[x+1]=-1;continue;}
                uint c=tile[(y&15)*16+(x&15)];
                int r=(byte)c,g=(byte)(c>>8),b=(byte)(c>>16);
                row[x+1]=c>>24>=200 && b>=180 && b>=r-8 && g>150?GroundRelief.SnowDepth(r,g,b):0;
            }
            if(y>=0)
            for(int x=0;x<=w;x++)
            {
                // A real transition to a bank, stair or other material
                // keeps the original socket at the shared boundary.
                if(above[x]<0 || above[x+1]<0 || row[x]<0 || row[x+1]<0)continue;
                float sum=above[x]+above[x+1]+row[x]+row[x+1];
                int z=(int)MathF.Round(MathF.Max(0,sum*.25f-.16f)*8)*(Units/8);
                int i=y*(w+1)+x;
                field[i]=(byte)Math.Min(255,field[i]+z);
            }
            (above,row)=(row,above);
        }
    }

    internal static byte[] Pave(int w,int h,byte[]? ground,List<(int Cell,int Tile,bool Town)> sites,
        Func<bool,int,int,int,uint> ink,HashSet<int>? raised=null)
    {
        var field=ground??new byte[(w+1)*(h+1)];
        int cols=(w+15)/16+2;
        // A vertex belongs to four texels, including those beyond the
        // window. Sum all four contributions before rounding once.
        var shared=new ushort[field.Length];
        var masks=new Dictionary<(int,bool),byte[]>();
        foreach(var (cell,id,town) in sites)
        {
            if(!masks.TryGetValue((id,town),out var mask))
            {
                masks[(id,town)]=mask=new byte[17*17];
                for(int y=0;y<16;y++)
                for(int x=0;x<16;x++)
                {
                    int j=y*17+x;
                    byte value=(byte)StoneHeight(town,id,ink(town,id,x,y));
                    mask[j]+=value;mask[j+1]+=value;mask[j+17]+=value;mask[j+18]+=value;
                }
            }
            // A dressed edge can now sum to 176. Bit 15 marks
            // only vertices touching the elevated course, including seams.
            bool upper=raised?.Contains(cell)==true;
            int left=(cell%cols-1)*16,top=(cell/cols-1)*16;
            for(int y=Math.Max(0,-top);y<=16 && top+y<=h;y++)
            for(int x=Math.Max(0,-left);x<=16 && left+x<=w;x++)
            {
                int j=(top+y)*(w+1)+left+x;
                shared[j]+=mask[y*17+x];
                if(upper)shared[j]|=0x8000;
            }
        }
        for(int i=0;i<field.Length;i++)
        {
            int level=shared[i]>=0x8000?2*StepHeight*Units:0;
            int relief=((shared[i]&0x7fff)+2)/4;
            field[i]=(byte)Math.Max(field[i],level+relief);
        }
        return field;
    }

    // Only continuous ground art may replace the base. Ignore trees,
    // grass sprites, crops, posts and other objects sharing this palette.
    internal static bool GrassOverlay(int tile)=>tile is 175 or 326 or 329 or 350 or 351 or
        352 or 355 or 376 or 377 or 380 or 391 or 394 or 405 or >=412 and <=416 or 419 or
        290 or 295 or 296 or 342 or 367 or 368 or >=437 and <=441 or >=444 and <=446 or >=464 and <=470;

    // The tile window has one extra tile on each side. A bevel at a
    // capture boundary sees the same soil and turf as the full map.
    internal static byte[]? Fit(int w,int h,int[] frames,Func<int,int,int,uint> ink,
        List<(int Cell,int Tile)>? overlays=null)
    {
        int columns=(w+15)/16+2,rows=(h+15)/16+2;
        var palette=new Dictionary<uint,byte>();
        void Sample(int frame,byte level)
        {
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
            {
                uint color=ink(frame,x,y);
                if(color>>24>=200)palette[color]=level;
            }
        }
        Sample(329,2);
        Sample(380,2);
        Sample(351,2);
        Sample(175,1);
        Sample(226,0);
        Sample(587,0);
        var masks=new Dictionary<int,byte[]>();
        int stride=columns*16;
        byte[] paint=new byte[rows*16*stride];
        bool turf=false;
        void Stamp(int j,int id,bool overlay)
        {
            if(id<0)return;
            if(!masks.TryGetValue(id,out var mask))
            {
                mask=masks[id]=new byte[256];
                for(int v=0;v<16;v++)
                for(int u=0;u<16;u++)
                {
                    // Frame 446 also carries a separate clump on the face.
                    // Only the narrow cap at the very top belongs to the lawn.
                    if(id==446 && v>=5)continue;
                    var color=ink(id,u,v);
                    byte level=palette.GetValueOrDefault(color);
                    if(id is 401 or 181 or 463 or 150 or 151 or 152 or 420 or 225 or 250 or 275 || id>=IslandTurf)
                        level=(color&0xffffff) switch {0x177e1d or 0x14ad32=>2,0x496735 or 0x25db99 or 0x24b76b=>1,_=>level};
                    mask[v*16+u]=level;
                }
                turf|=mask.Any(p=>p>0);
            }
            int start=(j/columns*stride+j%columns)*16;
            for(int v=0;v<16;v++)
            {
                int row=start+v*stride;
                if(!overlay)Array.Copy(mask,v*16,paint,row,16);
                else for(int u=0;u<16;u++)
                    if(mask[v*16+u]!=0)paint[row+u]=mask[v*16+u];
            }
        }
        for(int j=0;j<frames.Length;j++)Stamp(j,frames[j],false);
        if(overlays!=null)
            foreach(var (cell,tile) in overlays)Stamp(cell,tile,true);
        if(!turf)return null;

        // Six texels across each vertex, separable and symmetric.
        // Trim sparse flecks and small flower holes back to level turf.
        int width=w+1;
        byte[] across=new byte[width*(h+6)],vertices=new byte[width*(h+1)];
        static int Filter(byte[] a,int i,int step)=>
            a[i-3*step]+3*a[i-2*step]+4*a[i-step]+4*a[i]+3*a[i+step]+a[i+2*step];
        for(int y=0;y<h+6;y++)
        for(int x=0;x<=w;x++)
            across[y*width+x]=(byte)Filter(paint,(13+y)*stride+16+x,1);
        for(int i=0;i<vertices.Length;i++)
        {
            int value=Filter(across,i+3*width,width);
            int band=value/256;
            int fraction=Math.Clamp((value%256-32+6)/12,0,Units);
            vertices[i]=(byte)((band*Units+fraction)*StepHeight);
        }
        return vertices;
    }
}

internal sealed partial class Terrain
{
    bool hasTurf;
    // An edited rock cap and its bevel may have different heights on
    // their common ray. Keep that join even inside a single survey band.
    internal bool CapJoint(int i,int j)=>hasTurf &&
        (rockCaps.ContainsKey(i) || rockCaps.ContainsKey(j)) &&
        Math.Abs(Height(i)-Height(j))<8;
    void FitGroundTiers(Frame f)
    {
        if(f.Indoors || f.TurfHeights is not { } field)return;
        hasTurf=true;
        int stride=w+1;
        // Keep a dry cliff crown at the same height as the lawn. Its
        // cut edge can end abruptly. Stairs, shores and authored ramps
        // still get a gradual approach on their dry side.
        byte[] levels=(byte[])field.Clone();
        // Sprite skins already pin the shared edge to the mesh socket.
        // Pin the opposite margin on measured ground before the same slope
        // limit. Skip relief work on tiles that will be replaced.
        if(Landscape!=null && f.TerrainSprites?.Mixed==true)
        {
            for(int y=0;y<h;y+=16)
            for(int x=0;x<w;x+=16)
                if(!Reserved(x,y))
                    ClearTierTile(levels,x,y,stride);
        }
        for(int i=0;i<w*h;i++)
        {
            int x=i%w,y=i/w;
            int j=i+y;
            if((levels[j]|levels[j+1]|levels[j+stride]|levels[j+stride+1])==0)continue;
            var tile=Tile(x,y);
            if(rockCaps.TryGetValue(i,out float cap))
            {
                // Other paths can also replace a cell with a flat floor.
                // Only a bevel on its original support can carry this cap.
                if(IsFace(i) || MathF.Abs(Height(i)-cap)<1)continue;
                rockCaps.Remove(i);
            }
            if(tile.TrackSupport!=TrackBeds.Track && face[i]==0 && !tile.Water && !tile.Deck && !tile.Molten && !tile.OrbitBackdrop && !ExistingShelf(i) &&
                tile.Material is null or Kind.Paving && tile.SurfaceZ==null && !tile.MineCeiling &&
                tile.NativeGrade==null && CoastAt(x,y)==null &&
                (x==0 || elevation[i-1]==elevation[i]) &&
                (x==w-1 || elevation[i+1]==elevation[i]) &&
                (y==0 || elevation[i-w]==elevation[i]) && (y==h-1 || elevation[i+w]==elevation[i]))continue;
            levels[j]=levels[j+1]=levels[j+stride]=levels[j+stride+1]=0;
        }
        LimitTiers(levels,stride);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x,j=i+y;
            if((levels[j]|levels[j+1]|levels[j+stride]|levels[j+stride+1])==0)continue;
            if(rockCaps.TryGetValue(i,out float cap))
            {
                if(IsFace(i))continue;
                // Retain fitted bevels at pinned vertices. Where grass
                // rises, take its height above the cap only once.
                var baseCell=HasCorners(i)?Corners(i):new BankCell(cap,cap,cap,cap);
                float Top(int k,float z)=>levels[k]==0?z:Math.Max(z,cap+levels[k]/(float)GroundTiers.Units);
                SurveyCell(x,y,new(Top(j,baseCell.A),Top(j+1,baseCell.B),
                    Top(j+stride+1,baseCell.C),Top(j+stride,baseCell.D)),false);
                rockCaps[i]=cap;
                continue;
            }
            if(levels[j]==levels[j+1] && levels[j]==levels[j+stride] &&
                levels[j]==levels[j+stride+1] && levels[j]%GroundTiers.Units==0)
            {
                elevation[i]+=(short)(levels[j]/GroundTiers.Units);
                continue;
            }
            float Z(int v)=>elevation[i]+levels[v]/(float)GroundTiers.Units;
            SurveyCell(x,y,new(Z(j),Z(j+1),Z(j+stride+1),Z(j+stride)),false);
        }
    }

    // These are separate closed tufts rooted on an intact stone surface.
    // The original projection is invariant under the (0,d,d) displacement.
    internal Dictionary<int,BankCell> CliffGrass {get;private set;}=new();

    void FitCliffGrass(Frame frame)
    {
        CliffGrass=new();
        void Plant(int left,int bottom,CliffProfile profile)
        {
            if(!profile.HasBlades)return;
            for(int row=0;row<48;row++)
            for(int u=0;u<16;u++)
            {
                int x=left+u,y=bottom-64+row,i=y*w+x;
                if((uint)x>=w || (uint)y>=h || !profile.Blade(u,row) || !GradedCourse(i))continue;
                // At shared vertices average the same four blade samples.
                // Fine tips stand clear, denser centres project farther,
                // and the roots settle back into the rock at the bottom.
                float Lift(int col,int v)
                {
                    float mass=0;
                    for(int a=col-1;a<=col;a++)
                    {
                        if(profile.Blade(a,v-1))mass+=.35f;
                        if(profile.Blade(a,v))mass+=.75f;
                        if(profile.Blade(a,v+1))mass+=.6f;
                    }
                    return .2f+mass;
                }
                var stone=Corners(i);
                CliffGrass[i]=new(stone.A+Lift(u,row),stone.B+Lift(u+1,row),
                    stone.C+Lift(u+1,row+1),stone.D+Lift(u,row+1));
            }
        }
        for(int j=0;j<tiles.Length;j++)
            if(tiles[j].Cliff is {HasBlades:true} profile &&
                (frame.TerrainSprites?.Mixed!=true || reserved?[j]==true))
                Plant(j%columns*16,(j/columns+1)*16,profile);
        if(frame.Profiles!=null)
            foreach(var (x,y,profile) in frame.Profiles.CliffsOutsideCrop)Plant(x,y,profile);
    }
}

internal sealed partial class Terrain
{
    static void LimitTiers(byte[] levels,int stride)
    {
        // Bound the descent below one pixel per row. This keeps world Y
        // increasing even at a dark grass patch right against a cliff.
        const int step=GroundTiers.Units/2;
        for(int pass=0;pass<2;pass++)
        {
            int d=pass==0?1:-1;
            for(int k=0;k<levels.Length;k++)
            {
                int i=pass==0?k:levels.Length-1-k;
                int z=levels[i];
                if(z<=step)continue;
                if(k%stride!=0)z=Math.Min(z,levels[i-d]+step);
                if(k>=stride)z=Math.Min(z,levels[i-d*stride]+step);
                levels[i]=(byte)z;
            }
        }
    }

    void ClearTierTile(byte[] levels,int x,int y,int stride)
    {
        for(int v=y;v<=Math.Min(y+16,h);v++)
            Array.Clear(levels,v*stride+x,Math.Min(w-x,16)+1);
    }

    // Only drape flat Back art. Pin shared vertices at excluded tiles before
    // limiting the slope so stairs, banks and cliff ports retain their seats.
    byte[]? LandscapeTiers(Frame f,SpriteLandscape world)
    {
        if((f.Area.X&15)!=0 || (f.Area.Y&15)!=0)return null;
        int stride=w+1;
        bool snow=Array.Exists(tiles,t=>t.GroundFinish==GroundRelief.Finish.Snow);
        var levels=f.TurfHeights is { } field && field.Length==stride*(h+1)?(byte[])field.Clone():null;
        if(levels==null && !snow)return null;
        levels??=new byte[stride*(h+1)];
        bool Flight(int left,int top)
        {
            foreach(var a in world.Flights)
                if(left>=a.X && left<a.X+a.Width && top<a.Bottom && top+16>a.Top)return true;
            return false;
        }
        if(snow)GroundTiers.Snow(levels,w,h,(col,row)=>
        {
            int x=col*16,y=row*16,tx=col+f.Area.X/16,ty=row+f.Area.Y/16;
            if((uint)x<w && (uint)y<h && Tile(x,y).GroundFinish!=GroundRelief.Finish.Snow)return null;
            if(world.Source(tx,ty) is not {Ink:{ } ink,Tile.Kind:ReliefKind.Floor} ||
                world.At(tx,ty).Asset!=null || world.Layers(tx,ty)!=null || world.Grade(tx,ty,out _) ||
                world.Approach(tx,ty)!=null || world.ReturnAt(tx,ty)!=null || Flight(tx*16,ty*16))return null;
            return ink;
        });
        for(int y=0;y<h;y+=16)
        for(int x=0;x<w;x+=16)
        {
            int tx=(x+f.Area.X)/16,ty=(y+f.Area.Y)/16;
            if((uint)tx>=world.Width || (uint)ty>=world.Height)continue;
            var t=Tile(x,y);
            var p=world.At(tx,ty);
            // A quarter turn between a side and a front leaves a small
            // triangle of turf. The two cliff sockets fix its elevation.
            // A second grass mound here would float above both neighbours.
            bool pocket=p.Asset==null && (world.At(tx,ty+1).Asset?.ShelfDirection is -1 or 1) &&
                (world.At(tx+1,ty).Asset?.Key is {Family:"outdoorsTileSheet",Id:444} ||
                 world.At(tx-1,ty).Asset?.Key is {Family:"outdoorsTileSheet",Id:441});
            if(!Reserved(x,y) && !pocket && p.Asset==null && world.Layers(tx,ty)==null &&
                world.ReturnAt(tx,ty)==null && world.Surface(tx,ty)?.Kind is null or ReliefKind.Floor &&
                !world.Grade(tx,ty,out _) && world.Approach(tx,ty)==null &&
                !SiteOwned(t with {Material=null}) && !t.Water && !t.Deck && !t.Molten && !t.OrbitBackdrop &&
                t.SurfaceZ==null && t.Material is null or Kind.Ground or Kind.Paving &&
                CoastAt(x,y)==null && !Flight(tx*16,ty*16))continue;
            ClearTierTile(levels,x,y,stride);
        }
        LimitTiers(levels,stride);
        return levels;
    }
}

internal sealed partial class SpriteTile
{
    // Reuse identical 17x17 corner grids for every occurrence in this
    // landscape. The retained samples and the indexed panels are one bake.
    internal sealed class GroundSkins
    {
        readonly byte[] levels;
        readonly int w,h;
        internal GroundSkins(byte[] levels,int w,int h)
        {
            this.levels=levels;this.w=w;this.h=h;
        }
        readonly Dictionary<string,Piece> cache=new();
        internal Piece? Fit(int x,int y)
        {
            Span<byte> grid=stackalloc byte[289];
            grid.Clear();
            bool raised=false;
            for(int v=0;v<=16 && v+y<=h;v++)
            {
                var line=levels.AsSpan((y+v)*(w+1)+x,Math.Min(16,w-x)+1);
                line.CopyTo(grid[(v*17)..]);
                foreach(byte sample in line)raised|=sample!=0;
            }
            if(!raised)return null;
            var key=System.Text.Encoding.Latin1.GetString(grid);
            if(cache.TryGetValue(key,out var skin))return skin;
            var cells=new Terrain.BankCell[256];
            const float unit=1f/GroundTiers.Units;
            for(int j=0;j<256;j++)
            {
                int i=j+j/16;
                cells[j]=new(grid[i]*unit,grid[i+1]*unit,grid[i+18]*unit,grid[i+17]*unit);
            }
            return cache[key]=Bake(cells,0,16,0,16,retain:true);
        }
    }
}
