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
        var caseMesh=Builder.Make(Design.MapMuseumCase,160,64,53);
        var corner=Builder.Make(Design.MapMuseumCornerCase,160,96,83);
        check(caseMesh.Column(67,23)==MuseumArt.TableTop &&
            corner.Column(68,3)==MuseumArt.TableTop && corner.Column(17,3)==0 &&
            corner.Column(17,43)==MuseumArt.TableTop,
            "the central display island has a raised slab and open rear corners around its narrower stem");
        check(MuseumArt.Family("Minerals","Emerald")==Design.MapMuseumGem &&
            MuseumArt.Family("Arch","Prehistoric Tibia")==Design.MapMuseumBone &&
            MuseumArt.Family("Arch","Dwarf Scroll I")==Design.MapMuseumRelicFlat &&
            MuseumArt.Family("Arch","Dinosaur Egg")==Design.MapMuseumEgg &&
            MuseumArt.Family("Arch","Ancient Doll")==Design.MapMuseumRelic,
            "native minerals, fossils and artifacts resolve to separate display volumes");
        var mineral=Builder.Make(Design.MapMuseumGem,16,26,11);
        var flat=Builder.Make(Design.MapMuseumRelicFlat,16,26,11);
        check(mineral.Column(8,6)>flat.Column(8,6)+3 && mineral.Column(8,6)>=MuseumArt.TableTop &&
            flat.Column(8,6)>=MuseumArt.TableTop,
            "gems rise above their cabinet and scrolls remain shallow");
    }
}
