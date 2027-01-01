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
        var wide=Builder.Stamps[new("towninterior",32,1327)].Single();
        var small=Builder.Stamps[new("towninterior",32,1335)].Single();
        check(wide.Stamp(1,1)==1360 && wide.Stamp(0,1)==1359 && small.Stamp(0,1)==1367 &&
            GuildArt.Tile(Design.MapGuildCounter,1,1,1105) &&
            !GuildArt.Tile(Design.MapGuildCounter,3,0,1307),
            "guild props match their own painted tiles while nearby books and fittings stay separate");

        var hearth=Builder.Make(Design.RoomStoneHearth,32,80,16);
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

        var west=RoomSprite.Get(new("towninterior",32,64)).Return(IndoorWall.ForTile(64,0,null));
        var east=RoomSprite.Get(new("towninterior",32,68)).Return(IndoorWall.ForTile(68,0,null));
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
        check(west.WorldFaces.Any(f=>f.Normal.X>0 && f.A.X==4) &&
            east.WorldFaces.Any(f=>f.Normal.X<0 && f.A.X==12),
            "the two native side sprites have opposite inward faces");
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
        var cask=Builder.Make(wide.Id,wide.Width,wide.Height,wide.Depth);
        var keg=Builder.Make(small.Id,small.Width,small.Height,small.Depth);
        check(cask.Column(16,8)==cask.Column(12,8) && cask.Column(16,8)==16.875f &&
              cask.BlocksColumn(16,14,.5f,.5f) && !cask.BlocksColumn(4,14,.5f,.5f) &&
              cask.Column(7,8)>cask.Column(16,8) && keg.Column(2,8)>keg.Column(8,8),
            "both casks have recessed plank heads, raised rims and distinct rounded feet");
        static int Area(Structure solid)=>Enumerable.Range(0,solid.Height).Sum(y=>
            Enumerable.Range(0,solid.Width).Count(x=>solid.Hit(x,y,out _,out _)));
        var bundles=Builder.Stamps[new("towninterior",32,865)].ToArray();
        var bound=Builder.Make(Design.RoomBoundLogs,16,32,8);
        var loose=Builder.Make(Design.RoomSplitLogs,16,32,8);
        check(bundles.Length==2 && bundles.Select(p=>p.Stamp(0,1)).OrderBy(t=>t).SequenceEqual(new[]{896,897}) &&
              bundles.All(p=>p.Freestanding && p.Height==32),
            "the two source stacks share a top stamp and each requires its own lower drawing");
        check(Area(bound)==228 && Area(loose)==228 && !bound.Hit(6,31,out _,out _) &&
              loose.Hit(7,13,out _,out _) && bound.Column(8,4)>loose.Column(8,4) &&
              loose.Column(8,4)>loose.Column(3,4),
            "the six split ends preserve the foot notches and upper outline with a raised tie only on the bound stack");
        var bin=Builder.Make(Design.RoomWasteBin,16,32,12);
        var steel=Builder.Make(Design.RoomSteelKeg,16,32,12);
        check(Area(cask)==671 && Area(keg)==405 && Area(bin)==242 && Area(steel)==226 &&
              bin.Column(8,5)<bin.Column(2,5) && steel.Column(8,5)>bin.Column(8,5),
            "the four solids match their respective painted areas, including the open bin and plugged steel vessel");
        var dock=Builder.Make(Design.RoomDockKeg,16,32,16);
        check(Area(dock)==405 && dock.Column(8,8)==15.375f && dock.Column(2,8)>dock.Column(8,8) &&
            !dock.WorldFaces.SequenceEqual(keg.WorldFaces),
            "the dock barrel has its own recessed end and shoulders even with the same silhouette area as the town keg");
        var pier=RoomSprite.Get(new("boattunneltiles",10,61));
        check(pier.Floor.Length==pier.Faces.Length+4 && pier.Floor.Any(f=>f.Normal.X==-1) &&
            pier.Floor.Any(f=>f.Normal.Y==-1 && f.C.Z==Terrain.DefaultWater),
            "the corner plank carries both exposed ends to the waterline");
        var ticket=RoomDrawing.For("boattunneltiles",10)!.Single();
        var machine=Builder.Make(ticket.Model,48,32,7);
        check(Area(machine)==540 && ticket.Anchor==1 && ticket.Contains(1,0,44) && !ticket.Contains(0,0,43) &&
            ticket.Contains(2,1,55) && !ticket.Complete((x,y,id)=>id!=53),
            "the machine needs its two narrow supports and leaves both upper corners free");
        check(Area(Builder.Make(Design.RoomPierCleat,32,16,4))==64 &&
            Area(Builder.Make(Design.RoomPierBollard,64,16,4))==52,
            "the moorings have distinct silhouettes including individual board ends");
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
