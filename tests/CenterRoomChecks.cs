using System.Numerics;

namespace StardewPBR;

internal static class CenterRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        static CenterRoomArt.Layout Layout(int tank,int vault,int boiler,int crate)
        {
            int Wall(int x,int y)=>(x,y) switch
            {
                (34,8)=>1529,(62,12)=>boiler,(53,5)=>crate==2098?2007:-1,(54,5)=>vault,(39,9)=>crate,_=>-1
            };
            int Front(int x,int y)=>(x,y) switch
            {
                (31,4)=>1398,(38,7)=>tank,(39,7)=>crate==2098?2066:-1,_=>-1
            };
            return CenterRoomArt.Resolve(Wall,Front);
        }
        check(Layout(1747,1792,1809,0)==CenterRoomArt.Layout.Ruins &&
            Layout(1651,1632,1647,0)==CenterRoomArt.Layout.Restored &&
            Layout(-1,2008,1809,2098)==CenterRoomArt.Layout.Warehouse &&
            Layout(1651,1792,1647,0)==CenterRoomArt.Layout.Unrecognized,
            "community hall fixtures follow each authenticated ruins, restoration or warehouse layout");
        check(CenterRoomArt.Tile(Design.MapCenterTank,1815,CenterRoomArt.Layout.Ruins) &&
            CenterRoomArt.Tile(Design.MapCenterTank,1719,CenterRoomArt.Layout.Restored) &&
            !CenterRoomArt.Tile(Design.MapCenterTank,1719,CenterRoomArt.Layout.Ruins) &&
            !CenterRoomArt.Tile(Design.MapCenterTank,1657,CenterRoomArt.Layout.Restored),
            "aquarium glass uses the selected layout without claiming the adjacent wall");
        var tank=Builder.Make(Design.MapCenterTank,96,48,28);
        var gaps=new Dictionary<int,(int Owner,ShadowGap Gap)>();
        tank.Stamp(1,0,52,0,128,100,new byte[128*100],new int[128*100],openings:gaps);
        check(tank.SeparateShadowParts && gaps.TryGetValue(34*128+48,out var glass) &&
            glass.Gap.Contains(12) && !gaps.ContainsKey(49*128+2),
            "aquarium rims and corner posts cast shadows while light passes between the panes");
        var boiler=Builder.Make(Design.MapCenterBoiler,32,64,25);
        check(boiler.Column(16,12)>boiler.Column(4,12) &&
            boiler.Underside(16,12)>1 && boiler.SeparateShadowParts,
            "boiler shell and steam pipe sit on feet with clear space under the center");
        var vault=Builder.Make(Design.MapCenterVault,64,80,26);
        check(vault.Column(30,13)==50 && vault.Underside(0,25)==45 && vault.Underside(30,13)==0,
            "vault door and casing have volume without spreading across the floor");
        check(CenterRoomArt.CrateTop(2067) && !CenterRoomArt.CrateTop(2099) &&
            CenterRoomArt.Paired(1975,1976) && !CenterRoomArt.Paired(1975,2067),
            "warehouse crate tops join only their matching halves");
        Structure Fitted(Design design,CenterRoomArt.Layout layout,int width,int height,byte[]? sample=null)
        {
            var paint=sample??new byte[width*height];
            if(sample==null)Array.Fill(paint,(byte)1);
            var sprite=new Sprite(Kind.Prop,0,0,width,height,Design:design);
            return Builder.FitCenterFixture(sprite,layout,new Cutout(width/2,height,width,height),paint)!;
        }
        bool At(Structure mesh,int x,int d,float z)=>mesh.BlocksColumn(x,mesh.Depth-1-d,z,z);
        const CenterRoomArt.Layout restored=CenterRoomArt.Layout.Restored,ruins=CenterRoomArt.Layout.Ruins;
        var fittedTank=Fitted(Design.MapCenterTank,restored,96,48);
        check(!At(fittedTank,40,8,15) && At(fittedTank,2,6,15) && At(fittedTank,40,1,2) &&
            fittedTank.WorldFaces.Count(f=>!f.CastsShadow && f.Normal.Z>.99f && f.A.Z==27.5f)==2,
            "the native restored aquarium has one level water plane and a solid rim and base");
        var cracked=new byte[96*48];
        Array.Fill(cracked,(byte)1);
        for(int row=16;row<=23;row++)Array.Clear(cracked,row*96+11,16);
        var broken=Fitted(Design.MapCenterTank,ruins,96,48,cracked);
        check(!broken.Comparison.Hit(20,20,out _,out _) && broken.Comparison.Hit(32,20,out _,out _),
            "the missing glass in the ruined aquarium remains open in the physical scene");
        var floorPipe=Fitted(Design.MapCenterFloorPipe,restored,16,96);
        check(At(floorPipe,7,20,7) && !At(floorPipe,7,20,1) &&
            floorPipe.WorldFaces.All(f=>f.A.Z<=14 && f.B.Z<=14 && f.C.Z<=14),
            "the floor pipe runs in depth and its shadow clears underneath the pipe span");
        const int w=80,h=80,x=35,y=47;
        var owners=new int[w*h];
        owners[y*w+x]=2;
        var world=new WorldGeometry();
        world.RoomParts[1]=new(RoomSprite.Get(new("walls_and_floors",16,16)),2,2,"Back",new(32,32,48,70));
        var frame=new Frame(w,h,new byte[w*h*3],owners,new[]
        {
            new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Prop,32,32,16,16,Design:Design.RoomWall,Level:22),
            new Sprite(Kind.Prop,18,36,32,22,Design:Design.MapCenterPallet)
        },Array.Empty<Vector2>()){World=world};
        var scene=new Scene(frame);
        var lens=OrbitLens.FromGame(w,h,default,default);
        var camera=new Survey(w,h,new Orbit(0,45),false,new uint[w*h],null,lens);
        camera.Draw(scene);
        var unobstructed=camera.SurfaceAt(x,y);
        world.CenterWarehouse=true;
        camera.Draw(scene);
        check(unobstructed is { } before && camera.SurfaceAt(x,y) is { } after &&
            before.Z>after.Z+1 && Vector3.Distance(after,scene.Pick(x,y).Point)<.004f,
            "native crate paint wins over the wall at 45 degrees while other angles retain depth");

    }
}
