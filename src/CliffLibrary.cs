namespace StardewPBR;

// A course is the vertical sequence on Buildings, in drawing order. Keep
// the extra half of a bend or stair cap with the four tiles below it.
internal readonly record struct CliffArt(int Crest,int Upper,int Lower,int Foot,int Cap=-1)
{
    internal int At(int above)=>above switch {0=>Foot,1=>Lower,2=>Upper,3=>Crest,4=>Cap,_=>-1};

    // Many maps replace one piece with a cracked or grass-covered variant.
    // Only the full, same-sheet silhouette qualifies for a shared profile.
    internal bool Known=>Foot switch {
        541=>Crest is 466 or 445 && Upper==491 && Lower==516,
        542=>Crest is 467 or 468 or 446 or 290 or 295 && Upper is 492 or 447 && Lower is 517 or 448,
        543=>Crest is 467 or 468 or 446 or 290 or 295 && Upper is 493 or 447 && Lower==518,
        544=>Crest==469 && Upper==494 && Lower==519,
        442=>Crest==367 && Upper==392 && Lower==417 && Cap==342,
        443=>Crest==368 && Upper==393 && Lower is 418 or 448,
        539=>Crest==464 && (Upper,Lower) is (489,514) or (493,518),
        540=>Crest==465 && Upper==490 && Lower==515 && Cap==440,
        371 or 396=>Crest==296 && Upper==321 && Lower==346,
        365 or 370=>Crest==Foot-75 && Upper==Foot-50 && Lower==Foot-25,
        _=>false
    };

    internal static CliffArt? Match(int foot,Func<int,int> above)
    {
        if(foot==0)return null;
        int cap=foot switch {442=>342,540=>440,541=>441,544=>444,_=>-1};
        var art=new CliffArt(above(3),above(2),above(1),foot,cap>=0 && above(4)==cap?cap:-1);
        return art.Known?art:null;
    }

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

    internal CliffProfile(CliffArt art,Func<int,int,int,uint> texel,HashSet<uint>? turf=null)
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
                if(ink>>24<128)continue;
                int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
                mask.Stone(u,row,(byte)Math.Max(1,(r+2*g+b)/4),
                    g>r+45 && g>b+8 || turf?.Contains(ink)==true);
            }
        }
        for(int u=0;u<16;u++)
        {
            int foot=(int)MathF.Round(CliffArt.Edge(art.Foot,80,u+.5f));
            int mid=foot-30;
            if(mask.Sample(u,mid)==0)continue;
            int a=mid,b=mid+1;
            while(a>0 && mask.Sample(u,a-1)!=0)a--;
            while(b<80 && mask.Sample(u,b)!=0)b++;
            // Chips below the continuous stone are loose paint on the floor.
            // Only connected grass on the top surface can change the crest.
            int lip=mask.Lip(u,a,Math.Min(b,a+15),a);
            if(b-lip<32 || Math.Abs(b-foot)>16)continue;
            Columns[u]=new Slice(lip-16,b-16);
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
            Span=length/valid;
            ToeOffset=offset/valid;
        }
        Sculpt(mask);
    }

    void Sculpt(SpriteProfiles mask)
    {
        // Subtract broad local tone so the baked fade toward the base
        // cannot tilt the whole wall. Each bright rock projects forward
        // from its dark joints. Never filter grass or sky into the stone.
        var tone=new int[17*81];
        var count=new int[17*81];
        for(int y=0;y<80;y++)
        for(int x=0;x<16;x++)
        {
            int i=(y+1)*17+x+1;
            bool stone=Columns[x] is { } c && y>=c.Lip+16 && y<c.Toe+16 && !mask.Turf(x,y);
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
        for(int x=0;x<16;x++)
        {
            if(Columns[x] is not { } slice)continue;
            int lip=slice.Lip+16,toe=slice.Toe+16;
            // A short raised tuft follows each painted blade. Keep the
            // walking plane and its junction with the rock exactly flat.
            for(int y=lip-1;y>=Math.Max(lip-4,1) && mask.Turf(x,y);y--)
            {
                float height=.45f+mask.Sample(x,y)/255f;
                relief[y*16+x]=height*(1-(lip-y-1)*.25f);
            }
            for(int y=lip+1;y<toe;y++)
            {
                float shape=Mean(x,y,2)-Mean(x,y,7);
                float accent=Mean(x,y,1)-Mean(x,y,2);
                float depth=Math.Clamp(.065f*shape+.027f*accent,-1.65f,1.85f);
                float edge=Math.Min(1,Math.Min(y-lip,toe-y)*.2f);
                relief[y*16+x]=depth*edge;
            }
        }
        // Broad horizontal bands in the paint are lighting, not
        // terraces. Keep each stone's shape relative to its neighbours.
        for(int y=1;y<80;y++)
        {
            float sum=0;
            int n=0;
            for(int x=0;x<16;x++)
                if(Columns[x] is { } c && y>c.Lip+16 && y<c.Toe+16)
                {
                    sum+=relief[y*16+x];
                    n++;
                }
            if(n<8)continue;
            for(int x=0;x<16;x++)
                if(Columns[x] is { } c && y>c.Lip+16 && y<c.Toe+16)
                    relief[y*16+x]-=sum/n;
        }
        for(int x=0;x<16;x++)
        {
            if(Columns[x] is not { } slice)continue;
            int lip=slice.Lip+16,toe=slice.Toe+16;
            // Limit local curvature in both directions. A dark joint
            // between bright stones must never turn the wall upside down.
            for(int y=lip+1;y<toe;y++)Limit(y,y-1);
            for(int y=toe-1;y>lip;y--)Limit(y,y+1);
            void Limit(int y,int near)
            {
                int i=y*16+x;
                float center=relief[near*16+x];
                relief[i]=Math.Clamp(relief[i],center-.46f,center+.46f);
            }
        }
    }
}

