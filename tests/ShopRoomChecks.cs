namespace StardewPBR;

internal static class ShopRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int ShopWall(int x,int y)=>(x,y) switch
        {
            (4,18)=>1012,(10,19)=>1018,(15,22)=>1023,_=>-1
        };
        int ShopFront(int x,int y)=>(x,y) switch{(3,17)=>979,_=>-1};
        int ClinicWall(int x,int y)=>(x,y) switch
        {
            (14,3)=>1035,(21,5)=>1100,(18,13)=>1099,(3,16)=>1005,(19,10)=>1198,_=>-1
        };
        check(ShopRoomArt.StoreNative(ShopWall,ShopFront) &&
            !ShopRoomArt.StoreNative(ShopWall,(_,_)=>-1) &&
            ShopRoomArt.ClinicNative(ClinicWall,(x,y)=>x==19 && y==8?1134:-1),
            "shop and clinic fixtures require independent authored counter, shelf and ward anchors");
        var shortRack=Builder.Room(Design.RoomShortAisle)!;
        var full=Builder.Room(Design.RoomLongAisle)!;
        check(shortRack.Overlay!(0,1,1930) && !shortRack.Overlay(0,2,2120) &&
            !full.Overlay!(0,11,2054) && full.Overlay(0,10,2053) && full.Overlay(1,10,2082) &&
            !ShopRoomArt.Tile(Design.MapClinicCabinet,743,false) &&
            ShopRoomArt.Tile(Design.MapClinicCabinet,743,true),
            "stock labels attach at the correct tier without claiming the display in the next bay");
        foreach(var rack in new[]{shortRack,full})
        {
            int last=rack.Height/16-1;
            bool Has(int x,int y,int t)=>t==(y==last?2026+x:rack.Stamp(x,y));
            check(Builder.Stocked(rack,Has)?.Stamp(1,last)==2027 &&
                Builder.Stocked(rack,(x,y,t)=>y!=3 && Has(x,y,t))==null,
                "product fronts can change independently but every shelf row must be present");
            var shelf=Builder.Make(rack.Id,32,rack.Height,rack.Depth);
            check(shelf.Column(16,41)>shelf.Column(5,41) && shelf.Column(5,41)>11 &&
                shelf.Column(26,41)==shelf.Column(5,41) && shelf.SeparateShadowParts,
                "display shelves have a central spine and open browsing bays on both sides");
        }
        var bank=Builder.Room(Design.RoomSingleAisle)!;
        check(bank.Width==16 && bank.Stamp(0,7)==1926 && bank.Stamp(0,11)==2022 &&
            Builder.Room(Design.RoomLowAisle) is {Depth:46,Height:96},
            "the wall bank and the low end display have distinct footprints and matching source rows");
        foreach(int doors in new[]{3,6})
        {
            var shape=doors==3?Design.RoomColdCase:Design.RoomLongColdCase;
            var cooler=Builder.Room(shape)!;
            int w=32*doors;
            var sprite=new Sprite(Kind.Prop,0,0,w,48,Design:shape);
            var art=new Cutout(w/2,48,w,48);
            art.Paint(32,2,0xff703f3b);
            art.Paint(32,13,0xff703f3b);
            var rack=cooler.FitPaint(sprite,art,new byte[w*48])!;
            check(cooler.Stamp(0,0)==1966 && cooler.Stamp(2*doors-1,2)==2035 &&
                cooler.Stamp(2,1)==2000 && rack.Column(32,13)==44 && rack.Column(64,13)==32,
                "each double stamp adds one cold storage bay and two rim strokes raise one label");
            check(rack.WorldFaces.Count(f=>!f.CastsShadow)==doors*12 &&
                !rack.BlocksColumn(15,13,12,13) && rack.BlocksColumn(32,13,12,13) &&
                rack.BlocksColumn(26,15,12,13),
                "light passes through the glass and stops at the door jamb and the projecting pull");
        }
        var tray=Builder.Make(Design.RoomFruitRack,80,48,24);
        check(tray.Underside(3,21)==0 && tray.Underside(39,21)==4 &&
            tray.Column(15,3)>tray.Column(15,18) && !tray.Hit(25,44,out _,out _),
            "the divided produce shelf steps down to the shopper and retains the opening between its two feet");
        var piles=new HashSet<int>();
        foreach(var sale in new[]{Design.RoomGreenSale,Design.RoomRedSale,Design.RoomPurpleSale,Design.RoomOrangeSale})
        {
            var body=Builder.Make(sale,32,32,23);
            int hash=0;
            for(int x=0;x<32;x++)
            for(int y=0;y<23;y++)hash=HashCode.Combine(hash,body.Column(x,y));
            check(piles.Add(hash) && body.Column(0,0)==0 && body.Column(16,22)==9 &&
                body.Column(16,10)>9,"price signs stay on the rim of each distinct pile of produce");
        }
        var curtain=Builder.Make(Design.MapClinicCurtain,64,48,20);
        var edge=Builder.Make(Design.MapClinicCurtainSide,16,64,39);
        check(curtain.Column(31,9)>20 && curtain.Underside(31,9)>3 && curtain.Column(31,2)==0 &&
            edge.Column(6,16)>20 && edge.Column(10,16)==0,
            "privacy curtains stand across the room and along ward beds with open floor below the fabric");
        var bed=Builder.Make(Design.MapClinicBed,32,48,32);
        check(bed.Column(15,3)>bed.Column(15,17) && bed.Underside(15,17)>4 && bed.Underside(3,28)==0,
            "raised patient bed fits its headboard, mattress and separate legs");
        Structure Fit(Design design,int w,int h)
        {
            var sprite=new Sprite(Kind.Furniture,0,0,w,h,Design:design);
            var art=new Cutout(w/2,h,w,h);
            var mask=new byte[w*h];
            Array.Fill(mask,(byte)1);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)art.Paint(x,y,0xffb8abad);
            return Builder.FitShopFixture(sprite,art,mask)!;
        }
        var cases=Fit(Design.MapShopCheckout,96,32);
        check(cases.WorldFaces.Count(face=>!face.CastsShadow)==24 &&
              !cases.BlocksColumn(40,18,14.5f,14.5f) && cases.BlocksColumn(29,18,14.5f,14.5f),
            "both checkout panes pass the light and their matching dividers still cast");
        check(ShopRoomArt.CheckoutPack(114,272,255,1436) && ShopRoomArt.CheckoutPack(114,272,267,1436) &&
              !ShopRoomArt.CheckoutPack(115,272,255,1436) && ShopRoomArt.CheckoutLabel(113,296,258,1449) &&
              new[]{12,24,36}.Select(ShopRoomArt.CheckoutState).SequenceEqual(new[]{1,2,3}),
            "both native backpack sprites and the sold-out label match their authored checkout states");
        var fittedShelf=Fit(Design.MapShopShelf,96,48);
        check(fittedShelf.BlocksColumn(50,13,16.5f,16.5f) &&
              !fittedShelf.BlocksColumn(50,13,19.5f,19.5f) && fittedShelf.BlocksColumn(50,2,19.5f,19.5f),
            "stock rails cast independently and the visible shelf opening has real space in front of its back");
        var produce=Fit(Design.MapShopProduce,32,48);
        check(produce.Column(8,7)>produce.Column(8,15) &&
              ShopRoomArt.Tile(Design.MapShopProduceStand,1017,false) &&
              !ShopRoomArt.Tile(Design.MapShopProduceStand,1335,false) &&
              !ShopRoomArt.Tile(Design.MapShopProduce,1335,false),
            "the two produce banks incline and the aisle stand leaves the keg lid with its own staves");
        byte[] shrineInk=new byte[48*48];
        shrineInk[7*48+6]=1;
        for(int y=8;y<=42;y++)
        {
            int trim=y<12?6:y<20?5:y<=39?3:5;
            Array.Fill(shrineInk,(byte)1,y*48+trim,48-2*trim);
        }
        for(int y=43;y<=46;y++)
        {
            int width=y<45?7:6;
            Array.Fill(shrineInk,(byte)1,y*48+5,width);
            Array.Fill(shrineInk,(byte)1,y*48+43-width,width);
        }
        var shrine=Builder.FitTownShrine(shrineInk,(x,y)=>
            x is >=19 and <=28 && y is >=29 and <=34?0xff251f7au:0xff36bff9u);
        int d=shrine.RearDepth-5;
        check(shrine.Hit(6,7,out _,out _) && !shrine.Hit(8,7,out _,out _) &&
            shrine.Hit(24,31,out float bowl,out _) && shrine.Hit(17,31,out float gilding,out _) &&
            gilding>bowl+3 && shrine.BlocksColumn(8,d,1,2) && shrine.BlocksColumn(40,d,1,2) &&
            !shrine.BlocksColumn(24,d,1,2) && !shrine.Hit(11,45,out _,out _) &&
            ReferenceEquals(shrine.Faces,shrine.WorldFaces),
            "the native shrine crest and recessed bowl cast from the same model while light clears the open footwell");
        Structure Clinic(Design design,int w,int h,Func<int,int,uint> paint)
        {
            var sprite=new Sprite(Kind.Furniture,0,0,w,h,Design:design);
            var art=new Cutout(w/2,h,w,h);
            var mask=new byte[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                uint ink=paint(x,y);
                if(ink==0)continue;
                mask[y*w+x]=1;
                art.Paint(x,y,ink);
            }
            return Builder.FitClinicFixture(sprite,art,mask)!;
        }
        var ward=Clinic(Design.MapClinicBed,32,48,(x,y)=>x is >=9 and <=22 && y is >=7 and <=13
            ?0xffd9edeeu:0xff8b714du);
        check(ward.Column(16,22)==13 && !ward.BlocksColumn(16,22,2,2) &&
              ward.BlocksColumn(2,28,2,2) && ward.Column(16,4)>ward.Column(16,22),
            "the measured ward bed has a level mattress, raised headboard and floor clearance between the feet");
        var fittedCurtain=Clinic(Design.MapClinicCurtain,32,48,(x,y)=>y switch
        {
            >=14 and <=34=>0xff58ab4cu,
            >=8 and <14 when x>=27=>0xff696060u,
            >=35 when x>=25=>0xff696060u,
            _=>0u
        });
        check(fittedCurtain.BlocksColumn(16,5,14.5f,14.5f) &&
              !fittedCurtain.BlocksColumn(16,5,2.5f,2.5f) &&
              fittedCurtain.BlocksColumn(28,13,2.5f,2.5f),
            "the fitted privacy screen casts from its narrow folds and leaves light clearance underneath");
        check(ShopRoomArt.Tile(Design.MapClinicLab,875,false) &&
              ShopRoomArt.Tile(Design.MapClinicLab,833,false) &&
              !ShopRoomArt.Tile(Design.MapClinicLab,1010,false),
            "clinic equipment joins the tabletop while the native hallway floor stays separate");
    }
}
