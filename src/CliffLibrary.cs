namespace StardewPBR;

// One vertical section of a solid wall. The map camera projects Y-Z,
// so a horizontal cap and the foot of a plumb face share one world Y.
// Use the same section for proxy vertices and terrain sample contacts.
internal readonly record struct CliffPlane(float Front,float Low,float High)
{
    internal System.Numerics.Vector3 Foot(float x)=>new(x,Front,Low);
    internal System.Numerics.Vector3 Lip(float x)=>new(x,Front,High);
    internal float Height(float row)=>Math.Clamp(Front-row,Low,High);
}

// A course is the vertical sequence on Buildings, in drawing order. Keep
// the extra half of a bend or stair cap with the four tiles below it.
internal readonly record struct CliffArt(int Crest,int Upper,int Lower,int Foot,int Cap=-1)
{
    // Along the southern bluff the four middle rows are infill, often
    // from the second outdoor sheet. Match the actual cap and toe pairs.
    internal bool Tall {get;init;}=false;
    internal bool NorthEdge {get;init;}=false;
    internal int Cover {get;init;}=-1;
    internal bool Short {get;init;}=false;
    internal static CliffArt? DoubleCourse(int foot,Func<int,int> above)
    {
        if(foot is not (542 or 543))return null;
        var art=new CliffArt(above(7),above(6),above(1),foot){Tall=true};
        return art.Known?art:null;
    }

    internal int At(int above)=>above switch {0=>Foot,1=>Lower,2=>Upper,3=>Crest,4=>Cap,_=>-1};

    // Many maps replace one piece with a cracked or grass-covered variant.
    // Only the full, same-sheet silhouette qualifies for a shared profile.
    internal bool Known=>Short?Crest<0 && Cap<0 && (Foot,Upper,Lower) is
        (542,467,490) or (543,468,518) or (542,492,448) or (543,493,518):
        Cover>=0?Crest<0 && Cap<0 && (Foot,Upper,Lower,Cover) is
        (542,492,448,23) or (542,492,517,7):
        NorthEdge?Crest<0 && Cap<0 && (Foot,Upper,Lower) is
        (365,315,340) or (370,320,345) or (442,392,417) or (540,490,515) or (541,491,516) or (542,447 or 492,517 or 448) or
        (543,493,518) or (544,494,519):Foot switch {
        523=>(Cap,Crest,Upper,Lower)==(470,465,492,493),
        541=>Crest is 466 or 445 && Upper==491 && Lower==516,
        542 or 543 when Tall=>Crest is 446 or 467 or 468 && Upper is 447 or 492 or 493 && Lower==Foot-25,
        542=>Crest is 467 or 468 or 446 or 290 or 295 && Upper is 492 or 447 && Lower is 517 or 448 ||
            (Crest,Upper,Lower) is (467,492,518) or (294,319,344) or (295,320,345) or (493,492 or 447,517) ||
            (Cap,Crest,Upper,Lower)==(470,495,492,517),
        543=>Crest is 467 or 468 or 446 or 290 or 295 && Upper is 493 or 447 && Lower==518 ||
            (Crest,Upper,Lower) is (492,493,518) or (496,521,518) ||
            (Cap,Crest,Upper,Lower)==(295,320,493,518),
        544=>(Crest,Upper,Lower) is (469,494,519) or (446,492,346),
        >=545 and <=548=>Crest==(Foot==545?470:-1) && Upper==(Foot<=546?Foot-50:-1) &&
            Lower==(Foot<=547?Foot-25:-1),
        1708 or 1710=>Crest==Foot-75 && Upper==Foot-50 && Lower==Foot-25,
        1956=>Crest==467 && Upper==1906 && Lower==1931,
        1958=>Crest is 446 or 467 && Upper==1908 && Lower==1933,
        1957=>Crest==468 && Upper==1907 && Lower==1932,
        442=>Upper==392 && Lower==417 && (Crest,Cap) is (367,342) or (368,-1),
        443=>Crest==368 && Upper==393 && Lower is 418 or 448 || (Crest,Upper,Lower) is (296,321,346),
        539=>(Crest,Upper,Lower) is (464,489,514) or (464,493,518) or (290,489,514),
        540=>Crest==465 && Upper==490 && Lower==515 && Cap is 440 or -1,
        371 or 396=>Crest==296 && Upper==321 && Lower==346,
        365=>Crest is 290 or 467 && Upper==315 && Lower==340,
        370=>Crest==295 && Upper==320 && Lower==345,
        _=>false
    };

    internal static CliffArt? UnderCover(int foot,int upper,int lower,int cover)
    {
        if(cover<0)return null;
        var art=new CliffArt(-1,upper,lower,foot){Cover=cover};
        return art.Known?art:null;
    }

    internal static CliffArt? Match(int foot,Func<int,int> above,int frontCrest=-1,bool northEdge=false)
    {
        if(foot==0)return null;
        if(foot is >=545 and <=548)
        {
            var taper=new CliffArt(foot==545?above(3):-1,foot<=546?above(2):-1,foot<=547?above(1):-1,foot);
            return taper.Known?taper:null;
        }
        int crest=above(3);
        int cap=foot switch {
            442=>342,523=>470,540=>440,541=>441,542 when crest==495=>470,
            543 when crest==320=>295,544=>444,_=>-1
        };
        var art=new CliffArt(crest,above(2),above(1),foot,cap>=0 && above(4)==cap?cap:-1);
        if(art.Known)return art;
        if(northEdge)
        {
            var clipped=art with {NorthEdge=true};
            if(clipped.Known)return clipped;
        }
        // These stock map cells put collision or water trim on Buildings
        // and paint the actual crest on Front, at the same source row.
        if(art.Crest is not (16 or 259 or 413) ||
            foot is not (541 or 544 or 1956 or 1957 or 1958))return null;
        var layered=art with {Crest=frontCrest};
        return layered.Known?layered:null;
    }

    internal static CliffArt? ShortCourse(int foot,int upper,int lower)
    {
        var art=new CliffArt(-1,upper,lower,foot){Short=true};
        return art.Known?art:null;
    }

    // The island foliage atlas replaces the middle of these rock
    // courses. It paints the leaves, while the adjacent stone sets depth.
    internal static bool VineCourse(int crest,int upper,int lower,int foot)=>
        (crest,upper,lower,foot) is (467,697,729,542) or (468,697,729,543);

    // Use the same measured edge for terrain and yard in projected pixels.
    internal static float Edge(int foot,int bottom,float u)=>bottom-4+(foot switch {
        442=>-u*.5f,443=>8-u*.5f,539=>u*.5f,540=>u*.5f-8,
        371=>4-u,396=>4-MathF.Min(u,8),_=>0
    });
}

