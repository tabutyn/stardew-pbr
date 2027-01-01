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
        var table=Builder.FitManorFixture(art,mask,(x,y)=>
            x is >=18 and <=27 && y is >=21 and <=25?0xff9ab9d6u:0xff9bb89bu)!;
        check(table.Hit(20,23,out float bowl,out _) && bowl>12.5f &&
            table.Hit(7,23,out float cloth,out var normal) && cloth==10 && normal.Z>.99f &&
            table.Hit(4,63,out float foot,out _) && foot<1 &&
            !table.BlocksColumn(24,table.RearDepth-12,0,4) &&
            table.BlocksColumn(4,table.RearDepth-2,0,3) &&
            ReferenceEquals(table.Faces,table.WorldFaces),
            "the bowl rises from the native tabletop and the legs leave the central floor open to light");

        var left=Builder.Make(Design.RoomChairLeft,16,32,12);
        var right=Builder.Make(Design.RoomChairRight,16,32,12);
        check(left.Hit(2,6,out float back,out _) && back>14 && left.Column(2,1)==19 &&
              !right.Hit(2,6,out _,out _) && right.Hit(13,6,out _,out _) &&
              left.Hit(9,20,out float cushion,out _) && cushion>7 && !left.Hit(8,29,out _,out _),
            "each mirrored dining chair keeps its own side back and open foot space");
        var front=Builder.Make(Design.RoomChairFront,16,32,12);
        var padded=Builder.Make(Design.RoomCushionStool,16,16,9);
        var stool=Builder.Make(Design.RoomWoodStool,16,16,10);
        int Area(Structure shape)=>Enumerable.Range(0,shape.Width*shape.Height)
            .Count(i=>shape.Hit(i%shape.Width,i/shape.Width,out _,out _));
        check(Area(left)==253 && Area(right)==253 && Area(front)==344 &&
              Area(padded)==180 && Area(stool)==159 && !front.BlocksColumn(8,8,0,2) &&
              !padded.BlocksColumn(8,4,0,2) && !stool.BlocksColumn(8,5,0,2),
            "every seat fits the full painted footprint with clear space below the frame");
        check(!left.Hit(1,5,out _,out _) && left.Hit(2,5,out _,out _) &&
              !right.Hit(14,5,out _,out _) && right.Hit(13,5,out _,out _) &&
              Builder.Stamps[new("towninterior",32,360)].Single().Stamp(0,1)==392 &&
              Builder.Stamps[new("towninterior",32,489)].Single().Stamp(0,1)==521,
            "the turned neck and both native stamps stay with the seat on either side of a table");
        check(ManorRoomArt.OfficeTile(Design.MapManorLedger,1,0,759) &&
            ManorRoomArt.OfficeTile(Design.MapManorPrize,0,2,111) &&
            ManorRoomArt.OfficeTile(Design.MapManorLost,0,1,77) &&
            !ManorRoomArt.OfficeTile(Design.MapManorPrize,0,1,77) &&
            !ManorRoomArt.OfficeTile(Design.MapManorNotice,1,1,721),
            "each civic fixture matches only its own native layer stamps and the notice anchors above the floor");
        var officeInk=new byte[16*48];
        for(int y=1;y<15;y++)Array.Fill(officeInk,(byte)1,y*16+3,10);
        for(int y=17;y<48;y++)Array.Fill(officeInk,(byte)1,y*16+1,14);
        var cabinet=Builder.FitManorFixture(new(Kind.Prop,0,0,16,48,Design:Design.MapManorLost),
            officeInk,(x,y)=>x is >=3 and <=12 && y is >=19 and <=28?0xff332a60u:0xff2a7ec3u)!;
        check(cabinet.Hit(8,9,out float plaque,out _) && plaque>20 && !cabinet.Hit(8,15,out _,out _) &&
            cabinet.Hit(8,23,out float niche,out _) && cabinet.Hit(2,23,out float frame,out _) &&
            frame>niche+2 && cabinet.Hit(3,47,out float baseFoot,out _) && baseFoot<.5f &&
            ReferenceEquals(cabinet.Faces,cabinet.WorldFaces),
            "the wall plaque stays detached from the recessed cabinet and the case reaches its painted floor");
        var ledgerInk=new byte[32*32];
        for(int y=6;y<29;y++)Array.Fill(ledgerInk,(byte)1,y*32,32);
        var ledger=Builder.FitManorFixture(new(Kind.Prop,0,0,32,32,Design:Design.MapManorLedger),ledgerInk,(x,y)=>
            x is >=3 and <=12 && y is >=7 and <=13?0xff8cc7e2u:0xff6acbffu)!;
        check(ledger.Hit(6,10,out float book,out _) && ledger.Hit(16,10,out float counter,out _) &&
            book>counter+1.5f && counter>9,
            "the exact ledger page color is raised above the bright wooden worktop");
        check(ManorRoomArt.BedroomTile(Design.MapManorHearth,1,4,1156) &&
            !ManorRoomArt.BedroomTile(Design.MapManorHearth,1,4,1153) &&
            ManorRoomArt.BedroomTile(Design.MapManorBed,1,1,359) &&
            ManorRoomArt.BedroomTile(Design.MapManorSettee,0,2,618) &&
            !ManorRoomArt.BedroomTile(Design.MapManorSettee,0,2,491),
            "only the actual wall hearth, folded bed layers and rolled-arm settee art belong to the three bedroom models");
        Structure Bedroom(Design shape,int height,Func<int,int,uint> pixel)
        {
            var ink=new byte[32*height];
            for(int row=3;row<height;row++)Array.Fill(ink,(byte)1,row*32+1,30);
            return Builder.FitManorFixture(new(Kind.Prop,0,0,32,height,Design:shape),ink,pixel)!;
        }
        var hearth=Bedroom(Design.MapManorHearth,80,(x,y)=>x is >=8 and <=24 && y is >=55 and <=68?0xff271f4fu:0xff323f9du);
        var bed=Bedroom(Design.MapManorBed,64,(_,y)=>y is >=15 and <48?0xff6fa5c9u:0xff15257fu);
        var bench=Bedroom(Design.MapManorSettee,48,(_,_)=>0xff454de8u);
        check(hearth.Hit(16,61,out float firebox,out _) && hearth.Hit(6,61,out float brick,out _) &&
            brick>firebox+3 && hearth.Hit(16,29,out float mantle,out _) && mantle>40 &&
            ReferenceEquals(hearth.Faces,hearth.WorldFaces),
            "the masonry surrounds a recessed native firebox beneath a projecting mantle");
        check(bed.Hit(16,22,out float pillow,out _) && bed.Hit(16,40,out float quilt,out _) &&
            pillow>quilt+2.5f && bed.Hit(3,62,out float bedFoot,out _) && bedFoot<1 &&
            !bed.BlocksColumn(16,bed.RearDepth-10,0,4) && ReferenceEquals(bed.Faces,bed.WorldFaces),
            "the quilt and pillow rest above the floor between the grounded bed supports");
        check(bench.Hit(28,26,out float arm,out _) && bench.Hit(13,26,out float cushionDepth,out _) &&
            arm>cushionDepth+4 && bench.Hit(13,10,out float backHeight,out _) && backHeight>arm+5 &&
            ReferenceEquals(bench.Faces,bench.WorldFaces),
            "the settee has a distinct rolled right arm and back above its cushion");
    }
}
