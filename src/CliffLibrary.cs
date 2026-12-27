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

    internal CliffProfile(CliffArt art,Func<int,int,int,uint> texel)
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
                mask.Stone(u,row,1,g>r+45 && g>b+8);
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
    }
}

internal sealed partial class Terrain
{
    // Keep the flat face continuous through the whole course, even when
    // a short landing rise leaves extra horizontal depth to absorb. Blend
    // that depth at the two shoulders. Both landings stay at their datum.
    readonly record struct CliffSection(int Lip,int Toe,int High,int Low,float Plane,int FootRow)
    {
        public float Z(int y)
        {
            if(y<=Lip)return High;
            if(y>=Toe)return Low;
            float above=Plane-Lip-High,below=Toe+Low-Plane;
            float shoulder=Lip+Math.Max(8,MathF.Ceiling(above)+6);
            float heel=Toe-Math.Max(7,MathF.Ceiling(below)+4);
            if(heel<=shoulder)return Low+(High-Low)*((Toe-y)/(float)(Toe-Lip));
            if(y<=Lip+2)return High-(y-Lip);
            if(y<shoulder)return Plane-y-above*((shoulder-y)/(shoulder-Lip-2));
            if(y>heel)return Plane-y+below*((y-heel)/(Toe-heel));
            return Plane-y;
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
                sections[bottom*w+x]=new(lip,toe,high,low,axis+low-(WalkLevels.Rise-terraceRise)*.5f,end);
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
                        next.Low==current.Low && Math.Abs(next.Plane-current.Plane)<=1.01f)return next;
                return current;
            }
            var west=Neighbor(-1);
            var east=Neighbor(1);
            int a=Math.Min(current.FootRow-terraceRise,Math.Min(current.Lip,Math.Min(west.Lip,east.Lip)));
            int b=Math.Max(current.FootRow,Math.Max(current.Toe,Math.Max(west.Toe,east.Toe)));
            for(int y=a;y<b;y++)
            {
                int i=y*w+x;
                var tile=Tile(x,y);
                if(!HilltopDry(tile) || tile.Molten || tile.NativeGrade!=null || tile.CliffOpening ||
                    IsRamp(i) || HasCorners(i) || Traced(i) || IsFace(i) &&
                    (y<current.FootRow-terraceRise || y>=current.FootRow))continue;
                float p=current.Z(y),q=current.Z(y+1);
                var cell=new BankCell((p+west.Z(y))*.5f,(p+east.Z(y))*.5f,
                    (q+east.Z(y+1))*.5f,(q+west.Z(y+1))*.5f);
                SetRockCourseCell(i,cell);
            }
        }
    }
}
