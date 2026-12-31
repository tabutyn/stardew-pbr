using StardewPBR;

internal static class TownDetailChecks
{
    static Structure Build(Design d,int w,int h)=>Builder.Make(d,w,h,Designs.Depth(d,w,h,0));

    internal static void Run(Action<bool,string> check)
    {
        foreach(bool right in new[]{false,true})
        {
            int fenceId=right?866:864;
            int[] ids={fenceId-64,fenceId-32,fenceId,fenceId,fenceId+32,fenceId+64};
            bool Has(int x,int y,int k)=>x==5 && (uint)y<ids.Length && ids[y]==k;
            check(TownFenceArt.JoinedEnd(ids[0],5,0,Has) && TownFenceArt.JoinedEnd(ids[4],5,4,Has) &&
                !TownFenceArt.JoinedEnd(ids[4],5,4,(x,y,k)=>k!=fenceId && Has(x,y,k)),
                "native fence ownership needs both corner stamps and a matching side continuation");
            int first=right?8:5;
            var ink=Enumerable.Range(0,96*16).Select(i=>(byte)(i%16>=first && i%16<first+4 ||
                (i/16<32 || i/16>=64) && (right?i%16<7:i%16>9)?1:0)).ToArray();
            var run=Builder.TownFenceReturn(right?Design.TownRight:Design.TownLeft,96,ink,ids);
            check(Enumerable.Range(0,ink.Length).All(i=>run.Hit(i%16,i/16,out _,out _)==(ink[i]!=0)) &&
                Enumerable.Range(4,60).All(d=>run.Column(first+1,run.RearDepth-1-d)==29 &&
                    run.Underside(first+1,run.RearDepth-1-d)==0) &&
                run.Column(right?4:13,run.RearDepth-34)==0 && run.WorldFaces.All(f=>f.CastsShadow),
                "both picket corners join a full-height return without a cross wall or a floating section");
        }
        var bed=Build(Design.TownPlanter,64,48);
        check(Enumerable.Range(3,42).All(x=>bed.Hit(x,21,out var z,out var n) && z==11 && n.Z>.99f)
            && bed.Column(56,31)==0 && bed.Column(38,31)>0,
            "the Town flower bed keeps one continuous contact until the shorter east end");
        var bench=Build(Design.TownBench,32,32);
        var side=Build(Design.TownSideBench,16,48);
        check(bench.Underside(16,7)==5.2f && bench.Underside(4,12)<1 &&
            side.Column(3,10)==15.5f && side.Column(10,10)==7.5f &&
            side.Underside(10,16)==5.5f && side.Underside(3,8)<1,
            "both orientations of park bench keep air below seats and legs on the path");
        var rail=Build(Design.TownPost,16,96);
        check(Enumerable.Range(0,5).All(i=>rail.Column(8,6+i*16)==19) &&
            rail.Column(8,13)==15 && rail.ColumnGap(8,13).Contains(9) && TownDetails.ReviewKey(Design.TownPost)==Design.TownRail,
            "both cemetery rails cross the side run with shadow gaps between rooted posts");
        var pickets=Build(Design.TownPanel,16,32);
        check(pickets.Column(4,2)>25 && pickets.Column(12,2)>25 && pickets.Column(8,2)<24 &&
            Build(Design.TownShort,16,32).Column(1,2)==0 && Build(Design.TownEnd,16,32).Column(15,2)==0,
            "wooden fence corners end on their actual side of the tile");
        check(Build(Design.TownSewer,32,32).Column(15,15)==1 &&
            Build(Design.TownGrave,16,32).Column(8,3)>22 && Build(Design.TownGraveSide,16,32).Column(8,4)>18,
            "the sewer lid lies flat while headstones stand on their narrow feet");
        byte[] Wood(Func<int,int,bool> ink)=>
            Enumerable.Range(0,16*32).Select(i=>ink(i%16,i/16)?(byte)1:(byte)0).ToArray();
        var cornerArt=Wood((x,y)=>x is >=3 and <=10 && y is >=10 and <=27 ||
            (x<3 || x>=13) && y is >=11 and <=14 || y is >=19 and <=23);
        var corner=Builder.TownFence(Design.TownRailFoot,cornerArt);
        int throughPost=corner.RearDepth-4;
        check(corner.NativeContacts && corner.Hit(1,12,out _,out _) && corner.Hit(14,12,out _,out _) &&
            !corner.Hit(12,12,out _,out _) && !corner.Hit(1,17,out _,out _) &&
            corner.Hit(1,21,out _,out _) && corner.ColumnGap(1,throughPost).Contains(11.5f),
            "the actual rail corner carries both cut beams and light can pass between them");
        var picketArt=Wood((x,y)=>(x is >=1 and <=7 or >=9 and <=15) && y>=2 ||
            y is >=6 and <=9 or >=23 and <=27);
        var nativePickets=Builder.TownFence(Design.MapTownFence,picketArt);
        check(nativePickets.Hit(4,2,out float picketCap,out _) && Math.Abs(picketCap-28.25f)<.01f &&
            nativePickets.RearDepth<=3,"Town pickets keep a shallow body and fold their bright tip onto a flat cap");
        check(Enumerable.Range(0,picketArt.Length).All(i=>
                nativePickets.Hit(i%16,i/16,out _,out _)==(picketArt[i]!=0)) &&
            nativePickets.Hit(8,7,out float crossRail,out _) && crossRail is >22 and <23 && nativePickets.Hit(4,7,out float postFront,out _) && postFront>crossRail+.9f &&
            !nativePickets.Hit(8,17,out _,out _) && nativePickets.WorldFaces.Any(f=>f.CastsShadow),
            "the two native pickets share painted rails and retain their open center gap");
        check(TownFenceArt.Ground(Design.TownRail,0,9,50,133,48) &&
            TownFenceArt.Ground(Design.TownRail,0,11,118,163,0) &&
            TownFenceArt.Ground(Design.TownRail,0,12,135,61,66) &&
            TownFenceArt.Ground(Design.TownRail,0,13,135,217,255) &&
            !TownFenceArt.Ground(Design.TownRail,0,12,90,51,34) &&
            TownFenceArt.Ground(Design.TownPanel,0,13,14,93,58) &&
            TownFenceArt.Ground(Design.TownPanel,0,13,77,116,195) &&
            !TownFenceArt.Ground(Design.TownPanel,0,13,132,80,37),
            "seasonal grass and snow at the fence feet stay on the ground while the wood remains upright");
        var endRun=new byte[16*64];
        for(int y=0;y<64;y++)
        for(int x=4;x<12;x++)endRun[y*16+x]=1;
        var longRail=Builder.TownFenceReturn(Design.TownPost,64,endRun,new[]{361,386,411,436});
        int RailColumn(int depth)=>longRail.RearDepth-depth-1;
        check(new[]{34,15,3}.All(d=>longRail.Column(8,RailColumn(d))==22) &&
            longRail.Column(3,RailColumn(24))==0 && longRail.Column(4,RailColumn(24))==21 && longRail.Column(8,RailColumn(24))==21 && longRail.ColumnGap(8,RailColumn(24)).Contains(12) &&
            longRail.Underside(8,RailColumn(3))==0 &&
            longRail.WorldFaces.All(f=>f.CastsShadow),
            "the north–south rail seats posts at the three authored crown rows and leaves air between beams");
        var returnArt=new byte[16*64];
        for(int y=0;y<64;y++)
        for(int x=0;x<16;x++)
            if(x is >=8 and <12 || x is >=2 and <8 && y<32 && (x != 3 || y != 17))
                returnArt[y*16+x]=1;
        var lantern=ModelLights.Lamps(Design.MapBlacksmith).Single();
        check(lantern.NightOnly && lantern.Position.Y>0 && lantern.Position.Z>33 &&
            ModelLights.Emits(Design.MapBlacksmith) && ModelLights.SignLight(new(40,245,255)).Z>120 &&
            ModelLights.SignLight(new(180,205,250))==default,
            "the smithy lantern clears its housing at night and only bright cyan sign letters emit");
        check(ShoreFit.Abutment(0xff26aff2)==ShoreFit.Contact.Land &&
            ShoreFit.Abutment(0xff6c8eab)==ShoreFit.Contact.Water && ShoreFit.Abutment(0)==ShoreFit.Contact.Water,
            "parapet ends preserve exposed dirt beside each abutment and the water under stone");
        var nativeReturn=Builder.TownFenceReturn(Design.TownRight,64,returnArt,new[]{740,772,866,866});
        check(nativeReturn.NativeContacts &&
            Enumerable.Range(0,returnArt.Length).All(i=>
                nativeReturn.Hit(i%16,i/16,out _,out _)==(returnArt[i]!=0)) &&
            nativeReturn.Column(5,nativeReturn.RearDepth-34)>0 &&
            nativeReturn.Column(5,nativeReturn.RearDepth-16)==0,
            "the east fence mounts its front cap on the authored joint and keeps openings in the paint");
        check(TownFenceArt.Ground(Design.TownPost,11*16,17*16+10,50,133,48) &&
            !TownFenceArt.Ground(Design.TownPost,11*16,16*16+10,50,133,48) &&
            TownFenceArt.Ground(Design.TownRight,4*16+5,24*16+13,14,93,58),
            "the lower grass stamp is removed from the front cap and pole foot only");
        var tire=Build(Design.TownTire,16,16);
        check(tire.Column(8,6)==0 && tire.Column(2,6)==4 && tire.Column(13,6)==4,
            "the tire's horizontal ring casts no shadow in the center");
        var span=Build(Design.TownBridge,128,32);
        check(TownDetails.BridgeTile(0,0,972) && TownDetails.BridgeTile(7,1,1013) &&
            !TownDetails.BridgeTile(3,0,975) && span.Underside(32,8)==9 &&
            span.Underside(96,8)==9 && span.Underside(64,8)==0,
            "both bridge fronts share open spans and a solid central foot");
        var duct=Build(Design.TownBoiler,80,48);
        var longDuct=Build(Design.TownBoiler,96,48);
        check(duct.Underside(28,13)>20 && duct.Column(28,13)>30 &&
            duct.Faces.Any(f=>f.Normal.Z>.4f && f.Normal.Y>.4f && f.A.X<40) &&
            duct.Hit(2,2,out _,out _) && !duct.Hit(3,2,out _,out _) &&
            duct.Hit(2,15,out _,out _) && !duct.Hit(3,15,out _,out _),
            "the smith's round duct has clearance underneath and follows the native three-column seams");
        check(longDuct.Hit(80,47,out float longFoot,out _) && longFoot<.8f &&
            duct.Hit(64,47,out float shortFoot,out _) && MathF.Abs(longFoot-shortFoot)<.001f &&
            !longDuct.Hit(73,46,out _,out _) && !duct.Hit(57,46,out _,out _) &&
            longDuct.Hit(80,25,out float raisedVent,out _) && longDuct.Hit(80,26,out float recessedVent,out _) &&
            raisedVent-recessedVent>1.5f,
            "both stock duct lengths share a grounded boiler, clear feet, and physically recessed vents");
        var van=Build(Design.MapMarketVan,64,128);
        check(van.Hit(9,80,out _,out _) && van.Hit(55,80,out _,out _) &&
            van.Hit(28,98,out float hood,out var flat) && hood==21 && flat.Z>.99f &&
            van.Hit(30,55,out _,out var roof) && roof.Z>.99f && !van.Hit(4,40,out _,out _) &&
            van.Hit(26,64,out _,out var front) && front.Y>.7f && front.Z>.4f &&
            van.Hit(14,100,out _,out var driver) && driver.X<-.2f &&
            van.Hit(48,100,out _,out var passenger) && passenger.X>.2f,
            "the two hood creases flank a flat center below the tilted glass and level cargo roof");
        check(new[]{90,94,99}.All(y=>van.Hit(19,y,out var leftFold,out _) &&
            van.Hit(44,y,out var rightFold,out _) && leftFold>21 && rightFold>21),
            "delivery van hood folds continue front to back on both sides of the windshield");
        var truck=Build(Design.TownPickup,64,112);
        int bedDepth=truck.RearDepth-58;
        check(truck.Column(32,bedDepth)==15 && truck.Column(7,bedDepth)>20 &&
            !truck.BlocksColumn(32,bedDepth,16,21) && truck.BlocksColumn(7,bedDepth,16,20),
            "the pickup bed keeps painted side rails around its open wooden cargo floor");
        var market=Build(Design.MapMarket,192,156);
        check(market.Hit(19,105,out _,out var left) && left.X<-.65f && left.Y>.65f &&
            market.Hit(48,107,out _,out var v) && v.X>.65f && v.Y>.65f &&
            !TownDetails.MarketInk(14,935) && !TownDetails.MarketInk(177,935) &&
            TownDetails.MarketInk(8,935) && TownDetails.MarketInk(184,935),
            "diagonal shopfront panels and triangular notch retain the paving on both sides");
        int ventDepth=market.RearDepth-45;
        float roofPlane=market.Column(50,ventDepth);
        check(Enumerable.Range(0,7).All(i=>MathF.Abs(market.Column(18+4*i,ventDepth)-roofPlane)<.0001f &&
                market.Column(20+4*i,ventDepth)-roofPlane is >3.3f and <3.6f) &&
            market.Hit(21,139,out _,out _) && !market.Hit(16,139,out _,out _) &&
            market.Hit(112,136,out _,out _) && !market.Hit(130,136,out _,out _) &&
            market.Hit(7,155,out _,out _),
            "Joja's seven vent slots open onto the roof and the façade footings leave the board separate");
        check(ModelLights.Emits(Design.MapMarket) && ModelLights.Lamps(Design.MapMarket).Count()==2 &&
            TownDetails.JoinBoard(116,969) && !TownDetails.JoinBoard(116,967) &&
            Build(Design.MapTownBin,16,32).Hit(11,13,out _,out var lid) && lid.Z>.99f,
            "two Joja lights, a separate recruitment board, and a flat town bin lid");
        var sam=Build(Design.MapSamHouse,128,164);
        var haley=Build(Design.MapHaleyHouse,127,159);
        check(sam.Hit(40,35,out _,out var slope) && slope.Z>.6f && sam.Hit(40,13,out _,out var stack) &&
            MathF.Abs(stack.Z)<.01f && sam.Hit(77,153,out _,out var wall) && wall.Y>.99f,
            "Sam's vertical chimney ends in the pitched roof above a flush wall");
        check(haley.Hit(116,13,out _,out var cap) && cap.Z>.99f &&
            MachinePaint.MetalTexel(Design.MapHaleyHouse,127,24,59) &&
            !MachinePaint.MetalTexel(Design.MapHaleyHouse,127,36,59) &&
            !MachinePaint.MetalTexel(Design.MapHaleyHouse,127,27,67) &&
            MachinePaint.MetalTexel(Design.MapHaleyHouse,127,29,67),
            "the sun has a limited brass finish and the wide chimney has a top face");
        int HaleyColumn(int depth)=>haley.RearDepth-depth-1;
        check(!haley.BlocksColumn(24,HaleyColumn(9),0,4) &&
            !haley.Hit(120,149,out _,out _) &&
            haley.Hit(91,148,out float soil,out var soilNormal) && soilNormal.Z>.99f && MathF.Abs(soil-7)<.0001f &&
            haley.Hit(111,148,out float planterLip,out var lip) && lip.Z>.99f && MathF.Abs(planterLip-8.3f)<.0001f,
            "the flat doorstep is clear and the window planter has a recessed soil surface and raised rim");
        var clinic=Build(Design.MapClinicShops,239,163);
        check(clinic.Hit(13,98,out _,out var pitch) && pitch.X<-.6f && pitch.Z>.6f &&
            clinic.Hit(196,60,out _,out var flue) && flue.Y>.99f &&
            clinic.Hit(47,73,out float west,out _) && clinic.Hit(75,77,out float east,out _) && west==east,
            "clinic return continues the pitch, dormer shelf stays level and chimney stands clear");
        check(clinic.Hit(37,48,out var aWest,out var nWest) && nWest.Z>.6f &&
            clinic.Hit(73,48,out var aEast,out var nEast) && nEast.Z>.6f &&
            clinic.Hit(55,48,out var clinicWindow,out var facade) && facade.Y>.99f && clinicWindow>Math.Max(aWest,aEast)+8,
            "both painted roof strips clear the blue clinic window below the wide gable");
        check(clinic.Hit(3,62,out var clinicCap,out var capN) && capN.Z>.99f &&
            clinic.Hit(28,62,out var clinicSeam,out _) && Math.Abs(clinicSeam-clinicCap)<.15f &&
            clinic.Hit(29,62,out var rising,out var roofN) && rising>clinicSeam && roofN.X<-.5f,
            "the west return reaches the clicked clinic roof seam before the rising shingles resume");
        var panes=clinic.WorldFaces.Where(f=>!f.CastsShadow).ToArray();
        var clinicPlant=TownNative.Attach(clinic,Design.MapClinicShops,(x,y)=>(x,y) switch {
            (170,93)=>0xff12b971u,(175,101)=>0xff383193u,_=>0xffb78155u
        });
        check(panes.Length==10 && panes.All(f=>f.Normal.Y>.99f) &&
            clinicPlant.Hit(170,93,out float leaf,out _) && leaf>64 &&
            clinicPlant.WorldFaces.Length>clinic.WorldFaces.Length &&
            clinicPlant.WorldFaces.Count(f=>!f.CastsShadow)==10,
            "the five glazed balcony panels admit light and the painted leaves share the railing's mesh");
        var manor=Build(Design.MapMayorHouse,144,223);
        check(manor.Hit(36,94,out _,out var joint) && joint.Z>.6f &&
            manor.Hit(48,185,out _,out var entry) && entry.Y>.99f &&
            manor.Hit(107,54,out _,out var chimney) && chimney.Y>.99f,
            "manor entrance pitch meets the roof without a vertical step at the marked join");
        var can=Build(Design.MapTownBin,16,32);
        check(Enumerable.Range(10,9).All(y=>can.Hit(8,y,out float h,out var n) && h==12.5f && n.Z>.99f)
            && !can.Hit(8,8,out _,out _) && can.Hit(8,21,out _,out var binWall) && binWall.Y>.9f,
            "the 46/78 can lid stays flat across its painted diameter and returns to vertical stripes");
        var canInk=new byte[16*32];
        for(int y=0;y<32;y++)
        for(int x=0;x<16;x++)
        {
            float across=(x-7.5f)/7.8f,along=(y-14.5f)/4.7f;
            if(across*across+along*along<=1 || y>=16 && x is >=1 and <=14)canInk[y*16+x]=1;
        }
        var nativeCan=Builder.TownBin(canInk,(x,y)=>x%2==0?0xffbcc9d4u:0xff433c3cu);
        int canHandle=nativeCan.RearDepth-5;
        check(!nativeCan.Hit(15,26,out _,out _) && nativeCan.Hit(8,16,out float lidTop,out var flatLid) &&
            MathF.Abs(lidTop-12.5f)<.0001f && flatLid.Z>.99f &&
            nativeCan.Column(8,canHandle)>14 &&
            nativeCan.ColumnGap(8,canHandle).Contains(13) &&
            nativeCan.WorldFaces.All(f=>f.CastsShadow) &&
            TownBinArt.GroundShade(224,42,0xff0b0e13u) &&
            TownBinArt.GroundShade(224,43,0xff01040au) &&
            !TownBinArt.GroundShade(224,41,0xff0b0e13u) &&
            !TownBinArt.GroundShade(224,43,0xff222222u),
            "the native can has a fitted lid and open handle, and its painted shade stays on the ground");
        var wide=Build(Design.TownBench,64,32);
        check(wide.Column(2,7)==bench.Column(2,7) && wide.Column(4,7)==bench.Column(4,7) &&
            wide.Underside(32,7)==5.2f && wide.Column(32,7)==6.75f && wide.Underside(59,12)<1,
            "the four-tile bench adds planks between the same measured armrests");
        var slats=new byte[32*32];
        for(int y=9;y<31;y++)
        for(int x=1;x<31;x++)
            if(y<14 || y is >=18 and <=25 ||
               y<18 && (x<8 || x>=24 || x is 9 or 10 or 13 or 14) ||
               y>=26 && (x is >=3 and <=5 or >=27 and <=29))
                slats[y*32+x]=1;
        var fittedBench=Builder.TownHardware(Design.TownBench,32,32,slats);
        check(fittedBench.NativeContacts &&
            Enumerable.Range(0,slats.Length).All(i=>fittedBench.Hit(i%32,i/32,out _,out _)==(slats[i]!=0)) &&
            fittedBench.Hit(12,20,out float seatTop,out var seatNormal) && seatTop is >6.45f and <=6.75f && seatNormal.Z>.9f &&
            fittedBench.WorldFaces.All(f=>f.CastsShadow),
            "the full Town bench keeps the authored slat holes, flat seat and grounded narrow legs in the shadow mesh");
        byte[] SideArt(bool mirror)
        {
            var mask=new byte[16*48];
            for(int y=8;y<=46;y++)
            for(int x=1;x<=14;x++)
                if(y<=15 && x<=4 || y==15 && x is >=6 and <=13 ||
                   y is >=16 and <=42 && (y!=21 || x is <=4 or 6 or 7 or 8 or 11 or 12 or 13) ||
                   y>=43 && (x is >=3 and <=5 or >=12 and <=14))
                    mask[y*16+(mirror?15-x:x)]=1;
            return mask;
        }
        check(new[]{false,true}.All(mirror=>
        {
            var paint=SideArt(mirror);
            var fitted=Builder.TownHardware(mirror?Design.TownRightBench:Design.TownSideBench,16,48,paint);
            return fitted.NativeContacts && fitted.WorldFaces.All(f=>f.CastsShadow) &&
                fitted.Hit(mirror?5:10,36,out float arm,out _) && arm>=10 &&
                fitted.Hit(mirror?13:2,8,out _,out _) && !fitted.Hit(mirror?10:5,21,out _,out _) &&
                Enumerable.Range(0,paint.Length).All(i=>fitted.Hit(i%16,i/16,out _,out _)==(paint[i]!=0));
        }),"both native side benches support the painted lips, gaps and feet at the game camera angle");
        var picnic=Build(Design.TownPicnic,48,48);
        var pot=Build(Design.TownPicnicPot,16,32);
        check(picnic.Hit(24,15,out float rearSeat,out var rearFlat) && rearSeat==5.5f && rearFlat.Z>.99f &&
            picnic.Hit(24,28,out float tableTop,out var horizontal) && tableTop==8.75f && horizontal.Z>.99f &&
            picnic.Hit(24,40,out float seat,out var frontFlat) && seat==5.5f && frontFlat.Z>.99f &&
            pot.Underside(8,6)==picnic.Column(24,21) && picnic.Underside(24,21)>4,
            "picnic seats share a level below the flat top and the separate pot rests on the top");
        byte[] picnicPaint=Enumerable.Range(0,48*48).Select(i=>
        {
            int x=i%48,y=i/48;
            return y is >=14 and <44 && (y!=14 || x is >=3 and <45) ||
                y is >=44 and <=46 && (x is >=3 and <=5 or >=42 and <=44)?(byte)1:(byte)0;
        }).ToArray();
        var boards=Builder.FitTownPicnic(picnicPaint,false);
        var snowBoards=Builder.FitTownPicnic(picnicPaint,true);
        check(boards.WorldFaces.All(f=>f.CastsShadow) &&
            Enumerable.Range(0,picnicPaint.Length).All(i=>boards.Hit(i%48,i/48,out _,out _)==(picnicPaint[i]!=0)) &&
            boards.Hit(24,23,out float timberTop,out _) && timberTop==8.75f &&
            boards.Hit(24,26,out float seam,out _) && seam<timberTop &&
            snowBoards.Hit(24,26,out float coveredSeam,out _) && coveredSeam>timberTop &&
            !boards.BlocksColumn(24,boards.RearDepth-10,1,5),
            "picnic boards retain their native seams, snow cover and open space below the table");
        var snowPot=TownNative.Attach(pot,Design.TownPicnicPot,(x,y)=>
            x is >=3 and <=12 && y is >=1 and <=6?0xfffbfbf9u:0);
        var vinePot=TownNative.Attach(pot,Design.TownPicnicPot,(x,y)=>
            x==3 && y is >=0 and <=6?0xff07672du:0);
        check(pot.Hit(8,6,out float emptyBowl,out var potFloor) && emptyBowl<14 && potFloor.Z>.99f &&
            snowPot.Hit(8,6,out float snowHeight,out _) && snowHeight>15 &&
            snowPot.Underside(8,6)==8.75f && vinePot.Hit(3,1,out _,out _) && !pot.Hit(3,1,out _,out _) &&
            TownNative.PotShade(Design.TownPicnicPot,12,31,27,15),
            "the picnic pot stays hollow or gains its painted vine or snow above the same tabletop support");
        var blueBox=Build(Design.TownPlantedBox,16,32);
        var planted=TownNative.Attach(blueBox,Design.TownPlantedBox,(x,y)=>
            x is >=7 and <=10 && y is >=8 and <=21?0xff229112u:0);
        var snowBox=TownNative.Attach(blueBox,Design.TownPlantedBox,(x,y)=>
            x is >=3 and <=12 && y is >=14 and <=20?0xfffbfbf9u:0);
        check(blueBox.Column(8,4)==3.55f && !blueBox.Hit(8,11,out _,out _) &&
            planted.Hit(8,11,out float growth,out _) && growth>9 && !planted.Hit(3,11,out _,out _) &&
            snowBox.Hit(8,15,out float snowCap,out _) && snowCap>7 &&
            TownNative.PotShade(Design.TownPlantedBox,11,19,14,11) &&
            !TownNative.PotShade(Design.TownPlantedBox,11,38,56,84),
            "the blue planter keeps open soil, exact growth, and a separate snow cap without raised ground shade");
        var wideSnow=TownNative.Attach(blueBox,Design.TownPlantedBox,(x,y)=>
            y==16 && x is 0 or 15?0xffffaa51u:
            x is >=3 and <=12 && y is >=14 and <=20?0xfffbfbf9u:0);
        check(wideSnow.Hit(0,16,out _,out _) && wideSnow.Hit(15,16,out _,out _) &&
            !wideSnow.Hit(0,15,out _,out _) && !snowBox.Hit(0,16,out _,out _) &&
            ReferenceEquals(wideSnow.Faces,wideSnow.WorldFaces),
            "only the fully painted planter snow shoulders extend to the outside pixels");
        var rosePot=Build(Design.TownPot,16,32);
        var rose=TownNative.Attach(rosePot,Design.TownPot,(x,y)=>
            x is 7 or 8 && y is >=3 and <=21?0xff178522u:0);
        check(rose.Hit(7,6,out float roseCrown,out _) && roseCrown>16 && !rose.Hit(5,8,out _,out _) &&
            rosePot.Hit(7,26,out float ceramic,out _) && ceramic<6 &&
            TownNative.PotShade(Design.TownPot,12,19,14,11),
            "the clay pot follows the painted plant and keeps the darker floor shade below the vessel");
        var curb=TownNative.Attach(Build(Design.TownCoping,48,16),Design.TownCoping,(x,y)=>
            (x is >=4 and <10 && y>=12 || x is >=10 and <39 && y>=4 ||
             x is >=39 and <45 && y>=10)?0xff997755u:0);
        check(curb.Hit(20,4,out _,out _) && curb.Hit(41,10,out _,out _) &&
            !curb.Hit(41,8,out _,out _) && !curb.Hit(1,12,out _,out _),
            "the raised stone course fits through the curved ends without spilling onto turf");
        var returnOnly=Build(Design.TownRight,16,48);
        var returnWithCap=TownNative.Attach(returnOnly,Design.TownRight,(x,y)=>
            (x is >=2 and <8 && y<32 || x is >=8 and <12)?0xff997755u:0);
        check(!returnOnly.Hit(4,14,out _,out _) && returnWithCap.Hit(4,14,out _,out _) &&
            !returnWithCap.Hit(4,34,out _,out _) && returnWithCap.Hit(9,34,out _,out _),
            "the end of a side fence is present only where the upright cap is actually painted");
        var arch=TownNative.Attach(span,Design.TownBridge,(x,y)=>
            y>=4 && (x is <14 or >=50 || y<23)?0xffbb8877u:0);
        check(arch.Underside(32,8)==9 && arch.Underside(64,8)==0 &&
            arch.Hit(32,4,out _,out _) && !arch.Hit(32,23,out _,out _) && arch.Hit(64,31,out _,out _) &&
            arch.Hit(13,31,out _,out _) && !arch.Hit(14,31,out _,out _) &&
            arch.Hit(50,31,out _,out _) && !arch.Hit(49,31,out _,out _),
            "the native arch keeps the last ground pixel at each toe and leaves the span open");
        byte[] railPaint=new byte[128*16];
        for(int y=1;y<16;y++)Array.Fill(railPaint,(byte)1,y*128+5,118);
        var deckRail=Builder.FitBridgeRail(railPaint,(_,y)=>y==6?0xff72bde1u:0xff6c8eabu);
        check(TownDetails.BridgeRailTile(0,940) && TownDetails.BridgeRailTile(3,945) &&
            !TownDetails.BridgeRailTile(3,943) && !TownDetails.BridgeRailStone(0xff1fa8e8u) &&
            TownDetails.BridgeRailStone(0xffb9ccdcu) &&
            deckRail.Hit(50,2,out float farCoping,out var railNormal) &&
            deckRail.Hit(50,5,out float nearCoping,out _) && railNormal.Z>.99f &&
            farCoping==nearCoping && deckRail.Hit(50,15,out float deckToe,out _) &&
            deckToe<1 && deckRail.WorldFaces.All(f=>f.CastsShadow),
            "the native bridge rail has a level coping and a solid stone face down to the deck");
        check(!TownDetails.ArchStone(12*16,31*16,0xff1fa8e8) &&
            !TownDetails.ArchStone(21*16,31*16,0xff26aff2) &&
            TownDetails.ArchStone(12*16+9,31*16,0xff6c8eab) &&
            TownDetails.ArchStone(12*16+9,31*16,0xff688a7d) &&
            TownDetails.ArchStone(21*16,31*16,0xff7f8378) &&
            !TownDetails.ArchStone(21*16,31*16,0xffffffc7) &&
            !TownDetails.ArchStone(13*16,31*16,0x59110819),
            "arch corners keep sand and transparent shadow off the raised stone");
        int Floor(int x,int y)=>x<52 || x>56 || y<102 || y>107?-1:x is 52 or 56?905:y==102?970:y==107?969:909;
        int Rail(int x,int y)=>x==52 && y is >=102 and <=105?905:-1;
        int Cap(int x,int y)=>y==106?x==52?905:x==56?906:-1:-1;
        check(Enumerable.Range(0,25).All(i=>TownDetails.BridgeDeckTile(52+i%5,102+i/5,Floor,Rail,Cap)) &&
            !TownDetails.BridgeDeckTile(54,104,Floor,Rail,(_,_)=>-1) &&
            !TownDetails.BridgeDeckTile(53,107,Floor,Rail,Cap),
            "the five by five south crossing carries deck over water, excluding its ground landing");
        int BridgeFloor(int x,int y)=>x==3 && y is 53 or 54?909:-1;
        int BridgeWall(int x,int y)=>x==3?(y==52?945:y==55?1009:-1):-1;
        int BridgeFront(int x,int y)=>x==3 && y==54?977:-1;
        check(TownDetails.BridgeDeckTile(3,53,BridgeFloor,BridgeWall,BridgeFront) &&
            TownDetails.BridgeDeckTile(3,54,BridgeFloor,BridgeWall,BridgeFront) &&
            !TownDetails.BridgeDeckTile(3,55,BridgeFloor,BridgeWall,BridgeFront) &&
            !TownDetails.BridgeDeckTile(3,53,BridgeFloor,BridgeWall,(_,_)=>974),
            "both pavement rows belong to a floating deck only when the stone rails and arch match");
        var slide=Build(Design.MapTownSlide,80,80);
        var fitted=TownNative.Attach(slide,Design.MapTownSlide,(x,y)=>
            x==18 && y==52?0xff2233bbu:0xffbb7711u);
        check(fitted.Hit(18,52,out float knob,out _) && fitted.Hit(19,52,out float panel,out _) &&
            knob>panel+1 && fitted.WorldFaces.All(t=>!t.CastsShadow),
            "colored climbing grip stands proud of the blue panel and shares its shadow policy");
        const int play=80;
        bool Chute(int x,int y)=>x>=32 && y>=Math.Min(68,x-9) && y<Math.Min(77,x+6);
        uint SlidePaint(int x,int y)=>Chute(x,y)?0xff1bd9ffu:
            x is >=2 and <31 && y>=17?0xffc3790cu:
            x is >=33 and <=35 && y is >=44 and <76?0xff554f4eu:0;
        byte[] Mask(Func<int,int,uint> art)=>Enumerable.Range(0,play*play)
            .Select(i=>art(i%play,i/play)==0?(byte)0:(byte)1).ToArray();
        var slideInk=Mask(SlidePaint);
        var nativeSlide=Builder.FitTownPlayground(Design.MapTownSlide,slideInk,SlidePaint);
        int underChute=nativeSlide.RearDepth-12;
        check(Enumerable.Range(0,slideInk.Length).All(i=>
                nativeSlide.Hit(i%play,i/play,out _,out _)==(slideInk[i]!=0)) &&
            nativeSlide.Hit(45,36,out float chuteLip,out _) && nativeSlide.Hit(45,43,out float chuteFloor,out _) &&
            chuteLip-chuteFloor>2 && nativeSlide.Hit(78,75,out float chuteExit,out _) && chuteExit<2 &&
            nativeSlide.Underside(45,underChute)>20 && !nativeSlide.BlocksColumn(45,underChute,0,18) &&
            nativeSlide.WorldFaces.All(t=>t.CastsShadow),
            "the painted chute has both lips and a trough, an open underside, and a low curved exit");
        check(Builder.SlideLip(27)==47 && Builder.SlideLip(77)<2 &&
            Enumerable.Range(27,51).All(x=>Builder.SlideLip(x)-Builder.SlideLip(x+1) is >=0 and <1.1f),
            "the playground slide joins the deck and runout continuously with a rounded half-pipe");
        uint SwingPaint(int x,int y)=>((x is >=2 and <=5 or >=75 and <=78) && y is >=4 and <75 ||
            x is >=2 and <=78 && y is >=4 and <=8 ||
            x is 17 or 30 or 49 or 62 && y is >=9 and <=57 ||
            x is >=17 and <=30 or >=49 and <=62 && y is >=57 and <61)?0xff776c6fu:0;
        var swingInk=Mask(SwingPaint);
        var nativeSwing=Builder.FitTownPlayground(Design.MapTownSwings,swingInk,SwingPaint);
        int crossbar=nativeSwing.RearDepth-7;
        check(Enumerable.Range(0,swingInk.Length).All(i=>
                nativeSwing.Hit(i%play,i/play,out _,out _)==(swingInk[i]!=0)) &&
            nativeSwing.BlocksColumn(3,crossbar,0,1) && nativeSwing.Column(40,crossbar)>63 &&
            !nativeSwing.BlocksColumn(40,crossbar,10,60) && nativeSwing.WorldFaces.All(t=>t.CastsShadow),
            "the measured swing set casts from the rooted posts and bar while the spaces between the seats stay open");
        check(TownNative.PlaygroundSand(146,179,203,39) &&
            TownNative.PlaygroundSand(186,105,62,39) &&
            !TownNative.PlaygroundSand(78,79,85,39) && !TownNative.PlaygroundSand(146,179,203,38),
            "only the sand and snow in the lower playground stamps stay at ground level");
        var pots=Build(Design.TownPots,48,48);
        var plant=TownNative.Attach(pots,Design.TownPots,(x,y)=>x==10 && y==13?0xff118822u:0);
        check(MathF.Abs(pots.Column(14,20)-10.85f)<.001f &&
            MathF.Abs(pots.Column(34,12)-5.7f)<.001f && MathF.Abs(pots.Column(36,22)-5.6f)<.001f &&
            !pots.Hit(10,13,out _,out _) && plant.Hit(10,13,out _,out _),
            "the spring display has three separate open vessels and growth at the painted leaf tip");
        uint SummerDisplay(int x,int y)=>(x,y) switch {
            (22,0)=>0xff213d8eu,(6,0)=>0xff263a25u,
            _ when y<=35 && x is (>=6 and <=10) or (>=21 and <=25) or (>=37 and <=41)=>0xff225db7u,
            _=>0
        };
        var palms=TownNative.Attach(pots,Design.TownPots,SummerDisplay);
        check(palms.Hit(8,8,out float westPalm,out _) && westPalm>27 &&
            palms.Hit(24,10,out float centerPalm,out _) && centerPalm>26 &&
            !palms.Hit(16,20,out _,out _) && palms.Hit(39,10,out _,out _),
            "the summer atlas fits three tall palm trunks with air between them");
        var harvest=TownNative.Attach(pots,Design.TownPots,(x,y)=>(x,y) switch {
            (29,15)=>0xff41bdedu,(12,17)=>0xff63f3fau,_=>0
        });
        check(harvest.Hit(10,14,out float rearBale,out var hayTop) && rearBale>8 && hayTop.Z>.99f &&
            harvest.Hit(31,27,out _,out var frontBale) && frontBale.Z>.99f &&
            harvest.Column(24,15)==0 && harvest.Hit(8,36,out _,out _) && harvest.Hit(42,18,out _,out _),
            "the fall display seats two offset hay bales and two round pumpkins separately");
        var winterTree=TownNative.Attach(pots,Design.TownPots,(x,y)=>(x,y) switch {
            (22,0)=>0xff027dffu,(29,15)=>0xff3d4f00u,
            _ when x is >=5 and <=42 && y<46=>0xff394f00u,_=>0
        });
        check(winterTree.Hit(24,12,out _,out _) && !winterTree.Hit(2,18,out _,out _) &&
            winterTree.RearDepth>20 && winterTree.WorldFaces.Any(f=>f.A.Z==0 && f.A.X>21 && f.A.X<24) &&
            winterTree.WorldFaces.Any(f=>f.A.Y< -18 && f.CastsShadow),
            "the decorated winter tree anchors one trunk and gives its painted canopy real shadow depth");
        var capTile=GroundTiers.Pave(48,16,null,new(){(6,838,false),(8,838,false)},
            (_,_,_,_)=>0xff5c7a92u,new(){6});
        check(capTile[8*49+8]==76 && capTile[8*49+40]==12,
            "a dressed upper return elevates only the paving directly below it and keeps stone relief");
        check(ModelLights.JojaPanel(88,79) && !ModelLights.JojaPanel(88,90) &&
            ModelLights.Lamps(Design.MapMarket).All(l=>l.Tint.Z>l.Tint.Y && l.Tint.Y>1),
            "the bright cool Joja spill excludes the sign face and reaches the wall under it");
        var patio=Build(Design.TownChair,16,32);
        check(patio.Hit(7,5,out _,out _) && patio.Hit(6,12,out _,out _) &&
            !patio.Hit(7,12,out _,out _) && patio.Hit(7,26,out _,out _) &&
            !patio.Hit(7,29,out _,out _) && patio.Hit(2,30,out _,out _),
            "the patio chair has a rounded crown, slotted back and separate legs below the painted front rail");
        byte[] signInk=new byte[16*32];
        for(int y=10;y<=21;y++)Array.Fill(signInk,(byte)1,y*16+(y is 10 or 21?2:0),y is 10 or 21?12:16);
        var dogSign=Builder.FitTownDogSign(signInk);
        check(dogSign.Hit(8,11,out float topNote,out _) && dogSign.Hit(8,20,out float bottomNote,out _) &&
            topNote-bottomNote>8.8f && !dogSign.Hit(0,10,out _,out _) &&
            dogSign.WorldFaces.All(f=>new[]{f.A.Y,f.B.Y,f.C.Y}.All(y=>y is >=-1.71f and <=0)) &&
            dogSign.WorldFaces.All(f=>f.CastsShadow),
            "both original plaque halves seat against the pickets across one thin painted face");
        byte[] yardPotInk=new byte[256];
        for(int y=2;y<=11;y++)Array.Fill(yardPotInk,(byte)1,y*16+2,12);
        for(int y=12;y<16;y++)Array.Fill(yardPotInk,(byte)1,y*16+5,6);
        var yardPlant=Builder.FitTownYardPot(yardPotInk,(_,y)=>y<=9?0xff0a6338u:0xff344bb0u);
        var yardSnow=Builder.FitTownYardPot(yardPotInk,(_,y)=>y<=9?0xfffbfbf9u:0xff1c1947u);
        check(yardPlant.Hit(3,2,out float lowLeaf,out _) && yardSnow.Hit(3,2,out float snowDome,out _) &&
            lowLeaf>snowDome+3 && yardPlant.Hit(8,15,out float clayBase,out _) && clayBase<.9f &&
            !yardPlant.Hit(4,15,out _,out _),
            "the yard planter keeps its individual leaves, blue snow dome and narrow seated terracotta base");
        var table=Build(Design.TownTable,16,32);
        check(table.Hit(7,8,out _,out _) && !table.Hit(7,6,out _,out _) &&
            table.Hit(3,19,out float top,out var tabletop) && top==7.5f && tabletop.Z>.99f &&
            table.Hit(3,30,out _,out _) && !table.Hit(7,27,out _,out _),
            "the bottle rises from the amber tabletop and the opening between its legs stays clear");
        var tableBottleInk=new byte[16*32];
        for(int y=8;y<15;y++)tableBottleInk[y*16+7]=1;
        for(int y=15;y<=24;y++)Array.Fill(tableBottleInk,(byte)1,y*16+1,14);
        for(int y=25;y<31;y++)
        {
            Array.Fill(tableBottleInk,(byte)1,y*16+2,3);
            Array.Fill(tableBottleInk,(byte)1,y*16+11,3);
        }
        var paintedBottle=Builder.FitPatioBottle(tableBottleInk,(x,y)=>
            x is >=6 and <=9 && y>=13 && y<=21?0xff45d831:0xff61aee3);
        check(paintedBottle.Hit(7,8,out float bottleTop,out _) &&
            paintedBottle.Hit(2,18,out float bareTable,out var patioTop) &&
            bottleTop>bareTable+9 && patioTop.Z>.99f &&
            !paintedBottle.Hit(6,12,out _,out _) && !paintedBottle.BlocksColumn(8,4,0,5) &&
            ReferenceEquals(paintedBottle.WorldFaces,paintedBottle.Faces),
            "the photographed bottle neck, amber tabletop and separated metal legs cast from their own surfaces");
        var snowyTableInk=(byte[])tableBottleInk.Clone();
        Array.Clear(snowyTableInk,0,16*14);
        Array.Fill(snowyTableInk,(byte)1,16*14+3,10);
        var snowyTable=Builder.FitPatioBottle(snowyTableInk,(_,y)=>y<=23?0xffffbd65u:0xff504326u);
        check(snowyTable.Hit(7,14,out float snowEdge,out _) && snowEdge>8.5f &&
            !snowyTable.Hit(7,8,out _,out _),"the native winter table has its blue snow edge with no green bottle shadow");
        var kennelInk=new byte[16*32];
        for(int y=5;y<31;y++)Array.Fill(kennelInk,(byte)1,y*16+1,14);
        var kennelFit=Builder.FitTownKennel(kennelInk,(x,y)=>
            x is >=4 and <=11 && y is >=17 and <=28?0xff161c34:0xff2656b7);
        check(kennelFit.Hit(8,21,out float depthInside,out _) &&
            kennelFit.Hit(2,21,out float depthPost,out _) && depthInside<depthPost-4 &&
            !kennelFit.BlocksColumn(8,10,3,6) &&
            TownNative.HardwareInset(Design.TownBoiler,96,79,26,0xff1a202c)<-1 &&
            TownNative.HardwareInset(Design.TownBoiler,96,35,26,0xff1a202c)==0 &&
            TownNative.HardwareInset(Design.MapMarketVan,64,32,81,0xfffbdd48)<-1 &&
            TownNative.HardwareInset(Design.TownPickup,64,32,28,0xff223872)==0 &&
            TownNative.HardwareInset(Design.TownPickup,64,40,15,0xff223872)==0,
            "the kennel doorway, boiler vents and native glass recess without lowering the cargo planks");
        var stump=Build(Design.TownStump,16,32);
        check(stump.Hit(8,9,out float cut,out var cutNormal) && cut>15 && cutNormal.Z>.99f &&
            new[]{1,8,14}.All(x=>stump.Hit(x,31,out float toe,out _) && toe<.8f),
            "the Town stump's cut is level and its three lowest toes meet the ground independently");
        var stone=Build(Design.TownPebble,16,16);
        check(stone.Hit(7,6,out float pebble,out var crown) && pebble is >1 and <4 && crown.Z>.6f &&
            !stone.Hit(2,7,out _,out _) && !stone.Hit(8,12,out _,out _) &&
            TownNative.PebbleStone(135,217,255) && TownNative.PebbleStone(97,79,73) &&
            !TownNative.PebbleStone(242,131,58) && !TownNative.PebbleStone(68,163,24),
            "the tiny rock has a rounded cap while fall leaves and summer grass belong to the ground");
        byte[] SmallArt(int height,Func<int,int,bool> ink)=>
            Enumerable.Range(0,16*height).Select(i=>ink(i%16,i/16)?(byte)1:(byte)0).ToArray();
        var stumpArt=SmallArt(32,(x,y)=>y is >=8 and <28 && x is >=5 and <=12 ||
            y is >=18 and <=24 && x is >=2 and <=4 ||
            y is >=20 and <=25 && x is >=13 and <=14 ||
            y is >=27 and <=29 && x is >=1 and <=14 ||
            y>=30 && x is >=1 and <=3 or >=7 and <=9 or >=12 and <=14);
        var nativeStump=Builder.TownHardware(Design.TownStump,16,32,stumpArt);
        bool Exact(Structure mesh,byte[] paint)=>
            mesh.NativeContacts && mesh.WorldFaces.All(f=>f.CastsShadow) &&
            Enumerable.Range(0,paint.Length).All(i=>mesh.Hit(i%16,i/16,out _,out _)==(paint[i]!=0));
        check(Exact(nativeStump,stumpArt) &&
            nativeStump.Hit(8,9,out float sawCut,out var endGrain) && sawCut>16 && endGrain.Z>.99f &&
            new[]{2,8,13}.All(x=>nativeStump.Hit(x,31,out float tip,out _) && tip<.5f),
            "the measured stump's cut plane and separate ground toes are the same faces that cast");
        var chipArt=SmallArt(16,(x,y)=>y is >=4 and <=8 && x is >=3 and <=11 ||
            y==9 && x is 5 or 7 or 9 || y==10 && x is 5 or 9);
        var nativePebble=Builder.TownHardware(Design.TownPebble,16,16,chipArt);
        check(Exact(nativePebble,chipArt) &&
            nativePebble.Hit(7,6,out float crownHeight,out var crownNormal) && crownHeight>3 && crownNormal.Z>.9f &&
            nativePebble.Hit(9,10,out float chipHeight,out _) && chipHeight<crownHeight,
            "the rounded low stone includes only the native chips and leaves the perforated edge open");
        var pairPaint=SmallArt(32,(x,y)=>y>8 || y==8 && x is >=1 and <15);
        var cratePaint=SmallArt(16,(x,y)=>y>0 || x is >=1 and <15);
        var cratePair=Builder.TownHardware(Design.TownPair,16,32,pairPaint);
        var singleCrate=Builder.TownHardware(Design.TownParcel,16,16,cratePaint);
        check(Exact(cratePair,pairPaint) && Exact(singleCrate,cratePaint) &&
            cratePair.Hit(4,16,out float leftLid,out var flatLidNormal) && flatLidNormal.Z>.99f &&
            cratePair.Hit(12,16,out float rightLid,out _) && leftLid==rightLid &&
            cratePair.Hit(7,16,out float lidJoin,out _) && lidJoin<leftLid-.2f &&
            cratePair.RearDepth<20 && singleCrate.RearDepth<13,
            "native crate lids retain the recessed middle join, flat panels and upright rear edge in shadow rays");
        var mailArt=SmallArt(32,(x,y)=>x==2 && y<10 || x is >=3 and <=13 && y is >=1 and <=13 ||
            x is >=6 and <=10 && y>=14 && y<31);
        var mailbox=Builder.TownHardware(Design.TownMail,16,32,mailArt);
        check(Exact(mailbox,mailArt) && mailbox.Hit(2,5,out _,out _) &&
            mailbox.Hit(8,9,out float slot,out _) && mailbox.Hit(13,9,out float trim,out _) && trim-slot>1 &&
            mailbox.Hit(8,30,out float postFoot,out _) && postFoot<.75f,
            "the native mailbox has a separate flag, a recessed mouth and a planted post");
        var tireArt=SmallArt(16,(x,y)=>
            MathF.Pow((x-7.5f)/7.9f,2)+MathF.Pow((y-7.5f)/7.9f,2)<=1 &&
            MathF.Pow((x-7.5f)/3f,2)+MathF.Pow((y-7.5f)/2.7f,2)>1);
        var nativeTire=Builder.TownHardware(Design.TownTire,16,16,tireArt);
        check(Exact(nativeTire,tireArt) && !nativeTire.Hit(8,7,out _,out _) &&
            nativeTire.Hit(8,2,out float tread,out _) && tread>2 &&
            TownNative.TireShade(0xff0b0e13u) && TownNative.TireShade(0xff08040du) &&
            TownNative.TireShade(0xff01040au) && !TownNative.TireShade(0xff202a2eu),
            "the tire follows both painted rubber edges and the seasonal dark stamp stays on the soil");
        var planterPaint=Enumerable.Range(0,64*48).Select(i=>
            i%64<48 || i/64<31?(byte)1:(byte)0).ToArray();
        var nativeBed=Builder.FitTownPlanter(planterPaint,(x,y)=>
            x is >=20 and <=27 && y is >=4 and <=12?0xff3df715u:0xff030347u);
        var snowBed=Builder.FitTownPlanter(planterPaint,(_,_)=>0xfffffffd);
        check(nativeBed.NativeContacts && nativeBed.WorldFaces.All(f=>f.CastsShadow) &&
            Enumerable.Range(0,planterPaint.Length).All(i=>nativeBed.Hit(i%64,i/64,out _,out _)==(planterPaint[i]!=0)) &&
            nativeBed.Hit(1,17,out float boxRim,out _) && nativeBed.Hit(24,17,out float boxSoil,out _) && boxRim-boxSoil>3 &&
            nativeBed.Hit(23,8,out float flower,out _) && snowBed.Hit(23,8,out float frost,out _) && flower>frost+2 &&
            !nativeBed.Hit(60,39,out _,out _),
            "the stepped wood planter keeps both toes, recessed soil and separate rooted native leaves");
        var capArt=SmallArt(16,(x,y)=>y is >=2 and <=8 && Math.Abs(x-8)<=Math.Min(5,y-1) ||
            x is >=6 and <=9 && y is >=9 and <=13);
        var fungus=Builder.TownHardware(Design.TownCap,16,16,capArt);
        check(Exact(fungus,capArt) &&
            fungus.Hit(8,3,out float capCrown,out _) && capCrown>9 &&
            fungus.Hit(8,13,out float bulb,out _) && bulb<.85f,
            "the native mushroom crown rolls onto its own grounded stem");
        var markerArt=SmallArt(16,(x,y)=>y<14 && (y<3?x>=4-y && x<12+y:x is >=2 and <=12));
        var marker=Builder.TownHardware(Design.TownMarker,16,16,markerArt);
        check(Exact(marker,markerArt) && marker.Hit(8,0,out float topStone,out _) && topStone>10 &&
            TownNative.MarkerGround(11,0xff12b971u) && TownNative.MarkerGround(11,0xff2ca3f7u) &&
            TownNative.MarkerGround(13,0xff01040au) && !TownNative.MarkerGround(11,0xff8b7e85u),
            "the native marker has a bevelled cap and its seasonal grass and shade stay on the ground");
        var toolArt=SmallArt(48,(x,y)=>y is >=12 and <=14 && x is >=5 and <=11 ||
            y is >=15 and <=31 && x is >=7 and <=9 ||
            y is >=32 and <=40 && x is >=4 and <=12 ||
            y>=41 && x is >=1 and <=14);
        var fittedSpade=Builder.TownHardware(Design.TownSpade,16,48,toolArt);
        check(Exact(fittedSpade,toolArt) &&
            fittedSpade.Hit(8,13,out float grip,out _) && grip>23 &&
            fittedSpade.Hit(8,36,out float scoop,out _) && scoop is >4 and <7 &&
            fittedSpade.Hit(8,44,out float boardRise,out var boardSurface) && boardRise<=1.45f &&
            boardSurface.Z>.99f,
            "the painted spade handle, blade and horizontal board keep independent depths and normals");
        var onePotPaint=SmallArt(32,(x,y)=>x is >=3 and <=12 && y is >=17 and <=29 ||
            x is >=6 and <=8 && y is >=4 and <=17 || x is >=4 and <=10 && y is 8 or 13);
        uint PlantPaint(int x,int y)=>onePotPaint[y*16+x]!=0?
            y<17?0xff55aa30u:0xff11358au:0;
        var plantedPot=TownNative.Attach(Build(Design.TownPot,16,32),Design.TownPot,PlantPaint);
        var castPot=SpriteSkin.Shape(plantedPot,onePotPaint,false,.35f,stenciledShadowGaps:true,compactRuns:true);
        castPot.UsePaintedContacts();
        check(Exact(castPot,onePotPaint) && ReferenceEquals(castPot.WorldFaces,castPot.Faces) &&
            castPot.Hit(7,5,out float flowerRise,out _) && flowerRise>10 &&
            castPot.Hit(8,28,out float clayFoot,out _) && clayFoot<4 && !castPot.Hit(2,22,out _,out _),
            "the native planted vessel casts through the same clay rim and separate flower silhouette seen in orbit");
        var spade=Build(Design.TownSpade,16,48);
        check(spade.Hit(8,12,out float handle,out _) && handle>23 && spade.Hit(8,39,out float tip,out _) && tip<2 &&
            spade.Hit(8,42,out float wood,out var board) && wood<2 && board.Z>.99f && !spade.Hit(1,36,out _,out _),
            "the spade handle, low blade tip and level orange board follow their distinct native regions");
        byte[] clayInk=new byte[256];
        for(int y=2;y<14;y++)Array.Fill(clayInk,(byte)1,y*16+2,12);
        var clay=Builder.FitLooseTownFixtures(Design.TownClayPot,clayInk,(_,_)=>0xff1f2437u);
        var snowClay=Builder.FitLooseTownFixtures(Design.TownClayPot,clayInk,(_,_)=>0xfffbfbf9u);
        var feedBowl=Builder.FitLooseTownFixtures(Design.TownFeedBowl,clayInk,(x,y)=>
            x is >=5 and <=10 && y is >=7 and <=10?0xff2c2e82u:0xfff2ffffu);
        check(clay.Hit(2,5,out float clayRim,out _) && clay.Hit(8,5,out float clayMouth,out _) &&
            clayRim>clayMouth+2 && snowClay.Hit(8,5,out float snow,out _) && snow>clayMouth+3 &&
            feedBowl.Hit(3,8,out float bowlRim,out _) && feedBowl.Hit(8,8,out float food,out _) && bowlRim>food &&
            feedBowl.WorldFaces.All(f=>f.CastsShadow),
            "the native empty clay pot, winter cap and feed bowl have distinct tops and cast from their fitted shapes");
        var kennel=Build(Design.TownKennel,16,32);
        check(kennel.ColumnGap(8,8).Contains(7) && kennel.Hit(8,6,out float kennelRoof,out var roofNormal) &&
            kennelRoof==14.5f && roofNormal.Z>.99f && kennel.Hit(1,30,out float toe,out _) && toe<1.2f,
            "the kennel keeps a hollow chamber beneath the painted roof and low grounded feet");
        bool SilverSpring(int x,int y)=>y switch
        {
            24 or 25 or 27 or 28=>x is >=12 and <=20,
            26 or 29=>x is >=13 and <=19,
            30=>x is >=14 and <=18,
            _=>false
        };
        var rider=TownNative.Attach(Build(Design.TownBird,32,32),Design.TownBird,(x,y)=>
            x is >=5 and <=13 && y is >=5 and <=14 ||
            x is >=7 and <=23 && y is >=14 and <=23 ||
            x is >=24 and <=29 && y is >=9 and <=21 ||
            x is >=2 and <=8 && y is >=10 and <=14 ? 0xffb469adu :
            SilverSpring(x,y)?0xffdec9d0u:0);
        check(rider.Hit(9,8,out _,out _) && rider.Hit(27,13,out _,out _) && !rider.Hit(18,10,out _,out _) &&
            rider.WorldFaces.All(f=>f.CastsShadow) && ReferenceEquals(rider.WorldFaces,rider.Faces) &&
            !rider.BlocksColumn(16,rider.RearDepth-2,2.5f,4.5f) &&
            rider.Hit(18,14,out _,out _) &&
            Enumerable.Range(24*32,8*32).All(i=>i==26*32+20 ||
                rider.Hit(i%32,i/32,out _,out _)==SilverSpring(i%32,i/32)) &&
            TownNative.RiderSand(34*16+12,194,120,64) && !TownNative.RiderSand(34*16+12,78,79,85) &&
            !TownNative.RiderSand(33*16+12,231,148,40) && TownNative.RiderSand(34*16+12,146,179,203) &&
            !TownNative.RiderSand(34*16+12,255,250,255),
            "the painted toy casts from its molded body and real spring while the ground paint and spring hollow stay clear");
        var offcuts=TownNative.Attach(Build(Design.TownRound,16,16),Design.TownRound,(x,y)=>
            x is >=4 and <=10 && y is >=5 and <=10 && (x!=6 || y!=7) ? 0xff9b9694u :
            x is >=10 and <=14 && y is >=11 and <=14 ? 0xff4d3495u : 0);
        check(offcuts.Hit(5,7,out float hook,out _) && hook>2 && !offcuts.Hit(6,7,out _,out _) &&
            offcuts.Hit(12,13,out float scrap,out _) && scrap<2 && offcuts.WorldFaces.Any(f=>f.CastsShadow),
            "the native silver part retains its slot and the red scrap lies closer to the path");
        var display=Build(Design.TownDesk,64,64);
        check(display.Hit(12,18,out float boardTop,out var boardNormal) && boardTop==9.5f && boardNormal.Z>.99f &&
            !display.Hit(40,30,out _,out _) && display.Column(35,31)==.75f && display.Column(32,31)==4.5f,
            "both display boards stay low around four hollow paving blocks");
        var stockedDisplay=TownNative.Attach(display,Design.TownDesk,(x,y)=>x==54 && y==32?0xff197918u:0);
        var snowyDisplay=TownNative.Attach(display,Design.TownDesk,(x,y)=>x==54 && y==32?0xffffdcaau:0);
        check(stockedDisplay.Hit(54,40,out float potSide,out _) && potSide>boardTop &&
            snowyDisplay.Hit(54,40,out float bareTop,out _) && bareTop==boardTop,
            "the painted plant seats on the tabletop and winter snow adds no phantom pot");
        check(TownNative.FurnishingOffset(Design.TownDesk,34,54,0xff484848)<0 &&
            TownNative.FurnishingOffset(Design.TownDesk,34,54,0xffffaa51)>0 &&
            TownNative.FurnishingOffset(Design.TownDesk,12,18,0xff3d638e)==0 &&
            TownNative.FurnishingOffset(Design.TownChair,5,12,0xff363636)<0 &&
            TownNative.FurnishingOffset(Design.TownChair,6,12,0xff999999)==0,
            "native pale slats, block cores and cyan snow have distinct depths");
        check(TownNative.ClinicPane(140,105,0xffd5b769) && !TownNative.ClinicPane(144,105,0xffd5b769) &&
            !TownNative.ClinicPane(175,105,0xff258e31) &&
            TownNative.ClinicTrim(52,97,0xffc2c52f)>0 &&
            TownNative.ManorTrim(71,80,0xff010320)<0 && TownNative.HaleyTrim(86,82,0xffe4d494)<0,
            "Town trim, mullions and transmitting balcony glass follow the actual storefront palettes");
        var paneMask=new byte[16*32];
        for(int y=11;y<24;y++)Array.Fill(paneMask,(byte)1,y*16+3,10);
        var glazed=SpriteSkin.Shape(Build(Design.TownChair,16,32),paneMask,false,
            stenciledShadowGaps:true,compactRuns:true,transmitsLight:(x,y)=>x is >=6 and <10 && y is >=14 and <21);
        check(glazed.Hit(8,17,out _,out _) && ReferenceEquals(glazed.Faces,glazed.WorldFaces) &&
            glazed.WorldFaces.Any(f=>!f.CastsShadow) && glazed.WorldFaces.Any(f=>f.CastsShadow),
            "a fitted transparent panel remains visible while only its solid frame casts the shadow");
        byte[] buffetInk=new byte[32*80];
        for(int y=0;y<64;y++)Array.Fill(buffetInk,(byte)1,y*32,32);
        var feast=Builder.FitTownBuffet(Design.MapEggSaladBuffet,buffetInk,(x,y)=>
            x is >=14 and <=22 && y is >=9 and <=16?0xff948299u:0xffd1ebbau);
        check(TownFestivalArt.BuffetTile(Design.MapEggSaladBuffet,1,4,129) &&
            !TownFestivalArt.BuffetTile(Design.MapEggSaladBuffet,0,4,200) &&
            feast.Hit(18,12,out float salad,out _) && feast.Hit(4,12,out float feastTop,out var topNormal) &&
            salad>feastTop+1 && topNormal.Z>.99f && feast.BlocksColumn(16,40,12,18) &&
            !feast.BlocksColumn(16,40,0,10) && ReferenceEquals(feast.WorldFaces,feast.Faces),
            "the Egg Festival bowl rises from its own outline on a horizontal table with open space below");
        byte[] fairInk=new byte[96*80];
        for(int y=2;y<79;y++)Array.Fill(fairInk,(byte)1,y*96+3,90);
        var fairTent=Builder.FitTownFairTent(fairInk,(x,y)=>x is >=30 and <68 && y>=38?0xff101438u:0xffcdcdf2u);
        check(TownFestivalArt.TentTile(1,0,114) && TownFestivalArt.TentTile(2,2,446) &&
            !TownFestivalArt.TentTile(2,1,446) && TownFestivalArt.CabinetTile(1,2,176) &&
            fairTent.Hit(48,22,out float roofHeight,out _) && fairTent.Hit(48,47,out float window,out _) &&
            roofHeight>window+15 && fairTent.WorldFaces.All(f=>f.CastsShadow) &&
            TownFestivalArt.CabinetSurface(15,9,0xff2a2321)<0,
            "the fair canvas, its recessed stall opening, and cabinet vents follow their separate native surfaces");
        var winterTableInk=new byte[48*80];
        for(int y=5;y<72;y++)Array.Fill(winterTableInk,(byte)1,y*48+1,46);
        var winterFeast=Builder.FitTownBuffet(Design.MapWinterFeastRoast,winterTableInk,(x,y)=>
            x is >=8 and <=25 && y is >=40 and <=49?0xffb49983u:0xff3700ffu);
        check(TownFestivalArt.BuffetTile(Design.MapWinterFeastRoast,2,2,827) &&
            TownFestivalArt.BuffetTile(Design.MapWinterFeastPudding,0,3,854) &&
            !TownFestivalArt.BuffetTile(Design.MapWinterFeastRoast,1,2,823) &&
            winterFeast.Hit(14,45,out float roastZ,out _) &&
            winterFeast.Hit(4,10,out float redTop,out var redNormal) &&
            roastZ>redTop+1.3f && redNormal.Z>.99f && !winterFeast.BlocksColumn(24,33,0,12),
            "each Winter Star menu follows its own native dishes with a flat table and a clear space underneath");
        var firInk=new byte[64*96];
        for(int y=1;y<95;y++)
        {
            int radius=y<9?4:Math.Min(30,3+y/3);
            Array.Fill(firInk,(byte)1,y*64+32-radius,radius*2);
        }
        var fir=Builder.FitWinterTree(firInk,(x,y)=>
            x is >=29 and <=31 && y is >=30 and <=33?0xff258bdfu:0xff355a08u);
        check(TownFestivalArt.DecoratedCrown(1,0,585) && TownFestivalArt.DecoratedBough(2,4,984) &&
            !TownFestivalArt.DecoratedBough(2,4,953) && fir.Hit(32,4,out float starZ,out _) &&
            fir.Hit(32,50,out float boughZ,out _) && starZ>boughZ+38 &&
            fir.BlocksColumn(32,13,0,9) && !fir.BlocksColumn(6,16,0,9) &&
            ReferenceEquals(fir.WorldFaces,fir.Faces),
            "the mixed-sheet native star and boughs cast from the same rooted tree with an open ground perimeter");
        bool WinterNativeTile(int x,int y,int tile)=>
            TownDetails.WinterDisplayTile(x-33,y-74,tile);
        check(TownDetails.WinterDisplaySheet(@"Maps\winter_town") &&
            !TownDetails.WinterDisplaySheet("Maps/spring_town") &&
            TownDetails.WinterDisplay(33,74,WinterNativeTile) &&
            !TownDetails.WinterDisplay(33,74,(x,y,tile)=>tile!=1016 && WinterNativeTile(x,y,tile)) &&
            TownDetails.ReviewKey(Design.TownWinterDisplay)==Design.TownPots,
            "the seasonal Town display uses a tree only with the winter atlas and the complete star-to-bough stack");
        var streetTreeInk=new byte[48*80];
        for(int y=0;y<79;y++)
        {
            int radius=y<9?3:y==78?1:Math.Min(22,4+y/4);
            Array.Fill(streetTreeInk,(byte)1,y*48+23-radius,radius*2);
        }
        var streetTree=Builder.FitWinterTree(streetTreeInk,(_,_)=>0xff345900u,48,80);
        check(streetTree.Hit(23,4,out float streetStar,out _) && streetStar>62 &&
            streetTree.Hit(22,78,out float lowNeedle,out _) && lowNeedle<=2 &&
            streetTree.BlocksColumn(22,streetTree.RearDepth-11,0,8) &&
            !streetTree.BlocksColumn(0,streetTree.RearDepth-11,0,3) &&
            ReferenceEquals(streetTree.Faces,streetTree.WorldFaces),
            "the winter street tree keeps its native star and low needle tips with a centered grounded trunk");
        var sweetsInk=new byte[256];
        for(int y=2;y<13;y++)
        {
            Array.Fill(sweetsInk,(byte)1,y*16+2,5);
            Array.Fill(sweetsInk,(byte)1,y*16+9,5);
        }
        var sweets=Builder.FitWinterGift(Design.MapWinterSweets,sweetsInk,(_,_)=>0xffab58a1u);
        check(TownFestivalArt.GiftDesign(731)==Design.MapWinterSweets &&
            sweets.Hit(4,8,out float candyLeft,out _) && sweets.Hit(11,8,out float candyRight,out _) &&
            candyLeft>candyRight+.8f && !sweets.Hit(8,8,out _,out _),
            "the purple gift tile contains two rounded packages with their painted offset and gap");
        var fairTableInk=new byte[48*48];
        for(int y=12;y<=43;y++)Array.Fill(fairTableInk,(byte)1,y*48+1,46);
        var fairMeal=Builder.FitFairDisplayFurniture(Design.MapFairPicnic,fairTableInk,(x,y)=>
            x is >=14 and <=19 && y is >=20 and <=25?0xffd1ebbau:0xff274d87u);
        check(FairDisplayArt.Tile(26,1,1,93) && FairDisplayArt.Tile(26,2,1,94) &&
            !FairDisplayArt.Tile(26,2,2,94) && fairMeal.Hit(16,22,out float cupZ,out _) &&
            fairMeal.Hit(6,20,out float mealTop,out var mealNormal) && cupZ>mealTop+.8f &&
            mealNormal.Z>.99f && !fairMeal.BlocksColumn(24,15,0,4),
            "the Fair cup and plate overlays sit on the painted tabletop with clearance beneath it");
        var grangeInk=new byte[48*64];
        for(int y=7;y<=56;y++)Array.Fill(grangeInk,(byte)1,y*48,48);
        var grange=Builder.FitFairDisplayFurniture(Design.MapFairGrange,grangeInk,(_,_)=>0xff274d87u);
        var dairy=Builder.FitFairDisplayFurniture(Design.MapFairDairy,grangeInk,(x,y)=>
            x is >=15 and <=22 && y is >=30 and <=39?0xff21ecffu:0xff274d87u);
        check(FairDisplayArt.Tile(253,2,3,351) && FairDisplayArt.Tile(125,2,3,223) &&
            !FairDisplayArt.Tile(253,2,3,223) && grange.Hit(21,36,out float displayFloor,out _) &&
            grange.Hit(1,36,out float displayRim,out _) && displayRim>displayFloor+1 &&
            dairy.Hit(20,37,out float cheese,out _) && cheese>displayFloor+2 &&
            ReferenceEquals(dairy.WorldFaces,dairy.Faces),
            "the Fair display keeps a recessed empty tray and raises the measured dairy pieces separately");
        var narrowPlankInk=new byte[16*16];
        for(int x=0;x<16;x++)
        for(int y=8+x/4;y<=10+x/4;y++)narrowPlankInk[y*16+x]=1;
        var woodPlank=Builder.FitTownBoard(narrowPlankInk,(_,_)=>0xff21499du);
        var snowPlank=Builder.FitTownBoard(narrowPlankInk,(_,_)=>0xffffffc3u);
        check(woodPlank.Hit(2,9,out float slopedBoard,out _) && woodPlank.Hit(13,12,out _,out _) &&
            !woodPlank.Hit(13,8,out _,out _) && snowPlank.Hit(2,9,out float paintedSnow,out _) &&
            paintedSnow>slopedBoard+.45f && ReferenceEquals(woodPlank.WorldFaces,woodPlank.Faces),
            "the loose plank follows the painted diagonal ends, with a shallow seasonal snow cap");
        check(TownNative.WorkshopDepth(Design.TownBarrel,8,5,0xffffffc3u)>0 &&
            TownNative.WorkshopDepth(Design.TownCart,8,12,0xff382c28u)<0 &&
            TownNative.WorkshopDepth(Design.TownCart,1,12,0xff382c28u)==0 &&
            TownNative.WorkshopDepth(Design.TownTimberBox,20,15,0xff382c28u)<0,
            "workshop relief follows the barrel snow and the specific tray centers rather than the rims");
        byte[] spiritInk=new byte[64*64];
        for(int y=0;y<59;y++)Array.Fill(spiritInk,(byte)1,y*64,64);
        uint Pumpkin(int x,int y)=>x is >=24 and <=39 && y is >=17 and <=31
            ? x is >=28 and <=34 && y is >=22 and <=26?0xff46274eu:0xff2983dfu:0xff007bffu;
        var jack=Builder.FitTownBuffet(Design.MapSpiritFeastCarved,spiritInk,Pumpkin);
        var harvestFeast=Builder.FitTownBuffet(Design.MapSpiritFeastHarvest,spiritInk,Pumpkin);
        check(TownFestivalArt.BuffetTile(Design.MapSpiritFeastCarved,3,0,579) &&
            TownFestivalArt.BuffetTile(Design.MapSpiritFeastHarvest,3,3,675) &&
            !TownFestivalArt.BuffetTile(Design.MapSpiritFeastHarvest,3,4,675) &&
            jack.Hit(32,24,out float faceCut,out _) && harvestFeast.Hit(32,24,out float ribbed,out _) &&
            ribbed>faceCut+1.6f && !jack.BlocksColumn(32,12,0,10),
            "the two Spirit’s Eve tables keep the native carved and uncut pumpkins distinct with air below");
        var chairInk=new byte[16*32];
        for(int y=6;y<16;y++)Array.Fill(chairInk,(byte)1,y*16+4,3);
        for(int y=16;y<26;y++)Array.Fill(chairInk,(byte)1,y*16+4,10);
        for(int y=26;y<32;y++)
        {
            Array.Fill(chairInk,(byte)1,y*16+2,3);
            Array.Fill(chairInk,(byte)1,y*16+12,3);
        }
        var feastChair=Builder.FitFestivalChair(Design.MapFestivalChairLeft,chairInk,(x,y)=>
            y is >=17 and <=22?0xff99e09fu:0xff274d87u);
        check(TownFestivalArt.ChairTile(Design.MapFestivalChairLeft,1,40) &&
            TownFestivalArt.ChairTile(Design.MapFestivalChairRight,1,42) &&
            !TownFestivalArt.ChairTile(Design.MapFestivalChairRight,1,40) &&
            feastChair.Hit(5,7,out float chairBack,out _) && feastChair.Hit(8,21,out float cushion,out _) &&
            chairBack>cushion+6 && !feastChair.Hit(8,29,out _,out _) &&
            ReferenceEquals(feastChair.WorldFaces,feastChair.Faces),
            "native festival chairs retain the tall side back, separate cushion and visible leg gap");
        var timber=Build(Design.TownTimber,64,64);
        check(timber.Hit(32,10,out float rearBoard,out _) && rearBoard>13 &&
            timber.Hit(32,23,out float rearToe,out _) && rearToe<1 &&
            !timber.Hit(32,30,out _,out _) && timber.Column(32,24)==0 &&
            timber.Hit(32,47,out float coping,out var copingNormal) && coping>13 && copingNormal.Z>.99f &&
            timber.Hit(4,30,out _,out _),
            "the timber enclosure has a clear floor between two seated courses and continuous sides");
        Structure TimberSprigs(uint blade)=>TownNative.Attach(timber,Design.TownTimber,(x,y)=>
            y is >=20 and <=24 && (x is >=13 and <=17 or >=36 and <=41)?blade:0xff273c66u);
        var summerTimber=TimberSprigs(0xff224e4cu);
        var fallTimber=TimberSprigs(0xff1c3070u);
        check(new[]{summerTimber,fallTimber}.All(mesh=>
                mesh.Hit(14,24,out float leftRoot,out _) && leftRoot<1 &&
                mesh.Hit(40,24,out float rightRoot,out _) && rightRoot<1 &&
                !mesh.Hit(27,24,out _,out _) && ReferenceEquals(mesh.WorldFaces,mesh.Faces)) &&
            !timber.Hit(14,24,out _,out _) && TimberSprigs(0xff273c66u).WorldFaces.SequenceEqual(timber.WorldFaces),
            "seasonal timber blades fit both painted roots, share shadow geometry and leave the winter floor open");
        var trough=Build(Design.TownTimberBox,48,32);
        check(trough.Hit(23,5,out float troughLip,out var lipNormal) && lipNormal.Z>.99f &&
            trough.Hit(23,15,out float troughFloor,out var troughNormal) && troughNormal.Z>.99f &&
            troughLip-troughFloor>5 && trough.Hit(8,10,out _,out var innerBevel) && MathF.Abs(innerBevel.X)>.35f,
            "the wooden trough keeps a recessed floor and sloped side inside the painted rim");
        var post=Build(Design.TownTimberPost,16,16);
        var leftPost=TownNative.Attach(post,Design.TownTimberPost,(x,y)=>x is >=1 and <=13?0xff272966u:0);
        var rightPost=TownNative.Attach(post,Design.TownTimberPost,(x,y)=>x is >=2 and <=14?0xff272966u:0);
        float MinX(Structure mesh)=>mesh.WorldFaces.Min(f=>MathF.Min(f.A.X,MathF.Min(f.B.X,f.C.X)));
        check(MathF.Abs(MinX(rightPost)-MinX(leftPost)-1)<.001f &&
            TownNative.TimberShade(3,182,122,41) && TownNative.TimberShade(9,110,188,251) &&
            TownNative.TimberShade(10,164,85,0) && TownNative.TimberShade(10,112,48,28) &&
            !TownNative.TimberShade(9,58,41,41), "the two native log stamps keep their one-pixel shift and seasonal shade stays flat");
        check(leftPost.Hit(3,12,out _,out _) && leftPost.Hit(11,12,out _,out _) &&
            !leftPost.Hit(2,12,out _,out _) && !leftPost.Hit(12,12,out _,out _) &&
            leftPost.Hit(5,13,out _,out _) && leftPost.Hit(9,13,out _,out _) &&
            rightPost.Hit(12,12,out _,out _) && !rightPost.Hit(13,12,out _,out _),
            "both native log bollard stamps keep their nine-pixel bevel and five-pixel foot");
        byte[] parcelsInk=new byte[16*48];
        for(int y=1;y<47;y++)Array.Fill(parcelsInk,(byte)1,y*16+1,14);
        var tiers=Builder.FitTownParcelTier(parcelsInk,(_,_)=>0xffe9c4b0u);
        check(tiers.Hit(7,8,out float backParcel,out _) && tiers.Hit(7,24,out float middleParcel,out _) &&
            tiers.Hit(7,36,out float frontParcel,out _) && backParcel>middleParcel+1 &&
            middleParcel>frontParcel+2 && ReferenceEquals(tiers.WorldFaces,tiers.Faces),
            "the overlapping native parcels occupy three individually grounded depths instead of a single flat stripe");
        byte[] binInk=new byte[16*32];
        for(int y=14;y<30;y++)Array.Fill(binInk,(byte)1,y*16+1,14);
        var parcelBin=Builder.FitTownParcelBin(binInk,(x,y)=>
            x is >=3 and <=12 && y is >=20 and <=26?0xff814109u:0xffffd560u);
        check(parcelBin.Hit(8,23,out float floorZ,out _) &&
            parcelBin.Hit(2,23,out float rimZ,out _) && rimZ-floorZ>4 &&
            parcelBin.Hit(8,19,out float barZ,out _) && barZ>rimZ &&
            parcelBin.WorldFaces.All(f=>f.CastsShadow),
            "the native blue bin keeps its silver bar above an open well with a lower floor");
        var supply=Build(Design.TownChest,16,32);
        check(supply.Hit(8,12,out float crateLip,out var crateTop) && crateLip==10 && crateTop.Z>.99f &&
            supply.Hit(8,20,out float crateInside,out _) && crateInside<4 && !supply.Hit(8,10,out _,out _),
            "the forge supply crate stays open to the light and has no geometry over its rim");
        var cart=Build(Design.TownCart,16,32);
        check(cart.Hit(8,5,out float cartLip,out _) && cart.Hit(8,17,out float cartFloor,out _) && cartLip-cartFloor>4 &&
            cart.Hit(3,29,out float leftWheel,out _) && leftWheel<3 &&
            cart.Hit(12,29,out float rightWheel,out _) && rightWheel<3 &&
            !cart.Hit(8,29,out _,out _) && cart.Underside(8,8)>2,
            "the forge cart has a hollow bed, a separate axle and clearance between the two wheel treads");
        var barrel=Build(Design.TownBarrel,16,32);
        check(barrel.Hit(8,7,out float lidZ,out var barrelLid) && lidZ>17 && barrelLid.Z>.99f &&
            barrel.Hit(8,30,out float barrelHeel,out _) && barrelHeel<1.25f && !barrel.Hit(8,2,out _,out _),
            "the measured barrel lid and grounded heel follow the painted ellipses");
        byte[] Flower(int height)
        {
            var mask=new byte[16*height];
            for(int y=0;y<height;y++)
            for(int x=0;x<16;x++)
                if(x is >=3 and <=6 && y is >=4 and <=8 || x is >=10 and <=12 && y is >=3 and <=7 ||
                    x is >=6 and <=10 && y is >=7 and <=10 || x is 8 or 9 && y is >=10 and <=14)
                    mask[y*16+x]=1;
            return mask;
        }
        var flowers=Flower(16);
        var rootedFlowers=Builder.TownGroundPlant(Design.TownBloom,16,16,flowers);
        var missingFlowers=Builder.TownGroundPlant(Design.TownBloom,16,16,new byte[256]);
        check(rootedFlowers.NativeContacts &&
            Enumerable.Range(0,flowers.Length).All(i=>rootedFlowers.Hit(i%16,i/16,out _,out _)==(flowers[i]!=0)) &&
            rootedFlowers.WorldFaces.Any(f=>f.CastsShadow && f.A.Z==0) &&
            rootedFlowers.Hit(8,14,out float rootHeight,out _) && rootHeight<1 &&
            rootedFlowers.Hit(11,4,out float topFlower,out _) && topFlower>7 &&
            missingFlowers.WorldFaces.Length==0 && !missingFlowers.Hit(8,8,out _,out _),
            "roadside flowers follow both native lobes and ground the stalk without creating a body for blank tiles");
        byte[] kernelInk=new byte[16*16];
        int[] seedWidths={1,3,5,5,5,3,1};
        for(int y=0;y<seedWidths.Length;y++)
            Array.Fill(kernelInk,(byte)1,(y+6)*16+6-seedWidths[y]/2,seedWidths[y]);
        var kernel=Builder.TownGroundPlant(Design.TownSeed,16,16,kernelInk);
        check(Enumerable.Range(0,256).All(i=>kernel.Hit(i%16,i/16,out _,out _)==(kernelInk[i]!=0)) &&
            kernel.Hit(6,12,out float seedTip,out _) && seedTip<.6f &&
            kernel.Hit(6,9,out float seedBelly,out _) && seedBelly>2 &&
            kernel.Hit(4,9,out float seedEdge,out _) && seedBelly>seedEdge+.55f &&
            ReferenceEquals(kernel.Faces,kernel.WorldFaces),
            "the seed geometry follows the original rounded kernel and touches the dark pointed husk to the ground");
        var gardenFlowers=Builder.TownGroundPlant(Design.TownFlowerCluster,16,32,Flower(32));
        check(gardenFlowers.Hit(8,14,out float raisedRoot,out _) && raisedRoot>=7 &&
            gardenFlowers.WorldFaces.All(f=>f.A.Z>=7 && f.B.Z>=7 && f.C.Z>=7),
            "the same leaf fitting seats raised flower clusters on the bed rather than leaving a stump below them");
        var parcelBasket=Build(Design.TownParcelBin,16,32);
        check(parcelBasket.Hit(7,14,out float parcelLip,out var parcelTop) && parcelLip>8 && parcelTop.Z>.99f &&
            !parcelBasket.Hit(7,13,out _,out _) && parcelBasket.Column(7,4)<3,
            "the blue basket has an open floor below its flat back rim with no arch above the sprite");
        var saloon=Build(Design.MapSaloon,112,144);
        check(saloon.Hit(89,131,out float stair,out var step) && MathF.Abs(stair-6)<.001f && step.Z>.99f &&
            saloon.Hit(50,116,out var near,out _) && saloon.Hit(76,116,out var far,out _) && MathF.Abs(near-far)<.001f &&
            saloon.Hit(86,116,out var door,out _) && door<near &&
            saloon.Hit(0,46,out _,out var westPitch) && westPitch.X<-.6f &&
            !saloon.Hit(0,38,out _,out _) && saloon.Hit(50,143,out float foot,out _) && foot<1,
            "the Stardrop Saloon has a level stair at the inset door and a single front plane");
        check(saloon.Hit(88,97,out float doorHead,out var headNormal) &&
            saloon.Hit(88,127,out float doorFoot,out var footNormal) &&
            MathF.Abs(doorHead-doorFoot-30)<.01f && doorFoot>=9 && headNormal.Y>.99f && footNormal.Y>.99f &&
            saloon.Hit(86,73,out _,out var shingle) && shingle.Z>.65f &&
            saloon.Hit(86,77,out float brick,out var wallNormal) && wallNormal.Y>.99f && brick>65,
            "native saloon door remains vertical from lintel to top tread with brick above");
        var saloonPaint=Enumerable.Range(0,112*144).Select(i=>
            saloon.Hit(i%112,i/112,out _,out _)?(byte)1:(byte)0).ToArray();
        var saloonFit=SpriteSkin.Shape(saloon,saloonPaint,true,.6f,stenciledShadowGaps:true,compactRuns:true,
            surfaceOffset:(x,y)=>TownNative.SaloonFacadeOffset(x,y,0xff54bdffu),forwardPaint:2);
        check(saloonFit.WorldFaces.Any(f=>f.CastsShadow && f.A.Y>.6f && f.A.X is >=48 and <=74) &&
            saloonFit.Hit(89,131,out float nativeStep,out _) && MathF.Abs(nativeStep-stair)<.35f &&
            TownNative.SaloonFacadeOffset(44,81,0xff54bdffu)==0 &&
            TownNative.SaloonFacadeOffset(47,81,0xff54bdffu)>1 &&
            ReferenceEquals(saloonFit.Faces,saloonFit.WorldFaces),
            "the two Saloon signs have their painted bevels and the native stair stays grounded beside them");
        check(TownStreet.Stops.Length>=45 &&
            Enum.GetValues<Design>().Where(TownDetails.Model).All(d=>
                TownStreet.Stops.Any(stop=>stop.Id=="town:"+TownDetails.ReviewKey(d))),
            "every new Town model has a reachable review key");
    }
}