// Read one detached sheet only once per distinct stack per capture. Pixel
// positions here are relative to the TOP of the four-tile stack. Art depth
// never depends on the elevation difference between the two landings.
internal sealed class CliffProfile
{
    internal readonly record struct Slice(int Lip,int Toe);
    internal readonly Slice?[] Columns=new Slice?[16];
    internal readonly CliffArt Art;
    internal readonly float ToeOffset,Span=WalkLevels.Rise;
    // One relief field per distinct stack. Displacing along (0,1,1)
    // keeps the painted texel stationary in the game projection.
    readonly float[] relief=new float[16*81];
    internal float Relief(int u,int row)=>row is >=-16 and <=64?relief[(row+16)*16+u]:0;

    // Loose chips have a second contact with the lower floor, separated
    // from the wall by clear air or painted shadow.
    internal readonly byte[] Contact=new byte[16];
    readonly float[] chips=new float[16*16];
    internal float Chip(int u,int row)=>row is >=48 and <64?chips[(row-48)*16+u]:0;
    internal bool HasChips {get;private set;}

    // Autumn turf and snow cannot be identified by a green threshold.
    // Exclude shared mineral colours before matching contiguous cap ink.
    internal static HashSet<uint> TurfPalette(Func<int,int,int,uint> texel)
    {
        var palette=new HashSet<uint>();
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
            palette.Add(texel(175,u,v));
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            palette.Remove(texel(492,u,v));
            palette.Remove(texel(517,u,v));
        }
        return palette;
    }

    internal CliffProfile(CliffArt art,Func<int,int,int,uint> texel,HashSet<uint>? turf=null,
        Func<int,int,int,uint>? spring=null)
    {
        Art=art;
        if(!art.Known)return;
        var mask=new SpriteProfiles(16,80);
        for(int row=0;row<80;row++)
        {
            int id=art.At(4-row/16);
            if(id<0)continue;
            for(int u=0;u<16;u++)
            {
                uint ink=texel(id,u,row%16);
                // Semitransparent paint under the foot can bridge the
                // black outline to a pebble and make a false rock column.
                if(ink>>24<(row>=64?200:128))continue;
                int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
                mask.Stone(u,row,(byte)Math.Max(1,(r+2*g+b)/4),
                    g>r+45 && g>b+8 || turf?.Contains(ink)==true);
            }
        }
        Footprint(mask);
        for(int u=0;u<16;u++)
        {
            int foot=(int)MathF.Round(CliffArt.Edge(art.Foot,80,u+.5f));
            bool taper=art.Foot is >=545 and <=548;
            int mid=taper?foot-Math.Max(2,(int)CliffTaper.Rise((art.Foot-545)*16+u)/2):foot-30;
            if(mask.Sample(u,mid)==0)continue;
            int a=mid,b=mid+1;
            while(a>0 && mask.Sample(u,a-1)!=0)a--;
            while(b<80 && mask.Sample(u,b)!=0)b++;
            // Only connected grass on the top surface can change the crest.
            // A foreground tile replaces the crown on Buildings. Keep
            // the wall up to that row without extrapolating its relief.
            int lip=art.Cover>=0?16:mask.Lip(u,a,Math.Min(b,a+15),a);
            if(b-lip<(taper?4:art.NorthEdge?24:32) || Math.Abs(b-foot)>16)continue;
            Columns[u]=new Slice(lip-16,Math.Max(b-16,Contact[u]));
        }
        // Work out the common plane from this season's actual stone.
        // A shared cell reaches the earlier lip and later toe of its
        // neighbours. Remove the authored diagonal before averaging.
        float length=0,offset=0;
        int valid=0;
        for(int x=0;x<16;x++)
        {
            if(Columns[x] is not { } c)continue;
            var left=x>0?Columns[x-1]??c:c;
            var right=x<15?Columns[x+1]??c:c;
            int toe=Math.Max(c.Toe,Math.Max(left.Toe,right.Toe));
            int lip=Math.Min(c.Lip,Math.Min(left.Lip,right.Lip));
            length+=toe-lip;
            offset+=toe-CliffArt.Edge(art.Foot,64,x+.5f);
            valid++;
        }
        if(valid>=8)
        {
            if(!art.NorthEdge)Span=length/valid;
            ToeOffset=offset/valid;
        }
        Sculpt(mask,spring??texel);
    }

    // Follow opaque stone sideways as well as down. A narrow notch at
    // the top of a boulder must not allow the floor to cut through it.
    void Footprint(SpriteProfiles mask)
    {
        Span<int> pending=stackalloc int[256];
        var joined=new bool[256];
        int size=0;
        bool Attach(int i)
        {
            if(joined[i] || mask.Sample(i%16,64+i/16)==0 || mask.Turf(i%16,64+i/16))return false;
            joined[i]=true;
            return true;
        }
        for(int u=0;u<16;u++)
            if(mask.Sample(u,63)!=0 && Attach(u))pending[size++]=u;
        while(size>0)
        {
            int i=pending[--size],x=i%16;
            Contact[x]=Math.Max(Contact[x],(byte)(49+i/16));
            if(x>0 && Attach(i-1))pending[size++]=i-1;
            if(x<15 && Attach(i+1))pending[size++]=i+1;
            if(i>15 && Attach(i-16))pending[size++]=i-16;
            if(i<240 && Attach(i+16))pending[size++]=i+16;
        }
        for(int x=0;x<16;x++)
        for(int row=Math.Max(48,(int)Contact[x]);row<64;row++)
        {
            if(mask.Sample(x,row+16)==0 || mask.Turf(x,row+16))continue;
            int start=row;
            while(row<64 && mask.Sample(x,row+16)!=0 && !mask.Turf(x,row+16))row++;
            // Keep isolated flecks flat. Each stone has its own crown
            // and settles back to the lower floor at its front edge.
            for(int v=start+1;v<row;v++)
            {
                chips[(v-48)*16+x]=Math.Min(1.5f*(v-start),.92f*(row-v));
                HasChips=true;
            }
        }
    }

    internal float SideRock(float along,float row)
    {
        // Wrap the adjacent sheet and interpolate both axes so
        // fractional samples cannot step across a stone joint.
        int u=(int)MathF.Floor(along),v=(int)row;
        float Column(int x)=>Relief(x&15,v)*(1-(row-v))+Relief(x&15,v+1)*(row-v);
        float a=Column(u),b=Column(u+1),t=along-u;
        return .15f*((Column(u-1)+2*a+b)*(1-t)+(a+2*b+Column(u+2))*t);
    }

    // The little clumps rooted in a seam belong to the wall. Trace their
    // spring silhouette separately from the continuous grass at the lip.
    byte[]? blades;
    float Tuft(int x,int y)
    {
        if(blades==null)return 0;
        int mass=0;
        for(int u=Math.Max(x-1,0);u<=Math.Min(15,x+1);u++)
        for(int v=Math.Max(y-2,0);v<=Math.Min(79,y+2);v++)
            mass+=blades[v*16+u]*(2-Math.Abs(u-x))*(3-Math.Abs(y-v));
        return mass*.125f;
    }

    void Sculpt(SpriteProfiles mask,Func<int,int,int,uint> spring)
    {
        for(int layer=0;layer<3;layer++)
        {
            int tile=Art.At(3-layer);
            if(tile is not (446 or 447 or 448))continue;
            blades??=new byte[80*16];
            for(int y=tile==446?5:0;y<16;y++)
            for(int x=0;x<16;x++)
            {
                uint color=spring(tile,x,y);
                int r=(int)(color&255),g=(int)((color>>8)&255),b=(int)((color>>16)&255);
                if(color>>24>=128 && g>r && g>b+8)blades[(16+layer*16+y)*16+x]=1;
            }
        }
        // Subtract broad local tone so the baked fade toward the base
        // cannot tilt the whole wall. Each bright rock projects forward
        // from its dark joints. Never filter grass or sky into the stone.
        var tone=new int[17*81];
        var count=new int[17*81];
        for(int y=0;y<80;y++)
        for(int x=0;x<16;x++)
        {
            int i=(y+1)*17+x+1;
            bool stone=Columns[x] is { } c && y>=c.Lip+16 && y<c.Toe+16 &&
                mask.Sample(x,y)!=0 && !mask.Turf(x,y);
            tone[i]=tone[i-1]+tone[i-17]-tone[i-18]+(stone?mask.Sample(x,y):0);
            count[i]=count[i-1]+count[i-17]-count[i-18]+(stone?1:0);
        }
        float Mean(int x,int y,int radius)
        {
            int l=Math.Max(x-radius,0),r=Math.Min(x+radius+1,16);
            int a=Math.Max(y-radius,0)*17,b=Math.Min(y+radius,80)*17;
            int Sum(int[] t)=>t[b+r]-t[b+l]-t[a+r]+t[a+l];
            return Sum(tone)/(float)Math.Max(1,Sum(count));
        }
        // Find the lit mass within each ring of dark joints, then round
        // it in both axes. A vertical clamp per column pulls sharp edges
        // into long grooves, particularly where grass and soil interrupt it.
        var mound=new float[16*81];
        for(int x=0;x<16;x++)
        {
            if(Columns[x] is not { } slice)continue;
            int lip=slice.Lip+16,toe=slice.Toe+16;
            for(int y=lip-1;y>=Math.Max(lip-4,1) && mask.Turf(x,y);y--)
            {
                float height=.45f+mask.Sample(x,y)/255f;
                relief[y*16+x]=height*(1-(lip-y-1)*.25f);
            }
            for(int y=lip;y<=toe;y++)
            {
                float mass=Mean(x,y,2)-Mean(x,y,7);
                float ridge=Mean(x,y,1)-Mean(x,y,3);
                mound[y*16+x]=Math.Clamp(.15f*mass+.052f*ridge,-2.2f,4.4f);
            }
        }
        // Compensate for the broad baked shading under a whole course.
        // Leave the local contrast between a stone and its joints intact.
        for(int y=0;y<=80;y++)
        {
            float sum=0;
            int n=0;
            for(int x=0;x<16;x++)
                if(Columns[x] is { } c && y>=c.Lip+16 && y<=c.Toe+16)
                {
                    sum+=mound[y*16+x];
                    n++;
                }
            if(n>=8)
                for(int x=0;x<16;x++)mound[y*16+x]-=.72f*sum/n;
        }
        for(int x=0;x<16;x++)
        {
            if(Columns[x] is not { } slice)continue;
            int lip=slice.Lip+16,toe=slice.Toe+16;
            for(int y=lip+1;y<toe;y++)
            {
                float sum=0,weight=0;
                for(int u=Math.Max(0,x-2);u<=Math.Min(15,x+2);u++)
                {
                    if(Columns[u] is not { } c)continue;
                    for(int v=Math.Max(y-2,c.Lip+16);v<=Math.Min(y+2,c.Toe+16);v++)
                    {
                        int k=(3-Math.Abs(x-u))*(3-Math.Abs(y-v));
                        sum+=mound[v*16+u]*k;
                        weight+=k;
                    }
                }
                float depth=.30f+sum/weight+Tuft(x,y);
                // Roll each boulder into its contacts, retaining its
                // rounded belly all the way down to the dark outline.
                float edge=Math.Clamp(Math.Min(y-lip,toe-y)/5f,0,1);
                relief[y*16+x]=depth*edge*(2-edge);
            }
            // Relax steep creases from both sides so a bright centre
            // projects beyond its base without curling up from below.
            for(int pass=0;pass<12;pass++)
            for(int y=lip+pass%2;y<toe;y+=2)
            {
                int a=y*16+x,b=a+16;
                float delta=relief[b]-relief[a];
                float excess=delta-Math.Clamp(delta,-.90f,.52f);
                if(y!=lip)relief[a]+=y+1==toe?excess:excess*.5f;
                if(y+1!=toe)relief[b]-=y==lip?excess:excess*.5f;
            }
        }
    }
}

