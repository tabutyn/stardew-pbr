namespace StardewPBR;

internal sealed partial class Terrain
{
    // The east flight on Hill-top Farm has a low stair landing between
    // taller rock courses. Use the stair landings as datums and carry
    // the painted wall through the adjoining diagonal and straight runs.
    void FitHilltopStairCliff(SpriteProfiles art,MapWindow area,GroundRamp ramp)
    {
        if(ramp.Left+area.X!=63*16 || ramp.Right-ramp.Left!=32 ||
            ramp.Bottom+area.Y!=26*16 || ramp.LeftFoot!=ramp.RightFoot ||
            ramp.RightFoot!=ramp.Bottom+12)return;

        // The shared stair fit owns both end stacks, including narrow
        // columns which cannot by themselves span the entire wall.
        bool shared=StairCrown(ramp,out _) &&
            Tile(ramp.Left-1,ramp.LeftFoot).Cliff?.Art.Cap==444 &&
            Tile(ramp.Right,ramp.RightFoot).Cliff?.Art.Cap==441;
        int foot=ramp.RightFoot;
        if(ramp.Left>=32 && Tile(ramp.Left-32,foot).CliffFoot==543 &&
           Tile(ramp.Left-1,foot).CliffFoot==544)
            for(int x=ramp.Left-32;x<ramp.Left;x++)
                FitStairColumn(x,foot,64);

        if(ramp.Right+32>w || Tile(ramp.Right,foot).CliffFoot!=541 ||
           Tile(ramp.Right+31,foot).CliffFoot!=542)return;
        int right=Math.Min(w,78*16-area.X);
        int shoulderRow=20*16-area.Y;
        bool joined=shoulderRow>=16 && Tile(ramp.Right,shoulderRow).HilltopShoulder;
        int firstJoined=ramp.Right+16;
        var course=joined?new HilltopCourse?[right-firstJoined]:Array.Empty<HilltopCourse?>();
        for(int x=ramp.Right;x<right;x++)
        {
            int toe=foot;
            if(x>=ramp.Right+32)
            {
                int end=foot+4;
                int tile=Tile(x,foot).CliffFoot;
                if(tile==0)
                {
                    end-=16;
                    tile=Tile(x,foot-16).CliffFoot;
                }
                if(tile is not (366 or 442 or 443 or >=541 and <=544))break;
                toe=(int)MathF.Round(FootY(tile,end,x%16+.5f));
            }
            int blend=Math.Clamp(1238-(x+area.X),28,64);
            if(TryStairColumn(x,toe,blend,joined && x>=firstJoined,out var fit))
            {
                if(joined && x>=firstJoined)course[x-firstJoined]=fit;
                else FitHilltopCourse(x,fit.Start,fit.Rim,fit.Toe,fit.End,fit.High,fit.Low);
            }
        }
        if(joined)
        {
            JoinHilltopCourse(firstJoined,course);
            // A complete crown is fitted across both sides after the
            // calibrated treads have established the actual entry height.
            if(!shared)FitHilltopShoulder(art,ramp.Right,shoulderRow,ramp.Shelf);
        }

        void FitStairColumn(int x,int expectedToe,int blend)
        {
            if(TryStairColumn(x,expectedToe,blend,false,out var fit))
                FitHilltopCourse(x,fit.Start,fit.Rim,fit.Toe,fit.End,fit.High,fit.Low);
        }

        bool TryStairColumn(int x,int expectedToe,int blend,bool paintedCrest,out HilltopCourse fit)
        {
            fit=default;
            if(shared && x>=ramp.Left-16 && x<ramp.Right+16 ||
                GradedCourse((expectedToe-18)*w+x))return false;
            if(!StairCliffProfile(art,x,ramp.Top,expectedToe,out int rim,out int toe,paintedCrest))return false;
            int start=rim;
            while(start>Math.Max(1,rim-blend) && HilltopDry(Tile(x,start-1)) &&
                  (start-1>=ramp.Top+12 || !IsFace((start-1)*w+x)) && !HasCorners((start-1)*w+x))
                start--;
            if(rim-start<24)return false;
            float high=Height((start-1)*w+x);
            if(x+area.X>=77*16)
            {
                // The side return behind the fence sits on the same
                // upper shelf as the neighboring unobstructed tile.
                int contact=ramp.Top-40;
                if(contact>=1 && x>=16)
                {
                    high=Level(x-16,contact);
                    for(int row=contact;row<start && HilltopDry(Tile(x,row));row++)
                        SetHilltopFlat(x,row,(int)high);
                }
            }
            int end=Math.Min(h,Math.Max(foot+4,toe));
            for(int y=start;y<end;y++)
                if(!HilltopDry(Tile(x,y)))return false;
            fit=new(start,rim,toe,end,high,ramp.Low);
            return true;
        }
    }

    bool HilltopShelfReturn(MapWindow area,int x,int y,int foot)
    {
        if(foot!=366 || x<16)return false;
        int column=(x+area.X)/16,row=(y+area.Y)/16;
        // These are lateral returns at the two ends of the orchard
        // side. Their neighboring foot is the actual change of level.
        if(column==56 && row==4 && y+80<h)
            return Tile(x-16,y).CliffFoot==365 && Tile(x,y+80).CliffFoot==541;
        return column==77 && row==25 && Tile(x-16,y).CliffFoot==543;
    }

