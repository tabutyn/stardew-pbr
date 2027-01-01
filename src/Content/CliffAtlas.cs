namespace StardewPBR;

internal static class CliffAtlas
{
    internal static string Id(string family,int tile)=>$"cliff:{family}:{tile}";

    internal static bool Target(string source,string family,string layer,int x,int y,int id)
    {
        if(source is "Forest-IceFestival" or "Forest-IceFestival2" &&
            (x is <85 or >105 || y is <93 or >107))return false;
        switch(family)
        {
            case "outdoorsTileSheet":
                if(layer.StartsWith("Back",StringComparison.Ordinal))
                    return id is 265 or 266 or 269 or 270 or 312 or 322 or 338 or 339 or 343 or 347 or 397;
                // Staggered rock returns and half-buried bases on the
                // forest, rail and quarry boundaries use separate frames.
                return source=="Forest" && layer=="Buildings" && id==324 ||
                    SpriteTile.Profile(new(family,id)).Kind is ReliefKind.SouthHigh or ReliefKind.EastHigh or ReliefKind.WestHigh ||
                    SpriteProfiles.RockTile(id) || id is 349 or 747 or 372 or 373 or 398 or 399 or
                    426 or 429 or 450 or 475 or 497 or 498 or 500 or 523 or 525 or 550 or 575 or 576 or
                    600 or 602 or 605 or 646 or 649 or 772 or 797 or 799 or 822 or 823 or 847 or 872 or
                    897 or 922 || source=="Mountain" && id is 483 or 484 or 485 or 508 or 510 or 533 or 535;
            case "outdoorsTileSheet2":
                if(source=="Summit")return SummitArt.Edge(id);
                if(id is 567 or 644 or 645)return false; // Empty animation spacers.
                if(id is 736 or 737 or 752 or 753 or 768 or 769)return layer=="Back";
                // Upper-left rock courses, grass caps, diagonal returns
                // and the sea-facing variants. Skip prop and tree columns.
                return DoubleCourse.SecondaryStone(id) || DoubleCourse.SecondaryFoot(id) ||
                    id is >=368 and <=383 || id is >=384 and <=519 && id%16<8 ||
                    id is >=544 and <=663 && id%16<8;
            case "DesertTiles":
                return source=="Desert" && layer!="Back" && id!=65 &&
                    (DesertCliff.WestRock(id)||DesertCliff.SouthRock(id)||DesertCliff.MesaRock(id));
            case "island_tilesheet_1":
                return source=="Island_Secret" && layer=="Buildings" && id is 697 or 729 ||
                    source=="Island_N" && IslandCavern.Covers(x,y) && IslandCavern.Stone(id);
            case "mine":
                // These four tiles are opaque void in the standard palette.
                return source=="SkullCave" && DungeonArt.EntryWall(id) ||
                    id is not (77 or 78 or 79 or 95) && DungeonArt.Surface(id)==Kind.Ridge;
            case "Mines/volcano_dungeon":return VolcanoArt.Wall(id);
            case "Mines/volcano_caldera":return source=="Caldera" && layer=="Buildings" && CalderaCrown.Tile(x,y,id);
            case "bugLandTiles":return DungeonArt.LairSurface(id)==Kind.Ridge;
            case "cave":return DungeonArt.CompactSurface(id)==Kind.Ridge;
            default:return false;
        }
    }
}
