namespace StardewPBR;

internal static class SummitChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch
        {
            (10,14)=>157,(11,14)=>158,(12,14)=>159,(11,11)=>45,(13,12)=>62,_=>-1
        };
        int Back(int x,int y)=>(x,y) switch {(11,16)=>125,(13,16)=>94,_=>-1};
        check(SummitArt.Native(Wall,Back) && !SummitArt.Native(Wall,(x,y)=>-1) &&
            SummitArt.Sheet(@"Maps\spring_outdoorsTileSheet2") && !SummitArt.Sheet("Maps/spring_outdoorsTileSheet"),
            "the summit bench and perimeter require native map anchors");
        check(SummitArt.Ink(Design.MapSummitBoulder,58,53,46) &&
              !SummitArt.Ink(Design.MapSummitBoulder,97,85,60) &&
              SummitArt.Ink(Design.MapSummitStump,117,78,0) &&
              !SummitArt.Ink(Design.MapSummitSeat,42,38,26),
            "gray boulder, ochre timber and the original stony pavement stay separate");
        check(SummitArt.Overlay("maps/menutilesuncolored") && SummitArt.Overlay("loosesprites/cursors_1_6") &&
              !SummitArt.Overlay("characters/mrqi") && !SummitArt.Overlay("maps/spring_outdoorstilesheet2"),
            "the summit ending's decorative draws leave actors and native terrain distinct");
        var seat=Builder.Make(Design.MapSummitSeat,48,16,13);
        check(seat.Underside(24,9)>0 && seat.Underside(4,9)==0,
            "the summit bench casts raised shadows between its anchored supports");

        const int width=32,height=32;
        var source=new byte[width*height];
        for(int y=0;y<height;y++)
        for(int x=0;x<22;x++)
            source[y*width+x]=x<11?SummitArt.Floor:SummitArt.Rim;
        var frame=new Frame(width,height,new byte[width*height*3],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<System.Numerics.Vector2>(),
            Tiles:new TileInfo[4]) { World=new WorldGeometry {SummitPaint=source} };
        var scene=new Scene(frame);
        check(scene.Pick(10,16).Point.Z==0 && scene.Pick(20,16).Point.Z< -4 &&
              scene.Terrain!.GradedCourse(16*width+20) &&
              scene.Pick(16,16).Point.Z>scene.Pick(20,16).Point.Z,
            "the summit rock lip grades down continuously from a flat path");
        var view=new Survey(width,height,new Orbit(0,45),false,new uint[width*height],null,
            OrbitLens.FromGame(width,height,default,default));
        view.Draw(scene);
        check(view.SurfaceAt(24,16)==null &&
              Enumerable.Range(11,11).All(x=>view.SurfaceAt(x,16) is { } p &&
                  Math.Abs(p.Z-scene.Pick(x,16).Point.Z)<.002f),
            "the summit matches game-angle rock contacts and gives the sky no surface");

        const int cropWidth=16,padding=SummitArt.RimSearch,stride=cropWidth+2*padding;
        var croppedPaint=new byte[cropWidth*height];
        var collar=new byte[stride*(height+2*padding)];
        for(int y=0;y<height;y++)
        {
            Array.Copy(source,y*width+16,croppedPaint,y*cropWidth,cropWidth);
            Array.Copy(source,y*width,collar,(y+padding)*stride,width);
        }
        var cropped=new Scene(new Frame(cropWidth,height,new byte[cropWidth*height*3],new int[cropWidth*height],
            new[]{new Sprite(Kind.Ground,0,0,cropWidth,height)},Array.Empty<System.Numerics.Vector2>(),
            Tiles:new TileInfo[2]) {World=new WorldGeometry {SummitPaint=croppedPaint,SummitCollar=collar}});
        check(Enumerable.Range(0,6).All(x=>Math.Abs(scene.Pick(x+16,16).Point.Z-cropped.Pick(x,16).Point.Z)<.002f &&
            scene.Pick(x+16,16).Normal==cropped.Pick(x,16).Normal),
            "a cropped summit rim keeps the grade and normals from its offscreen floor");
        check(SummitArt.TerrainInk(59,Design.None,58,53,46,255)==SummitArt.Rim &&
            SummitArt.TerrainInk(139,Design.None,58,53,46,255)==SummitArt.Floor &&
            SummitArt.TerrainInk(139,Design.None,58,53,46,127)==SummitArt.Sky &&
            SummitArt.TerrainInk(77,Design.MapSummitBoulder,58,53,46,255)==SummitArt.Sky,
            "only opaque native terrain supplies the summit grade outside the view");
    }
}
