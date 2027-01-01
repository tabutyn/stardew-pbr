namespace StardewPBR;

internal static class SaloonChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var ids=Enum.GetValues<Design>().Where(d=>d.ToString().StartsWith("MapManor",StringComparison.Ordinal) ||
            d is not (Design.MapSaloon or Design.MapSaloonWall) && d.ToString().StartsWith("MapSaloon",StringComparison.Ordinal)).ToHashSet();
        ids.UnionWith(Enum.GetValues<Design>().Where(d=>d!=Design.RoomWall &&
            d.ToString().StartsWith("Room",StringComparison.Ordinal)));
        ids.UnionWith(new[]{Design.MapShopShelf,Design.MapAnimalBarrel,Design.MapAnimalBucket,
            Design.MapAnimalBeam,Design.MapAnimalWood,Design.MapAnimalTools});
        check(ids.SetEquals(Builder.Rooms.Keys) && Builder.Rooms.Values.All(p=>
            p.Width>0 && p.Height>0 && p.Depth>0 && Builder.Shell(p.Id)==(p.Width,p.Depth) &&
            p.Template!=null && Builder.RaisedParts(p.Id)==p.Raised),
            "each shared, Saloon and Manor fixture has one stable design, profile and template");
        Builder.RoomProfile Town(int id)=>Builder.Stamps[new("towninterior",32,id)].Single();
        check(Builder.Stamps.SelectMany(g=>g).All(p=>p.Width%16==0 && p.Height%16==0 &&
            p.Origin is { } origin && p.Stamp(0,0)==origin.Tile &&
            (p.Pattern?.Length==p.Width*p.Height/256 || p.Pattern==null && origin.Tile%origin.Columns+p.Width/16<=origin.Columns) &&
            (!p.Tabletop || p.Surface==0 && p.Lift==0)) &&
            Town(530).Stamp(1,1)==563 && Town(569).Stamp(0,2)==633,
            "town furnishing signatures include every column and the last row, regardless of map layer");
        check(Builder.Rooms.Values.Where(p=>p.Shared && p.Pattern?.Contains(-1)==true).All(p=>
            p.Origin is { } key && RoomDrawing.For(key.Sheet,key.Columns)?.Single(d=>d.Model==p.Id) is { } stamp &&
            stamp.Tiles[stamp.Anchor]==key.Tile && stamp.Tiles.SequenceEqual(p.Pattern!) &&
            stamp.Columns*16==p.Width && stamp.Rows*16==p.Height),
            "furnishings with holes must match every owned cell and anchor at the first painted tile");
        int[,] library={{579,640,640,580},{611,673,672,612},{611,770,672,612},{643,704,704,644}};
        bool Member(int x,int y,int tile)=>x<4 && y<4 && library[y,x]==tile;
        var oak=Town(579);
        check(Builder.Shelving(oak,Member) is {Width:64,Height:64,Surface:49} shelves &&
            shelves.Stamp(1,2)==770 && shelves.Stamp(2,3)==704 &&
            Builder.Shelving(oak,(x,y,t)=>Member(x,y,t) && (x!=2 || y!=3))==null &&
            Builder.Shelving(oak,(x,y,t)=>Member(x,y,t) && (x!=1 || y!=1))==null,
            "bookcases measure both end stiles, intermediate shelf stamps and every foot along the base");
        check(Builder.Shelving(oak,(x,y,t)=>Member(x,y==1?3:y,t)) is {Height:32,Surface:17},
            "a complete short case supports the items on its top despite having no extra middle rows");
        var pine=Builder.Stamps[new("towninterior",32,577)].ToArray();
        check(pine.Length==2 && pine[0].Height==64 && pine[0].Stamp(0,2)==609 && pine[0].Stamp(0,3)==641 &&
            pine[1].Height==48 && pine[1].Stamp(0,2)==641 && pine[0].Surface==pine[1].Surface+16,
            "matching pine tops prefer a complete tall case before trying the shorter stack");
        int Outline(Design id)
        {
            var p=Builder.Rooms[id];
            var item=Builder.Make(id,p.Width,p.Height,p.Depth);
            return Enumerable.Range(0,p.Width*p.Height).Count(i=>item.Hit(i%p.Width,i/p.Width,out _,out _));
        }
        check(Outline(Design.RoomRedBooks)==136 && Outline(Design.RoomAmberBooks)==135 &&
            Outline(Design.RoomArcaneBooks)==166 && Outline(Design.RoomGreenVolume)==96,
            "staggered covers and the diagonal open spine retain their distinct painted outlines");
        check(Outline(Design.RoomElixirs)==102 && Outline(Design.RoomBlueBottles)==102 &&
            Outline(Design.RoomFlask)==51,"paired bottles keep both offset corks, shoulders and bases");
        var glass=Builder.Make(Design.RoomDamagedDisplay,144,80,16).WorldFaces;
        check(Outline(Design.RoomDamagedDisplay)==7232 && Outline(Design.RoomEnamelBin)==1000 &&
            glass.Count(f=>!f.CastsShadow)>24 && glass.Any(f=>f.CastsShadow),
            "the broken cabinets retain their damaged lip, both sections of glass and an opaque shelf");
        check(Outline(Design.RoomWreckLeft)==1545 && Outline(Design.RoomWreckRight)==2782 &&
            Outline(Design.RoomWreckFront)==1102 && Outline(Design.RoomWreckLong)==2206,
            "damaged racks retain their stepped ends across repeated shelf stamps and both counter widths");
        var walnut=Builder.Rooms[Design.RoomWalnutBed];
        check(Outline(walnut.Id)==1372 && walnut.Parts().Count()==8 &&
            walnut.Parts().Count(m=>m.Underlay==5)==2,
            "the walnut bed lifts both mattress halves off the plank floor and keeps the pierced headboard");
        var piano=Builder.Make(Design.RoomUprightPiano,64,48,16);
        check(Outline(Design.RoomUprightPiano)==1829 && piano.Column(32,11)==5 &&
            piano.Column(32,6)>piano.Column(32,11) && piano.Column(32,0)==27 &&
            !RoomMotif.Piano.Owns(14,36),"the bench, key bed and high lid leave floor between their feet");
        check(Outline(Design.RoomLetterDesk)==670 && Outline(Design.RoomPottedDesk)==684 &&
            Outline(Design.RoomOakSeat)==218 && Outline(Design.RoomPlantStand)==398,
            "the writing desk, side chair and drawer stand have distinct tops and foot openings");
        check(Outline(Design.RoomInkFlowers)==139 && Outline(Design.RoomTerraceFern)==175,
            "the desk flowers and bedside fern keep the cutouts between their leaves");
        check(Outline(Design.RoomMiniPalm)==156 && Outline(Design.RoomWritingBasket)==203 &&
            Outline(Design.RoomBoundBook)==176 && Builder.Rooms[Design.RoomMiniPalm].Tabletop,
            "a foreground sapling sits on its table, leaving both basket handles open and the book spine intact");
        check(Outline(Design.RoomPalmPot)==446 && Outline(Design.RoomGroceryTill)==1330,
            "stepped palm collars and the counter end stay within the outermost painted pixels");
        check(Outline(Design.RoomBathDoor)==768 && Outline(Design.RoomBathStool)==164,
            "the raised locker vents and round seat with split legs keep their native profiles");
        check(Outline(Design.RoomBasin)==493 && Outline(Design.RoomLitBasin)==505 &&
            Outline(Design.RoomMirrorLeft)==82 && Outline(Design.RoomMirrorRight)==104 &&
            Outline(Design.RoomMirrorJoin)==186,"a lit mirror adds both bulbs and leaves the middle wall open between rims");
        var reels=Builder.Make(Design.RoomCherryReels,16,32,12);
        check(Outline(Design.RoomReels)==362 && Outline(Design.RoomCherryReels)==362 &&
            !reels.Hit(14,12,out _,out _) && reels.Hit(15,12,out _,out _) && Outline(Design.RoomTokenMachine)==402,
            "the reel cabinet leaves clear space behind the lever and keeps both light states distinct");
        check(Outline(Design.RoomCardSeat)==158 && Outline(Design.RoomCardTable)==2170 &&
            Builder.Rooms[Design.RoomCardTable].FloorMark!(0,0x88100000),
            "the card table keeps the cards on the felt and the shaded carpet between the feet");
        check(Outline(Design.RoomSnakePot)==142 && Outline(Design.RoomAmberPot)==188 &&
            Outline(Design.RoomBluePot)==123 && Outline(Design.RoomAmberJar)==188 &&
            Outline(Design.RoomRoyalPot)==212 && !Builder.Make(Design.RoomRoyalPot,16,32,12).Hit(4,17,out _,out _),
            "the five glaze profiles keep separate necks, shoulders and open ear handles");
        check(Outline(Design.RoomPrizePalm)==209 && Outline(Design.RoomSaguaro)==334 &&
            Outline(Design.RoomArcadeDesk)==1148 && Builder.Rooms[Design.RoomArcadeDesk].Parts().Single(m=>m.Underlay!=null).Source.Tile==332,
            "the potted plants and cabinet feet exclude every native carpet pixel");
        var reading=Builder.Stamps[new("towninterior",32,623)].ToArray();
        check(reading.Select(t=>t.Width).SequenceEqual(new[]{48,32}) &&
            reading[0].Stamp(1,1)==656 && reading[1].Stamp(1,1)==657 &&
            Outline(Design.RoomReadingDesk)==919 && Outline(Design.RoomReadingTable)==1415,
            "a center leaf changes the width without moving the far foot or claiming the tile past the end");
        check(Outline(Design.RoomLibraryDesk)==430 && Outline(Design.RoomLibraryLamp)==462 &&
            Builder.Make(Design.RoomLibraryLamp,32,32,12).Column(26,4)==19,
            "the raised reading light belongs only to the writing surface whose artwork includes a shade");
        var compact=Builder.Make(Design.RoomCompactKitchen,48,48,19);
        check(Outline(Design.RoomCompactKitchen)==1958 && compact.Column(23,14)==12 &&
            compact.Column(23,17)==14 && compact.Column(23,8)>=17 &&
            Builder.Rooms[Design.RoomCompactKitchen].Stamp(2,2)==258,
            "the compact kitchen has its own hob, foliage, recessed sink and the same tap as the long run");
        check(Outline(Design.RoomBlossom)==718 && Outline(Design.RoomIris)==777 &&
            Outline(Design.RoomBerry)==1036, "the end aprons and flower sprays preserve three distinct box outlines");
        check(Outline(Design.RoomCitrus)==1486 && Outline(Design.RoomTeaTree)==1263 &&
            Builder.Rooms[Design.RoomCitrus].Stamp(0,2)<0 && Builder.Rooms[Design.RoomTeaTree].Stamp(1,2)==22,
            "shared canopy shapes leave the plants beside each trunk independently selectable");
        var crown=Builder.Make(Design.RoomCitrus,48,64,16);
        check(crown.Underside(4,4)==crown.Column(4,4) && crown.Column(4,4)>45 &&
            !crown.BlocksColumn(4,4,0,15), "a grazing hit on a high leaf leaves the box beneath in open space");
        var fountain=Builder.Rooms[Design.RoomWallFountain];
        check(Outline(fountain.Id)==868 && fountain.Motif!.Owns(13,49) && !fountain.Motif.Owns(10,49) &&
            !fountain.Motif.Owns(39,70) && fountain.Motif.Owns(32,70),
            "the water and copper rim leave the neighbouring plant and watering can in their own pixels");
        var basket=Builder.Make(Design.RoomLily,32,32,10);
        check(Outline(Design.RoomLily)==155 && basket.Hit(16,6,out _,out _) &&
            !basket.Hit(15,6,out _,out _) && Builder.Rooms[Design.RoomLily].Mounted,
            "the hanging planter keeps daylight between the three cords and uses the panel behind the hook");
        check(Outline(Design.RoomPhoneHutch)==1536 &&
            Builder.Stamps[new("towninterior_2",32,16)].Single().Stamp(1,2)==81,
            "the recessed cupboard owns its six source stamps independently of the framed panel");
        var booth=Builder.Make(Design.RoomChangingBooth,48,80,48);
        check(Outline(Design.RoomChangingBooth)==3328 && booth.Underside(24,28)>=29 &&
            booth.Underside(8,28)==0 && booth.Underside(40,28)==0 && Outline(Design.RoomShowerBench)==288,
            "the raised roof leaves the passage open between two solid screens and the bench slats retain their outline");
        check(Outline(Design.RoomPress)==1038 && Outline(Design.RoomWeights)==104 &&
            Builder.Rooms[Design.RoomPress].Parts().Count()==7,
            "the rack owns its plates, the loose weight and the center cushion without taking the floor beside the pad");
        check(Outline(Design.RoomGymBank)==2134 && Outline(Design.RoomPoolBank)==4579 &&
            Builder.Rooms[Design.RoomPoolBank].Depth==128,
            "each locker lid adds a bay with its own edge hardware above the two front feet");
        var vanity=Builder.Rooms[Design.RoomVanity];
        check(Outline(vanity.Id)==4662 && vanity.Stamp(3,4)==-1 && vanity.Stamp(4,4)==203 &&
            vanity.Parts().Count()==28,"the vanity owns both overlapping rims and only its two stool feet on the last row");
        var racks=Builder.Stamps[new("towninterior",32,954)].ToArray();
        check(racks.Length==4 && racks[0].Id==Design.MapShopShelf && racks[0].Stamp(5,2)==1023 &&
            racks.Skip(1).All(p=>p.Width==48 && Outline(p.Id)==1895 && p.Stamp(2,1)==1158) &&
            racks.Skip(1).Select(p=>p.Stamp(1,2)).Order().SequenceEqual(new[]{1019,1304,1307}),
            "both rack widths and all three lower stock drawings require their own right end and full base");
        var helm=Builder.Make(Design.RoomSwitchboard,48,64,12);
        check(Outline(Design.RoomSwitchboard)==1680 && helm.Column(4,4)==20 &&
            helm.Column(33,4)==40 && helm.WorldFaces.Count(f=>!f.CastsShadow)==12,
            "the two switchboard heights retain the inset instrument glazing and exact silhouette");
        var layout=Builder.LibraryLayout(64,64,14);
        var paint=new BookcaseArt(layout,(x,y)=>x<3?0xff000000:0xff123456);
        check(paint.Bay(14,32)==-1 && paint.Bay(17,48)>=0 && paint.Contents(14,64-2-22) &&
            paint.Contents(17,64-2-48),"matching spines in a wide case retain depth and repeated shelf boards stay solid");
        Structure Fitting(int id)
        {
            var p=Town(id);
            return Builder.Make(p.Id,p.Width,p.Height,p.Depth);
        }
        var casework=Fitting(532);
        var vials=Fitting(1423);
        check(Town(532).Mounted && Town(1423).Mounted && Town(532).Stamp(1,1)==565 &&
            casework.Hit(5,4,out _,out _) && !casework.Hit(4,4,out _,out _) &&
            casework.Hit(4,5,out _,out _) && !casework.Hit(4,28,out _,out _) &&
            vials.Hit(4,3,out _,out _) && !vials.Hit(6,3,out _,out _) &&
            !vials.Hit(31,5,out _,out _),
            "wall racks keep the clipped corners of the dividers and the visible gaps between bottle necks");
        var sink=Fitting(569);
        var fridge=Fitting(570);
        var cupboard=Fitting(598);
        var dishes=Fitting(530);
        check(sink.Column(6,10)<sink.Column(1,10) && sink.Column(7,8)>sink.Column(6,10) &&
            sink.Column(1,0)>28 && fridge.Column(6,10)>fridge.Column(11,10) &&
            cupboard.Column(2,8)==Town(598).Surface,
            "the basin is open beneath two wall doors, a bottle stands above the enamel case and the counter carries its overlay");
        check(dishes.Column(2,2)==0 && dishes.Column(5,2)>0 && dishes.Column(30,2)==0 &&
            Fitting(585).Column(6,4)==Town(585).Surface && Fitting(463).Column(8,6)<Fitting(463).Column(2,6),
            "clear margins on the plate rack, supporting nightstand top and open wastebasket");
        check(SaloonArt.Furniture.All(s=>Builder.Room(s.Model) is { } profile &&
            (profile.Width,profile.Height)==(s.W*16,s.H*16)) &&
            Town(666).Stamp(1,4)==795 && Town(668).Stamp(1,4)==797,
            "native fixture footprints and hearth atlas ownership agree with the catalog");
        int Wall(int x,int y)=>(x,y) switch
        {
            (10,14)=>877,(17,16)=>948,(8,19)=>949,(41,20)=>1451,_=>-1
        };
        int Front(int x,int y)=>(x,y) switch{(1,15)=>664,(33,16)=>1410,_=>-1};
        check(SaloonArt.Native(Wall,Front) && SaloonArt.Native(Wall,(x,y)=>x==33?1474:Front(x,y)) &&
            !SaloonArt.Native(Wall,(_,_)=>664),
            "saloon fits require native counter, shelves, jukebox, arcade and pool artwork");
        check(SaloonArt.Tile(Design.MapSaloonWall,758,true) &&
            !SaloonArt.Tile(Design.MapSaloonWall,0,false) &&
            !SaloonArt.Tile(Design.MapSaloonWall,1479,false) &&
            SaloonArt.Tile(Design.MapSaloonPool,1479,false) &&
            !SaloonArt.Tile(Design.MapSaloonPool,1479,true),
            "wall, black cutaway, wall panels and table remain distinct across the two atlases");
        check(SaloonArt.MissingFloor(0,0,null) && SaloonArt.MissingFloor(32,0,"Maps/townInterior") &&
            !SaloonArt.MissingFloor(32,1,"Maps/townInterior") &&
            !SaloonArt.MissingFloor(32,0,"Maps/townInterior_2"),
            "authored black cutaway does not turn neighboring floor into void");
        var matte=new bool[16*48];
        SaloonArt.KeepBackdrop(matte,16,48,18*16,7*16);
        check(matte.All(value=>value),"matching Saloon rear wall does not add ground underneath its artwork");
        Array.Clear(matte);
        SaloonArt.KeepBackdrop(matte,16,48,19*16,7*16);
        check(matte.All(value=>!value),"native middle doorway remains open");
        check(Builder.Room(Design.MapSaloonWall)==null && SaloonArt.Walls.All(w=>IndoorWall.Model(w.Model)),
            "wall registrations only position the individual source tiles");
        var bar=Builder.Make(Design.MapSaloonCounter,192,48,24);
        check(bar.Column(4,8)==23 && bar.Column(182,8)==23,
            "the bar remains one contiguous waist-height shadow caster");
        var barInk=new byte[192*64];
        for(int y=39;y<64;y++)Array.Fill(barInk,(byte)1,y*192,192);
        for(int y=22;y<39;y++)Array.Fill(barInk,(byte)1,y*192,16);
        for(int y=10;y<39;y++)Array.Fill(barInk,(byte)1,y*192+176,16);
        var fittedBar=Builder.FitSaloonCounter(barInk,(x,y)=>
            x is >=36 and <=43 && y is >=40 and <=45?0xff696554u:0xff0555a5u);
        check(SaloonArt.Tile(Design.MapSaloonCounter,829,false) &&
            SaloonArt.Tile(Design.MapSaloonCounter,861,false) &&
            fittedBar.Hit(70,42,out float counterTop,out var topNormal) && counterTop==14 && topNormal.Z>.99f &&
            fittedBar.Hit(40,42,out float register,out _) && register>counterTop+2 &&
            fittedBar.BlocksColumn(7,fittedBar.RearDepth-16,4,8) &&
            fittedBar.BlocksColumn(182,fittedBar.RearDepth-26,4,8) &&
            !fittedBar.BlocksColumn(96,fittedBar.RearDepth-16,4,8) &&
            ReferenceEquals(fittedBar.Faces,fittedBar.WorldFaces),
            "the native counter returns leave the bartender's central floor open and the register rises from its painted worktop");
        var coolerInk=new byte[32*48];
        for(int y=2;y<14;y++)Array.Fill(coolerInk,(byte)1,y*32,32);
        for(int y=14;y<32;y++)Array.Fill(coolerInk,(byte)1,y*32,16);
        var fittedCooler=Builder.FitSaloonCooler(coolerInk,
            (x,y)=>x<16 && y>=5?0xff999d9du:0xff065a96u);
        check(fittedCooler.Hit(8,31,out float coolerBase,out _) && coolerBase<1 &&
            fittedCooler.Hit(20,10,out float surround,out var surroundTop) && surround>14 && surroundTop.Z>.95f &&
            !fittedCooler.Hit(21,21,out _,out _) &&
            !fittedCooler.BlocksColumn(21,fittedCooler.RearDepth-19,0,7) &&
            ReferenceEquals(fittedCooler.Faces,fittedCooler.WorldFaces),
            "the cooler seats its metal doors against the floor and keeps the wooden surround disconnected from the empty area below");
        var stool=Builder.Make(Design.MapSaloonStool,16,32,16);
        check(stool.Column(8,8)==11 && stool.Column(0,0)==0 && stool.SeparateShadowParts,
            "padded round stools retain a low profile and keep separate legs");
        var stoolInk=new byte[16*32];
        for(int y=16;y<26;y++)
        {
            int margin=y==16?6:y<18?4:y>=24?3:2;
            Array.Fill(stoolInk,(byte)1,y*16+margin,16-2*margin);
        }
        for(int y=26;y<32;y++)
        {
            Array.Fill(stoolInk,(byte)1,y*16+3,4);
            Array.Fill(stoolInk,(byte)1,y*16+10,4);
        }
        var fittedStool=Builder.FitSaloonStool(stoolInk);
        check(fittedStool.Hit(8,18,out float padded,out var seatNormal) && padded>8 && seatNormal.Z>.7f &&
              fittedStool.Hit(4,31,out float foot,out _) && foot<.6f && !fittedStool.Hit(8,29,out _,out _) &&
              fittedStool.BlocksColumn(4,fittedStool.RearDepth-6,0,2) &&
              !fittedStool.BlocksColumn(8,fittedStool.RearDepth-1,1,4) &&
              ReferenceEquals(fittedStool.Faces,fittedStool.WorldFaces),
            "Saloon stool upholstery and the grounded native feet agree with the casting geometry and leave the low opening clear");
        var pool=Builder.Make(Design.MapSaloonPool,80,48,36);
        float tabletop=pool.Column(40,18);
        check(tabletop is >=11 and <=16 && pool.Column(4,5)==tabletop && pool.SeparateShadowParts &&
            pool.Underside(40,18)>6 && pool.Underside(4,5)==0,
            "pool tabletop casts a continuous shadow while the space between its legs passes light");
        check(SaloonArt.Tile(Design.MapSaloonVendor,1444,false) &&
              SaloonArt.Tile(Design.MapSaloonVendor,1445,false) &&
              !SaloonArt.Tile(Design.MapSaloonVendor,1446,false) &&
              !SaloonArt.JukeboxInk(24*16+3,22*16+5) && SaloonArt.JukeboxInk(24*16+8,22*16+12),
            "vending uses the authored middle tiles and the shared jukebox tile keeps its foot separate from the stairs");
        Structure Model(Design design,int w,int h)
        {
            var sprite=new Sprite(Kind.Furniture,0,0,w,h,Design:design);
            var native=new Cutout(w/2,h,w,h);
            var mask=new byte[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                if(design==Design.MapSaloonPool && y>40 && x is >8 and <71)continue;
                mask[y*w+x]=1;
                native.Paint(x,y,0xff4935a1);
            }
            return Builder.FitSaloonFixture(sprite,native,mask)!;
        }
        var arcade=Model(Design.MapSaloonArcade,16,32);
        check(arcade.WorldFaces.Any(face=>face.Normal.Y>.55f && face.Normal.Z>.4f) &&
              arcade.BlocksColumn(8,13,.5f,.5f) &&
              arcade.Comparison.Hit(8,31,out _,out _),
            "the fixed arcade lays a sloped screen behind its shelf and seats its painted base");
        var bearInk=new byte[32*64];
        for(int y=4;y<52;y++)Array.Fill(bearInk,(byte)1,y*32+5,22);
        for(int y=0;y<4;y++)
        {
            Array.Fill(bearInk,(byte)1,y*32+6,6);
            Array.Fill(bearInk,(byte)1,y*32+19,6);
        }
        for(int y=52;y<63;y++)Array.Fill(bearInk,(byte)1,y*32+3,26);
        var bear=Builder.FitSaloonBear(bearInk,(x,y)=>y==54?0xff1471d3u:x<16?0xff2856afu:0xff340d4bu);
        check(bear.Hit(8,1,out float ear,out _) && ear>48 && !bear.Hit(16,1,out _,out _) &&
            bear.Hit(13,12,out float snout,out _) && bear.Hit(18,12,out float engraving,out _) &&
            snout>engraving+1.3f && bear.Hit(16,53,out float plinth,out var plinthTop) &&
            plinth is >7 and <9 && plinthTop.Z>.9f &&
            bear.Hit(16,62,out float stoneFoot,out _) && stoneFoot<1 &&
            ReferenceEquals(bear.Faces,bear.WorldFaces),
            "the painted bear has separate ear edges, carved muzzle relief and a continuous grounded plinth");
        var hearth=Fitting(666);
        check(!hearth.Hit(5,7,out _,out _) && hearth.Hit(6,7,out _,out _) &&
            hearth.Hit(4,62,out float poker,out _) && hearth.Hit(5,62,out float jamb,out _) && poker>jamb+1 &&
            hearth.Hit(16,62,out float recess,out _) && jamb>recess+8 &&
            hearth.Hit(16,70,out float tray,out var trayNormal) && tray==1 && trayNormal.Z>.99f &&
            hearth.Hit(16,77,out float sill,out _) && sill<=.5f && !hearth.Hit(16,78,out _,out _) &&
            !hearth.BlocksColumn(16,hearth.RearDepth-6,6,9) &&
            hearth.BlocksColumn(4,hearth.RearDepth-6,6,9) &&
            ReferenceEquals(hearth.Faces,hearth.WorldFaces),
            "the painted Saloon chimney and hearth have grounded masonry, a stepped firebox and genuine shadow clearance");
        var fittedPool=Model(Design.MapSaloonPool,80,48);
        check(fittedPool.Column(40,13)==16 && fittedPool.Underside(40,13)>=12 &&
              fittedPool.Column(20,2)>fittedPool.Column(40,2) &&
              !fittedPool.BlocksColumn(40,13,3,3) && fittedPool.BlocksColumn(4,20,.5f,.5f),
            "the measured pool table keeps level felt, recessed pockets and clearance between the feet");
    }
}
