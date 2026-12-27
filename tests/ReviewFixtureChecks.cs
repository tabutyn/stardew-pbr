using System.Numerics;

namespace StardewPBR;

internal static class ReviewFixtureChecks
{
    internal static void Run(Action<bool,string> check)
    {
        static Structure Shape(Design d,int width,int height)=>
            Builder.Make(d,width,height,Builder.Shell(d).Depth);
        var mill=Shape(Design.Mill,64,128);
        check(Enumerable.Range(71,4).All(y=>mill.Hit(20,y,out _,out var n) && n==Vector3.UnitZ) &&
            mill.Hit(20,76,out _,out var lower) && lower==Vector3.UnitY &&
            mill.Hit(20,68,out _,out var upper) && upper==Vector3.UnitY,
            "the marked mill course is a horizontal shelf between two flat fronts");
        var hutch=Shape(Design.Hutch,112,112);
        check(hutch.Hit(9,56,out _,out var bevel) && bevel.X<-.7f && bevel.Y>.7f &&
            hutch.Hit(56,50,out _,out var face) && face==Vector3.UnitY,
            "the Hutch turns on a diagonal course below the clean upright center plaque");
        var bars=Shape(Design.MapHutchBars,16,32);
        var bowl=Shape(Design.MapHutchBowl,16,16);
        check(bars.BlocksColumn(6,1,24,24) && !bars.BlocksColumn(9,1,24,24) &&
            bowl.Column(8,6)==1 && bowl.Column(1,6)==3 && bowl.Column(8,0)==3 && bowl.Column(8,11)==3 && bowl.Column(14,6)==3,
            "Hutch bars cast separately and four raised bowl edges surround a recessed bed");
        var tv=Shape(Design.FurnitureTubeTV,30,44);
        check(tv.Hit(15,37,out _,out var baseFace) && baseFace==Vector3.UnitY &&
            tv.Hit(15,18,out _,out var screen) && screen==Vector3.UnitY &&
            tv.Hit(15,8,out _,out var top) && top==Vector3.UnitZ,
            "the budget TV has a square drawer cabinet, flat screen and horizontal housing");
        var leaf=new byte[16*32];
        for(int row=8;row<=20;row++)foreach(int x in new[]{4,11})leaf[row*16+x]=1;
        foreach(var shape in new[]{Design.PottedFlowerSprigs,Design.PottedRosette})
        {
            var plant=Builder.FitLeafRuns(new(Kind.Prop,0,0,16,32,Design:shape),leaf)!;
            check(plant.Comparison.Hit(4,11,out _,out _) && !plant.Comparison.Hit(7,11,out _,out _) &&
                Enumerable.Range(0,plant.Depth).All(row=>!plant.BlocksColumn(7,row,14,14)) &&
                Enumerable.Range(0,plant.Depth).Any(row=>plant.BlocksColumn(4,row,14,14)),
                $"{shape} preserves gaps between single-pixel leaves in geometry and shadows");
        }
        check(MachinePaint.MetalTexel(Design.DriedSunflowers,15,6,8) &&
            !MachinePaint.MetalTexel(Design.DriedSunflowers,15,6,22),
            "the blue sunflower vessel alone receives the metallic finish");
        var camera=Shape(Design.TripodCamera,16,28);
        check(camera.Hit(8,10,out var center,out var cn) && camera.Hit(4,10,out var edge,out _) &&
            cn==Vector3.UnitY && Math.Abs(center-edge)<.001f,
            "the tripod camera keeps a flush red face across the painted latch");
        var glass=new Cutout(8,128,16,128);
        var mask=new byte[16*128];
        for(int x=0;x<16;x++)
        for(int y=24-x;y<60;y++)
        {
            glass.Paint(x,y,y<32-x?0xff2c72ddu:0xffffae66u);
            mask[y*16+x]=1;
        }
        var corner=Builder.FitGlassRoomFrame(new(Kind.Prop,0,0,16,128,Design:Design.MapGlassLeft),glass,mask)!;
        check(Enumerable.Range(0,16).All(x=>corner.Hit(x,26-x,out var z,out var n) &&
            z==104 && n==Vector3.UnitZ),"the diagonal greenhouse corner carries a level crown");
        var water=new Cutout(16,32,32,32);
        var full=Enumerable.Repeat((byte)1,1024).ToArray();
        var trough=Builder.FitGreenhouseFixture(new(Kind.Prop,0,0,32,32,Design:Design.MapAnimalBasin),water,full)!;
        check(Enumerable.Range(15,6).All(y=>trough.Hit(16,y,out var z,out var n) && z==7.5f && n==Vector3.UnitZ)
            && trough.Hit(16,22,out _,out var front) && front==Vector3.UnitY,
            "the last blue texel is water and the lower row faces the aisle");
        const int w=96,h=112;
        var lamp=new Sprite(Kind.Prop,40,32,16,32,Design:Design.MapHutchLamp);
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h),lamp},Array.Empty<Vector2>()){Indoors=true});
        var light=new OrbitLight(scene,default,new Vector3(-200,-200,52));
        var lit=light.Exposure(new Vector3(48,80,0),Vector3.UnitZ,0);
        check(lit.Z>lit.Y && lit.Y>lit.X && lit.X>0 && HutchHardware.Lamps(Design.Hutch).Count()==2,
            "the two tank emitters and the indoor sconces use the blue fixture pass");
    }
}
