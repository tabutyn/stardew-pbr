using System.Numerics;
using StardewPBR;

internal static class GateChecks
{
    static void SlopingRails(Action<bool,string> check)
    {
        var map=new MapGeometry(144,144);
        map.RegisterFence(358,2,2);
        map.RegisterFence(359,3,2);
        map.RegisterFence(361,2,3);
        map.RegisterFence(386,2,4);
        check(map.FarmFence(358,2,2)==(2,Links.East|Links.South) &&
            map.FarmFence(361,2,3)==(3,Links.North|Links.South),"cross rail links to the first downhill span in both directions");
        var world=new WorldGeometry();
        foreach(var (x,y) in new[]{(2,4),(3,2),(2,2),(2,3)})
        {
            int frame=map.PostFrame(x,y);
            world.Fence(new(y*10+x,x*16+8,y*16+24,map.FarmFence(frame,x,y)!.Value.Links,
                false,false,0,NativeWood:true,MapWood:true,MapFrame:frame));
        }
        var grades=FenceGrade.Solve(world,c=>c.Owner switch {22=>46,23=>54,32=>47,_=>44});
        Timber[] Parts(int x,int y)
        {
            var key=(x*16+8,y*16+24);
            var grade=grades[key];
            var offset=new Vector3(0,grade.Level,grade.Level);
            return GateBody.Post(world.Fences[key],grade)
                .Select(t=>t with {Lo=t.Lo+offset,Hi=t.Hi+offset}).ToArray();
        }
        var corner=Parts(2,2);var across=Parts(3,2);var next=Parts(2,3);var end=Parts(2,4);
        check(corner[0].Lo.Z==46 && corner[0].Hi.Z==across[0].Hi.Z &&
            corner[1].Hi.Z==across[1].Hi.Z && corner[1].Grade==0 && across[1].Grade==0,
            "level cross rails extend the lower post into the soil");
        static bool Meet(Timber a,Timber b)=>MathF.Abs(a.Hi.Y-b.Lo.Y)<.001f &&
            MathF.Abs(a.Hi.Z+a.Grade-b.Hi.Z)<.001f && a.Grade<0 && b.Grade<0 &&
            Vector3.Distance(a.TopNormal,b.TopNormal)<.001f;
        check(Meet(corner[3],next[1]) && Meet(corner[4],next[2]) && Meet(next[3],end[1]) &&
            Meet(next[4],end[2]) && next[0].Grade==0,"north and south rails meet on one slope between upright offset posts");
        var body=new GateBody(world.Fences[(40,72)],false,false,grades[(40,72)]);
        var bar=body.Parts[1];
        float foot=bar.Lo.Y-bar.Hi.Z;
        float z=body.Height(40,(int)foot,out var n);
        check(MathF.Abs(z-bar.Hi.Z-bar.OffsetAt((int)foot+.5f+z))<.001f &&
            n==bar.TopNormal && body.Blocks(new(40,(int)foot+.5f+z,z-1),new(.1f,0,0)),
            "painted contact, surface normal and ray intersection agree on the graded rail");
    }

