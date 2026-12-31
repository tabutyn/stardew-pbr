namespace StardewPBR;

internal static class GuildArt
{
    internal const int Columns=32;

    internal static bool Sheet(string name)=>
        name.Replace((char)92,'/').Equals("maps/towninterior",
            StringComparison.OrdinalIgnoreCase);

    internal static bool Native(Func<int,int,int> tile)=>tile(10,9)==733 && tile(10,11)==797 &&
        tile(11,15)==1359 && tile(1,17)==1359 && tile(7,3)==1261;

    internal static bool Side(Design shape)=>shape is Design.MapGuildLeftWall or Design.MapGuildRightWall;
    internal static int WallDepth(int height)=>Math.Max(1,height-26);
    internal static bool Matte(int r,int g,int b)=>(r|g|b)==0;
    internal static bool SideMatte(Design shape,int u)=>shape==Design.MapGuildLeftWall?u<7:u>=9;

    internal static bool Model(Design shape)=>Side(shape) || shape is Design.MapGuildHearth or Design.MapGuildCounter or
        Design.MapGuildCabinet or Design.MapGuildShelf or Design.MapGuildBarrel or Design.MapGuildKeg or
        Design.MapGuildTable or Design.MapGuildStool;

    internal static bool Fixture(Design shape)=>Model(shape) && !Side(shape);

    internal static bool Tile(Design shape,int x,int y,int tile)=>shape switch
        {
            Design.MapGuildHearth => x is >=0 and <=1 && y is >=0 and <=4 && tile==668+x+32*y,
            Design.MapGuildCounter => y==0
                ? (x,tile) is (0,917) or (1,918) or (2,919) or (4,893)
                : y==1 && (x,tile) is (0,1104) or (1,1105) or (2,1105) or (3,1105) or (4,1106),
            Design.MapGuildCabinet => x is >=0 and <=1 && y is >=0 and <=1 && tile==615+x+32*y,
            Design.MapGuildShelf => x is >=0 and <=2 && y is >=0 and <=2 && tile==1229+x+32*y,
            Design.MapGuildBarrel => x is >=0 and <=1 && y is >=0 and <=1 && tile==1327+x+32*y,
            Design.MapGuildKeg => x==0 && y==0 && tile==1335,
            Design.MapGuildTable => x is >=0 and <=1 && y is >=0 and <=1 && tile==855+x+32*y,
            Design.MapGuildStool => x==0 && y==0 && tile==1179,
            Design.MapGuildLeftWall => x==0 && tile==64,
            Design.MapGuildRightWall => x==0 && tile==68,
            _ => false
        };
}

internal sealed partial class Builder
{
    // The long side tiles form one sloping reveal, with constant elevation
    // and normals from tile to tile. The trim is wide in the game camera
    // because the sprite paints the inside face as well as the top edge.
    void GuildSide(bool left)
    {
        if(left)Roof(0,1,0,(7,26),(16,0));
        else Roof(0,1,0,(0,0),(9,26));
    }

    // The masonry spans the far wall and the floor. The opening stays
    // clear below the lintel, with a back and shallow bed for the embers.
    void MapGuildHearth()
    {
        Box(1,31,0,24,0,4);
        Box(1,7,1,23,4,29);
        Box(24,31,1,23,4,29);
        Box(7,24,17,24,4,27);
        Box(1,31,1,24,26,34);
        Box(4,23,12,24,34,61);
        Box(4,23,15,25,61,65);
    }

    void MapGuildCounter()
    {
        Box(2,78,3,26,0,4);
        Box(2,78,2,25,4,16);
        Box(0,80,0,26,16,19);
    }

    void MapGuildCabinet()
    {
        Box(2,30,3,16,1,22);
        Box(2,6,4,15,0,2);
        Box(26,30,4,15,0,2);
        Box(0,32,1,17,22,25);
    }

    void MapGuildShelf()
    {
        Box(1,4,3,19,0,33);
        Box(44,47,3,19,0,33);
        Box(4,44,16,19,1,32);
        Box(3,45,1,19,3,6);
        Box(3,45,1,19,15,18);
        Box(1,47,1,20,30,33);
    }

    void MapGuildBarrel(bool small)
    {
        if(small)
            Turn(8,7,6.4f,6.2f,12,(0,.72f),(2,.80f),(6,1),(11,.84f),(14,.70f));
        else
            Turn(16,11,13.8f,10.5f,16,(0,.70f),(3,.83f),(8,.95f),(14,1),(19,.93f),(22,.82f));
    }

    void MapGuildTable()
    {
        Turn(16,11,10,7,12,(0,.86f),(3,.72f),(8,.51f),(14,.60f));
        Turn(16,11,15,10.5f,16,(13,.96f),(16,1),(18,.92f));
    }

    void MapGuildStool()
    {
        Box(3,13,2,12,6,9);
        Box(3,6,2,5,0,6);
        Box(10,13,2,5,0,6);
        Box(3,6,9,12,0,6);
        Box(10,13,9,12,0,6);
    }
}