internal sealed partial class Terrain
{
    // One continuous grade from the painted lip to the painted toe.
    // Ease each endpoint's small deviation toward the shared course
    // line, so no pixel of the grass outline extrudes down the wall.
    readonly record struct CliffSection(int Lip,int Toe,float High,float Low,float Axis,int FootRow,
        CliffProfile Profile,int Column,int Origin)
    {
        internal int? DrawnTop {get;init;}=null;

        // One registration across all nine altar tiles. Keep a level
        // ledge above the plinth, an arched upright and two pairs of
        // projecting candle cups. The remaining texels stay native rock.
        static float Shrine(float x,int row,float stone)
        {
            float d=Math.Abs(x-24);
            if(row>=31 && d<=18)
            {
                float top=11-Math.Max(0,d-16)*.6f;
                return Math.Min(top,Math.Max(0,48-row));
            }
            if(d<=10 && row>=13+Math.Max(0,d-6)*.9f && row<31)
                return 42-row-Math.Max(0,d-8)*.8f-(row<16?16-row:0);
            float Cup(float u,float v)=>Math.Max(0,1-u*u/20-v*v/12);
            float cup=Math.Max(Cup(d-13.5f,row-10),Cup(d-18.5f,row-26));
            return stone+4.5f*cup;
        }

        internal float Z(int y)
        {
            if(y>=Toe)return Low+Profile.Chip(Column,y-Origin);
            if(Profile.Art.Tall)
            {
                // The crown and foot share the ordinary four-tile rock
                // mesh. Extend the solid between them by one course,
                // keeping the relief at its original scale on each end.
                int row=y-Origin;
                float detail=row< -32?Profile.Relief(Column,row+64):
                    row>=32?Profile.Relief(Column,row):0;
                var plane=new CliffPlane(Axis+Profile.ToeOffset+Low,Low,High);
                return Math.Clamp(plane.Height(y)+detail,Low,High);
            }
            float relief=Profile.Relief(Column,y-Origin);
            if(Profile.Art.NorthEdge)
            {
                // There is no crest in the source. Follow the existing
                // wall above the visible toe, and taper the relief out
                // at the map edge and at the soil contact.
                float mask=Math.Min(1,Math.Max(0,Math.Min(y,Toe-y))/5f);
                float pitch=Math.Min(1,Axis/Toe);
                return Math.Clamp(Low+(Toe-y)*pitch+relief*mask,Low,High);
            }
            if(y<=Lip)return High+relief;
            float t=(y-Lip)/(float)(Toe-Lip);
            float nominal=1-(Axis+Profile.ToeOffset-y)/Profile.Span;
            float blend=Math.Min(1,Math.Min(y-Lip,Toe-y)/7f);
            float depth=t+Math.Clamp(nominal-t,-.06f,.06f)*blend*(2-blend);
            float z=High-(High-Low)*depth+relief;
            int v=y-Origin;
            if(Profile.Art.Lower is 516 or 519)
            {
                // A single convex end stone spans the exposed cheek and
                // the last complete column. Its toe meets the lower course.
                float u=Profile.Art.Lower==516?Column+.5f:15.5f-Column;
                float dx=(u-6)/8,dy=(v-34)/12f;
                float dome=1-dx*dx-dy*dy;
                z+=4.5f*MathF.Max(0,dome);
            }
            if(Profile.Art.Foot is >=1956 and <=1958)
                z=Shrine((Profile.Art.Foot-1956)*16+Column+.5f,v-16,z-Low)+Low;
            return Math.Clamp(z,Low,High);
        }
    }