    internal static void Run(Action<bool,string> check)
    {
        GateBody Sample(string material,Links sides=Links.East)=>new(new(1,24,24,sides,false,false,0xffffffff,Material:material),false,false);
        var masonry=Sample("323");
        check(masonry.Parts.Any(t=>t.Taper>0) && masonry.Blocks(new(30,24,11),new(0,0,.5f)) &&
            !masonry.Blocks(new(30,25.9f,11),new(0,0,.5f)) && masonry.Blocks(new(30,25.9f,7),new(0,0,.5f)),
            "stone fence joins level masonry to a sloping cap and thicker end piers");
        var metal=Sample("324");
        check(metal.Parts.Count(t=>t.Oval)>=5 && metal.Blocks(new(28,20,7),new(0,8,0)) &&
            !metal.Blocks(new(31.5f,20,7),new(0,8,0)) && metal.Blocks(new(31.5f,20,9),new(0,8,0)),
            "iron grates leave the centers of the diamonds open below rounded knobs");
        var hardwood=Sample("298");
        check(hardwood.Parts[0].Oval && hardwood.Blocks(new(26.5f,20,8),new(0,8,0)) &&
            !hardwood.Blocks(new(26.5f,26.5f,8),Vector3.UnitZ),"hardwood hinge and fence posts have wider round footprints");
        const int w=144,h=112;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()));
        var cell=new FenceCell(-1,48,56,Links.North|Links.South,true,false,0xffb8c8aau);
        Cutout Build(FenceCell f,bool first=false,bool second=false)=>new GateBody(f,first,second).Silhouette(f);
        var post=cell with {Gate=false,Links=Links.North|Links.East|Links.South|Links.West};
        var crossPost=Build(post);
        var bare=Build(post with {Links=Links.None});
        var rails=new ActorRays(scene,new[]{crossPost});
        var single=new ActorRays(scene,new[]{bare});
        check(crossPost.Gate!.Parts.Length==10 && bare.Gate!.Parts.Length==2 &&
            bare.Gate.MinPoint==new Vector3(46,54,0) && bare.Gate.MaxPoint==new Vector3(50,58,15),
            "four connected sides make eight half rails and an isolated post retains only its cap and stem");
        bool gaps=true;
        foreach(var d in new[]{Vector3.UnitX,Vector3.UnitY,-Vector3.UnitX,-Vector3.UnitY})
        {
            var beam=new Vector3(-d.Y,d.X,0)*8;
            var point=new Vector3(48,56,0)+d*6-beam*.5f;
            foreach(int level in new[]{1,4,6,9,13})
            {
                var origin=point+level*Vector3.UnitZ;
                gaps&=rails.Blocked(origin,beam)==(level is 4 or 9) && !single.Blocked(origin,beam);
            }
        }
        check(gaps,"all four suspended rail directions leave air between timbers and clear on disconnection");
        var left=Build(post with {Links=Links.East});
        var right=Build(post with {X=64,Links=Links.West});
        var joined=new ActorRays(scene,new[]{left,right});
        check(Enumerable.Range(48,17).All(x=>joined.Blocked(new(x+.5f,50,9),new(0,12,0))) &&
            !joined.Blocked(new(55,50,7),new(0,12,0)),
            "two independent post halves meet at the tile boundary with a gap below the upper rail");
        var logs=new[]{Build(post with {NativeWood=true,Links=Links.East}),
            Build(post with {X=64,NativeWood=true,Links=Links.West})};
        var shadows=new float[w*h];
        foreach(var log in logs)log.Project(shadows,w,h,55.5f,27.5f,20,133,0);
        check(Enumerable.Range(52,8).All(x=>shadows[74*w+x]>.8f && shadows[63*w+x]>.8f &&
            shadows[69*w+x]==0),"point light keeps both wooden rail shadows joined across their midpoint");
        check(Enumerable.Range(46,4).All(x=>logs[0].LocalHeight(x,35)==22 &&
            logs[0].LocalNormal(x,35)==Vector3.UnitZ) &&
            logs[0].LocalNormal(45,44).X<-.5f && logs[0].LocalNormal(50,44).X>.5f,
            "wooden end grain is flat above a continuous round shaft");
        var farmFence=new MapGeometry(w,h);
        farmFence.Register(361,2,2);
        farmFence.Register(411,2,3);
        farmFence.Register(436,2,4);
        farmFence.Register(358,2,4);
        farmFence.Register(383,2,5);
        farmFence.Register(359,3,4);
        check(farmFence.FarmFence(436,2,4)==(4,Links.North|Links.East) &&
            farmFence.FarmFence(358,2,4)==farmFence.FarmFence(383,2,5) &&
            farmFence.FarmFence(411,2,3)==(3,Links.North|Links.South),
            "farm fence turns share one post across tile layers and keep both directions connected");
        SlopingRails(check);
        var farmPost=new GateBody(post with {NativeWood=true,MapWood=true,Links=Links.None},false,false).Parts.Single();
        check(farmPost.Oval && farmPost.Lo.Z==0 && farmPost.Hi.Z==24,
            "a farm fence post has a full shaft and one flat round cap");
        Timber[] Rails(int frame)=>GateBody.Post(post with {NativeWood=true,MapWood=true,
            MapFrame=frame,Links=Links.West|Links.East});
        var first=Rails(358);
        var last=Rails(360);
        check(first[0].Lo.X==post.X-8 && last[0].Hi.X==post.X+8 &&
            Rails(359)[0].Lo.X==post.X-5 && first[0].Lo.Y-first[0].Hi.Z==post.Y-21 &&
            last[0].Hi.Y==post.Y+5 && first[3].Hi.X==post.X+8 && last[1].Lo.X==post.X-8,
            "painted end posts follow opposite tile edges and rails meet at the grid seam");
        var cap=new GateBody(post with {NativeWood=true,MapWood=true,MapFrame=360,Links=Links.None},false,false);
        int top=(int)(last[0].Lo.Y-last[0].Hi.Z);
        check(Enumerable.Range(0,8).All(row=>last[0].CapRow(last[0].Lo.Y+row+.5f)<top+5) &&
            cap.Height(post.X+4,top+4,out var capNormal)==18 && capNormal.Z==1 &&
            cap.Height(post.X+4,top+7,out var rimNormal)==18 && rimNormal.Z==1 &&
            cap.Height(post.X+4,top+8,out var shaftNormal)<18 && shaftNormal.Z==0,
            "the 360 end post maps its short cap onto the full physical cylinder");
        farmFence.Register(409,1,4);
        check(Rails(409)[0].Hi.Z==14 && farmFence.FarmFence(434,1,5)==farmFence.FarmFence(409,1,4) &&
            farmFence.PostFrame(1,4)==409,"broken upper rail and lower shaft share one shortened post");
        var sideWorld=new WorldGeometry();
        var north=post with {Owner=1,NativeWood=true,MapWood=true,MapFrame=386,Links=Links.South};
        sideWorld.Fence(north);
        sideWorld.Fence(north with {Owner=2,Y=72,Links=Links.North});
        var sideOwners=new int[w*h];
        for(int y=32;y<64;y++)Array.Fill(sideOwners,y<48?1:2,y*w+44,8);
        var sideScene=new Scene(scene.Frame with {Owner=sideOwners,World=sideWorld,
            Sprites=WorldGeometry.Bounds(w,h,sideOwners,new[]{Kind.Ground,Kind.Fence,Kind.Fence})});
        int mark=49*w+48;
        check(sideScene.Height[mark] is >15 and <16 && sideScene.Normal[mark].Y>.95f &&
            sideScene.Height[mark+6*w]==18 && sideScene.Normal[mark+6*w].Z==1,
            "Farm side post bark continues over the 386 seam until the next flat end grain");
        var fenceWorld=new WorldGeometry();
        var nearPost=post with {Owner=1,NativeWood=true,MapWood=true,Links=Links.East};
        var nextPost=nearPost with {Owner=2,X=64,Links=Links.West};
        fenceWorld.Fence(nearPost);
        fenceWorld.Fence(nextPost);
        var fenceOwners=new int[w*h];
        foreach(var fixture in new[]{nearPost,nextPost})
        {
            var painted=Build(fixture);
            foreach(var (begin,end,row) in painted.Rows())
                Array.Fill(fenceOwners,fixture.Owner,(painted.Y-row-1)*w+begin,end-begin);
        }
        var farmScene=new Scene(scene.Frame with {Owner=fenceOwners,World=fenceWorld,
            Sprites=WorldGeometry.Bounds(w,h,fenceOwners,new[]{Kind.Ground,Kind.Fence,Kind.Fence})});
        const int radius=Scene.CursorStampSize/2;
        Span<byte> stamp=stackalloc byte[Scene.CursorStampSize*Scene.CursorStampSize];
        var joinedHit=farmScene.Pick(55,42);
        farmScene.CursorStamp(joinedHit,null,stamp);
        bool onNear=false,onNext=false;
        for(int i=0;i<stamp.Length;i++)
        {
            if(stamp[i]==0)continue;
            int x=55+i%Scene.CursorStampSize-radius,y=42+i/Scene.CursorStampSize-radius;
            onNear|=fenceOwners[y*w+x]==1;
            onNext|=fenceOwners[y*w+x]==2;
        }
        check(onNear && onNext,"the cursor ring clips onto both owners of a joined farm rail");
        var other=post with {X=80,Y=72};
        var copy=new FenceStamp(crossPost).Place(other,new GateBody(other,false,false));
        bool exact=true;
        foreach(var (start,end,v) in crossPost.Rows())
        for(int x=start;x<end;x++)
        {
            int y=crossPost.Y-v-1;
            exact&=copy.Pixel(x+32,y+16)==crossPost.Pixel(x,y) &&
                copy.LocalHeight(x+32,y+16)==crossPost.LocalHeight(x,y) &&
                copy.LocalNormal(x+32,y+16)==crossPost.LocalNormal(x,y);
        }
        check(exact && copy.AnchorX==other.X && copy.AnchorY==other.SupportY,
            "matching posts share exact surface hits while retaining separate world anchors");
        var closed=Build(cell);
        var opened=Build(cell with {Open=true});
        Vector3 p=new(30,55,9),ray=new(36,0,0);
        var a=new ActorRays(scene,new[]{closed});
        var b=new ActorRays(scene,new[]{opened});
        check(a.Blocked(p,ray) && !b.Blocked(p,ray) && a.Blocked(p,ray) &&
            !a.Blocked(p-4*Vector3.UnitZ,ray) && !a.Blocked(p,ray,ActorRays.Owner(0)),
            "old and new gate snapshots are independent and preserve air below the arm");
        check(b.Blocked(new(61,35,9),new(0,18,0)) && !a.Blocked(new(61,35,9),new(0,18,0)),
            "a turned gate intercepts light beside the path");
        var east=cell with {Links=Links.East|Links.West};
        var motion=new[]{Build(east,second:true),Build(east with {X=64},first:true)};
        check(Enumerable.Range(34,44).All(x=>motion.Any(s=>s.Gate!.Blocks(new(x+.5f,52,9),new(0,8,0)))),
            "two moving leaves meet between outer hinges without filling the space below");
        // Force both broad phase indices. A long leaf projects as far as
        // two rows beyond its anchor, well outside its source tile.
        var two=Build(east with {Open=true});
        check(new[]{34,62}.All(x=>two.Gate!.Blocks(new(x,48,20),new(0,0,-20))) &&
            !two.Gate!.Blocks(new(48,48,20),new(0,0,-20)) &&
            !two.Gate.Blocks(new(34,65,20),new(0,0,-20)) &&
            opened.Gate!.Blocks(new(56,70,20),new(0,0,-20)),
            "both leaves fold north on a horizontal run and east on a vertical run");
        var side=Build(east with {Open=true},second:true);
        var extra=Enumerable.Range(0,20).Select(i=>new Cutout(127,10+4*i,3,3)).ToArray();
        var group=extra.Append(side).ToArray();
        Vector3 cross=new(20,35,10),segment=new(26,0,0);
        var indexed=new ActorRays(scene,group,segment,cross+segment);
        check(indexed.Blocked(cross,segment) && indexed.Blocked(cross,segment,sunlight:true) &&
            indexed.Blocked(cross,segment,lantern:true) &&
            !indexed.Blocked(cross,segment,ActorRays.Owner(extra.Length)),
            "sun, point and general ray indices include the remote tip of an open gate");

        var elevated=new Scene(scene.Frame with {Tiles=Enumerable.Repeat(
            new TileInfo(false,SurfaceZ:24),w*h/256).ToArray()});
        var highRays=new ActorRays(elevated,new[]{closed});
        check(highRays.Blocked(p+new Vector3(0,24,24),ray) && !highRays.Blocked(p,ray) &&
            elevated.Pick(48,45,new[]{closed}).Point.Z==24+closed.LocalHeight(48,45),
            "a gate and its shadow rise by the same terrace height as the post");
        // Collect all rays through the far tip, including the ends of
        // angular bins, and compare to a direct test of the actual solid.
        bool agrees=true;
        for(int i=0;i<64;i++)
        {
            float angle=MathF.Tau*i/64;
            Vector3 beam=new(50*MathF.Cos(angle),50*MathF.Sin(angle),10);
            var source=new Vector3(34,35,10)+beam*.5f;
            var rays=new ActorRays(scene,group,beam,source);
            for(int dx=-4;dx<=4;dx++)
            {
                var from=source-beam+new Vector3(dx,0,0);
                agrees&=rays.Blocked(from,beam,sunlight:true)==side.Gate!.Blocks(from,beam);
                agrees&=rays.Blocked(from,source-from,lantern:true)==side.Gate.Blocks(from,source-from);
            }
        }
        check(agrees,"both light indices agree with direct gate intersections through a full turn");

        var shadow=new float[w*h];
        closed.Project(shadow,w,h,48,56,40,133,0);
        bool offFloor=shadow[55*w+48]>0 && shadow[42*w+61]==0;
        Array.Clear(shadow);
        opened.Project(shadow,w,h,48,56,40,133,0);
        check(offFloor && shadow[55*w+48]==0 && shadow[42*w+61]>0,
            "live projected gate shadow leaves the path as the rail swings to the side");
        var pose=new[]{closed};
        var picked=scene.Pick(48,45,pose);
        int span=4;
        var (z,_)=FocusView.Sample(scene,pose,48*4,45*4,ref span);
        check(picked is {Form:Form.Fence,Owner:-1} && z==picked.Point.Z &&
            scene.Pick(48,45,new[]{opened}).Owner==0,
            "cursor and lens see the current gate at arm height, then the floor");
        var pixels=new uint[w*h];
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(60,54,0));
        var survey=new Survey(w,h,new(0,45),false,pixels,lens:lens,mesh:Survey.Prepare(scene));
        survey.Draw(scene,pose);
        float? height=survey.SurfaceAt(48,45)?.Z;
        survey.Draw(scene,new[]{opened});
        check(height!=null && Math.Abs(height.Value-z)<.001f &&
            survey.SurfaceAt(48,45) is { } ground && Math.Abs(ground.Z)<.001f,
            "a prepared orbit mesh follows opening and closing without rebuilding terrain");
    }
}
