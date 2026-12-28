namespace StardewPBR;

internal static class ManorRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch
        {
            (10,6)=>504,(12,7)=>506,(10,8)=>536,(12,8)=>538,_=>-1
        };
        int Front(int x,int y)=>(x,y) switch {(10,5)=>472,(12,5)=>474,_=>-1};
        check(ManorRoomArt.Native(Wall,Front) && !ManorRoomArt.Native(Wall,(x,y)=>x==12?473:Front(x,y)) &&
            ManorRoomArt.TableTile(0,1,365) && ManorRoomArt.TableTile(2,2,364) &&
            !ManorRoomArt.TableTile(2,1,364) && !ManorRoomArt.TableTile(0,3,392),
            "the native mayor's dining table binds the aligned wood and meal stamps without adopting a chair");
        var mask=new byte[48*64];
        for(int y=11;y<57;y++)Array.Fill(mask,(byte)1,y*48+2,45);
        for(int y=57;y<64;y++)
        {
            Array.Fill(mask,(byte)1,y*48+3,4);
            Array.Fill(mask,(byte)1,y*48+43,4);
        }
        var art=new Sprite(Kind.Prop,0,0,48,64,Design:Design.MapManorDining);
        var table=Builder.FitManorDining(art,mask,(x,y)=>
            x is >=18 and <=27 && y is >=21 and <=25?0xff9ab9d6u:0xff9bb89bu)!;
        check(table.Hit(20,23,out float bowl,out _) && bowl>12.5f &&
            table.Hit(7,23,out float cloth,out var normal) && cloth==10 && normal.Z>.99f &&
            table.Hit(4,63,out float foot,out _) && foot<1 &&
            !table.BlocksColumn(24,table.RearDepth-12,0,4) &&
            table.BlocksColumn(4,table.RearDepth-2,0,3) &&
            ReferenceEquals(table.Faces,table.WorldFaces),
            "the bowl rises from the native tabletop and the legs leave the central floor open to light");

        Structure Seat(bool reverse)
        {
            var seat=new byte[16*32];
            for(int y=2;y<25;y++)Array.Fill(seat,(byte)1,y*16+(reverse?11:1),4);
            for(int y=14;y<27;y++)Array.Fill(seat,(byte)1,y*16+2,12);
            for(int y=27;y<31;y++)
            {
                Array.Fill(seat,(byte)1,y*16+2,3);
                Array.Fill(seat,(byte)1,y*16+11,3);
            }
            return Builder.FitManorDining(new(Kind.Prop,0,0,16,32,Design:reverse?Design.MapManorSeatRight:Design.MapManorSeatLeft),
                seat,(_,y)=>y is >=14 and <=23?0xff62a268u:0xff19458au)!;
        }
        var left=Seat(false);
        var right=Seat(true);
        check(left.Hit(2,6,out float back,out _) && back>22 &&
              !right.Hit(2,6,out _,out _) && right.Hit(13,6,out _,out _) &&
              left.Hit(9,20,out float cushion,out _) && cushion>7 && !left.Hit(8,29,out _,out _),
            "each mirrored dining chair keeps its own side back and open foot space");
    }
}