    // The upper board lies in a shallow cut between two grass tongues.
    // The Hill-top flight starts partway into the cap, while the extended
    // flight starts on the next row. Both use the same paired 438/439 rim.
    bool StairCrown(GroundRamp ramp,out int cap)
    {
        cap=ramp.Top-(ramp.Bottom-ramp.Top==71?GroundRamp.CapInset:16)-16;
        return ramp.Bottom-ramp.Top is 71 or 80 && cap>=0 && ramp.Left>=32 && ramp.Right+32<=w &&
            Tile(ramp.Left-1,cap).StairCrown && Tile(ramp.Right,cap).StairCrown &&
            Tile(ramp.Left-1,ramp.Top).Side==-1 && Tile(ramp.Right,ramp.Top).Side==1;
    }

    static float Smooth(float t)
    {
        t=Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    // The two mirrored cap tiles leave a narrow opening for the stair.
    // Their outside yellow tips are five pixels into the second tile.
    const int CrownReach=32-5;

    // Evaluate a round Gaussian in ground coordinates. Subtract its
    // tangent at the cutoff so height AND slope meet the flat shelf.
    // The source row is world Y minus Z. Solve for Z on that ray so
    // the bowl stays circular in plan without moving a painted pixel.
    internal readonly record struct StairBowl(float Shelf,float Board,float Radius)
    {
        const float K=2.5f;
        static readonly float tail=MathF.Exp(-K);
        static readonly float scale=1/(1-(1+K)*tail);
        internal float Height(float dx,float row)
        {
            if(row>=0)return Board;
            // A level board is the south boundary of the bowl. Recover
            // its round shape north of the retaining walls.
            dx*=Smooth(-row/24f);
            float cut=Shelf-Board;
            float rr=Radius*Radius;
            if(dx*dx+(row+cut)*(row+cut)>=rr && row+cut<=0)return Shelf;
            return Solve(dx,row,-1,rr);
        }

        // The upper landing is south of a rear-facing flight. Its
        // depression is measured along the same world-space projection.
        internal float RearHeight(float dx,float row)
        {
            if(row<=0)return Board;
            if(row+Shelf-Board>=Radius)return Shelf;
            dx*=Smooth(row/24f);
            return Solve(dx,row,1,Radius*Radius);
        }

        float Solve(float dx,float row,int direction,float rr)
        {
            float cut=Shelf-Board,lo=Board,hi=Shelf;
            for(int j=0;j<17;j++)
            {
                float z=(lo+hi)*.5f;
                float dy=Math.Max(0,direction*(row+(z-Board)));
                float t=Math.Min(1,(dx*dx+dy*dy)/rr);
                float weight=(MathF.Exp(-K*t)-tail*(1+K*(1-t)))*scale;
                if(z<Shelf-cut*weight)lo=z;
                else hi=z;
            }
            return (lo+hi)*.5f;
        }
    }

    Dictionary<int,short> farmBacks=new(),farmFeet=new();
    internal bool FarmBack(int i)=>farmBacks.Count!=0 && farmBacks.ContainsKey(i);

    void FitFarmEdges(Frame frame)
    {
        if(!frame.NativeFarmCourses || frame.Profiles is not { } art)return;
        farmBacks=new();
        farmFeet=new();
        // Front-layer grass occludes the last walkable strip. The rear
        // cut sits at the world lip, a full rise beyond its projected row.
        foreach(var (left,top) in art.FarmForeground)
        for(int x=Math.Max(left,0);x<Math.Min(left+16,w);x++)
        for(int y=Math.Max(top,1);y<Math.Min(top+16,h);y++)
        {
            int i=y*w+x;
            if(IsFace(i) || IsFace(i-w) || IsRamp(i) || IsRamp(i-w) ||
                elevation[i]-elevation[i-w]<24)continue;
            short low=elevation[i-w];
            farmBacks[i]=low;
            for(int j=y;j<Math.Min(top+16,h);j++)farmFeet[j*w+x]=low;
            break;
        }

        // The paired outdoor side tiles have eleven pixels of turf and
        // three of exposed rock before the transparent fringe. The guide
        // selects the cliff and both elevations. Keep its narrow stone
        // face plumb across rows instead of projecting it as a flat cap.
        foreach(var (left,top,east) in art.FarmSides)
        {
            int dx=east?-1:1,start=east?left+15:left;
            if(left<0 || left+16>w)continue;
            for(int y=Math.Max(0,top);y<Math.Min(h,top+16);y++)
            {
                int i=y*w+start;
                int outside=(uint)(start+16*dx)<w?16:15;
                short high=elevation[i+10*dx],low=elevation[i+outside*dx];
                if(high-low<24 || high-low>64)continue;
                bool clear=true;
                for(int u=10;u<=outside;u++)
                {
                    int j=i+dx*u;
                    if(IsFace(j) || IsRamp(j) || HasCorners(j) || elevation[j]!=low && elevation[j]!=high ||
                        ProtectedSurface(j%w,y)){clear=false;break;}
                }
                if(!clear)continue;
                float Z(int u)=>high-(high-low)*Smooth((u-11)/3f);
                for(int u=11;u<16;u++)
                {
                    float a=Z(u),b=Z(u+1);
                    SetHilltopCell(start+dx*u,y,east?new(b,a,a,b):new(a,b,b,a),true);
                }
            }
        }
    }

    Dictionary<int,int> stairShoulderBacks=new();
    internal bool StairShoulderBack(int i)=>stairShoulderBacks.ContainsKey(i) &&
        (!Edited(i) && !Edited(i-w) || bandMask!=null && (bandMask[i-w]&Shelf)!=0 && !IsFace(i));

    bool FitStairApproach(GroundRamp ramp)
    {
        if(!StairCrown(ramp,out int cap))return FitShortLanding(ramp);
        const int shoulder=32;
        int left=ramp.Left-shoulder,right=ramp.Right+shoulder;
        int top=ramp.Top,mid=(ramp.Left+ramp.Right)/2;
        bool Shelf(int x,int y)=>HilltopDry(Tile(x,y)) && face[y*w+x]==0 &&
            Level(x,y)==ramp.Shelf && !Tile(x,y).Molten && Tile(x,y).NativeGrade==null;
        int first=top;
        while(first>Math.Max(0,cap-48))
        {
            int x=left;
            while(x<right && Shelf(x,first-1))x++;
            if(x!=right)break;
            first--;
        }
        if(first>cap)return FitShortLanding(ramp);

        float radius=mid-ramp.Left+CrownReach;
        if(first>0)radius=Math.Min(radius,top-first-(ramp.Shelf-ramp.High));
        var bowl=new StairBowl(ramp.Shelf,ramp.High,radius);
        float Z(int x,int y)=>bowl.Height(x-mid,y-top);

        // On the north side of the paired cap, the hollow can spread
        // into the meadow. Past the cap, lower only the stair opening.
        // The high sides keep their own vertices at the shared edges
        // so the mesh can form a drop along both cheeks and their backs.
        var north=new float[right-left+1];
        var south=new float[north.Length];
        for(int x=left;x<=right;x++)north[x-left]=Z(x,first);
        for(int y=first;y<top;y++)
        {
            for(int x=left;x<=right;x++)south[x-left]=Z(x,y+1);
            for(int x=left;x<right;x++)
            {
                bool besideStairs=x<ramp.Left || x>=ramp.Right;
                if(y>=cap && besideStairs)continue;
                int k=x-left;
                var cell=new BankCell(north[k],north[k+1],south[k+1],south[k]);
                if(cell.A!=ramp.Shelf || cell.B!=ramp.Shelf || cell.C!=ramp.Shelf || cell.D!=ramp.Shelf)
                {
                    SetHilltopCell(x,y,cell,false);
                    if(y+1==cap && besideStairs && cell.Bottom<ramp.Shelf)
                        stairShoulderBacks[(y+1)*w+x]=ramp.Shelf;
                }
            }
            (north,south)=(south,north);
        }
        return true;
    }

    // On the short Town and Forest entrances the first rocks can
    // already be rising beside the landing. End the crossfall on the
    // actual shared rock vertex instead of grading each column alone.
    const int StairShoulder=10;
    bool FitShortLanding(GroundRamp ramp)
    {
        const int reach=32;
        int top=ramp.Top,first=Math.Max(0,top-reach);
        int left=ramp.Left-StairShoulder,right=ramp.Right+StairShoulder;
        if(top<1 || left<1 || right>=w || ramp.Bottom-top is not (64 or 71) ||
            ramp.LeftFoot<=0 || ramp.RightFoot<=0)return false;
        // The east Forest foot spans Buildings and Front. MapTerrain
        // verifies both layers there, so keep its longer wall intact.
        var east=Tile(right,ramp.RightFoot);
        bool layered=ramp.RightFoot==ramp.Bottom+28 && east.CliffFoot==541 && Tile(right,top).StairCrown;
        if(Tile(left,ramp.LeftFoot).Cliff?.Art.Cap!=444 || east.Cliff?.Art.Cap!=441 && !layered)return false;
        for(int x=left-1;x<=right;x++)
        for(int y=Math.Max(0,first-1);y<top;y++)
        {
            int i=y*w+x;
            var tile=Tile(x,y);
            if(!HilltopDry(tile) || tile.Molten || tile.NativeGrade!=null || tile.CliffOpening ||
                (face[i]==0?Level(x,y)!=ramp.Shelf:y<first || !CrossGrade(i) && !GradedCourse(i)))return false;
        }
        int mid=(ramp.Left+ramp.Right)/2;
        var bowl=new StairBowl(ramp.Shelf,ramp.High,Math.Min(mid-left,reach-(ramp.Shelf-ramp.High)));
        float Z(int x,int y,bool path,bool west)
        {
            if(path)return bowl.Height(x-mid,y-top);
            int i=y*w+(west?left-1:right);
            float outer=HasCorners(i)?(west?Corners(i).B:Corners(i).A):ramp.Shelf;
            int d=west?ramp.Left-x:x-ramp.Right;
            return d==StairShoulder?outer:ramp.Shelf+(outer-ramp.Shelf)*Smooth(d/(float)StairShoulder);
        }
        for(int x=left;x<right;x++)
        {
            bool west=x<ramp.Left,path=!west && x<ramp.Right;
            for(int y=first;y<top;y++)
                SetHilltopCell(x,y,new(Z(x,y,path,west),Z(x+1,y,path,west),
                    Z(x+1,y+1,path,west),Z(x,y+1,path,west)),false);
        }
        return true;
    }

    // Match the painted stair opening before blending the surviving
    // face into the boards. A single median width leaves a flat strip
    // through the stone at each turn of the outline.
    void JoinStairCheek(SpriteProfiles art,GroundRamp ramp,int edge,int step,int foot)
    {
        // The same end stack may finish flush with the last board,
        // one tile below it, or two tiles below on a staggered bank.
        if(foot<=0 || foot+4>h || ramp.Top<1 || (uint)(edge+step*15)>=w ||
            foot-ramp.Bottom is not (-4 or 12 or 28) ||
            Tile(edge,foot).Cliff is not { } profile ||
            profile.Art.Cap!=(step<0?444:441))return;
        int top=ramp.Top,end=foot+4;
        var gaps=new int[end-top];
        int observed=0;
        for(int y=top;y<end;y++)
        {
            var tile=Tile(edge,y);
            if(!HilltopDry(tile) || tile.Molten || tile.NativeGrade!=null || tile.CliffOpening)return;
            int gap=Margin(art,edge,step,y);
            if(gap<16)observed++;
            gaps[y-top]=Math.Clamp(gap,1,6);
        }
        if(observed<gaps.Length*.8f)return;
        int width=StairShoulder;
        while(width<16 && !GradedCourse((foot-20)*w+edge+step*width))width++;
        if(width==16)return;
        int outer=edge+step*width;
        float Boundary(int y)
        {
            if(y==h)return ramp.Low;
            int i=y*w+outer;
            if(HasCorners(i))return step<0?Corners(i).B:Corners(i).A;
            if(Traced(i) || IsRamp(i))return Edges(i).Top;
            return IsFace(i)?Height(i)+.5f:Level(outer,y);
        }

        // Keep a single connected skin. Resolve the narrow turn more
        // finely than a source pixel so it can carry the side of a rock
        // without a wall across the open stair or the path at its foot.
        const int parts=8;
        int origin=end-64,high=Math.Max(ramp.Shelf,(int)MathF.Ceiling(ramp.High));
        var near=new float[parts*width+1];
        var far=new float[near.Length];
        void Row(int y,float[] vertices)
        {
            float floor=Math.Clamp(ramp.Z(y),ramp.Low,ramp.High);
            float boundary=Boundary(y);
            vertices[^1]=boundary;
            int Gap(int offset)=>gaps[Math.Clamp(y-top+offset,0,gaps.Length-1)];
            float gap=(Gap(-3)+2*Gap(-2)+3*Gap(-1)+3*Gap(0)+2*Gap(1)+Gap(2))/12f;
            int row=y-origin;
            float Front(int d)
            {
                if(d==width)return boundary;
                int u=step<0?15-d:d;
                if(profile.Columns[u] is { } slice)
                {
                    var rock=new CliffSection(origin+slice.Lip,origin+slice.Toe,high,ramp.Low,
                        foot,foot,profile,u,origin);
                    return Math.Clamp(rock.Z(y),floor,high);
                }
                if(row<48)return Math.Clamp(boundary,floor,high);
                int toe=profile.Contact[u];
                if(row>=toe)return floor+profile.Chip(u,row);
                return Math.Min(Math.Max(boundary,floor),floor+(toe-row)*1.1f);
            }
            float Rim(int d)
            {
                int i=(top-1)*w+edge+step*d;
                if(HasCorners(i))return step<0?Corners(i).C:Corners(i).D;
                return IsRamp(i)?Edges(i).Bottom:Height(i);
            }
            float a=Front(0),b=Rim(0);
            // The end rock starts flush with the cap and drops to the
            // tread where its painted face reaches the lower landing.
            float shoulder=Smooth((ramp.Bottom-8-y)/48f);
            float nearHeight=Math.Clamp(floor+(b-ramp.High)*shoulder,floor,Math.Max(floor,b));
            vertices[0]=nearHeight;
            for(int d=0;d<width;d++)
            {
                float next=Front(d+1),lip=d+1==width?Boundary(top):Rim(d+1);
                for(int j=1;j<=parts;j++)
                {
                    if(d==width-1 && j==parts)break;
                    float t=j/(float)parts;
                    float wall=a+(next-a)*t,cap=b+(lip-b)*t;
                    float k=Smooth((d+t-gap)/3.4f);
                    float height=nearHeight+(wall-nearHeight)*k;
                    // Exposed stone follows world Y and Z around the
                    // turn. Fade to the actual end rock at the front.
                    if(k>0 && k<1 && wall>nearHeight)
                    {
                        float z=high-height;
                        float relief=profile.SideRock(y+height,z);
                        height+=Math.Min(height-nearHeight,wall-height)*Math.Clamp(relief*.18f,-.32f,.32f);
                    }
                    if(y<top+6)height=cap+(height-cap)*Smooth((y-top)/6f);
                    vertices[d*parts+j]=height;
                }
                a=next;b=lip;
            }
        }
        Row(top,near);
        for(int y=top;y<end;y++)
        {
            Row(y+1,far);
            for(int d=0;d<width;d++)
            {
                int x=edge+step*d,i=y*w+x;
                int l=d*parts,r=l+parts;
                BankCell Patch(int a,int b)=>step<0?new(near[b],near[a],far[a],far[b]):
                    new(near[a],near[b],far[b],far[a]);
                var cell=Patch(l,r);
                if(cell.A==cell.B && cell.C==cell.D && cell.A==near[0] && cell.D==far[0] && y<ramp.Bottom)
                {
                    ClearHilltopJoin(i);
                    SetIncline(i,cell.A,cell.D);
                    continue;
                }
                bool approach=y<top+16 && cell.Normal.Z>.9f;
                SetHilltopCell(x,y,cell,!approach);
                if(!GradedCourse(i) || Math.Abs(cell.Normal.X)<.35f)continue;
                var detail=new BankCell[parts];
                for(int k=0;k<parts;k++)
                    detail[step<0?parts-1-k:k]=Patch(l+k,l+k+1);
                returnDetail[i]=detail;
            }
            (near,far)=(far,near);
        }
    }

    void FitCliffLibrary(SpriteProfiles art)
    {
        // Resolve contacts against the untouched level field first. A
        // previous column's shoulder must never influence the next one.
        var sections=new Dictionary<(int Bottom,int X),CliffSection>();
        for(int j=0;j<tiles.Length;j++)
        {
            if(tiles[j].Cliff is not { } profile || profile.Art.Tall)continue;
            int bottom=(j/columns+1)*16,first=j%columns*16;
            for(int u=0;u<16 && first+u<w;u++)
            {
                if(profile.Columns[u] is not { } slice)continue;
                int x=first+u,lip=bottom-64+slice.Lip,toe=bottom-64+slice.Toe;
                float axis=CliffArt.Edge(profile.Art.Foot,bottom,u+.5f);
                int end=profile.Art.Foot is 371 or 396?(int)MathF.Floor(axis):(int)MathF.Round(axis);
                int start=end-terraceRise;
                // The north atlas row is wall paint. Its first texel
                // cannot be used as the top of a new terrace.
                if(profile.Art.NorthEdge)
                {
                    if(bottom!=48 || start>0)continue;
                    lip=start;
                }
                int from=Math.Min(lip,start),to=Math.Max(end,toe);
                if(to>=h)continue;
                int low=Level(x,to);
                int high;
                if(from<1)
                {
                    // The capture can cut through the rock or just
                    // through its cap. Those are two views of the same
                    // course if the first row agrees with its landing.
                    high=low+terraceRise;
                    if(end<=0)continue;
                    if(start>0)
                    {
                        if(IsFace(x) || Level(x,0)!=high)continue;
                    }
                    else if(!IsFace(x) || Level(x,0)!=low+end-1)continue;
                    from=0;
                }
                else high=Level(x,from-1);
                if(high-low!=terraceRise)continue;
                bool clear=true;
                for(int y=from;y<to;y++)
                {
                    int i=y*w+x;
                    var tile=Tile(x,y);
                    if(tile.Water && art.CliffCapToe(i)!=end || tile.Deck || tile.Molten || tile.SurfaceZ.HasValue ||
                        tile.Material.HasValue || tile.CliffOpening || tile.NativeGrade!=null ||
                        HasCorners(i) || Traced(i) || IsRamp(i) ||
                        IsFace(i)!=(y>=start && y<end)){clear=false;break;}
                }
                if(!clear)continue;
                sections[(bottom,x)]=new(lip,toe,high,low,axis,end,profile,u,bottom-64);
            }
        }
        BuildRockFaces(sections,capArt:art);
    }

    // The outlines identify the low and high regions. A complete native
    // course between them supplies the full surface, including the turf
    // above the drawn line and fragments below the drawn base.
    internal int FittedRockColumns {get;private set;}
    void FitDrawnRocks(List<CliffBand> bands,SpriteProfiles? art,bool bounded=false)
    {
        if(editedGround==null || bandMask==null)return;
        var sections=new Dictionary<(int Bottom,int X),CliffSection>();
        IEnumerable<(int Left,int Bottom,CliffProfile Profile)> Stamps()
        {
            for(int j=0;j<tiles.Length;j++)
                if(tiles[j].Cliff is { } profile)yield return (j%columns*16,(j/columns+1)*16,profile);
            if(art!=null)
                foreach(var stamp in art.CliffsOutsideCrop)yield return stamp;
        }
        foreach(var (first,bottom,profile) in Stamps())
        {
            for(int u=0;u<16;u++)
            {
                if(profile.Columns[u] is not { } slice)continue;
                int x=first+u,col=x+editedArea.X;
                if(x< -2 || x>=w+2)continue;
                int lip=bottom-64+slice.Lip-(profile.Art.Tall?64:0),toe=bottom-64+slice.Toe;
                int mid=(lip+toe)/2;
                // Both columns of the sewer cheek can enter through the
                // top of a crop. Check the visible contact, then fit the
                // full authored band at its original midpoint.
                int j=(bottom/16-1)*columns+first/16;
                bool outside=(uint)x>=w;
                bool sewerCheek=profile.Art.Foot==523 || profile.Art.Foot==544 &&
                    !outside && first>0 && j<tiles.Length && tiles[j-1].Cliff?.Art.Foot==523;
                int sample=bottom>h && lip<h?Math.Min(mid,h-1):mid;
                if(sewerCheek && toe>0)sample=Math.Max(0,sample);
                if((uint)sample>=h || !outside && (!Edited(sample*w+x) || (bandMask[sample*w+x]&Projected)==0))continue;
                foreach(var band in bands)
                {
                    if(band.GradeFoot || col<band.Left || col>=band.Right || band.Open(col,mid+editedArea.Y))continue;
                    int start=(int)MathF.Floor(band.Top(col))-editedArea.Y;
                    int end=band.BaseRow(col)-editedArea.Y;
                    if(start>=mid || end<=mid || Math.Abs(start-lip)>24 || Math.Abs(end-toe)>24 ||
                        profile.Art.Tall!=(band.Rise(col)>80))continue;
                    float axis=CliffArt.Edge(profile.Art.Foot,bottom,u+.5f);
                    // A stroke selects a stamp. Its endpoints can enlarge
                    // the strip to clear, but never trim the stone itself.
                    int last=Math.Max(end,bottom);
                    sections[(bottom,x)]=new(lip,toe,band.Floor+band.Rise(col),band.Floor,
                        axis,last,profile,u,bottom-64){DrawnTop=Math.Min(start,lip)};
                    break;
                }
            }
        }
        FittedRockColumns=sections.Keys.Count(key=>(uint)key.X<w);
        if(FittedRockColumns>0)
        {
            BuildRockFaces(sections,bounded);
            // A transparent nick higher in 516/519 can break the vertical
            // scan. Extend the neighbouring round stone only into painted
            // face cells already enclosed by the artist's edge.
            foreach(var ((_,x),rock) in sections)
            {
                if(rock.Profile.Art.Lower is not (516 or 519))continue;
                int dir=rock.Profile.Art.Lower==516?-1:1;
                if((uint)x>=w || (uint)(rock.Column+dir)>=16 ||
                    rock.Profile.Columns[rock.Column+dir]!=null)continue;
                for(int y=Math.Max(0,rock.Origin+22);y<Math.Min(h,rock.Origin+49);y++)
                {
                    int source=y*w+x;
                    if((bandMask[source]&Sculpted)==0 || !IsFace(source))continue;
                    var edge=Corners(source);
                    for(int k=1;k<=5 && (uint)(rock.Column+dir*k)<16;k++)
                    {
                        int u=x+dir*k,i=y*w+u;
                        if((uint)u>=w || (bandMask[i]&(Projected|Sculpted|Passage|Walkway))!=Projected ||
                            !IsFace(i) || ProtectedSurface(u,y))break;
                        var prior=HasCorners(i)?Corners(i):new BankCell(Height(i),Height(i),Height(i),Height(i));
                        float Round(float z,int row,float original)
                        {
                            float t=Smooth(Math.Min(row-rock.Origin-22,49+rock.Origin-row)/7f);
                            return original+t*(MathF.Max(rock.Low,z-.23f*(2*k-1))-original);
                        }
                        float a=dir<0?edge.A:edge.B,b=dir<0?edge.D:edge.C;
                        var cell=dir<0?new BankCell(Round(a,y,prior.A),a,b,Round(b,y+1,prior.D)):
                            new BankCell(a,Round(a,y,prior.B),Round(b,y+1,prior.C),b);
                        SetHilltopCell(u,y,cell,true);
                        bandMask[i]|=Sculpted;
                        edge=cell;
                    }
                }
            }
        }
        // The authored Forest courses also meet when a narrow crop
        // contains only their guide surfaces, with no relief stamps.
        if(bounded || FittedRockColumns>0)WeldDrawnRocks();
    }

    // At a missing or cropped stack (a cave jamb, for example), the
    // planar infill must meet the rock at the very same vertex. Keep
    // separate vertices on opposite sides of a deliberate hard edge.
    void WeldDrawnRocks()
    {
        bool Face(int i)=>(bandMask![i]&(Projected|Passage|Walkway))==Projected && !IsRamp(i);
        BankCell Read(int i)
        {
            if(HasCorners(i))return Corners(i);
            float z=Height(i);
            return new(z,z,z,z);
        }
        void Weld(int x,int y)
        {
            int i=y*w+x;
            bool nw=y>0 && x>0 && Face(i-w-1),ne=y>0 && x<w && Face(i-w);
            bool sw=y<h && x>0 && Face(i-1),se=y<h && x<w && Face(i);
            var a=nw?Read(i-w-1):default;
            var b=ne?Read(i-w):default;
            var c=sw?Read(i-1):default;
            var d=se?Read(i):default;
            float sum=0,stone=0;
            int count=0,fitted=0;
            void Add(int index,float z)
            {
                if((bandMask![index]&Sculpted)!=0){stone+=z;fitted++;}
                sum+=z;
                count++;
            }
            if(nw)Add(i-w-1,a.C);
            if(ne)Add(i-w,b.D);
            if(sw)Add(i-1,c.B);
            if(se)Add(i,d.A);
            float z=fitted>0?stone/fitted:sum/count;
            if(nw && a.C!=z)SetHilltopCell(x-1,y-1,a with {C=z},IsFace(i-w-1));
            if(ne && b.D!=z)SetHilltopCell(x,y-1,b with {D=z},IsFace(i-w));
            if(sw && c.B!=z)SetHilltopCell(x-1,y,c with {B=z},IsFace(i-1));
            if(se && d.A!=z)SetHilltopCell(x,y,d with {A=z},IsFace(i));
        }
        for(int y=0;y<h;y++)
        for(int x=editedLeft;x<editedRight;x++)
        {
            int i=y*w+x;
            if(!Face(i))continue;
            var a=Read(i);
            if(x>0 && Face(i-1))
            {
                var b=Read(i-1);
                if(a.A!=b.B)Weld(x,y);
                if(a.D!=b.C)Weld(x,y+1);
            }
            if(y>0 && Face(i-w))
            {
                var b=Read(i-w);
                if(a.A!=b.D)Weld(x,y);
                if(a.B!=b.C)Weld(x+1,y);
            }
        }
    }

    void BuildRockFaces(Dictionary<(int Bottom,int X),CliffSection> sections,bool bounded=false,SpriteProfiles? capArt=null)
    {
        foreach(var (key,current) in sections)
        {
            int x=key.X;
            if((uint)x>=w)continue;
            CliffSection Neighbor(CliffSection from,int col,int step)
            {
                for(int r=-1;r<=1;r++)
                    if(sections.TryGetValue((from.Origin+64+r*16,col+step),out var next) &&
                        next.Low==from.Low && Math.Abs(next.Axis-from.Axis)<=1.01f)return next;
                return from;
            }
            var west=Neighbor(current,x,-1);
            var east=Neighbor(current,x,1);
            var left=west.Column==current.Column?west:Neighbor(west,x-1,-1);
            var right=east.Column==current.Column?east:Neighbor(east,x+1,1);
            int firstLip=Math.Min(current.Lip,Math.Min(west.Lip,east.Lip));
            int a=Math.Max(0,Math.Min(current.DrawnTop??(current.FootRow-terraceRise),firstLip-5));
            int b=Math.Max(current.FootRow,Math.Max(current.Toe,Math.Max(west.Toe,east.Toe)));
            if(current.Profile.HasChips || west.Profile.HasChips || east.Profile.HasChips)
                b=Math.Min(h,Math.Max(b,current.Origin+64));
            b=Math.Min(h,Math.Max(b,Math.Max(left.Toe,right.Toe)));
            // Filter across atlas boundaries using the same four
            // samples on both sides. Preserve turf tips and loose chips.
            (float L,float R) Row(int y)
            {
                float p=current.Z(y),q=west.Z(y),r=east.Z(y);
                float Corner(CliffSection adjacent,float near,float other,CliffSection far)
                {
                    if(y<Math.Min(current.Lip,adjacent.Lip))return (p+near)*.5f;
                    float pair=Math.Min(current.High,p)+Math.Min(current.High,near);
                    if(y>=Math.Min(current.Toe,adjacent.Toe) || adjacent.Column==current.Column)
                        return pair*.5f;
                    return (3*pair+(Math.Min(current.High,other)+Math.Min(current.High,far.Z(y))))*.125f;
                }
                return (Corner(west,q,r,left),Corner(east,r,q,right));
            }
            var next=Row(a);
            for(int y=a;y<b;y++)
            {
                var top=next;
                next=Row(y+1);
                int i=y*w+x;
                var tile=Tile(x,y);
                if(!HilltopDry(tile) && capArt?.CliffCapToe(i)!=current.FootRow ||
                    tile.Molten || tile.NativeGrade!=null || tile.CliffOpening || IsRamp(i))continue;
                var cell=new BankCell(top.L,top.R,next.R,next.L);
                if(current.DrawnTop.HasValue)
                {
                    // Do not fill a path through a wall or turn an edge
                    // between adjoining regions into additional rock.
                    if((bandMask![i]&(Passage|Walkway|RiverCrossing))!=0 || ProtectedSurface(x,y) ||
                        CoastAt(x,y)!=null || tile.Material is not (null or Kind.Ridge))continue;
                    if(bounded && (bandMask[i]&Projected)==0 &&
                        ((bandMask[i]&Shelf)==0 || Height(i)!=(y<current.Lip?current.High:current.Low)))continue;
                    if(!IsFace(i) && Height(i)!=current.Low && Height(i)!=current.High)continue;
                    if(!Edited(i))
                    {
                        if(y<firstLip || y>=current.Toe && !current.Profile.HasChips)continue;
                        editedGround![i]=true;
                    }
                    SetHilltopCell(x,y,cell,y>=firstLip && cell.Center<current.High);
                    bandMask[i]=(byte)((bandMask[i]&~Shelf)|Projected|Sculpted);
                    int v=(int)MathF.Floor(y+.5f+cell.Center);
                    if((uint)v<h)bandMask[v*w+x]|=Plan;
                    continue;
                }
                if(HasCorners(i) || Traced(i) || IsFace(i) &&
                    (y<current.FootRow-terraceRise || y>=current.FootRow))continue;
                if(y<firstLip || cell.Center>=current.High)
                {
                    if(cell.A!=current.High || cell.B!=current.High || cell.C!=current.High || cell.D!=current.High)
                        SetHilltopCell(x,y,cell,false);
                    else if(IsFace(i))SetRockCourseCell(i,cell);
                }
                else SetRockCourseCell(i,cell);
            }
        }
    }
}
