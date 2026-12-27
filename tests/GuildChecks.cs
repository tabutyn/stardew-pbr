namespace StardewPBR;

internal static class GuildChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch
        {
            (10,9)=>733,(10,11)=>797,(11,15)=>1359,(1,17)=>1359,(7,3)=>1261,_=>-1
        };
        check(GuildArt.Native(Wall) && !GuildArt.Native((x,y)=>x==7?-1:Wall(x,y)) &&
            GuildArt.Sheet(@"Maps\TownInterior") && !GuildArt.Sheet("Maps/townInterior_2"),
            "guild landmarks require the native hearth, barrels, shelf and matching atlas");
        check(GuildArt.Tile(Design.MapGuildBarrel,1,1,1360) && !GuildArt.Tile(Design.MapGuildBarrel,0,1,1360) &&
            GuildArt.Tile(Design.MapGuildCounter,1,1,1105) &&
            !GuildArt.Tile(Design.MapGuildCounter,3,0,1307),
            "guild props match their own painted tiles while nearby books and fittings stay separate");

        var hearth=Builder.Make(Design.MapGuildHearth,32,80,26);
        var openings=new Dictionary<int,(int Owner,ShadowGap Gap)>();
        const int width=128,front=90,left=19;
        hearth.Stamp(3,left,front,0,width,width,new byte[width*width],new int[width*width],openings:openings);
        int index=(front-6)*width+left;
        check(openings.TryGetValue(index+16,out var center) && center.Gap.Contains(12) &&
              !openings.ContainsKey(index+4) && !openings.ContainsKey(index+27),
            "the hearth opening passes light above its stone bed between both piers");

        var table=Builder.Make(Design.MapGuildTable,32,32,22);
        check(table.Underside(16,3)>4 && table.Underside(16,11)==0,
            "the tabletop overhang stays open while its pedestal meets the floor");

        int depth=GuildArt.WallDepth(112);
        var west=Builder.Make(Design.MapGuildLeftWall,16,112,depth);
        var east=Builder.Make(Design.MapGuildRightWall,16,112,depth);
        check(GuildArt.SideMatte(Design.MapGuildLeftWall,6) &&
              !GuildArt.SideMatte(Design.MapGuildLeftWall,7) &&
              !GuildArt.SideMatte(Design.MapGuildRightWall,8) &&
              GuildArt.SideMatte(Design.MapGuildRightWall,9),
            "the dark perimeter is backdrop and the native wood keeps its exact columns");
        var matte=new bool[32*32];
        matte[10*32+8]=true;
        var frame=new Frame(32,32,new byte[32*32*3],new int[32*32],
            new[]{new Sprite(Kind.Ground,0,0,32,32)},Array.Empty<System.Numerics.Vector2>(),
            Tiles:new TileInfo[4]) {World=new WorldGeometry {OrbitMatte=matte}};
        var room=new Scene(frame);
        var survey=new Survey(32,32,new Orbit(0,45),false,new uint[32*32],null,
            OrbitLens.FromGame(32,32,default,default));
        survey.Draw(room);
        check(survey.SurfaceAt(8,10)==null && survey.SurfaceAt(9,10)!=null,
            "the original camera keeps decorative matte out of depth without cutting into the adjacent floor");
        check(west.Hit(10,50,out float a,out var n) && west.Hit(10,66,out float b,out var m) &&
            east.Hit(5,50,out float c,out var reflected) && Math.Abs(a-b)<.001f && Math.Abs(a-c)<.001f &&
            n==m && Math.Abs(n.X+reflected.X)<.001f,
            "the painted side walls have one continuous course with mirrored inward normals");
        Structure Fitted(Design design,int w,int h)
        {
            var sprite=new Sprite(Kind.Prop,0,0,w,h,Design:design);
            var art=new Cutout(w/2,h,w,h);
            var paint=new byte[w*h];
            Array.Fill(paint,(byte)1);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)art.Paint(x,y,0xff67564a);
            return Builder.FitGuildFixture(sprite,art,paint)!;
        }
        var cask=Fitted(Design.MapGuildBarrel,32,32);
        check(cask.Column(16,11)==cask.Column(12,11) && cask.Column(16,11)==19 &&
              cask.BlocksColumn(16,17,.5f,.5f) && !cask.BlocksColumn(3,17,.5f,.5f),
            "the native cask has a level cap and its rounded foot stops at the painted ground contact");
        var bunks=Fitted(Design.MapGuildShelf,48,48);
        check(bunks.BlocksColumn(22,15,5.5f,5.5f) && bunks.BlocksColumn(22,15,27.5f,27.5f) &&
              !bunks.BlocksColumn(22,15,15.5f,15.5f) && bunks.BlocksColumn(1,15,15.5f,15.5f),
            "the Guild bunks have two flat decks with space ahead of the back between them");
        var fittedTable=Fitted(Design.MapGuildTable,32,32);
        check(!fittedTable.BlocksColumn(5,8,3,3) && fittedTable.BlocksColumn(5,8,11,11) &&
              fittedTable.BlocksColumn(16,13,2,2),
            "the round Guild table has open knee space, a solid apron and a seated center pedestal");
    }
}
