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

    internal static bool Model(Design shape)=>shape is Design.MapAnimalTrough or
        Design.MapAnimalBeam or Design.MapAnimalBarrel or Design.MapAnimalBasin or Design.MapAnimalBucket or
        Design.MapAnimalWood or Design.MapAnimalTools or Design.MapAnimalHopper or Design.MapAnimalFeed or
        Design.MapAnimalPen;

    internal static bool Cutaway(int tile)=>tile==48;
}

internal sealed partial class Builder
{
    void MapAnimalTrough(int width,bool automatic)
    {
        // The actual boards start twelve pixels inside the end tiles.
        // The rear rim projects to row 9 and clears the wall at depth 16.
        int right=width-12;
        Box(12,right,0,15,0,4);
        Box(12,right,0,3,4,12);
        Box(12,right,12,15,4,8);
        Box(12,16,3,13,4,8);
        Box(right-4,right,3,13,4,8);
        if(!automatic)return;
        Box(20,width-20,14,15,12,14);
        for(int x=24;x<right;x+=16)
        {
            Box(x-4,x+4,13,15,9,13);
            Box(x-2,x+2,13,15,13,15);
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
        Box(2,6,1,6,0,14);
        Box(27,31,1,6,0,14);
        Box(4,29,3,5,7,12);
        Box(2,31,1,7,12,15);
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
                Turn(8,7,7.3f,6,12,(0,.83f),(3,.95f),(12,1),(20,.95f),(23,.80f));break;
            case Design.MapAnimalBasin: MapAnimalBasin();break;
            case Design.MapAnimalBucket:
                Turn(8,5,6.3f,4.7f,12,(0,.62f),(8,.98f),(10,1));break;
            case Design.MapAnimalWood:
                Turn(8,7,6.8f,6,10,(0,.94f),(2,1),(7,.85f),(10,.35f));break;
            case Design.MapAnimalTools: MapAnimalTools();break;
            case Design.MapAnimalHopper:
                Box(1,15,2,12,1,7);Box(2,14,3,12,7,11);Box(4,12,2,7,0,3);break;
            case Design.MapAnimalFeed:
                Box(2,14,2,11,0,9);Box(1,15,4,12,6,12);break;
            case Design.MapAnimalPen: MapAnimalPen();break;
        }
    }
}
