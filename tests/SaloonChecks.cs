namespace StardewPBR;

internal static class SaloonChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch
        {
            (10,14)=>877,(17,16)=>948,(8,19)=>949,(41,20)=>1451,_=>-1
        };
        int Front(int x,int y)=>(x,y) switch{(1,15)=>664,(33,16)=>1410,_=>-1};
        check(SaloonArt.Native(Wall,Front) && SaloonArt.Native(Wall,(x,y)=>x==33?1474:Front(x,y)) &&
            !SaloonArt.Native(Wall,(_,_)=>664),
            "saloon fits require native counter, shelves, jukebox, arcade and pool artwork");
        check(SaloonArt.Tile(Design.MapSaloonWall,758,true) &&
            !SaloonArt.Tile(Design.MapSaloonWall,0,false) &&
            !SaloonArt.Tile(Design.MapSaloonWall,1479,false) &&
            SaloonArt.Tile(Design.MapSaloonPool,1479,false) &&
            !SaloonArt.Tile(Design.MapSaloonPool,1479,true),
            "wall, black cutaway, wall panels and table remain distinct across the two atlases");
        check(SaloonArt.MissingFloor(0,0,null) && SaloonArt.MissingFloor(32,0,"Maps/townInterior") &&
            !SaloonArt.MissingFloor(32,1,"Maps/townInterior") &&
            !SaloonArt.MissingFloor(32,0,"Maps/townInterior_2"),
            "authored black cutaway does not turn neighboring floor into void");
        var matte=new bool[16*48];
        SaloonArt.KeepBackdrop(matte,16,48,18*16,7*16);
        check(matte.All(value=>value),"matching Saloon rear wall does not add ground underneath its artwork");
        Array.Clear(matte);
        SaloonArt.KeepBackdrop(matte,16,48,19*16,7*16);
        check(matte.All(value=>!value),"native middle doorway remains open");
        var wall=Builder.Make(Design.MapSaloonWall,240,64,7);
        check(wall.Column(40,3)==48 && wall.Column(200,3)==48,
            "the Saloon back wall uses continuous elevation across multiple painted columns");
        var bar=Builder.Make(Design.MapSaloonCounter,192,48,24);
        check(bar.Column(4,8)==23 && bar.Column(182,8)==23,
            "the bar remains one contiguous waist-height shadow caster");
        var stool=Builder.Make(Design.MapSaloonStool,16,32,16);
        check(stool.Column(8,8)==11 && stool.Column(0,0)==0 && stool.SeparateShadowParts,
            "padded round stools retain a low profile and keep separate legs");
        var pool=Builder.Make(Design.MapSaloonPool,80,48,36);
        float tabletop=pool.Column(40,18);
        check(tabletop is >=11 and <=16 && pool.Column(4,5)==tabletop && pool.SeparateShadowParts &&
            pool.Underside(40,18)>6 && pool.Underside(4,5)==0,
            "pool tabletop casts a continuous shadow while the space between its legs passes light");
    }
}
