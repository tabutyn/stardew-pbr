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
        int[] bays={1,3,10,11,1978,1979,1980,1981,2010,2011,2012,2013,2042,2043,2044,2045,2074,2077};
        check(bays.All(id=>(GlassRoomArt.Rear(id)?1:0)+(GlassRoomArt.LeftBay(id)?1:0)+
            (GlassRoomArt.RightBay(id)?1:0)==1) && !GlassRoomArt.Rear(2014) && !GlassRoomArt.LeftBay(1982),
            "all native greenhouse pane and cap IDs belong to one bay without adopting the basin or planters");
        const int w=320,h=384;
        var map=new byte[w*h];
        var owners=new int[w*h];
        int pieces=0;
        void Border(int x,int y,int id)
        {
            var trim=GlassRoomArt.Border(x,y,id)!.Value;
            var part=IndoorWall.Cap(16,16,trim);
            if(!float.IsFinite(part.Center.Y) || !part.Hit(8,8,out float z,out _) || z!=GlassRoomArt.RailHeight)
                throw new Exception($"Missing greenhouse rim {id} at ({x},{y})");
            part.Stamp(++pieces,x*16,(y+1)*16,0,w,h,map,owners);
        }
        Border(0,1,32);Border(19,1,36);
        for(int y=2;y<=21;y++){Border(0,y,64);Border(19,y,68);}
        int[] south={160,161,165,165,165,165,165,165,165,162,-1,163,165,165,165,165,165,165,166,167};
        for(int x=0;x<south.Length;x++)if(south[x]>=0)Border(x,22,south[x]);
        Border(9,23,96);Border(10,23,165);Border(11,23,130);
        bool Full(int x,int y)=>map[y*w+x]==GlassRoomArt.RailHeight;
        check(pieces==64 && GlassRoomArt.Border(19,1,11) is {Cutaway:true} && GlassRoomArt.Border(10,22,165)==null && GlassRoomArt.Border(4,8,64)==null &&
            Enumerable.Range(128,224).All(y=>Full(15,y) && Full(304,y) && !Full(16,y) && !Full(303,y)) &&
            !Full(15,127) && !Full(304,127),
            "greenhouse returns meet the sill at both ends without extending a second wall behind the windows");
        check(Enumerable.Range(16,288).All(x=>Full(x,379)==(x<160 || x>=176)) &&
            Enumerable.Range(360,24).All(y=>Full(159,y) && Full(176,y) && Enumerable.Range(160,16).All(x=>!Full(x,y))) &&
            Full(12,371) && Full(307,371) && !Full(8,383) && !Full(311,383),
            "the continuous greenhouse perimeter turns at both corners and admits light through the entire door");
        check(Enumerable.Range(352,24).All(y=>!Full(49,y)) && Full(49,376) && Full(49,383),
            "the last greenhouse planter and its front light fit entirely inside the sill");
        var edging=Builder.Make(Design.MapGlassEdging,16,16,Designs.Depth(Design.MapGlassEdging,16,16,0));
        check(Enumerable.Range(0,256).All(i=>edging.Hit(i%16,i/16,out float z,out var n) && z==3 &&
              n==System.Numerics.Vector3.UnitZ && edging.Column(i%16,i/16+3)==3) &&
              edging.ForwardDepth==3 && edging.Column(7,0)==0,
            "the glasshouse timber frame has a full tile of level contacts and no overlap at the joints");
        const int span=64;
        var border=new int[span*span];
        for(int y=16;y<48;y++)Array.Fill(border,y<32?1:2,y*span+16,16);
        var plot=new Scene(new Frame(span,span,new byte[3*span*span],border,new Sprite[]{
            new(Kind.Ground,0,0,span,span),
            new(Kind.Prop,16,16,16,16,32,16,Design.MapGlassEdging),
            new(Kind.Prop,16,32,16,16,48,16,Design.MapGlassEdging)},Array.Empty<System.Numerics.Vector2>())
            {Indoors=true,Reconstruction=Reconstruction.Game});
        byte[] Stamp(int y)
        {
            var pixels=new byte[Scene.CursorStampSize*Scene.CursorStampSize];
            plot.CursorStamp(plot.Pick(22,y),null,pixels);
            return pixels;
        }
        var stamp=Stamp(24);
        check(stamp.Contains((byte)2) && Enumerable.Range(27,11).All(y=>
            Stamp(y).SequenceEqual(stamp) && plot.LanternTarget(plot.Pick(22,y)).Y==y+3.5f),
            "the greenhouse cursor ring and suspended lamp cross the bed joint without turning back");
        check(Enumerable.Range(19,32).All(y=>plot.Blocks(y*span+22,2.9f,-1) &&
            !plot.Blocks(y*span+22,3.1f,-1)) && !plot.Blocks(51*span+22,1,-1),
            "the timber border blocks low rays continuously down to the soil");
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
        check(GlassRoomArt.CapRow(wallSprite,72,0)==8 &&
            GlassRoomArt.CapRow(wallSprite with {Design=Design.MapGlassLeft,Width=16},0,0)==23 &&
            GlassRoomArt.CapRow(wallSprite with {Design=Design.MapGlassRight,Width=16},15,0)==23,
            "the Greenhouse top rail follows both mitred corners without picking up the dark backdrop");
        var wallArt=new Cutout(128,112,256,112);
        var wallPaint=new byte[256*112];
        Array.Fill(wallPaint,(byte)1);
        for(int y=0;y<112;y++)
        for(int x=0;x<256;x++)
            wallArt.Paint(x,y,y<6?0xff040305u:y<15 || y>=108 || x is >=22 and <26?0xff2c72ddu:0xffffae66u);
        var fitted=Builder.FitGlassRoomFrame(wallSprite,wallArt,wallPaint)!;
        int front=fitted.RearDepth-1;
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
        var raised=new Dictionary<int,(int Owner,float Bottom)>();
        fitted.Stamp(1,0,112,0,256,132,sharedHeights,sharedOwners,raised,sharedOpenings);
        planter.Stamp(2,0,128,0,256,132,sharedHeights,sharedOwners,raised,sharedOpenings);
        check(sharedOpenings.TryGetValue(111*256+12,out var lightGap) && lightGap.Owner==1 &&
            lightGap.Gap.Contains(91) && sharedOwners[112*256+12]==1 &&
            sharedOpenings.TryGetValue(112*256+12,out var under) && under.Gap.Contains(91) &&
            !under.Gap.Contains(1) && !under.Gap.Contains(103.5f),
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
