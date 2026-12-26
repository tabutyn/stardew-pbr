namespace StardewPBR;

internal sealed partial class Terrain
{
    // The east flight on Hill-top Farm has a low stair landing between
    // taller straight rock courses. Fit those courses after the stair
    // solver. The diagonal continuation has its own terrain rules.
    void FitHilltopStairCliff(SpriteProfiles art,MapWindow area,GroundRamp ramp)
    {
        if(ramp.Left+area.X!=63*16 || ramp.Right-ramp.Left!=32 ||
            ramp.Bottom+area.Y!=26*16 || ramp.LeftFoot!=ramp.RightFoot ||
            ramp.RightFoot!=ramp.Bottom+12)return;

        FitBank(ramp.Left-32,ramp.Left,543,544);
        FitBank(ramp.Right,ramp.Right+32,541,542);

        void FitBank(int left,int right,int firstFoot,int lastFoot)
        {
            int foot=ramp.RightFoot;
            int end=foot+4;
            if(left<0 || right>w || end>=h ||
                Tile(left,foot).CliffFoot!=firstFoot || Tile(right-1,foot).CliffFoot!=lastFoot)return;

            for(int x=left;x<right;x++)
            {
                if(!StairCliffProfile(art,x,ramp.Top,foot,out int rim,out int toe))continue;

                // Walk uphill only through the same native dry shelf.
                // Stop at the first unrelated face or height override.
                int start=rim;
                while(start>Math.Max(1,rim-64) && CanUse(Tile(x,start-1)) &&
                      (start-1>=ramp.Top+12 || !IsFace((start-1)*w+x)) &&
                      !HasCorners((start-1)*w+x))
                    start--;
                if(rim-start<24 || !CanUse(Tile(x,toe)))continue;
                bool clear=true;
                for(int y=rim;y<end && clear;y++)clear=CanUse(Tile(x,y));
                if(!clear)continue;

                int plane=toe+ramp.Low;
                int crest=plane-rim;
                // The wall's world Y is constant from the painted rim
                // to the toe. Blend only the ground above the wall.
                float top=Height((start-1)*w+x);
                for(int y=start;y<rim;y++)
                {
                    float a=top+(crest-top)*((y-start)/(float)(rim-start));
                    float b=top+(crest-top)*((y+1-start)/(float)(rim-start));
                    int i=y*w+x;
                    ClearJoin(i);
                    SetIncline(i,a,b);
                }
                for(int y=rim;y<toe;y++)
                {
                    int i=y*w+x;
                    ClearJoin(i);
                    SetSpur(i,plane-y);
                }
                for(int y=toe;y<end;y++)
                {
                    int i=y*w+x;
                    ClearJoin(i);
                    traced.Remove(i);
                    elevation[i]=(short)ramp.Low;
                    face[i]=0;
                }
            }
        }
        static bool CanUse(TileInfo tile)=>tile is {Water:false,Deck:false,SurfaceZ:null,Material:null};
        void ClearJoin(int i)
        {
            crossSlope.Remove(i);
            crossGrades.Remove(i);
            gradedCourses.Remove(i);
        }
    }

    // Start at the lower front course and follow the same solid paint up
    // to the grass. Short chips in the paint stay attached. Long gaps
    // beside the treads retain the separate cut faces of the stair solver.
    internal static bool StairCliffProfile(SpriteProfiles art,int x,int stairTop,int expectedToe,
        out int rim,out int toe)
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

        int upper=stairTop+12;
        for(int y=core-1;y>=upper;y--)
        {
            if(art.Sample(x,y)==0)break;
            bool cap=true;
            for(int row=y;row>y-6 && cap;row--)cap=art.Turf(x,row);
            if(cap)break;
            rim=y;
        }
        return rim<=stairTop+36 && toe>=expectedToe-12;
    }
}
