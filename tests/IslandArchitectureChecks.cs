using System.Numerics;

namespace StardewPBR;

internal static class IslandArchitectureChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(IslandArt.Matches(Design.MapWreck,13,0,1517) &&
            IslandArt.Matches(Design.MapWreck,5,8,1765) &&
            !IslandArt.Matches(Design.MapWreck,5,8,1509) &&
            IslandArt.Matches(Design.MapIslandRuins,3,5,1187) &&
            !IslandArt.Matches(Design.MapIslandRuins,3,5,1219) &&
            IslandArt.Matches(Design.MapIslandCabin,3,6,1194) &&
            !IslandArt.Matches(Design.MapIslandCabin,3,6,1187),
            "the Island West wreck and ruined farmhouse match their native atlas offsets");
        check(IslandArt.WreckInk(141,89,59,255) && IslandArt.WreckInk(47,76,35,194) &&
            !IslandArt.WreckInk(26,27,33,136) && !IslandArt.WreckInk(147,147,147,147),
            "waterline foam and the submerged tint remain water while timber and seaweed retain depth");
        check(IslandArt.CabinInk(Design.MapIslandRuins,63,72,105,58) && IslandArt.CabinInk(Design.MapIslandRuins,113,120,98,52) &&
            !IslandArt.CabinInk(Design.MapIslandRuins,113,72,105,58),
            "green painted door remains on the ruined farmhouse but grass beneath it stays on the island");

        check(IslandArt.Matches(Design.MapIslandTent,2,0,1136) &&
            IslandArt.Matches(Design.MapIslandTent,3,2,1201) &&
            IslandArt.Matches(Design.MapIslandTent,3,3,1204) &&
            !IslandArt.Matches(Design.MapIslandTent,3,4,1265) &&
            !IslandArt.Matches(Design.MapIslandTent,0,1,516),
            "the island tent groups the canvas and flap over the cliff while leaving its doorway floor separate");

        var canvasSprite=new Sprite(Kind.House,0,0,96,96,Design:Design.MapIslandTent);
        var canvas=new Cutout(48,96,96,96);
        bool CanvasInk(int x,int y)=>y is >4 and <80 && x>=20-y/4 && x<88 &&
            !(y>52 && x is >=48 and <64);
        for(int y=0;y<80;y++)
        for(int x=0;x<96;x++)
            if(CanvasInk(x,y))canvas.Paint(x,y);
        var canvasWorld=new WorldGeometry();
        canvasWorld.Paint[0]=canvas;
        var tent=Proxy.Build(new[]{canvasSprite});
        SpriteSkin.Fit(new Frame(96,96,Array.Empty<byte>(),Array.Empty<int>(),new[]{canvasSprite},
            Array.Empty<Vector2>()){World=canvasWorld},tent);
        var canvasMesh=tent[0].Mesh!;
        check(Enumerable.Range(0,96*96).All(i=>canvasMesh.Hit(i%96,i/96,out _,out _)==CanvasInk(i%96,i/96)),
            "the fitted canvas keeps cutout edges and an open doorway at the game angle");
        check(canvasMesh.Hit(52,8,out float roof,out var roofNormal) && roof>43 && roofNormal.Z>.2f &&
            canvasMesh.Hit(40,40,out float flap,out _) && flap<roof-14 &&
            canvasMesh.Hit(24,78,out float foot,out _) && foot<2,
            "the tent rises to the rock lip then descends to the ground on curved fabric");

        check(IslandArt.TentCanvas(60,22,0xff4f7f7a) && IslandArt.TentCanvas(74,59,0xff1f6589) &&
            !IslandArt.TentCanvas(87,20,0xff07f5cd) && !IslandArt.TentCanvas(72,3,0xff13506e) &&
            !IslandArt.TentCanvas(85,60,0xff091226),
            "native grass, soil and stone painted in the tent tiles stay on the landscape");

        var cabin=Builder.Make(Design.MapIslandCabin,112,144,75);
        check(cabin.Hit(56,10,out var thatch,out var pitch) && thatch>60 && pitch.Z>.45f &&
            cabin.Hit(56,141,out var porch,out _) && porch<9 &&
            !cabin.Hit(22,142,out _,out _) && cabin.Faces.Any(face=>face.Normal.Y<-.4f),
            "restored island thatch rolls down at both sides above separate porch steps and supports");

        var facade=new Sprite(Kind.House,0,0,112,144,Design:Design.MapIslandCabin);
        var porchArt=new Cutout(56,144,112,144);
        for(int y=8;y<134;y++)
        for(int x=6;x<106;x++)porchArt.Paint(x,y);
        for(int y=134;y<143;y++)
        for(int x=35;x<79;x++)porchArt.Paint(x,y);
        var porchWorld=new WorldGeometry();
        porchWorld.Paint[0]=porchArt;
        var fittedCabin=Proxy.Build(new[]{facade});
        SpriteSkin.Fit(new Frame(112,144,Array.Empty<byte>(),Array.Empty<int>(),new[]{facade},
            Array.Empty<Vector2>()){World=porchWorld},fittedCabin);
        check(fittedCabin[0].Mesh is { } fittedPorch &&
            !fittedPorch.Hit(7,134,out _,out _) && fittedPorch.Hit(40,142,out _,out _),
            "the taller restored cabin still fits the porch opening and native step silhouette");

        const int w=287,h=150;
        var wreck=Builder.Wreck(w,h);
        check(wreck.Hit(90,75,out var rail,out var n) && rail>30 && n.LengthSquared()>.99f &&
            wreck.Hit(255,137,out _,out _) &&
            !wreck.Hit(200,142,out _,out _),
            "wreck hull fragments have independent slanted sides and clear water between them");
        check(wreck.Faces.Any(f=>f.Normal.Y<-.7f) &&
            wreck.Faces.Any(f=>f.Normal.Z<-.45f) &&
            wreck.Faces.Max(f=>Math.Max(f.A.Z,Math.Max(f.B.Z,f.C.Z)))>100,
            "the open hold and tilted mast have real faces on all sides");

        // An artificial patch has the wide ribs, isolated spar and a
        // rope opening at native scale, without needing game textures.
        bool Ink(int x,int y) =>
            x is >=22 and <=153 && y is >=67 and <=139 && !(x is >=72 and <=90 && y is >=102 and <=112)
            || x is >=208 and <=219 && y is >=3 and <=14;
        var art=new Cutout(w/2,h,w,h);
        var world=new WorldGeometry();
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
            if(Ink(x,y))art.Paint(x,y);
        world.Paint[0]=art;
        var sprite=new Sprite(Kind.Transport,0,0,w,h,Design:Design.MapWreck);
        var proxies=Proxy.Build(new[]{sprite});
        SpriteSkin.Fit(new Frame(w,h,Array.Empty<byte>(),Array.Empty<int>(),new[]{sprite},
            Array.Empty<Vector2>()){World=world},proxies);
        var fitted=proxies[0].Mesh!;
        check(Enumerable.Range(0,w*h).All(i=>fitted.Hit(i%w,i/w,out _,out _)==Ink(i%w,i/w)),
            "a large wreck uses measured opaque samples without closing gaps in the tilted camera");
    }
}
