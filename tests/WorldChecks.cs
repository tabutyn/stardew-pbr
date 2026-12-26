using System.Numerics;
using StardewPBR;

internal static class WorldChecks
{
    public static void Run(Action<bool,string> check)
    {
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
        var bank=new Scene(new Frame(w,h,new byte[w*h*3],owner,deck,Array.Empty<Vector2>(),FarmCliffs:true));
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
    }
}