internal sealed partial class Terrain
{
    // One continuous grade from the painted lip to the painted toe.
    // Ease each endpoint's small deviation toward the shared course
    // line, so no pixel of the grass outline extrudes down the wall.
    readonly record struct CliffSection(int Lip,int Toe,int High,int Low,float Axis,int FootRow,
        CliffProfile Profile,int Column,int Origin)
    {
        internal float Z(int y)
        {
            if(y>=Toe)return Low;
            float relief=Profile.Relief(Column,y-Origin);
            if(y<=Lip)return High+relief;
            float t=(y-Lip)/(float)(Toe-Lip);
            float nominal=1-(Axis+Profile.ToeOffset-y)/Profile.Span;
            float blend=4*t*(1-t);
            float depth=t+Math.Clamp(nominal-t,-.06f,.06f)*blend*blend;
            return Math.Clamp(High-(High-Low)*depth+relief,Low,High);
        }
    }

    // Join a complete pair of painted end caps to the treads. Work from
    // the final landed incline and the surviving outer stone boundary.
    // A new vertical plane at every nick in the opening makes fins.
    void JoinStairCheek(SpriteProfiles art,GroundRamp ramp,int edge,int step,int foot)
    {
        if(foot!=ramp.Bottom+12 || foot+4>h || (uint)(edge+step*15)>=w ||
            Tile(edge,foot).Cliff?.Art.Cap is not (441 or 444) ||
            Tile(edge,ramp.Top).Side!=step)return;
        int top=ramp.Top,end=foot+4;
        var gaps=new List<int>();
        for(int y=top;y<end;y++)
        {
            var tile=Tile(edge,y);
            if(!HilltopDry(tile) || tile.Molten || tile.NativeGrade!=null || tile.CliffOpening)return;
            int gap=Margin(art,edge,step,y);
            if(gap<16)gaps.Add(gap);
        }
        if(gaps.Count<(end-top)*.8f)return;
        gaps.Sort();
        int tread=Math.Clamp(gaps[gaps.Count/2],1,5);
        int width=tread+5;
        // The right stack has a deeper notch across the lower stones.
        // Start the join on the first intact column beyond that notch.
        while(width<16 && !GradedCourse((foot-20)*w+edge+step*width))width++;
        if(width==16)return;
        int outer=edge+step*width;
        float Boundary(int y)
        {
            int i=y*w+outer;
            if(HasCorners(i))return step<0?Corners(i).B:Corners(i).A;
            if(Traced(i) || IsRamp(i))return Edges(i).Top;
            return IsFace(i)?Height(i)+.5f:Level(outer,y);
        }
        float ceiling=Math.Max(ramp.High,Level(outer,top-1));
        float Z(int d,int y)
        {
            float floor=Math.Clamp(ramp.Z(y),ramp.Low,ramp.High);
            if(d==0 || y==end)return floor;
            if(d==width)return Boundary(y);
            float wall=Math.Min(ceiling,Boundary(y));
            float u=Math.Clamp((d-tread)/5f,0,1);
            // At the cap follow the refitted landing's own vertices.
            int above=(top-1)*w+edge+step*d;
            if(y<top+8 && HasCorners(above))
            {
                float landing=step<0?Corners(above).C:Corners(above).D;
                float offset=landing-(ramp.High+(Boundary(top)-ramp.High)*u);
                return floor+(wall-floor)*u+offset*(1-(y-top)/8f);
            }
            return floor+(wall-floor)*u;
        }
        for(int y=top;y<end;y++)
        for(int d=0;d<width;d++)
        {
            int x=edge+step*d,i=y*w+x;
            float a=Z(d,y),b=Z(d+1,y),c=Z(d+1,y+1),bottom=Z(d,y+1);
            bool board=d<tread && y<ramp.Bottom;
            if(board && a==b && c==bottom)SetIncline(i,a,bottom);
            else SetHilltopCell(x,y,step<0?new(b,a,bottom,c):new(a,b,c,bottom),!board);
        }
    }

