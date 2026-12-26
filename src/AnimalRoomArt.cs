using System.Numerics;

namespace StardewPBR;

internal static class AnimalRoomArt
{
    internal const int Columns=4;

    internal static bool Sheet(string name)=>name.Replace((char)92,'/')
        .Equals("Maps/coopTiles",StringComparison.OrdinalIgnoreCase);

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

    internal static bool Back(Design shape)=>shape is Design.MapAnimalRear or
        Design.MapAnimalLeft or Design.MapAnimalRight;

    internal static bool Model(Design shape)=>Back(shape) || shape is Design.MapAnimalTrough or
        Design.MapAnimalBeam or Design.MapAnimalBarrel or Design.MapAnimalBasin or Design.MapAnimalBucket or
        Design.MapAnimalWood or Design.MapAnimalTools or Design.MapAnimalHopper or Design.MapAnimalFeed or
        Design.MapAnimalPen or Design.MapAnimalThreshold;

    internal static bool RearTile(int tile)=>tile is 0 or 1 or 2 or 11 or 16 or 20 or 24 or 60 or 61;
    internal static bool Cutaway(int tile)=>tile==48;
}

internal sealed partial class Builder
{
    void MapAnimalTrough(int width)
    {
        float right=width-1;
        Box(1,right,1,19,0,4);
        Box(1,right,1,3,4,13);
        Box(1,right,16,19,4,12);
        Box(1,4,2,18,4,15);
        Box(right-3,right,2,18,4,15);
    }

    void MapAnimalWall(Design shape)
    {
        if(shape==Design.MapAnimalRear)Box(0,100,0,5,0,46);
        if(shape==Design.MapAnimalLeft)Box(8,16,0,100,0,15);
        if(shape==Design.MapAnimalRight)Box(0,8,0,100,0,15);
        if(shape==Design.MapAnimalThreshold)Box(0,100,0,7,0,3);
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
                Box(3,12,2,11,0,44);Box(0,16,0,13,41,46);break;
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
