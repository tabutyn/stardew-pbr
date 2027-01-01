namespace StardewPBR;

internal static class ManorRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var shared=Builder.Rooms.Values.Where(r=>r.Shared).ToArray();
        check(shared.All(r=>r.Finish!=null && r.Depth>0 && r.Width>0 && r.Height>0) &&
            shared.Select(r=>r.Id).Distinct().Count()==shared.Length,
            "each native room registration declares a shell, support and paint policy");
        var tables=Builder.Stamps[new("towninterior",32,472)].ToArray();
        check(tables.Length==2 && tables.All(p=>p.Freestanding && p.Width==48 && p.Surface==10 &&
            p.SurfaceRow==1 && p.SurfaceRows==p.Height/16-2 && p.Stamp(2,p.Height/16-1)==538 &&
            Enumerable.Range(1,p.SurfaceRows).All(y=>p.Stamp(0,y)==504 && p.Stamp(1,y)==505 && p.Stamp(2,y)==506)),
            "the two table lengths support every interior plank row and exclude place settings from their own stamps");
        foreach(var t in tables)
        {
            var table=Builder.Make(t.Id,t.Width,t.Height,t.Depth);
            check(table.Hit(7,23,out float plank,out var normal) && plank==10 && normal.Z>.99f &&
                table.Hit(4,t.Height-1,out float foot,out _) && foot<1 &&
                !table.BlocksColumn(24,table.RearDepth-12,0,4) &&
                table.BlocksColumn(4,table.RearDepth-2,0,3) &&
                table.BlocksColumn(44,4,0,3),
                "the native table reaches both sets of feet and leaves the floor open below the top");
        }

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
        Structure Meal(Design id)=>Builder.Make(id,16,16,Designs.Depth(id,16,16,0));
        var cup=Meal(Design.RoomMug);
        var bowl=Meal(Design.RoomServingBowl);
        check(Area(cup)==28 && cup.Hit(13,9,out _,out _) && !cup.Hit(12,9,out _,out _) &&
              Area(bowl)==84 && bowl.Hit(10,12,out _,out _) && !bowl.Hit(11,12,out _,out _) &&
              bowl.Hit(12,12,out _,out _) && Area(Meal(Design.RoomRedPlanter))==121,
            "a clear mug handle, separated cutlery and drooping leaves retain their own contours above the planks");
        check(Area(Meal(Design.RoomBlueSetting))==150 && Area(Meal(Design.RoomRoseSetting))==150 &&
              Area(Meal(Design.RoomBlueRoll))==140 && Area(Meal(Design.RoomRoseRoll))==140 &&
              Meal(Design.RoomBlueRoll).Hit(1,14,out _,out _) && Meal(Design.RoomRoseRoll).Hit(14,14,out _,out _),
            "both napkin orders and the two sides of the bread keep their distinct outlines");
        check(Area(left)==253 && Area(right)==253 && Area(front)==344 &&
              Area(padded)==180 && Area(stool)==159 && !front.BlocksColumn(8,8,0,2) &&
              !padded.BlocksColumn(8,4,0,2) && !stool.BlocksColumn(8,5,0,2),
            "every seat fits the full painted footprint with clear space below the frame");
        check(!left.Hit(1,5,out _,out _) && left.Hit(2,5,out _,out _) &&
              !right.Hit(14,5,out _,out _) && right.Hit(13,5,out _,out _) &&
              Builder.Stamps[new("towninterior",32,360)].Single().Stamp(0,1)==392 &&
              Builder.Stamps[new("towninterior",32,489)].Single().Stamp(0,1)==521,
            "the turned neck and both native stamps stay with the seat on either side of a table");
        check(Builder.Stamps[new("towninterior",32,414)].Single().Stamp(1,0)==759 &&
            ManorRoomArt.OfficeTile(Design.MapManorPrize,0,2,111) &&
            ManorRoomArt.OfficeTile(Design.MapManorLost,0,1,77) &&
            !ManorRoomArt.OfficeTile(Design.MapManorPrize,0,1,77) &&
            Builder.Room(Design.RoomNotice) is {Mounted:true} notice && notice.Stamp(1,0)==721,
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
        var ledger=Builder.Make(Design.RoomLedger,32,16,13);
        var bureau=Builder.Make(Design.RoomBureau,32,32,10);
        check(ledger.Hit(6,10,out float book,out _) && !ledger.Hit(16,10,out _,out _) &&
            book>1 && Builder.Room(Design.RoomWritingDesk)?.Surface==13 &&
            Builder.Room(Design.RoomLedger)?.Tabletop==true,
            "two open books have raised pages and a clear space between them on the writing desk");
        check(bureau.Hit(4,30,out _,out _) && !bureau.Hit(8,30,out _,out _) &&
            bureau.Hit(8,28,out _,out _) && Builder.Room(Design.RoomBureau)?.Stamp(1,1)==646,
            "the chest of drawers stands on its shaped feet with an open centre");
        check(ManorRoomArt.BedroomTile(Design.MapManorHearth,1,4,1156) &&
            !ManorRoomArt.BedroomTile(Design.MapManorHearth,1,4,1153) &&
            Builder.Room(Design.RoomCarvedBed)!.Parts().Any(m=>m.X==1 && m.Y==1 && m.Source.Tile==359) &&
            Builder.Room(Design.RoomRedSettee)?.Stamp(0,2)==618 &&
            Builder.Room(Design.RoomCharcoalSettee)?.Stamp(0,2)==782,
            "the folded bed, hearth and both orientations of the settee own their source tiles");
        Structure Bedroom(Design shape,int height,Func<int,int,uint> pixel)
        {
            var ink=new byte[32*height];
            for(int row=3;row<height;row++)Array.Fill(ink,(byte)1,row*32+1,30);
            return Builder.FitManorFixture(new(Kind.Prop,0,0,32,height,Design:shape),ink,pixel)!;
        }
        var hearth=Bedroom(Design.MapManorHearth,80,(x,y)=>x is >=8 and <=24 && y is >=55 and <=68?0xff271f4fu:0xff323f9du);
        var singles=Builder.Stamps[new("towninterior",32,324)].ToArray();
        check(singles.Length==7 && singles.All(p=>p.Parts().Count()==10 &&
            p.Parts().Count(m=>m.Y==1)==4) &&
            singles.Single(p=>p.Id==Design.RoomJadeBed).Parts().Count(m=>m.Source.Sheet=="towninterior_2")==2,
            "each single bed needs the complete pair of pillows and its own quilt, including split sheets");
        var bed=Builder.Make(Design.RoomCarvedBed,32,64,32);
        var wide=Builder.Make(Design.RoomDoubleBed,48,64,32);
        check(Area(bed)==1500 && Area(wide)==2300 && wide.Column(13,7)>wide.Column(24,7) &&
            wide.Column(35,7)>wide.Column(24,7) && wide.Underside(24,15)>=9,
            "both carved outlines include turned post caps and the double keeps separate pillows and open rails");
        var bench=Builder.Make(Design.RoomRedSettee,32,48,24);
        check(hearth.Hit(16,61,out float firebox,out _) && hearth.Hit(6,61,out float brick,out _) &&
            brick>firebox+3 && hearth.Hit(16,29,out float mantle,out _) && mantle>40 &&
            ReferenceEquals(hearth.Faces,hearth.WorldFaces),
            "the masonry surrounds a recessed native firebox beneath a projecting mantle");
        check(bed.Hit(16,22,out float pillow,out _) && bed.Hit(16,40,out float quilt,out _) &&
            pillow>quilt+2.5f && bed.Hit(3,62,out float bedFoot,out _) && bedFoot<1 &&
            !bed.BlocksColumn(16,bed.RearDepth-10,0,4) && ReferenceEquals(bed.Faces,bed.WorldFaces),
            "the quilt and pillow rest above the floor between the grounded bed supports");
        var reversed=Builder.Make(Design.RoomCharcoalSettee,32,48,24);
        check(Area(bench)==1048 && Area(reversed)==1048 &&
            bench.Hit(28,26,out float spine,out _) && bench.Hit(13,26,out float cushionDepth,out _) &&
            bench.Hit(13,10,out float farArm,out _) && farArm>cushionDepth+2 && spine>farArm+4 &&
            reversed.Hit(3,26,out float opposite,out _) && opposite==spine &&
            bench.BlocksColumn(4,22,0,2) && !bench.BlocksColumn(15,22,0,2),
            "each settee keeps its high side back, rolled arms and open space between the feet");
        var sofas=Builder.Stamps[new("towninterior",32,556)].ToArray();
        check(sofas.Length==2 && sofas.All(t=>t.Stamp(t.Width/16-1,1)==590 && t.Stamp(t.Width/16-2,0)==557),
            "the repeated seat belongs between the left and right end panels");
        foreach(var t in sofas)
        {
            var sofa=Builder.Make(t.Id,t.Width,t.Height,t.Depth);
            check(Area(sofa)==(t.Width==48?1005:1405) && sofa.Hit(10,29,out _,out _) &&
                !sofa.Hit(12,28,out _,out _) && sofa.Column(t.Width/2,3)>14 &&
                sofa.Column(t.Width/2,10)<8 && sofa.Column(4,10)>10,
                "both lengths of tufted seating have turned arms, a raised back and short feet");
        }
        var foliage=Builder.Make(Design.RoomBroadleaf,16,32,14);
        var spear=Builder.Make(Design.RoomSpearleaf,16,32,14);
        var rubber=Builder.Make(Design.RoomRubberPlant,16,32,14);
        var fern=Builder.Make(Design.RoomBirdNest,16,32,14);
        check(Area(foliage)==349 && Area(spear)==334 && Area(rubber)==330 && Area(fern)==236 &&
            !foliage.Hit(10,6,out _,out _) && spear.Hit(10,6,out _,out _) &&
            rubber.Hit(11,0,out _,out _) && !fern.Hit(11,0,out _,out _),
            "shared planters retain all four separate growth patterns including the gaps between leaves");
        var palm=Builder.Make(Design.RoomParlorPalm,48,48,16);
        check(Area(palm)==693 && palm.Hit(22,2,out float crown,out _) && crown>32 &&
            !palm.Hit(24,8,out _,out _) && palm.Hit(19,25,out float tip,out _) && tip<23 &&
            palm.BlocksColumn(26,10,0,2) && !palm.BlocksColumn(10,4,0,2),
            "the palm has a rooted pot, forked crown and open slots between the drooping leaves");
        var away=Builder.Make(Design.RoomChairBack,16,32,12);
        check(Area(away)==262 && away.Column(8,10)==20 && away.Column(8,4)<9 &&
            !away.BlocksColumn(8,10,0,4) && away.BlocksColumn(13,10,0,4),
            "the north chair shows the peg and raised panel toward the player and a seat beyond it");
    }
}
