namespace StardewPBR;

internal static class TownUpgradeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(TownUpgradeArt.Sheet(@"Maps\winter_town") &&
            TownUpgradeArt.Tile(Design.MapPamHouse,3,8,1595) &&
            !TownUpgradeArt.Tile(Design.MapPamHouse,3,8,1515) &&
            TownUpgradeArt.Tile(Design.MapPamChair,0,0,1141) &&
            !TownUpgradeArt.Tile(Design.MapPamHouse,6,8,1141),
            "upgraded Pam house claims the roof block without absorbing the porch chair or trailer art");
        check(TownUpgradeArt.Tile(Design.MapRuinedMarket,5,8,2032) &&
            TownUpgradeArt.Tile(Design.MapRuinedMarket,6,8,1946) &&
            !TownUpgradeArt.Tile(Design.MapRuinedMarket,5,8,2033) &&
            !TownUpgradeArt.Tile(Design.MapRuinedMarket,3,8,1938) &&
            TownUpgradeArt.Tile(Design.MapMarketBin,0,0,1938),
            "market door states retain the broken building and leave its bins in the forecourt");
        var pam=Builder.Make(Design.MapPamHouse,128,144,61);
        check(pam.Column(62,26)>pam.Column(22,26)+15 &&
            pam.Column(108,19)>pam.Column(116,19)+8 && pam.Hit(54,141,out float step,out _) && step<6,
            "Pam's house has two real gable slopes, a centred stoop and a separate chimney");
        check(!pam.Hit(64,10,out _,out _) && pam.Hit(64,11,out float ridge,out _) && ridge==82 &&
            pam.Hit(4,142,out float baseHeight,out _) && baseHeight<1 &&
            TownNative.PamFacadeOffset(61,74,0xfff4ab76)<0 &&
            TownNative.PamFacadeOffset(53,72,0xff71448b)>0,
            "Pam's native house meets row 11 at the ridge and row 142 at the siding, with recessed porthole glass");
        var market=Builder.Make(Design.MapRuinedMarket,192,160,79);
        check(market.Column(83,34)>market.Column(121,34)+2 &&
            market.Column(96,63)>10 && market.Underside(96,58)>20,
            "ruined market debris seats on the roof past a separate recessed storefront opening");
        var fragments=TownUpgradeArt.RuinedMarketRelief((x,y)=>y==35 && x is 75 or 91?0xff905121u:0xffce9973u);
        check(fragments[35*192+83]>5 && fragments[35*192+72]==0 && fragments[36*192+83]==0,
            "the fallen roof stone follows its native outlined rows and leaves the painted shadow flat");
        const int marketWidth=192,marketHeight=160;
        byte[] boardedInk=new byte[marketWidth*marketHeight];
        for(int y=112;y<144;y++)Array.Fill(boardedInk,(byte)1,y*marketWidth+79,34);
        var closed=Builder.FitRuinedMarket(boardedInk,(_,_)=>0xff1a3e99);
        var splintered=Builder.FitRuinedMarket(boardedInk,(x,y)=>x>=96 && y>=121?0xff0c0301u:0xff1a3e99u);
        check(closed.Hit(103,133,out float panel,out _) && splintered.Hit(103,133,out float passage,out _) &&
            panel>passage+6 && splintered.Hit(90,133,out float leftPanel,out _) && leftPanel>passage+6,
            "the broken native door recedes into the entrance while the neighboring intact panel retains its height");
        byte[] binInk=new byte[16*32];
        for(int y=14;y<31;y++)Array.Fill(binInk,(byte)1,y*16+1,14);
        var recycle=Builder.FitMarketBin(binInk);
        check(ReferenceEquals(recycle.WorldFaces,recycle.Faces) &&
            recycle.Hit(8,16,out float upperRim,out _) && recycle.Hit(8,24,out float binFloor,out _) &&
            upperRim>binFloor+2 && recycle.WorldFaces.All(f=>f.CastsShadow),
            "the blue native container keeps a higher rim and a recessed floor in the same mesh used for shadows");
        check(TownUpgradeArt.Tile(Design.MapMarketVan,0,0,1740) &&
            TownUpgradeArt.Tile(Design.MapMarketVan,3,2,1807) &&
            !TownUpgradeArt.Tile(Design.MapMarketVan,0,1,929),
            "the parcel van uses the native body tiles across all three layers and leaves road collision paint");
        var van=Builder.Make(Design.MapMarketVan,64,128,89);
        check(van.Column(32,van.Depth-66)>van.Column(32,van.Depth-14)+8 &&
            van.Underside(32,van.Depth-51)>3 && van.Underside(7,van.Depth-18)<.3f &&
            van.WorldFaces.Any(face=>face.Normal.X>.99f && MathF.Abs(face.A.X-11.65f)<.01f &&
                MathF.Abs(face.C.Z-face.A.Z)>3),
            "the parcel box and hood retain their clearance above wheels turned about the lateral axle");
        check(TownUpgradeArt.Tile(Design.MapDogHouse,1,1,2037) &&
            !TownUpgradeArt.Tile(Design.MapDogHouse,0,3,2007) &&
            TownUpgradeArt.Tile(Design.MapDogBowl,0,0,2007) &&
            !TownUpgradeArt.Tile(Design.MapDogPen,2,2,833),
            "doghouse roof, bowls and open pen maintain their individual paint");
        var kennel=Builder.Make(Design.MapDogHouse,48,48,30);
        var pen=Builder.Make(Design.MapDogPen,80,96,72);
        check(kennel.Underside(24,22)>10 && kennel.Underside(5,22)==0 &&
            pen.Column(40,36)==0 && pen.Column(1,36)>15 && pen.Column(40,70)>15,
            "air passes through the kennel entry and the enclosure remains open in plan");
        var fencePaint=new byte[80*96];
        for(int y=0;y<96;y++)
        for(int x=5;x<76;x++)
            if(x<9 || x>=72 || (y<32 || y>=64) && (x%8<6 || (y&31) is 6 or 24))
                fencePaint[y*80+x]=1;
        var fittedPen=Builder.FitDogShelter(Design.MapDogPen,fencePaint,(_,_)=>0xff0b576au);
        check(ReferenceEquals(fittedPen.WorldFaces,fittedPen.Faces) &&
            fittedPen.WorldFaces.All(f=>f.CastsShadow) &&
            !fittedPen.Hit(40,48,out _,out _) && !fittedPen.Hit(31,13,out _,out _) &&
            fittedPen.Hit(30,6,out _,out _) && fittedPen.Hit(6,48,out float side,out _) && side>27 &&
            fittedPen.BlocksColumn(7,fittedPen.RearDepth-36,0,1) &&
            !fittedPen.BlocksColumn(40,fittedPen.RearDepth-36,0,20),
            "the native dog pen projects its angled side, cross rails and separated pickets into the same cast geometry");
    }
}
