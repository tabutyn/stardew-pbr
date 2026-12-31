using StardewPBR;

// Recreate the geometric constraints at the Town pins without distributing art.
internal static class TownReviewChecks
{
    static Structure Build(Design d,int w,int h)=>Builder.Make(d,w,h,Designs.Depth(d,w,h,0));
    static byte[] Mask(int w,int h,Func<int,int,bool> ink)=>
        Enumerable.Range(0,w*h).Select(i=>ink(i%w,i/w)?(byte)1:(byte)0).ToArray();

    internal static void Run(Action<bool,string> check)
    {
        var truck=Build(Design.TownPickup,64,112);
        check(new[]{23,31,40}.All(y=>truck.Hit(25,y,out float z,out var n) &&
                Math.Abs(z-15)<.001f && n.Z>.99f),
            "the entire marked line of pickup bed boards stays below the cab at the same elevation");
        check(truck.Hit(32,85,out _,out var middle) && middle.Z>.99f &&
            truck.Hit(16,91,out _,out var left) && left.X<-.2f &&
            truck.Hit(48,91,out _,out var right) && right.X>.2f,
            "the two sloping pickup shoulders flank a flat hood");
        var manor=Build(Design.MapMayorHouse,144,223);
        check(manor.Hit(15,153,out float rear,out _) && manor.Hit(16,153,out float lip,out _) && lip-rear>20,
            "the Manor gable starts after the last recessed trim pixel");
        var museum=Build(Design.MapMuseum,144,128);
        var wall=Builder.FitMuseum(Mask(144,128,(x,y)=>museum.Hit(x,y,out _,out _)),(_,_)=>0xff124567);
        bool Blocked(int d)=>wall.BlocksColumn(72,wall.RearDepth-1-d,25,25);
        check(Blocked(5) && !Blocked(11) && !Blocked(12) && Blocked(17) &&
            wall.Hit(83,87,out float log,out var end) && Math.Abs(log-43.25f)<.01f && end.Y>.99f &&
            ReferenceEquals(wall.WorldFaces,wall.Faces),
            "museum logs project forward while light can cross between each column and the siding");
        uint Paint(int x,int y)=>x>=24 && x<37 && y>=114?0xff444444u:
            x>=13 && x<30 && y>=104?0xff1c0f51u:0xff001122u;
        var forge=Builder.TownBlacksmithShell(Paint,Mask(80,127,(x,y)=>x is <21 or >23 || y<123));
        check(forge.Hit(11,71,out _,out var brick) && brick.Y>.98f &&
            forge.Hit(70,15,out _,out var cap) && cap.Z>.98f &&
            forge.Hit(55,111,out float door,out _) && Math.Abs(door-15.15f)<.01f,
            "smithy roof stops at brick, the cap is level and the door meets the front wall");
        bool Coal(int x)=>forge.BlocksColumn(x,forge.RearDepth-4,6,6);
        check(Coal(25) && !Coal(30) && Coal(35) &&
            !forge.Hit(21,123,out _,out _) && !forge.Hit(23,124,out _,out _) &&
            Enumerable.Range(107,6).All(y=>forge.Hit(25,y,out float z,out _) && 126.5f-y-z is >4 and <6),
            "smithy has continuous barrel staves, an open bucket and daylight beside the narrow red foot");

        bool Has(int x,int y,int id)=>x==67 && (id==866 && y is 76 or 77 || id==898 && y==77 || id==930 && y==78);
        check(TownFenceArt.ReturnEnd(67,76,80,866,Has)==77 &&
            TownFenceArt.ReturnEnd(67,76,80,866,(x,y,id)=>id!=930 && Has(x,y,id))==78,
            "an overlapping Front turn ends the picket run only with its lower stamp present");
        var pickets=Builder.TownFence(Design.TownPanel,Mask(16,32,(x,y)=>x is 5 or 9 || y is 7 or 8));
        check(pickets.Hit(9,7,out float post,out _) && pickets.Hit(8,7,out float board,out _) &&
            Math.Abs(post-board-1)<.01f && !pickets.Hit(8,14,out _,out _),
            "the rear crossbar sits behind the upright and leaves the gap clear");
        var bench=Builder.TownHardware(Design.TownBench,32,32,Mask(32,32,(_,y)=>y>=12));
        check(new[]{2,29}.All(x=>bench.Hit(x,14,out var arm,out var n) && arm==12 && n.Z>.99f &&
            bench.Hit(x,22,out var support,out _) && support>7) &&
            bench.Hit(12,20,out var seat,out _) && seat<7,
            "both projecting bench arms rise above the seat with supports at the front");

        var capInk=Enumerable.Range(0,256).Select(i=>i%16<5?ShoreFit.Contact.Land:ShoreFit.Contact.Water).ToArray();
        var shared=new ShoreFit.Contact[256];
        var shore=new ShoreFit();
        shore.Add(0,0,new(0,-8,capInk,false,Dry.S,true));
        shore.Add(0,1,new(0,-8,shared));
        shore.Solve(pond:true);
        check(shore.Mesh(0,0).Height(0,11)==0 && shore.Mesh(0,0).Height(12,11)==-8 &&
            shore.Mesh(0,1).Height(12,1)==-8 && shared.All(c=>c==ShoreFit.Contact.Water),
            "dry bridge support crosses the seam only under soil, leaving adjacent water and cached ink intact");
        check(new[]{150,151,152,420,GroundTiers.SecondaryTurf+741,GroundTiers.StreetTurf+643}.All(id=>
            GroundTiers.Fit(16,16,Enumerable.Repeat(id,9).ToArray(),(frame,_,_)=>frame==id?0xff24b76bu:0u)?[8*17+8]==2*GroundTiers.Units),
            "animated flowers, extra atlas grass and Town margins stand on the same turf tier");
        var curb=GroundTiers.Pave(16,16,null,new(){(4,643,true)},(_,_,_,_)=>0xff628aa2u);
        check(curb[8*17+8]==44,"the raised paving rim cannot overflow into the upper course flag");
    }
}
