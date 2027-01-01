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
        var flight=RoomLanding.Read(14,25,StairBack)!;
        check(flight!=null && RoomLanding.Read(14,25,(x,y)=>x==7 && y==10?-1:StairBack(x,y))==null,
            "only the complete double stair and both landings establish a loft");
        var edges=Enumerable.Range(0,33).Select(RoomLanding.Height).ToArray();
        check(edges[0]==17 && edges[^1]==0 && edges.Zip(edges.Skip(1),(a,b)=>a-b).All(v=>v is 0 or 1) &&
            edges[5]==17 && edges[9]==13 && edges[12]==13 && edges[17]==8 &&
            edges[21]==8 && edges[25]==4 && edges[28]==4,
            "the four native stair risers are vertical and separated by flat treads");
        int Raised(int x,int y)=>x is >2 and <13 && y is >2 and <10?123:StairBack(x-2,y-2);
        var shifted=RoomLanding.Read(18,30,Raised)!;
        check(shifted.Raised(2,9) && shifted.Raised(10,10) && shifted.Raised(8,2) &&
            !shifted.Raised(8,10) && !shifted.Raised(8,1) && shifted.Grade(9,11)!.Value.Bottom==
            shifted.Grade(10,12)!.Value.Top && shifted.Grade(9,13)==null,
            "the Wizard stair joins both upper floor and lower floor and excludes the side cutouts");

        Structure Fixture(Design design,int w,int h)
        {
            var sprite=new Sprite(Kind.Prop,0,0,w,h,BaseY:h,Depth:16,Design:design);
            var ink=new Cutout(w/2,h,w,h);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)ink.Paint(x,y,0xff806348);
            return Builder.FitWizardFixture(sprite,ink,Enumerable.Repeat((byte)1,w*h).ToArray())!;
        }
        check(WizardRoomArt.BasementWallTile(2,1435) && !WizardRoomArt.BasementWallTile(3,1335) &&
            IndoorWall.Model(Design.MapWizardRoomBasementWall) && IndoorWall.Model(Design.MapWizardRoomLeftTrim),
            "basement and tower walls register individual sprite placements");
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
        var sill=RoomSprite.Get(new("towninterior",32,165)).Return(new(4,false));
        check(sill.BlocksColumn(8,14,3,3) && !sill.BlocksColumn(8,14,6,6),
            "the Wizard basement foreground board casts as a low sill");
        bool Casts(Structure mesh,int x,int d,float z)=>
            mesh.BlocksColumn(x,mesh.RearDepth-1-d,z,z);
        var pot=Fixture(Design.MapWizardRoomCauldron,48,48);
        var liquid=pot.WorldFaces.Where(f=>!f.CastsShadow).ToArray();
        check(liquid.Length==48 && liquid.All(f=>f.Normal.Z>.999f && f.A.Z==17 && f.B.Z==17 && f.C.Z==17) &&
            Casts(pot,24,6,12) && !Casts(pot,24,6,17),
            "the Wizard cauldron has a level noncasting liquid plane inside its physical rim");

        var hearth=Builder.Make(Design.RoomStoneHearth,32,80,16);
        check(!Casts(hearth,16,6,12) && Casts(hearth,4,6,12) && Casts(hearth,16,15,12),
            "the Wizard hearth admits light into the mouth while blocking on its jamb and back wall");
        check(WizardRoomArt.Fern(0xff205024u) && !WizardRoomArt.Fern(0xff234f81u),
            "the foreground fern color can be separated from the adjoining wood");
    }
}