    void FitHilltopNorthShelf(SpriteProfiles art,MapWindow area)
    {
        int left=56*16-area.X,upperFoot=5*16-1-area.Y,foot=10*16-4-area.Y;
        if(left<16 || left+16>w || upperFoot<1 || foot+16>=h ||
           Tile(left,upperFoot).CliffFoot!=366 || !HilltopShelfReturn(area,left,upperFoot,366))return;
        for(int x=left;x<left+16;x++)
        {
            int low=Level(x,foot+12);
            if(low!=terraceRise ||
               !StairCliffProfile(art,x,upperFoot+1,foot,out int rim,out int toe))continue;
            // The apparent upper step is lateral trim. Carry the flat
            // shelf to the real rim and only fit the lower rock course.
            int start=Math.Max(upperFoot-8,rim-24);
            FitHilltopCourse(x,start,rim,toe,foot+4,2*low,low);
        }
    }

    void FitHilltopEastShelf(SpriteProfiles art,MapWindow area)
    {
        int left=78*16-area.X,top=8*16-area.Y,foot=16*16-4-area.Y;
        if(left<16 || left+32>w || top<1 || foot+16>=h ||
           Tile(left,foot).CliffFoot!=541 || Tile(left+16,foot).CliffFoot!=542 ||
           Tile(left,top+16).CliffFoot!=366 || Tile(left-1,top+16).CliffFoot!=365)return;
        for(int x=left;x<left+32;x++)
        {
            int low=Level(x,foot+12);
            if(low!=terraceRise ||
                !StairCliffProfile(art,x,top+48,foot,out int rim,out int toe))continue;
            // Continue the high shelf across the grass next to the
            // return. Only the front painted course drops to the path.
            int start=Math.Max(top+44,rim-24);
            bool clear=true;
            for(int y=top;y<start && clear;y++)
                clear=HilltopDry(Tile(x,y));
            if(!clear)continue;
            for(int y=top;y<start;y++)SetHilltopFlat(x,y,2*low);
            FitHilltopCourse(x,start,rim,toe,foot+8,2*low,low);
        }
    }

    static bool HilltopDry(TileInfo tile)=>tile is {Water:false,Deck:false,SurfaceZ:null,Material:null};

    void ClearHilltopJoin(int i)
    {
        // A cap belongs to the course that published it. A later fit cannot
        // leave that height behind for the grass pass to resurrect.
        rockCaps.Remove(i);
        returnDetail.Remove(i);
        crossSlope.Remove(i);
        crossGrades.Remove(i);
        gradedCourses.Remove(i);
    }

    void SetHilltopFlat(int x,int y,int height)
    {
        int i=y*w+x;
        ClearHilltopJoin(i);
        traced.Remove(i);
        elevation[i]=(short)height;
        face[i]=0;
    }

    void FitHilltopCourse(int x,int start,int rim,int toe,int end,float high,int low)
    {
        if(start<1 || start>=rim || toe>end || toe<rim+12)return;
        for(int y=start;y<end;y++)
            if(!HilltopDry(Tile(x,y)))return;

        int plane=toe+low;
        int crest=plane-rim;
        for(int y=start;y<rim;y++)
        {
            float a=high+(crest-high)*((y-start)/(float)(rim-start));
            float b=high+(crest-high)*((y+1-start)/(float)(rim-start));
            int i=y*w+x;
            ClearHilltopJoin(i);
            SetIncline(i,a,b);
        }
        for(int y=rim;y<toe;y++)
        {
            int i=y*w+x;
            ClearHilltopJoin(i);
            SetSpur(i,plane-y);
        }
        for(int y=toe;y<end;y++)SetHilltopFlat(x,y,low);
    }

    // Start at the lower front course and follow the same solid paint up
    // to the grass. Short chips in the paint stay attached. Long gaps
    // beside the treads retain the separate cut faces of the stair solver.
    internal static bool StairCliffProfile(SpriteProfiles art,int x,int stairTop,int expectedToe,
        out int rim,out int toe,bool paintedCrest=false)
    {
        int core=expectedToe-28;
        int maxToe=expectedToe+4;
        rim=toe=core;
        if(art.Sample(x,core)==0 || art.Turf(x,core))return false;

        int gaps=0;
        for(int y=core;y<maxToe && gaps<=4;y++)
        {
            if(art.Sample(x,y)==0){gaps++;continue;}
            gaps=0;
            toe=y+1;
        }

        // The native front cap uses alternating turf and stone pigments.
        // Its opaque upper edge must hold together across both colors.
        int upper=stairTop+(paintedCrest?7:12);
        for(int y=core-1;y>=upper;y--)
        {
            if(art.Sample(x,y)==0)break;
            bool cap=true;
            for(int row=y;row>y-6 && cap;row--)cap=art.Turf(x,row);
            if(cap && !paintedCrest)break;
            rim=y;
        }
        return rim<=stairTop+36 && toe>=expectedToe-12;
    }
}
