using System.Numerics;

namespace StardewPBR;

internal static class AnimalRoomArt
{
    internal const int Columns=4;

    internal static bool Sheet(string name)=>IndoorWall.AtlasKey(name)=="cooptiles";

    internal static bool Native(int width,int height,Func<int,int,int> wall,Func<int,int,int> front)=>
        (width,height) is (18,15) or (22,15) or (25,15) or (12,10) or (16,10) or (23,10) &&
        front(0,0)==0 && front(width-1,0)==2 && wall(0,1)==4 && wall(width-1,1)==6 &&
        wall(height==15?7:5,2)==28;

    internal static int TroughEnd(int left,int width,Func<int,int> tile)
    {
        if(tile(left)!=28)return -1;
        int end=left+1;
        while(end<width && tile(end) is 29 or 49 or 50 or 51)end++;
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
        Design.MapAnimalBeam or Design.MapAnimalBarrel or Design.MapAnimalBasin or Design.MapAnimalBucket or
        Design.MapAnimalWood or Design.MapAnimalTools or Design.MapAnimalHopper or Design.MapAnimalFeed or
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

    void MapAnimalTools()
    {
        Quad(P(2,3,1),P(6,3,1),P(14,6,27),P(10,6,27),Vector3.UnitY);
        Quad(P(13,2,1),P(16,2,1),P(5,5,23),P(2,5,23),Vector3.UnitY);
        Box(5,10,2,8,0,3);
    }

    void MapAnimalFixture(Design shape)
    {
        switch(shape)
        {
            case Design.MapAnimalBeam:
                // A one-tile crosshead meets the two-tile wall top.
                Box(3,12,2,14,0,29);Box(0,16,0,16,29,32);break;
            case Design.MapAnimalBarrel:
                // The top ellipse spans rows 3–12 in the 16x32 room frame.
                Turn(8,6.75f,7.9f,6.2f,24,(0,.8f),(4,.96f),(11,1),(17,.92f),(19,.86f));break;
            case Design.MapAnimalBasin: MapAnimalBasin();break;
            case Design.MapAnimalBucket:
                Turn(8,5,6.3f,4.7f,12,(0,.62f),(8,.98f),(10,1));break;
            case Design.MapAnimalWood:
                // CoopTiles 58/62 shows two courses of three cut ends
                // at columns 3, 8 and 13. The middle log reaches row 11.
                foreach(int x in new[]{3,8,13})
                {
                    DisplayRod(P(x,0,2.5f),P(x,10,2.5f),2.5f,2.5f,20);
                    DisplayRod(P(x,.25f,7.5f),P(x,x==8?11:8,7.5f),2.5f,2.5f,20);
                }
                break;
            case Design.MapAnimalTools: MapAnimalTools();break;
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
