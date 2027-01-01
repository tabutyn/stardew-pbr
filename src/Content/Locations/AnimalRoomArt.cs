using System.Numerics;

namespace StardewPBR;

internal static class AnimalRoomArt
{
    internal const int Columns=4;

    internal static bool Sheet(string name)=>IndoorWall.AtlasKey(name)=="cooptiles";

    internal static int TroughEnd(int left,int width,Func<int,int> tile)
    {
        if(tile(left)!=28)return -1;
        int end=left+1;
        if(end<width && tile(end)==49)
        {
            end++;
            while(end<width && tile(end)==50)end++;
            if(end>=width || tile(end++)!=51)return -1;
        }
        else while(end<width && tile(end)==29)end++;
        return end>left+1 && end<width && tile(end)==30?end:-1;
    }

    internal static bool TroughTile(int tile)=>tile is 28 or 29 or 30 or 49 or 50 or 51;

    internal static bool Trough(Design shape)=>shape is Design.MapAnimalTrough or Design.MapAnimalAutoTrough;

    internal static Design EndPiece(int tile)=>tile switch
    {
        32=>Design.MapAnimalRoll,40=>Design.MapAnimalHopper,
        34=>Design.MapAnimalFeed,41=>Design.MapAnimalBale,_=>Design.None
    };

    // The upper course shares its tile with the barn wall. Coordinates
    // here are texels in CoopTiles, before tint or light is applied.
    internal static bool TroughInk(int u,int v)
    {
        int tile=u/16+Columns*(v/16),x=u&15,y=v&15;
        return tile switch
        {
            28=>x>=12 && y>=(x==12?13:24-x),
            30=>x<4 && y>=(x==3?13:9+x),
            29=>y>=9,
            33=>true,
            49 or 50 or 51=>y>=9 ||
                y is >=3 and <=5 && (tile!=49 || x>=4) && (tile!=51 || x<12) ||
                y>=4 && x is >=4 and <=11 || y>=3 && x is >=5 and <=10 || y>=2 && x is >=6 and <=9,
            _=>false
        };
    }

    internal static bool Model(Design shape)=>Trough(shape) || shape is
        Design.MapAnimalRoll or Design.MapAnimalBale or
        Design.MapAnimalBasin or Design.MapAnimalHopper or Design.MapAnimalFeed or
        Design.MapAnimalPen;

    internal static bool Cutaway(int tile)=>tile==48;
}

internal sealed partial class Builder
{
    void MapAnimalTrough(int width,bool automatic)
    {
        // Back tile 33 is the slatted floor of an open feeding bay.
        // The lower edge meets the floor. Only the rear and ends rise.
        Across(16,width-16,0,(0,0),(2,1),(14,1));
        Box(16,width-16,14,16,0,7);
        Box(12,16,12,16,0,6);
        Box(width-16,width-12,12,16,0,6);
        if(!automatic)return;
        Box(20,width-20,14,16,10,13);
        for(int x=24;x<width-16;x+=16)
        {
            Box(x-4,x+4,13,16,7,12);
            Box(x-2,x+2,14,16,12,14);
        }
    }

    // Round ends face the aisle. Turn's axis normally points upward.
    void FeedLog(float center,float radius,float length,float squash=1)
    {
        int start=faces.Count;
        Turn(center,0,radius,radius,12,(0,.9f),(.5f,1),(length-.5f,1),(length,.92f));
        static Vector3 Rotate(Vector3 p)=>new(p.X,-p.Z,p.Y);
        Vector3 Place(Vector3 p)=>(Rotate(p)+P(0,.5f,radius))*new Vector3(1,1,squash);
        for(int i=start;i<faces.Count;i++)
        {
            var (a,b,c,n)=faces[i];
            faces[i]=(Place(a),Place(b),Place(c),Rotate(n));
        }
    }

    void MapAnimalBasin()
    {
        Box(3,29,3,14,0,4);
        Box(1,31,2,4,4,10);
        Box(1,31,13,15,4,12);
        Box(1,4,4,13,4,11);
        Box(28,31,4,13,4,11);
        Box(4,28,4,13,4,6);
    }

    void MapAnimalPen()
    {
        // The repeating vertical boards in the back occupy rows
        // 0–15. The straw at the front of the stall sits on the floor.
        // The light rails change to dark upright end grain at row
        // 20 on both sides. Rise the last four units into the back.
        foreach(int x in new[]{0,28})
            Across(x,x+4,0,(0,12),(8,12),(12,16),(16,16));
        Box(4,28,14,16,0,16);
    }

