using System.Numerics;

namespace StardewPBR;

internal static class IndoorChecks
{
    static void FarmhouseWindow(Action<bool,string> check)
    {
        const int w=192,h=192,x=53,y=33;
        var span=new IndoorWall.Span(16,16,176,64);
        var window=new Sprite(Kind.Furniture,49,20,15,24,Design:Design.FurniturePanel,
            Level:IndoorWall.MountLift(span,44,0));
        var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Prop,16,16,160,48,Design:Design.RoomWall),window,
            new Sprite(Kind.Prop,48,0,16,16)};
        var owners=new int[w*h];
        for(int row=16;row<64;row++)
        for(int col=16;col<176;col++)owners[row*w+col]=1;
        var paint=new Cutout(56,44,15,24);
        for(int row=20;row<44;row++)
        for(int col=49;col<64;col++)
        {
            paint.Paint(col,row);
            owners[row*w+col]=2;
        }
        for(int row=0;row<16;row++)
        for(int col=48;col<64;col++)owners[row*w+col]=3;
        var world=new WorldGeometry();
        world.RoomTrim[3]=new(48,true);
        world.Paint[2]=paint;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],owners,sprites,Array.Empty<Vector2>()){
            Indoors=true,World=world,Reconstruction=Reconstruction.Game
        });
        var contact=scene.Pick(x,y);
        check(contact.Owner==2 && contact.Point.Y>span.Bottom && contact.Normal.Y>.9f &&
            MathF.Abs(contact.Screen.Y-y-.5f)<.001f,
            "the Metal Window's painted position is unchanged and its surface faces the room in front of the wallpaper");
        bool visible=true;
        for(int row=(int)MathF.Ceiling(contact.Point.Y);row<span.Bottom+24;row++)
            visible &= !scene.Blocks(row*w+x,contact.Point.Z,2);
        check(visible,"the rear wall leaves a direct room-side light path to the farmhouse window");

        var rim=scene.Pick(x,8);
        var target=scene.LanternTarget(rim);
        check(rim.Normal==Vector3.UnitZ && rim.Light.Z>48 && target.Z<48 &&
            target.Y>span.Bottom && scene.LanternFits(target,LanternMotion.Radius),
            "aiming at the rear wall cap keeps the lantern on the room side below the wall top");
    }

    internal static void Run(Action<bool,string> check)
    {
        var spans=IndoorWall.Join(new[]{
            new IndoorWall.Column("back",2,1,5),new IndoorWall.Column("back",3,1,5),
            new IndoorWall.Column("back",5,1,5),new IndoorWall.Column("side",4,1,5),
            new IndoorWall.Column("back",6,2,5)
        });
        check(spans[("back",2,1)]==spans[("back",3,1)] &&
            spans[("back",2,1)]==new IndoorWall.Span(32,16,64,80) &&
            spans[("back",5,1)]!=spans[("back",3,1)] &&
            spans[("side",4,1)]!=spans[("back",5,1)] &&
            spans[("back",6,2)].Top==32,
            "wall columns join only across continuous native regions");
        var longWall=IndoorWall.Join(Enumerable.Range(0,35).Select(x=>new IndoorWall.Column("back",x,0,3)));
        check(longWall[("back",0,0)].Right==256 && longWall[("back",16,0)].Left==256 &&
            longWall[("back",34,0)].Right==560,"long walls remain bounded in shared spans");
        var wall=IndoorWall.Build(64,48);
        check(wall.Hit(20,10,out float z,out var n) && MathF.Abs(z-37.5f)<.01f &&
            n==Vector3.UnitY && MathF.Abs(wall.Column(20,0)-47.5f)<.01f,
            "the wallpaper is one continuous front plane with a narrow top cap");
        check(!IndoorWall.Unpainted(Vector3.UnitY) && IndoorWall.Unpainted(-Vector3.UnitY) &&
            IndoorWall.Unpainted(Vector3.UnitX) && IndoorWall.Unpainted(Vector3.UnitZ),
            "unseen wall surfaces use neutral gray");
        var trim=IndoorWall.Cap(16,16,new(48,false));
        check(trim.Hit(7,5,out float cap,out var capNormal) && cap==48 && capNormal==Vector3.UnitZ &&
            trim.WorldFaces.Where(f=>f.Normal.Z>0).All(f=>f.A.Y<=0 && f.B.Y<=0 && f.C.Y<=0) &&
            trim.Column(7,5)==48 && trim.WorldFaces.Any(f=>f.Normal.X!=0 && f.A.Z==0),
            "the room border is a horizontal cap with a continuous wall below it");
        var rear=IndoorWall.Cap(16,16,new(48,true));
        check(rear.Column(7,60)==48 && rear.Column(7,20)==0,
            "the rear cap meets the wallpaper plane while side and front caps sit above their footprints");
        var mount=spans[("back",2,1)];
        const int inkBottom=39;
        int lift=IndoorWall.MountLift(mount,inkBottom,0);
        var decoration=Proxy.Build(new[]{new Sprite(Kind.Furniture,32,15,32,24,
            BaseY:48,Design:Design.FurniturePanel,Level:lift)})[0];
        float backOfFrame=decoration.Mesh!.WorldFaces.Min(f=>MathF.Min(f.A.Y,MathF.Min(f.B.Y,f.C.Y)));
        check(decoration.Front+lift+backOfFrame>mount.Bottom,
            "the cropped decoration mesh sits completely in front of the wallpaper");
        FarmhouseWindow(check);

        var high=TabletopPlacement.At(400,320,false,16,8,12);
        var low=TabletopPlacement.At(400,320,true,16,8,12);
        check(high==new TabletopPlacement.Placement(76,51,79) &&
            low==new TabletopPlacement.Placement(76,64,92),
            "table items use the native high and low draw offsets");
        var art=new Cutout(8,16,16,16);
        art.Paint(8,15);
        var raised=new Cutout(art,high.Left,high.Top,null){AnchorY=high.AnchorY};
        var floor=new Cutout(art,high.Left,high.Top,null);
        check(raised.LocalHeight(high.Left+8,high.Top+15)-
            floor.LocalHeight(high.Left+8,high.Top+15)==12,
            "a tabletop item casts from its raised contact plane");
        var vase=TabletopPlacement.At(400,320,false,16,8,12,24,true);
        check(vase==new TabletopPlacement.Placement(76,44,80),
            "furniture placed on a table uses the native furniture offset and sits on the tabletop");

        const int width=232,height=192;
        var house=new Sprite(Kind.House,32,12,144,112,Design:Design.House);
        var scene=new Scene(new Frame(width,height,new byte[3*width*height],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height),house},Array.Empty<Vector2>()));
        var porch=Enumerable.Range(90,34).FirstOrDefault(foot=>scene.FootSupport(104,foot)>0);
        var farmer=new Cutout(104,porch,12,20){IsFarmer=true};
        check(porch>0 && scene.FootSupport(104,porch)>0 && scene.FootSupport(104,140)==0 &&
            scene.ActorSupport(farmer)==scene.FootSupport(104,porch) &&
            scene.ActorSupport(new Cutout(104,porch,12,20))==0,
            "the farmer and camera share porch height on the exposed landing");
    }
}
