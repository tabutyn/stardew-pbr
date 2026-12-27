namespace StardewPBR;

internal static class WizardRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int TowerWall(int x,int y)=>(x,y) switch{(7,1)=>579,(2,20)=>1242,_=>-1};
        int TowerFront(int x,int y)=>(x,y) switch{(2,19)=>1210,(11,9)=>701,_=>-1};
        int BasementWall(int x,int y)=>(x,y) switch{(4,1)=>1289,(6,4)=>1367,(12,4)=>1266,_=>-1};
        int BasementFront(int x,int y)=>(x,y)==(12,2)?1202:-1;
        check(WizardRoomArt.Native(false,TowerWall,TowerFront) &&
            WizardRoomArt.Native(true,BasementWall,BasementFront) &&
            !WizardRoomArt.Native(false,TowerWall,BasementFront) &&
            !WizardRoomArt.Native(true,TowerWall,BasementFront),
            "only the compatible native Wizard room tiles activate fixture geometry");

        int StairBack(int x,int y)=>(x,y) switch
        {
            (7,8)=>1375,(8,8)=>1374,(7,11)=>574,(8,11)=>575,
            (7 or 8,9 or 10)=>1043,_=>-1
        };
        check(WizardRoomArt.NativeStair(StairBack,TowerWall,TowerFront) &&
            !WizardRoomArt.NativeStair((x,y)=>x==7 && y==10?-1:StairBack(x,y),TowerWall,TowerFront),
            "only the complete native stair and both landings establish the Wizard loft");
        var edges=Enumerable.Range(144,33).Select(WizardRoomArt.StairHeight).ToArray();
        check(edges[0]==17 && edges[^1]==0 && edges.Zip(edges.Skip(1),(a,b)=>a-b).All(v=>v is 0 or 1) &&
            edges[5]==17 && edges[9]==13 && edges[12]==13 && edges[17]==8 &&
            edges[21]==8 && edges[25]==4 && edges[28]==4,
            "the four native stair risers are vertical and separated by flat treads");
        check(WizardRoomArt.LoftTile(1,7) && WizardRoomArt.LoftTile(8,8) &&
            !WizardRoomArt.LoftTile(6,8) && WizardRoomArt.StairTile(7,9)!.Value.Bottom==
            WizardRoomArt.StairTile(8,10)!.Value.Top && WizardRoomArt.StairTile(7,11)==null,
            "the Wizard stair joins both upper floor and lower floor and excludes the side cutouts");

        Structure Fixture(Design design,int w,int h)
        {
            var sprite=new Sprite(Kind.Prop,0,0,w,h,BaseY:h,Depth:16,Design:design);
            var ink=new Cutout(w/2,h,w,h);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)ink.Paint(x,y,0xff806348);
            return Builder.FitWizardFixture(sprite,ink,Enumerable.Repeat((byte)1,w*h).ToArray())!;
        }
        foreach(var model in new[]{Design.MapWizardRoomLeftTrim,Design.MapWizardRoomRightTrim,
            Design.MapWizardRoomBasementRightTrim})
        {
            var (left,right)=WizardRoomArt.TrimEdges(model);
            var edgeArt=new Cutout(8,64,16,64);
            byte[] paint=new byte[16*64];
            for(int y=0;y<64;y++)
            for(int x=left;x<right;x++)
            {
                paint[y*16+x]=1;
                edgeArt.Paint(x,y,0xff806348);
            }
            var trim=Builder.FitWizardFixture(new Sprite(Kind.Prop,0,0,16,64,BaseY:64,Design:model),
                edgeArt,paint)!;
            check(trim.RearDepth==52 && trim.WorldFaces.All(face=>
                Math.Abs(face.Normal.X)>.999f || Math.Abs(face.Normal.Y)>.999f || Math.Abs(face.Normal.Z)>.999f) &&
                trim.BlocksColumn((left+right)/2,26,6,6) && !trim.BlocksColumn(left>0?4:12,26,6,6),
                "the Wizard side trim shares an axial cap and upright shadow face across repeated tiles");
        }
        var wallPaint=new byte[32*64];
        for(int y=6;y<64;y++)
        for(int x=0;x<32;x++)
            wallPaint[y*32+x]=(byte)(x is >=16 and <20 && y<12?0:1);
        var rear=Builder.FitWizardFixture(new Sprite(Kind.Prop,0,0,32,64,BaseY:64,
            Design:Design.MapWizardRoomBasementWall),new Cutout(16,64,32,64),wallPaint)!;
        check(WizardRoomArt.BasementWallTile(2,1435) && !WizardRoomArt.BasementWallTile(3,1335) &&
            rear.BlocksColumn(5,1,52,52) && !rear.BlocksColumn(17,1,52,52) && rear.BlocksColumn(17,1,40,40),
            "native Wizard basement planks share a continuous rear wall with the painted cap break");
        check(WizardRoomArt.BehindBasementWall(32,63) && !WizardRoomArt.BehindBasementWall(32,64) &&
            !WizardRoomArt.BehindBasementWall(31,63) &&
            WizardRoomArt.BasementFixtureLift(Design.MapWizardRoomLamp,32)==36,
            "the rear boards occupy the cutaway above the floor and carry the wall sconce");
        int ladderLift=WizardRoomArt.BasementFixtureLift(Design.MapWizardRoomLadder,64);
        var ladderPaint=new byte[16*48];
        for(int y=0;y<48;y++)
        for(int x=2;x<13;x++)
            ladderPaint[y*16+x]=(byte)(x<5 || x>=10 || y%8<4?1:0);
        var ladder=Builder.FitWizardFixture(new Sprite(Kind.Prop,0,16,16,48,BaseY:64,
            Design:Design.MapWizardRoomLadder,Level:ladderLift),new Cutout(8,64,16,48),ladderPaint)!;
        var ladderPoints=ladder.WorldFaces.SelectMany(face=>new[]{face.A,face.B,face.C}).ToArray();
        check(ladderPoints.Min(p=>p.Y)==-ladderLift && ladderPoints.Min(p=>p.Z)==-ladderLift &&
            ladder.Comparison.Hit(3,47,out _,out _) && !ladder.Comparison.Hit(7,47,out _,out _),
            "the Wizard ladder seats against its wall and floor with clear rung openings");
        var sill=Fixture(Design.MapWizardRoomBasementFront,32,16);
        check(sill.BlocksColumn(8,2,3,3) && !sill.BlocksColumn(8,2,6,6),
            "the Wizard basement foreground board casts as a low sill");
        bool Casts(Structure mesh,int x,int d,float z)=>
            mesh.BlocksColumn(x,mesh.RearDepth-1-d,z,z);
        var pot=Fixture(Design.MapWizardRoomCauldron,48,48);
        var liquid=pot.WorldFaces.Where(f=>!f.CastsShadow).ToArray();
        check(liquid.Length==48 && liquid.All(f=>f.Normal.Z>.999f && f.A.Z==17 && f.B.Z==17 && f.C.Z==17) &&
            Casts(pot,24,6,12) && !Casts(pot,24,6,17),
            "the Wizard cauldron has a level noncasting liquid plane inside its physical rim");

        var hearth=Fixture(Design.MapWizardRoomHearth,32,80);
        check(!Casts(hearth,16,6,12) && Casts(hearth,4,6,12) && Casts(hearth,16,15,12),
            "the Wizard hearth admits light into the mouth while blocking on its jamb and back wall");
        check(WizardRoomArt.Fern(0xff205024u) && !WizardRoomArt.Fern(0xff234f81u),
            "the foreground fern color can be separated from the adjoining wood");
    }
}