    // The right-hand foot turns back behind the longer upright. The
    // foot ends and tips differ in width, lean and depth in the art.
    void CrossedTimbers()
    {
        VesselCourse[] longPiece={
            new(0,3.75f,2.8125f,3,2,2.9375f),new(3.0625f,4.625f,2.9375f,3,2,2.625f),
            new(7.125f,6.125f,3,2.75f,2,2.9375f),new(15,9.125f,3.5f,3.5f,1.75f,2.5f),
            new(18.875f,10.375f,3,3.5f,1.75f,2.5625f),new(23.9375f,12.625f,3,3.5f,2,2.5625f),
            new(27,13,2.625f,3,2,2.5625f)
        };
        VesselCourse[] brace={
            new(0,14,2,2,2,2.75f),new(1,13.375f,2.5f,2,2,2.5625f),
            new(3.1875f,11.25f,2.125f,4.0625f,1.9375f,2.1875f),new(8,7.5f,2.875f,5.75f,2,2.5f),
            new(16,3,2.75f,6.5f,2,2.5625f),new(19.5f,2.0625f,2,6.5f,2,2.4375f)
        };
        Vase(longPiece,longPiece.Length,16);
        Vase(brace,brace.Length,16);
    }

    void LivestockPost()
    {
        // The crosshead meets the two-tile wall. Behind its left
        // shoulder the dark knee descends only to the mid rail.
        Box(0,16,4,16,30,32);
        Box(3,12,0,4,30,32);
        Box(12,13,3,4,30,31);
        Box(0,3,5,16,11,30);
        Box(3,12,3,13,0,30);
        Box(4,11,2,3,0,30);
        Box(5,10,1,2,0,30);
    }

    void SplitLogs()
    {
        // The six end grains in 58/62 have staggered tips. The middle
        // log of the upper row reaches the back of the pile.
        int first=faces.Count;
        void Log(params VesselCourse[] rings)=>Vase(rings,rings.Length,16);
        Log(new(0,3.75f,2.625f,2.5f,2.5f,2.75f),new(10.4375f,3.625f,2.625f,2.5f,2.5f,2.375f));
        Log(new(.25f,8.0625f,2.5f,2.5f,2.5f),new(10,8,2.5f,2.5f,2.5f));
        Log(new(0,12.3125f,2.6875f,2.5f,2.5f,2.9375f),new(3.3125f,13.375f,2.6f,2.5f,2.5f,2.625f),
            new(10,13.25f,2.625f,2.5f,2.5f,2.25f));
        Log(new(.25f,3.5625f,2.4375f,7.5f,2.5f),new(7.75f,4.125f,2.5f,7.5f,2.5f));
        Log(new(.25f,8,2.5f,7.5f,2.5f),new(11,8,3,7.5f,2.5f));
        Log(new(.25f,13,2.75f,7.5f,2.5f),new(7.75f,12,2.5f,7.5f,2.5f));
        static Vector3 LayDown(Vector3 v)=>new(v.X,-v.Z,-v.Y);
        for(int i=first;i<faces.Count;i++)
        {
            var (a,b,c,n)=faces[i];
            faces[i]=(LayDown(a),LayDown(b),LayDown(c),LayDown(n));
        }
    }

    void MapAnimalFixture(Design shape)
    {
        switch(shape)
        {
            case Design.MapAnimalBasin: MapAnimalBasin();break;
            case Design.MapAnimalHopper:
            case Design.MapAnimalRoll:
                Box(12,16,0,12,0,4);
                if(shape==Design.MapAnimalRoll)FeedLog(6,5,9.5f,.6f);
                else Turn(6,4,4.5f,4,12,(0,.73f),(6,1),(7,.93f));
                break;
            case Design.MapAnimalFeed:
            case Design.MapAnimalBale:
                Box(0,4,0,12,0,4);
                if(shape==Design.MapAnimalBale)Box(5,15,1,9,0,5);
                else
                {
                    FeedLog(6,1.97f,10.5f);
                    FeedLog(10,1.95f,11);
                    FeedLog(14,1.97f,9);
                }
                break;
            case Design.MapAnimalPen: MapAnimalPen();break;
        }
    }
}
