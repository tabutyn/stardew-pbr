namespace StardewPBR;

internal static class RailBluffChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Walls(int x,int y)=>(x,y) switch
        {
            (27,35)=>542,(38,35)=>543,(52,35)=>543,(38,30)=>493,_=>-1
        };
        int Ground(int x,int y)=>(x,y) switch
        {
            (24,29)=>736,(25,29)=>737,
            (24 or 25,>=30 and <=34)=>339,_=>-1
        };
        check(RailBluff.Native(Walls,Ground) &&
            !RailBluff.Native((x,y)=>x==38 && y==30?492:Walls(x,y),Ground),
            "railroad wall requires the original long toe, stone course and two-column stair");
        check(RailBluff.Band(38,31,48,false)==RailBluff.Face &&
            RailBluff.Band(24,34,40,false)==RailBluff.Stair &&
            RailBluff.Band(38,37,-1,false)==0 && RailBluff.Band(54,31,493,false)==0,
            "mixed rock remains part of the same course while the path, track and tunnel stay separate");
        check(RailBluff.Height(468,468,574)==60 && RailBluff.Height(574,468,574)==0 &&
            new[]{(468,574),(475,566),(461,575)}.All(bounds=>
                Enumerable.Range(bounds.Item1,bounds.Item2-bounds.Item1).All(y=>
                    RailBluff.Height(y,bounds.Item1,bounds.Item2)>=RailBluff.Height(y+1,bounds.Item1,bounds.Item2) &&
                    RailBluff.Height(y,bounds.Item1,bounds.Item2)-RailBluff.Height(y+1,bounds.Item1,bounds.Item2)<1)),
            "the painted railroad face joins both landings without folding through the camera");
        var terrace=RailBluff.Terrace((x,y)=>y==28 || x==24 || x==53 && y==23);
        check(terrace.Contains((24,23)) && terrace.Contains((51,28)) &&
            !terrace.Contains((53,23)) && !terrace.Contains((51,29)),
            "the rail trail datum reaches its connected shelf without raising the lower yard");
        check(RailBluff.Band(40,24,542,false,true)==RailBluff.Upper &&
            RailBluff.Band(40,26,-1,true,true)==RailBluff.Ledge &&
            RailBluff.Band(40,30,492,false,true)==RailBluff.Face &&
            RailBluff.Band(24,33,-1,false,true)==RailBluff.Stair,
            "the upper rock, middle trail, lower bluff and stair remain separate");
        check(RailBluff.UpperToe(38*16+8)==399 && RailBluff.UpperToe(50*16+8)==383 &&
            RailBluff.UpperToe(50*16+16)==367 && RailBluff.UpperToe(32*16+16)==351 &&
            !RailBluff.NativeUpper((_,_)=>542),
            "the upper toe follows both turns with continuous interpolation and validates native stone");
        check(RailBluff.HasNorthBend(432) && RailBluff.UpperToe(424)==231 &&
            RailBluff.UpperToe(444)==266 &&
            Enumerable.Range(408,47).All(x=>RailBluff.UpperToe(x+1)-RailBluff.UpperToe(x) is >=0 and <=3),
            "the north Railroad bend follows the same monotone toe from any capture origin");
        check(RailBluff.FenceTile(359) && RailBluff.FenceTile(384) && RailBluff.FenceTile(409) &&
            !RailBluff.FenceTile(377) && !RailBluff.FenceTile(411),
            "railroad rails preserve native bars and gaps without claiming grass or bluff accents");
        check(RailBluff.BoulderTile(0,0,40) && RailBluff.BoulderTile(1,1,57) &&
            !RailBluff.BoulderTile(0,0,41),
            "the summit barrier matches all four native stone tiles");
        check(RailBluff.StairHeight(473)==48 && RailBluff.StairHeight(560)==0 &&
            RailBluff.StairHeight(574)==0 &&
            RailBluff.SeatStair(224,224,320,60,Reconstruction.Game)==108 &&
            RailBluff.SeatStair(320,224,320,60,Reconstruction.Game)==60,
            "both Railroad stair heads sit below their shelves and end at the painted lower landings");

        int EastStone(int x,int y)=>(x,y) switch {
            (35,2)=>466,(46,8)=>542,(62,10)=>541,(67,14)=>922,(57,37)=>541,(66,46)=>268,
            (68,28)=>416,(68,29)=>441,(68,36)=>541,_=>-1
        };
        int EastGround(int x,int y)=>y switch {13=>x==56?228:226,20=>472,_=>338+(x+y)%2};
        check(RailApproach.Native(EastStone,EastGround) &&
            !RailApproach.Native(EastStone,(x,y)=>x==55 && y==17?337:EastGround(x,y)),
            "the Railroad east reconstruction requires the native north wall and every timber tread");

        check(RailApproach.Band(40,4)==RailApproach.NorthWall &&
            RailApproach.Band(52,17)==RailApproach.MixedStairCheek &&
            RailApproach.Band(54,17)==RailApproach.EastWalk &&
            RailApproach.Band(62,33)==RailApproach.YardWall && RailApproach.Band(62,47)==0,
            "the north wall, timber flight, and rail-yard face use distinct terrain courses");

        int WestStone(int x,int y)=>(x,y) switch {
            (10,32)=>368,(13,31)=>467,(16,31)=>468,(17,32)=>492,(23,29)=>469,(23,30)=>494,_=>-1
        };
        var west=RailBluff.Terrace((_,_)=>true,upper:true);
        check(RailApproach.NativeWest(WestStone) && !RailApproach.NativeWest((x,y)=>x==23?-1:WestStone(x,y)) &&
            west.Contains((6,23)) && west.Contains((15,18)) && !west.Contains((3,24)) && !west.Contains((15,31)),
            "the native west Railroad shelf fills behind its upper rock courses and stops above the yard");
        check(RailApproach.WestBand(15,31)==RailApproach.WestWall && RailApproach.WestBand(15,40)==0 &&
            RailApproach.WestBand(4,36)==RailApproach.WestWall && RailApproach.WestBand(3,36)==0 &&
            RailApproach.WestBand(4,43)==0 && RailApproach.WestBand(24,32)==0 &&
            RailApproach.WestBand(26,32)==RailBluff.Stair &&
            RailApproach.West(230)==(497,607) && RailApproach.West(150).Lip>497 &&
            RailApproach.West(150).Toe>607,
            "the lower Railroad wall has one continuous crest and toe from the tunnel side to the steps");

        float Step(int row)=>RailApproach.WalkHeight(880,row);
        int turn=1076;
        check(Step(224)==120 && Step(320)==60 && Math.Abs(Step(272)-90)<.001f &&
            Enumerable.Range(224,96).All(row=>Step(row)-Step(row+1) is >0 and <1) &&
            RailApproach.WalkHeight(turn,RailApproach.North(turn).Toe)==120 &&
            RailApproach.Yard(848)==(RailBluff.Lip,RailBluff.Toe) &&
            RailApproach.ReturnRise(1088,360)==0 && RailApproach.ReturnRise(1104,360)==60 &&
            RailApproach.ReturnRise(1104,590)==0,
            "the timber flight joins level landings, and the north and yard bends meet their own floors");

        const int width=32;
        var paint=new SpriteProfiles(width+3,176);
        for(int y=39;y<140;y++)
        for(int x=0;x<width+3;x++)paint.Stone(x,y,(byte)(80+x%4*8+y%12),grass:y<41);
        Scene NorthWall(int top,int height,bool nativeInk)
        {
            var profiles=new SpriteProfiles(width,height);
            if(nativeInk)profiles.RailroadCliffs=paint;
            var tiles=Enumerable.Repeat(new TileInfo(false,RailBluffBand:RailApproach.NorthWall),
                width*height/256).ToArray();
            var frame=new Frame(width,height,new byte[3*width*height],new int[width*height],
                new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<System.Numerics.Vector2>(),
                Tiles:tiles,Area:new(768,top,width,height)){Profiles=profiles,Reconstruction=Reconstruction.Game};
            return new Scene(frame);
        }
        var full=NorthWall(16,144,true);
        var cut=NorthWall(96,64,true);
        var nominal=NorthWall(96,64,false);
        check(cut.Terrain!.Height(8)!=nominal.Terrain!.Height(8) &&
            Enumerable.Range(0,width*64).All(i=>
                cut.Terrain.Height(i)==full.Terrain!.Height(i+width*80) &&
                cut.SurfaceNormal[i]==full.SurfaceNormal[i+width*80] &&
                cut.Normal[i]==full.Normal[i+width*80]),
            "a clipped Railroad wall uses the same native crest, toe and rock normals as the wider view");
    }
}
