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

        Structure Fixture(Design design,int w,int h)
        {
            var sprite=new Sprite(Kind.Prop,0,0,w,h,BaseY:h,Depth:16,Design:design);
            var ink=new Cutout(w/2,h,w,h);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)ink.Paint(x,y,0xff806348);
            return Builder.FitWizardFixture(sprite,ink,Enumerable.Repeat((byte)1,w*h).ToArray())!;
        }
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
