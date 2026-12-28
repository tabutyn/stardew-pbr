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
        var stoolInk=new byte[16*32];
        for(int y=16;y<26;y++)
        {
            int margin=y==16?6:y<18?4:y>=24?3:2;
            Array.Fill(stoolInk,(byte)1,y*16+margin,16-2*margin);
        }
        for(int y=26;y<32;y++)
        {
            Array.Fill(stoolInk,(byte)1,y*16+3,4);
            Array.Fill(stoolInk,(byte)1,y*16+10,4);
        }
        var fittedStool=Builder.FitSaloonStool(stoolInk);
        check(fittedStool.Hit(8,18,out float padded,out var seatNormal) && padded>8 && seatNormal.Z>.7f &&
              fittedStool.Hit(4,31,out float foot,out _) && foot<.6f && !fittedStool.Hit(8,29,out _,out _) &&
              fittedStool.BlocksColumn(4,fittedStool.RearDepth-6,0,2) &&
              !fittedStool.BlocksColumn(8,fittedStool.RearDepth-1,1,4) &&
              ReferenceEquals(fittedStool.Faces,fittedStool.WorldFaces),
            "Saloon stool upholstery and the grounded native feet agree with the casting geometry and leave the low opening clear");
        var pool=Builder.Make(Design.MapSaloonPool,80,48,36);
        float tabletop=pool.Column(40,18);
        check(tabletop is >=11 and <=16 && pool.Column(4,5)==tabletop && pool.SeparateShadowParts &&
            pool.Underside(40,18)>6 && pool.Underside(4,5)==0,
            "pool tabletop casts a continuous shadow while the space between its legs passes light");
        check(SaloonArt.Tile(Design.MapSaloonVendor,1444,false) &&
              SaloonArt.Tile(Design.MapSaloonVendor,1445,false) &&
              !SaloonArt.Tile(Design.MapSaloonVendor,1446,false) &&
              !SaloonArt.JukeboxInk(24*16+3,22*16+5) && SaloonArt.JukeboxInk(24*16+8,22*16+12),
            "vending uses the authored middle tiles and the shared jukebox tile keeps its foot separate from the stairs");
        Structure Model(Design design,int w,int h)
        {
            var sprite=new Sprite(Kind.Furniture,0,0,w,h,Design:design);
            var native=new Cutout(w/2,h,w,h);
            var mask=new byte[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                if(design==Design.MapSaloonPool && y>40 && x is >8 and <71)continue;
                mask[y*w+x]=1;
                native.Paint(x,y,0xff4935a1);
            }
            return Builder.FitSaloonFixture(sprite,native,mask)!;
        }
        var arcade=Model(Design.MapSaloonArcade,16,32);
        check(arcade.WorldFaces.Any(face=>face.Normal.Y>.55f && face.Normal.Z>.4f) &&
              arcade.BlocksColumn(8,13,.5f,.5f) &&
              arcade.Comparison.Hit(8,31,out _,out _),
            "the fixed arcade lays a sloped screen behind its shelf and seats its painted base");
        var fittedPool=Model(Design.MapSaloonPool,80,48);
        check(fittedPool.Column(40,13)==16 && fittedPool.Underside(40,13)>=12 &&
              fittedPool.Column(20,2)>fittedPool.Column(40,2) &&
              !fittedPool.BlocksColumn(40,13,3,3) && fittedPool.BlocksColumn(4,20,.5f,.5f),
            "the measured pool table keeps level felt, recessed pockets and clearance between the feet");
    }
}
