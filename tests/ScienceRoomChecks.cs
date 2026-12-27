namespace StardewPBR;

internal static class ScienceRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch
        {(6,19)=>949,(18,17)=>1005,(23,18)=>975,(28,8)=>632,(20,3)=>772,_=>-1};
        int Front(int x,int y)=>(x,y)==(7,18)?918:-1;
        int Extra(int x,int y)=>(x,y)==(18,14)?1181:-1;
        check(ScienceRoomArt.Native(Wall,Front,Extra) &&
            !ScienceRoomArt.Native(Wall,Front,(_,_)=>-1),
            "the workshop requires native wood counter, lab and upstairs furniture markers");
        check(ScienceRoomArt.FlatExtra(1063) && ScienceRoomArt.FlatExtra(265) &&
            !ScienceRoomArt.FlatExtra(315) && !ScienceRoomArt.FlatExtra(1181),
            "runner, bed rug and stair paint use the floor without consuming nearby fixtures");
        var matte=new bool[128*96];
        ScienceRoomArt.KeepBackdrop(matte,128,96,32,16);
        check(matte[40] && matte[31*128+40] && !matte[32*128+40],
            "cropped room removes the layered wallpaper footprint and retains the floor past the wall");
        var room=Builder.Make(Design.MapScienceWalls,176,64,5);
        var worktop=Builder.Make(Design.MapScienceCounter,64,32,23);
        var lab=Builder.Make(Design.MapScienceLab,96,32,23);
        check(room.Column(19,3)==room.Column(160,3) && room.Column(19,3)>35 &&
            worktop.Column(31,9)==worktop.Column(40,9) && lab.Column(53,9)>lab.Column(76,9),
            "workshop walls join through one plane and laboratory equipment rises above the counter");
        var bed=Builder.Make(Design.MapScienceBed,32,64,30);
        var table=Builder.Make(Design.MapScienceTable,48,48,34);
        check(bed.Column(15,2)>bed.Column(15,16) && bed.Underside(15,16)>4 &&
            table.Underside(20,14)>9 && table.Underside(6,5)==0 && table.SeparateShadowParts,
            "upstairs bed and kitchen table retain the openings between their legs");
        Structure Fitted(Design design,int w,int h,int tx,int ty)
        {
            var sprite=new Sprite(Kind.Prop,0,0,w,h,Design:design);
            var bounds=new MapWindow(tx*16,ty*16,w,h);
            var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],new[]{sprite},
                Array.Empty<System.Numerics.Vector2>(),Area:bounds);
            var art=new Cutout(w/2,h,w,h);
            var paint=new byte[w*h];
            Array.Fill(paint,(byte)1);
            return Builder.FitScienceFixture(sprite,frame,0,art,Builder.Make(design,w,h,30),paint)!;
        }
        bool At(Structure mesh,int x,int d,float z)=>mesh.BlocksColumn(x,mesh.Depth-1-d,z,z);
        var tablecloth=Fitted(Design.MapScienceTable,48,48,27,11);
        var stool=Fitted(Design.MapScienceSeat,16,32,18,17);
        check(!At(tablecloth,24,12,5) && At(tablecloth,24,12,13) &&
            !At(stool,8,5,2) && At(stool,8,5,7),
            "the fitted dining table and stool cast their tops while admitting light between the supports");
        var bench=Fitted(Design.MapScienceBench,32,48,8,3);
        check(!At(bench,9,19,5) && At(bench,9,19,17) && At(bench,6,19,26) && At(bench,22,19,26),
            "the upper workbench holds its distinct tall housings and clears below the left drawer opening");
        var colors=new int[16*32];
        Array.Fill(colors,1);
        var barArt=new Cutout(8,32,16,32);
        var chairArt=new Cutout(8,32,16,32);
        chairArt.Paint(6,16,0xff2924cc);
        barArt.Paint(6,16,0xff2924cc);
        chairArt.Paint(7,17,0xff2924cc);
        barArt.Paint(7,17,0xff1b2b68);
        ScienceRoomArt.SeatCounterPaint(colors,16,32,1,barArt,2,chairArt);
        check(colors[16*16+6]==2 && colors[17*16+7]==1,
            "only the identical exposed cushion pixels change from the counter to the stool");
        var fittedLab=Fitted(Design.MapScienceLab,96,32,16,16);
        check(At(fittedLab,21,9,18) && At(fittedLab,55,9,19) &&
            !At(fittedLab,76,9,18) && At(fittedLab,76,9,8),
            "the laboratory glassware and microscope stand above a level unobstructed work surface");
        var labSide=Fitted(Design.MapScienceLabSide,16,96,23,16);
        check(At(labSide,7,63,12) && At(labSide,7,22,18) &&
            labSide.WorldFaces.All(f=>f.A.Z<=22 && f.B.Z<=22 && f.C.Z<=22),
            "the long laboratory return extends in depth without turning the rear instruments into a tall wall");
    }
}
