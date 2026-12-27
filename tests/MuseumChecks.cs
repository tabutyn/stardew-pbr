namespace StardewPBR;

internal static class MuseumChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var backdrop=new bool[32*16];
        MuseumArt.KeepBackdrop(backdrop,32,16,24*16,40);
        check(!backdrop[31],"rear wall matte keeps the museum entrance clear");
        MuseumArt.KeepBackdrop(backdrop,32,16,512,40);
        check(backdrop[7*32+31] && !backdrop[8*32+31],
            "museum window and sconce art cannot extend past the rear wall onto the walkable floor");
        int Walls(int x,int y)=>(x,y) switch
        {
            (28,7)=>1104,(36,11)=>1106,(43,4)=>796,(42,17)=>1104,_=>-1
        };
        int Front(int x,int y)=>(x,y) switch{(28,8)=>1040,(10,5)=>579,_=>-1};
        check(MuseumArt.Native(Walls,Front) &&
            !MuseumArt.Native(Walls,(x,y)=>x==10?-1:Front(x,y)) &&
            MuseumArt.Sheet(@"Maps\townInterior") && !MuseumArt.Sheet("Maps/townInterior_2"),
            "museum display bodies require native cabinet, shelf and hearth rows");
        check(MuseumArt.Tile(Design.MapMuseumCase,1040) && MuseumArt.Tile(Design.MapMuseumCase,1238) &&
            !MuseumArt.Tile(Design.MapMuseumCase,442) && MuseumArt.Tile(Design.MapMuseumBookcase,672) &&
            MuseumArt.Slot(30,5) && MuseumArt.Slot(48,6) && !MuseumArt.Slot(40,13),
            "museum tables exclude wood floor and preserve distinct library shelves and exhibit slots");
        check(MuseumArt.WallTile(Design.MapMuseumBackWall,true,979) &&
            MuseumArt.WallTile(Design.MapMuseumBackWall,false,112) &&
            !MuseumArt.WallTile(Design.MapMuseumBackWall,false,442) &&
            !MuseumArt.WallTile(Design.MapMuseumBackWall,false,611),
            "museum wall art joins both native sheets without claiming floor and shelves");
        var wall=Builder.Make(Design.MapMuseumBackWall,256,64,13);
        check(wall.Column(32,1)>40 && wall.Column(128,1)==wall.Column(32,1) &&
            wall.Column(128,12)==0,
            "the rear museum wall is one continuous narrow face behind the room");
        var caseMesh=Builder.Make(Design.MapMuseumCase,160,64,50);
        var corner=Builder.Make(Design.MapMuseumCornerCase,160,96,82);
        check(caseMesh.Column(67,23)==MuseumArt.TableTop &&
            corner.Column(68,3)==MuseumArt.TableTop && corner.Column(17,3)==0 &&
            corner.Column(17,43)==MuseumArt.TableTop,
            "the central display island has a raised slab and open rear corners around its narrower stem");
        var nativeCase=new byte[144*96];
        for(int y=12;y<96;y++)
        for(int x=0;x<144;x++)
            if(y>=44 || x is >=32 and <112)nativeCase[y*144+x]=1;
        var display=Builder.FitMuseumCase(new(Kind.Prop,0,0,144,96,Design:Design.MapMuseumCornerCase),nativeCase)!;
        check(display.Column(68,5)==14 && display.Column(17,5)==0 && display.Column(17,41)==14,
            "the native display keeps its measured fourteen-pixel height and reaches back only through the central stem");
        var flatPaint=new byte[16*(16+MuseumArt.TableTop)];
        for(int y=8;y<16;y++)
            Array.Fill(flatPaint,(byte)1,y*16+3,9);
        var scroll=Builder.FitMuseumExhibit(new(Kind.Prop,0,0,16,16+MuseumArt.TableTop,
            Design:Design.MapMuseumRelicFlat),flatPaint)!;
        check(scroll.WorldFaces.All(f=>f.A.Z>=14 && f.B.Z>=14 && f.C.Z>=14 &&
            f.A.Z<=14.45f && f.B.Z<=14.45f && f.C.Z<=14.45f),
            "a native flat exhibit follows the tabletop plane without inserting a pedestal underneath it");
        check(MuseumArt.Family("Minerals","Emerald")==Design.MapMuseumGem &&
            MuseumArt.Family("Arch","Prehistoric Tibia")==Design.MapMuseumBone &&
            MuseumArt.Family("Arch","Dwarf Scroll I")==Design.MapMuseumRelicFlat &&
            MuseumArt.Family("Arch","Dinosaur Egg")==Design.MapMuseumEgg &&
            MuseumArt.Family("Arch","Ancient Doll")==Design.MapMuseumRelic,
            "native minerals, fossils and artifacts resolve to separate display volumes");
        var gem=Builder.FitMuseumExhibit(new(Kind.Prop,0,0,16,16+MuseumArt.TableTop,
            Design:Design.MapMuseumGem),flatPaint)!;
        check(gem.WorldFaces.Min(f=>Math.Min(f.A.Z,Math.Min(f.B.Z,f.C.Z)))==MuseumArt.TableTop &&
            gem.WorldFaces.Max(f=>Math.Max(f.A.Z,Math.Max(f.B.Z,f.C.Z)))>MuseumArt.TableTop+3,
            "gems rise above the same measured surface beneath the shallow scroll");
        var fireplacePaint=new byte[32*80];
        Array.Fill(fireplacePaint,(byte)1);
        var hearth=Builder.FitLibraryFixture(new(Kind.Prop,0,0,32,80,Design:Design.MapMuseumFireplace),
            new Cutout(16,80,32,80),fireplacePaint)!;
        bool At(Structure mesh,int x,int d,float z)=>mesh.BlocksColumn(x,mesh.Depth-1-d,z,z);
        check(!At(hearth,16,6,15) && At(hearth,2,6,15) && At(hearth,16,19,15),
            "the Museum firebox remains open ahead of its masonry back and opaque jambs");
    }
}
