using System.Numerics;
using StardewPBR;

internal static class WorldChecks
{
    static void Placement(Action<bool,string> check)
    {
        const int w=224,h=160;
        var terrain=new MapGeometry(w,h);
        for(int t=0;t<4;t++)
        {
            terrain.Register(383+t,2+t,7);
            terrain.Register(358+t,2+t,6);
        }
        check(Enumerable.Range(0,4).All(t=>terrain.FenceFoot(358+t,2+t,6)==7 &&
            terrain.FenceFoot(383+t,2+t,7)==7),"both map fence rows resolve to a single standing panel");
        check(terrain.FenceFoot(358,3,6)==null && terrain.FenceFoot(384,10,7)==null,
            "missing and unrelated tiles cannot complete a fence");
        terrain.Register(361,1,3);terrain.Register(386,1,4);
        terrain.Register(411,1,5);terrain.Register(436,1,6);
        terrain.Register(358,1,6);terrain.Register(383,1,7);
        check(terrain.FenceReturn(411,1,5)==(3,7) && terrain.FenceFoot(358,1,6)==7,
            "a receding fence meets the crossing panel behind the last tile");
        var rails=new WorldGeometry{RailPaint=new uint[16*32]};
        rails.Fence(new(1,24,78,Links.None,false,false,0xff62441a,48));
        var turn=new FenceGeometry(w,h,rails,null);
        var beam=turn.Parts.First(t=>t.AtlasRow==10);
        rails.RailPaint[10*16+10]=0xff714224;
        var edge=new Vector3(beam.Lo.X,beam.Lo.Y+2,beam.Hi.Z);
        check(beam.Sample(rails.RailPaint,edge,Vector3.UnitX)==0xff714224 &&
            beam.Sample(rails.RailPaint,edge+Vector3.UnitY,Vector3.UnitX)==beam.Ink,
            "a return rail keeps its rotated texels and fills transparent samples with timber");
        check(turn.Blocks(102*w+24,8,0) && turn.Blocks(102*w+24,16,0) &&
            !turn.Blocks(102*w+24,2,0) && !turn.Blocks(102*w+24,13,0),
            "the fence return casts from both rails with air beneath and between them");
        var posts=new WorldGeometry();
        posts.Fence(new(1,24,32,Links.None,false,false,0xff62441a,NativeWood:true));
        var owners=new int[w*h];
        owners[16*w+24]=1;
        var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Fence,16,18,16,16)};
        var wood=new Scene(new Frame(w,h,new byte[w*h*3],owners,sprites,Array.Empty<Vector2>()){World=posts});
        var survey=new Survey(w,h,new Orbit(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new Vector3(w/2,h/2,0)));
        survey.Draw(wood);
        var crown=wood.Pick(24,16).Point;
        var oval=wood.Fences.Parts.Single(p=>p.Oval);
        check(oval.Contains(24,33) && !oval.Contains(27.5f,30.5f) &&
            wood.Fences.Blocks(33*w+24,21.5f,0) && !wood.Fences.Blocks(30*w+27,21.5f,0) &&
            oval.Hi.Z==22 && oval.Lo.Z==0 && oval.Hi.X-oval.Lo.X==oval.Hi.Y-oval.Lo.Y,
            "native wood uses one circular log and level end grain from ground to crown");
        check(crown.Z>15 && survey.SurfaceAt(24,16) is { } cap && Vector3.Distance(cap,crown)<.001f &&
            wood.Pick(23,16).Point.Z==0,
            "native fence ink above the capture box retains post depth without covering the adjacent ground");
        check(wood.Fences.Blocks(32*w+24,15,0) && !wood.Fences.Blocks(29*w+20,15,0),
            "wooden fence shadows clear the clipped post corners");
        var linked=new WorldGeometry();
        linked.Fence(new(1,24,32,Links.East,false,false,0xff62441a,NativeWood:true));
        linked.Fence(new(2,40,32,Links.West,false,false,0xff62441a,NativeWood:true));
        var connected=new FenceGeometry(w,h,linked,null);
        check(connected.Blocks(33*w+31,12,0) && connected.Blocks(33*w+32,12,0) &&
            connected.Blocks(33*w+31,4,0) && !connected.Blocks(33*w+31,8,0) &&
            !connected.Blocks(33*w+31,1,0) && connected.Blocks(32*w+21,21.5f,0),
            "the two native rail shadows cross the tile seam with a gap between and a full-width post cap");
        terrain.Register(409,7,6);terrain.Register(384,7,7);
        check(terrain.FenceFoot(409,7,6)==7 && terrain.FenceFoot(384,7,7)==7,
            "broken upper rail retains the lower post alignment");
        var root=MapGeometry.TreeAt(2,6);
        root.Paint(25,40,0xff334455);root.Paint(40,108,0xff112233);
        check(MapGeometry.TreeTexture("TerrainFeatures/mushroom_tree") &&
            MapGeometry.TreeTexture("terrainfeatures/tree8_fall") &&
            !MapGeometry.TreeTexture("terrainfeatures/grass") &&
            root.Covers(25,40) && root.Covers(40,108) && root.AnchorY==112 && root.AnchorX==40,
            "mushroom cap and stem share the terrain feature's tile even when the last ink sits above it");

        for(int row=3;row>=0;row--)
        {
            for(int col=row;col>=0;col--)terrain.Register(470+25*row+col,6+col,2+row);
            terrain.Register(467+row*25,5,2+row);
            terrain.Register(new[]{446,492,346,544}[row],2,4+row);
            terrain.Register(new[]{296,321,346,371}[row],3,3+row);
            terrain.Register(new[]{296,321,346,396}[row],4,2+row);
        }
        terrain.Register(470,11,2);
        terrain.TraceCorners();
        var owner=new int[w*h];var kinds=new List<Kind>{Kind.Ground};
        var solids=new Dictionary<int,Sprite>();
        terrain.Join(owner,kinds,solids);
        check(Enumerable.Range(2,4).All(x=>terrain.Base(x*16+8,15)==32),
            "interrupted stack and diagonal support the rear shelf without gaps");
        var slope=Proxy.Fit(solids.Values.Single(s=>s.Kind==Kind.DescendingRidge));
        check(slope.Crest(96)==32 && slope.Crest(128)==16 && slope.Crest(160)==0 &&
            terrain.Base(128,10)==16 && terrain.Base(161,10)==0 && terrain.Base(128,110)==0,
            "the diminishing rock courses descend to the adjoining valley");
        check(Enumerable.Range(96,64).All(x=>{
            var hit=slope.Intersect(x+.5f,20.5f);
            return hit.Normal.X>0 && hit.Normal.Z>0 && Math.Abs(hit.Z-slope.Roof(x+.5f,slope.Front-20.5f-hit.Z))<.001f;
        }),"all crest samples agree between cursor, mesh and shadow surface");
        var blocks=new byte[w*h];
        slope.Rasterize(1,w,h,blocks,new int[w*h]);
        check(blocks[50*w+96]==32 && blocks[50*w+128]==16 && blocks[50*w+160]==0 &&
            slope.Intersect(128,94).Normal.Y>.8f,"tapering wall casts diminishing shadows down to the toe");

        var items=new ObjectSheets();
        var farmer=new Cutout(8,48){IsFarmer=true};
        var pose=new[]{farmer};
        var loose=new Cutout(24,48,16,16);
        loose.Paint(24,45,0xff112233);
        items.Replace(new[]{loose});
        var occupied=items.Include(pose);
        check(ReferenceEquals(items.Include(pose),occupied) && occupied[0]==loose && occupied[^1]==farmer,
            "stationary pickup snapshots preserve the farmer patch and reuse the pose");
        items.Replace(Array.Empty<Cutout>());
        check(items.Include(pose)==pose && occupied[0].Covers(24,45),
            "collecting a pickup leaves any in-flight frame intact");
        var respawn=new Cutout(40,48,16,16);
        items.Replace(new[]{respawn});
        check(items.Include(pose)[0]==respawn && items.Include(pose)!=occupied,
            "replacement object appears immediately on an unchanged pose");
        check(items.Include(pose,new View(600,400,200,160,0,0))==pose && items.Include(pose)[0]==respawn,
            "lighting culls remote pickups while orbit restores their original proxies");
    }

    public static void Run(Action<bool,string> check)
    {
        var baked=new SceneArt();
        var moving=new SceneArt();
        var assets=new SceneArt();
        baked.Track(@"Maps\Farm.xnb");
        baked.Track("Maps/fall_outdoorsTileSheet");
        moving.Track("Maps/springobjects.png");
        assets.Track("Portraits/Robin");
        assets.Track("Modded/Maps/springobjects");
        check(!moving.AffectedBy(assets) && !baked.AffectedBy(assets),
            "portrait changes and a matching filename in another folder spare both layers");
        assets.Track(@"maps\SpringObjects");
        check(moving.AffectedBy(assets) && !baked.AffectedBy(assets),
            "live atlas invalidation respects content names across platform separators");
        assets.Track("maps/farm");
        check(baked.AffectedBy(assets) && moving.AffectedBy(assets),
            "a mixed invalidation batch refreshes the map and all affected live layers");
        baked.Track(null);
        baked.Track("@game1.dynamicpixelrects[2]");
        check(!baked.Contains(null) && !baked.Contains("@game1.dynamicpixelrects[2]"),
            "unnamed and internal draw buffers aren't game content dependencies");
        var coverage=new SheetCoverage(48,16);
        var beforeSheet=new uint[48*16];
        var afterSheet=new uint[48*16];
        coverage.Include(15.999f,.001f,-15.998f,15.998f);
        coverage.Include(32,16,16,-16);
        afterSheet[16]=9;
        check(coverage.Matches(beforeSheet,afterSheet,48,16),
            "changing only the live product between two painted sheet regions spares the background");
        afterSheet[15]=42;
        check(!coverage.Matches(beforeSheet,afterSheet,48,16),
            "a single altered edge texel on flipped stock art refreshes the background");
        afterSheet[15]=0;
        afterSheet[^1]=6;
        check(!coverage.Matches(beforeSheet,afterSheet,48,16) && !coverage.Matches(beforeSheet,beforeSheet,16,48),
            "later stock frames and resized textures invalidate the original capture");
        check(MapGeometry.PaintOnly("loosesprites/lighting/sconcelight") &&
            MapGeometry.PaintOnly("loosesprites/lighting/lantern") &&
            MapGeometry.PaintOnly("loosesprites/lightrays") &&
            MapGeometry.PaintOnly("loosesprites/swimshadow") &&
            !MapGeometry.PaintOnly("tilesheets/craftables") &&
            !MapGeometry.PaintOnly("loosesprites/lightingfixture"),
            "projected lights and swim shadows never become world geometry");

        Placement(check);
        const int w=192,h=160;
        var land=new MapGeometry(w,h);
        for(int x=3;x<9;x++)
        for(int y=0;y<4;y++) land.Register(467+25*y,x,y+3);
        land.TraceCorners();
        var crown=new Cutout(83,48);
        land.Seat(crown);
        check(crown.Lift==32 && land.Base(90,126)==0 && land.Base(151,35)==0,
            "a map rock stack supports its hidden north bank, without raising the path beside it");
        for(int y=14;y<89;y++)
        {
            land.Side(394,28,y);land.Side(419,13,y);land.Side(394,28,y);
            land.Side(391,w-1-13,y);land.Side(416,w-1-28,y);
        }
        var owner=new int[w*h];
        var kinds=new List<Kind>{Kind.Ground};
        var merged=new Dictionary<int,Sprite>();
        land.Join(owner,kinds,merged);
        var deck=kinds.Select((kind,i)=>merged.GetValueOrDefault(i,new Sprite(kind,0,0,w,h))).ToArray();
        var bank=new Scene(new Frame(w,h,new byte[w*h*3],owner,deck,Array.Empty<Vector2>(),PlumbBanks:true){DetachedCliffs=true});
        foreach(bool east in new[]{true,false})
        {
            int X(int x)=>east?w-x-1:x;
            check(bank.Pick(X(8),33).Point.Z==64 && bank.Pick(X(21),33).Point.Z==32 &&
                bank.Pick(X(35),33).Point.Z==0,"two independent cliff tops survive overlapping layers east="+east);
            check(land.Base(X(6),35)==64 && bank.Blockers[97*w+X(6)]==64 &&
                bank.Blockers[97*w+X(19)]==32,"stacked cliff shadows and roots share both levels east="+east);
        }
        check(bank.Blockers[44*w+82]==32 && bank.Pick(82,12).Point.Z==32,
            "north shelf continues behind the cliff mesh at its exact crest elevation");

        // Only an orbit sees the exposed sides of the two shelves. Use a
        // distinct rock color to exercise the full shading pass on that face.
        bank.Frame.World.Rock=Enumerable.Repeat(0xff0000c8u,16*32).ToArray();
        var sidePixels=new uint[w*h];
        var side=new Survey(w,h,new(90,35),false,sidePixels,
            lens:new OrbitLens(w,h,new(29,110,10),new(w/2,h/2)));
        var dusk=new Sky(Vector3.UnitZ,new(.3f),Vector3.Zero,Vector3.Zero,0);
        side.Draw(bank,null,new OrbitLight(bank,dusk,new(500,500,500)));
        uint shade=sidePixels[h/2*w+w/2];
        side.Draw(bank,null,new OrbitLight(bank,dusk,new(43,110,10)));
        uint lit=sidePixels[h/2*w+w/2];
        check((shade&255) is >30 and <60 && (lit&255)>(shade&255)+70 && (lit&0xffff00)==0,
            "the turned camera shades a previously invisible rock wall and responds to the lantern");

        var world=new WorldGeometry();
        var stone=new Cutout(92,76,12,12);
        for(int y=64;y<76;y++)for(int x=86;x<98;x++)stone.Paint(x,y,0xff553322u);
        world.Paint[1]=stone;
        var source=new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{
            new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Rock,86,64,12,12),
            new Sprite(Kind.Fence,0,0,0,0),new Sprite(Kind.Fence,0,0,0,0),
            new Sprite(Kind.Fence,0,0,0,0)
        },Array.Empty<Vector2>()){World=world};
        var s=new Scene(source);
        check(!source.Owner.Contains(1) && s.Blockers[72*w+92]>0 &&
            OrbitArt.Sample(s,1,null,92,71)==0xff553322u,"entirely occluded stone has its own paint and blocker");
        var lens=new OrbitLens(w,h,new(92,72,3),new(w/2,h/2));
        var pixels=new uint[w*h];
        var survey=new Survey(w,h,new(90,35),false,pixels,lens:lens);
        survey.Draw(s);
        check(pixels.Any(p=>(p&255)>10 && (p>>16&255)>45 && (p&255)<(p>>16&255)),
            "rotating reveals a stone with no source-camera ownership");
        var sky=new Sky(Vector3.UnitZ,new(.4f),new(.3f),Vector3.Zero,0);
        var sun=new OrbitLight(s,sky,new(108,72,4));
        check(sun.Blocked(new(80,72,2),new(28,0,2),0) && !sun.Blocked(new(80,72,10),new(28,0,2),0),
            "shadow rays hit a fully concealed stone and clear its roof");
        check(sun.Exposure(new(80,72,0),Vector3.UnitZ,0).X<sun.Exposure(new(80,58,0),Vector3.UnitZ,0).X,
            "revealed ground behind the stone receives less direct light than unobstructed ground");

        var unshadowed=new OrbitLight(s,sky,new(108,72,4),null,Options.Default with {Shadows=false});
        check(sun.Exposure(new(80,72,0),Vector3.UnitZ,0).X<unshadowed.Exposure(new(80,72,0),Vector3.UnitZ,0).X,
            "the rotated snapshot honors the shadow toggle on hidden ground");
        var cover=new Cutout(72,44,12,20);
        cover.Paint(72,35,0xff112233u);
        var hidden=new Scene(source with {Trees=new[]{cover}});
        var backlight=new OrbitLight(hidden,sky,new(72,51,9));
        check(backlight.Blocked(new(72.5f,38,8.5f),new(0,12,0),0) &&
            !backlight.Blocked(new(72.5f,38,7.5f),new(0,12,0),0),
            "upright surfaces throw light through a cutout hole but not its opaque neighbour");
        var panels=new OrbitLight(s,sky,new(72,51,9),new[]{cover});
        check(panels.Blocked(new(72.5f,38,8.5f),new(0,12,0),0) &&
            !panels.Blocked(new(69.5f,38,8.5f),new(0,12,0),0),
            "actor silhouettes shadow surfaces that only become visible after orbiting");
        world.Fence(new(2,40,40,Links.South,false,false,0xff4079abu));
        world.Fence(new(3,40,56,Links.North,false,false,0xff4079abu));
        var fence=new Scene(source);
        check(fence.Fences.Blocks(48*w+40,9,-1) && !fence.Fences.Blocks(48*w+40,6,-1) &&
            fence.Fences.Blocks(48*w+40,4,-1),"north-south rails have a real air gap even behind posts");
        var lighting=new Lighting(fence);
        check(lighting.Visibility(-1,31,48,8,new(18,0,0),0)==0 &&
            lighting.Visibility(-1,31,48,5,new(18,0,0),0)==1,"point lights pass between suspended fence rails");
        world.Fence(new(4,40,56,Links.North|Links.South,true,false,0xff4079abu));
        var closed=new Scene(source);
        world.Fence(new(4,40,56,Links.North|Links.South,true,true,0xff4079abu));
        var opened=new Scene(source);
        check(closed.Fences.Blocks(56*w+40,9,-1) && !opened.Fences.Blocks(56*w+40,9,-1) &&
            opened.Fences.Blocks(42*w+54,9,-1),"opening a gate rotates its solid arm and shadow off the path");
        var pair=new WorldGeometry();
        pair.Fence(new(2,40,40,Links.South,false,false,1));
        pair.Fence(new(3,40,56,Links.North|Links.South,true,false,1));
        pair.Fence(new(4,40,72,Links.North|Links.South,true,false,1));
        pair.Fence(new(5,40,88,Links.North,false,false,1));
        var doubled=new FenceGeometry(w,h,pair,null);
        check(Enumerable.Range(42,44).All(y=>doubled.Blocks(y*w+40,9,-1)) &&
            doubled.Blocks(50*w+40,9,4) && doubled.Blocks(78*w+40,9,3),
            "paired gate leaves hinge on opposite outer posts and meet in the middle");
        var bubble=new Cutout(72,48,20,24);var icon=new Cutout(72,48,20,24);
        bubble.Paint(72,38,0xffeeeeee);icon.Paint(72,38,0xff112233);
        world.Sign(2,bubble,72,68,false);world.Sign(3,icon,72,68,true);
        var signs=new Scene(source);
        check(bubble.AnchorY==68 && icon.AnchorY==69 && !signs.Sheets.Contains(icon) &&
            !signs.Sheets.Contains(bubble),"machine signs share the machine anchor and never occlude light");
        var facing=new Survey(w,h,new(0,45),false,pixels,lens:OrbitLens.FromGame(w,h,Vector2.Zero,new(72,68,30)));
        facing.Draw(signs);
        check(facing.SurfaceAt(72,38) is Vector3 hit && MathF.Abs(hit.Y-69)<.01f &&
            (pixels[38*w+72]&255)>(pixels[38*w+72]>>16&255),"the complete product paints in front of its opaque bubble");
        bubble.Paint(62,38,0xff333333);bubble.Paint(81,38,0xff333333);
        icon.Paint(79,38,0xff55aaff);
        world.FitBackdrop(2);
        var fitted=world.Signs[2];
        check(fitted.Width==16 && fitted.Pixel(64,38)==0xff333333 && fitted.Pixel(79,38)==0xff333333 &&
            fitted.Pixel(72,38)==0xffeeeeee && !fitted.Covers(80,38) && world.Signs[3].Pixel(79,38)==0xff55aaff,
            "adjacent machines keep both bubble edges and the complete product without coplanar overlap");
        var backing=new Cutout(0,0,20,24);
        var itemLayer=new Cutout(0,0,16,16);
        backing.Paint(-2,-13,0xffe2f5ff);backing.Paint(-3,-13,0x80402010);
        itemLayer.Paint(-2,-7,0xff7c6b6b);
        var card=WorldGeometry.ProductCard(WorldGeometry.NarrowBackdrop(backing),itemLayer).PlaceIcon(936,523,541);
        check(card.Pixel(934,510)==0xff7c6b6b && card.Pixel(933,510)==0xff804020 && card.Pixel(932,510)==0 &&
            card.PlaneY==541,"ready oil and compact backing are one opaque layer at the marked farm texel with clear corners");
        var moved=icon.PlaceIcon(112,icon.Y+8,77);
        bool locked=false;
        try{moved.Paint(112,46);}catch(InvalidOperationException){locked=true;}
        check(locked && icon.AnchorY==69 && moved.AnchorY==77 && moved.Pixel(119,46)==icon.Pixel(79,38),
            "two machine icons share immutable paint with independent anchors");
        const uint baseInk=0xff13234c;
        check(WorldGeometry.IconInk(baseInk,0,0xff22cb11)==baseInk &&
            WorldGeometry.IconInk(baseInk,0xffffffff,0xff22cb11)==0xff22cb11,
            "a dyed product retains its untinted glass and colors the fill separately");
        check(WorldGeometry.IconInk(0,0xff808080,0xff204080)==0xff102040 &&
            WorldGeometry.IconInk(0xff808080,0xff808080,0x80000000)==0xff404040,
            "whole-sprite dyes and a semitransparent second pass respect the underlying item art");
    }
}
