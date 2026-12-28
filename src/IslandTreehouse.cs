using System.Numerics;

namespace StardewPBR;

internal static class IslandTreehouseArt
{
    // One aligned atlas block spans the trunk, canopy, veranda and
    // root flare. Unrelated stair and jungle tiles overlay this block.
    internal static bool Tile(int x,int y,int index)=>
        (uint)x<8 && (uint)y<8 && index==780+y*32+x;

    // The map duplicates these bark pixels in Back beneath the carved
    // trunk. Keep that paint in the original angle, without a second
    // ground surface underneath the elevated treehouse.
    internal static bool BackdropTile(int x,int y,int index)=>Tile(x-17,y-6,index);

    internal static bool Step(int x,int y,int index) =>
        x is 21 or 22 && (y==11 && index==944+x-21 ||
                         y is 12 or 13 && index==976+x-21);

    internal const int LowerRise=63;
    internal const int LowerTop=240,LowerBottom=464;
    internal const int UpperLanding=224,LowerLanding=288,LowerLip=349,LandingZ=45;
    const int LandingBottom=352;

    internal static bool LongSite(Func<int,int,int> floor,Func<int,int,int> walls)=>
        floor(21,15)==221 && floor(22,15)==222 && floor(21,18)==157 && floor(22,18)==158 &&
        floor(21,21)==189 && floor(22,21)==190 && floor(21,28)==253 && floor(22,28)==254 &&
        walls(20,14)==156 && walls(23,14)==159 && walls(20,28)==252 && walls(23,28)==255;

    internal static bool LowerStep(int x,int y,int index)
    {
        if(x is not (21 or 22))return false;
        int column=x-21;
        return y switch
        {
            14=>index==(column==0?1018:29),
            >=15 and <=17 or >=22 and <=27=>index==221+column,
            >=18 and <=20=>index==157+column,
            21=>index==189+column,
            28=>index==253+column,
            _=>false
        };
    }

    internal static bool StairWall(int x,int y,int index)
    {
        if(x is not (20 or 23))return false;
        int side=x-20;
        return y switch
        {
            >=14 and <=19=>index==156+side,
            20=>index==188+side,
            >=21 and <=27=>index==220+side,
            28=>index==252+side,
            _=>false
        };
    }

    internal static float Height(float row)=>Math.Clamp((224-row)*.5f,0,24);

    // The three dark rows at the front of each stair project a real
    // three-unit riser. The long plain boards at atlas 157/158 are a
    // level landing. Its painted lip adds one riser above the lower run.
    internal static float ConnectedHeight(float row)
    {
        if(row<=LowerTop)return LowerRise+Height(row);
        if(row>=LandingBottom)return Flight(Math.Max(0,LowerBottom-row));
        if(row>=LowerLip)return LandingZ-(row-LowerLip);
        if(row>=LowerLanding)return LandingZ;
        return LandingZ+Flight(LowerLanding-row);

        static float Flight(float rise)
        {
            float steps=MathF.Floor(rise/8);
            return steps*3+Math.Min(rise-steps*8,3);
        }
    }

    internal static float SeatedHeight(float row)=>
        row>=LowerLip ? .8f*ConnectedHeight(row) : LandingZ+.8f*(ConnectedHeight(row)-LandingZ);

    // Only the front of the trunk has a window and entrance. Map bark
    // and leafy parts from their own swatches onto the hidden surfaces.
    internal static Vector2 HiddenPaint(Proxy proxy,Vector3 point,float level)
    {
        var art=proxy.Art;
        float z=(point.Z-level)/art.Height;
        float along=point.X-art.X+(proxy.Front+level-point.Y)*.7f;
        float u,v;
        if(z>.56f)
        {
            u=70+MathF.Abs(along)%27;
            v=11+MathF.Abs(along+z*46)%22;
        }
        else
        {
            u=46+MathF.Abs(along)%16;
            v=65+MathF.Abs((.56f-z)*72)%37;
        }
        return new(art.X+u*art.Width/128,art.Y+v*art.Height/128);
    }
}

internal sealed partial class Terrain
{
    void FitIslandTreehouseApproaches(Frame frame)
    {
        if(!frame.Reconstruction.Calibrated || !tiles.Any(t=>t.TreehouseLong))return;
        const int left=21*16,right=23*16;
        const int upperLanding=IslandTreehouseArt.UpperLanding,upperLip=IslandTreehouseArt.LowerTop;
        const int lowerLanding=IslandTreehouseArt.LowerLanding,lowerLip=IslandTreehouseArt.LowerLip;
        const int lowerToe=IslandTreehouseArt.LowerBottom;
        float upperShelf=IslandTreehouseArt.LowerRise,lowerShelf=IslandTreehouseArt.LandingZ;
        float upperBoard=IslandTreehouseArt.SeatedHeight(upperLip);
        float lowerBoard=IslandTreehouseArt.SeatedHeight(lowerLip);
        var upper=new StairBowl(upperShelf,upperBoard,upperLip-upperLanding-(upperShelf-upperBoard));
        var lower=new StairBowl(lowerShelf,lowerBoard,28);
        var area=frame.Area;
        for(int y=Math.Max(0,upperLanding-area.Y);y<Math.Min(h,lowerToe-area.Y);y++)
        for(int x=Math.Max(0,left-area.X);x<Math.Min(w,right-area.X);x++)
        {
            if(!Tile(x,y).TreehouseLong || Tile(x,y).TreehouseWall)continue;
            int row=y+area.Y;
            if(row is >=upperLip and <lowerLanding || row>=lowerLip)
            {
                SetIncline(y*w+x,IslandTreehouseArt.SeatedHeight(row),IslandTreehouseArt.SeatedHeight(row+1));
                continue;
            }

            var bowl=row<upperLip?upper:lower;
            int lip=row<upperLip?upperLip:lowerLip;
            float center=(left+right)*.5f;
            if(row+1<=lip-bowl.Radius-(bowl.Shelf-bowl.Board))continue;
            float Z(int u,int v)=>bowl.Height(area.X+x+u-center,row+v-lip);
            SetHilltopCell(x,y,new(Z(0,0),Z(1,0),Z(1,1),Z(0,1)),false);
        }
    }
}

internal sealed partial class Builder
{
    void MapIslandTreehouse()
    {
        // An irregular trunk sits behind the carved doorway. Its
        // widening base is separate from the projecting veranda.
        Turn(72,41,40,25,18,(0,1),(8,1),(16,.89f),(28,.77f),(53,.63f),(65,.69f),(75,.62f));
        Turn(76,43,50,24,18,(60,.56f),(70,.83f),(81,1),(89,.79f),(94,.48f));
        Across(19,56,0,(23,0),(29,15),(37,35),(43,42),(51,29));
        Across(99,123,0,(22,0),(26,10),(35,30),(43,28),(51,0));

        Box(57,102,0,27,1,7);
        Box(61,67,8,25,6,19);
        Box(92,99,8,25,6,19);
        Box(64,70,18,33,14,33);
        Box(91,97,18,33,14,33);
        Box(64,97,19,36,33,39);

        // The boards around the doorway follow the outer curve, while
        // the open center looks into the darker, recessed trunk.
        Box(70,90,30,36,10,14);
        Box(69,75,32,39,20,44);
        Box(87,93,32,39,20,44);
        Box(69,93,32,39,44,48);
    }
}
