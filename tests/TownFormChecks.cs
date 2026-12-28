using StardewPBR;

internal static class TownFormChecks
{
    static Structure Build(Design design,int w,int h)=>
        Builder.Make(design,w,h,Designs.Depth(design,w,h,0));

    internal static void Run(Action<bool,string> check)
    {
        var sam=Build(Design.MapSamHouse,128,164);
        check(sam.Hit(52,3,out _,out _) && !sam.Hit(12,14,out _,out _) &&
              sam.Hit(35,159,out _,out _) && sam.Hit(35,163,out _,out var sill) && sill.Y>.99f,"Sam's steep roof narrows at the ridge and the facade meets its sill");
        var samPaint=Enumerable.Range(0,128*164).Select(i=>
            sam.Hit(i%128,i/128,out _,out _)?(byte)1:(byte)0).ToArray();
        var fittedSam=SpriteSkin.Shape(sam,samPaint,true,.6f,compactRuns:true,
            surfaceOffset:(x,y)=>TownNative.SamHouseInset(x,y,0xffe4d494u));
        check(sam.Hit(24,132,out float sidingDepth,out _) &&
            fittedSam.Hit(24,132,out float glassPane,out _) && sidingDepth-glassPane>.85f &&
            fittedSam.Hit(44,4,out _,out _) && TownNative.SamHouseInset(10,132,0xffe4d494u)==0 &&
            ReferenceEquals(fittedSam.Faces,fittedSam.WorldFaces),
            "Sam's native aqua windows recede inside the walls while the actual chimney cap casts");
        bool TrailerInk(int x,int y)=>y is >=4 and <=59 && x is >=2 and <122 ||
            y>=60 && (x is >=19 and <=26 or >=46 and <=62 or >=98 and <=104);
        var trailerArt=Enumerable.Range(0,124*64).Select(i=>TrailerInk(i%124,i/124)?(byte)1:(byte)0).ToArray();
        var trailer=Builder.FitTownTrailer(trailerArt,(x,y)=>
            y is >=6 and <=12 && (x is >=34 and <=52 or >=88 and <=97)?0xff8a8a8au:
            x is >=19 and <=25 && y is >=33 and <=40?0xffaf8b53u:0xfffefefeu);
        check(trailer.NativeContacts && trailer.WorldFaces.All(f=>f.CastsShadow) &&
            Enumerable.Range(0,trailerArt.Length).All(i=>trailer.Hit(i%124,i/124,out _,out _)==(trailerArt[i]!=0)) &&
            trailer.Hit(44,9,out float roofHatch,out _) && trailer.Hit(58,9,out float roofPaint,out _) && roofHatch>roofPaint &&
            trailer.Hit(22,63,out float wheel,out _) && wheel<.7f &&
            trailer.Hit(53,61,out float step,out var stepNormal) && step<=1.4f && stepNormal.Z>.9f,
            "the native trailer fits its roof equipment, paired wheels and step using the same solid as the shadow");
        var haley=Build(Design.MapHaleyHouse,127,159);
        check(haley.Hit(22,11,out _,out _) && haley.Hit(83,6,out _,out _) && !haley.Hit(47,10,out _,out _)
            && haley.Hit(87,156,out _,out _) && !haley.Hit(49,155,out _,out _),
            "Haley's two roofs meet in a valley, with a separate raised planter");
        var alex=Build(Design.MapAlexHouse,142,159);
        check(alex.Hit(55,3,out _,out _) && !alex.Hit(130,26,out _,out _) && alex.Hit(130,83,out _,out _),
            "Alex's right-hand wing sits below the main roof");
        check(alex.Hit(30,158,out float houseFoot,out var houseWall) && houseFoot<1 && houseWall.Y>.99f &&
            alex.Hit(139,158,out float eastFoot,out _) && eastFoot<1,
            "George and Evelyn's siding reaches the same ground across the two roof sections");
        var hall=Build(Design.MapCommunityHall,192,160);
        var threshold=Build(Design.TownHallSteps,32,16);
        check(!hall.Hit(96,155,out _,out _) && hall.Hit(71,159,out float column,out _) && column<1 &&
            threshold.Hit(16,4,out float upper,out var upperFace) && upper==5 && upperFace.Z>.99f &&
            threshold.Hit(16,10,out float lower,out var lowerFace) && lower==2.05f && lowerFace.Z>.99f &&
            TownDetails.ReviewKey(Design.TownHallSteps)==Design.MapCommunityHall,
            "the Community Center owns the two painted steps once, at their original heights and review stop");
        uint ClockPaint(int x,int y)
        {
            float u=(x-95.5f)/12,v=(y-87.5f)/11;
            return u*u+v*v<1?0xfff5ffffu:0xff991144u;
        }
        var hallClock=TownNative.Attach(hall,Design.MapCommunityHall,ClockPaint);
        var hallPaint=Enumerable.Range(0,192*160).Select(i=>
            hall.Hit(i%192,i/192,out _,out _) && (i%192!=12 || i/192 is <100 or >103)?(byte)1:(byte)0).ToArray();
        var fittedHall=SpriteSkin.Shape(hallClock,hallPaint,true,.6f,stenciledShadowGaps:true,compactRuns:true);
        check(hall.Hit(96,86,out float unlitWall,out _) &&
            fittedHall.Hit(96,86,out float dial,out _) && dial-unlitWall>1 &&
            !fittedHall.Hit(12,102,out _,out _) && !fittedHall.Hit(96,155,out _,out _) &&
            ReferenceEquals(fittedHall.Faces,fittedHall.WorldFaces),
            "the painted clock sits forward of the wall, and the facade and step gaps agree with the shadow mesh");
        var mayor=Build(Design.MapMayorHouse,144,223);
        check(mayor.Column(23,65)>50 && mayor.Column(72,65)>50 &&
              mayor.Column(45,62)>45 && mayor.Column(4,80)==0,
            "the Mayor's porch has an independent projection above the entry");
        bool ManorTread(int row,float height)=>mayor.Hit(47,row,out float z,out var n) &&
            MathF.Abs(z-height)<.0001f && n.Z>.99f;
        check(ManorTread(192,7.3f) && ManorTread(197,4.65f) && ManorTread(203,2.35f) &&
            !mayor.Hit(47,208,out _,out _),
            "the Manor's three painted stair courses share a single grounded entry");
        int ManorColumn(int depth)=>mayor.RearDepth-depth-1;
        check(mayor.Column(70,ManorColumn(4))==7 && mayor.Column(70,ManorColumn(8))==0 &&
            mayor.Column(110,ManorColumn(10))==7 && mayor.Column(143,ManorColumn(10))==8.65f,
            "the Manor planter wraps the porch foot and keeps the soil below the raised rim");
        var blacksmith=Build(Design.MapBlacksmith,80,127);
        check(blacksmith.Hit(38,9,out _,out _) && !blacksmith.Hit(77,28,out _,out _) &&
              blacksmith.Hit(33,116,out _,out _) && blacksmith.Hit(66,16,out _,out var flue) && flue.Z>.99f,
            "forge keeps its own five tile gable and the chimney cap, separate from the pipe");
        var museum=Build(Design.MapMuseum,144,128);
        check(museum.Hit(5,127,out float plinth,out var siding) && plinth<1 && siding.Y>.99f &&
            museum.Hit(133,127,out float wing,out _) && wing<1 &&
            museum.Hit(71,125,out float post,out _) && post<3 &&
            museum.Hit(88,110,out _,out _) && !museum.Hit(88,119,out _,out _),
            "museum foundations and log supports reach the grass around the open inset entrance");
        check(museum.ForwardDepth==3 && museum.WorldFaces.Any(t=>t.A.Y>2.7f && t.A.Z>42) &&
            museum.Column(88,museum.RearDepth+1)>42 && museum.Underside(88,museum.RearDepth+1)>41,
            "the projecting log ends use the same solid above the unobstructed museum path");
        check(blacksmith.Hit(0,38,out _,out var pitch) && pitch.X<-.6f && pitch.Z>.6f &&
            blacksmith.Hit(40,0,out _,out var ridge) && ridge.Z>.99f &&
            blacksmith.Hit(72,125,out float foundation,out var facade) && foundation<2 && facade.Y>.99f,
            "the forge roof begins at the painted eave and its south wall ends at street level");
        var beach=Build(Design.MapBeachCabin,80,112);
        check(beach.Hit(39,7,out _,out _) && !beach.Hit(5,15,out _,out _) &&
              beach.Hit(39,107,out _,out _),
            "Elliott's cabin has tapered rear eaves and a grounded timber front");
    }
}