    void FitCliffLibrary()
    {
        // Resolve contacts against the untouched level field first. A
        // previous column's shoulder must never influence the next one.
        var sections=new Dictionary<int,CliffSection>();
        for(int j=0;j<tiles.Length;j++)
        {
            if(tiles[j].Cliff is not { } profile)continue;
            int bottom=(j/columns+1)*16,first=j%columns*16;
            for(int u=0;u<16 && first+u<w;u++)
            {
                if(profile.Columns[u] is not { } slice)continue;
                int x=first+u,lip=bottom-64+slice.Lip,toe=bottom-64+slice.Toe;
                float axis=CliffArt.Edge(profile.Art.Foot,bottom,u+.5f);
                int end=profile.Art.Foot is 371 or 396?(int)MathF.Floor(axis):(int)MathF.Round(axis);
                int start=end-terraceRise;
                int from=Math.Min(lip,start),to=Math.Max(end,toe);
                if(from<1 || to>=h)continue;
                int low=Level(x,to),high=Level(x,from-1);
                if(high-low!=terraceRise)continue;
                bool clear=true;
                for(int y=from;y<to;y++)
                {
                    int i=y*w+x;
                    var tile=Tile(x,y);
                    if(tile.Water || tile.Deck || tile.Molten || tile.SurfaceZ.HasValue || tile.Material.HasValue ||
                        tile.CliffOpening || tile.NativeGrade!=null || HasCorners(i) || Traced(i) || IsRamp(i) ||
                        IsFace(i)!=(y>=start && y<end)){clear=false;break;}
                }
                if(!clear)continue;
                sections[bottom*w+x]=new(lip,toe,high,low,axis,end,profile,u,bottom-64);
            }
        }
        foreach(var (key,current) in sections)
        {
            int x=key%w;
            CliffSection Neighbor(int step)
            {
                if((uint)(x+step)>=w)return current;
                for(int r=-1;r<=1;r++)
                    if(sections.TryGetValue(key+step+r*16*w,out var next) &&
                        next.Low==current.Low && Math.Abs(next.Axis-current.Axis)<=1.01f)return next;
                return current;
            }
            var west=Neighbor(-1);
            var east=Neighbor(1);
            int firstLip=Math.Min(current.Lip,Math.Min(west.Lip,east.Lip));
            int a=Math.Max(0,Math.Min(current.FootRow-terraceRise,firstLip-5));
            int b=Math.Max(current.FootRow,Math.Max(current.Toe,Math.Max(west.Toe,east.Toe)));
            for(int y=a;y<b;y++)
            {
                int i=y*w+x;
                var tile=Tile(x,y);
                if(!HilltopDry(tile) || tile.Molten || tile.NativeGrade!=null || tile.CliffOpening ||
                    IsRamp(i) || HasCorners(i) || Traced(i) || IsFace(i) &&
                    (y<current.FootRow-terraceRise || y>=current.FootRow))continue;
                float Corner(float z,CliffSection neighbor,int row)
                {
                    float adjacent=neighbor.Z(row);
                    // A blade beside an earlier drop belongs on top. Its
                    // height must never lift the stone below that corner.
                    if(neighbor.Column==current.Column || row>=current.Lip || row>=neighbor.Lip)
                        return (Math.Min(current.High,z)+Math.Min(current.High,adjacent))*.5f;
                    return (z+adjacent)*.5f;
                }
                float p=current.Z(y),q=current.Z(y+1);
                var cell=new BankCell(Corner(p,west,y),Corner(p,east,y),
                    Corner(q,east,y+1),Corner(q,west,y+1));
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
