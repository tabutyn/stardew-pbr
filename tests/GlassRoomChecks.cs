namespace StardewPBR;

internal static class GlassRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch{(2,1)=>1979,(16,4)=>1979,(9,7)=>2009,(10,7)=>1977,_=>-1};
        int Front(int x,int y)=>(x,y) switch{(9,6)=>2014,(18,4)=>2077,_=>-1};
        check(GlassRoomArt.Native(20,24,Wall,Front) &&
            GlassRoomArt.Native(20,24,(x,y)=>(x,y) switch{(9,7)=>2046,(10,7)=>2047,_=>Wall(x,y)},Front) &&
            !GlassRoomArt.Native(20,24,Wall,(_,_)=>-1) && !GlassRoomArt.Pane(2014) && GlassRoomArt.Basin(2014),
            "greenhouse framing requires both painted panes and the native water basin");
        var rim=IndoorWall.Cap(16,16,IndoorWall.ForTile(96,368,null));
        check(IndoorWall.TrimSheet("maps/towninterior") &&
            IndoorWall.AtlasKey("townInterior")==IndoorWall.AtlasKey("Maps\\townInterior.xnb") &&
            new[]{96,130,161,162,163,165,166}.All(IndoorWall.TrimTile) &&
            !IndoorWall.TrimTile(1982) && rim.Hit(7,3,out float top,out var normal) &&
            top==48 && normal.Z==1 && rim.BlocksColumn(8,rim.Depth-1,16,16),
            "native greenhouse and house trim share a horizontal wall top with a light blocker beneath it");
        var frame=Builder.Make(Design.MapGlassRear,256,128,5);
        var heights=new byte[256*5];
        var openings=new Dictionary<int,(int Owner,ShadowGap Gap)>();
        frame.Stamp(3,0,5,0,256,5,heights,new int[heights.Length],openings:openings);
        check(heights[2*256+23]>90 && !openings.ContainsKey(2*256+23) &&
            openings.TryGetValue(2*256+30,out var pane) && pane.Owner==3 &&
            pane.Gap.Contains(20) && pane.Gap.Contains(75) && !pane.Gap.Contains(95),
            "the mullion blocks lighting while the glazed bay passes light between the sill and roof rail");
        var wallSprite=new Sprite(Kind.Prop,0,0,256,112,Design:Design.MapGlassRear);
        var wallArt=new Cutout(128,112,256,112);
        var wallPaint=new byte[256*112];
        Array.Fill(wallPaint,(byte)1);
        for(int y=0;y<112;y++)
        for(int x=0;x<256;x++)
            wallArt.Paint(x,y,y<6?0xff040305u:y<15 || y>=108 || x is >=22 and <26?0xff2c72ddu:0xffffae66u);
        var fitted=Builder.FitGlassRoomFrame(wallSprite,wallArt,wallPaint)!;
        int front=fitted.Depth-1;
        check(!fitted.Comparison.Hit(12,2,out _,out _) &&
            fitted.Comparison.Hit(12,20,out _,out _) &&
            !fitted.BlocksColumn(12,front,91,91) && fitted.BlocksColumn(23,front,91,91) &&
            fitted.BlocksColumn(12,front,100,100),
            "native Greenhouse paint leaves the backdrop empty, transmits light through glass and blocks it at the timber");
        var basinArt=new Cutout(16,32,32,32);
        var basinPaint=new byte[32*32];
        Array.Fill(basinPaint,(byte)1);
        for(int y=0;y<32;y++)
        for(int x=0;x<32;x++)basinArt.Paint(x,y,0xffffae66u);
        var basin=Builder.FitGreenhouseFixture(new(Kind.Prop,0,0,32,32,Design:Design.MapAnimalBasin),
            basinArt,basinPaint)!;
        var water=basin.WorldFaces.Where(f=>!f.CastsShadow).ToArray();
        check(water.Length==2 && water.All(f=>f.A.Z==7.5f && f.B.Z==f.A.Z && f.C.Z==f.A.Z) &&
            !basin.BlocksColumn(16,basin.Depth-1-8,6,6) && basin.BlocksColumn(1,basin.Depth-1-8,6,6),
            "the trough contains one level water surface and its stone sides cast independently");
        var troughPaint=new byte[32*32];
        Array.Fill(troughPaint,(byte)1);
        var planter=Builder.FitGreenhouseFixture(new(Kind.Prop,0,0,32,32,Design:Design.MapGlassPlanter),
            basinArt,troughPaint)!;
        var sharedHeights=new byte[256*132];
        var sharedOwners=new int[sharedHeights.Length];
        var sharedOpenings=new Dictionary<int,(int Owner,ShadowGap Gap)>();
        fitted.Stamp(1,0,112,0,256,132,sharedHeights,sharedOwners,openings:sharedOpenings);
        planter.Stamp(2,0,128,0,256,132,sharedHeights,sharedOwners,openings:sharedOpenings);
        check(sharedOpenings.TryGetValue(111*256+12,out var lightGap) && lightGap.Owner==1 &&
            lightGap.Gap.Contains(91) && sharedOwners[112*256+12]==2,
            "a fitted planter sits in front of the sill without closing the rear glass shadow gap");
        var matte=new bool[50*50];
        GlassRoomArt.KeepBackdrop(matte,50,50,32,96);
        check(matte[15*50+20] && !matte[16*50+20],
            "glazed rear paint never fills the walkable front or the empty floor beyond the wall");
        var bed=Builder.Make(Design.MapGlassPlanter,32,32,15);
        check(bed.Column(16,6)>bed.Column(16,0) && bed.Column(0,6)==0,
            "greenhouse planter has raised foliage and narrower soil inside its container");
    }
}
