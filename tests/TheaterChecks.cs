using System.Numerics;

namespace StardewPBR;

internal static class TheaterChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(TheaterArt.Entrance(@"Maps\winter_town",32,2245,"Theater_Entrance") &&
            TheaterArt.Entrance("Maps/fall_town",32,2245,"") &&
            !TheaterArt.Entrance("Maps/spring_town",32,2246,"Theater_Entrance") &&
            !TheaterArt.Entrance("Maps/spring_buildings",32,2245,"Theater_Entrance") &&
            !TheaterArt.Entrance("Maps/spring_town",32,2245,"LockedDoorWarp 1 2 JojaMart"),
            "theater claims the first stock entrance at either Town site");
        check(TheaterArt.Tile(6,1,2022) && TheaterArt.Tile(6,1,2124) &&
            TheaterArt.Tile(10,2,2058) && TheaterArt.Tile(10,2,2160) &&
            TheaterArt.Tile(8,7,2216) && TheaterArt.Tile(8,7,2252) &&
            !TheaterArt.Tile(5,9,934) && !TheaterArt.Tile(8,9,628) &&
            !TheaterArt.Tile(12,4,2124),
            "reels and Halloween poster retain the volume without taking paving or garlands");
        const int w=TheaterArt.Width,h=TheaterArt.Height;
        var mesh=Builder.Make(Design.MapTheater,w,h,TheaterArt.Depth);
        check(mesh.Column(5,75)>55 && mesh.Column(185,75)>55 &&
            mesh.Column(72,70)>45 && mesh.Column(72,4)>45,
            "brick piers support a deep cinema roof instead of twelve separate towers");
        check(mesh.Hit(124,79,out float marquee,out _) && marquee>60 &&
            mesh.Hit(133,144,out float booth,out _) && booth<18 &&
            mesh.Faces.Any(f=>MathF.Abs(f.Normal.X)>.4f && MathF.Abs(f.Normal.Z)>.3f &&
                (f.A.Z+f.B.Z+f.C.Z)/3>70),
            "marquee, grounded booth and rounded roof ornaments have distinct surfaces");
        check(mesh.Underside(100,72)>40 && mesh.Underside(130,78)>20,
            "light passes below the raised marquee and the ticket canopy edge");
        var mask=new byte[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
            if(mesh.Hit(x,y,out _,out _) && !(x is >=128 and <145 && y is >=120 and <126))
                mask[y*w+x]=1;
        var skinned=SpriteSkin.Shape(mesh,mask,true,.6f,preserveSolid:true);
        check(!skinned.Hit(135,122,out _,out _) &&
            Enumerable.Range(0,mask.Length).All(i=>skinned.Hit(i%w,i/w,out _,out _)==(mask[i]!=0)),
            "rotated theater skin retains every game-angle gap and opaque texel");
        check(ReferenceEquals(skinned.WorldFaces,mesh.Faces) && skinned.Column(135,53)==mesh.Column(135,53) &&
            !ReferenceEquals(skinned.WorldFaces,skinned.Faces),
            "roof under the marquee and reels stays continuous for rotated views and shadow rays");
        check(TheaterArt.SignTile(0,3,1936) && TheaterArt.SignTile(1,4,1971) &&
            !TheaterArt.SignTile(1,3,1936) && TheaterArt.CarTile(3,6,2302) &&
            !TheaterArt.CarTile(3,6,2303) && TheaterArt.ConeTile(0,0,2111) &&
            !TheaterArt.ConeTile(0,0,2143),
            "forecourt owners distinguish signposts, limousine lamps, cones and painted asphalt");
        var sign=Builder.Make(Design.MapTheaterSign,64,80,12);
        check(sign.Column(6,6)>45 && sign.Underside(6,6)==0 &&
            sign.Hit(6,61,out _,out _) && sign.Hit(55,61,out _,out _) &&
            !sign.Hit(31,61,out _,out _),
            "freestanding ticket board keeps the view between its two supports");
        var car=Builder.Make(Design.MapLimousine,64,112,88);
        check(car.Hit(3,65,out float mirror,out _) && mirror>13 &&
            !car.Hit(3,59,out _,out _) && !car.Hit(3,69,out _,out _) &&
            TheaterArt.Relief(Design.MapLimousine,28,63,0xffffda92)<0 &&
            TheaterArt.Relief(Design.MapTheater,126,139,0xffd5b776)<0 &&
            TheaterArt.Relief(Design.MapTheater,108,25,0xff9ac2ec)>0,
            "native mirrors, window panes and reel lamps stay on their own surfaces");
        var cone=Builder.Make(Design.MapTrafficCone,16,32,11);
        check(car.Column(32,39)>car.Column(32,82) &&
            car.Underside(32,35)>3 && car.Underside(8,15)<1 &&
            cone.Column(8,6)>cone.Column(2,6),
            "limousine contacts the street on four tires and cones taper above their base");

    }
}
